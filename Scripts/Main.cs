using Godot;
using System;

namespace HungryHungryFellhounds;

/// Game root for the WC3 "Hungry Hungry Felhounds" mechanic: CONSTRUCTION +
/// WIRING ONLY (Phase 1 split). The app state machine (Menu / Playing / Demo /
/// GameOver, the beats, the menu flow) lives in AppFlow; the input router turns
/// human input into PlayerCommands; the gameplay lives in the pure-C#
/// MatchSimulation; the view adapters render (3D world since Phase 3a). Main
/// builds every piece, wires the events, and delegates the frame callbacks —
/// no gameplay logic here.
public partial class Main : Node3D
{
	private CliOptions _cli = new();
	private MatchConfig _config = new();
	private CheckRunner _checks = null!;
	private readonly MatchStats _stats = new();

	// ---------- The simulation (pure C# gameplay owner) ----------
	private MatchSimulation _sim = null!;

	// ---------- The app state machine + input router (Phase 1 split) ----------
	private AppFlow _flow = null!;
	private InputRouter _input = null!;

	// Frame clock for the check budgets (CheckRunner owns the budgets).
	private float _checkElapsed;

	/// Set when --cli-help prints usage and asks to quit; guards the frame
	/// callbacks so they don't run against a half-built Main.
	private bool _quitForHelp;

	// View adapters Main constructs and hands to AppFlow.
	private FelhoundView _houndView = null!;
	private FelStoneView _stoneView = null!;
	private Sfx _sfx = null!;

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

		RegisterInput();

		// Rendering options (smooth edges = 3D MSAA) load before the first draw.
		VisualOptions.Load();
		ApplySmoothEdges();
		VisualOptions.Changed += ApplySmoothEdges;
		// Input-type options (control scheme) load before the first input use.
		InputOptions.Load();
		// Replay preferences (auto-save) load before the first match.
		ReplayOptions.Load();

		// --replay=PATH: a headless replay re-run of a saved file (also the
		// determinism-gate tool). Load it before the flow is built.
		ReplayData? replayData = null;
		if (_cli.ReplayPath is not null)
		{
			replayData = ReplayFile.Load(_cli.ReplayPath);
			if (replayData is null)
			{
				GD.PrintErr($"[replay] cannot load {_cli.ReplayPath}");
				GetTree().Quit(1);
				return;
			}
		}

		// The simulation owns all gameplay state; AppFlow orchestrates it.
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

		// Build the arena + the hound view first (the original child order is
		// preserved: hound, then contestants, then the stone — the stone draws
		// last / on top).
		var arenaView = new ArenaView(_sim.Arena);
		AddChild(arenaView);

		// The 3D camera rig + lighting (Phase 3a): top-down 3/4 view framing
		// the whole arena; also owns the screen -> arena unprojection the input
		// router needs.
		var cameraRig = new CameraRig(
			ViewSpace.World(_sim.Arena.Center),
			_sim.Arena.OuterRadius + 60f,
			_sim.Arena.Center);
		AddChild(cameraRig);

		// The menu attract chase (Phase 3a): the stone + hound fly over the
		// arena in the 3D world, visible through the menu backdrop. AppFlow
		// shows it only while the menu is up.
		var menuAttract = new MenuAttract(arenaView) { Name = "MenuAttract" };
		AddChild(menuAttract);

		// Procedural SFX: the audio listener is pinned to the arena centre.
		_sfx = new Sfx { ListenerCenter = _sim.Arena.Center };
		AddChild(_sfx);

		_sim.HoundSpawn = _sim.Arena.Center;
		_houndView = new FelhoundView(_sim, _sfx) { Name = "Felhound" };
		arenaView.AddChild(_houndView);
		_houndView.GlobalPosition = ViewSpace.World(_sim.HoundSpawn);

		// The UI adapters (Main's children — drawn over the arena).
		var hud = new Hud();
		AddChild(hud);

		var menu = new MenuScreen();
		AddChild(menu);

		var settings = new SettingsScreen();
		AddChild(settings);

		var replayList = new ReplayListScreen();
		AddChild(replayList);

		var replayControls = new ReplayControls();
		AddChild(replayControls);

		var gameOverOverlay = new Overlay();
		AddChild(gameOverOverlay);
		gameOverOverlay.HideOverlay();

		// Touch controls (built always; shown only in Touch mode — Phase 4):
		// PASS/BLINK pads + move joystick.
		var touchPads = new TouchPads();
		AddChild(touchPads);

		var touchStick = new TouchStick();
		AddChild(touchStick);

		// The app state machine + the human input router. Mouse input is
		// unprojected through the camera onto the arena plane (Phase 3a).
		_input = new InputRouter(_sim, touchStick,
			() => cameraRig.CursorOnArena(GetViewport().GetMousePosition()));
		_flow = new AppFlow(_sim, _config, _stats, _input, hud, menu, settings,
			replayList, replayControls, gameOverOverlay, touchPads, touchStick, _sfx, _houndView, arenaView,
			menuAttract, _cli.DifficultyIndex);
		_flow.CreateContestants();

		_checks = new CheckRunner(_sim, _flow.PlayerViews, _config, _stats, _cli, replayData);
		_flow.Checks = _checks;
		_input.Flow = _flow;

		// The stone view LAST (draws on top) — wired into the flow before any tick.
		_stoneView = new FelStoneView { Name = "FelStone" };
		arenaView.AddChild(_stoneView);
		_stoneView.State = _sim.Stone;
		_stoneView.GlobalPosition = ViewSpace.World(_sim.Stone.Position);
		_flow.StoneView = _stoneView;

		hud.Setup(_flow.PlayerViews);

		// Menu wiring (AppFlow drives the flow; Main owns the event wiring).
		menu.PlayRequested += () => _flow.StartGame();
		menu.DemoRequested += () => _flow.StartGame(demo: true);
		menu.CampaignRequested += _flow.StartCampaign;
		menu.DifficultyRequested += _flow.CycleDifficulty;
		menu.PlayersRequested += _flow.CyclePlayers;
		menu.SettingsRequested += _flow.OpenSettings;
		menu.ReplaysRequested += _flow.OpenReplayList;
		menu.QuitRequested += () => QuitClean();
		menu.SetHint(InputOptions.ControlsText(InputOptions.Mode));
		_flow.SyncMenuLabels();

		// Settings sub-menu wiring (persistent preferences: input mode, smooth
		// edges, auto-save replays).
		settings.InputModeRequested += _flow.CycleInputMode;
		settings.SmoothEdgesRequested += _flow.CycleSmoothEdges;
		settings.AutoSaveRequested += _flow.CycleAutoSaveReplays;
		settings.Closed += _flow.ShowMenu;

		// Replays list wiring: pick a replay -> watch it.
		replayList.PlayRequested += path =>
		{
			ReplayData? data = ReplayFile.Load(path);
			if (data is null)
			{
				GD.PrintErr($"[replay] cannot load {path}");
				return;
			}
			_flow.StartReplay(data);
		};
		replayList.Closed += _flow.ShowMenu;

		// Wire the simulation's feedback events to the app state machine
		// (SFX / logs / round flow).
		_sim.Passed += _flow.OnSimPassed;
		_sim.Caught += _flow.OnSimCaught;
		_sim.Bitten += _flow.OnSimBitten;
		_sim.Blinked += _flow.OnSimBlinked;
		_sim.BlinkDenied += _flow.OnSimBlinkDenied;
		_sim.PassDenied += _flow.OnSimPassDenied;

		if (_config.Mode == RuntimeMode.HeadlessCheck)
		{
			_flow.StartGame(demo: _checks.RunsInDemoMode);
			_checks.RecordSpawnPositions();
			GD.Print($"{_checks.Label.ToUpperInvariant()} CHECK: started ({_checks.BudgetSeconds}s game time, all-AI, " +
				$"difficulty {_config.Difficulty.Name}, round time {_config.RoundTimeLimit}s)");
		}
		else if (_cli.ReplayPath is not null)
		{
			GD.Print($"[replay] headless re-run of {_cli.ReplayPath}");
			_flow.StartReplay(replayData!);
		}
		else if (_config.Mode == RuntimeMode.Demo)
		{
			GD.Print("[demo] launched from the command line (--demo)");
			_flow.StartGame(demo: true);
		}
		else
		{
			_flow.ShowMenu();
		}
	}

	private static void RegisterInput()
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

		// Replays list (menu entry): R key — the menu button covers mouse/touch.
		InputMap.AddAction("replays");
		InputMap.ActionAddEvent("replays", new InputEventKey { PhysicalKeycode = Key.R });

		// Replay playback controls: F cycles speed, R restarts (the on-screen
		// ReplayControls buttons cover mouse/touch; Space/A/D/Esc reuse the
		// pass/move/exit actions — AppFlow branches on the replay state).
		InputMap.AddAction("replay_speed");
		InputMap.ActionAddEvent("replay_speed", new InputEventKey { PhysicalKeycode = Key.F });
		InputMap.AddAction("replay_restart");
		InputMap.ActionAddEvent("replay_restart", new InputEventKey { PhysicalKeycode = Key.R });
	}

	private static void AddMoveAction(string action, Key primary, Key alternative)
	{
		InputMap.AddAction(action);
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = primary });
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = alternative });
	}

	// ---------- Frame loop (delegated to the state machine + router) ----------

	public override void _Process(double delta)
	{
		// Help, or an early-exit path (e.g. --replay load failure): the flow
		// was never built — stay quiet until the engine processes the quit.
		if (_quitForHelp || _flow is null)
		{
			return;
		}
		float dt = (float)delta;
		_checkElapsed += dt;

		// A replay re-run that already left the Replay state (the match ended)
		// finishes NOW — see CheckRunner.ReplayMatchEnded.
		if (_cli.ReplayPath is not null && _flow.State != GameState.Replay)
		{
			_checks.ReplayMatchEnded = true;
		}

		// Headless check budgets live in CheckRunner; it owns the exit codes.
		int? exitCode = _checks.TryFinish(_checkElapsed);
		if (exitCode.HasValue)
		{
			QuitClean(exitCode.Value);
			return;
		}

		_flow.Process(dt);
	}

	/// Clean exit: force a collection so the C# finalizers free their native
	/// references WHILE the engine is still alive. Without this, a finalizer can
	/// run after the engine tears down and hit a dead binding — the intermittent
	/// "Leaked unsafe reference" flood + the mono `script_bindings.is_empty()`
	/// FATAL that crashes the process with a non-zero exit (a CI flake). Forcing
	/// collection before Quit drains those finalizers up front.
	private void QuitClean(int code = 0)
	{
		_flushTelemetry();
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GetTree().Quit(code);
	}

	/// Mouse input: a left click PASSES and a right click TELEPORTS during play.
	/// Only in the mouse input modes; the router owns the handling.
	public override void _UnhandledInput(InputEvent @event)
	{
		if (_quitForHelp)
		{
			return;
		}
		_input.HandleMouseClick(@event);
	}

	/// Write the telemetry CSV/JSONL on the way out (idempotent: called both
	/// before a check's Quit and on tree exit — whichever runs first wins).
	private void _flushTelemetry() => _sim?.Telemetry?.Flush();

	public override void _ExitTree()
	{
		VisualOptions.Changed -= ApplySmoothEdges;
		_flushTelemetry();
	}

	/// Smooth edges (Phase 3a repurpose): the persisted setting now drives the
	/// viewport's 3D MSAA instead of the old 2D circle feather.
	private void ApplySmoothEdges() =>
		GetViewport().Msaa3D = VisualOptions.Antialiased ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled;

	public override void _PhysicsProcess(double delta)
	{
		// Help, or an early-exit path (e.g. --replay load failure): the flow
		// was never built — stay quiet until the engine processes the quit.
		if (_quitForHelp || _flow is null)
		{
			return;
		}
		// The simulation ticks the gameplay during live play / replay; the views
		// are then synced from the sim state (positions) for rendering. Human
		// move input is fed as a PlayerCommand (Phase 1: all input is a command);
		// a replay feeds its recorded commands at the same point. The beats
		// (countdown / bite message / victory) advance on physics ticks too —
		// true game time, which the replay determinism gate aligns with.
		if (_flow.State == GameState.Playing || _flow.State == GameState.Demo)
		{
			_flow.ProcessBeat((float)delta);
			_input.FeedHumanMove();
			_sim.Tick((float)delta);
			_flow.SyncViews();
			// Per-frame physics-quality sampling (speed caps) reads the sim.
			_checks.SamplePhysicsQuality();
		}
		else if (_flow.State == GameState.Replay)
		{
			// Playback: paused freezes everything; speed runs N sim ticks per
			// frame (beats scale with it — they are physics-tick based).
			if (!_flow.ReplayPaused)
			{
				_flow.ProcessBeat((float)(delta * _flow.ReplaySpeed));
				for (int i = 0; i < _flow.ReplaySpeed; i++)
				{
					_flow.FeedReplayCommands();
					_sim.Tick((float)delta);
				}
				_flow.SyncViews();
				_checks.SamplePhysicsQuality();
			}
		}
	}
}