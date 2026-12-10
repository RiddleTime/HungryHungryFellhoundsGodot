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
	/// Collision layer bit: the hound. Its mask is the OUTER walls ONLY (see
	/// _Ready) — it runs through players and the inner walls, roaming the
	/// hound-only band beyond the arena.
	public const uint HoundLayer = 4;
	// Faster than a runner (Player.BaseSpeed = 275): the hound IS the threat —
	// you cannot outrun it forever, you must pass the stone. Easy difficulty
	// scales it back down (AiProfile.HoundSpeedMult).
	public const float BaseSpeed = 290f;
	private const float InRoundRampPerSecond = 3.5f; // "speed rises steadily as the round goes on"
	private const float PerRoundGain = 22f;          // level progression between rounds
	// Frame-burst analysis of the reference video (0.3 s intervals): the hound
	// covers a constant displacement per interval (~250-300 game units/s) with
	// straight segments — a WC3 unit running its move order at constant speed. No
	// acceleration curve, no hound-side dash (the video's KAMEHAMEHA beam/burst
	// is a PLAYER skill, score pops on impact). The elastic squash & stretch
	// carries the feel; the ramp is the documented per-round speed rise.
	//
	// Move mechanic (user): the hound runs WHERE ITS BODY POINTS. It keeps a
	// heading that turns toward the aim at a rate limit (TurnRate), and velocity
	// always points along that heading — so changing direction is a carve/arc,
	// never an instant strafe, and the body never slides sideways. The DRAWN
	// hound is decoupled from that movement (user): the whole visual ALWAYS
	// rotates toward the ball, wherever the body happens to be heading.

	/// The current carrier (the stone's holder). Set by Main on pass/bite/round start.
	public Player? Target { get; set; }

	/// The felstone itself: the hound is drawn to the BALL (its dark energy),
	/// so the aim point follows the stone — held position, or mid-flight lerp —
	/// not the holder's body. Set by Main once at startup.
	public FelStone? Stone { get; set; }

	/// Pursuit mode label for this round (Main sets it; Mix resolves per round).
	/// The hound now ALWAYS locks onto the ball (see _PhysicsProcess), so this is
	/// a HUD/CLI label only — the old per-mode aim offsets were removed to keep
	/// the nose on the stone.
	public HoundMode Mode { get; set; } = HoundMode.Seek;

	/// Simulation freeze during menu / round intro.
	public bool SimEnabled { get; set; }

	public float BaseRoundSpeed { get; private set; }

	// rad/s floor: how fast the hound may change heading. Movement follows the
	// heading (the hound runs where its body points), so changing direction is
	// an ARC — a carve — never an instant strafe. This is the hound's actual
	// move mechanic. Lowered per user ("drifts more", then "decrease the
	// rotate rate to make kiting possible"): wide, lazy arcs — the hound
	// slides through turns instead of carving them tightly, and circling
	// contestants can orbit it.
	private const float MinTurnRate = 1.25f;
	// The turn rate SCALES with speed (stall fix, user-reported): with a fixed
	// rate, late-round speeds (500+) gave the hound a turn radius (speed/rate)
	// BIGGER than the arena — it drifted past the carrier forever, never got
	// "quite close", and carriers held the stone until timeout (worst with 2
	// players, where the whole match is endgame). Capping the radius at
	// MaxTurnRadius keeps the drift but lets the hound still converge — the
	// cap stays under the arena's inscribed radius (280), so kiting is hard
	// for the hound to break, not impossible.
	private const float MaxTurnRadius = 250f;
	// Kite offset (user): the heading target sits a few degrees OFF the ball
	// direction — the hound never fully rotates onto the nose angle, so its
	// approach always cuts slightly to one side and circling contestants can
	// kite it. (The gaze still points straight at the ball.)
	private const float KiteOffsetDegrees = 10f;
	private float _heading;
	private bool _hasHeading;
	// The position before this tick's move — Bites() sweeps this segment so
	// 50x-speed hounds can't tunnel past the carrier between frames.
	private Vector2 _prevPosition;
	// Pass-recovery acceleration (user): after the sling snap the hound does
	// NOT jump to full speed — it accelerates from an initial speed up to
	// CurrentSpeed(). The charge built during the hold sets that initial
	// speed: higher charge = higher initial speed = a quicker redirect.
	private const float SnapAcceleration = 500f;   // px/s² ramp back to full speed
	private const float SnapStartMinFrac = 0.45f;  // no charge: 45% of full speed
	private const float SnapStartMaxFrac = 0.9f;   // max charge: 90% of full speed
	private float _currentSpeed;

	// KAMEHAME-HAAA charge (user): while the stone is HELD, the hound winds
	// up — after a calm of >=1s (ChargeDelay) the charge climbs (the live
	// multiplier counter floats above the hound). The charge is POTENTIAL
	// energy: it does NOT speed the hound up while the carrier kites — the
	// moment the stone leaves a hand, the accumulated charge is released as
	// a speed boost toward the new target until the next catch. Reset on
	// every catch (Main) and at round start.
	private const float ChargeDelay = 1.2f; // seconds of calm before charging starts
	private const float ChargeRate = 1.2f;  // multiplier gained per second of holding
	// The cap: 50x was "indeed ridiculous" (user) — toned down to a dramatic
	// but sane x10 lunge. At boost speeds the hound crosses the arena in a
	// couple of ticks, so Bites() is swept (segment-based): a point check
	// would tunnel past the carrier between frames.
	private const float MaxChargeBonus = 9f; // the boost caps at x10.00
	private float _chargeDelay;
	private float _chargeBonus;
	private bool _boostActive; // the released boost: pass -> next catch
	private bool _blastFired; // the "HAAA" blast fires once per charge cycle
	private Label _chargeLabel = null!;

	/// The KAMEHAME-HAAA charge multiplier (1.0 = no charge yet). While the
	/// stone is held this is potential; it becomes speed at the pass.
	public float ChargeMultiplier => 1f + _chargeBonus;

	private float _roundTime;
	private Node2D _visualRoot = null!;
	private Polygon2D _body = null!;
	// The visual's rotation: ALWAYS toward the ball (user: the hound visually
	// looks at the ball), independent of the movement heading.
	private float _lookAngle;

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
		// Layers (user ideas): the hound runs THROUGH players and THROUGH the
		// inner arena walls — its mask is the OUTER walls ONLY, the limit of
		// the hound-only band beyond the arena (Arena.HoundBand). Its bite is
		// distance-based (Bites), so passing through contestants changes
		// nothing about the threat; bodies just never block it.
		CollisionLayer = HoundLayer;
		CollisionMask = Arena.OuterWallLayer;
		BuildVisuals();
		BuildChargeLabel();
	}

	private void BuildChargeLabel()
	{
		// KAMEHAME-HAAA live multiplier counter (user): centered above the
		// hound, upright (the hound node itself never rotates — only its
		// visual root does), hidden until the charge starts.
		_chargeLabel = new Label
		{
			Name = "ChargeLabel",
			Visible = false,
			Size = new Vector2(260f, 0f),
			Position = new Vector2(-130f, -Radius - 46f),
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_chargeLabel.AddThemeFontSizeOverride("font_size", 22);
		_chargeLabel.AddThemeColorOverride("font_color", Colors.White);
		_chargeLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.75f));
		AddChild(_chargeLabel);
	}

	public void ResetForRound(int roundIndex, float difficultySpeedMult)
	{
		_roundTime = 0f;
		BaseRoundSpeed = (BaseSpeed + Mathf.Max(0, roundIndex - 1) * PerRoundGain) * difficultySpeedMult;
		// Face the ball on the first active tick instead of arcing in from a
		// stale heading.
		_hasHeading = false;
		ResetCharge();
	}

	/// Reset the KAMEHAME-HAAA charge: a fresh calm before the next charge
	/// (Main calls this on every catch; ResetForRound calls it per round).
	public void ResetCharge()
	{
		_chargeDelay = ChargeDelay;
		_chargeBonus = 0f;
		_blastFired = false;
		_boostActive = false; // the catch ends the boost
		// KAMEHAME-HAAA audio: the hum + chant stop with the charge.
		Sfx.Instance?.ChargeFeedback(false, 0f, GlobalPosition);
		// The speed snaps to the (now uncharged) target — the recovery ramp
		// only applies to the sling redirect, and snapping here keeps the
		// speed within the cap the checks assert.
		_currentSpeed = CurrentSpeed();
	}

	/// Current chase speed: base for this round + the in-round ramp, times
	/// the KAMEHAME-HAAA boost ONLY while it is released (after a pass,
	/// until the next catch). While the stone is held the charge is
	/// potential and the hound runs at base speed — kiting must work (user).
	public float CurrentSpeed() =>
		(BaseRoundSpeed + _roundTime * InRoundRampPerSecond) * (_boostActive ? ChargeMultiplier : 1f);

	/// True when this hound is biting the given contestant right now.
	/// SWEPT (user: 50x KAMEHAME-HAAA): at those speeds the hound crosses the
	/// bite window between frames, so the check tests the carrier against the
	/// hound's whole movement segment (previous -> current position), not
	/// just its final point.
	public bool Bites(Player contestant)
	{
		if (Target != contestant || contestant.Eliminated ||
			!GodotObject.IsInstanceValid(contestant))
		{
			return false;
		}
		Vector2 a = _prevPosition;
		Vector2 ab = GlobalPosition - a;
		float t = ab.LengthSquared() > 0.0001f
			? Mathf.Clamp((contestant.GlobalPosition - a).Dot(ab) / ab.LengthSquared(), 0f, 1f)
			: 0f;
		Vector2 closest = a + ab * t;
		return contestant.GlobalPosition.DistanceTo(closest) <= Radius + Player.Radius;
	}

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	public void OnBite()
	{
		_stretchVel -= 7f;
	}

	/// The sling redirect (user): the moment the stone leaves a hand, the
	/// hound SNAPS its heading straight at its new target — an instant
	/// direction change (no carve) — and runs at it. The rate-limited drift
	/// resumes from the snapped heading on the following ticks. It does NOT
	/// jump to full speed: it starts at a charge-scaled initial speed and
	/// accelerates from there (see SnapAcceleration) — the higher the charge
	/// built during the hold, the quicker the hound gets moving after the
	/// pass.
	public void SnapHeadingAtTarget()
	{
		// The pass moment (user): the held charge is RELEASED as a speed
		// boost toward the new target, until the next catch resets it.
		_boostActive = true;
		Player? target = Target;
		Vector2 aim = target != null && GodotObject.IsInstanceValid(target) && !target.Eliminated
			? target.GlobalPosition
			: Stone != null ? Stone.GlobalPosition
			: GlobalPosition;
		Vector2 to = aim - GlobalPosition;
		if (to.LengthSquared() > 1f)
		{
			_heading = to.Angle();
			_hasHeading = true;
		}
		float startFrac = Mathf.Lerp(SnapStartMinFrac, SnapStartMaxFrac, _chargeBonus / MaxChargeBonus);
		_currentSpeed = CurrentSpeed() * startFrac;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		bool chasing = Target != null && !Target.Eliminated && GodotObject.IsInstanceValid(Target);

		// The hound ALWAYS VISUALLY looks at the BALL: the drawn body rotates
		// toward the stone's direction every tick (the carrier's body only as a
		// fallback), even while the sim is frozen — during round intros too. This
		// is gaze, not movement: the heading below is untouched.
		Vector2 ball = Stone != null ? Stone.GlobalPosition
			: chasing ? Target!.GlobalPosition // the bang keeps nullable analysis happy
			: GlobalPosition;
		Vector2 to = ball - GlobalPosition;
		if (to.LengthSquared() > 1f)
		{
			_lookAngle = to.Angle();
		}

		if (!SimEnabled)
		{
			Velocity = Vector2.Zero;
			_visualRoot.Rotation = _lookAngle;
			_chargeLabel.Visible = false;
			return;
		}

		_prevPosition = GlobalPosition; // the swept-bite segment start (Bites)
		_roundTime += dt;
		UpdateCharge(dt);

		if (chasing)
		{
			// Movement is UNCHANGED (user): the body keeps its carve — the
			// heading turns toward the ball at the TurnRate limit and the
			// velocity runs along the heading, so direction changes are
			// committed arcs, never strafes or snaps. Only the DRAWN rotation is
			// decoupled now: a carving hound still stares at the stone.
			if (to.LengthSquared() > 1f)
			{
				// A few degrees OFF the ball (user): the hound never fully
				// rotates onto the nose angle — its approach always cuts
				// slightly to one side, so circling contestants can kite it.
				float desired = to.Angle() + Mathf.DegToRad(KiteOffsetDegrees);
				if (!_hasHeading)
				{
					_heading = desired; // first tick of the round: face the ball
					_hasHeading = true;
				}
				else
				{
					// Turn rate scales with speed so the turn radius stays
					// capped (see MaxTurnRadius) — drift at low speeds,
					// convergence at high ones.
					float turnRate = Mathf.Max(MinTurnRate, CurrentSpeed() / MaxTurnRadius);
					float diff = Mathf.Wrap(desired - _heading, -Mathf.Pi, Mathf.Pi);
					_heading += Mathf.Clamp(diff, -turnRate * dt, turnRate * dt);
				}
			}
			// The speed magnitude ramps toward the target: after a pass-snap
			// it starts at the charge-scaled initial speed and ACCELERATES
			// (user) — MoveToward never overshoots the cap on the way up.
			_currentSpeed = Mathf.MoveToward(_currentSpeed, CurrentSpeed(), SnapAcceleration * dt);
			Velocity = new Vector2(Mathf.Cos(_heading), Mathf.Sin(_heading)) * _currentSpeed;
		}
		else
		{
			Velocity = Vector2.Zero;
			_currentSpeed = 0f;
		}
		MoveAndSlide();
		UpdateElasticBody(dt);
		UpdateChargeLabel();
	}

	/// KAMEHAME-HAAA wind-up: while the stone is HELD, wait out the calm
	/// (>=1s, user), then grow the charge — and with it the speed multiplier
	/// — up to the cap. In flight the charge holds its value; the next catch
	/// resets it (Main -> ResetCharge).
	private void UpdateCharge(float dt)
	{
		if (Stone == null || Stone.State != FelStoneState.Held)
		{
			return;
		}
		if (_chargeDelay > 0f)
		{
			_chargeDelay -= dt;
			if (_chargeDelay > 0f)
			{
				return; // still in the calm
			}
		}
		_chargeBonus = Mathf.Min(MaxChargeBonus, _chargeBonus + ChargeRate * dt);

		// KAMEHAME-HAAA audio (user): the hum + chant ride the charge; the
		// "HAAA" blast fires once when it peaks.
		float charge01 = _chargeBonus / MaxChargeBonus;
		Sfx.Instance?.ChargeFeedback(true, charge01, GlobalPosition);
		if (_chargeBonus >= MaxChargeBonus - 0.001f && !_blastFired)
		{
			_blastFired = true;
			Sfx.Instance?.KameBlast(GlobalPosition);
		}
	}

	/// The live multiplier counter (user): floats above the hound once the
	/// charge starts; shouts KAMEHAME-HAAA at the cap.
	private void UpdateChargeLabel()
	{
		if (_chargeBonus <= 0f)
		{
			_chargeLabel.Visible = false;
			return;
		}
		bool maxed = _chargeBonus >= MaxChargeBonus - 0.001f;
		_chargeLabel.Visible = true;
		_chargeLabel.Text = maxed
			? $"KAMEHAME-HAAA! x{ChargeMultiplier:0.00}"
			: $"x{ChargeMultiplier:0.00}";
		// Yellow -> angry red as the charge builds.
		_chargeLabel.Modulate = new Color(1f, 0.95f, 0.4f)
			.Lerp(new Color(1f, 0.25f, 0.15f), _chargeBonus / MaxChargeBonus);
	}

	/// Spring-driven squash & stretch along the heading: faster = more stretch,
	/// underdamped spring = elastic wobble/overshoot (the WC3 map's bouncy look).
	private void UpdateElasticBody(float dt)
	{
		float target = Mathf.Clamp(CurrentSpeed() / 640f, 0.08f, 0.5f);
		_stretchVel += ((target - _stretch) * StretchStiffness - _stretchVel * StretchDamping) * dt;
		_stretch += _stretchVel * dt;
		_stretch = Mathf.Clamp(_stretch, -0.35f, 0.7f);

		// The DRAWN hound always rotates toward the ball (user), wherever the
		// movement heading happens to point; the heading itself stays rate-limited
		// (TurnRate) in _PhysicsProcess, so the movement carves exactly as before.
		// The elastic squash rides along the visual's rotation.
		_visualRoot.Rotation = _lookAngle;
		_visualRoot.Scale = new Vector2(1f + _stretch, 1f - _stretch * 0.55f);
	}

	private void BuildVisuals()
	{
		// Placeholder visuals: dark hound blob + snout + eyes, all under one
		// root that gets the elastic scale + the always-ball-facing rotation
		// (see UpdateElasticBody). Sprites/shaders later.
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
