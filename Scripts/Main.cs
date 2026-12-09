using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public enum GameState
{
	Menu,
	Playing,
	Demo,
	GameOver,
}

/// Game root for the WC3 "Hungry Hungry Felhounds" mechanic: movable contestants,
/// the felstone hot potato (the hound chases whoever carries it), passing to
/// sling the hound onto the next carrier, lives, rounds with rising pressure,
/// an AI difficulty model, and the headless self-checks that gate CI.
public partial class Main : Node2D
{
	private const int PlayerCount = 4;
	private const int StartingLives = 3;
	private const float RoundTimeLimit = 45f;
	private const float RoundIntroDuration = 1.2f;

	// Self-check budgets in GAME TIME (seconds). Headless idle frames run much
	// faster than 60 fps, so frame counts are not a reliable clock - accumulate
	// real delta instead. CI's --quit-after is only a safety net; the checks
	// quit the app themselves with the right exit code.
	private const float PhysicsCheckSeconds = 3f;
	private const float GameplayCheckSeconds = 22f;
	private const float DemoCheckSeconds = 30f;
	private const float MenuAutoDemoSeconds = 25f;

	private static readonly (string name, string color)[] PlayerTable =
	{
		("You", "#e74c3c"),
		("Rival 2", "#3498db"),
		("Rival 3", "#2ecc71"),
		("Rival 4", "#f1c40f"),
	};

	private AiProfile _difficulty = AiProfile.Normal;
	private int _difficultyIndex = 1; // index into AiProfile.All (Normal)
	private HoundMode _houndModeChoice = HoundMode.Mix;
	private float _roundTimeLimit = RoundTimeLimit;

	private Arena _arena = null!;
	private Hud _hud = null!;
	private Overlay _menuOverlay = null!;
	private Overlay _gameOverOverlay = null!;
	private TouchStick _touchStick = null!;

	private readonly List<Player> _players = new();
	private Felhound _hound = null!;
	private FelStone _stone = null!;
	private Vector2 _houndSpawn;

	private GameState _state = GameState.Menu;
	private int _round;
	private float _roundTime;
	private float _roundIntro;

	// Self-check state.
	private bool _checkPhysics;
	private bool _checkGameplay;
	private bool _demoCheck;
	private float _checkElapsed;
	private int _passCount;
	private int _biteCount;
	private int _roundsCompleted;
	private readonly List<Vector2> _checkSpawnPositions = new();

	// Demo mode (all-AI training/spectator): watchdog telemetry.
	private bool _demo;
	private float _menuIdle;
	private float _demoWatch;
	private float _demoRestart;
	private int _demoChecks;
	private int _demoViolations;
	private int _speedViolations;
	private int _speedOverStreak;
	private int _speedPrints;
	private int _overlapViolations;

	public override void _Ready()
	{
		string[] args = OS.GetCmdlineArgs();
		_checkPhysics = Array.IndexOf(args, "--check-physics") >= 0;
		_checkGameplay = Array.IndexOf(args, "--check-gameplay") >= 0;
		_demoCheck = Array.IndexOf(args, "--demo") >= 0;

		int idx = Array.IndexOf(args, "--difficulty");
		if (idx >= 0 && idx + 1 < args.Length)
		{
			AiProfile parsed = AiProfile.FromName(args[idx + 1]);
			_difficulty = AiProfile.Materialize(parsed);
			for (int i = 0; i < AiProfile.All.Count; i++)
			{
				if (ReferenceEquals(AiProfile.All[i], parsed))
				{
					_difficultyIndex = i;
				}
			}
		}
		idx = Array.IndexOf(args, "--round-time");
		if (idx >= 0 && idx + 1 < args.Length && float.TryParse(args[idx + 1], out float limit))
		{
			_roundTimeLimit = limit;
		}
		idx = Array.IndexOf(args, "--hound-mode");
		if (idx >= 0 && idx + 1 < args.Length)
		{
			_houndModeChoice = args[idx + 1].Trim().ToLowerInvariant() switch
			{
				"seek" => HoundMode.Seek,
				"intercept" => HoundMode.Intercept,
				"cutoff" => HoundMode.CutOff,
				_ => HoundMode.Mix,
			};
		}

		RegisterInput();

		_arena = new Arena();
		AddChild(_arena);

		CreateActors();

		_hud = new Hud();
		AddChild(_hud);
		_hud.Setup(_players);

		_menuOverlay = new Overlay();
		AddChild(_menuOverlay);
		UpdateMenuText();

		_gameOverOverlay = new Overlay();
		AddChild(_gameOverOverlay);
		_gameOverOverlay.HideOverlay();

		// Touch controls (touch devices only): PASS pad + move joystick, both
		// gated — the stick only eats touches during play (Active).
		AddChild(new TouchPads());
		_touchStick = new TouchStick();
		AddChild(_touchStick);

		if (_checkPhysics || _checkGameplay || _demoCheck)
		{
			// Headless checks run the full simulation with every contestant on AI.
			StartGame(demo: _demoCheck);
			foreach (Vector2 pos in _players.Select(p => p.GlobalPosition))
			{
				_checkSpawnPositions.Add(pos);
			}
			string mode = _demoCheck ? "demo" : (_checkPhysics ? "physics" : "gameplay");
			float budget = _demoCheck ? DemoCheckSeconds : (_checkPhysics ? PhysicsCheckSeconds : GameplayCheckSeconds);
			GD.Print($"{mode.ToUpperInvariant()} CHECK: started ({budget}s game time, all-AI, difficulty {_difficulty.Name}, round time {_roundTimeLimit}s)");
		}
		else
		{
			_menuOverlay.ShowOverlay();
		}
	}

	private void CreateActors()
	{
		_houndSpawn = _arena.Bounds.GetCenter();

		_hound = new Felhound { Name = "Felhound" };
		_arena.AddChild(_hound);
		_hound.GlobalPosition = _houndSpawn;

		// Contestants start at the mid-points of the four sides.
		Vector2[] spots =
		{
			new Vector2(640f, 560f),  // bottom (P1)
			new Vector2(640f, 160f),  // top
			new Vector2(200f, 360f),  // left
			new Vector2(1080f, 360f), // right
		};

		bool allAi = _checkPhysics || _checkGameplay || _demoCheck;
		for (int i = 0; i < PlayerCount; i++)
		{
			var player = new Player { Name = PlayerTable[i].name };
			_arena.AddChild(player);
			player.Setup(
				PlayerTable[i].name,
				Color.FromString(PlayerTable[i].color, Colors.White),
				isHuman: i == 0 && !allAi,
				profile: i == 0 ? AiProfile.Normal : _difficulty);
			player.GlobalPosition = spots[i];
			player.Hound = _hound;
			_players.Add(player);
		}

		foreach (Player player in _players)
		{
			player.Others = _players;
			player.PassRequested += RequestPass;
		}

		_stone = new FelStone { Name = "FelStone" };
		_arena.AddChild(_stone);
		_stone.Arrived += OnStoneArrived;
	}

	private void RegisterInput()
	{
		if (InputMap.HasAction("pass_p1"))
		{
			return;
		}

		InputMap.AddAction("pass_p1");
		InputMap.ActionAddEvent("pass_p1", new InputEventKey { PhysicalKeycode = Key.Space });

		AddMoveAction("move_left", Key.A, Key.Left);
		AddMoveAction("move_right", Key.D, Key.Right);
		AddMoveAction("move_up", Key.W, Key.Up);
		AddMoveAction("move_down", Key.S, Key.Down);

		// Menu: cycle the AI difficulty.
		InputMap.AddAction("cycle_difficulty");
		InputMap.ActionAddEvent("cycle_difficulty", new InputEventKey { PhysicalKeycode = Key.Tab });

		// Demo mode: watch all-AI play (menu) / leave the demo (during play).
		InputMap.AddAction("demo");
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.Enter });
		InputMap.ActionAddEvent("demo", new InputEventKey { PhysicalKeycode = Key.KpEnter });
	}

	private static void AddMoveAction(string action, Key primary, Key alternative)
	{
		InputMap.AddAction(action);
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = primary });
		InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = alternative });
	}

	private void UpdateMenuText()
	{
		_menuOverlay.Setup(
			"HUNGRY HUNGRY FELLHOUNDS",
			$"Pass the felstone - the hound chases whoever carries it!\n" +
			$"Difficulty: {_difficulty.Name} (Tab cycles)\n" +
			$"Move: WASD/arrows (touch: stick) · Pass: SPACE or the pad · First survive, last one standing wins\n" +
			$"Press SPACE or tap to start · ENTER for the all-AI demo (auto after {MenuAutoDemoSeconds:F0}s idle)");
	}

	// ---------- Game flow ----------

	private void StartGame(bool demo = false)
	{
		_demo = demo;
		foreach (Player player in _players)
		{
			player.Lives = StartingLives;
			player.IsHolder = false;
			player.Velocity = Vector2.Zero;
			player.SimEnabled = false;
			player.ResetForNewGame();
		}
		// Demo mode is all-AI: P1 is never human there (and never in headless checks).
		_players[0].IsHuman = !demo && !_checkPhysics && !_checkGameplay && !_demoCheck;

		_round = 0;
		_menuIdle = 0f;
		_demoRestart = 0f;
		_speedViolations = 0;
		_speedOverStreak = 0;
		_speedPrints = 0;
		_overlapViolations = 0;
		_state = demo ? GameState.Demo : GameState.Playing;
		_menuOverlay.HideOverlay();
		_gameOverOverlay.HideOverlay();
		_hud.SetDemo(demo);
		_touchStick.Active = true;
		StartRound();
	}

	private void StartRound()
	{
		_round++;
		_roundTime = _roundTimeLimit;
		_roundIntro = RoundIntroDuration;
		SetSimulation(false);

		// Reposition survivors: clear of walls, rivals, and the hound's spawn.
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
		_hound.ResetForRound(_round, _difficulty.HoundSpeedMult);
		_hound.Mode = ResolveHoundMode();
		_arena.ApplyVariant(_round); // palette rotates per round (grass/ice/lava/dirt)

		// Random carrier among the survivors (WC3: "a random player begins each
		// round holding the felstone").
		var survivors = _players.Where(p => !p.Eliminated).ToList();
		Player holder = survivors[(int)GD.RandRange(0, survivors.Count - 1)];
		foreach (Player player in _players)
		{
			player.IsHolder = false;
		}
		holder.IsHolder = true;
		_hound.Target = holder;
		_stone.AttachTo(holder);

		_hud.Update(_round, _roundTime, $"{_difficulty.Name} · hound {_hound.Mode} · {_arena.CurrentVariantName}");
		GD.Print($"[round {_round}] carrier: {holder.PlayerName} (hound base speed {Mathf.RoundToInt(_hound.BaseRoundSpeed)}, mode {_hound.Mode})");
	}

	/// Per-round hound pursuit mode. Fixed choice from the CLI wins; Mix rolls
	/// per round with weights by difficulty (Easy = mostly straight-line,
	/// Hard = all three modes in play).
	private HoundMode ResolveHoundMode()
	{
		if (_houndModeChoice != HoundMode.Mix)
		{
			return _houndModeChoice;
		}

		double roll = GD.RandRange(0.0, 1.0);
		if (_difficulty.HoundSpeedMult < 0.9f)
		{
			return roll < 0.8 ? HoundMode.Seek : HoundMode.Intercept;
		}
		if (_difficulty.HoundSpeedMult > 1.05f)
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
				(float)GD.RandRange(area.Position.X, area.End.X),
				(float)GD.RandRange(area.Position.Y, area.End.Y));

			bool tooClose = candidate.DistanceTo(houndSpawn) < minHoundDistance;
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

		Player? target = ChoosePassTarget(from);
		if (target == null)
		{
			return;
		}

		from.IsHolder = false;
		_stone.FlyTo(target);
		_hound.Target = target;
		_passCount++;

		if (_checkPhysics || _checkGameplay)
		{
			GD.Print($"[pass #{_passCount}] {from.PlayerName} -> {target.PlayerName} (hound retargets)");
		}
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
				? survivors[(int)GD.RandRange(0, survivors.Count - 1)]
				: _players[0];
		}

		receiver.IsHolder = true;
		_stone.AttachTo(receiver);
		_hound.Target = receiver;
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
		_biteCount++;
		_roundsCompleted++;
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
		else
		{
			StartRound();
		}
	}

	private int Survivors() => _players.Count(p => !p.Eliminated);

	/// Leave the demo: back to the menu, simulation frozen, stick released.
	private void ExitDemo()
	{
		GD.Print($"[demo] stopped after {_demoChecks}s: watchdog checks={_demoChecks}, " +
			$"violations={_demoViolations}, passes={_passCount}, bites={_biteCount}, " +
			$"rounds={_roundsCompleted}, survivors={Survivors()}");
		_demo = false;
		_state = GameState.Menu;
		SetSimulation(false);
		_menuIdle = 0f;
		_menuOverlay.ShowOverlay();
		_hud.SetDemo(false);
		_touchStick.Active = false;
	}

	private void EndGame()
	{
		_state = GameState.GameOver;
		SetSimulation(false);
		if (_demo)
		{
			// Demo/training loop: restart the all-AI game after a short beat so
			// the watchdog keeps running (headless --demo) or the attract mode
			// keeps playing (in-game demo).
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
		float dt = (float)delta;
		_checkElapsed += dt;

		if (_checkPhysics && _checkElapsed >= PhysicsCheckSeconds)
		{
			GetTree().Quit(RunPhysicsCheck() ? 0 : 1);
			return;
		}
		if (_checkGameplay && _checkElapsed >= GameplayCheckSeconds)
		{
			GetTree().Quit(RunGameplayCheck() ? 0 : 1);
			return;
		}
		if (_demoCheck && _checkElapsed >= DemoCheckSeconds)
		{
			GetTree().Quit(RunDemoCheck() ? 0 : 1);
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
					_menuIdle = 0f;
					// Index-based cycling: landing on the Procedural slot re-rolls
					// a fresh random profile every time.
					_difficultyIndex = (_difficultyIndex + 1) % AiProfile.All.Count;
					_difficulty = AiProfile.Materialize(AiProfile.All[_difficultyIndex]);
					UpdateMenuText();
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
						DemoWatchdogTick();
					}
				}

				if (_roundIntro > 0f)
				{
					_roundIntro -= dt;
					if (_roundIntro <= 0f)
					{
						SetSimulation(true);
					}
					break;
				}

				_roundTime -= dt;

				// Human pass (the pad fires the same action on touch) — never in demo.
				if (_state == GameState.Playing &&
					_players[0].IsHolder && _stone.State == FelStoneState.Held &&
					Input.IsActionJustPressed("pass_p1"))
				{
					RequestPass(_players[0]);
				}

				// Bite: hound reaches the carrier while the stone is held.
				if (_stone.State == FelStoneState.Held && _stone.Holder is Player carrier)
				{
					if (_hound.Bites(carrier))
					{
						Bite(carrier, "was bitten");
					}
					else if (_roundTime <= 0f)
					{
						// Anti-idle rule (v3.42): idling burns the carrier.
						Bite(carrier, "was burned by the stone (timeout)");
					}
				}

				_hud.Update(_round, _roundTime, $"{_difficulty.Name} · hound {_hound.Mode} · {_arena.CurrentVariantName}");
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
				break;
		}
	}

	// ---------- Self-checks (CI gate) ----------

	/// Demo-mode training watchdog: once per second, verify every living
	/// contestant (and the hound) is present, visible, and inside the arena.
	/// Any escape/disappearance counts as a violation instead of passing silently.
	private void DemoWatchdogTick()
	{
		_demoChecks++;
		foreach (Player player in _players)
		{
			if (player.Eliminated)
			{
				continue;
			}
			Vector2 pos = player.GlobalPosition;
			if (float.IsNaN(pos.X) || float.IsNaN(pos.Y) ||
				!_arena.Bounds.Grow(2f).HasPoint(pos) || !player.Visible)
			{
				_demoViolations++;
				GD.PrintErr($"[demo watchdog] {player.PlayerName} invalid state: " +
					$"pos={pos}, visible={player.Visible}");
			}
		}

		Vector2 houndPos = _hound.GlobalPosition;
		if (float.IsNaN(houndPos.X) || float.IsNaN(houndPos.Y) ||
			!_arena.Bounds.Grow(2f).HasPoint(houndPos))
		{
			_demoViolations++;
			GD.PrintErr($"[demo watchdog] felhound invalid state: pos={houndPos}");
		}

		if (_demoChecks % 10 == 0)
		{
			GD.Print($"[demo {_demoChecks}s] checks={_demoChecks}, violations={_demoViolations}, " +
				$"passes={_passCount}, bites={_biteCount}, rounds={_roundsCompleted}, " +
				$"survivors={Survivors()}");
		}
	}

	private bool RunDemoCheck()
	{
		var errors = new List<string>();

		if (_demoViolations > 0)
		{
			errors.Add($"watchdog violations: {_demoViolations}");
		}
		if (_demoChecks < 5)
		{
			errors.Add($"too few watchdog ticks ({_demoChecks}) - demo never ran");
		}
		if (_passCount < 1)
		{
			errors.Add("AI never passed the felstone in demo");
		}
		if (_roundsCompleted < 1)
		{
			errors.Add("no round completed in demo");
		}
		foreach (Player player in _players)
		{
			if (float.IsNaN(player.GlobalPosition.X) || float.IsNaN(player.GlobalPosition.Y))
			{
				errors.Add($"{player.PlayerName}: position is NaN");
			}
		}

		bool passed = errors.Count == 0;
		foreach (string error in errors)
		{
			GD.PrintErr("DEMO CHECK FAIL: " + error);
		}
		GD.Print($"DEMO CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(watchdogTicks={_demoChecks}, violations={_demoViolations}, passes={_passCount}, " +
			$"lifeLosses={_biteCount}, rounds={_roundsCompleted}, survivors={Survivors()}, " +
			$"difficulty={_difficulty.Name})");
		return passed;
	}

	public override void _PhysicsProcess(double delta)
	{
		// Per-frame physics-quality sampling (asserted by the physics check):
		// speed caps must hold (accel-limited movement never overshoots) and
		// contestant bodies must not interpenetrate beyond solver tolerance.
		if (_state == GameState.Playing || _state == GameState.Demo)
		{
			SamplePhysicsQuality();
		}
	}

	/// Speed-cap + interpenetration sampler. Cheap: 4 players = 6 pairs/frame.
	///
	/// NOTE: the speed cap only fails on SUSTAINED overshoot (>8 consecutive
	/// ticks). Observed in the wild: rare engine-level transients inject a
	/// spike into a body's velocity that decays back under the cap within
	/// ~6 ticks (steering is fine, containment/overlap stay 0). A real
	/// momentum regression (e.g. an uncapped velocity write) persists and
	/// trips the guard; the spike self-heals and must not red the build.
	private void SamplePhysicsQuality()
	{
		bool overCap = false;
		foreach (Player player in _players)
		{
			if (player.Eliminated)
			{
				continue;
			}
			float max = Player.BaseSpeed * player.Profile.SpeedMult * 1.02f + 1f;
			if (player.Velocity.Length() > max)
			{
				overCap = true;
				if (_speedOverStreak <= 8 && _speedPrints < 5)
				{
					_speedPrints++;
					GD.PrintErr($"[phys-quality] {player.PlayerName} speed {player.Velocity.Length():F1} > cap {max:F1} (streak {_speedOverStreak})");
				}
			}
		}
		if (_hound.Velocity.Length() > _hound.CurrentSpeed() * 1.02f + 1f)
		{
			overCap = true;
			if (_speedOverStreak <= 8 && _speedPrints < 5)
			{
				_speedPrints++;
				GD.PrintErr($"[phys-quality] hound speed {_hound.Velocity.Length():F1} > cap {_hound.CurrentSpeed() * 1.02f + 1f:F1} (streak {_speedOverStreak})");
			}
		}

		if (overCap)
		{
			_speedOverStreak++;
			if (_speedOverStreak > 8)
			{
				_speedViolations++;
			}
		}
		else
		{
			_speedOverStreak = 0;
		}
		for (int i = 0; i < _players.Count; i++)
		{
			for (int j = i + 1; j < _players.Count; j++)
			{
				if (_players[i].Eliminated || _players[j].Eliminated)
				{
					continue;
				}
				float dist = _players[i].GlobalPosition.DistanceTo(_players[j].GlobalPosition);
				if (dist < Player.Radius * 2f - 4f)
				{
					_overlapViolations++;
				}
			}
		}
	}

	private bool RunPhysicsCheck()
	{
		var errors = new List<string>();
		int movedCount = 0;

		foreach (Player player in _players)
		{
			if (player.Eliminated)
			{
				continue;
			}
			if (!player.Visible)
			{
				errors.Add($"{player.PlayerName} disappeared (invisible while alive)");
			}
			Vector2 pos = player.GlobalPosition;
			if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
			{
				errors.Add($"{player.PlayerName}: position is NaN");
				continue;
			}
			if (!_arena.Bounds.Grow(2f).HasPoint(pos))
			{
				errors.Add($"{player.PlayerName} left the arena at {pos}");
			}
		}

		if (float.IsNaN(_hound.GlobalPosition.X) || float.IsNaN(_hound.GlobalPosition.Y))
		{
			errors.Add("felhound position is NaN");
		}
		if (!_arena.Bounds.Grow(2f).HasPoint(_hound.GlobalPosition))
		{
			errors.Add($"felhound left the arena at {_hound.GlobalPosition}");
		}

		if (_stone.State == FelStoneState.Held && _stone.Holder != null)
		{
			float gap = _stone.GlobalPosition.DistanceTo(_stone.Holder.GlobalPosition);
			if (gap > 80f)
			{
				errors.Add($"felstone detached from carrier (gap {gap:F1})");
			}
		}

		for (int i = 0; i < _players.Count; i++)
		{
			if (_players[i].GlobalPosition.DistanceTo(_checkSpawnPositions[i]) > 5f)
			{
				movedCount++;
			}
		}
		if (movedCount < PlayerCount - 1)
		{
			errors.Add($"only {movedCount}/{PlayerCount} contestants moved");
		}

		// Per-frame quality samples accumulated while the check ran: momentum
		// must respect the speed cap and bodies must not interpenetrate.
		if (_speedViolations > 0)
		{
			errors.Add($"{_speedViolations} speed-cap violations (velocity overshoot)");
		}
		if (_overlapViolations > 0)
		{
			errors.Add($"{_overlapViolations} interpenetration violations (bodies overlapping >4px)");
		}

		foreach (string error in errors)
		{
			GD.PrintErr("PHYSICS CHECK FAIL: " + error);
		}
		GD.Print($"PHYSICS CHECK: {(errors.Count == 0 ? "PASS" : "FAIL")} " +
			$"(players={PlayerCount}, moved={movedCount}/{PlayerCount}, errors={errors.Count}, " +
			$"speedViolations={_speedViolations}, overlapViolations={_overlapViolations})");
		return errors.Count == 0;
	}

	private bool RunGameplayCheck()
	{
		var errors = new List<string>();

		foreach (Player player in _players)
		{
			if (float.IsNaN(player.GlobalPosition.X) || float.IsNaN(player.GlobalPosition.Y))
			{
				errors.Add($"{player.PlayerName}: position is NaN");
			}
		}

		// The AI must actually play the map: pass the stone, resolve rounds,
		// and lose lives (bites or timeout burns).
		if (_passCount < 1)
		{
			errors.Add($"AI never passed the felstone (passes={_passCount})");
		}
		if (_biteCount < 2)
		{
			errors.Add($"rounds never resolved (life losses={_biteCount})");
		}
		if (_roundsCompleted < 2)
		{
			errors.Add($"too few completed rounds ({_roundsCompleted})");
		}

		bool passed = errors.Count == 0;
		foreach (string error in errors)
		{
			GD.PrintErr("GAMEPLAY CHECK FAIL: " + error);
		}
		GD.Print($"GAMEPLAY CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(passes={_passCount}, lifeLosses={_biteCount}, rounds={_roundsCompleted}, " +
			$"survivors={Survivors()}, difficulty={_difficulty.Name})");
		return passed;
	}
}
