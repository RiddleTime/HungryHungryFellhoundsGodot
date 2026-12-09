using Godot;
using System;
using System.Collections.Generic;

/// Game root: owns the arena, marbles, and the headless physics self-check.
public partial class Main : Node2D
{
	private const int MarbleCount = 24;
	private const float MinSpawnDistance = 34f; // 2 * radius + slack

	private Arena _arena = null!;
	private readonly List<Marble> _marbles = new();
	private readonly List<Vector2> _spawnPositions = new();

	private bool _checkPhysics;
	private int _frames;

	public override void _Ready()
	{
		_checkPhysics = Array.IndexOf(OS.GetCmdlineArgs(), "--check-physics") >= 0;

		_arena = new Arena();
		AddChild(_arena);

		SpawnMarbles(MarbleCount);

		if (_checkPhysics)
		{
			GD.Print("PHYSICS CHECK: started (180 frames)");
		}
	}

	private void SpawnMarbles(int count)
	{
		// Inner spawn rect, away from walls so nothing starts embedded.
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
		return area.Position + new Vector2(90f + index * 150f, 60f + row * 90f);
	}

	public override void _Process(double delta)
	{
		if (!_checkPhysics)
		{
			return;
		}

		_frames++;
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
}