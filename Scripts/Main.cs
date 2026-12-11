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
/// Growth seams (see PLAN.md "Architecture"): CLI parsing lives in CliOptions,
/// per-match knobs in MatchConfig (the campaign will build one per level), and
/// every self-check / watchdog / physics-quality invariant in CheckRunner.
public partial class Main : Node2D
{
	private const float MenuAutoDemoSeconds = 25f;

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

	// Menu picks (player count + difficulty index) as one value object. They
	// live on this instance — no statics, no scene reload: a count change
	// rebuilds the contestants + HUD in place (see RebuildContestants).
	private MenuSelection _selection;

	private CliOptions _cli = new();
	private MatchConfig _config = new();
	private CheckRunner _checks = null!;
	private readonly MatchStats _stats = new();
	private int _difficultyIndex = 1; // index into AiProfile.All (menu cycling)

	private Arena _arena = null!;
	private Hud _hud = null!;
	private MenuScreen _menu = null!;
	private Overlay _gameOverOverlay = null!;
	private TouchPads _touchPads = null!;
	private TouchStick _touchStick = null!;

	private readonly List<Player> _players = [];
	private Felhound _hound = null!;
	private FelStone _stone = null!;
	private Sfx _sfx = null!;
	private Vector2 _houndSpawn;

	private GameState _state = GameState.Menu;
	private int _round;
	private float _roundTime;
	private float _roundIntro;
	// Post-bite "who got bitten" beat (user): ~2 s frozen message before the
	// next round starts (Balance.BiteMessageSeconds). 0 = no beat running.
	private float _biteMessageTimer;

	// Frame clock for the check budgets (CheckRunner owns the budgets).
	private float _checkElapsed;

	// Demo mode (all-AI training/spectator).
	private bool _demo;
	private float _menuIdle;
	private float _demoWatch;
	private float _demoRestart;
	// Rate-limit the "denied" blip so spamming the pass button during the
	// cooldown (or the blink button during the teleport cooldown) does not
	// machine-gun the sound.
	private float _denyBlip;
	private float _tpDenyBlip;

	/// Campaign rung being played (null = normal play). See Campaign.cs.
	private int? _campaignLevel;

	/// Set when --cli-help prints usage and asks to quit; guards the frame
	/// callbacks so they don't run against a half-built Main (Quit() in _Ready
	/// does not stop _Process this same frame).
	private bool _quitForHelp;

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
		// Menu picks start from the CLI defaults; cycling updates the
		// selection in place (no scene reload — see CyclePlayers).
		_selection = new MenuSelection(_config.PlayerCount, _cli.DifficultyIndex);
		_difficultyIndex = _selection.DifficultyIndex;

		RegisterInput();

		// Rendering options (smooth edges) load before the first draw.
		VisualOptions.Load();

		_arena = new Arena();
		AddChild(_arena);

		// Procedural SFX (user): the audio listener is pinned to the arena
		// centre (there is no camera in this game).
		_sfx = new Sfx { ListenerCenter = _arena.Bounds.GetCenter() };
		AddChild(_sfx);

		CreateActors();

		_checks = new CheckRunner(_players, _hound, _arena, _stone, _config, _stats, _cli);

		_hud = new Hud();
		AddChild(_hud);
		_hud.Setup(_players);

		_menu = new MenuScreen();
		AddChild(_menu);
		_menu.PlayRequested += () => StartGame();
		_menu.DemoRequested += () => StartGame(demo: true);
		_menu.CampaignRequested += StartCampaign;
		_menu.DifficultyRequested += CycleDifficulty;
		_menu.PlayersRequested += CyclePlayers;
		_menu.SmoothEdgesRequested += CycleSmoothEdges;
		_menu.QuitRequested += () => GetTree().Quit();
		_menu.SetAutoDemoHint(MenuAutoDemoSeconds);
		SyncMenuLabels();

		_gameOverOverlay = new Overlay();
		AddChild(_gameOverOverlay);
		_gameOverOverlay.HideOverlay();

		// Touch controls (touch devices only): PASS pad + move joystick, both
		// gated — the stick only eats touches during play (Active), and the
		// pad hides while the menu is up (SetTouchPadsVisible).
		_touchPads = new TouchPads();
		AddChild(_touchPads);
		_touchStick = new TouchStick();
		AddChild(_touchStick);
		// Instance wiring: every contestant reads the stick's analog direction
		// (no static singleton — each Main instance owns its own stick).
		foreach (Player player in _players)
		{
			player.Stick = _touchStick;
		}

		if (_config.Mode == RuntimeMode.HeadlessCheck)
		{
			// Headless checks run the full simulation with every contestant on AI.
			// The check's identity (name, budget, demo-vs-live) lives in CheckRunner.
			StartGame(demo: _checks.RunsInDemoMode);
			_checks.RecordSpawnPositions();
			GD.Print($"{_checks.Label.ToUpperInvariant()} CHECK: started ({_checks.BudgetSeconds}s game time, all-AI, " +
				$"difficulty {_config.Difficulty.Name}, round time {_config.RoundTimeLimit}s)");
		}
		else if (_config.Mode == RuntimeMode.Demo)
		{
			// --demo: skip the menu and go straight into the all-AI demo
			// (attract) mode — same mode the menu's DEMO button starts.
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
		_houndSpawn = _arena.Bounds.GetCenter();

		_hound = new Felhound { Name = "Felhound" };
		_arena.AddChild(_hound);
		_hound.GlobalPosition = _houndSpawn;
		// Injected seeded RNG (MatchConfig owns it; default = time-based).
		_hound.Rng = _config.Rng;
		// Instance wiring: the hound's charge hum / KAMEHAME blast.
		_hound.Sfx = _sfx;

		CreateContestants();

		_stone = new FelStone { Name = "FelStone" };
		_arena.AddChild(_stone);
		_stone.Arrived += OnStoneArrived;
		// The hound chases the BALL (drawn to its energy), not the holder's body.
		_hound.Stone = _stone;
	}

	/// Create the contestants for the current player count. Menu cycling can
	/// rebuild them in place (see RebuildContestants) — the same _players
	/// list instance is reused, so CheckRunner's reference stays valid.
	private void CreateContestants()
	{
		bool allAi = _config.Mode != RuntimeMode.Normal;
		// Contestants start spread evenly on a ring inside the arena — scales to
		// any player count (1..8). The radius derives from the arena's
		// inscribed circle, so every spawn is clear of the wall.
		Vector2 ringCenter = _arena.Bounds.GetCenter();
		float ringRadius = _arena.InscribedRadius - 70f;
		for (int i = 0; i < _config.PlayerCount; i++)
		{
			var player = new Player { Name = PlayerTable[i].name };
			_arena.AddChild(player);
			player.Setup(
				PlayerTable[i].name,
				Color.FromString(PlayerTable[i].color, Colors.White),
				isHuman: i == 0 && !allAi,
				profile: i == 0 ? AiProfile.Normal : _config.Difficulty);
			// Teleport skill (user): the AI blink stays OFF in headless checks
			// so the physics/gameplay/catch/demo runs stay deterministic.
			player.TeleportEnabled = _config.Mode != RuntimeMode.HeadlessCheck;
			player.Rng = _config.Rng;
			player.Sfx = _sfx;
			// Stick may be null on the first build (created after actors);
			// the _Ready wiring loop assigns it once the stick exists.
			player.Stick = _touchStick;
			float angle = -Mathf.Pi / 2f + i * Mathf.Tau / _config.PlayerCount;
			player.GlobalPosition = ringCenter + new Vector2(
				Mathf.Cos(angle) * ringRadius,
				Mathf.Sin(angle) * ringRadius);
			player.Hound = _hound;
			_players.Add(player);
		}

		foreach (Player player in _players)
		{
			player.Others = _players;
			player.PassRequested += RequestPass;
		}
	}

	/// Menu count cycling: free the old contestants and recreate them for the
	/// new count IN PLACE (no scene reload). The HUD scoreboard rebuilds via
	/// Hud.Rebuild (old plate + rows released, fresh ones built).
	private void RebuildContestants()
	{
		foreach (Player player in _players)
		{
			player.QueueFree();
		}
		_players.Clear();
		CreateContestants();
		_hud.Rebuild(_players);
	}

	private void RegisterInput()
	{
		if (InputMap.HasAction("pass_p1"))
		{
			return;
		}

		InputMap.AddAction("pass_p1");
		InputMap.ActionAddEvent("pass_p1", new InputEventKey { PhysicalKeycode = Key.Space });

		// Teleport skill (user): E key — the BLINK pad fires the same action
		// on touch; right-click is handled in _UnhandledInput (gameplay only).
		InputMap.AddAction("teleport_p1");
		InputMap.ActionAddEvent("teleport_p1", new InputEventKey { PhysicalKeycode = Key.E });

		AddMoveAction("move_left", Key.A, Key.Left);
		AddMoveAction("move_right", Key.D, Key.Right);
		AddMoveAction("move_up", Key.W, Key.Up);
		AddMoveAction("move_down", Key.S, Key.Down);

		// Menu: cycle the AI difficulty.
		InputMap.AddAction("cycle_difficulty");
		InputMap.ActionAddEvent("cycle_difficulty", new InputEventKey { PhysicalKeycode = Key.Tab });

		// Menu: cycle the contestant count (4..8).
		InputMap.AddAction("cycle_players");
		InputMap.ActionAddEvent("cycle_players", new InputEventKey { PhysicalKeycode = Key.P });

		// Menu: play the campaign ladder at the next unlocked level.
		InputMap.AddAction("campaign");
		InputMap.ActionAddEvent("campaign", new InputEventKey { PhysicalKeycode = Key.C });

		// Demo mode: watch all-AI play (menu) / leave the demo (during play).
		InputMap.AddAction("demo");
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.Enter });
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.KpEnter });

		// Bail a live match (or the game-over screen) back to the menu.
		InputMap.AddAction("to_menu");
		InputMap.ActionAddEvent("to_menu", new InputEventKey { PhysicalKeycode = Key.Escape });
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
		SetTouchPadsVisible(false);
	}

	private void HideMenu()
	{
		_menu.Visible = false;
		SetTouchPadsVisible(true);
	}

	/// The PASS pad frees itself on non-touch devices; guard the reference.
	private void SetTouchPadsVisible(bool visible)
	{
		if (GodotObject.IsInstanceValid(_touchPads))
		{
			_touchPads.Visible = visible;
		}
	}

	private void SyncMenuLabels()
	{
		_menu.SetDifficulty(_config.Difficulty.Name);
		_menu.SetPlayers(_config.PlayerCount);
		_menu.SetCampaignLevel(Campaign.UnlockedLevel);
		_menu.SetSmoothEdges(VisualOptions.Antialiased);
	}

	/// Menu actions — shared by the buttons (MenuScreen events) and the
	/// keyboard aliases (Tab / P / C handled in _Process).

	private void CycleDifficulty()
	{
		_menuIdle = 0f;
		// Index-based cycling: landing on the Procedural slot re-rolls
		// a fresh random profile every time.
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
		_menuIdle = 0f;
		// Rebuild the contestants + HUD in place for the new count — no
		// scene reload, no statics to persist (the selection lives here).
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
		_menuIdle = 0f;
		// The setter persists the pick and repaints every canvas item.
		VisualOptions.Antialiased = !VisualOptions.Antialiased;
		SyncMenuLabels();
	}

	private void StartCampaign()
	{
		_menuIdle = 0f;
		_campaignLevel = Campaign.UnlockedLevel;
		StartGame();
	}

	// ---------- Game flow ----------

	private void StartGame(bool demo = false)
	{
		_demo = demo;
		// Demo-only teaching aid (user): the dotted arc preview on the hound.
		_hound.ShowArc = demo;
		foreach (Player player in _players)
		{
			player.Lives = _config.StartingLives;
			player.IsHolder = false;
			player.ForceHold = false;
			player.Velocity = Vector2.Zero;
			player.SimEnabled = false;
			player.ResetForNewGame();
		}
		// Demo mode is all-AI: P1 is never human there (and never in headless checks).
		_players[0].IsHuman = !demo && _config.Mode != RuntimeMode.HeadlessCheck;

		_stats.Passes = 0;
		_stats.Bites = 0;
		_stats.HoundBites = 0;
		_stats.RoundsCompleted = 0;
		_stats.DemoChecks = 0;
		_stats.DemoViolations = 0;

		_round = 0;
		_menuIdle = 0f;
		_demoRestart = 0f;
		_state = demo ? GameState.Demo : GameState.Playing;
		HideMenu();
		_gameOverOverlay.HideOverlay();
		_hud.SetDemo(demo);
		_touchStick.Active = true;
		StartRound();
	}

	private void StartRound()
	{
		_round++;
		_roundTime = _config.RoundTimeLimit;
		_roundIntro = _config.RoundIntroDuration;

		// The countdown phase (user): contestants MAY MOVE and pick a
		// position while the hound waits at its spawn — the AI holds its
		// spawn spot, the human steers freely; the stone and the carrier are
		// revealed at GO (BeginPlay).
		foreach (Player player in _players)
		{
			player.SimEnabled = !player.Eliminated;
			player.HoldPosition = !player.IsHuman;
			player.ResetPassCooldown(); // fresh round: no leftover cooldown
			player.ResetTeleportCooldown(); // fresh round: no leftover blink cooldown
		}
		_hound.SimEnabled = false;

		// Reposition survivors: clear of walls, rivals, and the hound's spawn.
		// Sampling happens in the rect, but only circle-interior points pass
		// (SampleSpawnPoint rejects the rect corners the circle cut away).
		var spawnRect = _arena.Bounds.Grow(-90f);
		var placed = new List<Vector2>();
		foreach (Player player in _players)
		{
			if (player.Eliminated)
			{
				continue;
			}
			Vector2 pos = SampleSpawnPoint(spawnRect, placed, 80f, _houndSpawn, 160f);
			player.GlobalPosition = pos;
			player.Velocity = Vector2.Zero;
			placed.Add(pos);
		}

		_hound.GlobalPosition = _houndSpawn;
		_hound.Velocity = Vector2.Zero;
		_hound.ResetForRound(_round, _config.Difficulty.HoundSpeedMult);
		// User invariant: a fresh round (a bite) must start with a fresh
		// KAMEHAME charge. The checks assert it (NoteRoundStart no-ops live).
		_checks.NoteRoundStart();
		// Difficulty-scaled reaction (user): the hound's redirect reaction time
		// mirrors the difficulty profile's ReactionTime (Hard fast, Easy slow).
		_hound.HoundReactionTime = _config.Difficulty.ReactionTime;
		_hound.Mode = ResolveHoundMode();
		_arena.ApplyVariant(_round); // palette rotates per round (grass/ice/lava/dirt)

		// The stone stays hidden until GO, and there is no carrier yet.
		_stone.Visible = false;
		_hound.Target = null;

		_hud.Update(_round, RoundLabel());
	}

	/// GO! — the countdown ended: reveal a random carrier among the
	/// survivors, hand them the stone, and the hound starts moving (user:
	/// everyone picked a position first).
	private void BeginPlay()
	{
		// Random carrier among the survivors (WC3: "a random player begins each
		// round holding the felstone").
		var survivors = _players.Where(p => !p.Eliminated).ToList();
		// Catch check: force a DETERMINISTIC holder that HOLDS (ForceHold — it
		// never passes) so the hound's convergence on a kiting carrier is
		// testable. Normal play picks a random carrier.
		Player holder = _checks.IsCatchCheck
			? survivors[0]
			: survivors[_config.Rng.Next(survivors.Count)];
		foreach (Player player in _players)
		{
			player.IsHolder = false;
			player.HoldPosition = false;
			player.ForceHold = _checks.IsCatchCheck && ReferenceEquals(player, holder);
		}
		holder.IsHolder = true;
		_hound.Target = holder;
		_stone.AttachTo(holder); // AttachTo makes the stone visible again
		_hound.SimEnabled = true;

		_hud.Update(_round, RoundLabel());
		GD.Print($"[round {_round}] carrier: {holder.PlayerName} (hound base speed {Mathf.RoundToInt(_hound.BaseRoundSpeed)}, mode {_hound.Mode})");
	}

	private string RoundLabel() =>
		$"{_config.Difficulty.Name} · hound {_hound.Mode} · {_arena.CurrentVariantName}";

	/// Per-round hound pursuit mode. Fixed choice from the CLI/config wins; Mix
	/// rolls per round with weights by difficulty (Easy = mostly straight-line,
	/// Hard = all three modes in play).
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

	private Vector2 SampleSpawnPoint(Rect2 area, List<Vector2> placed, float minPlayerDistance, Vector2 houndSpawn, float minHoundDistance)
	{
		for (int attempt = 0; attempt < 80; attempt++)
		{
			Vector2 candidate = new Vector2(
				(float)(_config.Rng.NextDouble() * (area.End.X - area.Position.X) + area.Position.X),
				(float)(_config.Rng.NextDouble() * (area.End.Y - area.Position.Y) + area.Position.Y));

			// The arena is a circle inscribed in the sampling rect: reject
			// candidates outside it (with body-radius clearance for the walls).
			bool tooClose = !_arena.IsInside(candidate, 50f) ||
				candidate.DistanceTo(houndSpawn) < minHoundDistance;
			foreach (Vector2 other in placed)
			{
				if (candidate.DistanceTo(other) < minPlayerDistance)
				{
					tooClose = true;
					break;
				}
			}
			if (!tooClose)
			{
				return candidate;
			}
		}
		// Fallback: arena centre offset upward (rarely reached).
		return area.GetCenter() + new Vector2(0f, -100f);
	}

	private void SetSimulation(bool enabled)
	{
		foreach (Player player in _players)
		{
			player.SimEnabled = enabled && !player.Eliminated;
		}
		_hound.SimEnabled = enabled;
	}

	// ---------- The hot potato ----------

	/// Execute a pass from the given carrier: the stone flies to the chosen
	/// receiver and the hound retargets THE MOMENT the stone leaves a hand -
	/// that redirect is the "sling".
	private void RequestPass(Player from)
	{
		if ((_state != GameState.Playing && _state != GameState.Demo) || _roundIntro > 0f)
		{
			return;
		}
		if (_stone.State != FelStoneState.Held || _stone.Holder != from)
		{
			return;
		}

		// Pass-skill cooldown (user): the thrower just threw — while the
		// cooldown runs they CANNOT pass again. Humans get a soft "denied"
		// blip (rate-limited); AI carriers are gated in Player.TryPass instead.
		if (from.PassCooldown > 0f)
		{
			if (from.IsHuman && _denyBlip <= 0f)
			{
				_sfx.BlockedPass(from.GlobalPosition);
				_denyBlip = 0.45f;
			}
			return;
		}

		// Human passes aim with the cursor (user): the stone goes to the
		// contestant closest to the mouse; AI keeps its calculated choice.
		Player? target = from.IsHuman ? ChooseTargetAtMouse(from) : ChoosePassTarget(from);
		if (target == null)
		{
			return;
		}

		from.IsHolder = false;
		_stone.FlyTo(target);
		_sfx.Throw(from.GlobalPosition); // the sling's whoosh (user)
		_hound.Target = target;
		// The sling (user): the moment the stone leaves a hand, the hound
		// REACTS to the redirect — it keeps its old heading for a short
		// difficulty-scaled reaction time, then commits to the new target
		// (the drift/carve resumes from there on later ticks).
		_hound.ReactToRedirect();
		_stats.Passes++;
		// The throw starts the pass-skill cooldown (user): the countdown ring
		// runs on the thrower; if the stone comes back before it ends, they run.
		from.StartPassCooldown();
		// Verbose pass log lives in CheckRunner (physics/gameplay checks only).
		_checks.LogPass(from, target);
	}

	/// Human teleport entry (E key action + right-click + BLINK pad): gated to
	/// live play outside the countdown; a blink attempted during its cooldown
	/// gets a rate-limited "denied" blip (same pattern as a blocked pass).
	private void HumanTeleport()
	{
		if (_state != GameState.Playing || _roundIntro > 0f)
		{
			return;
		}
		Player p1 = _players[0];
		if (!p1.TeleportReady)
		{
			if (_tpDenyBlip <= 0f)
			{
				_sfx.BlockedPass(p1.GlobalPosition);
				_tpDenyBlip = 0.45f;
			}
			return;
		}
		p1.TryTeleportHuman();
	}

	private void OnStoneArrived(FelStone stone)
	{
		if (_stone.State != FelStoneState.Flying)
		{
			return; // stale/duplicate arrival
		}

		Player? receiver = stone.FlyTarget;
		if (receiver == null || receiver.Eliminated)
		{
			// No valid receiver: hand the stone to a random survivor.
			var survivors = _players.Where(p => !p.Eliminated).ToList();
			receiver = survivors.Count > 0
				? survivors[_config.Rng.Next(survivors.Count)]
				: _players[0];
		}

		receiver.IsHolder = true;
		_stone.AttachTo(receiver);
		_hound.Target = receiver;
		_hound.ResetCharge(); // fresh KAMEHAME-HAAA calm on every catch

		// Catch feedback (user): a distinct chime when YOU receive the
		// stone — a soft thud for everyone else.
		if (receiver.IsHuman)
		{
			_sfx.CatchYou(receiver.GlobalPosition);
		}
		else
		{
			_sfx.CatchOther(receiver.GlobalPosition);
		}
	}

	/// The human's aim (user): the contestant closest to the mouse cursor —
	/// the cursor is what you point with, so "click near who you want the
	/// stone". The passer and the eliminated are excluded; if there is
	/// nobody else, fall back to the calculated choice.
	private Player? ChooseTargetAtMouse(Player from)
	{
		Vector2 mouse = from.GetGlobalMousePosition();
		Player? best = null;
		float bestDist = float.MaxValue;
		foreach (Player candidate in _players)
		{
			if (candidate == from || candidate.Eliminated)
			{
				continue;
			}
			float d = candidate.GlobalPosition.DistanceTo(mouse);
			if (d < bestDist)
			{
				bestDist = d;
				best = candidate;
			}
		}
		return best ?? ChoosePassTarget(from);
	}

	/// Pass-target choice blends "nearest to me" (safe hand-off) with "farthest
	/// from the hound" (best sling geometry), weighted by the profile's smarts.
	private Player? ChoosePassTarget(Player from)
	{
		float smarts = from.IsHuman ? AiProfile.Normal.TargetSmarts : from.Profile.TargetSmarts;

		Player? best = null;
		double bestScore = double.NegativeInfinity;
		foreach (Player candidate in _players)
		{
			if (candidate == from || candidate.Eliminated)
			{
				continue;
			}
			double houndDist = _hound.GlobalPosition.DistanceTo(candidate.GlobalPosition);
			double fromDist = from.GlobalPosition.DistanceTo(candidate.GlobalPosition);
			double score = smarts * houndDist - (1f - smarts) * fromDist;
			if (score > bestScore)
			{
				bestScore = score;
				best = candidate;
			}
		}
		return best;
	}

	/// A bite (or the round-timeout "stone burn"): the carrier loses a life.
	private void Bite(Player victim, string reason)
	{
		_stats.Bites++;
		_stats.RoundsCompleted++;
		_hound.OnBite(); // elastic squash impulse on the hound
		victim.Flash();  // red flash feedback on the victim
		victim.Lives--;
		victim.IsHolder = false;
		GD.Print($"[bite] {victim.PlayerName} {reason} - lives left: {victim.Lives}");

		if (victim.Lives <= 0)
		{
			victim.Eliminate();
			GD.Print($"[out] {victim.PlayerName} is eliminated - the rest spend eternity in hell");
		}

		if (Survivors() <= 1)
		{
			EndGame();
		}
		else if (_config.Mode != RuntimeMode.HeadlessCheck)
		{
			// User: everyone sees WHO got bitten for ~2 s before the next
			// round starts. Headless checks skip the beat (no budget churn).
			StartBiteMessage(victim);
		}
		else
		{
			StartRound();
		}
	}

	/// User: a bite pauses the match so EVERY contestant sees who was bitten
	/// (~2 s), then the next round starts. The sim is frozen during the beat
	/// (nobody moves, no re-bite); the message shows, then StartRound.
	private void StartBiteMessage(Player victim)
	{
		SetSimulation(false); // freeze: a clean static beat, no re-bite
		_hud.SetBiteMessage($"{victim.PlayerName} was bitten!");
		_biteMessageTimer = BiteMessageSeconds;
		GD.Print($"[bite-message] {victim.PlayerName} was bitten - message {BiteMessageSeconds}s");
	}

	private int Survivors() => _players.Count(p => !p.Eliminated);

	/// Leave the demo: back to the menu, simulation frozen, stick released.
	private void ExitDemo()
	{
		GD.Print($"[demo] stopped after {_stats.DemoChecks}s: watchdog checks={_stats.DemoChecks}, " +
			$"violations={_stats.DemoViolations}, passes={_stats.Passes}, bites={_stats.Bites}, " +
			$"rounds={_stats.RoundsCompleted}, survivors={Survivors()}");
		ExitToMenu();
	}

	/// Back to the menu from anywhere live (demo or manual play): simulation
	/// frozen, menu shown, stick released, overlays cleared. (User: manual
	/// play used to have no way out — Esc now bails at any time.)
	private void ExitToMenu()
	{
		_demo = false;
		_state = GameState.Menu;
		SetSimulation(false);
		_menuIdle = 0f;
		ShowMenu();
		_hud.SetDemo(false);
		_gameOverOverlay.HideOverlay();
		_touchStick.Active = false;
	}

	private void EndGame()
	{
		_state = GameState.GameOver;
		SetSimulation(false);
		if (_demo)
		{
			// Demo/training loop: restart the all-AI game after a short beat so
			// the watchdog keeps running (headless --check-demo) or the attract
			// mode keeps playing (in-game demo / --demo launch).
			_demoRestart = 3f;
		}
		_touchStick.Active = false;

		Player? winner = _players.FirstOrDefault(p => !p.Eliminated);
		string message = winner == null
			? "Mutual destruction. Nobody goes home."
			: winner == _players[0]
				? "YOU SURVIVE! Sent back to earth - the fellhounds go hungry."
				: $"{winner.PlayerName} survives... the rest spend eternity in hell.";

		_gameOverOverlay.Setup("GAME OVER", $"{message}\nPress SPACE or tap to play again");
		_gameOverOverlay.ShowOverlay();
		GD.Print($"[gameover] winner: {(winner?.PlayerName ?? "none")} after {_round} rounds");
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
			GetTree().Quit(exitCode.Value);
			return;
		}

		switch (_state)
		{
			case GameState.Menu:
				// Attract mode: after a while idle on the menu, the AI plays itself.
				_menuIdle += dt;
				if (_menuIdle >= MenuAutoDemoSeconds)
				{
					StartGame(demo: true);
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
				// Esc: bail a live match back to the menu (user: manual play
				// had no way out until this existed).
				if (Input.IsActionJustPressed("to_menu"))
				{
					ExitToMenu();
					break;
				}

				if (_state == GameState.Demo)
				{
					// Leave the demo: back to the menu (any pass input).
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

				// Post-bite message beat (user): the sim is frozen and everyone
				// sees who got bitten for ~2 s; when it elapses the next round
				// starts. Bite detection / input are skipped during the beat.
				if (_biteMessageTimer > 0f)
				{
					_biteMessageTimer -= dt;
					if (_biteMessageTimer <= 0f)
					{
						_biteMessageTimer = 0f;
						_hud.SetBiteMessage(""); // clear the message
						StartRound();            // next round (countdown + reposition)
					}
					else
					{
						_hud.Update(_round, RoundLabel());
					}
					break;
				}

				if (_roundIntro > 0f)
				{
					// The countdown (user): a big 3-2-1 while everyone picks
					// a position; the hound waits until GO.
					_roundIntro -= dt;
					if (_roundIntro <= 0f)
					{
						BeginPlay();
						_hud.SetCountdown("GO!"); // flashes, then auto-clears
					}
					else
					{
						_hud.SetCountdown(Mathf.CeilToInt(_roundIntro).ToString());
						_hud.Update(_round, RoundLabel());
					}
					break;
				}

				// The round timer only exists when a limit is set (the
				// headless-check accelerator). Normal play is
				// last-man-standing: no timer, rounds end by bites alone.
				if (_config.RoundTimeLimit > 0f)
				{
					_roundTime -= dt;
				}

				// Human pass (the pad fires the same action on touch) — never in demo.
				if (_state == GameState.Playing &&
					_players[0].IsHolder && _stone.State == FelStoneState.Held &&
					Input.IsActionJustPressed("pass_p1"))
				{
					RequestPass(_players[0]);
				}

				// Human teleport (the BLINK pad fires the same action on touch)
				// — never in demo; the countdown gate lives in HumanTeleport.
				if (_state == GameState.Playing &&
					Input.IsActionJustPressed("teleport_p1"))
				{
					HumanTeleport();
				}

				// Bite: hound reaches the carrier while the stone is held.
				if (_stone.State == FelStoneState.Held && _stone.Holder is Player carrier)
				{
					if (_hound.Bites(carrier))
					{
						_stats.HoundBites++;
						Bite(carrier, "was bitten");
					}
					else if (_config.RoundTimeLimit > 0f && _roundTime <= 0f)
					{
						// Anti-idle rule (v3.42) — only when a round limit is
						// set (the headless-check accelerator). Normal play is
						// last-man-standing: no timer burn.
						Bite(carrier, "was burned by the stone (timeout)");
					}
				}

				_hud.Update(_round, RoundLabel());
				break;

			case GameState.GameOver:
				if (_demo && _demoRestart > 0f)
				{
					_demoRestart -= dt;
					if (_demoRestart <= 0f)
					{
						StartGame(demo: true);
						break;
					}
				}
				if (Input.IsActionJustPressed("pass_p1"))
				{
					StartGame();
				}
				if (Input.IsActionJustPressed("to_menu"))
				{
					ExitToMenu();
				}
				break;
		}
	}

	/// Mouse input (user): a left click PASSES and a right click TELEPORTS
	/// during play — gameplay only. Handled here, NOT as action events, so the
	/// menu stays exactly as it is (buttons + Space; a click on Difficulty must
	/// not start the game) and the demo keeps its Space/tap-to-exit. Touch
	/// devices are skipped: taps belong to the stick + pads there.
	public override void _UnhandledInput(InputEvent @event)
	{
		if (_quitForHelp || DisplayServer.IsTouchscreenAvailable() || _state != GameState.Playing)
		{
			return;
		}
		// MOUSE_BUTTON_LEFT = 1, RIGHT = 2; the 4.7 C# binding exposes
		// ButtonIndex without the MouseButtonIndex enum name in scope — compare
		// as int.
		if (@event is InputEventMouseButton { Pressed: true } btn)
		{
			int button = (int)btn.ButtonIndex;
			if (button == 1)
			{
				RequestPass(_players[0]); // validates holder/stone/intro internally
			}
			else if (button == 2)
			{
				HumanTeleport(); // validates state/countdown/cooldown internally
			}
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_quitForHelp)
		{
			return;
		}
		// Per-frame physics-quality sampling lives in CheckRunner (speed caps
		// only — the interpenetration assertion was removed: contestants move
		// through each other by design); the physics check asserts its counters.
		if (_state == GameState.Playing || _state == GameState.Demo)
		{
			_checks.SamplePhysicsQuality();
		}
	}
}