using Godot;
using System;
using System.IO;
using System.Text.Json;

namespace HungryHungryFellhounds;

/// User-facing rendering options, applied game-wide at once: the lightweight
/// edge anti-aliasing for runtime-drawn circles (CircleBlob / Arena._Draw).
/// The Compatibility renderer has no 2D MSAA, so the draw-parameter feather
/// is the only lightweight AA available there. Persisted to
/// user://settings.json (same tiny-JSON pattern as Campaign.cs).
public static class VisualOptions
{
	private const string SavePath = "user://settings.json";

	/// Raised after Antialiased changes; canvas items listen and QueueRedraw.
	public static event Action? Changed;

	private static bool _antialiased = true;

	/// True = draw circles with edge feathers. ON by default: the feather
	/// geometry is generated only when _Draw runs (the engine caches draw
	/// commands), so the steady-state cost is ~zero.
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