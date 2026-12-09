using Godot;
using System;
using System.Collections.Generic;

public enum FellhoundState
{
	Idle,
	Extending,
	Retracting,
}

/// One fellhound: sits at an arena edge, lunges its head toward the middle,
/// grabs marbles with its mouth and hauls them back for score.
public partial class Fellhound : Node2D
{
	public const float ReachDistance = 300f;
	public const float MouthRadius = 28f;

	private const float MouthOffset = 20f; // mouth tip sits this far past the head centre
	private const float ExtendDuration = 0.22f;
	private const float RetractDuration = 0.30f;
	private const float CooldownDuration = 0.45f;
	private const int MaxGrabPerChomp = 3;

	public int PlayerIndex { get; private set; }
	public string PlayerName { get; private set; } = "";
	public Color PlayerColor { get; private set; } = Colors.White;
	public bool IsHuman { get; set; }

	/// AI only lunges while this is true (off on the menu / game-over screens).
	public bool AiEnabled { get; set; } = true;

	public int Score { get; private set; }

	private Vector2 _forward = Vector2.Right; // unit vector toward the arena centre
	private Node2D _head = null!;
	private FellhoundState _state = FellhoundState.Idle;
	private float _stateTime;
	private float _cooldown;
	private float _extension; // 0 = head at rest, 1 = fully extended
	private float _aiThink;
	private readonly List<Marble> _grabbed = new();

	public void Setup(int playerIndex, string playerName, Color color, Vector2 position, Vector2 forward, bool isHuman)
	{
		PlayerIndex = playerIndex;
		PlayerName = playerName;
		PlayerColor = color;
		Position = position;
		_forward = forward.Normalized();
		IsHuman = isHuman;
		BuildVisuals();
	}

	private void BuildVisuals()
	{
		// Placeholder visuals: body blob + sliding head. Polished sprites/shaders come later.
		AddChild(new Polygon2D
		{
			Color = PlayerColor.Darkened(0.25f),
			Polygon = CirclePoints(44f, 20),
		});

		_head = new Node2D { Name = "Head" };
		AddChild(_head);
		_head.AddChild(new Polygon2D
		{
			Color = PlayerColor,
			Polygon = CirclePoints(26f, 18),
		});
		// Mouth marker at the head tip.
		_head.AddChild(new Polygon2D
		{
			Color = new Color(0.1f, 0.05f, 0.05f),
			Polygon = CirclePoints(10f, 12, new Vector2(MouthOffset, 0)),
		});
	}

	public void TryChomp()
	{
		if (_state != FellhoundState.Idle || _cooldown > 0f)
		{
			return;
		}
		_state = FellhoundState.Extending;
		_stateTime = 0f;
	}

	/// Clears score/grabbed state for a new round (fellhounds themselves persist).
	public void ResetForNewGame()
	{
		foreach (Marble marble in _grabbed)
		{
			if (GodotObject.IsInstanceValid(marble))
			{
				marble.Free();
			}
		}
		_grabbed.Clear();
		Score = 0;
		_state = FellhoundState.Idle;
		_stateTime = 0f;
		_cooldown = 0f;
		_extension = 0f;
		_aiThink = 0f;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		if (_cooldown > 0f)
		{
			_cooldown -= dt;
		}

		switch (_state)
		{
			case FellhoundState.Idle:
				_extension = 0f;
				if (!IsHuman && AiEnabled)
				{
					RunAi(dt);
				}
				break;

			case FellhoundState.Extending:
				_stateTime += dt;
				_extension = EaseOutQuad(Mathf.Clamp(_stateTime / ExtendDuration, 0f, 1f));
				SweepGrab();
				if (_stateTime >= ExtendDuration)
				{
					_state = FellhoundState.Retracting;
					_stateTime = 0f;
				}
				break;

			case FellhoundState.Retracting:
				_stateTime += dt;
				_extension = 1f - EaseInQuad(Mathf.Clamp(_stateTime / RetractDuration, 0f, 1f));
				MoveGrabbedMarbles();
				if (_stateTime >= RetractDuration)
				{
					ScoreGrabbedMarbles();
					_state = FellhoundState.Idle;
					_cooldown = CooldownDuration;
					_extension = 0f;
				}
				break;
		}

		_head.Position = _forward * (_extension * ReachDistance);
	}

	private void RunAi(float dt)
	{
		_aiThink -= dt;
		if (_aiThink > 0f || _cooldown > 0f)
		{
			return;
		}

		_aiThink = (float)GD.RandRange(0.08, 0.30); // re-evaluate at a human-ish cadence

		if (AnyMarbleInRange())
		{
			TryChomp();
		}
	}

	private bool AnyMarbleInRange()
	{
		// The lunge sweeps a corridor from the body out to the fully-extended mouth.
		float maxDistance = ReachDistance + MouthOffset + MouthRadius + Marble.Radius;
		foreach (Marble marble in FreeMarbles())
		{
			if (Position.DistanceTo(marble.Position) <= maxDistance)
			{
				return true;
			}
		}
		return false;
	}

	/// Called every frame while extending: the mouth scoops up every unclaimed
	/// marble it passes over (sweep grab, no tunneling at 60 fps).
	private void SweepGrab()
	{
		if (_grabbed.Count >= MaxGrabPerChomp)
		{
			return;
		}

		Vector2 mouth = MouthCenter();

		foreach (Marble marble in FreeMarbles())
		{
			if (_grabbed.Count >= MaxGrabPerChomp)
			{
				break;
			}

			if (mouth.DistanceTo(marble.Position) <= MouthRadius + Marble.Radius)
			{
				marble.Claimed = true;
				marble.Freeze = true;
				_grabbed.Add(marble);
			}
		}
	}

	private void MoveGrabbedMarbles()
	{
		Vector2 mouth = MouthCenter();
		foreach (Marble marble in _grabbed)
		{
			marble.Position = mouth;
		}
	}

	private void ScoreGrabbedMarbles()
	{
		if (_grabbed.Count == 0)
		{
			return;
		}

		Score += _grabbed.Count;
		foreach (Marble marble in _grabbed)
		{
			marble.QueueFree();
		}
		_grabbed.Clear();
		GD.Print($"[fellhound {PlayerIndex}] score now {Score}");
	}

	private Vector2 MouthCenter()
	{
		return Position + _forward * (_extension * ReachDistance + MouthOffset);
	}

	private IEnumerable<Marble> FreeMarbles()
	{
		foreach (Node node in GetTree().GetNodesInGroup("marbles"))
		{
			if (node is Marble marble && !marble.Claimed)
			{
				yield return marble;
			}
		}
	}

	private static Vector2[] CirclePoints(float radius, int segments, Vector2 offset = new Vector2())
	{
		var points = new Vector2[segments];
		for (int i = 0; i < segments; i++)
		{
			float angle = Mathf.Tau * i / segments;
			points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius + offset;
		}
		return points;
	}

	private static float EaseOutQuad(float t) => t * (2f - t);

	private static float EaseInQuad(float t) => t * t;
}