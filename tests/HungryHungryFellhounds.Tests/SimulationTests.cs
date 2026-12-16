using Godot;
using HungryHungryFellhounds;

namespace HungryHungryFellhounds.Tests;

/// Pure-C# unit tests for the match engine (the Phase 1 foundations gate):
/// bite swept-segment detection, the speed cap, the AI release threshold, and
/// RNG determinism. The simulation is planar C# (Vector2 / Mathf are managed
/// value structs — no engine required), so these run under `dotnet test`
/// headlessly and gate CI alongside the Godot self-checks.
public sealed class SimulationTests
{
	/// Build a deterministic all-AI match: fixed seed, teleport OFF (the
	/// determinism the headless checks rely on), a round started and GO called.
	/// Pure C# — no Godot nodes, no engine.
	private static MatchSimulation BuildSim(int seed, float roundTime = 8f)
	{
		var config = new MatchConfig
		{
			Mode = RuntimeMode.HeadlessCheck,
			Rng = new Random(seed),
			Difficulty = AiProfile.Normal,
			PlayerCount = 4,
			RoundTimeLimit = roundTime,
			OgFidelity = true,
		};
		var sim = new MatchSimulation(config, new MatchStats());
		sim.TeleportEnabled = false; // determinism (matches the headless checks)
		for (int i = 0; i < config.PlayerCount; i++)
		{
			sim.AddPlayer(new SimPlayer
			{
				Index = i,
				Name = $"P{i}",
				IsHuman = false,
				Profile = AiProfile.Normal,
			});
		}
		sim.HoundSpawn = sim.Arena.Center;
		sim.StartRound();
		sim.BeginPlay();
		return sim;
	}

	/// RNG determinism: the same seed must replay the identical match — the
	/// regression gate the netcode (Phase 4) and the campaign both rely on.
	[Fact]
	public void SameSeedProducesTheSameMatch()
	{
		var a = BuildSim(4242);
		var b = BuildSim(4242);
		for (int i = 0; i < 600; i++)
		{
			a.Tick(1f / 60f);
			b.Tick(1f / 60f);
		}
		Assert.Equal(a.Round, b.Round);
		Assert.Equal(a.Stone.HolderIndex, b.Stone.HolderIndex);
		Assert.Equal(a.Hound.Position, b.Hound.Position);
		for (int i = 0; i < a.Players.Count; i++)
		{
			Assert.Equal(a.Players[i].Position, b.Players[i].Position);
			Assert.Equal(a.Players[i].Velocity, b.Players[i].Velocity);
		}
	}

	/// Bite detection uses a SWEPT segment (PrevPosition -> Position) so a fast
	/// hound cannot tunnel past the carrier between ticks.
	[Fact]
	public void HoundBitesSweptSegmentCatchesATunnelingHound()
	{
		var sim = BuildSim(1);
		SimPlayer carrier = sim.Players[sim.Stone.HolderIndex];
		sim.Hound.TargetIndex = carrier.Index;

		// The segment crosses the carrier this tick: neither endpoint is on the
		// carrier, but the segment passes through it -> a bite is detected.
		sim.Hound.PrevPosition = carrier.Position + new Vector2(-100f, 0f);
		sim.Hound.Position = carrier.Position + new Vector2(100f, 0f);
		Assert.True(sim.HoundBites(carrier));

		// Far away: no bite.
		sim.Hound.PrevPosition = carrier.Position + new Vector2(500f, 500f);
		sim.Hound.Position = carrier.Position + new Vector2(600f, 500f);
		Assert.False(sim.HoundBites(carrier));

		// A different target: no bite even when close.
		sim.Hound.TargetIndex = (carrier.Index + 1) % sim.Players.Count;
		sim.Hound.PrevPosition = carrier.Position + new Vector2(-10f, 0f);
		sim.Hound.Position = carrier.Position + new Vector2(10f, 0f);
		Assert.False(sim.HoundBites(carrier));
	}

	/// The speed cap holds: velocity never sustains an overshoot beyond the
	/// physics check's tolerance (8 consecutive ticks). A real momentum
	/// regression would persist; rare engine transients self-heal.
	[Fact]
	public void SpeedCapStaysWithinTheSustainedOvershootGuard()
	{
		var sim = BuildSim(7);
		float cap = Balance.PlayerSpeed * 1.02f + 1f; // Normal SpeedMult = 1
		int streak = 0;
		int maxStreak = 0;
		for (int i = 0; i < 600; i++)
		{
			sim.Tick(1f / 60f);
			bool over = false;
			foreach (SimPlayer p in sim.Players)
			{
				if (!p.Eliminated && p.Velocity.Length() > cap)
				{
					over = true;
					break;
				}
			}
			streak = over ? streak + 1 : 0;
			maxStreak = Math.Max(maxStreak, streak);
		}
		Assert.True(maxStreak <= 8, $"sustained speed overshoot streak {maxStreak} > 8");
	}

	/// The carrier's release loop: with the hound inside ReleaseMargin, the
	/// EMERGENCY reflex slings IMMEDIATELY (no reaction delay). PanicChance = 0
	/// removes the fumble roll so the decision is deterministic.
	[Fact]
	public void ReleaseThresholdACloseHoundMakesTheCarrierSlingImmediately()
	{
		var sim = BuildSim(5);
		SimPlayer carrier = sim.Players[sim.Stone.HolderIndex];
		carrier.Profile = AiProfile.Normal with { PanicChance = 0f };
		carrier.PassCooldown = 0f;
		// ~40 px away -> time-to-bite well under ReleaseMargin -> danger.
		sim.Hound.Position = carrier.Position + new Vector2(40f, 0f);

		int passes = 0;
		sim.Passed += (_, _) => passes++;
		sim.Brain.Steer(carrier, 1f / 60f);
		Assert.Equal(1, passes);
	}

	// ---------- Replay system (input-log replay) ----------

	/// The recorder drops unchanged pure-move commands (the playback holds the
	/// last steer) but ALWAYS records pass / blink requests, and stamps ticks
	/// relative to match start.
	[Fact]
	public void RecorderDropsUnchangedMovesAndKeepsRequests()
	{
		var config = new MatchConfig { PlayerCount = 2, Rng = new Random(1), Seed = 1 };
		var sim = new MatchSimulation(config, new MatchStats());
		sim.AddPlayer(new SimPlayer { Index = 0, IsHuman = true });
		sim.AddPlayer(new SimPlayer { Index = 1 });
		var recorder = new ReplayRecorder(sim, config);

		Vector2 a = new Vector2(1f, 0f);
		recorder.Record(new PlayerCommand { PlayerIndex = 0, Move = a, Tick = 0 });
		recorder.Record(new PlayerCommand { PlayerIndex = 0, Move = a, Tick = 1 }); // unchanged -> dropped
		recorder.Record(new PlayerCommand { PlayerIndex = 0, PassRequested = true, Tick = 2 }); // kept
		recorder.Record(new PlayerCommand { PlayerIndex = 0, Move = a, Tick = 3 }); // unchanged after a pass -> dropped
		recorder.Record(new PlayerCommand { PlayerIndex = 0, Move = new Vector2(0f, 1f), Tick = 4 }); // changed -> kept

		var data = recorder.Build();
		Assert.Equal(3, data.Commands.Count);
		Assert.Equal(0, data.Commands[0].Tick); // relative to match start
		Assert.Equal(2, data.Commands[1].Tick);
		Assert.Equal(4, data.Commands[2].Tick);
		Assert.True(data.Commands[1].PassRequested);
	}

	/// The feeder synthesizes the HELD move for ticks without a recorded move
	/// command — the dedup-safe re-run keeps the contestant running.
	[Fact]
	public void FeederHoldsTheLastMoveForTicksWithoutARecord()
	{
		var config = new MatchConfig { PlayerCount = 2, Rng = new Random(1), Seed = 1 };
		var sim = new MatchSimulation(config, new MatchStats());
		sim.AddPlayer(new SimPlayer { Index = 0, IsHuman = true });
		sim.AddPlayer(new SimPlayer { Index = 1 });
		sim.HoundSpawn = sim.Arena.Center;
		sim.StartRound();

		var recorder = new ReplayRecorder(sim, config);
		Vector2 a = new Vector2(1f, 0f);
		recorder.Record(new PlayerCommand { PlayerIndex = 0, Move = a, Tick = 0 });
		// Ticks 1-2: unchanged move -> the recorder drops them; the feeder must
		// hold the steer (otherwise the contestant decelerates to a stop).
		var feeder = new ReplayFeeder(recorder.Build().Commands, [0], 0, 2);
		feeder.Feed(sim);
		sim.Tick(1f / 60f);
		feeder.Feed(sim);
		sim.Tick(1f / 60f);
		feeder.Feed(sim);
		sim.Tick(1f / 60f);

		Assert.True(sim.Players[0].Velocity.X > 0f,
			$"the held steer did not persist (velocity {sim.Players[0].Velocity})");
	}

	/// End-to-end determinism: a match with a scripted human contestant is
	/// recorded, re-run in a fresh sim through the harness, and the final stats
	/// must match EXACTLY (the input-log replay's foundation, gated in CI).
	[Fact]
	public void RecordedMatchReplaysDeterministically()
	{
		var config = new MatchConfig
		{
			Mode = RuntimeMode.HeadlessCheck,
			Rng = new Random(99),
			Seed = 99,
			Difficulty = AiProfile.Normal,
			PlayerCount = 2,
			RoundTimeLimit = 8f,
			OgFidelity = true,
		};
		var sim = new MatchSimulation(config, new MatchStats());
		sim.TeleportEnabled = false;
		sim.AddPlayer(new SimPlayer { Index = 0, Name = "You", IsHuman = true, Profile = AiProfile.Normal });
		sim.AddPlayer(new SimPlayer { Index = 1, Name = "Rival", Profile = AiProfile.Normal });
		sim.HoundSpawn = sim.Arena.Center;

		var recorder = new ReplayRecorder(sim, config);
		sim.Recorder = recorder;
		sim.ResetMatch();
		sim.StartRound();
		sim.Hound.Mode = sim.ResolveHoundMode();

		// Mirror the headless flow's beats exactly (the harness does the same).
		float intro = config.RoundIntroDuration;
		float victory = 0f;
		const float dt = 1f / 60f;
		sim.Bitten += (_, _) =>
		{
			int survivors = sim.Players.Count(p => !p.Eliminated);
			if (survivors <= 1)
			{
				sim.BitesEnabled = false;
				victory = Balance.VictoryBeatSeconds;
			}
			else
			{
				sim.StartRound();
				sim.Hound.Mode = sim.ResolveHoundMode();
				intro = config.RoundIntroDuration;
			}
		};

		for (int t = 0; t < 400; t++)
		{
			if (victory > 0f)
			{
				victory -= dt;
				if (victory <= 0f) break;
			}
			else if (intro > 0f)
			{
				intro -= dt;
				if (intro <= 0f) sim.BeginPlay();
			}
			// Scripted human: run right; request a pass every 30 ticks.
			var cmd = new PlayerCommand
			{
				PlayerIndex = 0,
				Move = new Vector2(1f, 0f),
				PassRequested = t % 30 == 0,
				Tick = sim.TickIndex,
			};
			sim.EnqueueCommand(cmd);
			sim.Tick(dt);
		}
		sim.FinalizeStats();

		ReplayData data = recorder.Build();
		Assert.Empty(ReplayHarness.Verify(data));
	}
}