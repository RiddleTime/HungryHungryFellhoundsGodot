using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using Godot;
using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The pure-C# match engine: owns ALL gameplay state (contestants, hound,
/// felstone, arena geometry) and the match rules (round flow, movement, bite
/// detection via swept segment, pass execution, charge / pass-unleash). Ticked
/// by Tick(dt). NO Godot node APIs and NO GlobalPosition game logic live here —
/// Vector2 / Mathf / Color / Rect2 are value structs/helpers, so the math stays
/// planar. The view adapters read this state and render; Main orchestrates.
///
/// Movement is MANUAL integration (the handoff fact): there are no collision
/// bodies — contestants move THROUGH each other and containment is exact radial
/// projection — so the sim integrates position += velocity*dt directly (the old
/// MoveAndSlide solver never did anything here) and the physics-check speed cap
/// still holds (velocity is capped by MoveToward toward the steer target).
public sealed class MatchSimulation
{
	// Body radii (single source for sim math; the views render at these too).
	// Phase 8 OG-proportion resize: measured from the showcase (player health-bar
	// width ~84 px @1080p = unit diameter; arena lava blob ~1460 px wide ->
	// arena:player ~17.4:1). Our 560 px arena with 44 px players was ~12.7:1
	// (units too big); shrink by ~0.73 toward the OG ratio. Arena px size kept
	// (map size deferred per user). Hound/stone keep their relative sizes.
	public const float PlayerRadius = 16f;
	public const float HoundRadius = 19f;
	public const float StoneRadius = 10f;

	private readonly MatchConfig _config;
	private readonly MatchStats _stats;

	/// The AI brain for every AI contestant (pure C#; created once here).
	public PlayerBrain Brain { get; }

	public MatchSimulation(MatchConfig config, MatchStats stats)
	{
		_config = config;
		_stats = stats;
		Brain = new PlayerBrain(this);
	}

	/// The match's seeded RNG (owned by MatchConfig). Internal: PlayerBrain
	/// and the rules read it; the views never do.
	internal Random Rng => _config.Rng;

	public SimArena Arena { get; } = new SimArena();
	public List<SimPlayer> Players { get; } = [];
	public SimHound Hound { get; } = new SimHound();
	public SimStone Stone { get; } = new SimStone();

	public int Round { get; set; }
	public float RoundTimeLeft { get; set; }
	public Vector2 HoundSpawn { get; set; }

	/// Catch-check mode: force a DETERMINISTIC holder that HOLDS (never passes).
	/// Set by Main from CheckRunner.IsCatchCheck.
	public bool CatchCheckMode { get; set; }

	/// Teleport skill enabled (disabled in headless checks for determinism).
	public bool TeleportEnabled { get; set; } = true;

	/// Bite detection enabled. Suppressed during the victory beat (the match is
	/// decided, one survivor left) so the hound cannot eliminate the winner while
	/// the game runs its extra second — the winner's survival time then ends up
	/// strictly the longest. Reset true on every match reset.
	public bool BitesEnabled { get; set; } = true;

	/// Motion telemetry (Phase 7): capped ring buffer, CSV/JSONL export. OFF by
	/// default — set from Main's --telemetry[=path] flag; every record site is
	/// null-guarded so an off run pays one null check per tick, zero allocation.
	public MotionTelemetry? Telemetry { get; set; }

	/// Replay recorder (replay system Phase 1): records the HUMAN commands at
	/// the command seam (this queue). Null off — the solo human router feeds
	/// through EnqueueCommand, remote humans through ApplyInput; both filter
	/// IsHuman here, so AI commands are never recorded (the re-run re-decides
	/// them identically). Set by AppFlow at match start.
	public ReplayRecorder? Recorder { get; set; }

	/// Accumulated game time (seconds) since the match started — the telemetry
	/// time base (physics ticks are fixed-step, so this is deterministic).
	public float SimTime { get; set; }

	// ---------- Feedback events (Main subscribes for SFX / HUD / logs) ----------
	/// A pass executed: (thrower index, receiver index).
	public event Action<int, int>? Passed;
	/// The stone landed on a receiver: receiver index.
	public event Action<int>? Caught;
	/// A bite (or timeout burn): (victim index, reason label).
	public event Action<int, string>? Bitten;
	/// A teleport blinked: the departure spot.
	public event Action<Vector2>? Blinked;
	/// A human blink was denied by the cooldown: the blinker index.
	public event Action<int>? BlinkDenied;
	/// A human pass was denied by the cooldown: the thrower index (Main plays
	/// the rate-limited blip).
	public event Action<int>? PassDenied;

	// ---------- The command queue (Phase 1: every input is a PlayerCommand) ----------

	private readonly Queue<PlayerCommand> _commands = new();
	private Vector2[] _moveIntents = [];
	private long _tickIndex;

	/// The tick this process is on — commands are stamped with it.
	public long TickIndex => _tickIndex;

	/// Enqueue one player's command; the next Tick consumes it. Every input
	/// source (the human router, the AI brain, the network) goes through here.
	/// The replay recorder hooks here: human commands record, AI commands do
	/// not (the re-run re-decides them from the seeded RNG).
	public void EnqueueCommand(PlayerCommand command)
	{
		if (Recorder is not null
			&& command.PlayerIndex >= 0 && command.PlayerIndex < Players.Count
			&& Players[command.PlayerIndex].IsHuman)
		{
			Recorder.Record(command);
		}
		_commands.Enqueue(command);
	}

	/// The net seam (Phase 4): one player's command arriving from the network.
	/// The same queue, the same validation — WHO runs the sim (host vs solo)
	/// is the Authority flag below, not a new code path. Remote HUMAN commands
	/// record for replay too (the recorder hook below) — multiplayer replays
	/// need no further change.
	public void ApplyInput(int playerIndex, PlayerCommand command)
	{
		command.PlayerIndex = playerIndex;
		EnqueueCommand(command);
	}

	/// True when this process runs the match (solo play / the host). Clients
	/// set this false and predict + reconcile against host snapshots.
	public bool IsAuthority => _config.Authority;

	// ---------- Setup ----------

	public void AddPlayer(SimPlayer player) => Players.Add(player);

	/// Freeze / unfreeze the simulation (menu / round intro / the post-bite
	/// message beat). Eliminated players stay frozen; the hound follows.
	public void SetSimulationEnabled(bool enabled)
	{
		foreach (SimPlayer p in Players)
		{
			p.SimEnabled = enabled && !p.Eliminated;
		}
		Hound.SimEnabled = enabled;
	}

	/// Reset for a brand-new match: lives, holder flags, elimination, and the
	/// AI carry-over state (contestants persist across matches, so match #2+
	/// would otherwise start dirty — a stale think cadence / perception sample /
	/// release window changes the AI's decisions and its recorded replay can
	/// diverge from the seeded re-run).
	public void ResetMatch()
	{
		foreach (SimPlayer p in Players)
		{
			p.Lives = _config.StartingLives;
			p.IsHolder = false;
			p.ForceHold = false;
			p.Velocity = Vector2.Zero;
			p.SimEnabled = false;
			p.Eliminated = false;
			p.Stats.Reset();
			p.AiThink = 0f;
			p.LastDir = Vector2.Right;
			p.SeenHound = false;
			p.SeenHoundPos = Vector2.Zero;
			p.SeenHoundVel = Vector2.Zero;
			p.WasHolder = false;
			p.KiteSign = 1f;
			p.Fumble = 0f;
			p.ReleaseRolled = false;
			p.ReleasePending = false;
			p.ReleaseDelay = 0f;
		}
		_stats.Passes = 0;
		_stats.Bites = 0;
		_stats.HoundBites = 0;
		_stats.RoundsCompleted = 0;
		_stats.DemoChecks = 0;
		_stats.DemoViolations = 0;
		BitesEnabled = true; // fresh match: bites active again
		Round = 0;
	}

	/// Close every hold in progress into the longest/total accumulators — called
	/// at match end (the last carrier's carry must count; the sim freezes at
	/// game-over so no further ticks accumulate it).
	public void FinalizeStats()
	{
		foreach (SimPlayer p in Players)
		{
			p.Stats.FlushHold();
		}
	}

	// ---------- The net seam ----------

	/// Build a serializable snapshot of the current match state (Phase 4 net
	/// seam): player transforms, holder, hound position/velocity, round state.
	/// The host broadcasts these (~30 Hz, delta-encoded); clients reconcile
	/// their own player and interpolate everyone else against them.
	public SimSnapshot Snapshot()
	{
		var snapshot = new SimSnapshot
		{
			Tick = _tickIndex,
			SimTime = SimTime,
			Round = Round,
			RoundTimeLeft = RoundTimeLeft,
			HoundPosition = Hound.Position,
			HoundVelocity = Hound.Velocity,
			HoundHeading = Hound.Heading,
			HoundHasHeading = Hound.HasHeading,
			HoundSimEnabled = Hound.SimEnabled,
			StoneState = Stone.State,
			StoneHolderIndex = Stone.HolderIndex,
			StoneVisible = Stone.Visible,
			StonePosition = Stone.Position,
			Contestants = new SimPlayerSnapshot[Players.Count],
		};
		for (int i = 0; i < Players.Count; i++)
		{
			SimPlayer p = Players[i];
			snapshot.Contestants[i] = new SimPlayerSnapshot
			{
				Index = p.Index,
				Position = p.Position,
				Velocity = p.Velocity,
				Lives = p.Lives,
				IsHolder = p.IsHolder,
				Eliminated = p.Eliminated,
			};
		}
		return snapshot;
	}

	/// Start a round: reposition survivors, reset the hound + charges, hide the
	/// stone, clear the target. The countdown / bite-message beats are Main's
	/// orchestration; this is the gameplay reset.
	public void StartRound()
	{
		Round++;
		RoundTimeLeft = _config.RoundTimeLimit;

		foreach (SimPlayer p in Players)
		{
			p.SimEnabled = !p.Eliminated;
			p.HoldPosition = !p.IsHuman;   // AI holds its spawn during the countdown
			p.PassCooldown = 0f;           // fresh round: no leftover cooldown
			p.TeleportCooldown = 0f;
		}
		Hound.SimEnabled = false; // the hound waits until GO

		// Reposition survivors: clear of walls, rivals, and the hound's spawn.
		var spawnRect = Arena.Bounds.Grow(-90f);
		var placed = new List<Vector2>();
		foreach (SimPlayer p in Players)
		{
			if (p.Eliminated)
			{
				continue;
			}
			p.Position = SampleSpawnPoint(spawnRect, placed, 80f, HoundSpawn, 160f);
			p.Velocity = Vector2.Zero;
			placed.Add(p.Position);
		}

		Hound.Position = HoundSpawn;
		Hound.Velocity = Vector2.Zero;
		ResetHoundForRound();

		// The stone stays hidden until GO, and there is no carrier yet.
		Stone.Visible = false;
		Hound.TargetIndex = -1;
		// A fresh round carries no stone: clear any stale holder/target from
		// the previous match/round — TickStone reads them EVERY tick (even
		// during the countdown), so a stale index from a bigger roster would
		// crash the first tick of a smaller one (replay -> smaller demo).
		Stone.State = FelStoneState.Held;
		Stone.HolderIndex = -1;
		Stone.FlyTargetIndex = -1;
	}

	private void ResetHoundForRound()
	{
		Hound.RoundTime = 0f;
		Hound.BaseRoundSpeed =
			(HoundSpeed + Mathf.Max(0, Round - 1) * HoundPerRoundGain) * _config.Difficulty.HoundSpeedMult;
		Hound.HasHeading = false;          // face the ball on the first active tick
		Hound.UnleashTimer = 0f;           // fresh round: no active pass-unleash
		ResetCharge();
	}

	/// Reset the KAMEHAME-HAAA HOLD charge: a fresh calm before the next build
	/// (called on every catch; StartRound calls it per round). The pass-unleash
	/// is NOT reset here — it decays on its own timer.
	public void ResetCharge()
	{
		Hound.ChargeDelay = ChargeDelay;
		Hound.ChargeBonus = 0f;
		Hound.CurrentSpeed = HoundCurrentSpeed();
	}

	/// GO! — reveal a random carrier among the survivors, hand them the stone,
	/// and start the hound. Catch-check mode forces the deterministic holder.
	public void BeginPlay()
	{
		var survivors = Players.Where(p => !p.Eliminated).ToList();
		SimPlayer holder = CatchCheckMode
			? survivors[0]
			: survivors[Rng.Next(survivors.Count)];

		foreach (SimPlayer p in Players)
		{
			p.IsHolder = false;
			p.HoldPosition = false;
			p.ForceHold = CatchCheckMode && ReferenceEquals(p, holder);
		}
		holder.IsHolder = true;
		Hound.TargetIndex = holder.Index;
		AttachStone(holder);
		Hound.SimEnabled = true;
	}

	private void AttachStone(SimPlayer holder)
	{
		Stone.State = FelStoneState.Held;
		Stone.HolderIndex = holder.Index;
		Stone.FlyTargetIndex = -1;
		Stone.Visible = true;
		// The held stone sits at the carrier's CENTER — set it HERE, not only
		// via TickStone's per-tick update: the GO tick reads Stone.Position
		// BEFORE TickStone runs (TickHound aims at it, and a same-tick pass
		// launches FlyFrom it), so a stale position (match-1 leftover / the
		// default origin) would mis-aim the hound for that tick — and a match
		// re-run in a fresh sim could never reproduce it.
		Stone.Position = holder.Position;
	}

	// ---------- The hot potato ----------

	/// Can this contestant pass right now? (state / holder / cooldown gates).
	public bool CanPass(int fromIndex)
	{
		SimPlayer from = Players[fromIndex];
		return Stone.State == FelStoneState.Held
			&& Stone.HolderIndex == fromIndex
			&& from.PassCooldown <= 0f;
	}

	/// AI pass-target choice: blends "nearest to me" (safe hand-off) with
	/// "farthest from the hound" (best sling geometry), weighted by smarts.
	public int ChoosePassTarget(int fromIndex)
	{
		float smarts = Players[fromIndex].Profile.TargetSmarts;
		int best = -1;
		double bestScore = double.NegativeInfinity;
		foreach (SimPlayer candidate in Players)
		{
			if (candidate.Index == fromIndex || candidate.Eliminated)
			{
				continue;
			}
			double houndDist = Hound.Position.DistanceTo(candidate.Position);
			double fromDist = Players[fromIndex].Position.DistanceTo(candidate.Position);
			double score = smarts * houndDist - (1f - smarts) * fromDist;
			if (score > bestScore)
			{
				bestScore = score;
				best = candidate.Index;
			}
		}
		return best;
	}

	/// Human pass aim: the contestant closest to the cursor. Passer and
	/// eliminated excluded; falls back to the calculated choice if nobody else.
	public int ChooseTargetAtCursor(int fromIndex, Vector2 cursor)
	{
		int best = -1;
		float bestDist = float.MaxValue;
		foreach (SimPlayer candidate in Players)
		{
			if (candidate.Index == fromIndex || candidate.Eliminated)
			{
				continue;
			}
			float d = candidate.Position.DistanceTo(cursor);
			if (d < bestDist)
			{
				bestDist = d;
				best = candidate.Index;
			}
		}
		return best < 0 ? ChoosePassTarget(fromIndex) : best;
	}

	/// Execute a pass: the stone flies to the receiver and the hound retargets
	/// THE MOMENT the stone leaves a hand (the sling). Raises Passed.
	/// OG-fidelity (--instant-pass): the stone transfers INSTANTLY (the OG item
	/// swap — no flight), per the recovered map data.
	public void ExecutePass(int fromIndex, int targetIndex)
	{
		SimPlayer from = Players[fromIndex];
		SimPlayer target = Players[targetIndex];

		from.IsHolder = false;
		Hound.TargetIndex = targetIndex;

		if (_config.InstantPass)
		{
			// Instant swap: the stone is held by the receiver at once.
			Stone.State = FelStoneState.Held;
			Stone.HolderIndex = targetIndex;
			Stone.FlyTargetIndex = -1;
			Stone.Visible = true;
			Stone.Position = target.Position;
			target.IsHolder = true;
			ReactToRedirect();
			ResetCharge(); // the OG burst lands on the pass; fresh calm here
		}
		else
		{
			Stone.State = FelStoneState.Flying;
			Stone.HolderIndex = -1;
			Stone.FlyTargetIndex = targetIndex;
			Stone.FlyFrom = Stone.Position;
			Stone.FlyDist = Mathf.Max(1f, Stone.FlyFrom.DistanceTo(target.Position));
			Stone.FlyT = 0f;
			// Constant-speed throw: the committed flight time is distance / speed. The
			// speed is ONE fixed constant above the hound's Kamehameha peak, so the stone
			// always outruns the hound. The human-reaction wind-up (the difficulty's
			// ReactionTime) is a beat of give before launch — players get time to react.
			Stone.FlyDuration = Stone.FlyDist / StoneFlySpeed;
			Stone.FlyReaction = _config.Difficulty.ReactionTime;
			ReactToRedirect();
		}

		_stats.Passes++;
		// Per-contestant stats: the throw counts, the hold in progress closes,
		// and a throw launched while the hound is on the thrower's heels is a
		// SLING KILL (the pass redirects the hound — its pursuit is killed).
		from.Stats.Passes++;
		from.Stats.FlushHold();
		if (Hound.Position.DistanceTo(from.Position) <= SlingKillRange)
		{
			from.Stats.SlingKills++;
		}
		from.PassCooldown = PassCooldownSeconds;
		Telemetry?.RecordEvent("pass", fromIndex, targetIndex);
		Passed?.Invoke(fromIndex, targetIndex);
		if (_config.InstantPass)
		{
			target.Stats.Catches++; // the OG item swap lands the stone at once
			Caught?.Invoke(targetIndex);
		}
	}

	/// The sling: the pass UNLEASHES the hound — charge spent, speed spikes to
	/// ×2.00 toward the new carrier, ramps down over UnleashDuration. NO instant
	/// rotation (user): the hound keeps its heading and CARVES toward the new
	/// carrier like any other redirect — how well it is already aimed decides
	/// how much of the burst survives the turn-speed bleed (TurnSlip).
	private void ReactToRedirect()
	{
		Hound.ChargeBonus = 0f;
		Hound.UnleashTimer = UnleashDuration;
		Telemetry?.RecordEvent("charge", Hound.TargetIndex, 0); // the spike arms here
	}

	// ---------- Teleport ----------

	/// Human teleport attempt: gated by state/cooldown. Returns true if the
	/// blink fired, false if denied (Main plays the rate-limited blip).
	public bool TryHumanTeleport(int index, Vector2 destination)
	{
		SimPlayer p = Players[index];
		if (p.Eliminated || !p.SimEnabled || !TeleportEnabled || p.TeleportCooldown > 0f)
		{
			BlinkDenied?.Invoke(index);
			return false;
		}
		DoTeleport(p, destination);
		return true;
	}

	internal void DoTeleport(SimPlayer p, Vector2 destination)
	{
		Vector2 target = Arena.ClampToPlayCircle(destination, PlayerRadius);
		p.EchoPos = p.Position;
		p.EchoTimer = EchoTime;
		p.Position = target;
		p.TeleportCooldown = TeleportCooldownSeconds;
		Telemetry?.RecordEvent("blink", p.Index, 0);
		p.Stats.Blinks++;
		Blinked?.Invoke(p.EchoPos);
	}

	// ---------- The tick ----------

	/// One gameplay step: consume the queued commands, move everyone (manual
	/// integration + containment), run the hound's charge/carve, fly the stone,
	/// detect bites, tick timers.
	///
	/// Bite detection and the round timer run ONLY during live play (the hound
	/// active) — matching the old Main, whose bite/timeout checks sit in the
	/// Playing/Demo branch AFTER the countdown and bite-message branches (which
	/// break out first). The countdown and the frozen bite-message beat keep the
	/// hound inactive, so nobody is re-bitten and the timer does not burn.
	public void Tick(float dt)
	{
		SimTime += dt;
		_tickIndex++;

		// Consume the commands queued before this tick (human input enqueued
		// between frames): discrete requests execute NOW — the old Main applied
		// them between frames, so this is the identical point — and the move
		// vectors become this tick's steering intents.
		Vector2[] moveIntents = ConsumeQueuedCommands();

		TickPlayers(dt, moveIntents);
		TickHound(dt);
		TickStone(dt);

		// Live-play stat accumulation: alive time + the hold in progress. Gated
		// on the hound being active so the 3-2-1 countdown and the frozen
		// post-bite message beat do NOT count (user: exclude the intro countdown).
		if (Hound.SimEnabled)
		{
			foreach (SimPlayer p in Players)
			{
				if (!p.Eliminated)
				{
					p.Stats.AliveSeconds += dt;
				}
				if (Stone.State == FelStoneState.Held && Stone.HolderIndex == p.Index)
				{
					p.Stats.CurrentHold += dt;
				}
			}
		}

		Telemetry?.RecordTick(SimTime, Round, Hound, Stone, Players);

		if (!Hound.SimEnabled || !BitesEnabled)
		{
			return; // countdown / frozen beat / victory beat: no bites, no timer burn
		}

		DetectBites();

		// The round timer only exists when a limit is set (the headless-check
		// accelerator). Normal play is last-man-standing: no timer burn.
		if (_config.RoundTimeLimit > 0f)
		{
			RoundTimeLeft -= dt;
		}
	}

	// ---------- Command consumption ----------

	/// ONE dispatch point (task 8b5b4b): a command's pass / blink requests
	/// execute immediately (the sim validates them — holder / cooldown gates).
	/// The THREE drains below keep their exact ordering (tick-start / inside
	/// Steer / per-AI-iteration) — do NOT collapse them into one point (the
	/// seeded numbers drift; Phase 1 note).
	private void Dispatch(PlayerCommand cmd)
	{
		if (cmd.PassRequested)
		{
			ExecutePassRequest(cmd);
		}
		if (cmd.BlinkRequested)
		{
			ExecuteBlinkRequest(cmd);
		}
	}

	/// Foreign commands a filtered drain could not consume (task 8b5b4b):
	/// NON-destructive staging — re-processed at the NEXT tick's start drain,
	/// oldest first. Never happens by construction today (each drain point
	/// consumes its own player's commands); the counter + assert make a future
	/// ordering bug (e.g. netcode enqueueing mid-tick) loud, not silent.
	private readonly List<PlayerCommand> _stashedForeign = [];

	/// How many foreign commands were staged (0 = the ordering contract holds).
	public int ForeignCommandsStashed { get; private set; }

	private void StashForeign(PlayerCommand cmd)
	{
		ForeignCommandsStashed++;
		Debug.WriteLine($"[sim] foreign command stashed (player {cmd.PlayerIndex}, tick {cmd.Tick})");
		Debug.Assert(false, "foreign command met mid-drain — command ordering bug");
		_stashedForeign.Add(cmd);
	}

	/// Drain everything queued before the tick (plus anything staged foreign by
	/// a previous tick's filtered drain). Pass / blink requests execute
	/// immediately (the old Main's between-frame application point); move
	/// vectors are collected as this tick's steering intents (last wins).
	private Vector2[] ConsumeQueuedCommands()
	{
		if (_moveIntents.Length != Players.Count)
		{
			_moveIntents = new Vector2[Players.Count];
		}
		for (int i = 0; i < _moveIntents.Length; i++)
		{
			_moveIntents[i] = Vector2.Zero;
		}
		// Stashed commands first (older than this tick's queue; a newer queued
		// move for the same player wins the last-wins intent).
		for (int i = 0; i < _stashedForeign.Count; i++)
		{
			ProcessQueued(_stashedForeign[i]);
		}
		_stashedForeign.Clear();
		while (_commands.Count > 0)
		{
			ProcessQueued(_commands.Dequeue());
		}
		return _moveIntents;
	}

	private void ProcessQueued(PlayerCommand cmd)
	{
		if (cmd.PlayerIndex < 0 || cmd.PlayerIndex >= Players.Count)
		{
			return; // stale / unknown player: drop (last-resort — Load validates)
		}
		Dispatch(cmd);
		_moveIntents[cmd.PlayerIndex] = cmd.Move;
	}

	/// Execute this contestant's queued pass / blink requests. Called from
	/// PlayerBrain.Steer at the exact point the old code fired skills inline
	/// (after the release decision, before the steer computation reads the
	/// post-skill state) — the ordering stays behavior-identical.
	internal void ConsumeSkillCommands(int index)
	{
		while (_commands.Count > 0)
		{
			PlayerCommand cmd = _commands.Dequeue();
			if (cmd.PlayerIndex != index)
			{
				StashForeign(cmd); // non-destructive: next tick re-processes it
				continue;
			}
			Dispatch(cmd);
		}
	}

	/// Drain this contestant's move command (the AI brain's steer decision).
	internal Vector2 ConsumeMoveCommand(int index)
	{
		Vector2 move = Vector2.Zero;
		bool found = false;
		while (_commands.Count > 0)
		{
			PlayerCommand cmd = _commands.Dequeue();
			if (cmd.PlayerIndex != index)
			{
				StashForeign(cmd); // non-destructive: next tick re-processes it
				continue;
			}
			Dispatch(cmd);
			move = cmd.Move;
			found = true;
		}
		return found ? move : Vector2.Zero;
	}

	/// A queued pass request: validate (holder / cooldown gates) and execute.
	/// The aim point decides the receiver for humans; the calculated choice for
	/// AI. A cooldown denial raises PassDenied (Main plays the rate-limited
	/// blip for humans).
	private void ExecutePassRequest(PlayerCommand cmd)
	{
		int from = cmd.PlayerIndex;
		SimPlayer thrower = Players[from];
		if (Stone.State != FelStoneState.Held || Stone.HolderIndex != from)
		{
			return;
		}
		if (thrower.PassCooldown > 0f)
		{
			if (thrower.IsHuman)
			{
				PassDenied?.Invoke(from);
			}
			return;
		}
		int target = thrower.IsHuman
			? ChooseTargetAtCursor(from, cmd.AimPoint)
			: ChoosePassTarget(from);
		if (target < 0)
		{
			return;
		}
		ExecutePass(from, target);
	}

	/// A queued blink request: humans go through the gated entry (cooldown /
	/// denied feedback); the AI's emergency reflex goes straight through (its
	/// gates were already checked when the brain decided).
	private void ExecuteBlinkRequest(PlayerCommand cmd)
	{
		int index = cmd.PlayerIndex;
		SimPlayer p = Players[index];
		if (p.IsHuman)
		{
			TryHumanTeleport(index, cmd.BlinkDestination);
		}
		else
		{
			DoTeleport(p, cmd.BlinkDestination);
		}
	}

	private void TickPlayers(float dt, Vector2[] moveIntents)
	{
		foreach (SimPlayer p in Players)
		{
			if (p.Eliminated || !p.SimEnabled)
			{
				p.Velocity = Vector2.Zero;
				continue;
			}

			if (p.PassCooldown > 0f)
			{
				p.PassCooldown = Mathf.Max(0f, p.PassCooldown - dt);
			}
			if (p.TeleportCooldown > 0f)
			{
				p.TeleportCooldown = Mathf.Max(0f, p.TeleportCooldown - dt);
			}
			if (p.EchoTimer > 0f)
			{
				p.EchoTimer = Mathf.Max(0f, p.EchoTimer - dt);
			}
			if (p.Flash > 0f)
			{
				p.Flash -= dt;
			}

			// Catch detection (kite-charge-release loop): pick the circle
			// direction for this hold; clear the release state on stone changes.
			if (p.IsHolder && !p.WasHolder)
			{
				p.WasHolder = true;
				p.ReleaseRolled = false;
				p.Fumble = 0f;
				Brain.PickKiteDirection(p);
			}
			else if (!p.IsHolder)
			{
				p.WasHolder = false;
				p.ReleaseRolled = false;
				p.Fumble = 0f;
			}

			Vector2 direction = p.IsHuman
				? moveIntents[p.Index]
				: SteerAi(p, dt);
			p.LastSteer = direction;

			// Acceleration-limited movement (manual integration): velocity
			// approaches the steer target instead of snapping — momentum feel,
			// and it keeps the per-frame speed cap a hard bound.
			p.Velocity = p.Velocity.MoveToward(
				direction * (PlayerSpeed * p.Profile.SpeedMult), PlayerAcceleration * dt);
			p.Position += p.Velocity * dt;
			Arena.ContainPlayer(p, PlayerRadius);
			ContainmentWatchdog(p);
		}
	}

	/// AI steering: the brain decides AND emits its commands (move + skills)
	/// into the queue; the skills execute at the brain's own decision point
	/// (inside Steer) and the move is consumed here — the exact ordering the
	/// old inline calls had.
	private Vector2 SteerAi(SimPlayer p, float dt)
	{
		Brain.Steer(p, dt);
		return ConsumeMoveCommand(p.Index);
	}

	private void TickHound(float dt)
	{
		bool chasing = Hound.TargetIndex >= 0 && !Players[Hound.TargetIndex].Eliminated;

		if (!Hound.SimEnabled)
		{
			Hound.Velocity = Vector2.Zero;
			return;
		}

		Hound.PrevPosition = Hound.Position; // the swept-bite segment start
		Hound.RoundTime += dt;
		UpdateCharge(dt);
		if (Hound.UnleashTimer > 0f)
		{
			Hound.UnleashTimer = Mathf.Max(0f, Hound.UnleashTimer - dt);
		}

		if (chasing)
		{
			// The hound aims at the BALL (the stone), not the holder's body.
			Vector2 ball = Stone.Position;
			// The held stone sits at the carrier's center; aim with a small
			// velocity lead so the committed chase CONVERGES on kiting carriers —
			// pure pursuit stalls on circling targets (the catch-check gate).
			if (Stone.State == FelStoneState.Held && Stone.HolderIndex >= 0)
			{
				ball += Players[Stone.HolderIndex].Velocity * AimLeadTime;
			}
			Vector2 to = ball - Hound.Position;

			if (to.LengthSquared() > 1f)
			{
				// Rate-limited carve: the heading turns toward the ball (a few
				// degrees off it, the effective kite) so circling contestants can
				// kite it. Turn rate scales with speed to cap the turn radius.
				// OG-fidelity profile: no kite offset (straight committed chase).
				float kite = EffectiveKiteDegrees;
				float desired = to.Angle() + Mathf.DegToRad(kite);
				if (!Hound.HasHeading)
				{
					Hound.Heading = desired;
					Hound.HasHeading = true;
				}
				else
				{
					float before = Hound.Heading;
					Hound.Heading = CarveHeading(Hound.Heading, desired, HoundCurrentSpeed(), dt);
					// Turn slip (user): rotating scrubs speed — the dog on a slippery
					// floor. The better aimed at the ball, the smaller the turn and
					// the less speed lost; the KAMEHAMEHA burst is grip (slip scaled
					// down while it runs).
					float turn = Mathf.Abs(Mathf.Wrap(Hound.Heading - before, -Mathf.Pi, Mathf.Pi));
					if (turn > 0f)
					{
						float slip = Hound.UnleashTimer > 0f
							? TurnSlip * TurnGripScale
							: TurnSlip;
						Hound.CurrentSpeed = Mathf.Max(
							Hound.CurrentSpeed * (1f - slip * turn),
							HoundCurrentSpeed() * TurnSlipFloor);
					}
				}
			}

			// Speed ramps toward the target: charge-scaled ramp (slow "ice" when
			// uncharged -> SnapAcceleration as the charge builds; fast while the
			// burst is active). MoveToward never overshoots the cap on the way up.
			float accel = Hound.UnleashTimer > 0f
				? SnapAcceleration
				: Mathf.Lerp(IceAccel, SnapAcceleration, Hound.ChargeBonus / MaxChargeBonus);
			Hound.CurrentSpeed = Mathf.MoveToward(Hound.CurrentSpeed, HoundCurrentSpeed(), accel * dt);
			Hound.Velocity = new Vector2(Mathf.Cos(Hound.Heading), Mathf.Sin(Hound.Heading)) * Hound.CurrentSpeed;
		}
		else
		{
			Hound.Velocity = Vector2.Zero;
			Hound.CurrentSpeed = 0f;
		}

		Hound.Position += Hound.Velocity * dt;
		Arena.ContainHound(Hound, HoundRadius);
	}

	private void TickStone(float dt)
	{
		switch (Stone.State)
		{
			case FelStoneState.Held:
				if (Stone.HolderIndex >= 0)
				{
					SimPlayer holder = Players[Stone.HolderIndex];
					// Carried at the carrier's CENTER (item-on-unit, like the OG) —
					// no forward offset.
					Stone.Position = holder.Position;
				}
				break;

			case FelStoneState.Flying:
				// Constant-speed throw at StoneFlySpeed — ONE fixed constant above the
				// hound's Kamehameha peak, so it always outruns the hound. First a
				// human-reaction wind-up (the stone waits at the thrower for the
				// difficulty's ReactionTime — players get a beat to react), then it flies
				// at constant speed toward the receiver's CURRENT position (correct
				// heading, slight arc). Lands on proximity / gone / committed duration.
				SimPlayer rec = Players[Stone.FlyTargetIndex];
				if (Stone.FlyReaction > 0f)
				{
					Stone.FlyReaction -= dt; // wind-up: no movement yet
					break;
				}
				Vector2 toward = rec.Position - Stone.Position;
				if (toward.LengthSquared() > 1f)
				{
					Stone.Position += toward.Normalized() * StoneFlySpeed * dt;
				}
				Stone.FlyT += dt;
				if (Stone.Position.DistanceTo(rec.Position) <= StoneCatchRadius
					|| rec.Eliminated
					|| Stone.FlyT >= Stone.FlyDuration)
				{
					OnStoneArrived();
				}
				break;
		}
	}

	// ONE fixed throw speed for every round/throw, set ABOVE the hound's Kamehameha
	// peak (hound base ×2.15 ≈ 666-766 px/s in round 1) so the stone always outruns
	// the hound — even the ×2 burst. Fixed constant (not hound-derived): very long
	// late rounds could briefly match it, per the chosen model.
	private const float StoneFlySpeed = 800f;    // constant throw speed px/s
	private const float StoneCatchRadius = 30f;  // landing proximity (stone 10 + player 16 ≈ 26, a little slack)
	private const float AimLeadTime = 0.09f;     // aim lead on a HELD stone (~25 px at player speed) — keeps the
	                                            // committed chase converging on kiters (pure pursuit stalls)

	private void OnStoneArrived()
	{
		int receiver = Stone.FlyTargetIndex;
		if (receiver < 0 || Players[receiver].Eliminated)
		{
			// No valid receiver: hand the stone to a random survivor.
			var survivors = Players.Where(p => !p.Eliminated).ToList();
			receiver = survivors.Count > 0
				? survivors[Rng.Next(survivors.Count)].Index
				: Players[0].Index;
		}

		Players[receiver].IsHolder = true;
		Players[receiver].Stats.Catches++;
		AttachStone(Players[receiver]);
		Hound.TargetIndex = receiver;
		ResetCharge(); // fresh KAMEHAME-HAAA calm on every catch
		Telemetry?.RecordEvent("catch", receiver, 0);
		Caught?.Invoke(receiver);
	}

	// ---------- Bite detection ----------

	/// A bite (or the round-timeout "stone burn"): the carrier loses a life.
	/// Swept segment test so 50x-speed hounds can't tunnel past the carrier.
	private void DetectBites()
	{
		if (Stone.State != FelStoneState.Held || Stone.HolderIndex < 0)
		{
			return;
		}
		SimPlayer carrier = Players[Stone.HolderIndex];

		if (HoundBites(carrier))
		{
			_stats.HoundBites++;
			Bite(carrier, "was bitten");
		}
		else if (_config.RoundTimeLimit > 0f && RoundTimeLeft <= 0f)
		{
			// Anti-idle rule — only when a round limit is set.
			Bite(carrier, "was burned by the stone (timeout)");
		}
	}

	/// True when the hound is biting `contestant` right now (swept segment from
	/// the hound's previous position to its current position).
	public bool HoundBites(SimPlayer contestant)
	{
		if (Hound.TargetIndex != contestant.Index || contestant.Eliminated)
		{
			return false;
		}
		Vector2 a = Hound.PrevPosition;
		Vector2 ab = Hound.Position - a;
		float t = ab.LengthSquared() > 0.0001f
			? Mathf.Clamp((contestant.Position - a).Dot(ab) / ab.LengthSquared(), 0f, 1f)
			: 0f;
		Vector2 closest = a + ab * t;
		return contestant.Position.DistanceTo(closest) <= HoundRadius + PlayerRadius;
	}

	private void Bite(SimPlayer victim, string reason)
	{
		_stats.Bites++;
		_stats.RoundsCompleted++;
		victim.Stats.FlushHold(); // the hold dies with the bite
		victim.Flash = 0.35f; // red flash feedback (view reads it)
		victim.Lives--;
		victim.IsHolder = false;

		if (victim.Lives <= 0)
		{
			victim.Eliminated = true;
			victim.Velocity = Vector2.Zero;
		}
		Telemetry?.RecordEvent("bite", victim.Index, 0);
		Bitten?.Invoke(victim.Index, reason);
	}

	// ---------- Charge ----------

	private void UpdateCharge(float dt)
	{
		if (Stone.State != FelStoneState.Held)
		{
			return; // in flight the charge holds its value
		}
		if (Hound.ChargeDelay > 0f)
		{
			Hound.ChargeDelay -= dt;
			if (Hound.ChargeDelay > 0f)
			{
				return; // still in the calm
			}
		}
		Hound.ChargeBonus = Mathf.Min(MaxChargeBonus, Hound.ChargeBonus + ChargeRate * dt);
	}

	public float HoundCurrentSpeed() =>
		(Hound.BaseRoundSpeed + Hound.RoundTime * HoundInRoundRamp) * Hound.ChargeMultiplier;

	/// The effective kite offset (task 8c922d): OG-fidelity runs a straight
	/// committed chase (no kite); the legacy drifting carve kites by
	/// KiteOffsetDegrees. The hound tick AND the demo arc preview read this ONE
	/// source — the preview can't lie about the carve it shows.
	public float EffectiveKiteDegrees => _config.OgFidelity ? 0f : KiteOffsetDegrees;

	/// Per-round hound pursuit mode. Fixed choice from the CLI/config wins; Mix
	/// rolls per round with weights by difficulty. Lives HERE (not in AppFlow)
	/// so the live flow AND the replay harness share ONE implementation — the
	/// roll draws the match RNG, so a forked copy would break replay
	/// determinism.
	public HoundMode ResolveHoundMode()
	{
		if (_config.HoundModeChoice != HoundMode.Mix)
		{
			return _config.HoundModeChoice;
		}
		double roll = Rng.NextDouble();
		if (_config.Difficulty.HoundSpeedMult < 0.9f)
		{
			return roll < 0.8 ? HoundMode.Seek : HoundMode.Intercept;
		}
		if (_config.Difficulty.HoundSpeedMult > 1.05f)
		{
			return roll < 0.25 ? HoundMode.Seek : (roll < 0.65 ? HoundMode.Intercept : HoundMode.CutOff);
		}
		return roll < 0.4 ? HoundMode.Seek : (roll < 0.8 ? HoundMode.Intercept : HoundMode.CutOff);
	}

	/// The committed-chase carve: turn `heading` toward `desired` at a rate that
	/// caps the turn radius (speed / MaxTurnRadius, floored at MinTurnRate). ONE
	/// shared implementation — the sim's hound tick, the demo arc preview, and
	/// the menu attract chase all run this, so the chase never forks into
	/// duplicate turn math.
	public static float CarveHeading(float heading, float desired, float speed, float dt)
	{
		float turnRate = Mathf.Max(MinTurnRate, speed / MaxTurnRadius);
		float diff = Mathf.Wrap(desired - heading, -Mathf.Pi, Mathf.Pi);
		return heading + Mathf.Clamp(diff, -turnRate * dt, turnRate * dt);
	}

	// ---------- Spawn sampling ----------

	private Vector2 SampleSpawnPoint(Rect2 area, List<Vector2> placed, float minPlayerDistance, Vector2 houndSpawn, float minHoundDistance)
	{
		for (int attempt = 0; attempt < 80; attempt++)
		{
			Vector2 candidate = new Vector2(
				(float)(Rng.NextDouble() * (area.End.X - area.Position.X) + area.Position.X),
				(float)(Rng.NextDouble() * (area.End.Y - area.Position.Y) + area.Position.Y));

			bool tooClose = !Arena.IsInside(candidate, 50f) ||
				candidate.DistanceTo(houndSpawn) < minHoundDistance;
			foreach (Vector2 other in placed)
			{
				if (candidate.DistanceTo(other) < minPlayerDistance)
				{
					tooClose = true;
					break;
				}
			}
			if (!tooClose)
			{
				return candidate;
			}
		}
		return area.GetCenter() + new Vector2(0f, -100f);
	}

	// ---------- Containment watchdog ----------

	/// Hard guarantee: a contestant can never escape or NaN out. The sim's
	/// containment already keeps everyone inside; this is the belt-and-braces
	/// net (self-heals instead of losing a player).
	private void ContainmentWatchdog(SimPlayer p)
	{
		Vector2 pos = p.Position;
		if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
		{
			p.Position = Arena.Center;
			p.Velocity = Vector2.Zero;
			return;
		}
		Vector2 clamped = Arena.ClampInside(pos);
		if (clamped.DistanceSquaredTo(pos) > 0.01f)
		{
			p.Position = clamped;
		}
	}
}
