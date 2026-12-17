using System;
using System.Collections.Generic;
using System.IO;

using Godot;

namespace HungryHungryFellhounds;

/// The replay file format: user://replays/<timestamp>.bin — a versioned header
/// (config essentials + recorded final stats, for verification + the menu
/// listing) and the recorded commands (PlayerCommand.WriteTo — already binary).
/// Keep the last 20 replays; the oldest is evicted on every save.
public static class ReplayFile
{
	public const int KeepCount = 20;
	private const string DirPath = "user://replays";

	/// Size ceiling for a replay file — real replays are tiny (header + stats +
	/// a few thousand commands); anything larger is corrupt or hostile.
	private const long MaxBytes = 16L * 1024 * 1024;

	/// Save a replay; returns the written path (null on failure). Evicts the
	/// oldest beyond KeepCount.
	public static string? Save(ReplayData data)
	{
		try
		{
			string dir = ProjectSettings.GlobalizePath(DirPath);
			Directory.CreateDirectory(dir);

			string stem = DateTime.Now.ToString("yyyyMMdd-HHmmss",
				System.Globalization.CultureInfo.InvariantCulture);
			string path = Path.Combine(dir, stem + ".bin");
			for (int n = 2; File.Exists(path); n++)
			{
				path = Path.Combine(dir, $"{stem}-{n}.bin");
			}

			using var w = new BinaryWriter(File.Create(path));
			Write(w, data);
			Evict(dir);
			return path;
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay] save failed: {e.Message}");
			return null;
		}
	}

	/// Write a replay to an explicit path (no eviction, no folder housekeeping)
	/// — used by the determinism gate's file round-trip check.
	public static void SaveTo(ReplayData data, string path)
	{
		using var w = new BinaryWriter(File.Create(path));
		Write(w, data);
	}

	/// Load a replay file (null when missing / corrupt / wrong format version).
	/// The structural validation in `Validate` is the single choke point every
	/// consumer (playback, harness, determinism gate, listing) trusts.
	public static ReplayData? Load(string path)
	{
		try
		{
			if (!File.Exists(path))
			{
				return null;
			}
			long size = new FileInfo(path).Length;
			if (size > MaxBytes)
			{
				GD.PrintErr($"[replay] {path}: {size} bytes > {MaxBytes} limit — skipping");
				return null;
			}
			using var r = new BinaryReader(File.OpenRead(path));
			int format = r.ReadInt32();
			if (format != ReplayData.CurrentFormat)
			{
				GD.PrintErr($"[replay] {path}: format {format} != {ReplayData.CurrentFormat} — skipping");
				return null;
			}
			return Read(r);
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay] load failed ({path}): {e.Message}");
			return null;
		}
	}

	/// Delete one saved replay (the list's X button). Missing files are a
	/// no-op; the list rebuilds after a delete.
	public static void Delete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay] delete failed ({path}): {e.Message}");
		}
	}

	/// The saved replays, newest first — one listing line each (date / players /
	/// winner / duration).
	public static List<ReplayEntry> List()
	{
		var entries = new List<ReplayEntry>();
		try
		{
			string dir = ProjectSettings.GlobalizePath(DirPath);
			if (!Directory.Exists(dir))
			{
				return entries;
			}
			string[] files = Directory.GetFiles(dir, "*.bin");
			Array.Sort(files); // filename = timestamp -> chronological
			foreach (string file in files) // oldest first...
			{
				ReplayData? data = Load(file);
				if (data is null)
				{
					continue;
				}
				entries.Add(new ReplayEntry
				{
					Path = file,
					DateLabel = DateLabel(file),
					PlayerCount = data.PlayerCount,
					WinnerName = data.WinnerIndex >= 0 && data.WinnerIndex < data.Names.Count
						? data.Names[data.WinnerIndex]
						: "?",
					DurationSeconds = data.DurationSeconds,
				});
			}
			entries.Reverse(); // ...newest first on screen
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay] list failed: {e.Message}");
		}
		return entries;
	}

	// ---------- format ----------

	private static void Write(BinaryWriter w, ReplayData data)
	{
		w.Write(ReplayData.CurrentFormat);
		w.Write(data.PlayerCount);
		for (int i = 0; i < data.PlayerCount; i++)
		{
			w.Write(data.Names[i]);
			w.Write(data.Colors[i]);
		}
		w.Write(data.Profile.Name);
		w.Write(data.Profile.SpeedMult);
		w.Write(data.Profile.ReactionTime);
		w.Write(data.Profile.TargetSmarts);
		w.Write(data.Profile.Jitter);
		w.Write(data.Profile.PanicChance);
		w.Write(data.Profile.HoundSpeedMult);
		w.Write(data.StartingLives);
		w.Write(data.Seed);
		w.Write((int)data.HoundModeChoice);
		w.Write(data.OgFidelity);
		w.Write(data.InstantPass);
		w.Write(data.TeleportEnabled);
		w.Write(data.RoundTimeLimit);
		w.Write(data.HumanIndices.Count);
		foreach (int index in data.HumanIndices)
		{
			w.Write(index);
		}
		w.Write(data.RecordedTicks);
		w.Write(data.DurationSeconds);
		w.Write(data.WinnerIndex);
		w.Write(data.Stats.Count);
		foreach (RecordedStats stats in data.Stats)
		{
			w.Write(stats.Passes);
			w.Write(stats.Catches);
			w.Write(stats.Blinks);
			w.Write(stats.SlingKills);
			w.Write(stats.AliveSeconds);
			w.Write(stats.LongestHold);
			w.Write(stats.TotalHold);
			w.Write(stats.Eliminated);
		}
		w.Write(data.Commands.Count);
		foreach (PlayerCommand cmd in data.Commands)
		{
			cmd.WriteTo(w);
		}
	}

	private static ReplayData Read(BinaryReader r)
	{
		var data = new ReplayData();
		data.PlayerCount = r.ReadInt32();
		for (int i = 0; i < data.PlayerCount; i++)
		{
			data.Names.Add(r.ReadString());
			data.Colors.Add(r.ReadString());
		}
		data.Profile.Name = r.ReadString();
		data.Profile.SpeedMult = r.ReadSingle();
		data.Profile.ReactionTime = r.ReadSingle();
		data.Profile.TargetSmarts = r.ReadSingle();
		data.Profile.Jitter = r.ReadSingle();
		data.Profile.PanicChance = r.ReadSingle();
		data.Profile.HoundSpeedMult = r.ReadSingle();
		data.StartingLives = r.ReadInt32();
		data.Seed = r.ReadInt32();
		data.HoundModeChoice = (HoundMode)r.ReadInt32();
		data.OgFidelity = r.ReadBoolean();
		data.InstantPass = r.ReadBoolean();
		data.TeleportEnabled = r.ReadBoolean();
		data.RoundTimeLimit = r.ReadSingle();
		int humans = r.ReadInt32();
		for (int i = 0; i < humans; i++)
		{
			data.HumanIndices.Add(r.ReadInt32());
		}
		data.RecordedTicks = r.ReadInt32();
		data.DurationSeconds = r.ReadSingle();
		data.WinnerIndex = r.ReadInt32();
		int stats = r.ReadInt32();
		for (int i = 0; i < stats; i++)
		{
			data.Stats.Add(new RecordedStats
			{
				Passes = r.ReadInt32(),
				Catches = r.ReadInt32(),
				Blinks = r.ReadInt32(),
				SlingKills = r.ReadInt32(),
				AliveSeconds = r.ReadSingle(),
				LongestHold = r.ReadSingle(),
				TotalHold = r.ReadSingle(),
				Eliminated = r.ReadBoolean(),
			});
		}
		int commands = r.ReadInt32();
		for (int i = 0; i < commands; i++)
		{
			data.Commands.Add(PlayerCommand.ReadFrom(r));
		}
		Validate(data);
		return data;
	}

	/// Structural validation of a parsed file (task 4cf9c7): every downstream
	/// consumer — playback, harness, determinism gate, menu listing — trusts
	/// these invariants, so a corrupt-but-parseable file must never reach them.
	/// Throws on violation; `Load` turns that into null + one error line.
	private static void Validate(ReplayData data)
	{
		if (data.PlayerCount < 1 || data.PlayerCount > MatchConfig.MaxPlayers)
		{
			throw new InvalidDataException(
				$"PlayerCount {data.PlayerCount} outside 1..{MatchConfig.MaxPlayers}");
		}
		if (data.Names.Count != data.PlayerCount || data.Colors.Count != data.PlayerCount
			|| data.Stats.Count != data.PlayerCount)
		{
			throw new InvalidDataException(
				$"row counts disagree: names={data.Names.Count} colors={data.Colors.Count} " +
				$"stats={data.Stats.Count} players={data.PlayerCount}");
		}
		foreach (int human in data.HumanIndices)
		{
			if (human < 0 || human >= data.PlayerCount)
			{
				throw new InvalidDataException(
					$"HumanIndex {human} outside 0..{data.PlayerCount - 1}");
			}
		}
		foreach (PlayerCommand cmd in data.Commands)
		{
			if (cmd.PlayerIndex < 0 || cmd.PlayerIndex >= data.PlayerCount)
			{
				throw new InvalidDataException(
					$"command PlayerIndex {cmd.PlayerIndex} outside 0..{data.PlayerCount - 1}");
			}
		}
		if (data.RecordedTicks < 0)
		{
			throw new InvalidDataException($"RecordedTicks {data.RecordedTicks} < 0");
		}
	}

	// ---------- storage housekeeping ----------

	private static void Evict(string dir)
	{
		// Own try/catch (task ef5709): a locked .bin must not turn a SUCCESSFUL
		// save into a reported failure — the save already happened above.
		try
		{
			string[] files = Directory.GetFiles(dir, "*.bin");
			Array.Sort(files); // chronological (timestamp filenames)
			int excess = files.Length - KeepCount;
			for (int i = 0; i < excess; i++)
			{
				File.Delete(files[i]); // oldest beyond KeepCount
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay] eviction failed: {e.Message}");
		}
	}

	private static string DateLabel(string file)
	{
		string stem = Path.GetFileNameWithoutExtension(file);
		string[] parts = stem.Split('-');
		// Guard stray filenames (task ef5709): fewer than two segments (or an
		// unparseable date) falls back to the raw stem — never throws, so one
		// stray file can't hide the whole listing.
		if (parts.Length >= 2 &&
			DateTime.TryParseExact(parts[0] + parts[1],
				"yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture,
				System.Globalization.DateTimeStyles.None, out DateTime when))
		{
			return when.ToString("MMM d, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
		}
		return stem;
	}
}
