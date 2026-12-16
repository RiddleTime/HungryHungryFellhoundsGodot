using System;
using System.Collections.Generic;
using System.Linq;

using Godot;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The determinism gate (replay system Phase 3): re-runs a recorded match in a
/// FRESH MatchSimulation instance and compares the final stats against the
/// recorded ones. This is what makes input-log replay trustworthy — the sim is
/// seeded and fixed-step, so the re-run must reproduce every bite, pass and
/// stat exactly. If this ever fails, the fallback is snapshot-stream recording
/// (the rejected alternative in the plan).
///
/// The beat logic mirrors the headless check flow EXACTLY (countdown -> GO,
/// straight-to-next-round bites, the victory beat) and runs on PHYSICS TICKS
/// (like AppFlow.ProcessBeat) so the re-run aligns tick-for-tick with the
/// recorded match at any headless pacing.
public static class ReplayHarness
{
	/// Re-run + compare; returns the mismatch list (empty = deterministic).
	public static List<string> Verify(ReplayData data)
	{
		var config = new MatchConfig
		{
			Mode = RuntimeMode.HeadlessCheck,
			Rng = new Random(data.Seed),
			Difficulty = data.RebuildProfile(),
			PlayerCount = data.PlayerCount,
			RoundTimeLimit = data.RoundTimeLimit,
			OgFidelity = data.OgFidelity,
			InstantPass = data.InstantPass,
			StartingLives = data.StartingLives,
			HoundModeChoice = data.HoundModeChoice,
			Seed = data.Seed,
		};
		var stats = new MatchStats();
		var sim = new MatchSimulation(config, stats);
		sim.TeleportEnabled = data.TeleportEnabled;
		for (int i = 0; i < data.PlayerCount; i++)
		{
			bool human = data.HumanIndices.Contains(i);
			sim.AddPlayer(new SimPlayer
			{
				Index = i,
				Name = data.Names[i],
				Color = Color.FromString(data.Colors[i], Colors.White),
				IsHuman = human,
				// The recorded match's convention: the human contestant runs the
				// Normal profile; every AI runs the recorded difficulty profile.
				Profile = human ? AiProfile.Normal : config.Difficulty,
			});
		}
		sim.HoundSpawn = sim.Arena.Center;
		sim.ResetMatch();
		sim.StartRound();
		sim.Hound.Mode = sim.ResolveHoundMode();

		var feeder = new ReplayFeeder(data.Commands, data.HumanIndices, 0, data.PlayerCount);
		float intro = config.RoundIntroDuration;
		float victory = 0f;
		sim.Bitten += (_, _) =>
		{
			int survivors = sim.Players.Count(p => !p.Eliminated);
			if (survivors <= 1)
			{
				sim.BitesEnabled = false; // victory beat: bites suppressed
				victory = VictoryBeatSeconds;
			}
			else
			{
				sim.StartRound(); // headless: straight to the next round
				sim.Hound.Mode = sim.ResolveHoundMode();
				intro = config.RoundIntroDuration;
			}
		};

		const float dt = 1f / 60f;
		int ticks = Math.Max(0, data.RecordedTicks);
		for (int t = 0; t < ticks; t++)
		{
			// Beat transitions FIRST (tick-aligned, like ProcessBeat), then feed
			// + tick — the exact per-tick ordering of the live flow.
			if (victory > 0f)
			{
				victory -= dt;
				if (victory <= 0f)
				{
					break; // match decided: the recorded run stopped here too
				}
			}
			else if (intro > 0f)
			{
				intro -= dt;
				if (intro <= 0f)
				{
					sim.BeginPlay();
				}
			}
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
