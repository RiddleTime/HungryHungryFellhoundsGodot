using Godot;
using System;
using System.Collections.Generic;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The felhound: drawn to the felstone's power — it chases whoever carries it.
/// Speed rises steadily during a round, and every new round starts faster
/// (the level pressure). Contact with the carrier = a bite (a life lost).
public partial class Felhound : CharacterBody2D
{
	public const float Radius = 26f;
	// Hound speed constants live in Balance.cs (HoundSpeed = 310,
	// HoundInRoundRamp = 3.5/s, HoundPerRoundGain = 22) — pulled in via
	// `using static Balance`. The hound IS the threat (faster than
	// Balance.PlayerSpeed = 275): you cannot outrun it forever, you must
	// pass the stone. Easy difficulty scales it back down
	// (AiProfile.HoundSpeedMult). The --check-catch gate asserts a bite on
	// a holding/kiting carrier within the budget (anti-loop regression).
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

	/// Wired by Main from MatchConfig.Rng: the injected RNG for the reaction
	/// jitter roll — no GD.RandRange.
	public Random Rng { get; set; } = null!;

	/// The felstone itself: the hound is drawn to the BALL (its dark energy),
	/// so the aim point follows the stone — held position, or mid-flight lerp —
	/// not the holder's body. Set by Main once at startup.
	public FelStone? Stone { get; set; }

	/// Wired by Main: the procedural SFX node (charge hum / KAMEHAME blast).
	/// Instance wiring replaces the old static singleton — demo/check
	/// instances each own theirs. Null-safe: headless runs use the silent
	/// dummy driver.
	public Sfx? Sfx { get; set; }

	/// Pursuit mode label for this round (Main sets it; Mix resolves per round).
	/// The hound now ALWAYS locks onto the ball (see _PhysicsProcess), so this is
	/// a HUD/CLI label only — the old per-mode aim offsets were removed to keep
	/// the nose on the stone.
	public HoundMode Mode { get; set; } = HoundMode.Seek;

	/// Demo-only (user): when true the hound draws a dotted preview of the
	/// carve it is about to run (see UpdateArcPreview / _Draw). Main sets
	/// this only for the all-AI demo; gameplay and menus never touch it.
	public bool ShowArc { get; set; }

	/// Simulation freeze during menu / round intro.
	public bool SimEnabled { get; set; }

	public float BaseRoundSpeed { get; private set; }

	// Heading/turn constants live in Balance.cs (MinTurnRate = 1.25 rad/s,
	// MaxTurnRadius = 200 px, KiteOffsetDegrees = 10°) — the drifting/lazy
	// carve: the hound runs where its body points, turns at a rate floor, and
	// the radius cap lets it converge on kiters instead of orbiting them.
	// (Full tuning history in Balance.cs.)
	private float _heading;
	private bool _hasHeading;
	// The position before this tick's move — Bites() sweeps this segment so
	// 50x-speed hounds can't tunnel past the carrier between frames.
	private Vector2 _prevPosition;
	// Pass-recovery ramp constants live in Balance.cs (IceAccel = 300,
	// SnapAcceleration = 500, SnapStartMinFrac/SnapStartMaxFrac/
	// SnapStartUnleashedFrac) — the charge-scaled redirect ramp: "skate on
	// ice" when uncharged, quicker as the charge builds, and the pass-unleash
	// redirect ARRIVES FAST at 85% of the ×2.00 unleashed speed.
	private float _currentSpeed;

	// Hound reaction layer (user): on a pass the hound does NOT snap instantly
	// to the new target — it keeps running in its pre-pass heading for a short
	// reaction time (difficulty-scaled, like the bots' reaction cadence), then
	// commits (the existing snap + speed drop). Purely additive: the arc carve,
	// rotation, snap and speed ramp all stay; only the redirect timing is gated.
	// Set by Main from the difficulty profile (ReactionTime).
	public float HoundReactionTime { get; set; } = 0.22f; // default = Normal
	private bool _reactPending;   // a reaction delay is counting down to the snap
	private float _reactDelay;    // s left before the hound commits to the new target

	// KAMEHAME-HAAA charge constants live in Balance.cs (ChargeDelay = 1.2 s
	// of calm, ChargeRate = 0.25/s, MaxChargeBonus = ×1.15 hold cap,
	// UnleashBonus = ×2.00 pass-unleash peak, UnleashDuration = 1.5 s ramp
	// down). The burst decays on its own timer — a catch does NOT reset it —
	// and each new pass re-spikes it. Reset at round start. Bites() stays
	// swept (segment-based) regardless: exact at any speed, costs nothing.
	private float _chargeDelay;
	private float _chargeBonus;
	private float _unleashTimer;   // s of burst left; spikes on the pass, decays to 0
	private Label _chargeLabel = null!;

	/// The KAMEHAME-HAAA speed multiplier: the slight hold build (×1.15 cap)
	/// PLUS the decaying pass-unleash — spikes to ×2.00 on the pass and ramps
	/// down toward base over UnleashDuration.
	public float ChargeMultiplier => 1f + _chargeBonus + UnleashBonus * UnleashIntensity;

	/// The 0-1 burst intensity: 1 at the ×2.00 spike, ramping to 0 as it
	/// decays back toward base (drives the multiplier, label color, shout).
	private float UnleashIntensity => Mathf.Clamp(_unleashTimer / UnleashDuration, 0f, 1f);

	/// The 0-1 charge progress for the hum/chant/label/color: the dominant of
	/// the hold build and the (decaying) unleash.
	private float ChargeProgress => Mathf.Max(UnleashIntensity,
		Mathf.Clamp(_chargeBonus / MaxChargeBonus, 0f, 1f));

	private float _roundTime;
	private Node2D _visualRoot = null!;
	private CircleBlob _body = null!;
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
		// No collision geometry: the true-circle arena has no wall bodies —
		// the hound runs THROUGH players and through the inner circle (its
		// bite is distance-based, see Bites); ContainToArena below stops it
		// exactly at the outer circle, the limit of the hound-only band
		// beyond the arena (Arena.HoundBand).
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
		BaseRoundSpeed = (HoundSpeed + Mathf.Max(0, roundIndex - 1) * HoundPerRoundGain) * difficultySpeedMult;
		// Face the ball on the first active tick instead of arcing in from a
		// stale heading.
		_hasHeading = false;
		// A fresh round starts with no active pass-unleash burst.
		_unleashTimer = 0f;
		ResetCharge();
	}

	/// Reset the KAMEHAME-HAAA HOLD charge: a fresh calm before the next
	/// build (Main calls this on every catch; ResetForRound calls it per
	/// round). The pass-unleash is NOT reset here — the stone is passed/caught
	/// immediately, so a catch-reset would kill the burst instantly; it just
	/// decays on its own timer (and each new pass re-spikes it).
	public void ResetCharge()
	{
		_chargeDelay = ChargeDelay;
		_chargeBonus = 0f;
		// A pending redirect reaction is cancelled by the catch / round reset.
		_reactPending = false;
		_reactDelay = 0f;
		// KAMEHAME-HAAA audio: the hold hum + chant stop with the build.
		Sfx?.ChargeFeedback(false, 0f, GlobalPosition);
		// The speed snaps to the current target — the recovery ramp only
		// applies to the sling redirect, and snapping here keeps the speed
		// within the cap the checks assert.
		_currentSpeed = CurrentSpeed();
	}

	/// Current chase speed (base for this round + the in-round ramp, times the
	/// KAMEHAME multiplier): the slight hold build (×1.15) or the ×2.00
	/// pass-unleash while chasing post-pass.
	public float CurrentSpeed() =>
		(BaseRoundSpeed + _roundTime * HoundInRoundRamp) * ChargeMultiplier;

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

	/// The reaction layer (user): on a pass the hound does NOT commit instantly —
	/// it arms a reaction delay (difficulty-scaled via HoundReactionTime) and
	/// keeps its current heading; when the delay elapses (_PhysicsProcess) it
	/// commits via SnapHeadingAtTarget. The redirect is gated by this reaction.
	public void ReactToRedirect()
	{
		// The pass UNLEASHES the hound (user): the built hold-charge is spent
		// and the speed SPIKES to ×2.00 toward the new carrier, then ramps down
		// toward base over UnleashDuration. The "HAAA" blast fires here. Each
		// new pass re-spikes the burst — the catch does NOT cut it short.
		_chargeBonus = 0f;
		_unleashTimer = UnleashDuration;
		Sfx?.KameBlast(GlobalPosition);
		_reactPending = true;
		_reactDelay = HoundReactionTime * (float)(0.7 + Rng.NextDouble() * 0.6);
	}

	/// The sling redirect commit (user): the hound SNAPS its heading straight at
	/// its new target — an instant direction change (no carve) — and runs at it.
	/// Called by the reaction layer once the reaction delay elapses, so the
	/// redirect is gated by a difficulty-scaled reaction time. The rate-limited
	/// drift resumes from the snapped heading on the following ticks. It does NOT
	/// jump to full speed: it starts at a charge-scaled initial speed and
	/// accelerates from there (charge-scaled ramp) — the higher the charge built
	/// during the hold, the quicker the hound gets moving after the pass.
	public void SnapHeadingAtTarget()
	{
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
		// The redirect ARRIVES FAST while the burst is active (user rework):
		// start near the unleashed speed instead of the soft 30-60% start.
		float startFrac = _unleashTimer > 0f
			? SnapStartUnleashedFrac
			: Mathf.Lerp(SnapStartMinFrac, SnapStartMaxFrac, _chargeBonus / MaxChargeBonus);
		_currentSpeed = CurrentSpeed() * startFrac;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		bool chasing = Target != null && !Target.Eliminated && GodotObject.IsInstanceValid(Target);

		// Demo arc preview: recompute the dotted carve ahead of the hound
		// (self-gating — hides when the sim is frozen or nobody is chased).
		UpdateArcPreview();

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
		// The pass-unleash burst ramps DOWN toward base over UnleashDuration.
		// The catch does NOT reset it (the stone is passed/caught immediately,
		// so a catch-reset would kill it instantly) — it runs its course, and
		// each new pass re-spikes it.
		if (_unleashTimer > 0f)
		{
			_unleashTimer = Mathf.Max(0f, _unleashTimer - dt);
		}

		if (chasing)
		{
			// Reaction layer (user): while a redirect reaction is pending the
			// hound HOLDS its pre-pass heading (runs straight in the old
			// direction — it has not reacted yet); when the delay elapses it
			// commits via the existing snap. The carve resumes once committed.
			if (_reactPending)
			{
				_reactDelay -= dt;
				if (_reactDelay <= 0f)
				{
					_reactPending = false;
					SnapHeadingAtTarget();
				}
			}
			else if (to.LengthSquared() > 1f)
			{
				// Movement is UNCHANGED (user): the body keeps its carve — the
				// heading turns toward the ball at the TurnRate limit and the
				// velocity runs along the heading, so direction changes are
				// committed arcs, never strafes or snaps. Only the DRAWN rotation is
				// decoupled now: a carving hound still stares at the stone.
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
			// (user) — MoveToward never overshoots the cap on the way up. The
			// ramp is charge-scaled (user): SLOW ("skate on ice") when uncharged,
			// climbing back to SnapAcceleration as the charge builds.
			// The ramp is fast while the burst is active (the ×2.00 redirect
			// climbs quickly); charge-scaled (slow "ice" -> SnapAcceleration)
			// while merely building.
			float accel = _unleashTimer > 0f
				? SnapAcceleration
				: Mathf.Lerp(IceAccel, SnapAcceleration, _chargeBonus / MaxChargeBonus);
			_currentSpeed = Mathf.MoveToward(_currentSpeed, CurrentSpeed(), accel * dt);
			Velocity = new Vector2(Mathf.Cos(_heading), Mathf.Sin(_heading)) * _currentSpeed;
		}
		else
		{
			Velocity = Vector2.Zero;
			_currentSpeed = 0f;
		}
		MoveAndSlide();
		ContainToArena();
		UpdateElasticBody(dt);
		UpdateChargeLabel();
	}

	// --- Demo arc preview (user) ------------------------------------------
	private const float ArcStep = 1f / 30f;    // sim step of the forward sim
	private const float ArcSeconds = 1.5f;     // how far ahead it peeks
	private const float ArcDotSpacing = 16f;   // gap between the dots
	private readonly List<Vector2> _arcDots = [];

	/// Forward-simulate the hound's OWN carve — the same turn-rate-limited
	/// heading toward the ball that _PhysicsProcess runs, at constant current
	/// speed — and collect dotted samples along it. Recomputed every tick
	/// while shown. The dots live in this node's local space (the hound node
	/// never rotates; only _visualRoot does).
	private void UpdateArcPreview()
	{
		bool had = _arcDots.Count > 0;
		_arcDots.Clear();
		bool show = ShowArc && SimEnabled && _hasHeading && Target != null &&
			!Target.Eliminated && GodotObject.IsInstanceValid(Target);
		if (show)
		{
			Vector2 ball = Stone != null ? Stone.GlobalPosition : Target!.GlobalPosition;
			float speed = CurrentSpeed();
			float turnRate = Mathf.Max(MinTurnRate, speed / MaxTurnRadius);
			float heading = _heading;
			Vector2 pos = GlobalPosition;
			float travelled = ArcDotSpacing * 0.5f;
			int steps = Mathf.CeilToInt(ArcSeconds / ArcStep);
			for (int i = 0; i < steps; i++)
			{
				Vector2 to = ball - pos;
				if (to.LengthSquared() > 1f)
				{
					float desired = to.Angle() + Mathf.DegToRad(KiteOffsetDegrees);
					float diff = Mathf.Wrap(desired - heading, -Mathf.Pi, Mathf.Pi);
					heading += Mathf.Clamp(diff, -turnRate * ArcStep, turnRate * ArcStep);
				}
				pos += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (speed * ArcStep);
				travelled += speed * ArcStep;
				if (travelled >= ArcDotSpacing)
				{
					travelled -= ArcDotSpacing;
					_arcDots.Add(pos - GlobalPosition);
				}
			}
		}
		if (show || had)
		{
			QueueRedraw();
		}
	}

	public override void _Draw()
	{
		// The dotted preview: warm dots, strongest at the hound and fading
		// toward the tail. Goes through the same AA option as everything
		// else; an empty list (the normal case) draws nothing.
		for (int i = 0; i < _arcDots.Count; i++)
		{
			float fade = 1f - (float)i / _arcDots.Count;
			var dot = new Color(1f, 0.85f, 0.45f, 0.3f + 0.45f * fade);
			DrawCircle(_arcDots[i], 3f, dot, true, -1f, VisualOptions.Antialiased);
		}
	}

	/// True-circle containment: keep the hound's disc inside the OUTER
	/// circle (the hound-only band's limit) — project back onto it and
	/// cancel the outward velocity so it slides along the wall instead of
	/// pushing through.
	private void ContainToArena()
	{
		if (GetParent() is Arena arena)
		{
			arena.Contain(this, arena.OuterRadius - Radius);
		}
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

		// KAMEHAME-HAAA audio (user): the hum + chant ride the SLIGHT build.
		// The "HAAA" blast does NOT fire here — it fires on the pass-unleash
		// (ReactToRedirect), the dramatic release.
		Sfx?.ChargeFeedback(true, ChargeProgress, GlobalPosition);
	}

	/// The live multiplier counter (user): floats above the hound once the
	/// charge starts or the burst is active; shouts KAMEHAME-HAAA during the
	/// ×2.00 release and counts down as it ramps back toward base.
	private void UpdateChargeLabel()
	{
		// Hide only when there is no build AND no active burst.
		if (_chargeBonus <= 0f && _unleashTimer <= 0f)
		{
			_chargeLabel.Visible = false;
			return;
		}
		// The KAMEHAME-HAAA shout rides the burst (the ×2.00 release) and
		// counts down with it; the slight hold build just counts up.
		bool bursting = _unleashTimer > 0f;
		_chargeLabel.Visible = true;
		_chargeLabel.Text = bursting
			? $"KAMEHAME-HAAA! x{ChargeMultiplier:0.00}"
			: $"x{ChargeMultiplier:0.00}";
		// Yellow -> angry red with the charge intensity (build or burst).
		_chargeLabel.Modulate = new Color(1f, 0.95f, 0.4f)
			.Lerp(new Color(1f, 0.25f, 0.15f), ChargeProgress);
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
		// (see UpdateElasticBody). Sprites/shaders later. CircleBlobs draw
		// runtime circles (optionally anti-aliased) in place of Polygon2Ds.
		_visualRoot = new Node2D { Name = "VisualRoot" };
		AddChild(_visualRoot);

		_body = new CircleBlob
		{
			Color = new Color(0.55f, 0.12f, 0.12f),
			Radius = Radius,
		};
		_visualRoot.AddChild(_body);
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(0.4f, 0.08f, 0.08f),
			Radius = 10f,
			Offset = new Vector2(Radius - 6f, 0f),
		});
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Radius = 4f,
			Offset = new Vector2(Radius * 0.4f, -Radius * 0.4f),
		});
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Radius = 4f,
			Offset = new Vector2(Radius * 0.4f, Radius * 0.4f),
		});
	}
}
