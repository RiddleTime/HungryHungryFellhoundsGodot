using Godot;
using System;

namespace HungryHungryFellhounds;

/// The main menu: a proper interactive screen — buttons for mouse AND touch,
/// with the keyboard shortcuts (Space / Enter / Tab / P / C) kept as aliases
/// on the button labels. Built entirely in code, matching the project's
/// no-asset-files style.
///
/// Growth rule: a new menu entry = a new button here + an event; Main decides
/// what each entry does (StartGame / demo / campaign / quit). The dynamic
/// labels (difficulty / players / campaign level) are refreshed by Main via
/// the Set* methods after every pick change.
public partial class MenuScreen : CanvasLayer
{
	public event Action? PlayRequested;
	public event Action? DemoRequested;
	public event Action? CampaignRequested;
	public event Action? DifficultyRequested;
	public event Action? PlayersRequested;
	public event Action? SmoothEdgesRequested;
	public event Action? QuitRequested;

	private Button _difficultyButton = null!;
	private Button _playersButton = null!;
	private Button _campaignButton = null!;
	private Button _smoothEdgesButton = null!;
	private Label _hintLabel = null!;

	public override void _Ready()
	{
		Layer = 10; // above the HUD and the touch pads

		var backdrop = new ColorRect { Color = new Color(0.05f, 0.06f, 0.11f, 0.94f) };
		backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(backdrop);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(center);

		var box = new VBoxContainer { CustomMinimumSize = new Vector2(580f, 0f) };
		box.AddThemeConstantOverride("separation", 12);
		center.AddChild(box);

		var title = new Label
		{
			Text = "HUNGRY HUNGRY FELLHOUNDS",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		title.AddThemeFontSizeOverride("font_size", 48);
		title.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.22f));
		box.AddChild(title);

		var tagline = new Label
		{
			Text = "Pass the felstone - the hound chases whoever carries it.",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		tagline.AddThemeFontSizeOverride("font_size", 20);
		tagline.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.8f));
		box.AddChild(tagline);

		box.AddChild(MakeSpacer());

		box.AddChild(MakeButton("PLAY  (Space)", () => PlayRequested?.Invoke()));
		box.AddChild(MakeButton("WATCH DEMO - all-AI  (Enter)", () => DemoRequested?.Invoke()));
		_campaignButton = MakeButton("CAMPAIGN  (C)", () => CampaignRequested?.Invoke());
		box.AddChild(_campaignButton);

		box.AddChild(MakeSpacer());

		// Settings (cycle buttons; the keyboard shortcuts are aliases).
		_difficultyButton = MakeButton("Difficulty", () => DifficultyRequested?.Invoke());
		_playersButton = MakeButton("Players", () => PlayersRequested?.Invoke());
		_smoothEdgesButton = MakeButton("Smooth edges", () => SmoothEdgesRequested?.Invoke());
		box.AddChild(_difficultyButton);
		box.AddChild(_playersButton);
		box.AddChild(_smoothEdgesButton);

		box.AddChild(MakeSpacer());

		box.AddChild(MakeButton("QUIT", () => QuitRequested?.Invoke()));

		// ASCII-only + no digits yet: Main fills the auto-demo seconds in.
		_hintLabel = new Label
		{
			Text = "Move: WASD/arrows (touch: stick) · Pass: Space or the PASS pad · Menu: Esc",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_hintLabel.AddThemeFontSizeOverride("font_size", 16);
		_hintLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.55f));
		box.AddChild(_hintLabel);

		Visible = false; // Main shows it explicitly (checks/demo never do)
	}

	// ---------- Dynamic labels (Main refreshes these after pick changes) ----------

	public void SetDifficulty(string name) =>
		_difficultyButton.Text = $"Difficulty: {name}  (Tab)";

	public void SetPlayers(int count) =>
		_playersButton.Text = $"Players: {count}  (P)";

	public void SetSmoothEdges(bool on) =>
		_smoothEdgesButton.Text = $"Smooth edges: {(on ? "ON" : "OFF")}";

	public void SetCampaignLevel(int level) =>
		_campaignButton.Text = $"Campaign - Level {level}  (C)";

	public void SetAutoDemoHint(float seconds) =>
		_hintLabel.Text = $"Move: WASD/arrows (touch: stick) · Pass: Space or the PASS pad · Menu: Esc\n" +
			$"The all-AI demo also starts by itself after {seconds:F0} s idle on this screen.";

	// ---------- Building blocks ----------

	private static Button MakeButton(string text, Action onClick)
	{
		var button = new Button
		{
			Text = text,
			// Space/Enter belong to the game actions (start / demo), not to
			// button focus navigation - no focus grab, no double-trigger.
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0f, 50f),
		};
		button.AddThemeFontSizeOverride("font_size", 22);
		button.Pressed += () => onClick();
		return button;
	}

	private static Control MakeSpacer() => new Control { CustomMinimumSize = new Vector2(0f, 6f) };
}