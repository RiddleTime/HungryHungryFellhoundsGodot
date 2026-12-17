using Godot;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// Pure-C# AI brain for a contestant: all decision logic (steering cadence,
/// flee/kite, support hover, the carrier's charge-release loop, the emergency
/// blink, wall/separation steering) operates on MatchSimulation state — no Godot
/// nodes, no GlobalPosition. The simulation ticks this for every AI contestant;
/// every decision is emitted as a PlayerCommand into the sim's queue (Phase 1:
/// all input is a command — the same currency human input and the network use).
/// Feel constants come from Balance (the single source of truth).
public sealed class PlayerBrain
{
	private readonly MatchSimulation _sim;

	public PlayerBrain(MatchSimulation sim)
	{
		_sim = sim;
	}

	private SimHound Hound => _sim.Hound;
	private System.Random Rng => _sim.Rng;

	/// AI steering: decisions happen on a reaction-time cadence; movement
	/// persists between decisions so the contestant keeps running. Every
	/// decision — the steer vector AND any skill request — is emitted as a
	/// PlayerCommand into the sim's queue (Phase 1: all input is a command);
	/// the skills execute at this exact decision point (ConsumeSkillCommands
	/// below), and the move is consumed by the simulation at this contestant's
	/// iteration. Behavior-identical to the old inline calls.
	public void Steer(SimPlayer p, float dt)
	{
		// Countdown phase: the AI holds its spawn position while everyone
		// (the human especially) picks a spot.
		if (p.HoldPosition)
		{
			p.LastDir = Vector2.Zero;
			EmitMove(p, Vector2.Zero);
			return;
		}

		// Teleport reflex: when the hound is about to bite, the AI carrier
		// BLINKS away from the hound's projected spot — an emergency reflex with
		// no delay. Disabled in headless checks (TeleportEnabled) for determinism.
		TryTeleportAi(p);

		// The pass window is checked EVERY tick, but the sling fires after a
		// human reaction delay — see TryPass.
		TryPass(p, dt);

		// The skill requests just enqueued execute HERE — the exact point the
		// old inline calls fired (before the steer computation below reads the
		// post-skill state: the thrown carrier's IsHolder is already false).
		_sim.ConsumeSkillCommands(p.Index);

		p.AiThink -= dt;
		if (p.AiThink > 0f)
		{
			EmitMove(p, p.LastDir);
			return;
		}
		p.AiThink = p.Profile.ReactionTime * (float)(0.7 + Rng.NextDouble() * 0.6);

		Vector2 dir = p.IsHolder ? FleeDirection(p) : SupportDirection(p);

		// Sample the hound's CURRENT spot for the NEXT decision beat: the
		// steering above used the previous beat's sample (human perception lag).
		p.SeenHoundPos = Hound.Position;
		p.SeenHoundVel = Hound.Velocity;
		p.SeenHound = true;

		if (p.Profile.Jitter > 0f)
		{
			dir += new Vector2(
				(float)(Rng.NextDouble() * 2f - 1f),
				(float)(Rng.NextDouble() * 2f - 1f)) * p.Profile.Jitter;
		}

		p.LastDir = dir.LengthSquared() > 0.001f ? dir.Normalized() : p.LastDir;
		EmitMove(p, p.LastDir);
	}

	/// Emit this contestant's steer vector as a move command.
	private void EmitMove(SimPlayer p, Vector2 dir) =>
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = p.Index,
			Move = dir,
			Tick = _sim.TickIndex,
		});

	/// Choose the kite circle direction: the tangent (perpendicular to the
	/// hound) that heads more toward the arena centre, so the circling stays
	/// off the walls. Fixed for the whole hold. Called on holder change.
	public void PickKiteDirection(SimPlayer p)
	{
		p.KiteSign = 1f;
		if (Hound.TargetIndex < 0)
		{
			return;
		}
		Vector2 away = p.Position - Hound.Position;
		if (away.LengthSquared() < 1f)
		{
			return;
		}
		Vector2 tangent = new Vector2(-away.Y, away.X).Normalized();
		Vector2 toCenter = _sim.Arena.Center - p.Position;
		if (toCenter.LengthSquared() > 1f)
		{
			p.KiteSign = tangent.Dot(toCenter) >= 0f ? 1f : -1f;
		}
	}

	/// The AI's shared time-to-bite estimate (task 1c537b): distance to the
	/// hound minus the bite range, over the closing speed (hound speed minus
	/// this contestant's run speed, floored — a standing hound still closes,
	/// and the floor keeps the estimate finite). ONE source: the emergency
	/// blink and the carrier's release window used identical inline copies.
	private const float MinClosingSpeed = 60f;

	private float TimeToBite(SimPlayer p)
	{
		float closing = Mathf.Max(MinClosingSpeed,
			_sim.HoundCurrentSpeed() - PlayerSpeed * p.Profile.SpeedMult);
		return (p.Position.DistanceTo(Hound.Position) - BiteRange) / closing;
	}

	/// The AI blink: an emergency escape — when the estimated time-to-bite drops
	/// to TeleportBiteMargin, blink away from the hound's PROJECTED spot
	/// (position + velocity lead) a fixed distance, clamped inside the arena.
	/// No reaction delay (a reflex); the cooldown keeps it from being spammable.
	private void TryTeleportAi(SimPlayer p)
	{
		if (!_sim.TeleportEnabled || p.ForceHold || !p.IsHolder || p.TeleportCooldown > 0f)
		{
			return;
		}
		float timeToBite = TimeToBite(p);
		if (timeToBite > TeleportBiteMargin)
		{
			return;
		}
		Vector2 houndFuture = Hound.Position + Hound.Velocity * 0.35f;
		Vector2 away = p.Position - houndFuture;
		if (away.LengthSquared() < 1f)
		{
			away = p.Position - Hound.Position;
		}
		if (away.LengthSquared() < 1f)
		{
			return; // stacked on the hound: nowhere to blink
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = p.Index,
			BlinkRequested = true,
			BlinkDestination = p.Position + away.Normalized() * AiBlinkDistance,
			Tick = _sim.TickIndex,
		});
	}

	/// The carrier's skill moment: HOLD while kiting the hound — let its
	/// KAMEHAME-HAAA charge build — then RELEASE. The EMERGENCY release
	/// (time-to-bite <= ReleaseMargin) fires IMMEDIATELY as a fast reflex. The
	/// PLANNED release (charge >= ReleaseCharge) fires after a SHORT reaction
	/// delay. The panic roll happens ONCE per release window: a fumble freezes
	/// the carrier for FumbleTime — with the hound at margin distance, a bite.
	private void TryPass(SimPlayer p, float dt)
	{
		if (p.ForceHold)
		{
			return; // catch check: the carrier holds and kites, never passes.
		}
		if (!p.IsHolder)
		{
			return;
		}
		// Pass-skill cooldown: a cooling carrier CANNOT pass.
		if (p.PassCooldown > 0f)
		{
			return;
		}
		// Panicked hesitation: frozen while the hound eats the distance.
		if (p.Fumble > 0f)
		{
			p.Fumble -= dt;
			return;
		}

		bool chargeReady = Hound.ChargeMultiplier >= ReleaseCharge;

		// Calculated release: how long until the hound reaches us at its
		// CURRENT (charged) closing speed? (Shared estimate — task 1c537b.)
		float timeToBite = TimeToBite(p);
		bool danger = timeToBite <= ReleaseMargin;

		if (!chargeReady && !danger)
		{
			// Window closed — cancel any pending sling; re-roll next window.
			p.ReleaseRolled = false;
			p.ReleasePending = false;
			return;
		}
		if (!p.ReleaseRolled)
		{
			p.ReleaseRolled = true;
			if (Rng.NextDouble() < p.Profile.PanicChance)
			{
				p.Fumble = FumbleTime;
				return;
			}
		}
		// EMERGENCY reflex: the hound is about to bite — sling IMMEDIATELY.
		if (danger)
		{
			EmitPass(p);
			return;
		}
		// Planned (charge) sling: a SHORT human reaction delay.
		if (!p.ReleasePending)
		{
			p.ReleasePending = true;
			p.ReleaseDelay = p.Profile.ReactionTime * PlannedReactionScale * (float)(0.7 + Rng.NextDouble() * 0.6);
		}
		p.ReleaseDelay -= dt;
		if (p.ReleaseDelay <= 0f)
		{
			p.ReleasePending = false;
			EmitPass(p);
		}
	}

	/// Emit a pass request — the sim resolves the receiver (the calculated
	/// choice for AI) when it consumes the command.
	private void EmitPass(SimPlayer p) =>
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = p.Index,
			PassRequested = true,
			Tick = _sim.TickIndex,
		});

	/// Carrier: run away from the hound, off the walls, and clear of rivals.
	/// While the hound closes in, KITE it: a tangential component makes the
	/// carrier run an ARC around the hound instead of a straight line. The
	/// circle direction is fixed per hold (picked toward the arena centre).
	/// Human perception: steer from the hound's LAST-seen spot (sampled one
	/// decision-beat earlier), not the live position.
	private Vector2 FleeDirection(SimPlayer p)
	{
		Vector2 dir = Vector2.Zero;

		Vector2 seenPos = p.SeenHound ? p.SeenHoundPos : Hound.Position;
		Vector2 seenVel = p.SeenHound ? p.SeenHoundVel : Hound.Velocity;
		Vector2 houndFuture = seenPos + seenVel * 0.35f;
		Vector2 away = (p.Position - houndFuture).Normalized();
		dir += away * 2f;

		if (p.Position.DistanceTo(Hound.Position) < KiteRadius)
		{
			// Tangential: perpendicular to the away-vector in our fixed circle
			// direction — the circling component. (Kite trigger uses the LIVE
			// distance so kiting stays reliable.)
			dir += new Vector2(-away.Y, away.X) * (p.KiteSign * KiteWeight);
		}

		dir += WallAvoidance(p) * 1.5f;
		dir += Separation(p) * 0.8f;
		return dir;
	}

	/// Non-carrier: stay safe, but hover near the carrier so we remain a
	/// sensible receiving option (and keep the game flowing).
	private Vector2 SupportDirection(SimPlayer p)
	{
		Vector2 dir = Vector2.Zero;
		SimPlayer? carrier = FindCarrier(p);

		if (p.Position.DistanceTo(Hound.Position) < SafeDistance)
		{
			dir += (p.Position - Hound.Position).Normalized() * 2f;
		}
		else if (carrier != null)
		{
			Vector2 toCarrier = carrier.Position - p.Position;
			float dist = toCarrier.Length();
			if (dist > StandoffDistance + 20f)
			{
				dir += toCarrier.Normalized();
			}
			else if (dist < StandoffDistance - 20f)
			{
				dir -= toCarrier.Normalized() * 0.6f;
			}
		}

		dir += WallAvoidance(p) * 1.5f;
		dir += Separation(p) * 0.8f;
		return dir;
	}

	private SimPlayer? FindCarrier(SimPlayer self)
	{
		foreach (SimPlayer other in _sim.Players)
		{
			if (other.IsHolder && !other.Eliminated && other.Index != self.Index)
			{
				return other;
			}
		}
		return null;
	}

	/// Steer back inside the arena when close to the (true-circle) wall.
	private Vector2 WallAvoidance(SimPlayer p)
	{
		float wallDistance = _sim.Arena.InnerRadius - p.Position.DistanceTo(_sim.Arena.Center);
		if (wallDistance >= WallMargin)
		{
			return Vector2.Zero;
		}
		Vector2 toCenter = _sim.Arena.Center - p.Position;
		float len = toCenter.Length();
		if (len < 0.001f)
		{
			return Vector2.Zero; // at the centre: nowhere to steer to
		}
		// Stronger the closer to the wall.
		float strength = 1f - Mathf.Clamp(wallDistance, 0f, WallMargin) / WallMargin;
		return toCenter / len * strength;
	}

	/// Push away from crowded rivals (keeps receiving options spread out).
	private Vector2 Separation(SimPlayer p)
	{
		Vector2 dir = Vector2.Zero;
		foreach (SimPlayer other in _sim.Players)
		{
			if (other.Eliminated || other.Index == p.Index)
			{
				continue;
			}
			Vector2 away = p.Position - other.Position;
			float dist = away.Length();
			if (dist > 0.1f && dist < SeparationDistance)
			{
				dir += away.Normalized() * (1f - dist / SeparationDistance);
			}
		}
		return dir;
	}
}
