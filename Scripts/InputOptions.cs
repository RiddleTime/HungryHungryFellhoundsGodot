using Godot;
using System;
using System.IO;
using System.Text.Json;

namespace HungryHungryFellhounds;

/// The player's chosen control scheme (Phase 4 input-type options), persisted
/// to user://input.json — the same tiny-JSON pattern as VisualOptions
/// (settings.json) and Campaign (campaign.json), one file per concern. Main's
/// input router reads Mode to drive move / pass / blink / aim; the multiplayer
/// phase generalizes it to per-player schemes.
public static class InputOptions
{
	private const string SavePath = "user://input.json";

	private static InputMode _mode = InputMode.KeyboardMouse;

	/// The selected control scheme. Setting it persists immediately.
	public static InputMode Mode
	{
		get => _mode;
		set
		{
			if (_mode == value)
			{
				return;
			}
			_mode = value;
			Save();
		}
	}

	/// Hardware auto-default: touch device -> Touch, else KeyboardMouse. Used
	/// when there is no persisted choice yet (and as the fallback on a corrupt
	/// save).
	public static InputMode DefaultForDevice() =>
		DisplayServer.IsTouchscreenAvailable() ? InputMode.Touch : InputMode.KeyboardMouse;

	/// The on-screen "what to do" instruction for a control scheme (Phase 4):
	/// shown in the menu hint, the HUD status card, and the Settings > Controls
	/// description, so the player always sees the controls for THEIR mode.
	public static string ControlsText(InputMode mode) => mode switch
	{
		InputMode.Touch => "stick = move · PASS pad = pass · BLINK pad = blink",
		InputMode.KeyboardOnly => "WASD/arrows = move · Space = pass · E = blink",
		InputMode.KeyboardMouse => "WASD/arrows = move · mouse = aim · left-click = pass · right-click = blink",
		InputMode.MouseOnly => "mouse = move + aim · left-click = pass · right-click = blink",
		_ => "",
	};

	/// Load the persisted choice (once at startup, before the first input use).
	/// Falls back to the device default when there is no save or it is corrupt.
	public static void Load()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			if (File.Exists(path))
			{
				var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path));
				_mode = data?.Mode ?? DefaultForDevice();
			}
			else
			{
				_mode = DefaultForDevice();
			}
		}
		catch (Exception e)
		{
			GD.PrintErr($"[input] load failed ({e.Message}) — using the device default");
			_mode = DefaultForDevice();
		}
	}

	private static void Save()
	{
		try
		{
			string path = ProjectSettings.GlobalizePath(SavePath);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, JsonSerializer.Serialize(new SaveData { Mode = _mode }));
		}
		catch (Exception e)
		{
			GD.PrintErr($"[input] save failed: {e.Message}");
		}
	}

	private sealed class SaveData
	{
		public InputMode? Mode { get; set; }
	}
}