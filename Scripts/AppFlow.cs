using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The app state machine (Phase 1 split from Main): owns the lifecycle
/// (Menu / Playing / Demo / GameOver transitions), the round-intro countdown,
/// the post-bite message beat and the victory beat, the menu flow (picks /
/// settings / campaign), the contestant lifecycle, the HUD wiring, and the
/// feedback-event handlers (SFX / logs / round flow).
///
/// No gameplay math lives here — MatchSimulation owns that; InputRouter owns
/// human input; Main keeps construction + wiring only.
public sealed class AppFlow
{
	private static readonly (string name, string color)[] PlayerTable =
	{
		("You", "#e74c3c"),
		("Rival 2", "#3498db"),
		("Rival 3", "#2ecc71"),
		("Rival 4", "#f1c40f"),
		("Rival 5", "#9b59b6"),
		("Rival 6", "#16a085"),
		("Rival 7", "#fd79a8"),
		("Rival 8", "#a3cb38"),
	};

	private readonly MatchSimulation _sim;
	private readonly MatchConfig _config;
	private readonly MatchStats _stats;
	private readonly InputRouter _input;
	private readonly Hud _hud;
	private readonly MenuScreen _menu;
	private readonly SettingsScreen _settings;
	private readonly Overlay _gameOverOverlay;
	private readonly TouchPads _touchPads;
	private readonly TouchStick _touchStick;
	private readonly Sfx _sfx;
	private readonly FelhoundView _houndView;
	private readonly ArenaView _arenaView;
	private readonly MenuAttract _menuAttract;

	/// The stone view — set by Main after the contestants are created (the
	/// original child order: hound, players, stone; the stone draws last / on
	/// top). Wired before the first tick.
	public FelStoneView StoneView { get; set; } = null!;

	/// The checks (wired by Main after construction — CheckRunner needs the
	/// contestant views this class owns).
	public CheckRunner Checks { get; set; } = null!;

	// Menu picks (player count + difficulty index) as one value object.
	private MenuSelection _selection;
	private int _difficultyIndex = 1; // index into AiProfile.All (menu cycling)

	// The contestant views (shared with CheckRunner / HUD / SyncViews; the list
	// instance is handed out at construction and refilled in place on rebuild).
	public List<PlayerView> PlayerViews { get; } = [];

	private GameState _state = GameState.Menu;
	private float _roundIntro;
	// Post-bite "who got bitten" beat (user): ~2 s frozen message before the
	// next round starts. 0 = no beat running.
	private float _biteMessageTimer;
	// Victory beat (user): after the match is decided (one survivor left) the game
	// keeps running ~1 s so the winner's survival time ends up strictly the longest
	// ("tamed the hound") before the score screen. 0 = no beat running.
	private float _victoryTimer;

	// Demo mode (all-AI training/spectator).
	private bool _demo;
	private float _demoWatch;
	// Rate-limit the "denied" blip so spamming the pass / blink button does not
	// machine-gun the sound.
	private float _denyBlip;
	private float _tpDenyBlip;

	/// Campaign rung being played (null = normal play). See Campaign.cs.
	private int? _campaignLevel;

	/// Where the match is in its lifecycle (the input router's gates read this).
	public GameState State => _state;
	/// The round-intro countdown remaining (the input router's gates read this).
	public float RoundIntro => _roundIntro;

	public AppFlow(
		MatchSimulation sim,
		MatchConfig config,
		MatchStats stats,
		InputRouter input,
		Hud hud,
		MenuScreen menu,
		SettingsScreen settings,
		Overlay gameOverOverlay,
		TouchPads touchPads,
		TouchStick touchStick,
		Sfx sfx,
		FelhoundView houndView,
		ArenaView arenaView,
		MenuAttract menuAttract,
		int difficultyIndex)
	{
		_sim = sim;
		_config = config;
		_stats = stats;
		_input = input;
		_hud = hud;
		_menu = menu;
		_settings = settings;
		_gameOverOverlay = gameOverOverlay;
		_touchPads = touchPads;
		_touchStick = touchStick;
		_sfx = sfx;
		_houndView = houndView;
		_arenaView = arenaView;
		_menuAttract = menuAttract;
		_selection = new MenuSelection(_config.PlayerCount, difficultyIndex);
		_difficultyIndex = difficultyIndex;
	}

	// ---------- Contestant lifecycle ----------

	/// Create the contestants (sim state + views) for the current player count.
	/// Menu cycling rebuilds them in place (see RebuildContestants).
	public void CreateContestants()
	{
		bool allAi = _config.Mode != RuntimeMode.Normal;
		// Contestants start spread evenly on a ring inside the arena — scales to
		// any player count (1..8). The radius derives from the arena's inscribed
		// circle, so every spawn is clear of the wall.
		Vector2 ringCenter = _sim.Arena.Center;
		float ringRadius = _sim.Arena.InscribedRadius - 70f;
		for (int i = 0; i < _config.PlayerCount; i++)
		{
			var state = new SimPlayer
			{
				Index = i,
				Name = PlayerTable[i].name,
				Color = Color.FromString(PlayerTable[i].color, Colors.White),
				IsHuman = i == 0 && !allAi,
				Profile = i == 0 ? AiProfile.Normal : _config.Difficulty,
			};
			_sim.AddPlayer(state);

			var view = new PlayerView { Name = PlayerTable[i].name, State = state };
			_arenaView.AddChild(view);
			view.BuildVisuals();
			// Menu-state rebuilds (player cycling) keep the fresh contestants
			// hidden behind the attract chase too.
			view.MenuHidden = _state == GameState.Menu;

			float angle = -Mathf.Pi / 2f + i * Mathf.Tau / _config.PlayerCount;
			Vector2 spawn = ringCenter + new Vector2(
				Mathf.Cos(angle) * ringRadius,
				Mathf.Sin(angle) * ringRadius);
			view.GlobalPosition = ViewSpace.World(spawn);
			state.Position = spawn;

			PlayerViews.Add(view);
		}
	}

	/// Menu count cycling: free the old contestants + views and recreate them
	/// for the new count IN PLACE (no scene reload). The HUD scoreboard rebuilds.
	private void RebuildContestants()
	{
		foreach (PlayerView view in PlayerViews)
		{
			view.QueueFree();
		}
		PlayerViews.Clear();
		_sim.Players.Clear();
		CreateContestants();
		_hud.Rebuild(PlayerViews);
	}

	// ---------- Menu ----------

	public void ShowMenu()
	{
		_menu.Visible = true;
		_menuAttract.Visible = true; // the attract chase shows only on the menu
		SetMatchEntitiesVisible(false); // the frozen match hides behind it
		_arenaView.Visible = false; // no arena behind the menu either
		_hud.Visible = false; // no HUD plates over the menu
		ApplyTouchUi();
	}

	private void HideMenu()
	{
		_menu.Visible = false;
		_menuAttract.Visible = false;
		SetMatchEntitiesVisible(true);
		_arenaView.Visible = true;
		_hud.Visible = true;
		ApplyTouchUi();
	}

	/// Show/hide the match entities (players, hound, stone): hidden while the
	/// menu is up so only the attract chase shows; visible once play starts.
	private void SetMatchEntitiesVisible(bool on)
	{
		foreach (PlayerView view in PlayerViews)
		{
			view.MenuHidden = !on;
		}
		_houndView.Visible = on;
		StoneView.Visible = on && _sim.Stone.Visible;
	}

	/// Show/activate the touch UI (pads + stick) per the input mode and the game
	/// state: only in Touch mode AND while the match is live (never in headless
	/// checks). Called on every state transition and on a mode change (Phase 4:
	/// Touch mode is forceable on any device). The stick's Active flag only gates
	/// touch input — Visible hides its drawn ring/knob in the other modes.
	private void ApplyTouchUi()
	{
		bool on = InputOptions.Mode == InputMode.Touch &&
			_config.Mode != RuntimeMode.HeadlessCheck &&
			(_state == GameState.Playing || _state == GameState.Demo);
		if (GodotObject.IsInstanceValid(_touchPads))
		{
			_touchPads.Visible = on;
		}
		if (GodotObject.IsInstanceValid(_touchStick))
		{
			_touchStick.Visible = on;
			_touchStick.Active = on;
		}
	}

	public void SyncMenuLabels()
	{
		_menu.SetDifficulty(_config.Difficulty.Name);
		_menu.SetPlayers(_config.PlayerCount);
		_menu.SetCampaignLevel(Campaign.UnlockedLevel);
	}

	public void CycleDifficulty()
	{
		_selection = _selection with
		{
			DifficultyIndex = (_selection.DifficultyIndex + 1) % AiProfile.All.Count,
		};
		_difficultyIndex = _selection.DifficultyIndex;
		_config.Difficulty = AiProfile.Materialize(AiProfile.All[_selection.DifficultyIndex]);
		SyncMenuLabels();
	}

	public void CyclePlayers()
	{
		_selection = _selection with
		{
			PlayerCount = _selection.PlayerCount >= MatchConfig.MaxPlayers
				? 4
				: _selection.PlayerCount + 1,
		};
		_config.PlayerCount = _selection.PlayerCount;
		RebuildContestants();
		SyncMenuLabels();
	}

	public void CycleSmoothEdges()
	{
		VisualOptions.Antialiased = !VisualOptions.Antialiased;
		_settings.SetSmoothEdges(VisualOptions.Antialiased);
		SyncMenuLabels();
	}

	/// Cycle the control scheme (Phase 4 input-type options); persists via
	/// InputOptions.Mode. Reachable from the Settings > Controls sub-screen.
	public void CycleInputMode()
	{
		InputOptions.Mode = NextInputMode(InputOptions.Mode);
		_settings.SetInputMode(InputOptions.Mode);
		_menu.SetHint(InputOptions.ControlsText(InputOptions.Mode));
		ApplyTouchUi();
	}

	private static InputMode NextInputMode(InputMode mode) => mode switch
	{
		InputMode.Touch => InputMode.KeyboardOnly,
		InputMode.KeyboardOnly => InputMode.KeyboardMouse,
		InputMode.KeyboardMouse => InputMode.MouseOnly,
		InputMode.MouseOnly => InputMode.Touch,
		_ => InputMode.KeyboardMouse,
	};

	/// Open the Settings sub-menu (hide the main menu + touch pads).
	public void OpenSettings()
	{
		_menu.Visible = false;
		_menuAttract.Visible = false;
		_settings.SetInputMode(InputOptions.Mode);
		_settings.SetSmoothEdges(VisualOptions.Antialiased);
		_settings.Open();
		ApplyTouchUi();
	}

	/// Close the Settings sub-menu back to the main menu (fires Closed -> ShowMenu).
	public void CloseSettings() => _settings.Close();

	public void StartCampaign()
	{
		_campaignLevel = Campaign.UnlockedLevel;
		StartGame();
	}

	// ---------- Game flow ----------

	public void StartGame(bool demo = false)
	{
		_demo = demo;
		_houndView.ShowArc = demo;
		// Demo mode is all-AI: P1 is never human there (and never in headless checks).
		_sim.Players[0].IsHuman = !demo && _config.Mode != RuntimeMode.HeadlessCheck;

		_sim.ResetMatch();

		_state = demo ? GameState.Demo : GameState.Playing;
		HideMenu();
		_gameOverOverlay.HideOverlay();
		_hud.SetDemo(demo);
		StartRound();
	}

	private void StartRound()
	{
		_sim.StartRound();
		_roundIntro = _config.RoundIntroDuration;
		_victoryTimer = 0f; // cancel any victory beat carried over from a previous match

		// Difficulty-scaled reaction: the hound's redirect reaction time mirrors
		// the difficulty profile's ReactionTime.
		_sim.Hound.ReactionTime = _config.Difficulty.ReactionTime;
		_sim.Hound.Mode = ResolveHoundMode();

		// User invariant: a fresh round must start with a fresh KAMEHAME charge.
		Checks.NoteRoundStart();

		_arenaView.ApplyVariant(_sim.Round); // palette rotates per round
		_hud.Update(_sim.Round, RoundLabel());
	}

	/// GO! — the countdown ended: reveal a random carrier, hand them the stone,
	/// and the hound starts moving.
	private void BeginPlay()
	{
		_sim.BeginPlay();
		SimPlayer holder = _sim.Players[_sim.Stone.HolderIndex];
		_hud.Update(_sim.Round, RoundLabel());
		GD.Print($"[round {_sim.Round}] carrier: {holder.Name} (hound base speed {Mathf.RoundToInt(_sim.Hound.BaseRoundSpeed)}, mode {_sim.Hound.Mode})");
	}

	private string RoundLabel() =>
		$"{_config.Difficulty.Name} · hound {_sim.Hound.Mode} · {_arenaView.CurrentVariantName}";

	/// Per-round hound pursuit mode. Fixed choice from the CLI/config wins; Mix
	/// rolls per round with weights by difficulty.
	private HoundMode ResolveHoundMode()
	{
		if (_config.HoundModeChoice != HoundMode.Mix)
		{
			return _config.HoundModeChoice;
		}
		double roll = _config.Rng.NextDouble();
		if (_config.Difficulty.HoundSpeedMult < 0.9f)
		{
			return roll < 0.8 ? HoundMode.Seek : HoundMode.Intercept;
		}
		if (_config.Difficulty.HoundSpeedMult > 1.05f)
		{
			return roll < 0.25 ? HoundMode.Seek : (roll < 0.65 ? HoundMode.Intercept : HoundMode.CutOff);
		}
		return roll < 0.4 ? HoundMode.Seek : (roll < 0.8 ? HoundMode.Intercept : HoundMode.CutOff);
	}

	// ---------- Feedback events (Main wires these to the simulation) ----------

	public void OnSimPassed(int from, int to)
	{
		_sfx.Throw(_sim.Players[from].Position);
		Checks.LogPass(from, to);
	}

	public void OnSimCaught(int receiver)
	{
		// Catch feedback: a distinct chime when YOU receive the stone.
		if (_sim.Players[receiver].IsHuman)
		{
			_sfx.CatchYou(_sim.Players[receiver].Position);
		}
		else
		{
			_sfx.CatchOther(_sim.Players[receiver].Position);
		}
	}

	public void OnSimBlinked(Vector2 at) => _sfx.Blink(at);

	public void OnSimBlinkDenied(int index)
	{
		if (_tpDenyBlip <= 0f)
		{
			_sfx.BlockedPass(_sim.Players[index].Position);
			_tpDenyBlip = DenyBlipSeconds;
		}
	}

	/// A human pass was denied by the cooldown: the soft "denied" blip
	/// (rate-limited so spamming the pass button does not machine-gun it).
	public void OnSimPassDenied(int index)
	{
		if (_denyBlip <= 0f)
		{
			_sfx.BlockedPass(_sim.Players[index].Position);
			_denyBlip = DenyBlipSeconds;
		}
	}

	/// A bite (or the round-timeout "stone burn"): the sim already updated lives /
	/// elimination / stats and raised this event; the app owns the round flow +
	/// the hound's elastic squash impulse.
	public void OnSimBitten(int victimIndex, string reason)
	{
		SimPlayer victim = _sim.Players[victimIndex];
		_houndView.OnBite(); // elastic squash impulse on the hound
		GD.Print($"[bite] {victim.Name} {reason} - lives left: {victim.Lives}");

		if (victim.Eliminated)
		{
			GD.Print($"[out] {victim.Name} is eliminated - the rest spend eternity in hell");
		}

		if (Survivors() <= 1)
		{
			// The match is decided (one survivor left) — let the game RUN one more
			// second so the winner's survival time ends up strictly the longest
			// ("tamed the hound") before the score screen (user). Bites are
			// suppressed so the hound cannot eliminate the winner during the beat.
			_sim.BitesEnabled = false;
			_victoryTimer = VictoryBeatSeconds;
			GD.Print($"[victory-beat] match decided - running {VictoryBeatSeconds}s so the winner's survival time is the longest");
		}
		else if (_config.Mode != RuntimeMode.HeadlessCheck)
		{
			// User: everyone sees WHO got bitten for ~2 s before the next round.
			StartBiteMessage(victim);
		}
		else
		{
			// Headless: straight to the next round (StartRound resets the
			// countdown + hound reaction + HUD; the sim does the gameplay reset).
			StartRound();
		}
	}

	/// User: a bite pauses the match so EVERY contestant sees who was bitten
	/// (~2 s), then the next round starts. The sim is frozen during the beat.
	private void StartBiteMessage(SimPlayer victim)
	{
		_sim.SetSimulationEnabled(false); // freeze: a clean static beat, no re-bite
		_hud.SetBiteMessage($"{victim.Name} was bitten!");
		_biteMessageTimer = BiteMessageSeconds;
		GD.Print($"[bite-message] {victim.Name} was bitten - message {BiteMessageSeconds}s");
	}

	private int Survivors() => _sim.Players.Count(p => !p.Eliminated);

	// ---------- Exits ----------

	/// Leave the demo: back to the menu, simulation frozen, stick released.
	public void ExitDemo()
	{
		GD.Print($"[demo] stopped after {_stats.DemoChecks}s: watchdog checks={_stats.DemoChecks}, " +
			$"violations={_stats.DemoViolations}, passes={_stats.Passes}, bites={_stats.Bites}, " +
			$"rounds={_stats.RoundsCompleted}, survivors={Survivors()}");
		ExitToMenu();
	}

	/// Back to the menu from anywhere live: simulation frozen, menu shown.
	public void ExitToMenu()
	{
		_demo = false;
		_state = GameState.Menu;
		_sim.SetSimulationEnabled(false);

		_roundIntro = 0f; // cancel any in-flight round-intro countdown
		ShowMenu();
		_hud.SetDemo(false);
		_hud.ClearTransient(); // hide a stuck countdown / bite message over the menu
		_hud.SetStatusCardVisible(false); // no stale status card over the menu
		_gameOverOverlay.HideOverlay();
	}

	private void EndGame()
	{
		_state = GameState.GameOver;
		_menuAttract.Visible = false;
		_sim.SetSimulationEnabled(false);
		_sim.FinalizeStats(); // close the last carrier's hold into longest/total
		_hud.ClearTransient(); // no stuck countdown behind the game-over overlay
		ApplyTouchUi();

		SimPlayer? winner = _sim.Players.FirstOrDefault(p => !p.Eliminated);
		string message = winner == null
			? "Mutual destruction. Nobody goes home."
			: winner == _sim.Players[0]
				? "YOU SURVIVE! Sent back to earth - the fellhounds go hungry."
				: $"{winner.Name} survives... the rest spend eternity in hell.";

		// Stats table on the game-over screen — shown in demo mode too, so the
		// attract mode's match ends still display each contestant's stats.
		var rows = BuildStatRows(winner);
		foreach (StatRow row in rows)
		{
			GD.Print($"[stats] {row.Name}: {row.Passes} pass, {row.Catches} catch, " +
				$"longest hold {row.LongestHold}, total hold {row.TotalHold}, " +
				$"survived {row.Alive}, {row.Blinks} blink, {row.Slings} sling");
		}
		_gameOverOverlay.Setup("GAME OVER", $"{message}\nPress SPACE or tap to play again", rows);
		_gameOverOverlay.ShowOverlay();
		GD.Print($"[gameover] winner: {(winner?.Name ?? "none")} after {_sim.Round} rounds");
	}

	/// Game-over stats table rows: one per contestant — the winner (the survivor
	/// who "tamed the hound") on top, then the eliminated contestants ordered by
	/// survival time (descending): last to die just under the winner, first to
	/// die at the bottom.
	private List<StatRow> BuildStatRows(SimPlayer? winner)
	{
		var rows = new List<StatRow>();
		foreach (SimPlayer p in _sim.Players
			.OrderBy(q => q.Eliminated)                    // survivor (winner) first
			.ThenByDescending(q => q.Stats.AliveSeconds))  // then longest-survivor first
		{
			rows.Add(new StatRow
			{
				Name = p.Name,
				Color = p.Color,
				Passes = p.Stats.Passes.ToString(CultureInfo.InvariantCulture),
				Catches = p.Stats.Catches.ToString(CultureInfo.InvariantCulture),
				LongestHold = $"{p.Stats.LongestHold.ToString("F1", CultureInfo.InvariantCulture)}s",
				TotalHold = $"{p.Stats.TotalHold.ToString("F1", CultureInfo.InvariantCulture)}s",
				Alive = $"{p.Stats.AliveSeconds.ToString("F1", CultureInfo.InvariantCulture)}s",
				Blinks = p.Stats.Blinks.ToString(CultureInfo.InvariantCulture),
				Slings = p.Stats.SlingKills.ToString(CultureInfo.InvariantCulture),
				Winner = winner != null && p.Index == winner.Index,
			});
		}
		return rows;
	}

	// ---------- The frame loop (the app state machine) ----------

	/// One frame of the app state machine. Main owns the check-budget exit +
	/// the help guard; this owns the lifecycle transitions and the beats.
	public void Process(float dt)
	{
		_denyBlip = Mathf.Max(0f, _denyBlip - dt);
		_tpDenyBlip = Mathf.Max(0f, _tpDenyBlip - dt);

		switch (_state)
		{
			case GameState.Menu:
				// Settings sub-menu open: Esc closes it back to the menu.
				if (_settings.Visible)
				{
					if (Input.IsActionJustPressed("to_menu"))
					{
						CloseSettings();
					}
					break;
				}
				if (Input.IsActionJustPressed("settings"))
				{
					OpenSettings();
					break;
				}
				if (Input.IsActionJustPressed("cycle_difficulty"))
				{
					CycleDifficulty();
				}
				if (Input.IsActionJustPressed("cycle_players"))
				{
					CyclePlayers();
				}
				if (Input.IsActionJustPressed("campaign"))
				{
					StartCampaign();
				}
				if (Input.IsActionJustPressed("demo"))
				{
					StartGame(demo: true);
					break;
				}
				if (Input.IsActionJustPressed("pass_p1"))
				{
					StartGame();
				}
				break;

			case GameState.Playing:
			case GameState.Demo:
				if (Input.IsActionJustPressed("to_menu"))
				{
					ExitToMenu();
					break;
				}

				if (_state == GameState.Demo)
				{
					if (Input.IsActionJustPressed("pass_p1") || Input.IsActionJustPressed("demo"))
					{
						ExitDemo();
						break;
					}
					// Training watchdog: verify nobody escaped or disappeared.
					_demoWatch -= dt;
					if (_demoWatch <= 0f)
					{
						_demoWatch = 1f;
						Checks.DemoWatchdogTick();
					}
				}

				// Victory beat: the match is decided (one survivor left). Keep the sim
				// ticking (~1 s, via _PhysicsProcess) so the winner's survival time is
				// strictly the longest, then show the score screen. Bites are suppressed.
				if (_victoryTimer > 0f)
				{
					_victoryTimer -= dt;
					if (_victoryTimer <= 0f)
					{
						_victoryTimer = 0f;
						EndGame();
					}
					else
					{
						_hud.Update(_sim.Round, RoundLabel());
					}
					break;
				}

				// Post-bite message beat: the sim is frozen; when it elapses the
				// next round starts.
				if (_biteMessageTimer > 0f)
				{
					_biteMessageTimer -= dt;
					if (_biteMessageTimer <= 0f)
					{
						_biteMessageTimer = 0f;
						_hud.SetBiteMessage("");
						StartRound();
					}
					else
					{
						_hud.Update(_sim.Round, RoundLabel());
					}
					break;
				}

				if (_roundIntro > 0f)
				{
					// The countdown: a big 3-2-1 while everyone picks a position.
					_roundIntro -= dt;
					if (_roundIntro <= 0f)
					{
						BeginPlay();
						_hud.SetCountdown("GO!");
					}
					else
					{
						_hud.SetCountdown(Mathf.CeilToInt(_roundIntro).ToString(CultureInfo.InvariantCulture));
						_hud.Update(_sim.Round, RoundLabel());
					}
					break;
				}

				// Human pass (Space / PASS pad) — keyboard/pad modes only (NOT
				// MouseOnly, which uses clicks); never in demo.
				if (_state == GameState.Playing &&
					InputOptions.Mode != InputMode.MouseOnly &&
					_sim.Stone.State == FelStoneState.Held && _sim.Stone.HolderIndex == 0 &&
					Input.IsActionJustPressed("pass_p1"))
				{
					_input.RequestPass(0);
				}

				// Human teleport (E / BLINK pad) — keyboard/pad modes only.
				if (_state == GameState.Playing &&
					InputOptions.Mode != InputMode.MouseOnly &&
					Input.IsActionJustPressed("teleport_p1"))
				{
					_input.RequestBlink();
				}

				_hud.Update(_sim.Round, RoundLabel());
				break;

			case GameState.GameOver:
				// The score screen stays until input (no auto-restart, even in
				// demo — user): SPACE/tap plays again (in demo that restarts the
				// demo), Esc returns to the menu.
				if (Input.IsActionJustPressed("pass_p1"))
				{
					StartGame(demo: _demo);
				}
				if (Input.IsActionJustPressed("to_menu"))
				{
					ExitToMenu();
				}
				break;
		}
	}

	// ---------- View sync ----------

	/// Sync the view adapters from the simulation state (positions only — the
	/// views own their own visual animation in their _Process). The sim (x, y)
	/// maps to world (x, 0, y) at this boundary (Phase 3a).
	public void SyncViews()
	{
		for (int i = 0; i < PlayerViews.Count; i++)
		{
			PlayerViews[i].GlobalPosition = ViewSpace.World(_sim.Players[i].Position);
		}
		_houndView.GlobalPosition = ViewSpace.World(_sim.Hound.Position);
		StoneView.GlobalPosition = ViewSpace.World(_sim.Stone.Position);
		StoneView.Visible = _sim.Stone.Visible;
	}
}