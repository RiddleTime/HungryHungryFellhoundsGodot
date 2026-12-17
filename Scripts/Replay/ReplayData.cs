using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// One saved replay: the recorded MATCH CONFIG snapshot (task 42ee2a — every
/// MatchConfig knob flows automatically, no per-knob plumbing), the recorded
/// human commands, and the recorded final per-player stats. Built by
/// ReplayRecorder at game over (live matches) or at the gameplay check's
/// budget end (the determinism gate). Serialized by ReplayFile (versioned —
/// v1 files, which recorded the config essentials field-by-field, stay
/// readable through the legacy read path).
public sealed class ReplayData
{
	public const int CurrentFormat = 2;
	/// v1: config essentials recorded field-by-field (no RoundIntroDuration);
	/// kept readable so old saves keep working.
	public const int LegacyFormat = 1;

	/// The recorded match config — the ONE source the re-run rebuilds from
	/// (ReplayMatchBuilder). Mode is overridden by the caller (gate/tests:
	/// HeadlessCheck; live playback: the session's).
	public MatchConfig Config { get; set; } = new();

	public List<string> Names { get; set; } = [];
	/// Color HTML strings (Color.ToHtml) — one per contestant.
	public List<string> Colors { get; set; } = [];
	/// Teleport was enabled in the recorded match (AI blink reflex determinism).
	public bool TeleportEnabled { get; set; }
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

	// Config-derived accessors — stable names for the listing / verification /
	// feeder consumers (they never need to know the config moved into a
	// snapshot).
	public int PlayerCount => Config.PlayerCount;
	public int Seed => Config.Seed ?? 0;
	public AiProfile Difficulty => Config.Difficulty;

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
