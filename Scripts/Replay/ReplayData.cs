using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// One saved replay: the match's config essentials, the recorded human
/// commands, and the recorded final per-player stats. Built by ReplayRecorder
/// at game over (live matches) or at the gameplay check's budget end (the
/// determinism gate). Serialized by ReplayFile (versioned header — never break
/// old-format files silently; bump CurrentFormat if the command layout changes).
public sealed class ReplayData
{
	public const int CurrentFormat = 1;

	public int PlayerCount { get; set; }
	public List<string> Names { get; set; } = [];
	/// Color HTML strings (Color.ToHtml) — one per contestant.
	public List<string> Colors { get; set; } = [];
	public RecordedProfile Profile { get; set; } = new();
	public int StartingLives { get; set; }
	/// The match RNG seed — recorded matches are seeded BY CONSTRUCTION (the
	/// recorder assigns a seed when none was given), so the re-run reproduces
	/// every RNG site (spawn sampling, carrier pick, hound-mode roll, AI rolls).
	public int Seed { get; set; }
	public HoundMode HoundModeChoice { get; set; }
	public bool OgFidelity { get; set; }
	public bool InstantPass { get; set; }
	/// Teleport was enabled in the recorded match (AI blink reflex determinism).
	public bool TeleportEnabled { get; set; }
	public float RoundTimeLimit { get; set; }
	/// Which contestant indices are human (the recorded commands are theirs;
	/// the AI re-decides identically on the re-run). Solo: [0]. Multiplayer
	/// (Phase 5) records every human's commands here — playback needs no change.
	public List<int> HumanIndices { get; set; } = [];
	/// Commands run until this relative tick (tick 0 = match start).
	public int RecordedTicks { get; set; }
	/// Match duration in seconds (the listing's duration + the replay-check budget).
	public float DurationSeconds { get; set; }
	public int WinnerIndex { get; set; } = -1;
	/// Final per-player stats (verification + the menu listing's winner line).
	public List<RecordedStats> Stats { get; set; } = [];
	/// The recorded human commands, tick-stamped RELATIVE to match start.
	public List<PlayerCommand> Commands { get; set; } = [];

	/// Rebuild the exact recorded AI profile (the procedural slot re-rolls
	/// randomly, so the ROLLED parameters are what replay, not a menu index).
	public AiProfile RebuildProfile() => new()
	{
		Name = Profile.Name,
		SpeedMult = Profile.SpeedMult,
		ReactionTime = Profile.ReactionTime,
		TargetSmarts = Profile.TargetSmarts,
		Jitter = Profile.Jitter,
		PanicChance = Profile.PanicChance,
		HoundSpeedMult = Profile.HoundSpeedMult,
	};

	/// The recorded contestant table (names + color HTML) for the rebuild.
	public (string name, string color)[] PlayerTable()
	{
		var table = new (string name, string color)[PlayerCount];
		for (int i = 0; i < PlayerCount; i++)
		{
			table[i] = (Names[i], Colors[i]);
		}
		return table;
	}
}

/// One AI profile's parameters (the re-run rebuilds the exact profile — the
/// procedural slot re-rolls randomly, so the ROLLED parameters are recorded,
/// not just the menu index).
public sealed class RecordedProfile
{
	public string Name { get; set; } = "";
	public float SpeedMult { get; set; }
	public float ReactionTime { get; set; }
	public float TargetSmarts { get; set; }
	public float Jitter { get; set; }
	public float PanicChance { get; set; }
	public float HoundSpeedMult { get; set; }
}

/// One contestant's final recorded stats (verification + listing).
public sealed class RecordedStats
{
	public int Passes { get; set; }
	public int Catches { get; set; }
	public int Blinks { get; set; }
	public int SlingKills { get; set; }
	public float AliveSeconds { get; set; }
	public float LongestHold { get; set; }
	public float TotalHold { get; set; }
	public bool Eliminated { get; set; }
}

/// One saved replay's menu-listing line: date / players / winner / duration.
public sealed class ReplayEntry
{
	public string Path { get; set; } = "";
	public string DateLabel { get; set; } = "";
	public int PlayerCount { get; set; }
	public string WinnerName { get; set; } = "";
	public float DurationSeconds { get; set; }
}
