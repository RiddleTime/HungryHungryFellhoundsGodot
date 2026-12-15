using Godot;
using System;
using System.IO;
using System.Text.Json;

namespace HungryHungryFellhounds;

/// User-facing rendering options, applied game-wide at once. Phase 3a
/// repurpose: "smooth edges" now drives the viewport's 3D MSAA (the old 2D
/// circle-draw feather is gone with the 2D views). Persisted to
/// user://settings.json (same tiny-JSON pattern as Campaign.cs).
public static class VisualOptions
{
	private const string SavePath = "user://settings.json";

	/// Raised after Antialiased changes; Main listens and applies the MSAA.
	public static event Action? Changed;

	private static bool _antialiased = true;

	/// True = 3D MSAA on (smooth geometry edges). The setting is applied by
	/// Main (viewport.Msaa) on load and on every change.
	public static bool Antialiased
	{
		get => _antialiased;
		set
		{
			if (_antialiased == value)
			{
				return;
			}
			_antialiased = value;
			Changed?.Invoke();
			Save();
		}
	}

	/// Load the persisted options (once at startup, before the first draw).
	public static void Load()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			if (File.Exists(path))
			{
				var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path));
				_antialiased = data?.Antialiased ?? _antialiased;
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[options] load failed ({e.Message}) — keeping defaults");
		}
	}

	private static void Save()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, JsonSerializer.Serialize(new SaveData { Antialiased = _antialiased }));
		}
		catch (Exception e)
		{
			GD.PrintErr($"[options] save failed: {e.Message}");
		}
	}

	private sealed class SaveData
	{
		public bool Antialiased { get; set; } = true;
	}
}