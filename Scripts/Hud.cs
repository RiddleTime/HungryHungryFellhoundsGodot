using Godot;
using System.Collections.Generic;

/// Minimal HUD: per-player score chips (top-left) + countdown timer (top-centre).
public partial class Hud : CanvasLayer
{
	private readonly List<Fellhound> _fellhounds = new();
	private readonly List<Label> _scoreLabels = new();
	private Label _timerLabel = null!;

	public void Setup(List<Fellhound> fellhounds)
	{
		_fellhounds.AddRange(fellhounds);

		for (int i = 0; i < _fellhounds.Count; i++)
		{
			Fellhound fellhound = _fellhounds[i];
			var label = new Label { Position = new Vector2(24f, 20f + i * 34f) };
			label.AddThemeFontSizeOverride("font_size", 24);
			label.AddThemeColorOverride("font_color", fellhound.PlayerColor);
			label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
			AddChild(label);
			_scoreLabels.Add(label);
		}

		_timerLabel = new Label { Position = new Vector2(580f, 16f) };
		_timerLabel.AddThemeFontSizeOverride("font_size", 40);
		_timerLabel.AddThemeColorOverride("font_color", Colors.White);
		_timerLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_timerLabel);
	}

	public void Update(float timeRemaining)
	{
		for (int i = 0; i < _fellhounds.Count; i++)
		{
			_scoreLabels[i].Text = $"{_fellhounds[i].PlayerName}: {_fellhounds[i].Score}";
		}

		int seconds = Mathf.Max(0, Mathf.CeilToInt(timeRemaining));
		_timerLabel.Text = $"{seconds / 60}:{seconds % 60:00}";

		float centerX = GetViewport().GetVisibleRect().Size.X / 2f;
		_timerLabel.Position = new Vector2(centerX - 60f, 16f);
	}
}