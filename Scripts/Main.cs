using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// Game root: owns the arena, marbles, fellhounds, and the headless self-checks.
public partial class Main : Node2D
{
	private const int MarbleCount = 24;
	private const float MinSpawnDistance = 34f; // 2 * radius + slack

	// Player table: index, name, colour, body position, forward (toward centre), human?
	private static readonly (int index, string name, string color, Vector2 pos, Vector2 forward, bool human)[] Players =
	{
		(0, "You", "#e74c3c", new Vector2(640, 655), new Vector2(0, -1), true),   // bottom
		(1, "Fellhound 2", "#3498db", new Vector2(640, 65), new Vector2(0, 1), false),  // top
		(2, "Fellhound 3", "#2ecc71", new Vector2(95, 360), new Vector2(1, 0), false),   // left
		(3, "Fellhound 4", "#f1c40f", new Vector2(1185, 360), new Vector2(-1, 0), false), // right
	};

	private Arena _arena = null!;
	private readonly List<Marble> _marbles = new();
	private readonly List<Fellhound> _fellhounds = new();
	private readonly List<Vector2> _spawnPositions = new();

	private bool _checkPhysics;
	private bool _checkGameplay;
	private int _frames;

	public override void _Ready()
	{
		string[] args = OS.GetCmdlineArgs();
		_checkPhysics = Array.IndexOf(args, "--check-physics") >= 0;
		_checkGameplay = Array.IndexOf(args, "--check-gameplay") >= 0;

		RegisterInput();

		_arena = new Arena();
		AddChild(_arena);

		SpawnMarbles(MarbleCount);
		SpawnFellhounds();

		if (_checkPhysics)
		{
			GD.Print("PHYSICS CHECK: started (180 frames)");
		}
		if (_checkGameplay)
		{
			// Auto-play mode: every fellhound is AI so the game plays itself headless.
			foreach (Fellhound fellhound in _fellhounds)
			{
				fellhound.IsHuman = false;
			}
			GD.Print("GAMEPLAY CHECK: started (900 frames, all-AI autoplay)");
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
		// Inner spawn rect: everything spawned here is reachable by at least one fellhound.
		var spawnRect = _arena.Bounds.Grow(-260f);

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

	public override void _Process(double delta)
	{
		_frames++;

		if (_checkGameplay)
		{
			if (_frames >= 900)
			{
				RunGameplayCheck();
				GetTree().Quit(0);
			}
			return;
		}

		if (!_checkPhysics)
		{
			return;
		}

		if (_frames >= 180)
		{
			RunPhysicsCheck();
			GetTree().Quit(0);
		}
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

			if (!_arena.Bounds.HasPoint(pos))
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
			$"(scores: {string.Join(", ", parts)}, total={totalScore}, marbles left={_marbles.Count(m => !m.Claimed && !m.IsQueuedForDeletion())})");

		if (!passed)
		{
			GetTree().Quit(1);
		}
	}
}