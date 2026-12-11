using Godot;
using System.Collections.Generic;
using System.Linq;

namespace HungryHungryFellhounds;

/// Counters shared between the match (Main) and the checks (CheckRunner):
/// one object, two readers/writers, no duplicated state.
public sealed class MatchStats
{
    public int Passes;
    public int Bites;
    // Real hound bites only (excludes the round-timeout "stone burn"): the
    // catch check asserts the hound actually CONVERGES on carriers instead
    // of looping around them until the timer fires.
    public int HoundBites;
    public int RoundsCompleted;
    public int DemoChecks;
    public int DemoViolations;
    // Rounds that began with a NON-fresh KAMEHAME charge: a bite ends the
    // round and ResetForRound must wipe it. The gameplay/demo checks assert 0.
    public int ChargeResetViolations;
}

/// All headless self-checks (the CI gate) + the per-frame physics-quality
/// sampler + the demo training watchdog, in one place. Growth rule: a new
/// invariant or check gets a method here (and a budget const), not more
/// sprawl in Main. Budgets are in GAME TIME (seconds): headless idle frames
/// run much faster than 60 fps, so frame counts are not a reliable clock.
public sealed class CheckRunner
{
    // 6 s (was 3): the round now opens with a 3 s countdown where the AI
    // holds its spawn — the check needs play time AFTER the countdown to
    // assert movement.
    public const float PhysicsCheckSeconds = 6f;
    // 30 s (was 22): the 3 s round countdown pushes the worst case of two
    // timeout rounds to exactly 22 s — the budget needs headroom again.
    public const float GameplayCheckSeconds = 30f;
    // 20 s: the catch check forces a carrier to HOLD + kite (no passes), so
    // the hound converges on ONE stable target. Headroom covers the 3 s
    // countdown plus the chase; the assertion is a single bite.
    public const float CatchCheckSeconds = 20f;
    // 40 s (was 30): rounds resolve by bites now that the 3 s countdown eats
    // into the window — headroom keeps the check from flaking.
    public const float DemoCheckSeconds = 40f;

    private readonly IReadOnlyList<Player> _players;
    private readonly Felhound _hound;
    private readonly Arena _arena;
    private readonly FelStone _stone;
    private readonly MatchConfig _config;
    private readonly MatchStats _stats;
    private readonly List<Vector2> _spawnPositions = new();

    private readonly bool _checkPhysics;
    private readonly bool _checkGameplay;
    private readonly bool _checkCatch;
    private readonly bool _demoCheck;
    private readonly bool _anyCheck;

    /// The check's name for the CLI banner ("physics"/"gameplay"/"catch"/
    /// "demo"; empty when no check is active).
    public string Label { get; }
    /// The check's game-time budget in seconds.
    public float BudgetSeconds { get; }
    /// The demo check runs the all-AI demo mode; the other checks run live play.
    public bool RunsInDemoMode => _demoCheck;
    /// The catch check forces a DETERMINISTIC holder that holds (never passes)
    /// — Main reads this at carrier pick; the only check that does.
    public bool IsCatchCheck => _checkCatch;

    // Physics-quality sampler state (speed cap uses a sustained-overshoot
    // streak; see SamplePhysicsQuality).
    private int _speedViolations;
    private int _speedOverStreak;
    private int _speedPrints;

    public CheckRunner(
        IReadOnlyList<Player> players,
        Felhound hound,
        Arena arena,
        FelStone stone,
        MatchConfig config,
        MatchStats stats,
        CliOptions cli)
    {
        _players = players;
        _hound = hound;
        _arena = arena;
        _stone = stone;
        _config = config;
        _stats = stats;
        _checkPhysics = cli.CheckPhysics;
        _checkGameplay = cli.CheckGameplay;
        _checkCatch = cli.CheckCatch;
        _demoCheck = cli.DemoCheck;
        _anyCheck = cli.AnyCheck;

        if (_demoCheck)
        {
            Label = "demo";
            BudgetSeconds = DemoCheckSeconds;
        }
        else if (_checkPhysics)
        {
            Label = "physics";
            BudgetSeconds = PhysicsCheckSeconds;
        }
        else if (_checkCatch)
        {
            Label = "catch";
            BudgetSeconds = CatchCheckSeconds;
        }
        else if (_checkGameplay)
        {
            Label = "gameplay";
            BudgetSeconds = GameplayCheckSeconds;
        }
        else
        {
            Label = "";
            BudgetSeconds = 0f;
        }
    }

    /// Verbose pass log — physics/gameplay checks only (the old
    /// CheckPhysics || CheckGameplay print gate; catch/demo stay quiet).
    public void LogPass(Player from, Player target)
    {
        if (_checkPhysics || _checkGameplay)
        {
            GD.Print($"[pass #{_stats.Passes}] {from.PlayerName} -> {target.PlayerName} (hound retargets)");
        }
    }

    /// Remember where everyone spawned (the physics check asserts movement).
    public void RecordSpawnPositions()
    {
        _spawnPositions.Clear();
        foreach (Player player in _players)
        {
            _spawnPositions.Add(player.GlobalPosition);
        }
    }

    /// Quit code when a check's game-time budget elapsed, else null.
    public int? TryFinish(float elapsedGameTime)
    {
        if (_checkPhysics && elapsedGameTime >= PhysicsCheckSeconds)
        {
            return RunPhysics() ? 0 : 1;
        }
        if (_checkGameplay && elapsedGameTime >= GameplayCheckSeconds)
        {
            return RunGameplay() ? 0 : 1;
        }
        if (_checkCatch && elapsedGameTime >= CatchCheckSeconds)
        {
            return RunCatch() ? 0 : 1;
        }
        if (_demoCheck && elapsedGameTime >= DemoCheckSeconds)
        {
            return RunDemo() ? 0 : 1;
        }
        return null;
    }

    // ---------- Per-frame physics quality ----------

    /// Speed-cap sampler. (The interpenetration check is gone: contestants
    /// move THROUGH each other by design now, so overlap is not a violation.)
    ///
    /// NOTE: the speed cap only fails on SUSTAINED overshoot (>8 consecutive
    /// ticks). Observed in the wild: rare engine-level transients inject a
    /// spike into a body's velocity that decays back under the cap within
    /// ~6 ticks (steering is fine, containment/overlap stay 0). A real
    /// momentum regression (e.g. an uncapped velocity write) persists and
    /// trips the guard; the spike self-heals and must not red the build.
    public void SamplePhysicsQuality()
    {
        bool overCap = false;
        foreach (Player player in _players)
        {
            if (player.Eliminated)
            {
                continue;
            }
            float max = Player.BaseSpeed * player.Profile.SpeedMult * 1.02f + 1f;
            if (player.Velocity.Length() > max)
            {
                overCap = true;
                if (_speedOverStreak <= 8 && _speedPrints < 5)
                {
                    _speedPrints++;
                    GD.PrintErr($"[phys-quality] {player.PlayerName} speed {player.Velocity.Length():F1} > cap {max:F1} (streak {_speedOverStreak})");
                }
            }
        }
        if (_hound.Velocity.Length() > _hound.CurrentSpeed() * 1.02f + 1f)
        {
            overCap = true;
            if (_speedOverStreak <= 8 && _speedPrints < 5)
            {
                _speedPrints++;
                GD.PrintErr($"[phys-quality] hound speed {_hound.Velocity.Length():F1} > cap {_hound.CurrentSpeed() * 1.02f + 1f:F1} (streak {_speedOverStreak})");
            }
        }

        if (overCap)
        {
            _speedOverStreak++;
            if (_speedOverStreak > 8)
            {
                _speedViolations++;
            }
        }
        else
        {
            _speedOverStreak = 0;
        }
    }

    // ---------- Demo training watchdog ----------

    /// Once per second: verify every living contestant (and the hound) is
    /// present, visible, and inside the arena. Any escape/disappearance
    /// counts as a violation instead of passing silently.
    public void DemoWatchdogTick()
    {
        _stats.DemoChecks++;
        foreach (Player player in _players)
        {
            if (player.Eliminated)
            {
                continue;
            }
            Vector2 pos = player.GlobalPosition;
            if (float.IsNaN(pos.X) || float.IsNaN(pos.Y) ||
                !_arena.Bounds.Grow(2f).HasPoint(pos) || !player.Visible)
            {
                _stats.DemoViolations++;
                GD.PrintErr($"[demo watchdog] {player.PlayerName} invalid state: " +
                    $"pos={pos}, visible={player.Visible}");
            }
        }

        Vector2 houndPos = _hound.GlobalPosition;
        if (float.IsNaN(houndPos.X) || float.IsNaN(houndPos.Y) ||
            !_arena.IsInsideOuter(houndPos, -2f))
        {
            _stats.DemoViolations++;
            GD.PrintErr($"[demo watchdog] felhound invalid state: pos={houndPos}");
        }

        if (_stats.DemoChecks % 10 == 0)
        {
            GD.Print($"[demo {_stats.DemoChecks}s] checks={_stats.DemoChecks}, violations={_stats.DemoViolations}, " +
                $"passes={_stats.Passes}, bites={_stats.Bites}, rounds={_stats.RoundsCompleted}, " +
                $"survivors={Survivors()}");
        }
    }

    // ---------- Round-start charge freshness ----------

    /// User invariant: a new round — which a bite triggers — must start with
    /// a FRESH KAMEHAME charge (no leftover hold build, no pass-unleash burst).
    /// Main calls this at every round start; any stale charge is counted and
    /// the gameplay/demo checks assert zero. No-op outside headless checks.
    public void NoteRoundStart()
    {
        if (!_anyCheck)
        {
            return;
        }
        if (_hound.ChargeMultiplier > 1.0f + 1e-4f)
        {
            _stats.ChargeResetViolations++;
            GD.PrintErr($"[charge-reset] a round began with a stale KAMEHAME " +
                $"charge (multiplier {_hound.ChargeMultiplier:0.000}, expected 1.000)");
        }
    }

    // ---------- The checks ----------

    private bool RunDemo()
    {
        var errors = new List<string>();

        if (_stats.DemoViolations > 0)
        {
            errors.Add($"watchdog violations: {_stats.DemoViolations}");
        }
        if (_stats.DemoChecks < 5)
        {
            errors.Add($"too few watchdog ticks ({_stats.DemoChecks}) - demo never ran");
        }
        if (_stats.Passes < 1)
        {
            errors.Add("AI never passed the felstone in demo");
        }
        if (_stats.RoundsCompleted < 1)
        {
            errors.Add("no round completed in demo");
        }
        if (_stats.ChargeResetViolations > 0)
        {
            errors.Add($"{_stats.ChargeResetViolations} demo rounds began with a stale KAMEHAME charge");
        }
        foreach (Player player in _players)
        {
            if (float.IsNaN(player.GlobalPosition.X) || float.IsNaN(player.GlobalPosition.Y))
            {
                errors.Add($"{player.PlayerName}: position is NaN");
            }
        }

        bool passed = errors.Count == 0;
        foreach (string error in errors)
        {
            GD.PrintErr("DEMO CHECK FAIL: " + error);
        }
        GD.Print($"DEMO CHECK: {(passed ? "PASS" : "FAIL")} " +
            $"(watchdogTicks={_stats.DemoChecks}, violations={_stats.DemoViolations}, passes={_stats.Passes}, " +
            $"lifeLosses={_stats.Bites}, rounds={_stats.RoundsCompleted}, survivors={Survivors()}, " +
            $"difficulty={_config.Difficulty.Name})");
        return passed;
    }

    private bool RunPhysics()
    {
        var errors = new List<string>();
        int movedCount = 0;

        foreach (Player player in _players)
        {
            if (player.Eliminated)
            {
                continue;
            }
            if (!player.Visible)
            {
                errors.Add($"{player.PlayerName} disappeared (invisible while alive)");
            }
            Vector2 pos = player.GlobalPosition;
            if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
            {
                errors.Add($"{player.PlayerName}: position is NaN");
                continue;
            }
            if (!_arena.Bounds.Grow(2f).HasPoint(pos))
            {
                errors.Add($"{player.PlayerName} left the arena at {pos}");
            }
        }

        if (float.IsNaN(_hound.GlobalPosition.X) || float.IsNaN(_hound.GlobalPosition.Y))
        {
            errors.Add("felhound position is NaN");
        }
        // The hound may roam the band beyond the walls — it is contained by
        // the OUTER circle, not the player bounds (-2f = the old Grow(2) slack).
        if (!_arena.IsInsideOuter(_hound.GlobalPosition, -2f))
        {
            errors.Add($"felhound left the outer arena at {_hound.GlobalPosition}");
        }

        if (_stone.State == FelStoneState.Held && _stone.Holder != null)
        {
            float gap = _stone.GlobalPosition.DistanceTo(_stone.Holder.GlobalPosition);
            if (gap > 80f)
            {
                errors.Add($"felstone detached from carrier (gap {gap:F1})");
            }
        }

        for (int i = 0; i < _players.Count; i++)
        {
            if (_players[i].GlobalPosition.DistanceTo(_spawnPositions[i]) > 5f)
            {
                movedCount++;
            }
        }
        if (movedCount < _config.PlayerCount - 1)
        {
            errors.Add($"only {movedCount}/{_config.PlayerCount} contestants moved");
        }

        // Per-frame quality samples accumulated while the check ran: momentum
        // must respect the speed cap. (No interpenetration assertion: players
        // move through each other by design now.)
        if (_speedViolations > 0)
        {
            errors.Add($"{_speedViolations} speed-cap violations (velocity overshoot)");
        }

        foreach (string error in errors)
        {
            GD.PrintErr("PHYSICS CHECK FAIL: " + error);
        }
        GD.Print($"PHYSICS CHECK: {(errors.Count == 0 ? "PASS" : "FAIL")} " +
            $"(players={_config.PlayerCount}, moved={movedCount}/{_config.PlayerCount}, errors={errors.Count}, " +
            $"speedViolations={_speedViolations})");
        return errors.Count == 0;
    }

    private bool RunGameplay()
    {
        var errors = new List<string>();

        foreach (Player player in _players)
        {
            if (float.IsNaN(player.GlobalPosition.X) || float.IsNaN(player.GlobalPosition.Y))
            {
                errors.Add($"{player.PlayerName}: position is NaN");
            }
        }

        // The AI must actually play the map: pass the stone, resolve rounds,
        // and lose lives (bites or timeout burns).
        if (_stats.Passes < 1)
        {
            errors.Add($"AI never passed the felstone (passes={_stats.Passes})");
        }
        if (_stats.Bites < 2)
        {
            errors.Add($"rounds never resolved (life losses={_stats.Bites})");
        }
        if (_stats.RoundsCompleted < 2)
        {
            errors.Add($"too few completed rounds ({_stats.RoundsCompleted})");
        }
        if (_stats.ChargeResetViolations > 0)
        {
            errors.Add($"{_stats.ChargeResetViolations} rounds began with a stale KAMEHAME charge");
        }

        bool passed = errors.Count == 0;
        foreach (string error in errors)
        {
            GD.PrintErr("GAMEPLAY CHECK FAIL: " + error);
        }
        GD.Print($"GAMEPLAY CHECK: {(passed ? "PASS" : "FAIL")} " +
            $"(passes={_stats.Passes}, lifeLosses={_stats.Bites}, houndBites={_stats.HoundBites}, " +
            $"rounds={_stats.RoundsCompleted}, survivors={Survivors()}, difficulty={_config.Difficulty.Name})");
        return passed;
    }

    private bool RunCatch()
    {
        var errors = new List<string>();

        // The forced carrier must be CAUGHT: the hound converges on the
        // holding/kiting carrier and bites it — it does not loop forever.
        if (_stats.HoundBites < 1)
        {
            errors.Add($"the hound never caught the holding/kiting carrier (houndBites={_stats.HoundBites})");
        }

        bool passed = errors.Count == 0;
        foreach (string error in errors)
        {
            GD.PrintErr("CATCH CHECK FAIL: " + error);
        }
        GD.Print($"CATCH CHECK: {(passed ? "PASS" : "FAIL")} " +
            $"(houndBites={_stats.HoundBites}, passes={_stats.Passes}, rounds={_stats.RoundsCompleted})");
        return passed;
    }

    private int Survivors() => _players.Count(p => !p.Eliminated);
}