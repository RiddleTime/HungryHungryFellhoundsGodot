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
	public int Index;
	public string Name = "";
	public Color Color = Colors.White;
	public bool IsHuman;
	public AiProfile Profile = AiProfile.Normal;

	public Vector2 Position;
	public Vector2 Velocity;
	public int Lives = 3;
	public bool IsHolder;
	public bool Eliminated;

	/// Per-match statistics (recorded by MatchSimulation at the event sites;
	/// shown on the game-over screen). Reset with the match.
	public PlayerStats Stats = new PlayerStats();

	/// Catch-check only (--check-catch): the carrier FORCES a hold — it never
	/// passes — so the hound's convergence on a holding/kiting carrier is
	/// testable deterministically. Never set outside the catch check.
	public bool ForceHold;

	/// Frozen during the menu / round intro beat (mirrors the old per-node
	/// SimEnabled). Eliminated players never tick.
	public bool SimEnabled;

	/// True during the pre-round countdown: the AI holds its spawn position
	/// (the human still moves — everyone picks a position before GO).
	public bool HoldPosition;

	// Pass-skill cooldown (Balance.PassCooldownSeconds) and teleport cooldown
	// (Balance.TeleportCooldownSeconds) — both tick down in the sim.
	public float PassCooldown;
	public float TeleportCooldown;

	// ---------- AI steering state (read/written by PlayerBrain) ----------
	public Vector2 LastDir = Vector2.Right;
	public float AiThink;
	public float KiteSign = 1f;   // kite circle direction, fixed per hold
	public bool WasHolder;        // kite direction picked per hold
	public bool ReleaseRolled;    // panic rolled for the current release window
	public bool ReleasePending;   // a human reaction delay counts down to the sling
	public float ReleaseDelay;    // s left before the sling fires
	public float Fumble;          // s left of a panicked hesitation
	// Human perception lag: the bot steers from the hound's LAST-seen spot.
	public Vector2 SeenHoundPos;
	public Vector2 SeenHoundVel;
	public bool SeenHound;        // false until the first sample

	// ---------- Bite/teleport feedback timers (views read these) ----------
	public float Flash;           // s of red bite flash left
	public Vector2 EchoPos;       // spot the last blink left from
	public float EchoTimer;       // s left of the departure echo

	/// The last steer direction this tick (view faces the movement direction).
	public Vector2 LastSteer = Vector2.Right;
}

/// The felhound's gameplay state. Heading-based carve: it runs where its body
/// points, turning toward the aim at a rate limit (MinTurnRate / MaxTurnRadius).
/// Charge / pass-unleash (ChargeDelay / ChargeRate / MaxChargeBonus /
/// UnleashBonus / UnleashDuration) and the reaction delay gate the redirect.
public sealed class SimHound
{
	public Vector2 Position;
	public Vector2 Velocity;
	public Vector2 PrevPosition;  // swept-bite segment start (this tick's move)
	public float BaseRoundSpeed;
	public float Heading;
	public bool HasHeading;
	public float CurrentSpeed;
	public float RoundTime;

	/// The carrier being chased (SimPlayer.Index), -1 when nobody is chased.
	public int TargetIndex = -1;
	public HoundMode Mode = HoundMode.Seek;

	/// Frozen during the menu / round intro (the hound waits until GO).
	public bool SimEnabled;

	// KAMEHAME charge / pass-unleash.
	public float ChargeDelay;
	public float ChargeBonus;
	public float UnleashTimer;    // s of burst left; spikes on the pass, decays to 0

	// Reaction layer: on a pass the hound keeps its pre-pass heading for a
	// difficulty-scaled delay, then commits (snap + charge-scaled ramp).
	public float ReactionTime = 0.22f;
	public bool ReactPending;
	public float ReactDelay;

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
	public Vector2 Position;
	public FelStoneState State = FelStoneState.Held;
	public int HolderIndex = -1;     // -1 = nobody holds it (in flight / menu)
	public int FlyTargetIndex = -1;  // intended receiver while flying
	public bool Visible;             // hidden until GO (revealed at BeginPlay)

	public Vector2 FlyFrom;
	public float FlyT;          // elapsed flight seconds
	public float FlyDist;       // launch distance
	public float FlyDuration;   // committed flight time = FlyDist / StoneFlySpeed (constant speed)
	public float FlyReaction;   // s of human-reaction wind-up before the stone leaves the hand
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
		Contain(ref player.Position, ref player.Velocity, InnerRadius - bodyRadius);
	}

	/// True-circle containment for the hound: the OUTER circle (the hound-only
	/// band's limit).
	public void ContainHound(SimHound hound, float bodyRadius)
	{
		Contain(ref hound.Position, ref hound.Velocity, OuterRadius - bodyRadius);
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

/// Human input for one frame, fed into the simulation (the plan's Phase 3
/// design). Built by Main's orchestration from keyboard / mouse / stick /
/// touch pads — the simulation never reads Godot input.
///
/// Today there is ONE human contestant (index 0), so Main routes pass/blink
/// straight into the sim's request methods and only feeds Move. The aim point
/// and the discrete requests are the per-player input a MULTIPLAYER setup
/// needs (each human feeds their own InputState; Main's single-human routing
/// would not scale) — kept as the planned scaffolding.
public struct InputState
{
	public Vector2 Move;
	public Vector2 AimPoint;   // human pass aiming (cursor / aim point)
	public bool PassPressed;   // discrete pass request this frame
	public bool BlinkPressed;  // discrete blink request this frame
}
