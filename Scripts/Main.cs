using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public enum GameState
{
	Menu,
	Playing,
	GameOver,
}

/// Game root: arena, marbles, fellhounds, game states (menu/playing/game-over),
/// touch + keyboard input, and the headless self-checks.
public partial class Main : Node2D
{
	private const int MarbleCount = 24;
	private const float MinSpawnDistance = 34f; // 2 * radius + slack

	private int _targetScore = 20;
	private float _timeLimit = 90f;

	// Player table: index, name, colour, body position, forward (toward centre), human?
	private static readonly (int index, string name, string color, Vector2 pos, Vector2 forward, bool human)[] Players =
	{
		(0, "You", "#e74c3c", new Vector2(640, 655), new Vector2(0, -1), true),        // bottom
		(1, "Fellhound 2", "#3498db", new Vector2(640, 65), new Vector2(0, 1), false),  // top
		(2, "Fellhound 3", "#2ecc71", new Vector2(95, 360), new Vector2(1, 0), false),   // left
		(3, "Fellhound 4", "#f1c40f", new Vector2(1185, 360), new Vector2(-1, 0), false), // right
	};

	private Arena _arena = null!;
	private Hud _hud = null!;
	private Overlay _menuOverlay = null!;
	private Overlay _gameOverOverlay = null!;

	private readonly List<Marble> _marbles = new();
	private readonly List<Fellhound> _fellhounds = new();
	private readonly List<Vector2> _spawnPositions = new();

	private GameState _state = GameState.Menu;
	private float _timeRemaining;
	private bool _checkPhysics;
	private bool _checkGameplay;
	private int _frames;

	public override void _Ready()
	{
		string[] args = OS.GetCmdlineArgs();
		_checkPhysics = Array.IndexOf(args, "--check-physics") >= 0;
		_checkGameplay = Array.IndexOf(args, "--check-gameplay") >= 0;

		int idx = Array.IndexOf(args, "--target-score");
		if (idx >= 0 && idx + 1 < args.Length && int.TryParse(args[idx + 1], out int target))
		{
			_targetScore = target;
		}
		idx = Array.IndexOf(args, "--time-limit");
		if (idx >= 0 && idx + 1 < args.Length && float.TryParse(args[idx + 1], out float limit))
		{
			_timeLimit = limit;
		}

		RegisterInput();

		_arena = new Arena();
		AddChild(_arena);

		SpawnMarbles(MarbleCount);
		SpawnFellhounds();

		// No lunging until the round actually starts (menu / game-over screens).
		foreach (Fellhound fellhound in _fellhounds)
		{
			fellhound.AiEnabled = false;
		}

		_hud = new Hud();
		AddChild(_hud);
		_hud.Setup(_fellhounds);
		_hud.Update(_timeLimit);

		_menuOverlay = new Overlay();
		AddChild(_menuOverlay);
		_menuOverlay.Setup(
			"HUNGRY HUNGRY FELLHOUNDS",
			$"Press SPACE or tap to start\nFirst to {_targetScore} marbles wins ({Mathf.CeilToInt(_timeLimit)}s)");

		_gameOverOverlay = new Overlay();
		AddChild(_gameOverOverlay);
		_gameOverOverlay.HideOverlay();

		_timeRemaining = _timeLimit;

		if (_checkPhysics)
		{
			// Freeze the AI: pure physics settling, nothing eats.
			foreach (Fellhound fellhound in _fellhounds)
			{
				fellhound.IsHuman = true;
			}
			GD.Print("PHYSICS CHECK: started (180 frames)");
		}

		if (_checkGameplay)
		{
			// Auto-play mode: every fellhound is AI, menu skipped.
			foreach (Fellhound fellhound in _fellhounds)
			{
				fellhound.IsHuman = false;
			}
			StartGame();
			GD.Print($"GAMEPLAY CHECK: started (900 frames, all-AI autoplay, target {_targetScore})");
		}
		else if (!_checkPhysics)
		{
			_menuOverlay.ShowOverlay();
		}
	}

	private void RegisterInput()
	{
		if (InputMap.HasAction("chomp_p1"))
		{
			return;
		}

		InputMap.AddAction("chomp_p1");
		InputMap.ActionAddEvent("chomp_p1", new InputEventKey { PhysicalKeycode = Key.Space });
		// Touch pads (Phase 3) will bind to the same action via TouchScreenButton.Action.
	}

	private void SpawnMarbles(int count)
	{
		// Inner spawn rect: stays clear of the walls (Grow(-70) > wall thickness + marble radius).
		var spawnRect = _arena.Bounds.Grow(-70f);

		for (int i = 0; i < count; i++)
		{
			Vector2 pos = sampleSpawnPoint(spawnRect, i);
			_spawnPositions.Add(pos);

			var marble = new Marble { Position = pos };
			_arena.AddChild(marble);
			_marbles.Add(marble);

			// Random kick so the pile settles naturally.
			float angle = GD.Randf() * Mathf.Tau;
			float kick = (float)GD.RandRange(140.0, 380.0);
			marble.ApplyCentralImpulse(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * kick);
		}
	}

	private Vector2 sampleSpawnPoint(Rect2 area, int attemptIndex)
	{
		for (int attempt = 0; attempt < 60; attempt++)
		{
			Vector2 candidate = new Vector2(
				(float)GD.RandRange(area.Position.X, area.End.X),
				(float)GD.RandRange(area.Position.Y, area.End.Y));

			bool overlaps = false;
			foreach (Vector2 other in _spawnPositions)
			{
				if (candidate.DistanceTo(other) < MinSpawnDistance)
				{
					overlaps = true;
					break;
				}
			}

			if (!overlaps)
			{
				return candidate;
			}
		}

		// Deterministic fallback grid point (keeps the check stable even if sampling struggles).
		int index = attemptIndex % 6;
		int row = attemptIndex / 6;
		return area.Position + new Vector2(90f + index * 130f, 60f + row * 70f);
	}

	private void SpawnFellhounds()
	{
		foreach (var player in Players)
		{
			var fellhound = new Fellhound();
			fellhound.Setup(
				player.index,
				player.name,
				new Color(player.color),
				player.pos,
				player.forward,
				player.human);
			AddChild(fellhound);
			_fellhounds.Add(fellhound);
		}
	}

	private void StartGame()
	{
		ResetGame();
		_state = GameState.Playing;
		foreach (Fellhound fellhound in _fellhounds)
		{
			fellhound.AiEnabled = !fellhound.IsHuman;
		}
		_menuOverlay.HideOverlay();
		_gameOverOverlay.HideOverlay();
		_hud.Update(_timeRemaining);
	}

	private void ResetGame()
	{
		foreach (Fellhound fellhound in _fellhounds)
		{
			fellhound.ResetForNewGame();
		}

		foreach (Marble marble in _marbles)
		{
			if (GodotObject.IsInstanceValid(marble))
			{
				marble.Free();
			}
		}
		_marbles.Clear();
		_spawnPositions.Clear();

		SpawnMarbles(MarbleCount);

		_timeRemaining = _timeLimit;
	}

	private void EndGame(string message)
	{
		_state = GameState.GameOver;
		foreach (Fellhound fellhound in _fellhounds)
		{
			fellhound.AiEnabled = false;
		}
		_gameOverOverlay.Setup("GAME OVER", $"{message}\nPress SPACE or tap to play again");
		_gameOverOverlay.ShowOverlay();
		GD.Print("GAME OVER: " + message);
	}

	private void CheckWinCondition()
	{
		foreach (Fellhound fellhound in _fellhounds)
		{
			if (fellhound.Score >= _targetScore)
			{
				EndGame($"{fellhound.PlayerName} wins with {fellhound.Score} marbles!");
				return;
			}
		}

		if (_timeRemaining <= 0f)
		{
			Fellhound best = _fellhounds[0];
			foreach (Fellhound fellhound in _fellhounds)
			{
				if (fellhound.Score > best.Score)
				{
					best = fellhound;
				}
			}

			int leaders = _fellhounds.Count(f => f.Score == best.Score);
			EndGame(leaders > 1
				? $"Time! It's a tie at {best.Score} marbles."
				: $"Time! {best.PlayerName} wins with {best.Score} marbles.");
		}
	}

	public override void _Process(double delta)
	{
		_frames++;

		if (_checkGameplay)
		{
			if (_state == GameState.Playing)
			{
				_timeRemaining -= (float)delta;
				_hud.Update(_timeRemaining);
				CheckWinCondition();
			}

			if (_frames >= 900)
			{
				RunGameplayCheck();
				GetTree().Quit(0);
			}
			return;
		}

		if (_checkPhysics)
		{
			if (_frames >= 180)
			{
				RunPhysicsCheck();
				GetTree().Quit(0);
			}
			return;
		}

		bool confirmed = Input.IsActionJustPressed("chomp_p1");

		switch (_state)
		{
			case GameState.Menu:
				if (confirmed)
				{
					StartGame();
				}
				break;

			case GameState.Playing:
				_timeRemaining -= (float)delta;
				_hud.Update(_timeRemaining);
				if (confirmed)
				{
					_fellhounds[0].TryChomp();
				}
				CheckWinCondition();
				break;

			case GameState.GameOver:
				if (confirmed)
				{
					StartGame();
				}
				break;
		}
	}

	/// Touch support: tap anywhere to start/restart, or to chomp while playing.
	/// (Per-player touch pads arrive in Phase 3.)
	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventScreenTouch touch || !touch.Pressed)
		{
			return;
		}

		switch (_state)
		{
			case GameState.Menu:
				StartGame();
				break;
			case GameState.Playing:
				_fellhounds[0].TryChomp();
				break;
			case GameState.GameOver:
				StartGame();
				break;
		}

		GetViewport().SetInputAsHandled();
	}

	private void RunPhysicsCheck()
	{
		var errors = new List<string>();
		int movedCount = 0;

		foreach (var marble in _marbles)
		{
			Vector2 pos = marble.GlobalPosition;
			Vector2 spawn = _spawnPositions[_marbles.IndexOf(marble)];

			if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
			{
				errors.Add("marble position is NaN");
				continue;
			}

			// Small tolerance: transient solver penetration (< 2 px into the
			// wall) during pile-ups is not an escape; tunnelling would put the
			// marble far outside the wall thickness.
			if (!_arena.Bounds.Grow(2f).HasPoint(pos))
			{
				errors.Add($"marble escaped arena at {pos}");
			}

			if (pos.DistanceTo(spawn) > 5f)
			{
				movedCount++;
			}
		}

		bool passed = errors.Count == 0 && movedCount >= MarbleCount / 2;

		foreach (string error in errors)
		{
			GD.PrintErr("PHYSICS CHECK FAIL: " + error);
		}

		GD.Print($"PHYSICS CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(marbles={_marbles.Count}, moved={movedCount}/{MarbleCount}, errors={errors.Count})");

		if (!passed)
		{
			GetTree().Quit(1);
		}
	}

	private void RunGameplayCheck()
	{
		int totalScore = 0;
		var parts = new List<string>();

		foreach (Fellhound fellhound in _fellhounds)
		{
			totalScore += fellhound.Score;
			parts.Add($"{fellhound.PlayerName}={fellhound.Score}");
		}

		bool passed = totalScore >= 6;

		GD.Print($"GAMEPLAY CHECK: {(passed ? "PASS" : "FAIL")} " +
			$"(scores: {string.Join(", ", parts)}, total={totalScore}, " +
			$"marbles left={_marbles.Count(m => !m.Claimed && !m.IsQueuedForDeletion())})");

		if (!passed)
		{
			GetTree().Quit(1);
		}
	}
}