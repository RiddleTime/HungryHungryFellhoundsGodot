using System;
using System.Collections.Generic;

namespace HungryHungryFellhounds;

/// The determinism gate (replay system Phase 3): re-runs a recorded match in a
/// FRESH MatchSimulation instance and compares the final stats against the
/// recorded ones. This is what makes input-log replay trustworthy — the sim is
/// seeded and fixed-step (TickDt — the same step the tests use), so the re-run
/// must reproduce every bite, pass and stat (Compare allows float tolerance).
/// If this ever fails, the fallback is snapshot-stream recording (the rejected
/// alternative in the plan).
///
/// The rebuild comes from ReplayMatchBuilder and the beats from
/// ReplayBeatDriver — the SAME single sources the tests use (task a579c0), so
/// the gate can't drift from what it verifies.
public static class ReplayHarness
{
	/// Fixed-step dt for the re-run: single source for the engine-free replay
	/// path (this harness + the unit tests). NOT CheckRunner.TicksPerSecond —
	/// those run under `dotnet test` WITHOUT the engine, where any Godot
	/// interop (ProjectSettings) is a native access violation, not a catchable
	/// exception. Same value as the project default; if the project tick rate
	/// ever changes, the determinism gate fails loudly instead of drifting.
	public const float TickDt = 1f / 60f;

	/// Re-run + compare; returns the mismatch list (empty = deterministic).
	public static List<string> Verify(ReplayData data)
	{
		var config = ReplayMatchBuilder.BuildConfig(data, RuntimeMode.HeadlessCheck);
		var stats = new MatchStats();
		var sim = new MatchSimulation(config, stats);
		sim.TeleportEnabled = data.TeleportEnabled;
		foreach (SimPlayer player in ReplayMatchBuilder.BuildPlayers(data, config.Difficulty))
		{
			sim.AddPlayer(player);
		}
		sim.HoundSpawn = sim.Arena.Center;
		sim.ResetMatch();
		sim.StartRound();
		sim.Hound.Mode = sim.ResolveHoundMode();

		var driver = new ReplayBeatDriver(sim, config.RoundIntroDuration);
		var feeder = new ReplayFeeder(data.Commands, data.HumanIndices, 0, data.PlayerCount);

		float dt = TickDt;
		int ticks = Math.Max(0, data.RecordedTicks);
		for (int t = 0; t < ticks && driver.Step(dt); t++)
		{
			// Beat transitions FIRST (tick-aligned, like ProcessBeat), then feed
			// + tick — the exact per-tick ordering of the live flow.
			feeder.Feed(sim);
			sim.Tick(dt);
		}
		sim.FinalizeStats();
		return Compare(data, sim);
	}

	/// Compare a re-run's final stats against the recorded ones: exact ints,
	/// small-tolerance floats (the accumulators are summed identically, so the
	/// drift is float noise at most).
	public static List<string> Compare(ReplayData data, MatchSimulation sim)
	{
		var errors = new List<string>();
		int count = Math.Min(data.Stats.Count, sim.Players.Count);
		for (int i = 0; i < count; i++)
		{
			RecordedStats recorded = data.Stats[i];
			PlayerStats actual = sim.Players[i].Stats;
			string who = i < data.Names.Count ? data.Names[i] : $"P{i}";
			if (recorded.Passes != actual.Passes)
			{
				errors.Add($"{who}: passes {actual.Passes} != recorded {recorded.Passes}");
			}
			if (recorded.Catches != actual.Catches)
			{
				errors.Add($"{who}: catches {actual.Catches} != recorded {recorded.Catches}");
			}
			if (recorded.Blinks != actual.Blinks)
			{
				errors.Add($"{who}: blinks {actual.Blinks} != recorded {recorded.Blinks}");
			}
			if (recorded.SlingKills != actual.SlingKills)
			{
				errors.Add($"{who}: sling kills {actual.SlingKills} != recorded {recorded.SlingKills}");
			}
			if (Math.Abs(recorded.AliveSeconds - actual.AliveSeconds) > 0.05f)
			{
				errors.Add($"{who}: survival {actual.AliveSeconds:F2}s != recorded {recorded.AliveSeconds:F2}s");
			}
			if (Math.Abs(recorded.LongestHold - actual.LongestHold) > 0.05f)
			{
				errors.Add($"{who}: longest hold {actual.LongestHold:F2}s != recorded {recorded.LongestHold:F2}s");
			}
			if (Math.Abs(recorded.TotalHold - actual.TotalHold) > 0.05f)
			{
				errors.Add($"{who}: total hold {actual.TotalHold:F2}s != recorded {recorded.TotalHold:F2}s");
			}
			if (recorded.Eliminated != sim.Players[i].Eliminated)
			{
				errors.Add($"{who}: eliminated state differs");
			}
		}
		return errors;
	}
}
