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
	private readonly ReplayListScreen _replayList;
	private readonly Overlay _gameOverOverlay;
	private readonly TouchPads _touchPads;
	private readonly TouchStick _touchStick;
	private readonly Sfx _sfx;
	private readonly FelhoundView _houndView;
	private readonly ArenaView _arenaView;
	private readonly MenuAttract _menuAttract;

	/// The stone view — built in the constructor (the object graph is complete
	/// at construction; task 1ba088). Arena child order: hound, stone, then the
	/// contestants (CreateContestants) — 3D depth sorting makes the order moot
	/// (opaque bodies z-test; the translucent glows sort by depth).
	public FelStoneView StoneView { get; }

	/// The headless self-checks — built in the constructor from the CLI/replay
	/// inputs (task 1ba088). CheckRunner reads the PlayerViews list live, so the
	/// contestants CreateContestants adds right after are visible to it.
	public CheckRunner Checks { get; }

	// Menu picks (player count + difficulty index) as one value object.
	private MenuSelection _selection;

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

	// ---------- Replay system ----------
	/// The recorder for the live match (null in demo / replay playback).
	private ReplayRecorder? _recorder;
	/// The captured replay of the finished match (save target).
	private ReplayData? _replayData;
	/// The playback feeder during a replay re-run.
	private ReplayFeeder? _replayFeed;
	/// Total recorded ticks of the watched replay (duration-bar denominator).
	private long _replayTotalTicks;
	/// On-screen playback controls (pause / seek / speed / restart buttons).
	private readonly ReplayControls _replayControls;
	/// Replay playback controls state (public: Main's physics loop reads them).
	public bool ReplayPaused { get; private set; }
	public int ReplaySpeed { get; private set; } = 1;
	private const float ReplaySeekSeconds = 10f;
	/// True when the CLI pinned a seed (--seed): that seed stays fixed for
	/// every match; otherwise each recorded match gets a fresh one.
	private readonly bool _seedFromCli;
	/// True while watching a recorded replay.
	private bool _inReplay;
	/// Menu-pick config snapshot taken when a replay session begins (task
	/// 71788e): StartReplay overwrites _config with the replay's knobs; the
	/// snapshot is restored by RestoreMenuConfig (ExitToMenu / StartGame) so
	/// the next match and the menu labels never inherit them. Null outside a
	/// replay session — in-session restarts keep the FIRST snapshot (a second
	/// StartReplay would otherwise snapshot the replay's own values).
	private MatchConfig? _preReplayConfig;
	/// Auto-save OFF: the game-over screen asks "Save replay?" (Space = save).
	private bool _awaitReplaySave;
	// Game-over screen contents (rebuilt after a save-pick).
	private string _gameOverMessage = "";
	private List<StatRow> _gameOverRows = [];

	/// Where the match is in its lifecycle (the input router's gates read this).
	public GameState State => _state;
	/// The round-intro countdown remaining (the input router's gates read this).
	public float RoundIntro => _roundIntro;

	public AppFlow(
		MatchSimulation sim,
		MatchConfig config,
		MatchStats stats,
		InputRouter input,
		AppFlowUi ui,
		Sfx sfx,
		FelhoundView houndView,
		ArenaView arenaView,
		MenuAttract menuAttract,
		CliOptions cli,
		ReplayData? replayData,
		int difficultyIndex)
	{
		_sim = sim;
		_config = config;
		_seedFromCli = config.Seed is not null;
		_stats = stats;
		_input = input;
		_hud = ui.Hud;
		_menu = ui.Menu;
		_settings = ui.Settings;
		_replayList = ui.ReplayList;
		_replayControls = ui.ReplayControls;
		_replayControls.PauseToggled += ToggleReplayPause;
		_replayControls.SeekBackRequested += () => SeekReplay(-ReplaySeekSeconds);
		_replayControls.SeekForwardRequested += () => SeekReplay(ReplaySeekSeconds);
		_replayControls.SpeedCycled += CycleReplaySpeed;
		_replayControls.RestartRequested += RestartReplay;
		_gameOverOverlay = ui.GameOverOverlay;
		_touchPads = ui.TouchPads;
		_touchStick = ui.TouchStick;
		_sfx = sfx;
		_houndView = houndView;
		_arenaView = arenaView;
		_menuAttract = menuAttract;
		_selection = new MenuSelection(_config.PlayerCount, difficultyIndex);

		// The stone view (built here — Main used to wire it after construction;
		// the arena child order is now hound, stone, contestants, which 3D depth
		// sorting makes moot). Wired before the first tick.
		StoneView = new FelStoneView { Name = "FelStone" };
		_arenaView.AddChild(StoneView);
		StoneView.State = _sim.Stone;
		StoneView.GlobalPosition = ViewSpace.World(_sim.Stone.Position);

		// The checks (built here — CheckRunner reads the PlayerViews list live;
		// CreateContestants fills it right after construction).
		Checks = new CheckRunner(_sim, PlayerViews, _config, _stats, cli, replayData);
	}

	// ---------- Contestant lifecycle ----------

	/// Create the contestants (sim state + views) for the current player count.
	/// Menu cycling rebuilds them in place (see RebuildContestants). The table
	/// override is the replay path: recorded names/colors instead of the menu
	/// table.
	public void CreateContestants((string name, string color)[]? table = null)
	{
		bool allAi = _config.Mode != RuntimeMode.Normal;
		var names = table ?? PlayerTable;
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
				Name = names[i].name,
				Color = Color.FromString(names[i].color, Colors.White),
				IsHuman = i == 0 && !allAi,
				Profile = i == 0 ? AiProfile.Normal : _config.Difficulty,
			};
			_sim.AddPlayer(state);

			var view = new PlayerView { Name = names[i].name, State = state };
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
	/// The optional table is the replay path (recorded names/colors).
	private void RebuildContestants((string name, string color)[]? table = null)
	{
		foreach (PlayerView view in PlayerViews)
		{
			view.QueueFree();
		}
		PlayerViews.Clear();
		_sim.Players.Clear();
		CreateContestants(table);
		_hud.Rebuild(PlayerViews);
	}

	// ---------- Menu ----------

	public void ShowMenu()
	{
		_menu.Visible = true;
		_menuAttract.Visible = true; // the attract chase shows only on the menu
		_replayControls.Visible = false; // no stale playback buttons over the menu
		SetMatchEntitiesVisible(false); // the frozen match hides behind it
		_arenaView.Visible = false; // no arena behind the menu either
		_hud.Visible = false; // no HUD plates over the menu
		ApplyTouchUi();
	}

	private void HideMenu()
	{
		_menu.Visible = false;
		_replayList.Visible = false; // the replays list rides on top of the menu
		_replayControls.Visible = false; // playback controls ride on top too
		_menuAttract.Visible = false;
		_hud.HideReplayBar(); // no stale duration bar over a fresh match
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
		_config.Difficulty = AiProfile.Materialize(AiProfile.All[_selection.DifficultyIndex]);
		SyncMenuLabels();
	}

	public void CyclePlayers()
	{
		_selection = _selection with
		{
			PlayerCount = _selection.PlayerCount >= MatchConfig.MaxPlayers
				? 2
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
		_settings.SetAutoSave(ReplayOptions.AutoSave);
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

	// ---------- Replay system (Phase 2: playback + menu UI) ----------

	/// Watch a recorded replay: rebuild the match from the header (seeded — the
	/// re-run reproduces every RNG site), feed the recorded HUMAN commands per
	/// tick, ignore live input except exit. The real sim re-runs, so the
	/// countdown, bite-message beat, victory beat, SFX and the stats table all
	/// work for free. Stats at game over -> Esc back to the menu.
	public void StartReplay(ReplayData data)
	{
		_inReplay = true;
		_replayData = data;
		_awaitReplaySave = false;
		_recorder = null;
		_sim.Recorder = null;

		// Snapshot the menu-pick config ONCE per replay session (in-session
		// restarts re-call this with the replay's values already in _config —
		// a second snapshot would bake the leak in). Restored by
		// RestoreMenuConfig in ExitToMenu / StartGame (task 71788e).
		if (_preReplayConfig is null)
		{
			_preReplayConfig = new MatchConfig
			{
				PlayerCount = _config.PlayerCount,
				Difficulty = _config.Difficulty,
				StartingLives = _config.StartingLives,
				HoundModeChoice = _config.HoundModeChoice,
				OgFidelity = _config.OgFidelity,
				InstantPass = _config.InstantPass,
				RoundTimeLimit = _config.RoundTimeLimit,
				RoundIntroDuration = _config.RoundIntroDuration,
			};
		}

		// Rebuild the match config from the recorded snapshot (ONE source with
		// the harness — ReplayMatchBuilder, task 42ee2a). Mode + Seed stay
		// session-owned: live playback keeps the session mode, and
		// _config.Seed stays untouched so a later normal match picks its own
		// fresh seed. The seed drives the re-run's RNG (fresh — it reproduces
		// every RNG site). RoundIntroDuration NOW flows too (recorded since
		// format v2; v1 files default to 3 s — what they re-ran with).
		MatchConfig replayConfig = ReplayMatchBuilder.BuildConfig(data, _config.Mode);
		_config.PlayerCount = replayConfig.PlayerCount;
		_config.Difficulty = replayConfig.Difficulty;
		_config.StartingLives = replayConfig.StartingLives;
		_config.HoundModeChoice = replayConfig.HoundModeChoice;
		_config.OgFidelity = replayConfig.OgFidelity;
		_config.InstantPass = replayConfig.InstantPass;
		_config.RoundTimeLimit = replayConfig.RoundTimeLimit;
		_config.RoundIntroDuration = replayConfig.RoundIntroDuration;
		_config.Rng = replayConfig.Rng;

		_sim.TeleportEnabled = data.TeleportEnabled;
		_sim.ResetMatch();

		// Rebuild the contestants with the recorded names/colors.
		RebuildContestants(data.PlayerTable());

		// The re-run steers EXACTLY the recorded humans: headless replay mode
		// would otherwise make player 0 AI — its AI rolls consume the RNG stream
		// (diverging every later RNG site) AND double-steer over the recorded
		// commands. Demo recordings have no humans: pure seeded re-run.
		for (int i = 0; i < _sim.Players.Count; i++)
		{
			_sim.Players[i].IsHuman = data.HumanIndices.Contains(i);
		}

		_state = GameState.Replay;
		HideMenu();
		_gameOverOverlay.HideOverlay();
		_hud.SetDemo(false);
		_houndView.ShowArc = false;
		_replayFeed = new ReplayFeeder(data.Commands, data.HumanIndices, _sim.TickIndex, data.PlayerCount);
		_replayTotalTicks = data.RecordedTicks;
		ReplayPaused = false;
		_replayControls.Visible = true;
		_replayControls.SetPauseLabel(false);
		_replayControls.SetSpeedLabel(ReplaySpeed);
		StartRound();
		ApplyTouchUi();
		GD.Print($"[replay] watching: {data.PlayerCount} players, seed {data.Seed}, " +
			$"{data.Commands.Count} recorded commands over {data.RecordedTicks} ticks");
	}

	/// Put the menu-pick config back after a replay session (task 71788e): the
	/// replay's knobs must not leak into the next match, and the menu labels
	/// must not stay stale. No-op outside a replay session.
	private void RestoreMenuConfig()
	{
		if (_preReplayConfig is null)
		{
			return;
		}
		_config.PlayerCount = _preReplayConfig.PlayerCount;
		_config.Difficulty = _preReplayConfig.Difficulty;
		_config.StartingLives = _preReplayConfig.StartingLives;
		_config.HoundModeChoice = _preReplayConfig.HoundModeChoice;
		_config.OgFidelity = _preReplayConfig.OgFidelity;
		_config.InstantPass = _preReplayConfig.InstantPass;
		_config.RoundTimeLimit = _preReplayConfig.RoundTimeLimit;
		_config.RoundIntroDuration = _preReplayConfig.RoundIntroDuration;
		_preReplayConfig = null;
		// StartReplay forced the recording's teleport flag; back to the session
		// default (same rule Main applies at construction).
		_sim.TeleportEnabled = _config.Mode != RuntimeMode.HeadlessCheck;
		// The replay rebuilt the roster with its own names/colors/count — put
		// the menu-pick cast back so the next match isn't the replay's.
		RebuildContestants();
		SyncMenuLabels();
	}

	/// Feed the recorded commands for the tick about to run (replay playback).
	/// Called from Main._PhysicsProcess BEFORE the sim tick — the exact point
	/// the human router feeds, so the consumption ordering matches the
	/// recorded match.
	public void FeedReplayCommands()
	{
		_replayFeed?.Feed(_sim);
		if (_replayFeed is not null)
		{
			UpdateReplayUi();
		}
	}

	// ---------- Replay playback controls ----------

	/// Replay controls live while the re-run plays AND on its score screen
	/// (restart / seek-back re-enter playback from the stats table).
	private bool ReplayActive =>
		_state == GameState.Replay || (_state == GameState.GameOver && _inReplay);

	/// Pause / resume the re-run (Space or the PAUSE button).
	public void ToggleReplayPause()
	{
		if (_state != GameState.Replay)
		{
			return;
		}
		ReplayPaused = !ReplayPaused;
		UpdateReplayUi();
	}

	/// Cycle the re-run speed 1x -> 2x -> 4x -> 1x (F or the SPEED button).
	public void CycleReplaySpeed()
	{
		if (_state != GameState.Replay)
		{
			return;
		}
		ReplaySpeed = ReplaySpeed >= 4 ? 1 : ReplaySpeed * 2;
		UpdateReplayUi();
	}

	/// Seek +/- ReplaySeekSeconds (A/D, arrows, or the buttons). Backward
	/// seeks restart from tick 0 and fast-forward to the target (the sim is
	/// fast and deterministic — a few hundred ticks are instant). From the
	/// score screen, backward re-enters playback; forward is a no-op (the
	/// match is over).
	public void SeekReplay(float seconds)
	{
		if (!ReplayActive || _replayData is null || _replayFeed is null)
		{
			return;
		}
		int ticks = (int)(seconds * 60f); // physics ticks at 60/s
		if (ticks < 0)
		{
			long target = _replayFeed.Elapsed(_sim.TickIndex) + ticks;
			StartReplay(_replayData); // restart, then fast-forward to the target
			if (target > 0)
			{
				FastForward((int)Math.Min(target, int.MaxValue));
			}
		}
		else
		{
			FastForward(ticks);
		}
		UpdateReplayUi();
	}

	/// Restart the watched replay from tick 0 (R or the RESTART button) —
	/// works from playback AND the replay score screen.
	public void RestartReplay()
	{
		if (ReplayActive && _replayData is not null)
		{
			StartReplay(_replayData);
		}
	}

	/// Run the sim forward `ticks` ticks with the recorded feed AND the beat
	/// (countdown / bite message / victory advance too — without ProcessBeat
	/// the intro never ends and the sim stays frozen at the round start);
	/// stops early if the match ends mid-seek.
	private void FastForward(int ticks)
	{
		for (int i = 0; i < ticks; i++)
		{
			if (_state != GameState.Replay)
			{
				break;
			}
			ProcessBeat(1f / 60f);
			_replayFeed?.Feed(_sim);
			_sim.Tick(1f / 60f);
		}
		SyncViews();
	}

	/// Push the current playback state to the HUD bar + control buttons.
	private void UpdateReplayUi()
	{
		if (_replayFeed is null)
		{
			return;
		}
		_hud.SetReplayProgress(_replayFeed.Elapsed(_sim.TickIndex), _replayTotalTicks,
			ReplaySpeed, ReplayPaused);
		_replayControls.SetPauseLabel(ReplayPaused);
		_replayControls.SetSpeedLabel(ReplaySpeed);
	}

	/// Open the replays list screen (menu REPLAYS entry / R key).
	public void OpenReplayList()
	{
		_menu.Visible = false;
		_menuAttract.Visible = false;
		_replayList.Open(ReplayFile.List());
		ApplyTouchUi();
	}

	/// Leave the replays list back to the main menu.
	public void CloseReplayList() => _replayList.Close();

	/// Toggle the persisted "auto-save replays" preference (Settings > Replays).
	public void CycleAutoSaveReplays()
	{
		ReplayOptions.AutoSave = !ReplayOptions.AutoSave;
		_settings.SetAutoSave(ReplayOptions.AutoSave);
	}

	/// Save the captured replay of the finished match (auto-save ON, or the
	/// game-over confirm when OFF).
	private void SaveReplay()
	{
		if (_replayData is null)
		{
			return;
		}
		string? path = ReplayFile.Save(_replayData);
		if (path is not null)
		{
			GD.Print($"[replay] saved {path}");
		}
	}

	// ---------- Game flow ----------

	public void StartGame(bool demo = false)
	{
		RestoreMenuConfig(); // safety: never start a match on replay-inherited knobs
		_demo = demo;
		_houndView.ShowArc = demo;
		// Demo mode is all-AI: P1 is never human there (and never in headless checks).
		_sim.Players[0].IsHuman = !demo && _config.Mode != RuntimeMode.HeadlessCheck;

		// Replay recording (Phase 1): every match records its HUMAN commands —
		// INCLUDING headless checks: the CI determinism gate (CheckRunner.
		// RunGameplay) re-runs the recorded match in a fresh sim, so the
		// recorder must be attached there too (commit 6debef4 skipped headless
		// and silently killed the gate). Headless stays file-clean: EndGame
		// skips the auto-save write — the gate uses the in-memory Build() +
		// SaveTo(temp) round-trip only.
		// Demo matches record too: an all-AI match re-runs from its seed with
		// zero recorded commands, so its replay reproduces exactly.
		// Recorded matches are seeded BY CONSTRUCTION: assign a seed
		// when none was given and start EVERY recorded match from a fresh seeded
		// RNG, so the re-run (fresh Random(seed)) reproduces every RNG site.
		_recorder = null;
		_sim.Recorder = null;
		int seed = _seedFromCli ? _config.Seed ?? 0 : Random.Shared.Next();
		_config.Seed = seed;
		_config.Rng = new Random(seed);
		_recorder = new ReplayRecorder(_sim, _config);
		_sim.Recorder = _recorder;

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

	/// Per-round hound pursuit mode: the sim's ResolveHoundMode (shared with
	/// the replay harness — one implementation, one RNG draw).
	private HoundMode ResolveHoundMode() => _sim.ResolveHoundMode();

	// ---------- Feedback events (Main wires these to the simulation) ----------

	public void OnSimPassed(int from, int to)
	{
		_sfx.Throw(_sim.Players[from].Position);
		// The charge peak: the hound's "HAAA" blast fires at the pass (the
		// ×2.00 spike rides the redirect toward the new carrier).
		_sfx.KameBlast(_sim.Hound.Position);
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
		_victoryTimer = 0f;
		_biteMessageTimer = 0f;
		_inReplay = false;
		_replayData = null;
		_replayFeed = null;
		_awaitReplaySave = false;
		_recorder = null;
		_sim.Recorder = null;
		RestoreMenuConfig(); // the replay's knobs must not outlive the session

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
		_gameOverMessage = message;
		_gameOverRows = rows;

		// Replay capture (Phase 1): the live match's recorder builds the replay
		// at match end — auto-save ON writes it now; OFF asks at the screen.
		// A replay playback is NOT re-recorded (it was itself a re-run).
		// Headless checks stay file-clean: no write, no save prompt — the
		// determinism gate uses the in-memory capture + SaveTo(temp) only.
		if (_recorder is not null)
		{
			_replayData = _recorder.Build();
			_recorder = null;
			_sim.Recorder = null;
			if (_config.Mode != RuntimeMode.HeadlessCheck)
			{
				if (ReplayOptions.AutoSave)
				{
					SaveReplay();
				}
				else
				{
					_awaitReplaySave = true;
				}
			}
		}

		string subtitle = _inReplay
			? $"{message}\nPress SPACE or Esc for the menu · R to watch again"
			: _awaitReplaySave
				? $"{message}\nSave replay?  SPACE = save · Esc = menu (no save)"
				: $"{message}\nPress SPACE or tap to play again";
		_gameOverOverlay.Setup("GAME OVER", subtitle, rows);
		_gameOverOverlay.ShowOverlay();
		GD.Print($"[gameover] winner: {(winner?.Name ?? "none")} after {_sim.Round} rounds");
		if (_inReplay && _replayFeed is not null)
		{
			// Replay fidelity telemetry: the re-run's end tick vs the recorded
			// length — equal means the re-run reproduced the match exactly.
			GD.Print($"[replay] end: elapsed={_replayFeed.Elapsed(_sim.TickIndex)} ticks, " +
				$"recorded={_replayTotalTicks}");
		}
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

	/// One frame of the app state machine: input handling + screen transitions.
	/// The beats (countdown / bite message / victory) are advanced on PHYSICS
	/// TICKS by ProcessBeat — true game time, so the replay gate aligns with
	/// them at any headless pacing. Main owns the check-budget exit + the help
	/// guard.
	public void Process(float dt)
	{
		_denyBlip = Mathf.Max(0f, _denyBlip - dt);
		_tpDenyBlip = Mathf.Max(0f, _tpDenyBlip - dt);

		switch (_state)
		{
			case GameState.Menu:
				ProcessMenu();
				break;
			case GameState.Replay:
				ProcessReplay();
				break;
			case GameState.Playing:
			case GameState.Demo:
				ProcessPlaying(dt);
				break;
			case GameState.GameOver:
				ProcessGameOver();
				break;
		}
	}

	/// Menu state: the settings / replays sub-screens take priority; then the
	/// cycling picks, campaign, demo and play.
	private void ProcessMenu()
	{
		// Settings sub-menu open: Esc closes it back to the menu.
		if (_settings.Visible)
		{
			if (Input.IsActionJustPressed("to_menu"))
			{
				CloseSettings();
			}
			return;
		}
		// Replays list open: Space plays the newest, Esc backs out
		// (mouse / touch: click the buttons).
		if (_replayList.Visible)
		{
			if (Input.IsActionJustPressed("to_menu"))
			{
				CloseReplayList();
			}
			else if (Input.IsActionJustPressed("pass_p1"))
			{
				_replayList.Confirm();
			}
			return;
		}
		if (Input.IsActionJustPressed("settings"))
		{
			OpenSettings();
			return;
		}
		if (Input.IsActionJustPressed("replays"))
		{
			OpenReplayList();
			return;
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
			return;
		}
		if (Input.IsActionJustPressed("pass_p1"))
		{
			StartGame();
		}
	}

	/// Replay state: playback controls — Esc exit, Space pause, A/D seek, F
	/// speed, R restart (buttons cover mouse/touch) — then the per-frame HUD
	/// refresh (the live-input path owns it for Playing/Demo).
	private void ProcessReplay()
	{
		if (Input.IsActionJustPressed("to_menu"))
		{
			ExitToMenu();
			return;
		}
		if (Input.IsActionJustPressed("pass_p1"))
		{
			ToggleReplayPause();
			return;
		}
		if (Input.IsActionJustPressed("move_left"))
		{
			SeekReplay(-ReplaySeekSeconds);
			return;
		}
		if (Input.IsActionJustPressed("move_right"))
		{
			SeekReplay(ReplaySeekSeconds);
			return;
		}
		if (Input.IsActionJustPressed("replay_speed"))
		{
			CycleReplaySpeed();
			return;
		}
		if (Input.IsActionJustPressed("replay_restart"))
		{
			RestartReplay();
			return;
		}
		_hud.Update(_sim.Round, RoundLabel());
	}

	/// Playing / Demo state: exit, the demo watchdog, the beat gate (no skill
	/// input while a beat runs), then the human pass / blink requests.
	private void ProcessPlaying(float dt)
	{
		if (Input.IsActionJustPressed("to_menu"))
		{
			ExitToMenu();
			return;
		}

		if (_state == GameState.Demo)
		{
			if (Input.IsActionJustPressed("pass_p1") || Input.IsActionJustPressed("demo"))
			{
				ExitDemo();
				return;
			}
			// Training watchdog: verify nobody escaped or disappeared.
			_demoWatch -= dt;
			if (_demoWatch <= 0f)
			{
				_demoWatch = 1f;
				Checks.DemoWatchdogTick();
			}
		}

		// A beat is running (victory / bite message / countdown): no skill
		// input (ProcessBeat advances the beat on physics ticks; in a
		// replay the recorded feed replaces live input entirely).
		if (_victoryTimer > 0f || _biteMessageTimer > 0f || _roundIntro > 0f)
		{
			_hud.Update(_sim.Round, RoundLabel());
			return;
		}

		// Human pass (Space / PASS pad) — keyboard/pad modes only (NOT
		// MouseOnly, which uses clicks); never in demo / replay.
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
	}

	/// Game-over state: the save prompt (auto-save OFF), the replay re-watch /
	/// exit, or play again / menu.
	private void ProcessGameOver()
	{
		// Auto-save OFF: the screen asks "Save replay?" — Space saves it
		// (then plays again on the next Space); Esc skips to the menu.
		if (_awaitReplaySave && Input.IsActionJustPressed("pass_p1"))
		{
			SaveReplay();
			_awaitReplaySave = false;
			_gameOverOverlay.Setup("GAME OVER",
				$"{_gameOverMessage}\nReplay saved — SPACE: play again · Esc: menu",
				_gameOverRows);
			return;
		}
		// A replay playback: the stats table has shown — R re-watches
		// it, any other input returns to the menu (no play-again, no
		// re-save).
		if (_inReplay)
		{
			if (Input.IsActionJustPressed("replay_restart"))
			{
				RestartReplay();
				return;
			}
			if (Input.IsActionJustPressed("pass_p1") || Input.IsActionJustPressed("to_menu"))
			{
				ExitToMenu();
			}
			return;
		}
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
	}

	// ---------- The beats (physics-tick aligned) ----------

	/// Advance the beats on PHYSICS TICKS (true game time): the victory beat
	/// (match decided — one survivor left), the post-bite message beat, and the
	/// round countdown. Called from Main._PhysicsProcess alongside the sim tick.
	/// Tick-aligned timing is what the replay determinism gate needs (frame-based
	/// timing drifts at headless pacing); at 60 fps live play it is identical to
	/// the old frame-based beats.
	public void ProcessBeat(float dt)
	{
		if (_state != GameState.Playing && _state != GameState.Demo && _state != GameState.Replay)
		{
			return;
		}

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
			return;
		}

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
			return;
		}

		if (_roundIntro > 0f)
		{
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