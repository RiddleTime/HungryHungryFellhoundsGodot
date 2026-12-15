using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// Game root for the WC3 "Hungry Hungry Felhounds" mechanic: movable contestants,
/// the felstone hot potato (the hound chases whoever carries it), passing to
/// sling the hound onto the next carrier, lives, rounds with rising pressure,
/// an AI difficulty model, and the headless self-checks that gate CI.
///
/// Phase 3: Main is the WIRING / ORCHESTRATION layer — the app state machine
/// (Menu / Playing / Demo / GameOver), input routing, HUD / menu / overlays and
/// the feedback events (SFX, bite beat, round flow). The GAMEPLAY itself lives
/// in the pure-C# MatchSimulation, which Main owns and ticks; the Godot nodes
/// (ArenaView / PlayerView / FelhoundView / FelStoneView) are thin view adapters
/// that read the simulation state and render. No gameplay math lives here.
public partial class Main : Node2D
{
	/// How far along the facing the direction-based pass aim point sits
	/// (Phase 4: Touch / KeyboardOnly aim along the steer direction).
	private const float AimDistance = 600f;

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

	// Menu picks (player count + difficulty index) as one value object.
	private MenuSelection _selection;

	private CliOptions _cli = new();
	private MatchConfig _config = new();
	private CheckRunner _checks = null!;
	private readonly MatchStats _stats = new();
	private int _difficultyIndex = 1; // index into AiProfile.All (menu cycling)

	// ---------- The simulation (pure C# gameplay owner) ----------
	private MatchSimulation _sim = null!;

	// ---------- The view adapters (rendering only) ----------
	private ArenaView _arenaView = null!;
	private readonly List<PlayerView> _playerViews = [];
	private FelhoundView _houndView = null!;
	private FelStoneView _stoneView = null!;

	private Hud _hud = null!;
	private MenuScreen _menu = null!;
	private SettingsScreen _settings = null!;
	private Overlay _gameOverOverlay = null!;
	private TouchPads _touchPads = null!;
	private TouchStick _touchStick = null!;
	private Sfx _sfx = null!;

	private GameState _state = GameState.Menu;
	private float _roundIntro;
	// Post-bite "who got bitten" beat (user): ~2 s frozen message before the
	// next round starts. 0 = no beat running.
	private float _biteMessageTimer;
	// Victory beat (user): after the match is decided (one survivor left) the game
	// keeps running ~1 s so the winner's survival time ends up strictly the longest
	// ("tamed the hound") before the score screen. 0 = no beat running.
	private float _victoryTimer;

	// Frame clock for the check budgets (CheckRunner owns the budgets).
	private float _checkElapsed;

	// Demo mode (all-AI training/spectator).
	private bool _demo;
	private float _demoWatch;
	// Rate-limit the "denied" blip so spamming the pass / blink button does not
	// machine-gun the sound.
	private float _denyBlip;
	private float _tpDenyBlip;

	/// Campaign rung being played (null = normal play). See Campaign.cs.
	private int? _campaignLevel;

	/// Set when --cli-help prints usage and asks to quit; guards the frame
	/// callbacks so they don't run against a half-built Main.
	private bool _quitForHelp;

	// Input is MODE-DRIVEN (InputOptions.Mode — Phase 4 input-type options):
	// move / pass / blink / aim route by the selected control scheme, and the
	// touch UI (pads + stick) shows only in Touch mode (ApplyTouchUi).

	public override void _Ready()
	{
		_cli = CliOptions.Parse(OS.GetCmdlineArgs());
		if (_cli.Help)
		{
			GD.Print(CliOptions.Usage);
			_quitForHelp = true;
			GetTree().Quit(0);
			return;
		}

		_config = MatchConfig.FromCli(_cli);
		_selection = new MenuSelection(_config.PlayerCount, _cli.DifficultyIndex);
		_difficultyIndex = _selection.DifficultyIndex;

		RegisterInput();

		// Rendering options (smooth edges) load before the first draw.
		VisualOptions.Load();
		// Input-type options (control scheme) load before the first input use.
		InputOptions.Load();

		// The simulation owns all gameplay state; Main orchestrates it.
		_sim = new MatchSimulation(_config, _stats);
		// Teleport skill: the AI blink stays OFF in headless checks so the
		// physics/gameplay/catch/demo runs stay deterministic.
		_sim.TeleportEnabled = _config.Mode != RuntimeMode.HeadlessCheck;
		_sim.CatchCheckMode = _cli.CheckCatch;
		// Motion telemetry (--telemetry[=PATH]; OFF by default — checks stay quiet).
		if (_cli.TelemetryPath is not null)
		{
			_sim.Telemetry = new MotionTelemetry(_cli.TelemetryPath);
		}

		_arenaView = new ArenaView(_sim.Arena);
		AddChild(_arenaView);

		// Procedural SFX: the audio listener is pinned to the arena centre.
		_sfx = new Sfx { ListenerCenter = _sim.Arena.Center };
		AddChild(_sfx);

		CreateActors();

		// Wire the simulation's feedback events to SFX / logs / round flow.
		_sim.Passed += OnSimPassed;
		_sim.Caught += OnSimCaught;
		_sim.Bitten += OnSimBitten;
		_sim.Blinked += OnSimBlinked;
		_sim.BlinkDenied += OnSimBlinkDenied;
		_sim.PassDenied += OnSimPassDenied;

		_checks = new CheckRunner(_sim, _playerViews, _config, _stats, _cli);

		_hud = new Hud();
		AddChild(_hud);
		_hud.Setup(_playerViews);

		_menu = new MenuScreen();
		AddChild(_menu);
		_menu.PlayRequested += () => StartGame();
		_menu.DemoRequested += () => StartGame(demo: true);
		_menu.CampaignRequested += StartCampaign;
		_menu.DifficultyRequested += CycleDifficulty;
		_menu.PlayersRequested += CyclePlayers;
		_menu.SettingsRequested += OpenSettings;
		_menu.QuitRequested += () => GetTree().Quit();
		_menu.SetHint(InputOptions.ControlsText(InputOptions.Mode));
		SyncMenuLabels();

		// Settings sub-menu (persistent preferences: input mode, smooth edges).
		_settings = new SettingsScreen();
		AddChild(_settings);
		_settings.InputModeRequested += CycleInputMode;
		_settings.SmoothEdgesRequested += CycleSmoothEdges;
		_settings.Closed += ShowMenu;

		_gameOverOverlay = new Overlay();
		AddChild(_gameOverOverlay);
		_gameOverOverlay.HideOverlay();

		// Touch controls (built always; shown only in Touch mode — Phase 4):
	// PASS/BLINK pads + move joystick.
		_touchPads = new TouchPads();
		AddChild(_touchPads);
		_touchStick = new TouchStick();
		AddChild(_touchStick);

		if (_config.Mode == RuntimeMode.HeadlessCheck)
		{
			StartGame(demo: _checks.RunsInDemoMode);
			_checks.RecordSpawnPositions();
			GD.Print($"{_checks.Label.ToUpperInvariant()} CHECK: started ({_checks.BudgetSeconds}s game time, all-AI, " +
				$"difficulty {_config.Difficulty.Name}, round time {_config.RoundTimeLimit}s)");
		}
		else if (_config.Mode == RuntimeMode.Demo)
		{
			GD.Print("[demo] launched from the command line (--demo)");
			StartGame(demo: true);
		}
		else
		{
			ShowMenu();
		}
	}

	private void CreateActors()
	{
		_sim.HoundSpawn = _sim.Arena.Center;

		_houndView = new FelhoundView(_sim) { Name = "Felhound" };
		_arenaView.AddChild(_houndView);
		_houndView.GlobalPosition = _sim.HoundSpawn;

		CreateContestants();

		_stoneView = new FelStoneView { Name = "FelStone" };
		_arenaView.AddChild(_stoneView);
		_stoneView.State = _sim.Stone;
		_stoneView.GlobalPosition = _sim.Stone.Position;
	}

	/// Create the contestants (sim state + views) for the current player count.
	/// Menu cycling rebuilds them in place (see RebuildContestants).
	private void CreateContestants()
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

			float angle = -Mathf.Pi / 2f + i * Mathf.Tau / _config.PlayerCount;
			Vector2 spawn = ringCenter + new Vector2(
				Mathf.Cos(angle) * ringRadius,
				Mathf.Sin(angle) * ringRadius);
			view.GlobalPosition = spawn;
			state.Position = spawn;

			_playerViews.Add(view);
		}
	}

	/// Menu count cycling: free the old contestants + views and recreate them
	/// for the new count IN PLACE (no scene reload). The HUD scoreboard rebuilds.
	private void RebuildContestants()
	{
		foreach (PlayerView view in _playerViews)
		{
			view.QueueFree();
		}
		_playerViews.Clear();
		_sim.Players.Clear();
		CreateContestants();
		_hud.Rebuild(_playerViews);
	}

	private void RegisterInput()
	{
		if (InputMap.HasAction("pass_p1"))
		{
			return;
		}

		InputMap.AddAction("pass_p1");
		InputMap.ActionAddEvent("pass_p1", new InputEventKey { PhysicalKeycode = Key.Space });

		// Teleport skill: E key — the BLINK pad fires the same action on touch;
		// right-click is handled in _UnhandledInput (gameplay only).
		InputMap.AddAction("teleport_p1");
		InputMap.ActionAddEvent("teleport_p1", new InputEventKey { PhysicalKeycode = Key.E });

		AddMoveAction("move_left", Key.A, Key.Left);
		AddMoveAction("move_right", Key.D, Key.Right);
		AddMoveAction("move_up", Key.W, Key.Up);
		AddMoveAction("move_down", Key.S, Key.Down);

		InputMap.AddAction("cycle_difficulty");
		InputMap.ActionAddEvent("cycle_difficulty", new InputEventKey { PhysicalKeycode = Key.Tab });

		InputMap.AddAction("cycle_players");
		InputMap.ActionAddEvent("cycle_players", new InputEventKey { PhysicalKeycode = Key.P });

		InputMap.AddAction("campaign");
		InputMap.ActionAddEvent("campaign", new InputEventKey { PhysicalKeycode = Key.C });

		InputMap.AddAction("demo");
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.Enter });
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.KpEnter });

		InputMap.AddAction("to_menu");
		InputMap.ActionAddEvent("to_menu", new InputEventKey { PhysicalKeycode = Key.Escape });

		InputMap.AddAction("settings");
		InputMap.ActionAddEvent("settings", new InputEventKey { PhysicalKeycode = Key.S });
	}

	private static void AddMoveAction(string action, Key primary, Key alternative)
	{
		InputMap.AddAction(action);
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = primary });
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = alternative });
	}

	// ---------- Menu ----------

	private void ShowMenu()
	{
		_menu.Visible = true;
		ApplyTouchUi();
	}

	private void HideMenu()
	{
		_menu.Visible = false;
		ApplyTouchUi();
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

	private void SyncMenuLabels()
	{
		_menu.SetDifficulty(_config.Difficulty.Name);
		_menu.SetPlayers(_config.PlayerCount);
		_menu.SetCampaignLevel(Campaign.UnlockedLevel);
	}

	private void CycleDifficulty()
	{

		_selection = _selection with
		{
			DifficultyIndex = (_selection.DifficultyIndex + 1) % AiProfile.All.Count,
		};
		_difficultyIndex = _selection.DifficultyIndex;
		_config.Difficulty = AiProfile.Materialize(AiProfile.All[_selection.DifficultyIndex]);
		SyncMenuLabels();
	}

	private void CyclePlayers()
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

	private void CycleSmoothEdges()
	{

		VisualOptions.Antialiased = !VisualOptions.Antialiased;
		_settings.SetSmoothEdges(VisualOptions.Antialiased);
		SyncMenuLabels();
	}

	/// Cycle the control scheme (Phase 4 input-type options); persists via
	/// InputOptions.Mode. Reachable from the Settings > Controls sub-screen.
	private void CycleInputMode()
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
	private void OpenSettings()
	{

		_menu.Visible = false;
		_settings.SetInputMode(InputOptions.Mode);
		_settings.SetSmoothEdges(VisualOptions.Antialiased);
		_settings.Open();
		ApplyTouchUi();
	}

	/// Close the Settings sub-menu back to the main menu (fires Closed -> ShowMenu).
	private void CloseSettings() => _settings.Close();

	private void StartCampaign()
	{

		_campaignLevel = Campaign.UnlockedLevel;
		StartGame();
	}

	// ---------- Game flow ----------

	private void StartGame(bool demo = false)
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
		_checks.NoteRoundStart();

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

	// ---------- The hot potato (input routing -> commands -> sim) ----------

	/// Human pass (Space / PASS pad / left-click): enqueue a pass command —
	/// the sim validates (holder / cooldown) and executes it on the next tick;
	/// the Passed event fires the SFX + log. The aim point is routed by the
	/// input mode (cursor for mouse modes, steer direction otherwise).
	private void RequestPass(int fromIndex)
	{
		if ((_state != GameState.Playing && _state != GameState.Demo) || _roundIntro > 0f)
		{
			return;
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = fromIndex,
			PassRequested = true,
			AimPoint = AimPointFor(fromIndex),
			Tick = _sim.TickIndex,
		});
	}

	/// The human pass aim point, routed by the input mode (Phase 4): mouse modes
	/// aim at the cursor; Touch / KeyboardOnly aim along the steer direction (a
	/// point far along the facing — the contestant nearest it wins). Both reuse
	/// the cursor-nearest choice.
	private Vector2 AimPointFor(int fromIndex)
	{
		switch (InputOptions.Mode)
		{
			case InputMode.KeyboardMouse:
			case InputMode.MouseOnly:
				return GetGlobalMousePosition();
			default:
			{
				SimPlayer p = _sim.Players[fromIndex];
				Vector2 dir = HumanMoveVector();
				if (dir.LengthSquared() < 0.001f)
				{
					return p.Position; // stationary: aim at self -> nearest rival
				}
				return p.Position + dir.Normalized() * AimDistance;
			}
		}
	}

	private void OnSimPassed(int from, int to)
	{
		_sfx.Throw(_sim.Players[from].Position);
		_checks.LogPass(from, to);
	}

	private void OnSimCaught(int receiver)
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

	private void OnSimBlinked(Vector2 at) => _sfx.Blink(at);

	private void OnSimBlinkDenied(int index)
	{
		if (_tpDenyBlip <= 0f)
		{
			_sfx.BlockedPass(_sim.Players[index].Position);
			_tpDenyBlip = DenyBlipSeconds;
		}
	}

	/// A human pass was denied by the cooldown: the soft "denied" blip
	/// (rate-limited so spamming the pass button does not machine-gun it).
	private void OnSimPassDenied(int index)
	{
		if (_denyBlip <= 0f)
		{
			_sfx.BlockedPass(_sim.Players[index].Position);
			_denyBlip = DenyBlipSeconds;
		}
	}

	/// Human teleport entry (E key / right-click / BLINK pad, per the input
	/// mode): enqueue a blink command — the sim checks the cooldown and fires
	/// the blink (Blinked / BlinkDenied events). Mouse modes blink to the
	/// cursor; Touch / KeyboardOnly blink along the steer direction.
	private void HumanTeleport()
	{
		if (_state != GameState.Playing || _roundIntro > 0f)
		{
			return;
		}
		SimPlayer p1 = _sim.Players[0];
		Vector2 destination;
		switch (InputOptions.Mode)
		{
			case InputMode.KeyboardMouse:
			case InputMode.MouseOnly:
				destination = GetGlobalMousePosition();
				break;
			default:
			{
				Vector2 dir = HumanMoveVector();
				if (dir.LengthSquared() < 0.001f)
				{
					return; // not steering: nowhere to blink
				}
				destination = p1.Position + dir.Normalized() * TouchBlinkDistance;
				break;
			}
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = 0,
			BlinkRequested = true,
			BlinkDestination = destination,
			Tick = _sim.TickIndex,
		});
	}

	/// A bite (or the round-timeout "stone burn"): the sim already updated lives /
	/// elimination / stats and raised this event; Main owns the round flow + the
	/// hound's elastic squash impulse.
	private void OnSimBitten(int victimIndex, string reason)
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
			// Headless: straight to the next round (Main's StartRound resets the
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

	/// Leave the demo: back to the menu, simulation frozen, stick released.
	private void ExitDemo()
	{
		GD.Print($"[demo] stopped after {_stats.DemoChecks}s: watchdog checks={_stats.DemoChecks}, " +
			$"violations={_stats.DemoViolations}, passes={_stats.Passes}, bites={_stats.Bites}, " +
			$"rounds={_stats.RoundsCompleted}, survivors={Survivors()}");
		ExitToMenu();
	}

	/// Back to the menu from anywhere live: simulation frozen, menu shown.
	private void ExitToMenu()
	{
		_demo = false;
		_state = GameState.Menu;
		_sim.SetSimulationEnabled(false);

		_roundIntro = 0f; // cancel any in-flight round-intro countdown
		ShowMenu();
		_hud.SetDemo(false);
		_hud.ClearTransient(); // hide a stuck countdown / bite message over the menu
		_gameOverOverlay.HideOverlay();
	}

	private void EndGame()
	{
		_state = GameState.GameOver;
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
				Passes = p.Stats.Passes.ToString(),
				Catches = p.Stats.Catches.ToString(),
				LongestHold = $"{p.Stats.LongestHold:F1}s",
				TotalHold = $"{p.Stats.TotalHold:F1}s",
				Alive = $"{p.Stats.AliveSeconds:F1}s",
				Blinks = p.Stats.Blinks.ToString(),
				Slings = p.Stats.SlingKills.ToString(),
				Winner = winner != null && p.Index == winner.Index,
			});
		}
		return rows;
	}

	// ---------- Frame loop ----------

	public override void _Process(double delta)
	{
		if (_quitForHelp)
		{
			return;
		}
		float dt = (float)delta;
		_checkElapsed += dt;
		_denyBlip = Mathf.Max(0f, _denyBlip - dt);
		_tpDenyBlip = Mathf.Max(0f, _tpDenyBlip - dt);

		// Headless check budgets live in CheckRunner; it owns the exit codes.
		int? exitCode = _checks.TryFinish(_checkElapsed);
		if (exitCode.HasValue)
		{
			_flushTelemetry();
			GetTree().Quit(exitCode.Value);
			return;
		}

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
						_checks.DemoWatchdogTick();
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
						_hud.SetCountdown(Mathf.CeilToInt(_roundIntro).ToString());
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
					RequestPass(0);
				}

				// Human teleport (E / BLINK pad) — keyboard/pad modes only.
				if (_state == GameState.Playing &&
					InputOptions.Mode != InputMode.MouseOnly &&
					Input.IsActionJustPressed("teleport_p1"))
				{
					HumanTeleport();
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

	/// Mouse input: a left click PASSES and a right click TELEPORTS during play.
	/// Only in the mouse input modes (KeyboardMouse / MouseOnly — Phase 4); the
	/// menu, demo, and keyboard/touch modes keep their own handling.
	public override void _UnhandledInput(InputEvent @event)
	{
		if (_quitForHelp || _state != GameState.Playing || !MouseMode)
		{
			return;
		}
		if (@event is InputEventMouseButton { Pressed: true } btn)
		{
			int button = (int)btn.ButtonIndex;
			if (button == 1)
			{
				RequestPass(0);
			}
			else if (button == 2)
			{
				HumanTeleport();
			}
		}
	}

	/// True when the input scheme uses the mouse (clicks to pass / blink).
	private static bool MouseMode =>
		InputOptions.Mode == InputMode.KeyboardMouse || InputOptions.Mode == InputMode.MouseOnly;

	/// Write the telemetry CSV/JSONL on the way out (idempotent: called both
	/// before a check's Quit and on tree exit — whichever runs first wins).
	private void _flushTelemetry() => _sim?.Telemetry?.Flush();

	public override void _ExitTree() => _flushTelemetry();

	public override void _PhysicsProcess(double delta)
	{
		if (_quitForHelp)
		{
			return;
		}
		// The simulation ticks the gameplay during live play; the views are then
		// synced from the sim state (positions) for rendering. Human move input
		// is fed as a PlayerCommand (Phase 1: all input is a command).
		if (_state == GameState.Playing || _state == GameState.Demo)
		{
			FeedHumanMove();
			_sim.Tick((float)delta);
			SyncViews();
			// Per-frame physics-quality sampling (speed caps) reads the sim.
			_checks.SamplePhysicsQuality();
		}
	}

	/// Feed player 0's move command (human input only — AI contestants steer
	/// through their own brains). Sampled here, at physics-tick time, exactly
	/// where the old InputState.Move was read.
	private void FeedHumanMove()
	{
		if (_sim.Players.Count == 0 || !_sim.Players[0].IsHuman)
		{
			return;
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = 0,
			Move = HumanMoveVector(),
			Tick = _sim.TickIndex,
		});
	}

	/// Sync the view adapters from the simulation state (positions only — the
	/// views own their own visual animation in their _Process/_Draw).
	private void SyncViews()
	{
		for (int i = 0; i < _playerViews.Count; i++)
		{
			_playerViews[i].GlobalPosition = _sim.Players[i].Position;
		}
		_houndView.GlobalPosition = _sim.Hound.Position;
		_stoneView.GlobalPosition = _sim.Stone.Position;
		_stoneView.Visible = _sim.Stone.Visible;
	}

	/// Human movement steer (player 0), routed by the input mode (Phase 4):
	/// Touch -> stick; KeyboardOnly / KeyboardMouse -> keyboard (in Keyboard+mouse
	/// the mouse does NOT steer — it only clicks/aims); MouseOnly -> mouse-follow.
	/// Emitted as the player's move command (FeedHumanMove).
	private Vector2 HumanMoveVector()
	{
		switch (InputOptions.Mode)
	{
			case InputMode.Touch:
				return _touchStick?.Direction ?? Vector2.Zero;

			case InputMode.KeyboardOnly:
			case InputMode.KeyboardMouse:
				return Input.GetVector("move_left", "move_right", "move_up", "move_down");

			case InputMode.MouseOnly:
				return MouseFollowSteer();

			default:
				return Vector2.Zero;
		}
	}

	/// Mouse-follow steer: the cursor direction beyond the dead zone.
	private Vector2 MouseFollowSteer()
	{
		Vector2 toMouse = GetGlobalMousePosition() - _sim.Players[0].Position;
		if (toMouse.LengthSquared() > MouseDeadZone * MouseDeadZone)
		{
			return toMouse.Normalized();
		}
		return Vector2.Zero;
	}
}
