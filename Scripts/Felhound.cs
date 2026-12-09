using Godot;

/// The felhound: drawn to the felstone's power — it chases whoever carries it.
/// Speed rises steadily during a round, and every new round starts faster
/// (the level pressure). Contact with the carrier = a bite (a life lost).
public partial class Felhound : CharacterBody2D
{
	public const float Radius = 26f;
	// Faster than a runner (Player.BaseSpeed = 275): the hound IS the threat —
	// you cannot outrun it forever, you must pass the stone. Easy difficulty
	// scales it back down (AiProfile.HoundSpeedMult).
	public const float BaseSpeed = 290f;
	private const float InRoundRampPerSecond = 3.5f; // "speed rises steadily as the round goes on"
	private const float PerRoundGain = 22f;          // level progression between rounds

	/// The current carrier (the stone's holder). Set by Main on pass/bite/round start.
	public Player? Target { get; set; }

	/// Simulation freeze during menu / round intro.
	public bool SimEnabled { get; set; }

	public float BaseRoundSpeed { get; private set; }

	private float _roundTime;
	private Polygon2D _body = null!;

	public override void _Ready()
	{
		// CharacterBody2D has no built-in shape: without this the hound would
		// run straight through the arena walls.
		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });
		BuildVisuals();
	}

	public void ResetForRound(int roundIndex, float difficultySpeedMult)
	{
		_roundTime = 0f;
		BaseRoundSpeed = (BaseSpeed + Mathf.Max(0, roundIndex - 1) * PerRoundGain) * difficultySpeedMult;
	}

	/// Current chase speed (base for this round + the in-round ramp).
	public float CurrentSpeed() => BaseRoundSpeed + _roundTime * InRoundRampPerSecond;

	/// True when this hound is biting the given contestant right now.
	public bool Bites(Player contestant)
	{
		return Target == contestant &&
			!contestant.Eliminated &&
			GlobalPosition.DistanceTo(contestant.GlobalPosition) <= Radius + Player.Radius;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SimEnabled)
		{
			Velocity = Vector2.Zero;
			return;
		}

		_roundTime += (float)delta;

		if (Target != null && !Target.Eliminated && GodotObject.IsInstanceValid(Target))
		{
			Vector2 to = Target.GlobalPosition - GlobalPosition;
			Velocity = to.LengthSquared() > 1f ? to.Normalized() * CurrentSpeed() : Vector2.Zero;
		}
		else
		{
			Velocity = Vector2.Zero;
		}
		MoveAndSlide();

		if (Velocity.LengthSquared() > 1f)
		{
			_body.Rotation = Velocity.Angle();
		}
	}

	private void BuildVisuals()
	{
		// Placeholder visuals: dark hound blob + snout + eyes. Sprites/shaders later.
		_body = new Polygon2D
		{
			Color = new Color(0.55f, 0.12f, 0.12f),
			Polygon = CirclePoints(Radius, 20),
		};
		AddChild(_body);
		AddChild(new Polygon2D
		{
			Color = new Color(0.4f, 0.08f, 0.08f),
			Polygon = CirclePoints(10f, 12, new Vector2(Radius - 6f, 0f)),
		});
		AddChild(new Polygon2D
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Polygon = CirclePoints(4f, 8, new Vector2(Radius * 0.4f, -Radius * 0.4f)),
		});
		AddChild(new Polygon2D
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Polygon = CirclePoints(4f, 8, new Vector2(Radius * 0.4f, Radius * 0.4f)),
		});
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
}
