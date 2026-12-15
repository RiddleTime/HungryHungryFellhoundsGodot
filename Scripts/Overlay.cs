using System.Collections.Generic;
using System.Linq;

using Godot;

namespace HungryHungryFellhounds;

/// One row of the game-over stats table (built by Main from the sim's
/// per-contestant PlayerStats).
public sealed class StatRow
{
	public string Name { get; set; } = "";
	public Color Color { get; set; } = Colors.White;
	public string Passes { get; set; } = "";
	public string Catches { get; set; } = "";
	public string LongestHold { get; set; } = "";
	public string TotalHold { get; set; } = "";
	public string Alive { get; set; } = "";
	public string Blinks { get; set; } = "";
	public string Slings { get; set; } = "";
	public bool Winner { get; set; }
}

/// Full-screen dim + title/subtitle + the per-match stats table. Used for the
/// game-over screen (the main menu lives in MenuScreen.cs). The table shows
/// every contestant's match stats: passes / catches / longest hold / total
/// hold / survived / blinks / sling kills — the winner's row lit, the rest
/// dimmed. Empty rows = no table (demo mode keeps the attract screen clean).
public partial class Overlay : CanvasLayer
{
	private const float RowHeight = 28f;

	private ColorRect _dim = null!;
	private Label _titleLabel = null!;
	private Label _subtitleLabel = null!;
	private Control? _statsTable;

	/// Game-over screen WITHOUT a stats table (demo / attract).
	public void Setup(string title, string subtitle) => Setup(title, subtitle, []);

	public void Setup(string title, string subtitle, IReadOnlyList<StatRow> rows)
	{
		if (_dim == null)
		{
			BuildUi();
		}

		Vector2 size = GetViewport().GetVisibleRect().Size;
		float top = size.Y * 0.12f;

		_titleLabel.Position = new Vector2(0f, top);
		_titleLabel.Size = new Vector2(size.X, 64f);
		_titleLabel.Text = title;

		_subtitleLabel.Position = new Vector2(0f, top + 72f);
		_subtitleLabel.Size = new Vector2(size.X, 80f);
		_subtitleLabel.Text = subtitle;

		BuildStatsTable(rows);
	}

	public void ShowOverlay()
	{
		Visible = true;
	}

	public void HideOverlay()
	{
		Visible = false;
	}

	/// Rebuild the stats table (player count can change between matches via the
	/// menu cycle, so the rows are rebuilt on every Setup). Empty rows hide it.
	private void BuildStatsTable(IReadOnlyList<StatRow> rows)
	{
		if (GodotObject.IsInstanceValid(_statsTable))
		{
			_statsTable.QueueFree();
			_statsTable = null;
		}
		if (rows.Count == 0)
		{
			return;
		}

		Vector2 size = GetViewport().GetVisibleRect().Size;
		// Column layout: name (left-aligned) + one centered stat column each.
		var columns = new (string header, float width)[]
		{
			("PLAYER", 200f),
			("PASS", 70f),
			("CATCH", 70f),
			("LONGEST", 95f),
			("TOTAL", 95f),
			("SURVIVED", 95f),
			("BLINK", 75f),
			("SLING", 75f),
		};
		float totalWidth = columns.Sum(c => c.width);
		float x = (size.X - totalWidth) * 0.5f;
		float headerY = size.Y * 0.12f + 160f;

		_statsTable = new Control { Position = new Vector2(0f, headerY) };
		AddChild(_statsTable);

		// Header row (dim, small).
		float hx = x;
		foreach ((string header, float width) in columns)
		{
			var label = new Label
			{
				Position = new Vector2(hx, 0f),
				Size = new Vector2(width, RowHeight),
				Text = header,
				HorizontalAlignment = HorizontalAlignment.Center,
			};
			label.AddThemeFontSizeOverride("font_size", 14);
			label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.55f));
			_statsTable.AddChild(label);
			hx += width;
		}

		for (int i = 0; i < rows.Count; i++)
		{
			StatRow row = rows[i];
			float y = RowHeight * (i + 1);
			string[] values = [row.Name, row.Passes, row.Catches, row.LongestHold,
				row.TotalHold, row.Alive, row.Blinks, row.Slings];
			float cx = x;
			for (int c = 0; c < values.Length; c++)
			{
				var label = new Label
				{
					Position = new Vector2(cx, y),
					Size = new Vector2(columns[c].width, RowHeight),
					Text = values[c],
					HorizontalAlignment = c == 0
						? HorizontalAlignment.Left
						: HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
				};
				label.AddThemeFontSizeOverride("font_size", 18);
				// Winner's row lit (full color name, bright values); everyone
				// else dimmed — the winner message above already names them.
				label.AddThemeColorOverride("font_color",
					c == 0
						? (row.Winner ? row.Color : row.Color * 0.55f)
						: new Color(1f, 1f, 1f, row.Winner ? 0.95f : 0.5f));
				_statsTable.AddChild(label);
				cx += columns[c].width;
			}
		}
	}

	private void BuildUi()
	{
		_dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f) };
		_dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_dim);

		_titleLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_titleLabel.AddThemeFontSizeOverride("font_size", 56);
		_titleLabel.AddThemeColorOverride("font_color", Colors.White);
		AddChild(_titleLabel);

		_subtitleLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
		};
		_subtitleLabel.AddThemeFontSizeOverride("font_size", 26);
		_subtitleLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
		AddChild(_subtitleLabel);
	}
}