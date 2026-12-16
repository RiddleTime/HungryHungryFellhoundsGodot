using System;
using Godot;

namespace HungryHungryFellhounds;

/// On-screen replay playback controls (bottom-centre): pause/play, seek
/// -10 s / +10 s, speed cycle, restart. Buttons serve mouse AND touch;
/// keyboard paths live in AppFlow (Space pause, A/D or arrows seek,
/// F speed, R restart, Esc exit). Built in code like the other screens.
public partial class ReplayControls : CanvasLayer
{
	public event Action? PauseToggled;
	public event Action? SeekBackRequested;
	public event Action? SeekForwardRequested;
	public event Action? SpeedCycled;
	public event Action? RestartRequested;

	private Button _pauseButton = null!;
	private Button _speedButton = null!;
	private HBoxContainer _box = null!;

	public override void _Ready()
	{
		Layer = 12; // above the menu / replays list
		Visible = false;

		_box = new HBoxContainer { CustomMinimumSize = new Vector2(0f, 40f) };
		_box.AddThemeConstantOverride("separation", 8);
		AddChild(_box);

		_pauseButton = MakeButton("PAUSE", () => PauseToggled?.Invoke());
		_box.AddChild(_pauseButton);
		_box.AddChild(MakeButton("-10s", () => SeekBackRequested?.Invoke()));
		_box.AddChild(MakeButton("+10s", () => SeekForwardRequested?.Invoke()));
		_speedButton = MakeButton("SPEED 1x", () => SpeedCycled?.Invoke());
		_box.AddChild(_speedButton);
		_box.AddChild(MakeButton("RESTART", () => RestartRequested?.Invoke()));

		UpdatePosition();
	}

	/// Keep the bar hugging the bottom-centre of the viewport (stretch mode
	/// "expand" changes the size) — same approach as TouchPads.
	public override void _Process(double delta) => UpdatePosition();

	private void UpdatePosition()
	{
		if (!GodotObject.IsInstanceValid(this) || _box == null || !GodotObject.IsInstanceValid(_box))
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		_box.Position = new Vector2(viewport.X / 2f - _box.Size.X / 2f, viewport.Y - _box.Size.Y - 12f);
	}

	/// Pause button label follows the paused state.
	public void SetPauseLabel(bool paused) => _pauseButton.Text = paused ? "PLAY" : "PAUSE";

	/// Speed button label follows the current speed.
	public void SetSpeedLabel(int speed) => _speedButton.Text = $"SPEED {speed}x";

	private static Button MakeButton(string text, Action onClick)
	{
		var button = new Button
		{
			Text = text,
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(110f, 40f),
		};
		button.AddThemeFontSizeOverride("font_size", 18);
		button.Pressed += () => onClick();
		return button;
	}
}
