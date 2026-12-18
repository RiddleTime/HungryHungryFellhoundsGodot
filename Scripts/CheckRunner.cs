using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HungryHungryFellhounds;

/// Counters shared between the match (MatchSimulation) and the checks
/// (CheckRunner): one object, two readers/writers, no duplicated state.
public sealed class MatchStats
{
	public int Passes { get; set; }
	public int Bites { get; set; }
	// Real hound bites only (excludes the round-timeout "stone burn"): the
	// catch check asserts the hound actually CONVERGES on carriers instead
	// of looping around them until the timer fires.
	public int HoundBites { get; set; }
	public int RoundsCompleted { get; set; }
	public int DemoChecks { get; set; }
	public int DemoViolations { get; set; }
	// Rounds that began with a NON-fresh KAMEHAME charge: a bite ends the
	// round and ResetForRound must wipe it. The gameplay/demo checks assert 0.
	public int ChargeResetViolations { get; set; }
}

/// All headless self-checks (the CI gate) + the per-frame physics-quality
/// sampler + the demo training watchdog, in one place. Phase 3: this runs
/// AGAINST THE SIMULATION directly (stats + invariants read MatchSimulation
/// state; visibility read from the view adapters). Budgets/assertions are
/// unchanged (6 s / 30 s / 20 s / 40 s game time). Budgets are counted in
/// PHYSICS TICKS (true game time): headless pacing varies wildly per machine
/// (4.8 can tick SLOWER than real time), so wall-clock budgets under-advance
/// the sim and flake — tick counting is robust on every engine.
public sealed class CheckRunner(
	MatchSimulation sim,
	IReadOnlyList<PlayerView> playerViews,
	MatchConfig config,
	MatchStats stats,
	CliOptions cli,
	ReplayData? replay = null)
{
	// 6 s (was 3): the round now opens with a 3 s countdown where the AI
	// holds its spawn — the check needs play time AFTER the countdown.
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

	private readonly MatchSimulation _sim = sim;
	private readonly IReadOnlyList<PlayerView> _playerViews = playerViews;
	private readonly MatchConfig _config = config;
	private readonly MatchStats _stats = stats;
	private readonly List<Vector2> _spawnPositions = [];

	private readonly bool _checkPhysics = cli.CheckPhysics;
	private readonly bool _checkGameplay = cli.CheckGameplay;
	private readonly bool _checkCatch = cli.CheckCatch;
	private readonly bool _demoCheck = cli.DemoCheck;
	private readonly bool _anyCheck = cli.AnyCheck;

	/// The check's name for the CLI banner. A --replay run is the replay check.
	public string Label { get; } = replay is not null ? "replay" : LabelFor(cli);
	/// The check's game-time budget in seconds. The replay check's budget is the
	/// recorded duration plus slack (the re-run ends when the match ends).
	public float BudgetSeconds { get; } =
		replay is not null ? replay.DurationSeconds + 5f : BudgetFor(cli);
	/// The demo check runs the all-AI demo mode; the other checks run live play.
	public bool RunsInDemoMode => _demoCheck;

	// Physics-quality sampler state (sustained-overshoot streak).
	private int _speedViolations;
	private int _speedOverStreak;
	private int _speedPrints;

	private static string LabelFor(CliOptions cli)
	{
		if (cli.DemoCheck) return "demo";
		if (cli.CheckPhysics) return "physics";
		if (cli.CheckCatch) return "catch";
		if (cli.CheckGameplay) return "gameplay";
		return "";
	}

	private static float BudgetFor(CliOptions cli)
	{
		if (cli.DemoCheck) return DemoCheckSeconds;
		if (cli.CheckPhysics) return PhysicsCheckSeconds;
		if (cli.CheckCatch) return CatchCheckSeconds;
		if (cli.CheckGameplay) return GameplayCheckSeconds;
		return 0f;
	}

	/// Verbose pass log — physics/gameplay checks only.
	public void LogPass(int from, int to)
	{
		if (_checkPhysics || _checkGameplay)
		{
			GD.Print($"[pass #{_stats.Passes}] {_sim.Players[from].Name} -> {_sim.Players[to].Name} (hound retargets)");
		}
	}

	/// Remember where everyone spawned (the physics check asserts movement).
	public void RecordSpawnPositions()
	{
		_spawnPositions.Clear();
		foreach (SimPlayer player in _sim.Players)
		{
			_spawnPositions.Add(player.Position);
		}
	}

	// Game-time budget base: physics-tick counter (one count per _PhysicsProcess
	// tick while the sim runs — countdown + frozen beats included).
	private int _tickCount;

	/// Physics ticks per second — the SINGLE source for every tick-rate
	/// conversion in ENGINE code (task 0c6ddb): check budgets, replay
	/// seek/fast-forward, the HUD replay bar. Project setting (60 by default);
	/// the engine-free path (ReplayHarness.TickDt + the unit tests) keeps its
	/// own literal — Godot interop without the engine is a native access
	/// violation, not a catchable exception.
	public static int TicksPerSecond { get; } = ResolveTicksPerSecond();

	private static int ResolveTicksPerSecond()
	{
		int n = ProjectSettings.GetSetting("physics/2d/default_steps_per_second").AsInt32();
		return n > 0 ? n : 60;
	}

	/// A game-time budget in physics ticks — true simulation time, robust to
	/// headless frame pacing (Godot 4.8 headless can tick SLOWER than real
	/// time, so a wall-clock budget under-advances the sim and flakes).
	private static int TickBudget(float seconds) => (int)Math.Round(seconds * TicksPerSecond);

	/// Set by Main the moment a replay re-run leaves the Replay state (the
	/// match ended): the replay check then finishes at the TRUE end — a
	/// faithful re-run ends BEFORE the DurationSeconds+5 budget and the
	/// frozen sim would never burn it (no verdict printed).
	public bool ReplayMatchEnded { get; set; }

	/// Quit code when a check's game-time budget elapsed, else null.
	public int? TryFinish()
	{
		int ticks = _tickCount;
		if (replay is not null &&
			(ReplayMatchEnded || ticks >= TickBudget(replay.DurationSeconds + 5f)))
		{
			return RunReplay() ? 0 : 1;
		}
		if (_checkPhysics && ticks >= TickBudget(PhysicsCheckSeconds)) return RunPhysics() ? 0 : 1;
		if (_checkGameplay && ticks >= TickBudget(GameplayCheckSeconds)) return RunGameplay() ? 0 : 1;
		if (_checkCatch && ticks >= TickBudget(CatchCheckSeconds)) return RunCatch() ? 0 : 1;
		if (_demoCheck && ticks >= TickBudget(DemoCheckSeconds)) return RunDemo() ? 0 : 1;
		return null;
	}

	// ---------- Per-frame physics quality ----------

	/// Speed-cap sampler (sustained-overshoot streak). Reads the SIM's
	/// velocities. (No interpenetration check: contestants move THROUGH each
	/// other by design.) The cap only fails on SUSTAINED overshoot (>8
	/// consecutive ticks); a real momentum regression persists and trips the
	/// guard, while an engine transient self-heals and must not red the build.
	public void SamplePhysicsQuality()
	{
		_tickCount++; // Game-time budget base: one count per physics tick.
		bool overCap = false;
		foreach (SimPlayer player in _sim.Players)
		{
			if (player.Eliminated) continue;
			float max = Balance.PlayerSpeed * player.Profile.SpeedMult * 1.02f + 1f;
			if (player.Velocity.Length() > max)
			{
				overCap = true;
				ReportOverCap(player.Name, player.Velocity.Length(), max);
			}
		}
		float houndCap = _sim.HoundCurrentSpeed() * 1.02f + 1f;
		if (_sim.Hound.Velocity.Length() > houndCap)
		{
			overCap = true;
			ReportOverCap("hound", _sim.Hound.Velocity.Length(), houndCap);
		}

		if (overCap)
		{
			_speedOverStreak++;
			if (_speedOverStreak > 8) _speedViolations++;
		}
		else
		{
			_speedOverStreak = 0;
		}
	}

	/// Rate-limited over-cap diagnostic: prints at most 5 times, and only
	/// while the streak is <=8 (a real regression persists and trips the
	/// violation counter; an engine transient self-heals and must not spam).
	private void ReportOverCap(string who, float speed, float cap)
	{
		if (_speedOverStreak <= 8 && _speedPrints < 5)
		{
			_speedPrints++;
			GD.PrintErr($"[phys-quality] {who} speed {speed:F1} > cap {cap:F1} (streak {_speedOverStreak})");
		}
	}

	// ---------- Demo training watchdog ----------

	/// Once per second: verify every living contestant (and the hound) is
	/// present and inside the arena. Any escape counts as a violation.
	public void DemoWatchdogTick()
	{
		_stats.DemoChecks++;
		for (int i = 0; i < _sim.Players.Count; i++)
		{
			SimPlayer player = _sim.Players[i];
			if (player.Eliminated) continue;
			Vector2 pos = player.Position;
			if (float.IsNaN(pos.X) || float.IsNaN(pos.Y) ||
				!_sim.Arena.Bounds.Grow(2f).HasPoint(pos) || !_playerViews[i].Visible)
			{
				_stats.DemoViolations++;
				GD.PrintErr($"[demo watchdog] {player.Name} invalid state: pos={pos}, visible={_playerViews[i].Visible}");
			}
		}

		Vector2 houndPos = _sim.Hound.Position;
		if (float.IsNaN(houndPos.X) || float.IsNaN(houndPos.Y) ||
			!_sim.Arena.IsInsideOuter(houndPos, -2f))
		{
			_stats.DemoViolations++;
			GD.PrintErr($"[demo watchdog] felhound invalid state: pos={houndPos}");
		}

		if (_stats.DemoChecks % 10 == 0)
		{
			GD.Print($"[demo {_stats.DemoChecks}s] checks={_stats.DemoChecks}, violations={_stats.DemoViolations}, " +
				$"passes={_stats.Passes}, bites={_stats.Bites}, rounds={_stats.RoundsCompleted}, survivors={Survivors()}");
		}
	}

	// ---------- Round-start charge freshness ----------

	/// User invariant: a new round must start with a FRESH KAMEHAME charge.
	/// Any stale charge is counted and the gameplay/demo checks assert zero.
	public void NoteRoundStart()
	{
		if (!_anyCheck) return;
		if (_sim.Hound.ChargeMultiplier > 1.0f + 1e-4f)
		{
			_stats.ChargeResetViolations++;
			GD.PrintErr($"[charge-reset] a round began with a stale KAMEHAME " +
				$"charge (multiplier {_sim.Hound.ChargeMultiplier:0.000}, expected 1.000)");
		}
	}

	// ---------- The checks ----------

	private bool RunDemo()
	{
		var errors = new List<string>();

		if (_stats.DemoViolations > 0) errors.Add($"watchdog violations: {_stats.DemoViolations}");
		if (_stats.DemoChecks < 5) errors.Add($"too few watchdog ticks ({_stats.DemoChecks}) - demo never ran");
		if (_stats.Passes < 1) errors.Add("AI never passed the felstone in demo");
		if (_stats.RoundsCompleted < 1) errors.Add("no round completed in demo");
		if (_stats.ChargeResetViolations > 0)
			errors.Add($"{_stats.ChargeResetViolations} demo rounds began with a stale KAMEHAME charge");
		foreach (SimPlayer player in _sim.Players)
		{
			if (float.IsNaN(player.Position.X) || float.IsNaN(player.Position.Y))
				errors.Add($"{player.Name}: position is NaN");
		}

		bool passed = errors.Count == 0;
		foreach (string error in errors) GD.PrintErr("DEMO CHECK FAIL: " + error);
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

		for (int i = 0; i < _sim.Players.Count; i++)
		{
			SimPlayer player = _sim.Players[i];
			if (player.Eliminated) continue;
			if (!_playerViews[i].Visible)
				errors.Add($"{player.Name} disappeared (invisible while alive)");
			Vector2 pos = player.Position;
			if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
			{
				errors.Add($"{player.Name}: position is NaN");
				continue;
			}
			if (!_sim.Arena.Bounds.Grow(2f).HasPoint(pos))
				errors.Add($"{player.Name} left the arena at {pos}");
		}

		if (float.IsNaN(_sim.Hound.Position.X) || float.IsNaN(_sim.Hound.Position.Y))
			errors.Add("felhound position is NaN");
		// The hound may roam the band beyond the walls — contained by the OUTER
		// circle, not the player bounds (-2f = the old Grow(2) slack).
		if (!_sim.Arena.IsInsideOuter(_sim.Hound.Position, -2f))
			errors.Add($"felhound left the outer arena at {_sim.Hound.Position}");

		if (_sim.Stone.State == FelStoneState.Held && _sim.Stone.HolderIndex >= 0)
		{
			float gap = _sim.Stone.Position.DistanceTo(_sim.Players[_sim.Stone.HolderIndex].Position);
			if (gap > 80f) errors.Add($"felstone detached from carrier (gap {gap:F1})");
		}

		for (int i = 0; i < _sim.Players.Count; i++)
		{
			if (_sim.Players[i].Position.DistanceTo(_spawnPositions[i]) > 5f) movedCount++;
		}
		if (movedCount < _config.PlayerCount - 1)
			errors.Add($"only {movedCount}/{_config.PlayerCount} contestants moved");

		if (_speedViolations > 0)
			errors.Add($"{_speedViolations} speed-cap violations (velocity overshoot)");

		foreach (string error in errors) GD.PrintErr("PHYSICS CHECK FAIL: " + error);
		GD.Print($"PHYSICS CHECK: {(errors.Count == 0 ? "PASS" : "FAIL")} " +
			$"(players={_config.PlayerCount}, moved={movedCount}/{_config.PlayerCount}, errors={errors.Count}, " +
			$"speedViolations={_speedViolations})");
		return errors.Count == 0;
	}

	private bool RunGameplay()
	{
		var errors = new List<string>();

		foreach (SimPlayer player in _sim.Players)
		{
			if (float.IsNaN(player.Position.X) || float.IsNaN(player.Position.Y))
				errors.Add($"{player.Name}: position is NaN");
		}

		// The AI must actually play the map: pass the stone, resolve rounds,
		// and lose lives (bites or timeout burns).
		if (_stats.Passes < 1) errors.Add($"AI never passed the felstone (passes={_stats.Passes})");
		if (_stats.Bites < 2) errors.Add($"rounds never resolved (life losses={_stats.Bites})");
		if (_stats.RoundsCompleted < 2) errors.Add($"too few completed rounds ({_stats.RoundsCompleted})");
		if (_stats.ChargeResetViolations > 0)
			errors.Add($"{_stats.ChargeResetViolations} rounds began with a stale KAMEHAME charge");

		// Determinism gate (replay system Phase 3): re-run THIS match's recorded
		// commands in a FRESH sim instance and assert identical final stats — the
		// foundation of input-log replay (and the future netcode). If this ever
		// fails, the fallback is snapshot-stream recording (the plan's rejected
		// alternative). The FILE round-trip is verified too (save -> load ->
		// re-run), so the binary format is gated in CI, not just in memory.
		// The gate prints when it RUNS (start + result): CI greps for it —
		// silence means the recorder was never attached (regression 6debef4).
		if (_sim.Recorder is not null)
		{
			_sim.FinalizeStats();
			ReplayData data = _sim.Recorder.Build();
			GD.Print($"[determinism] gate running: players={data.PlayerCount}, seed={data.Seed}, " +
				$"ticks={data.RecordedTicks}, commands={data.Commands.Count} " +
				"(in-memory re-run + file round-trip)");
			int gateErrors = 0;
			foreach (string error in ReplayHarness.Verify(data))
			{
				errors.Add($"replay determinism: {error}");
				gateErrors++;
			}
			string temp = Path.Combine(Path.GetTempPath(), $"hhf-replay-check-{Guid.NewGuid():N}.bin");
			try
			{
				ReplayFile.SaveTo(data, temp);
				ReplayData? loaded = ReplayFile.Load(temp);
				if (loaded is null)
				{
					errors.Add("replay file round-trip: load failed");
					gateErrors++;
				}
				else
				{
					foreach (string error in ReplayHarness.Verify(loaded))
					{
						errors.Add($"replay file round-trip: {error}");
						gateErrors++;
					}
				}
			}
			finally
			{
				File.Delete(temp);
			}
			GD.Print($"[determinism] gate: {(gateErrors == 0 ? "PASS" : "FAIL")} ({gateErrors} mismatches)");
		}

		bool passed = errors.Count == 0;
		foreach (string error in errors) GD.PrintErr("GAMEPLAY CHECK FAIL: " + error);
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
			errors.Add($"the hound never caught the holding/kiting carrier (houndBites={_stats.HoundBites})");

		bool passed = errors.Count == 0;
		foreach (string error in errors) GD.PrintErr("CATCH CHECK FAIL: " + error);
		GD.Print($"CATCH CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(houndBites={_stats.HoundBites}, passes={_stats.Passes}, rounds={_stats.RoundsCompleted})");
		return passed;
	}

	// ---------- The replay check (--replay=PATH) ----------

	/// The headless re-run finished: compare its final stats against the
	/// recorded ones — exact ints, small-tolerance floats. PASS = the re-run
	/// reproduced the match (the input-log replay's verification).
	private bool RunReplay()
	{
		_sim.FinalizeStats();
		var errors = ReplayHarness.Compare(replay!, _sim);
		foreach (string error in errors) GD.PrintErr("REPLAY CHECK FAIL: " + error);
		bool passed = errors.Count == 0;
		string winner = replay!.WinnerIndex >= 0 && replay!.WinnerIndex < replay!.Names.Count
			? replay!.Names[replay!.WinnerIndex]
			: "none";
		GD.Print($"REPLAY CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(duration={replay!.DurationSeconds:F0}s, commands={replay!.Commands.Count}, " +
			$"players={replay!.PlayerCount}, winner={winner})");
		return passed;
	}

	private int Survivors() => _sim.Players.Count(p => !p.Eliminated);
}
