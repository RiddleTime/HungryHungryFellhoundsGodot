using Godot;
using System;

namespace HungryHungryFellhounds;

/// The Settings sub-menu (Phase 4 input-type options): a category screen
/// (Controls, Graphics) whose categories open focused sub-screens. Built
/// entirely in code, matching the project's no-asset style and the MenuScreen
/// growth rule (a new entry = a button + an event). Main wires the events and
/// refreshes the dynamic labels after every pick change. Difficulty/Players
/// stay in the MAIN menu (per-session match setup); Settings holds the
/// PERSISTED preferences (input mode, smooth edges) and grows with the
/// multiplayer scheme config (Phase 5) and the 3D options (Phase 6).
public partial class SettingsScreen : CanvasLayer
{
	/// Cycle the input mode (Controls sub-screen).
	public event Action? InputModeRequested;
	/// Toggle smooth edges (Graphics sub-screen).
	public event Action? SmoothEdgesRequested;
	/// Toggle auto-save replays (Replays sub-screen).
	public event Action? AutoSaveRequested;
	/// Leave the settings screen back to the main menu.
	public event Action? Closed;

	private enum View
	{
		Categories,
		Controls,
		Graphics,
		Replays,
	}

	private View _view = View.Categories;
	private Control _panel = null!;
	private Button _inputButton = null!;
	private Button _smoothButton = null!;
	private Button _autoSaveButton = null!;
	private Label _descriptionLabel = null!;

	// Current preference values (Main sets them via Set* at any time; the
	// sub-screen buttons are built with these labels on navigation).
	private InputMode _inputMode = InputMode.KeyboardMouse;
	private bool _smoothEdges = true;
	private bool _autoSave = true;

	public override void _Ready()
	{
		Layer = 11; // above the main menu (layer 10)

		var backdrop = new ColorRect { Color = new Color(0.05f, 0.06f, 0.11f, 0.94f) };
		backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(backdrop);

		_panel = new Control();
		_panel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_panel);

		Rebuild();
		Visible = false; // Main shows it explicitly
	}

	/// Open on the category list.
	public void Open()
	{
		_view = View.Categories;
		Rebuild();
		Visible = true;
	}

	/// Close and notify Main (back to the main menu).
	public void Close()
	{
		Visible = false;
		Closed?.Invoke();
	}

	// ---------- Dynamic labels (Main refreshes after pick changes) ----------

	public void SetInputMode(InputMode mode)
	{
		_inputMode = mode;
		if (_view == View.Controls && _inputButton != null && GodotObject.IsInstanceValid(_inputButton))
		{
			_inputButton.Text = $"Input: {ModeName(mode)}  (cycle)";
			if (_descriptionLabel != null && GodotObject.IsInstanceValid(_descriptionLabel))
			{
				_descriptionLabel.Text = InputOptions.ControlsText(mode);
			}
		}
	}

	public void SetSmoothEdges(bool on)
	{
		_smoothEdges = on;
		if (_view == View.Graphics && _smoothButton != null && GodotObject.IsInstanceValid(_smoothButton))
		{
			_smoothButton.Text = $"Smooth edges: {(on ? "ON" : "OFF")}";
		}
	}

	public void SetAutoSave(bool on)
	{
		_autoSave = on;
		if (_view == View.Replays && _autoSaveButton != null && GodotObject.IsInstanceValid(_autoSaveButton))
		{
			_autoSaveButton.Text = $"Auto-save replays: {(on ? "ON" : "OFF")}";
		}
	}

	public static string ModeName(InputMode mode) => mode switch
	{
		InputMode.Touch => "Touch",
		InputMode.KeyboardOnly => "Keyboard only",
		InputMode.KeyboardMouse => "Keyboard + mouse",
		InputMode.MouseOnly => "Mouse only",
		_ => mode.ToString(),
	};

	// ---------- Building the current view ----------

	private void Rebuild()
	{
		foreach (Control child in _panel.GetChildren())
		{
			child.QueueFree();
		}
		_inputButton = null!;
		_smoothButton = null!;
		_autoSaveButton = null!;
		_descriptionLabel = null!;

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_panel.AddChild(center);

		var box = new VBoxContainer { CustomMinimumSize = new Vector2(520f, 0f) };
		box.AddThemeConstantOverride("separation", 12);
		center.AddChild(box);

		switch (_view)
		{
			case View.Categories:
				box.AddChild(Header("SETTINGS"));
				box.AddChild(MakeButton("Controls", () => Navigate(View.Controls)));
				box.AddChild(MakeButton("Graphics", () => Navigate(View.Graphics)));
				box.AddChild(MakeButton("Replays", () => Navigate(View.Replays)));
				box.AddChild(MakeButton("Back  (Esc)", Close));
				break;

			case View.Controls:
				box.AddChild(Header("CONTROLS"));
				_inputButton = MakeButton($"Input: {ModeName(_inputMode)}  (cycle)", () => InputModeRequested?.Invoke());
				box.AddChild(_inputButton);
				_descriptionLabel = MakeDescription(InputOptions.ControlsText(_inputMode));
				box.AddChild(_descriptionLabel);
				box.AddChild(MakeButton("Back  (Esc)", () => Navigate(View.Categories)));
				break;

			case View.Graphics:
				box.AddChild(Header("GRAPHICS"));
				_smoothButton = MakeButton($"Smooth edges: {(_smoothEdges ? "ON" : "OFF")}", () => SmoothEdgesRequested?.Invoke());
				box.AddChild(_smoothButton);
				box.AddChild(MakeButton("Back  (Esc)", () => Navigate(View.Categories)));
				break;

			case View.Replays:
				box.AddChild(Header("REPLAYS"));
				_autoSaveButton = MakeButton($"Auto-save replays: {(_autoSave ? "ON" : "OFF")}", () => AutoSaveRequested?.Invoke());
				box.AddChild(_autoSaveButton);
				_descriptionLabel = MakeDescription(
					"ON: every finished match saves itself (the last 20 kept). " +
					"OFF: the game-over screen asks before saving.");
				box.AddChild(_descriptionLabel);
				box.AddChild(MakeButton("Back  (Esc)", () => Navigate(View.Categories)));
				break;
		}
	}

	private void Navigate(View view)
	{
		_view = view;
		Rebuild();
	}

	private static Label Header(string text)
	{
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		label.AddThemeFontSizeOverride("font_size", 36);
		label.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.22f));
		return label;
	}

	/// Dim centered description line (what the current input mode does).
	private static Label MakeDescription(string text)
	{
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		label.AddThemeFontSizeOverride("font_size", 16);
		label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.6f));
		return label;
	}

	private static Button MakeButton(string text, Action onClick)
	{
		var button = new Button
		{
			Text = text,
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0f, 50f),
		};
		button.AddThemeFontSizeOverride("font_size", 22);
		button.Pressed += () => onClick();
		return button;
	}
}