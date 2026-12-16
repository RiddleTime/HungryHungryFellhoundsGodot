using System;
using System.IO;
using System.Text.Json;

using Godot;

namespace HungryHungryFellhounds;

/// The replay preferences, persisted to user://replay.json — the same tiny-JSON
/// pattern as VisualOptions / InputOptions / Campaign. "Auto-save replays" is
/// ON by default: finished matches save themselves at game over. When OFF, the
/// game-over screen asks "Save replay?" (Space = save).
public static class ReplayOptions
{
	private const string SavePath = "user://replay.json";

	private static bool _autoSave = true;

	/// True = finished matches save automatically. Persisted immediately.
	public static bool AutoSave
	{
		get => _autoSave;
		set
		{
			if (_autoSave == value)
			{
				return;
			}
			_autoSave = value;
			Save();
		}
	}

	/// Load the persisted preference (once at startup, before the first use).
	/// Default ON when there is no save or it is corrupt.
	public static void Load()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			if (File.Exists(path))
			{
				var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path));
				_autoSave = data?.AutoSave ?? _autoSave;
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay-options] load failed ({e.Message}) — keeping defaults");
		}
	}

	private static void Save()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, JsonSerializer.Serialize(new SaveData { AutoSave = _autoSave }));
		}
		catch (Exception e)
		{
			GD.PrintErr($"[replay-options] save failed: {e.Message}");
		}
	}

	private sealed class SaveData
	{
		public bool? AutoSave { get; set; }
	}
}
