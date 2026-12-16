using System;
using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// The replays list screen (replay system Phase 2): one line per saved replay
/// — date / players / winner / duration — pick one to watch it again. Built in
/// code like MenuScreen / SettingsScreen (no assets).
///
/// Input paths (repo rule — keyboard, mouse AND touch):
///   - mouse / touch: click a replay's button to play it; the X beside it
///     deletes that replay from disk; "Back" returns.
///   - keyboard: Space plays the newest replay, Esc backs out (AppFlow drives).
public partial class ReplayListScreen : CanvasLayer
{
	/// Play the replay at the given path.
	public event Action<string>? PlayRequested;
	/// Leave the list back to the main menu.
	public event Action? Closed;

	private readonly List<ReplayEntry> _entries = [];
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
		Rebuild();
		Visible = true;
	}

	/// Close and notify (back to the main menu).
	public void Close()
	{
		Visible = false;
		Closed?.Invoke();
	}

	/// Play the newest replay (no-op when the list is empty).
	public void Confirm()
	{
		if (_entries.Count > 0)
		{
			PlayRequested?.Invoke(_entries[0].Path);
		}
	}

	private void Rebuild()
	{
		foreach (Control child in _panel.GetChildren())
		{
			child.QueueFree();
		}

		var backdrop = new ColorRect { Color = new Color(0.05f, 0.06f, 0.11f, 0.94f) };
		backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_panel.AddChild(backdrop);

		// Root column inset from the screen edges; the rows live in a scroll
		// area so a long list never overflows (Auto vertical scrollbar).
		var root = new VBoxContainer();
		root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		root.OffsetLeft = 60f; // FullRect anchors + offsets = the inset margins
		root.OffsetTop = 40f;
		root.OffsetRight = -60f;
		root.OffsetBottom = -40f;
		root.AddThemeConstantOverride("separation", 10);
		_panel.AddChild(root);

		var title = new Label
		{
			Text = "REPLAYS",
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		title.AddThemeFontSizeOverride("font_size", 40);
		title.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.22f));
		root.AddChild(title);

		var scroll = new ScrollContainer
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		root.AddChild(scroll);

		var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		rows.AddThemeConstantOverride("separation", 8);
		scroll.AddChild(rows);

		if (_entries.Count == 0)
		{
			var empty = new Label
			{
				Text = "No replays saved yet — play a match first.",
				HorizontalAlignment = HorizontalAlignment.Center,
			};
			empty.AddThemeFontSizeOverride("font_size", 20);
			empty.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.6f));
			rows.AddChild(empty);
		}
		foreach (ReplayEntry entry in _entries)
		{
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 8);

			var play = MakeButton(EntryLabel(entry), () => PlayRequested?.Invoke(entry.Path));
			play.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			row.AddChild(play);

			// X: delete this replay from disk, then refresh the list.
			var del = MakeButton("X", () =>
			{
				ReplayFile.Delete(entry.Path);
				Open(ReplayFile.List());
			});
			del.CustomMinimumSize = new Vector2(56f, 46f);
			row.AddChild(del);

			rows.AddChild(row);
		}

		root.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 6f) });
		root.AddChild(MakeButton("Back  (Esc)", Close));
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
