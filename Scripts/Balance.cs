namespace HungryHungryFellhounds;

/// The gameplay feel constants — one home for balance tuning. Values are
/// UNCHANGED (pure relocation from Player / Felhound / Main); the eventual
/// simulation reads this single source of truth. Consumers pull them in with
/// `using static Balance;` so call sites stay terse. Grouped by concern.
public static class Balance
{
	// ---------- Player movement ----------
	public const float PlayerSpeed = 275f;         // base contestant speed (px/s); the hound is faster
	public const float PlayerAcceleration = 2600f; // px/s²: velocity ramps toward the steer target
	public const float WallMargin = 70f;           // steer away from walls inside this margin
	public const float SafeDistance = 260f;        // non-holders flee the hound inside this
	public const float StandoffDistance = 150f;    // non-holders hover this far from the carrier
	public const float SeparationDistance = 80f;   // push away from crowded rivals inside this
	public const float MouseDeadZone = 40f;        // cursor-follow dead zone (px)

	// ---------- Hound pursuit ----------
	// Faster than a runner (Balance.PlayerSpeed = 275): the hound IS the
	// threat — you cannot outrun it forever, you must pass the stone. Easy
	// difficulty scales it back down (AiProfile.HoundSpeedMult). Convergence
	// fix (user): 290 -> 310 plus the tighter turn cap + faster ice ramp so
	// the hound closes on kiters instead of orbiting them; the --check-catch
	// gate asserts a bite on a holding/kiting carrier within the budget.
	public const float HoundSpeed = 310f;
	public const float HoundInRoundRamp = 3.5f;    // "speed rises steadily as the round goes on"
	public const float HoundPerRoundGain = 22f;    // level progression between rounds
	// rad/s floor: how fast the hound may change heading — wide, lazy arcs (the
	// drifting carve). Lowered per user ("drifts more", then "decrease the
	// rotate rate to make kiting possible").
	public const float MinTurnRate = 1.25f;
	// The turn radius cap (speed/rate): keeps the drift but lets the hound
	// converge. 250 -> 200 (user): the hound was orbiting kiters just outside
	// the bite range; a tighter cap lets it cut inward and close the last gap.
	public const float MaxTurnRadius = 200f;
	// Kite offset (user): the heading target sits a few degrees OFF the ball
	// direction — the approach always cuts slightly to one side, so circling
	// contestants can kite it. (The gaze still points straight at the ball.)
	public const float KiteOffsetDegrees = 10f;

	// ---------- KAMEHAME charge / pass-unleash ----------
	public const float ChargeDelay = 1.2f;         // s of calm before charging starts
	public const float ChargeRate = 0.25f;         // multiplier gained per second of holding
	public const float MaxChargeBonus = 0.15f;     // hold multiplier caps at ×1.15 (slight build)
	public const float UnleashBonus = 1.0f;        // pass-unleash peak: ×2.00 true speed
	public const float UnleashDuration = 1.5f;     // s for the ×2.00 to ramp down to base
	public const float IceAccel = 300f;            // px/s² uncharged ramp ("skate on ice" feel)
	public const float SnapAcceleration = 500f;    // px/s² ramp at max charge
	public const float TurnSlip = 0.7f;            // fraction of speed scrubbed per radian turned ("slippery floor")
	public const float TurnGripScale = 0.35f;      // KAMEHAMEHA grip: slip during the burst is scaled down
	public const float TurnSlipFloor = 0.5f;       // the bleed never drops below half the target speed

	// ---------- Carrier release loop (kite → charge → sling) ----------
	public const float ReleaseCharge = 1.10f;      // release once the hound's charge hits this
	public const float ReleaseMargin = 0.35f;      // s of time-to-bite that forces a release
	public const float FumbleTime = 0.4f;          // s a panicked carrier hesitates (≈ lethal)
	// Planned-sling reaction delay is a FRACTION of ReactionTime (user: the
	// soft delay was insta-killing the bots). The EMERGENCY (danger) sling has
	// no delay at all (fast reflex).
	public const float PlannedReactionScale = 0.5f;
	public const float KiteRadius = 340f;          // hound closer than this -> kite it
	public const float KiteWeight = 1.3f;          // tangential (circling) pull strength

	// ---------- Skills: pass / teleport ----------
	public const float PassCooldownSeconds = 1.1f;     // pass-skill cooldown (halved from 2.2)
	public const float TeleportCooldownSeconds = 10f;  // blink cooldown (escape tool, not spammable)
	public const float TouchBlinkDistance = 300f;      // blink distance on touch/steer-only devices
	public const float AiBlinkDistance = 320f;         // AI blink distance away from the hound
	public const float TeleportBiteMargin = 0.5f;      // s of time-to-bite that forces an AI blink
	// The bite range: the radius pair the hound must close to bite. Single
	// source for the AI's time-to-bite estimates (PlayerBrain.TimeToBite — the
	// blink reflex and the release window share it, task 1c537b).
	public const float BiteRange = MatchSimulation.HoundRadius + MatchSimulation.PlayerRadius;
	// A pass launched while the hound is within this distance of the thrower counts
	// as a SLING KILL (the stat): the pass redirects the hound, so its pursuit is
	// "killed". ~2.6x the bite range (HoundRadius + PlayerRadius = 35 px).
	public const float SlingKillRange = 90f;

	// ---------- Felstone flight ----------
	// ONE fixed throw speed for every round/throw, set ABOVE the hound's
	// Kamehameha peak (hound base ×2.15 ≈ 666-766 px/s in round 1) so the stone
	// always outruns the hound — even the ×2 burst. Fixed constant (not
	// hound-derived): very long late rounds could briefly match it, per the
	// chosen model.
	public const float StoneFlySpeed = 800f;     // constant throw speed px/s
	public const float StoneCatchRadius = 30f;   // landing proximity (stone 10 + player 16 ≈ 26, a little slack)
	public const float AimLeadTime = 0.09f;      // aim lead on a HELD stone (~25 px at player speed) — keeps the
	                                            // committed chase converging on kiters (pure pursuit stalls)

	// ---------- Feedback timings ----------
	public const float BiteFlashSeconds = 0.35f; // s of red bite flash (sim sets it on a bite; PlayerView lerps by it)
	public const float EchoTime = 0.25f;           // s the departure echo ring lives
	public const float BiteMessageSeconds = 2f;    // s the "who got bitten" message shows
	public const float VictoryBeatSeconds = 1f;    // s the match keeps running after it is decided
	                                              // (one survivor left) so the winner's survival
	                                              // time ends up strictly the longest before the
	                                              // score screen (user)
	public const float DenyBlipSeconds = 0.45f;    // s rate-limit for denied (blocked) blips
}
