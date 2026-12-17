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
	/// The MatchConfig for a re-run. The recorded snapshot IS the source (task
	/// 42ee2a) — every knob flows, no per-knob plumbing. Mode is the caller's
	/// (HeadlessCheck for the gate / tests, the session's for live playback);
	/// the Rng is rebuilt from the recorded seed. Mutating the snapshot's
	/// Mode/Rng is safe: ReplayData instances are per-load / per-record (the
	/// recorder deep-copies the config at Build).
	public static MatchConfig BuildConfig(ReplayData data, RuntimeMode mode)
	{
		MatchConfig config = data.Config;
		config.Mode = mode;
		config.Rng = new Random(config.Seed ?? 0);
		return config;
	}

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
