using Godot;

namespace HungryHungryFellhounds;

// Phase 3 simulation-extraction state types. These are PLAIN C# gameplay
// state — no Godot node inheritance, no GlobalPosition game logic. The view
// adapters (PlayerView / FelhoundView / FelStoneView / ArenaView) read these
// and own rendering only; MatchSimulation owns the rules. Vector2 / Mathf /
// Color / Rect2 are value structs and helpers (not node APIs), so the math
// stays planar and the folder stays free of Godot node APIs.

/// One contestant's gameplay state. Positions and velocities are integrated
/// directly by MatchSimulation (manual integration — there are no collision
/// bodies: contestants move THROUGH each other and containment is analytic,
/// so MoveAndSlide's solver never did anything here).
public sealed class SimPlayer
{
	public int Index { get; set; }
	public string Name { get; set; } = "";
	public Color Color { get; set; } = Colors.White;
	public bool IsHuman { get; set; }
	public AiProfile Profile { get; set; } = AiProfile.Normal;

	public Vector2 Position { get; set; }
	public Vector2 Velocity { get; set; }
	public int Lives { get; set; } = 3;
	public bool IsHolder { get; set; }
	public bool Eliminated { get; set; }

	/// Per-match statistics (recorded by MatchSimulation at the event sites;
	/// shown on the game-over screen). Reset with the match.
	public PlayerStats Stats { get; set; } = new PlayerStats();

	/// Catch-check only (--check-catch): the carrier FORCES a hold — it never
	/// passes — so the hound's convergence on a holding/kiting carrier is
	/// testable deterministically. Never set outside the catch check.
	public bool ForceHold { get; set; }

	/// Frozen during the menu / round intro beat (mirrors the old per-node
	/// SimEnabled). Eliminated players never tick.
	public bool SimEnabled { get; set; }

	/// True during the pre-round countdown: the AI holds its spawn position
	/// (the human still moves — everyone picks a position before GO).
	public bool HoldPosition { get; set; }

	// Pass-skill cooldown (Balance.PassCooldownSeconds) and teleport cooldown
	// (Balance.TeleportCooldownSeconds) — both tick down in the sim.
	public float PassCooldown { get; set; }
	public float TeleportCooldown { get; set; }

	// ---------- AI steering state (read/written by PlayerBrain) ----------
	public Vector2 LastDir { get; set; } = Vector2.Right;
	public float AiThink { get; set; }
	public float KiteSign { get; set; } = 1f;   // kite circle direction, fixed per hold
	public bool WasHolder { get; set; }        // kite direction picked per hold
	public bool ReleaseRolled { get; set; }    // panic rolled for the current release window
	public bool ReleasePending { get; set; }   // a human reaction delay counts down to the sling
	public float ReleaseDelay { get; set; }    // s left before the sling fires
	public float Fumble { get; set; }          // s left of a panicked hesitation
	// Human perception lag: the bot steers from the hound's LAST-seen spot.
	public Vector2 SeenHoundPos { get; set; }
	public Vector2 SeenHoundVel { get; set; }
	public bool SeenHound { get; set; }        // false until the first sample

	// ---------- Bite/teleport feedback timers (views read these) ----------
	public float Flash { get; set; }           // s of red bite flash left
	public Vector2 EchoPos { get; set; }       // spot the last blink left from
	public float EchoTimer { get; set; }       // s left of the departure echo

	/// The last steer direction this tick (view faces the movement direction).
	public Vector2 LastSteer { get; set; } = Vector2.Right;
}

/// The felhound's gameplay state. Heading-based carve: it runs where its body
/// points, turning toward the aim at a rate limit (MinTurnRate / MaxTurnRadius).
/// Charge / pass-unleash (ChargeDelay / ChargeRate / MaxChargeBonus /
/// UnleashBonus / UnleashDuration) and the reaction delay gate the redirect.
public sealed class SimHound
{
	public Vector2 Position { get; set; }
	public Vector2 Velocity { get; set; }
	public Vector2 PrevPosition { get; set; }  // swept-bite segment start (this tick's move)
	public float BaseRoundSpeed { get; set; }
	public float Heading { get; set; }
	public bool HasHeading { get; set; }
	public float CurrentSpeed { get; set; }
	public float RoundTime { get; set; }

	/// The carrier being chased (SimPlayer.Index), -1 when nobody is chased.
	public int TargetIndex { get; set; } = -1;
	public HoundMode Mode { get; set; } = HoundMode.Seek;

	/// Frozen during the menu / round intro (the hound waits until GO).
	public bool SimEnabled { get; set; }

	// KAMEHAME charge / pass-unleash.
	public float ChargeDelay { get; set; }
	public float ChargeBonus { get; set; }
	public float UnleashTimer { get; set; }    // s of burst left; spikes on the pass, decays to 0

	// Reaction layer: on a pass the hound keeps its pre-pass heading for a
	// difficulty-scaled delay, then commits (snap + charge-scaled ramp).
	public float ReactionTime { get; set; } = 0.22f;
	public bool ReactPending { get; set; }
	public float ReactDelay { get; set; }

	/// The KAMEHAME-HAAA speed multiplier: slight hold build PLUS decaying
	/// pass-unleash (spikes to UnleashBonus on the pass, ramps down).
	public float ChargeMultiplier =>
		1f + ChargeBonus + Balance.UnleashBonus * UnleashIntensity;

	private float UnleashIntensity =>
		Mathf.Clamp(UnleashTimer / Balance.UnleashDuration, 0f, 1f);

	/// The 0-1 charge progress for the hum/chant/label/color: the dominant of
	/// the hold build and the (decaying) unleash.
	public float ChargeProgress =>
		Mathf.Max(UnleashIntensity, Mathf.Clamp(ChargeBonus / Balance.MaxChargeBonus, 0f, 1f));
}

/// The felstone's gameplay state: carried by a holder, or mid-flight toward a
/// receiver. Positions are integrated by MatchSimulation.
public sealed class SimStone
{
	public Vector2 Position { get; set; }
	public FelStoneState State { get; set; } = FelStoneState.Held;
	public int HolderIndex { get; set; } = -1;     // -1 = nobody holds it (in flight / menu)
	public int FlyTargetIndex { get; set; } = -1;  // intended receiver while flying
	public bool Visible { get; set; }             // hidden until GO (revealed at BeginPlay)

	public Vector2 FlyFrom { get; set; }
	public float FlyT { get; set; }          // elapsed flight seconds
	public float FlyDist { get; set; }       // launch distance
	public float FlyDuration { get; set; }   // committed flight time = FlyDist / StoneFlySpeed (constant speed)
	public float FlyReaction { get; set; }   // s of human-reaction wind-up before the stone leaves the hand
}

/// The arena geometry + exact circle containment. A TRUE CIRCLE play area plus
/// a hound-only band beyond the walls (OuterRadius). Pure math — the ArenaView
/// draws these circles; nothing here touches a node.
public sealed class SimArena
{
	/// Reference rect: the circle is the largest one that fits it, centred
	/// inside. Checks, spawn sampling and the watchdog use it as the containment
	/// reference for PLAYERS; the hound is judged against the outer circle.
	public Rect2 Bounds { get; } = new Rect2(140, 80, 1000, 560);

	public const float HoundBand = 60f;

	public SimArena()
	{
		InnerRadius = Mathf.Min(Bounds.Size.X, Bounds.Size.Y) * 0.5f;
		OuterRadius = InnerRadius + HoundBand;
	}

	public Vector2 Center => Bounds.GetCenter();
	public float InnerRadius { get; }
	public float OuterRadius { get; }
	public float InscribedRadius => InnerRadius;

	public bool IsInside(Vector2 point, float margin = 0f) =>
		point.DistanceTo(Center) <= InnerRadius - margin;

	public bool IsInsideOuter(Vector2 point, float margin = 0f) =>
		point.DistanceTo(Center) <= OuterRadius - margin;

	/// Pull `point` back inside the play circle (exact radial projection, no
	/// body-radius clearance — the last-resort net).
	public Vector2 ClampInside(Vector2 point)
	{
		Vector2 offset = point - Center;
		float limit = InnerRadius;
		// !(x > limit) is NaN-safe: a NaN position is owned by the watchdog.
		if (!(offset.LengthSquared() > limit * limit))
		{
			return point;
		}
		return Center + offset.Normalized() * limit;
	}

	/// Project a point back inside the play circle with body-radius clearance
	/// (teleport destinations). NaN-safe like ClampInside.
	public Vector2 ClampToPlayCircle(Vector2 point, float bodyRadius)
	{
		Vector2 offset = point - Center;
		float limit = InnerRadius - bodyRadius;
		if (!(offset.LengthSquared() > limit * limit))
		{
			return point;
		}
		return Center + offset.Normalized() * limit;
	}

	/// True-circle containment for a contestant: project back onto the play
	/// circle (inner radius - body radius) and cancel the outward velocity so
	/// it slides along the wall. Same feel MoveAndSlide's solver never gave
	/// (there are no colliders) — this is the exact containment.
	public void ContainPlayer(SimPlayer player, float bodyRadius)
	{
		// Properties can't be passed by ref: copy, contain, write back.
		Vector2 position = player.Position;
		Vector2 velocity = player.Velocity;
		Contain(ref position, ref velocity, InnerRadius - bodyRadius);
		player.Position = position;
		player.Velocity = velocity;
	}

	/// True-circle containment for the hound: the OUTER circle (the hound-only
	/// band's limit).
	public void ContainHound(SimHound hound, float bodyRadius)
	{
		Vector2 position = hound.Position;
		Vector2 velocity = hound.Velocity;
		Contain(ref position, ref velocity, OuterRadius - bodyRadius);
		hound.Position = position;
		hound.Velocity = velocity;
	}

	private void Contain(ref Vector2 position, ref Vector2 velocity, float limit)
	{
		Vector2 offset = position - Center;
		float distSq = offset.LengthSquared();
		if (!(distSq > limit * limit))
		{
			return; // inside (or NaN — the watchdog owns NaN recovery)
		}
		Vector2 normal = offset / Mathf.Sqrt(distSq);
		position = Center + normal * limit;
		float outward = velocity.Dot(normal);
		if (outward > 0f)
		{
			velocity -= normal * outward;
		}
	}
}

// Human input for one frame now travels as PlayerCommand instances (see
// Scripts/Commands.cs — Phase 1 foundations refactor): the input router, the
// AI brain, and (later) the network all enqueue commands; MatchSimulation.Tick
// consumes them. The old per-frame InputState struct is gone — PlayerCommand
// carries the move vector plus the discrete pass / blink requests per player,
// which is what a multiplayer setup needs (each human feeds their own
// commands; one code path for every source).
