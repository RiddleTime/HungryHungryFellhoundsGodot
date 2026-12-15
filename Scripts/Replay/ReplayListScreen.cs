using System;
using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// The replays list screen (replay system Phase 2): one line per saved replay
/// — date / players / winner / duration — pick one to watch it again. Built in
/// code like MenuScreen / SettingsScreen (no assets).
///
/// Input paths (repo rule — keyboard, mouse AND touch):
///   - mouse / touch: click a replay's button to play it; "Back" returns.
///   - keyboard: arrows move the selection (▶ marker), Space plays it,
///     Esc backs out (AppFlow drives the actions).
public partial class ReplayListScreen : CanvasLayer
{
	/// Play the replay at the given path.
	public event Action<string>? PlayRequested;
	/// Leave the list back to the main menu.
	public event Action? Closed;

	private readonly List<ReplayEntry> _entries = [];
	private int _selected;
	private readonly List<Button> _buttons = [];
	private Control _panel = null!;

	public override void _Ready()
	{
		Layer = 11; // above the main menu (layer 10)
		_panel = new Control();
		_panel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_panel);
		Visible = false; // opened explicitly
	}

	/// Open on the list of saved replays (newest first).
	public void Open(IReadOnlyList<ReplayEntry> entries)
	{
		_entries.Clear();
		_entries.AddRange(entries);
		_selected = 0;
		Rebuild();
		Visible = true;
	}

	/// Close and notify (back to the main menu).
	public void Close()
	{
		Visible = false;
		Closed?.Invoke();
	}

	public void SelectUp()
	{
		if (_selected > 0)
		{
			_selected--;
			RefreshMarkers();
		}
	}

	public void SelectDown()
	{
		if (_selected < _entries.Count - 1)
		{
			_selected++;
			RefreshMarkers();
		}
	}

	/// Play the selected replay (no-op when the list is empty).
	public void Confirm()
	{
		if (_entries.Count > 0)
		{
			PlayRequested?.Invoke(_entries[_selected].Path);
		}
	}

	private void Rebuild()
	{
		foreach (Control child in _panel.GetChildren())
		{
			child.QueueFree();
		}
		_buttons.Clear();

		var backdrop = new ColorRect { Color = new Color(0.05f, 0.06f, 0.11f, 0.94f) };
		backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_panel.AddChild(backdrop);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_panel.AddChild(center);

		var box = new VBoxContainer { CustomMinimumSize = new Vector2(640f, 0f) };
		box.AddThemeConstantOverride("separation", 10);
		center.AddChild(box);

		var title = new Label
		{
			Text = "REPLAYS",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		title.AddThemeFontSizeOverride("font_size", 40);
		title.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.22f));
		box.AddChild(title);

		if (_entries.Count == 0)
		{
			var empty = new Label
			{
				Text = "No replays saved yet — play a match first.",
				HorizontalAlignment = HorizontalAlignment.Center,
			};
			empty.AddThemeFontSizeOverride("font_size", 20);
			empty.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.6f));
			box.AddChild(empty);
		}
		foreach (ReplayEntry entry in _entries)
		{
			var button = MakeButton(EntryLabel(entry), () => PlayRequested?.Invoke(entry.Path));
			_buttons.Add(button);
			box.AddChild(button);
		}
		RefreshMarkers();

		box.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 6f) });
		box.AddChild(MakeButton("Back  (Esc)", Close));
	}

	private void RefreshMarkers()
	{
		for (int i = 0; i < _buttons.Count; i++)
		{
			if (GodotObject.IsInstanceValid(_buttons[i]))
			{
				_buttons[i].Text = (i == _selected ? "▶ " : "   ") + EntryLabel(_entries[i]);
			}
		}
	}

	private static string EntryLabel(ReplayEntry entry) =>
		$"{entry.DateLabel} · {entry.PlayerCount} players · winner {entry.WinnerName} · {entry.DurationSeconds:F0}s";

	private static Button MakeButton(string text, Action onClick)
	{
		var button = new Button
		{
			Text = text,
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0f, 46f),
		};
		button.AddThemeFontSizeOverride("font_size", 20);
		button.Pressed += () => onClick();
		return button;
	}
}
