using System;
using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// The single source that rebuilds a recorded match (task a579c0): ReplayData
/// -> MatchConfig + contestant table. Before this, the harness built its own
/// config (and set Seed) while AppFlow.StartReplay overwrote the session
/// config field-by-field without one — every consumer now derives from here.
public static class ReplayMatchBuilder
{
	/// The MatchConfig for a re-run. Mode belongs to the caller (HeadlessCheck
	/// for the gate / tests, the session's mode for live playback); the seed IS
	/// recorded — re-runs are seeded by construction, so every RNG site
	/// (spawn sampling, carrier pick, hound-mode roll, AI rolls) reproduces.
	public static MatchConfig BuildConfig(ReplayData data, RuntimeMode mode) => new()
	{
		Mode = mode,
		Rng = new Random(data.Seed),
		Seed = data.Seed,
		Difficulty = data.RebuildProfile(),
		PlayerCount = data.PlayerCount,
		RoundTimeLimit = data.RoundTimeLimit,
		OgFidelity = data.OgFidelity,
		InstantPass = data.InstantPass,
		StartingLives = data.StartingLives,
		HoundModeChoice = data.HoundModeChoice,
	};

	/// The headless (sim-only) contestant table: recorded names/colors; the
	/// human contestant(s) run the Normal profile, every AI the recorded
	/// difficulty profile (the recorded match's convention). Live playback uses
	/// AppFlow.RebuildContestants instead — it needs the view layer too.
	public static List<SimPlayer> BuildPlayers(ReplayData data, AiProfile difficulty)
	{
		var players = new List<SimPlayer>(data.PlayerCount);
		for (int i = 0; i < data.PlayerCount; i++)
		{
			bool human = data.HumanIndices.Contains(i);
			players.Add(new SimPlayer
			{
				Index = i,
				Name = data.Names[i],
				Color = Color.FromString(data.Colors[i], Colors.White),
				IsHuman = human,
				Profile = human ? AiProfile.Normal : difficulty,
			});
		}
		return players;
	}
}
