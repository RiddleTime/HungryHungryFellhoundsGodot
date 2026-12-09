using Godot;
using System.Collections.Generic;
using System.Linq;

/// HUD: per-player life chips (top-left) + round/difficulty (top-right) +
/// round timer (top-centre). The carrier is marked so everyone can read the
/// hot potato at a glance.
public partial class Hud : CanvasLayer
{
	private const int MaxLivesShown = 3;

	private readonly List<Player> _players = new();
	private readonly List<Label> _chips = new();
	private Label _timerLabel = null!;
	private Label _roundLabel = null!;

	public void Setup(List<Player> players)
	{
		_players.AddRange(players);

		for (int i = 0; i < _players.Count; i++)
		{
			Player player = _players[i];
			var label = new Label { Position = new Vector2(24f, 20f + i * 34f) };
			label.AddThemeFontSizeOverride("font_size", 24);
			label.AddThemeColorOverride("font_color", player.PlayerColor);
			label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
			AddChild(label);
			_chips.Add(label);
		}

		_timerLabel = new Label { Position = new Vector2(580f, 16f) };
		_timerLabel.AddThemeFontSizeOverride("font_size", 40);
		_timerLabel.AddThemeColorOverride("font_color", Colors.White);
		_timerLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_timerLabel);

		_roundLabel = new Label { Position = new Vector2(900f, 24f) };
		_roundLabel.AddThemeFontSizeOverride("font_size", 24);
		_roundLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
		_roundLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_roundLabel);
	}

	public void Update(int round, float roundTimeRemaining, string difficultyName)
	{
		for (int i = 0; i < _players.Count; i++)
		{
			Player player = _players[i];
			if (player.Eliminated)
			{
				_chips[i].Text = $"{player.PlayerName}: OUT";
				_chips[i].Modulate = new Color(1f, 1f, 1f, 0.35f);
				continue;
			}

			_chips[i].Modulate = Colors.White;
			// ASCII-only: the bundled font may lack circle glyphs.
			string lives = $"{Mathf.Clamp(player.Lives, 0, MaxLivesShown)}/{MaxLivesShown}";
			string carrier = player.IsHolder ? "  <STONE>" : "";
			_chips[i].Text = $"{player.PlayerName}: {lives}{carrier}";
		}

		int seconds = Mathf.Max(0, Mathf.CeilToInt(roundTimeRemaining));
		_timerLabel.Text = $"{seconds / 60}:{seconds % 60:00}";
		float centerX = GetViewport().GetVisibleRect().Size.X / 2f;
		_timerLabel.Position = new Vector2(centerX - 60f, 16f);

		_roundLabel.Text = $"Round {round} · {difficultyName}";
		_roundLabel.Position = new Vector2(GetViewport().GetVisibleRect().Size.X - 260f, 24f);
	}
}
