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
	public event Action? SettingsRequested;
	public event Action? QuitRequested;

	private Button _difficultyButton = null!;
	private Button _playersButton = null!;
	private Button _campaignButton = null!;
	private Label _hintLabel = null!;

	public override void _Ready()
	{
		Layer = 10; // above the HUD and the touch pads

		var backdrop = new ColorRect { Color = new Color(0.05f, 0.06f, 0.11f, 0.94f) };
		backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(backdrop);

		// Attract animation (like the real map's menu): the felstone flies around
		// the screen with its comet tail and the felhound chases it. It REUSES
		// the game's own FelStoneView + HoundBody + committed-chase carve (no
		// duplicated visuals or movement) and sits between the backdrop and the
		// buttons, so it sweeps over the backdrop, behind the panel.
		AddChild(new MenuAttract());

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

		// Match setup (cycle buttons; the keyboard shortcuts are aliases).
		// Persistent preferences (input mode, smooth edges) live in the
		// SETTINGS sub-menu now (Phase 4).
		_difficultyButton = MakeButton("Difficulty", () => DifficultyRequested?.Invoke());
		_playersButton = MakeButton("Players", () => PlayersRequested?.Invoke());
		box.AddChild(_difficultyButton);
		box.AddChild(_playersButton);

		box.AddChild(MakeButton("SETTINGS  (S)", () => SettingsRequested?.Invoke()));

		box.AddChild(MakeSpacer());

		box.AddChild(MakeButton("QUIT", () => QuitRequested?.Invoke()));

		// Main fills this in (SetHint) with the selected input mode's controls +
		// the auto-demo idle note.
		_hintLabel = new Label
		{
			Text = "",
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

	public void SetCampaignLevel(int level) =>
		_campaignButton.Text = $"Campaign - Level {level}  (C)";

	/// The bottom hint: the selected input mode's controls (Phase 4) + the
	/// auto-demo idle note. Main refreshes it on every mode change / menu show.
	public void SetHint(string controls, float demoSeconds) =>
		_hintLabel.Text = $"{controls} · Menu: Esc\n" +
			$"The all-AI demo also starts by itself after {demoSeconds:F0} s idle on this screen.";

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