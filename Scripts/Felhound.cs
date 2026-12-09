using Godot;

/// How the felhound pursues its target. The WC3 map's basic behaviour is the
/// straight-line seek; the other modes are skill variants for later rounds and
/// difficulties (see Main.ResolveHoundMode).
public enum HoundMode
{
	/// Straight line at the carrier (the classic behaviour).
	Seek,
	/// Aim ahead of the carrier's velocity — a predictive chase.
	Intercept,
	/// Herd the carrier toward the walls: aim past them, away from the
	/// arena centre, squeezing their escape space.
	CutOff,
	/// Random per round, weighted by difficulty (the menu/CLI default).
	Mix,
}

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
	private const float TurnAccel = 1500f;           // px/s²: the hound arcs instead of snapping heading

	/// The current carrier (the stone's holder). Set by Main on pass/bite/round start.
	public Player? Target { get; set; }

	/// Pursuit mode for this round (Main sets it; Mix resolves per round).
	public HoundMode Mode { get; set; } = HoundMode.Seek;

	/// Simulation freeze during menu / round intro.
	public bool SimEnabled { get; set; }

	public float BaseRoundSpeed { get; private set; }

	private float _roundTime;
	private Node2D _visualRoot = null!;
	private Polygon2D _body = null!;

	// Elastic squash & stretch (visual only — physics stay rigid-body correct):
	// an underdamped spring makes the hound wobble/overshoot like jelly while
	// it runs, and a bite fires a squash impulse that rebounds.
	private const float StretchStiffness = 90f;
	private const float StretchDamping = 9f; // < 2*sqrt(k): underdamped on purpose
	private float _stretch;
	private float _stretchVel;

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

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	public void OnBite()
	{
		_stretchVel -= 7f;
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
			Vector2 to = AimPoint(Target) - GlobalPosition;
			// Acceleration-limited heading: the hound ARCS toward its aim with
			// momentum instead of snapping (physics-correct; the elastic wobble
			// reads on top of it). MoveToward also bounds |velocity| <= speed.
			Velocity = Velocity.MoveToward(
				to.LengthSquared() > 1f ? to.Normalized() * CurrentSpeed() : Vector2.Zero,
				TurnAccel * (float)delta);
		}
		else
		{
			Velocity = Vector2.Zero;
		}
		MoveAndSlide();
		UpdateElasticBody((float)delta);
	}

	/// Where this mode aims: straight at the carrier (Seek), ahead of where it
	/// is running (Intercept), or past it toward the walls (CutOff herding).
	private Vector2 AimPoint(Player target)
	{
		switch (Mode)
		{
			case HoundMode.Intercept:
			{
				// Lead the target by roughly the time it takes us to close in.
				float dist = GlobalPosition.DistanceTo(target.GlobalPosition);
				float lead = Mathf.Clamp(dist / Mathf.Max(1f, CurrentSpeed()), 0f, 0.6f);
				return target.GlobalPosition + target.Velocity * lead;
			}
			case HoundMode.CutOff:
			{
				// Aim past the carrier on the far side from the arena centre:
				// that steers the chase (and the carrier) toward the walls.
				Vector2 away = Vector2.Right;
				if (GetParent() is Arena arena)
				{
					away = (target.GlobalPosition - arena.Bounds.GetCenter()).Normalized();
				}
				return target.GlobalPosition + away * 90f + target.Velocity * 0.15f;
			}
			default:
				return target.GlobalPosition;
		}
	}

	/// Spring-driven squash & stretch along the heading: faster = more stretch,
	/// underdamped spring = elastic wobble/overshoot (the WC3 map's bouncy look).
	private void UpdateElasticBody(float dt)
	{
		float target = Mathf.Clamp(CurrentSpeed() / 640f, 0.08f, 0.5f);
		_stretchVel += ((target - _stretch) * StretchStiffness - _stretchVel * StretchDamping) * dt;
		_stretch += _stretchVel * dt;
		_stretch = Mathf.Clamp(_stretch, -0.35f, 0.7f);

		if (Velocity.LengthSquared() > 1f)
		{
			_visualRoot.Rotation = Velocity.Angle();
		}
		_visualRoot.Scale = new Vector2(1f + _stretch, 1f - _stretch * 0.55f);
	}

	private void BuildVisuals()
	{
		// Placeholder visuals: dark hound blob + snout + eyes, all under one
		// root that gets the elastic scale/rotation. Sprites/shaders later.
		_visualRoot = new Node2D { Name = "VisualRoot" };
		AddChild(_visualRoot);

		_body = new Polygon2D
		{
			Color = new Color(0.55f, 0.12f, 0.12f),
			Polygon = CirclePoints(Radius, 20),
		};
		_visualRoot.AddChild(_body);
		_visualRoot.AddChild(new Polygon2D
		{
			Color = new Color(0.4f, 0.08f, 0.08f),
			Polygon = CirclePoints(10f, 12, new Vector2(Radius - 6f, 0f)),
		});
		_visualRoot.AddChild(new Polygon2D
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Polygon = CirclePoints(4f, 8, new Vector2(Radius * 0.4f, -Radius * 0.4f)),
		});
		_visualRoot.AddChild(new Polygon2D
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
