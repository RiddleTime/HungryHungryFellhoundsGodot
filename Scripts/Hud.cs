using System;
using Godot;
using System.Collections.Generic;
using System.Linq;

namespace HungryHungryFellhounds;

/// HUD: one compact scoreboard plate (top-left) + a round/difficulty plate
/// (top-right) + a minimal bottom-right status card + the centred countdown.
///
/// The scoreboard is a single dark translucent plate with one row per
/// contestant — the readable core of the WC3 scoreboard, minus its gold
/// chrome: colored name on the left, an orange STONE marker for the carrier,
/// right-aligned lives; eliminated rows dim to "OUT". It reads on every arena
/// palette (the floating text it replaces did not). (No round timer — the
/// game is last-man-standing, user.)
///
/// UI policy (user): do NOT replicate the Warcraft III UI chrome — only the
/// essentials. One plate, one table, no borders or ornaments.
public partial class Hud : CanvasLayer
{
	private const int MaxLivesShown = 3;
	private const float RowHeight = 26f;
	private const float BoardWidth = 260f;

	private readonly List<PlayerView> _players = [];
	private readonly List<Label> _rowNames = [];
	private readonly List<Label> _rowStone = [];
	private readonly List<Label> _rowLives = [];
	private Control _board = null!;
	private Control _roundPlate = null!;
	private Label _roundLabel = null!;
	private Label _demoLabel = null!;
	private Label _cardLabel = null!;
	private Label _countdownLabel = null!;
	private Label _biteMessageLabel = null!;
	private Plate _replayBar = null!;
	private ColorRect _replayFill = null!;
	private Label _replayTimeLabel = null!;
	private ulong _goUntilMsec; // "GO!" flash auto-clear deadline (0 = none)

	// Change-gated writes (task beb373): Update assigns only what actually
	// changed — per-row state tuple, round-label key, status-card text, replay
	// time text key (m:ss quantizes: the string rebuilds once per second).
	private readonly List<(bool Out, int Lives, bool Holder)> _rowCache = [];
	private (int Round, string Detail) _lastRoundKey;
	private string _lastCardText = "";
	private (long ElapsedSec, long TotalSec, int Speed, bool Paused) _lastReplayTextKey;

	/// Rebuild the scoreboard for a new player set (menu count cycling):
	/// release the old plate + rows, then build fresh ones via Setup.
	public void Rebuild(List<PlayerView> players)
	{
		if (GodotObject.IsInstanceValid(_board))
		{
			_board.QueueFree();
		}
		// Free the aux labels too: Setup recreates them, and without this the
		// old round plate / countdown / demo badge / card linger parented and
		// stack on screen (duplicate round plates, stuck countdown digits).
		FreeAuxLabels();
		_players.Clear();
		_rowNames.Clear();
		_rowStone.Clear();
		_rowLives.Clear();
		_rowCache.Clear();
		Setup(players);
	}

	/// Queue-free the auxiliary labels (the round plate owns the round label as
	/// its child). Rebuild calls this before Setup recreates them.
	private void FreeAuxLabels()
	{
		foreach (Control node in new Control[] { _roundPlate, _demoLabel, _cardLabel, _countdownLabel, _biteMessageLabel, _replayBar })
		{
			if (GodotObject.IsInstanceValid(node))
			{
				node.QueueFree();
			}
		}
	}

	public void Setup(List<PlayerView> players)
	{
		_players.AddRange(players);

		// Scoreboard plate (top-left): dark translucent rounded panel, one row
		// per contestant. Columns: name (colored) | stone marker | lives.
		_board = new Plate
		{
			Position = new Vector2(16f, 16f),
			Size = new Vector2(BoardWidth, players.Count * RowHeight + 12f),
		};
		AddChild(_board);
		for (int i = 0; i < players.Count; i++)
		{
			float y = 6f + i * RowHeight;

			var name = new Label
			{
				Position = new Vector2(12f, y),
				Size = new Vector2(136f, RowHeight),
				Text = _players[i].PlayerName,
				VerticalAlignment = VerticalAlignment.Center,
			};
			name.AddThemeFontSizeOverride("font_size", 20);
			name.AddThemeColorOverride("font_color", _players[i].PlayerColor);
			_board.AddChild(name);

			var stone = new Label
			{
				Position = new Vector2(148f, y),
				Size = new Vector2(50f, RowHeight),
				Text = "",
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
			};
			stone.AddThemeFontSizeOverride("font_size", 13);
			stone.AddThemeColorOverride("font_color", new Color(0.95f, 0.55f, 0.15f));
			_board.AddChild(stone);

			var lives = new Label
			{
				Position = new Vector2(BoardWidth - 60f, y),
				Size = new Vector2(48f, RowHeight),
				Text = $"{Mathf.Clamp(_players[i].Lives, 0, MaxLivesShown)}/{MaxLivesShown}",
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center,
			};
			lives.AddThemeFontSizeOverride("font_size", 18);
			lives.AddThemeColorOverride("font_color", new Color(0.85f, 0.87f, 0.92f));
			_board.AddChild(lives);

			_rowNames.Add(name);
			_rowStone.Add(stone);
			_rowLives.Add(lives);
			_rowCache.Add((_players[i].Eliminated, Mathf.Clamp(_players[i].Lives, 0, MaxLivesShown), _players[i].IsHolder));
		}

		// Round/difficulty plate (top-right), same dark surface so both read
		// on every arena palette. Wide enough for the longest label
		// ("Procedural · hound Intercept · grass").
		_roundPlate = new Plate { Size = new Vector2(380f, 40f) };
		AddChild(_roundPlate);
		_roundLabel = new Label
		{
			Size = new Vector2(380f, 40f),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_roundLabel.AddThemeFontSizeOverride("font_size", 20);
		_roundLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.9f));
		_roundPlate.AddChild(_roundLabel);

		// Demo-mode badge (top-centre, under the plates); hidden outside demos.
		_demoLabel = new Label { Visible = false };
		_demoLabel.Text = "DEMO - all-AI training · SPACE/tap to exit";
		_demoLabel.AddThemeFontSizeOverride("font_size", 20);
		_demoLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.75f, 0.3f));
		_demoLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.6f));
		AddChild(_demoLabel);

		// Bottom-right status card (the essentials of the WC3 unit panel, no
		// chrome): who you are + stone state + one control-hint line (the
		// selected input mode's controls — Phase 4). The scoreboard already
		// carries lives, so the card drops them. Hidden when there is no human
		// contestant (demo / headless checks).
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

		// The post-bite "who got bitten" message (user): centred, shown for
		// ~2 s while the match is frozen between rounds.
		_biteMessageLabel = new Label { Visible = false };
		_biteMessageLabel.AddThemeFontSizeOverride("font_size", 44);
		_biteMessageLabel.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.4f));
		_biteMessageLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.8f));
		_biteMessageLabel.HorizontalAlignment = HorizontalAlignment.Center;
		AddChild(_biteMessageLabel);

		// Replay duration bar (top-centre, where the DEMO badge would sit —
		// the two never show together): dark plate + orange progress fill +
		// "REPLAY m:ss / m:ss" text. Driven by AppFlow per tick while watching.
		_replayBar = new Plate { Size = new Vector2(560f, 28f), Visible = false };
		AddChild(_replayBar);
		_replayFill = new ColorRect
		{
			Color = new Color(0.95f, 0.55f, 0.15f),
			Position = new Vector2(4f, 9f),
			Size = new Vector2(0f, 10f),
		};
		_replayBar.AddChild(_replayFill);
		_replayTimeLabel = new Label { Size = new Vector2(560f, 28f) };
		_replayTimeLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_replayTimeLabel.VerticalAlignment = VerticalAlignment.Center;
		_replayTimeLabel.AddThemeFontSizeOverride("font_size", 16);
		_replayTimeLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.95f));
		_replayTimeLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.8f));
		_replayBar.AddChild(_replayTimeLabel);
	}

	/// Show/hide the DEMO badge (all-AI training mode).
	public void SetDemo(bool demo)
	{
		_demoLabel.Visible = demo;
	}

	/// Replay duration bar (top-centre): orange fill = elapsed fraction of the
	/// recorded match, text = "REPLAY m:ss / m:ss" (+ speed / PAUSED marker).
	public void SetReplayProgress(long elapsedTicks, long totalTicks, int speed, bool paused)
	{
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_replayBar.Position = new Vector2(size.X / 2f - 280f, 60f);
		double frac = totalTicks > 0 ? Mathf.Clamp(elapsedTicks / (double)totalTicks, 0d, 1d) : 0d;
		_replayFill.Size = new Vector2((float)frac * 552f, 10f);
		// The text rebuilds only when the m:ss / speed / PAUSED state changes
		// (task beb373) — the fill above stays smooth, the string no longer
		// rebuilds every tick.
		long elapsedSec = Math.Max(0L, elapsedTicks) / CheckRunner.TicksPerSecond;
		long totalSec = Math.Max(0L, totalTicks) / CheckRunner.TicksPerSecond;
		if ((elapsedSec, totalSec, speed, paused) != _lastReplayTextKey)
		{
			_lastReplayTextKey = (elapsedSec, totalSec, speed, paused);
			string suffix = paused ? "  ·  PAUSED" : speed > 1 ? $"  ·  {speed}x" : "";
			_replayTimeLabel.Text =
				$"REPLAY  {FormatElapsedSec(elapsedSec)} / {FormatElapsedSec(totalSec)}{suffix}";
		}
		_replayBar.Visible = true;
	}

	/// Hide the replay duration bar (left replay / start any other mode).
	public void HideReplayBar() => _replayBar.Visible = false;

	private static string FormatElapsedSec(long seconds) => $"{seconds / 60}:{seconds % 60:00}";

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

	/// The post-bite message (user): "NAME was bitten!", centred, shown while
	/// the match is frozen between rounds. Empty text hides it.
	public void SetBiteMessage(string text)
	{
		if (text.Length == 0)
		{
			_biteMessageLabel.Visible = false;
			return;
		}
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_biteMessageLabel.Size = new Vector2(size.X, 0f);
		_biteMessageLabel.Position = new Vector2(0f, size.Y * 0.5f - 60f);
		_biteMessageLabel.Text = text;
		_biteMessageLabel.Visible = true;
	}

	/// Hide the transient centred text (countdown + bite message) and cancel any
	/// "GO!" flash. Used when leaving play/demo so a mid-countdown exit can't
	/// leave the digit stuck over the menu / the next match.
	public void ClearTransient()
	{
		_countdownLabel.Visible = false;
		_biteMessageLabel.Visible = false;
		_goUntilMsec = 0;
	}

	public void Update(int round, string detailLabel)
	{
		// The "GO!" flash auto-clears shortly after the round starts.
		if (_goUntilMsec != 0 && Time.GetTicksMsec() > _goUntilMsec)
		{
			_goUntilMsec = 0;
			_countdownLabel.Visible = false;
		}

		for (int i = 0; i < _players.Count; i++)
		{
			PlayerView player = _players[i];
			var state = (Out: player.Eliminated, Lives: Mathf.Clamp(player.Lives, 0, MaxLivesShown), Holder: player.IsHolder);
			if (_rowCache[i] == state)
			{
				continue; // nothing visible changed — skip the Text/Modulate writes
			}
			_rowCache[i] = state;
			if (player.Eliminated)
			{
				_rowLives[i].Text = "OUT";
				_rowStone[i].Text = "";
				_rowNames[i].Modulate = new Color(1f, 1f, 1f, 0.35f);
				_rowLives[i].Modulate = new Color(1f, 1f, 1f, 0.35f);
				_rowStone[i].Modulate = new Color(1f, 1f, 1f, 0.35f);
				continue;
			}

			_rowNames[i].Modulate = Colors.White;
			_rowLives[i].Modulate = Colors.White;
			_rowStone[i].Modulate = Colors.White;
			// ASCII-only: the bundled font may lack circle glyphs.
			_rowLives[i].Text = $"{state.Lives}/{MaxLivesShown}";
			_rowStone[i].Text = player.IsHolder ? "STONE" : "";
		}

		// (No round timer — last-man-standing, user.)
		if ((round, detailLabel) != _lastRoundKey)
		{
			_lastRoundKey = (round, detailLabel);
			_roundLabel.Text = $"Round {round} · {detailLabel}";
		}
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_roundPlate.Position = new Vector2(size.X - 396f, 16f);

		if (_demoLabel.Visible)
		{
			_demoLabel.Position = new Vector2(size.X / 2f - 170f, 68f);
		}

		UpdateStatusCard();
	}

	/// Minimal control-scheme card, bottom-right (see class comment).
	private void UpdateStatusCard()
	{
		PlayerView? human = _players.FirstOrDefault(p => p.IsHuman);
		if (human == null)
		{
			_cardLabel.Visible = false;
			return;
		}

		_cardLabel.Visible = true;
		string state = human.Eliminated
			? "OUT - spectating"
			: (human.IsHolder ? "CARRYING THE FELSTONE" : "waiting for the stone");
		string hint = InputOptions.ControlsText(InputOptions.Mode);
		string text = $"{human.PlayerName} · {state}\n{hint}";
		if (text != _lastCardText)
		{
			_lastCardText = text;
			_cardLabel.Text = text;
		}
		Vector2 size = GetViewport().GetVisibleRect().Size;
		_cardLabel.Position = new Vector2(size.X - 464f, size.Y - 84f);
	}

	/// Hide/show the status card (cleared when leaving play for the menu, so a
	/// stale "CARRYING THE FELSTONE" doesn't linger over the attract chase).
	public void SetStatusCardVisible(bool visible) => _cardLabel.Visible = visible;

	/// Dark translucent rounded plate behind the scoreboard and the round
	/// label: one readable surface for every arena palette (the WC3 scoreboard
	/// was readable over snow/lava/grass for exactly this reason — no chrome,
	/// just the surface).
	private sealed partial class Plate : Control
	{
		private static readonly Color Bg = new Color(0.05f, 0.07f, 0.11f, 0.72f);
		private const float Radius = 8f;

		public override void _Draw()
		{
			float w = Size.X;
			float h = Size.Y;
			DrawRect(new Rect2(Radius, 0f, w - 2f * Radius, h), Bg);
			DrawRect(new Rect2(0f, Radius, w, h - 2f * Radius), Bg);
			DrawCircle(new Vector2(Radius, Radius), Radius, Bg);
			DrawCircle(new Vector2(w - Radius, Radius), Radius, Bg);
			DrawCircle(new Vector2(Radius, h - Radius), Radius, Bg);
			DrawCircle(new Vector2(w - Radius, h - Radius), Radius, Bg);
		}
	}
}