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
	// Frame-burst analysis of the reference video (0.3 s intervals): the hound
	// covers a constant displacement per interval (~250-300 game units/s) with
	// straight segments and per-frame re-aim at the carrier — a WC3 unit running
	// its move order at constant speed. No acceleration curve, no hound-side
	// dash (the video's KAMEHAMEHA beam/burst is a PLAYER skill, score pops on
	// impact). The elastic squash & stretch carries the feel; the ramp is the
	// documented per-round speed rise.

	/// The current carrier (the stone's holder). Set by Main on pass/bite/round start.
	public Player? Target { get; set; }

	/// The felstone itself: the hound is drawn to the BALL (its dark energy),
	/// so the aim point follows the stone — held position, or mid-flight lerp —
	/// not the holder's body. Set by Main once at startup.
	public FelStone? Stone { get; set; }

	/// Pursuit mode for this round (Main sets it; Mix resolves per round).
	public HoundMode Mode { get; set; } = HoundMode.Seek;

	/// Simulation freeze during menu / round intro.
	public bool SimEnabled { get; set; }

	public float BaseRoundSpeed { get; private set; }

	// Loop-around (reference video): while closing in, the hound biases its aim
	// tangentially so it SWINGS AROUND the carrier instead of trailing it in a
	// straight line; the bias fades inside bite range so it still converges.
	private const float LoopRadius = 140f;
	private const float BiteRange = 55f;
	private const float LoopLead = 60f;
	private const float VisualTurnRate = 3f; // rad/s: organic body rotation
	private float _orbitSign = 1f;
	private float _visualAngle;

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
		// Alternate the orbit direction per round so loops read naturally.
		_orbitSign = (float)GD.RandRange(0.0, 1.0) < 0.5 ? -1f : 1f;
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
		float dt = (float)delta;
		bool chasing = Target != null && !Target.Eliminated && GodotObject.IsInstanceValid(Target);

		if (chasing)
		{
			// Video-faithful run: constant speed at FULL velocity, re-aimed every
			// tick at the current aim point (WC3 unit semantics: the unit runs its
			// move order at move-speed; heading tracks the carrier frame to frame).
			// No velocity lag, no acceleration curve — the elastic visual and the
			// per-round ramp carry the feel.
			Vector2 aim = AimPoint(Target) - GlobalPosition;
			Vector2 ball = Stone != null ? Stone.GlobalPosition : Target.GlobalPosition;
			float dist = GlobalPosition.DistanceTo(ball);
			if (dist < LoopRadius)
			{
				// Tangential swing-around, faded out inside bite range.
				Vector2 to = ball - GlobalPosition;
				Vector2 tangent = new Vector2(-to.Y, to.X).Normalized();
				float fade = Mathf.Clamp((dist - BiteRange) / (LoopRadius - BiteRange), 0f, 1f);
				aim += tangent * (_orbitSign * LoopLead * fade);
			}
			Velocity = aim.LengthSquared() > 1f ? aim.Normalized() * CurrentSpeed() : Vector2.Zero;
		}
		else
		{
			Velocity = Vector2.Zero;
		}
		MoveAndSlide();
		UpdateElasticBody(dt);
	}

	/// Where this mode aims: straight at the carrier (Seek), ahead of where it
	/// is running (Intercept), or past it toward the walls (CutOff herding).
	private Vector2 AimPoint(Player target)
	{
		// Chase the BALL, not the holder: the stone's position is the attractor
		// (held = holder position, flying = the lerp toward the receiver), which
		// lets the hound intercept passes mid-flight like the WC3 map describes.
		Vector2 ball = Stone != null ? Stone.GlobalPosition : target.GlobalPosition;

		switch (Mode)
		{
			case HoundMode.Intercept:
			{
				// Short lead: the video's hound cuts corners committed, it does
				// not loiter ahead of a running carrier (long leads = lazy arcs).
				float dist = GlobalPosition.DistanceTo(ball);
				float lead = Mathf.Clamp(dist / Mathf.Max(1f, CurrentSpeed()), 0f, 0.25f);
				return ball + target.Velocity * lead;
			}
			case HoundMode.CutOff:
			{
				// Mild wall-side bias: steer the chase toward walls without the
				// wide arc a big bias produces.
				Vector2 away = Vector2.Right;
				if (GetParent() is Arena arena)
				{
					away = (ball - arena.Bounds.GetCenter()).Normalized();
				}
				return ball + away * 45f + target.Velocity * 0.1f;
			}
			default:
				return ball;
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
			// Organic sprite rotation: rate-limited toward the velocity heading.
			// The movement re-aims instantly (video-faithful tracking); the BODY
			// turns like a creature instead of snapping every tick.
			float diff = Mathf.Wrap(Velocity.Angle() - _visualAngle, -Mathf.Pi, Mathf.Pi);
			_visualAngle += Mathf.Clamp(diff, -VisualTurnRate * dt, VisualTurnRate * dt);
			_visualRoot.Rotation = _visualAngle;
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
