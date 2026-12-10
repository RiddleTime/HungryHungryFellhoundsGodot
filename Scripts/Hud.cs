using Godot;
using System.Collections.Generic;
using System.Linq;

/// HUD: per-player life chips (top-left) + round/difficulty (top-right) +
/// round timer (top-centre) + a minimal bottom-right status card. The carrier
/// is marked so everyone can read the hot potato at a glance.
///
/// UI policy (user): do NOT replicate the Warcraft III UI chrome — only the
/// essentials that convey the control scheme, like the video's bottom-right
/// unit panel. Hence one compact card: who you are, lives, stone state and a
/// single control-hint line (keyboard or touch).
public partial class Hud : CanvasLayer
{
	private const int MaxLivesShown = 3;

	private readonly List<Player> _players = new();
	private readonly List<Label> _chips = new();
	private Label _timerLabel = null!;
	private Label _roundLabel = null!;
	private Label _demoLabel = null!;
	private Label _cardLabel = null!;
	private Label _countdownLabel = null!;
	private ulong _goUntilMsec; // "GO!" flash auto-clear deadline (0 = none)
	private bool _touch;

	public void Setup(List<Player> players)
	{
		_players.AddRange(players);

		for (int i = 0; i < players.Count; i++)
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

		// Demo-mode badge (top-centre, under the timer); hidden outside demos.
		_demoLabel = new Label { Visible = false };
		_demoLabel.Text = "DEMO - all-AI training · SPACE/tap to exit";
		_demoLabel.AddThemeFontSizeOverride("font_size", 20);
		_demoLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.75f, 0.3f));
		_demoLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_demoLabel);

		// Bottom-right status card (the essentials of the WC3 unit panel, no
		// chrome): local player's lives + stone state + one control-hint line.
		// Hidden when there is no human contestant (demo / headless checks).
		_touch = DisplayServer.IsTouchscreenAvailable();
		_cardLabel = new Label { Visible = false, Size = new Vector2(440f, 0f) };
		_cardLabel.HorizontalAlignment = HorizontalAlignment.Right;
		_cardLabel.AddThemeFontSizeOverride("font_size", 20);
		_cardLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.9f));
		_cardLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_cardLabel);

		// The big centred pre-round countdown (3-2-1 … GO!).
		_countdownLabel = new Label { Visible = false };
		_countdownLabel.AddThemeFontSizeOverride("font_size", 96);
		_countdownLabel.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.6f, 0.95f));
		_countdownLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.8f));
		_countdownLabel.HorizontalAlignment = HorizontalAlignment.Center;
		AddChild(_countdownLabel);
	}

	/// Show/hide the DEMO badge (all-AI training mode).
	public void SetDemo(bool demo)
	{
		_demoLabel.Visible = demo;
	}

	/// The big centred countdown (user): "3"/"2"/"1" during the round
	/// intro; "GO!" flashes at the start and auto-clears shortly after
	/// (Update decays it). Empty text hides it.
	public void SetCountdown(string text)
	{
		if (text.Length == 0)
		{
			_countdownLabel.Visible = false;
			_goUntilMsec = 0;
			return;
		}
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_countdownLabel.Size = new Vector2(size.X, 0f);
		_countdownLabel.Position = new Vector2(0f, size.Y * 0.5f - 100f);
		_countdownLabel.Text = text;
		_countdownLabel.Visible = true;
		_goUntilMsec = text == "GO!" ? Time.GetTicksMsec() + 600UL : 0UL;
	}

	public void Update(int round, float roundTimeRemaining, string difficultyName)
	{
		// The "GO!" flash auto-clears shortly after the round starts.
		if (_goUntilMsec != 0 && Time.GetTicksMsec() > _goUntilMsec)
		{
			_goUntilMsec = 0;
			_countdownLabel.Visible = false;
		}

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
		_roundLabel.Position = new Vector2(GetViewport().GetVisibleRect().Size.X - 380f, 24f);

		if (_demoLabel.Visible)
		{
			_demoLabel.Position = new Vector2(centerX - 170f, 62f);
		}

		UpdateStatusCard();
	}

	/// Minimal control-scheme card, bottom-right (see class comment).
	private void UpdateStatusCard()
	{
		Player? human = _players.FirstOrDefault(p => p.IsHuman);
		if (human == null)
		{
			_cardLabel.Visible = false;
			return;
		}

		_cardLabel.Visible = true;
		string state = human.Eliminated
			? "OUT - spectating"
			: (human.IsHolder ? "CARRYING THE FELSTONE" : "waiting for the stone");
		string hint = _touch
			? "stick = move · PASS pad = pass"
			: "mouse = move · click = pass";
		_cardLabel.Text = $"{human.PlayerName} · lives {Mathf.Clamp(human.Lives, 0, MaxLivesShown)}/{MaxLivesShown} · {state}\n{hint}";
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_cardLabel.Position = new Vector2(size.X - 464f, size.Y - 84f);
	}
}