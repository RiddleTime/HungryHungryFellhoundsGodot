using Godot;
using System;
using System.Collections.Generic;

/// A movable contestant: runs the arena, carries the felstone (and gets chased
/// for it) or flees the hound while someone else carries it. Humans steer with
/// the keyboard; AI contestants steer with an AiProfile difficulty model.
public partial class Player : CharacterBody2D
{
	public const float Radius = 22f;
	public const float BaseSpeed = 275f;

	public string PlayerName { get; private set; } = "";
	public Color PlayerColor { get; private set; } = Colors.White;
	public bool IsHuman { get; set; }
	public AiProfile Profile { get; set; } = AiProfile.Normal;

	public int Lives { get; set; } = 3;
	public bool IsHolder { get; set; }
	/// Catch-check only (--check-catch): the carrier FORCES a hold — it never
	/// passes — so the hound's convergence on a holding/kiting carrier is
	/// testable deterministically. Never set outside the catch check.
	public bool ForceHold { get; set; }
	public bool Eliminated { get; private set; }

	/// Main freezes simulation during the menu / round intro.
	public bool SimEnabled { get; set; }

	/// True during the pre-round countdown: the AI holds its spawn position
	/// (the human still moves — user: everyone picks a position before the
	/// hound starts moving).
	public bool HoldPosition { get; set; }

	/// Wired by Main: the chaser and the other contestants (AI steering).
	public Felhound Hound { get; set; } = null!;
	public IReadOnlyList<Player> Others { get; set; } = Array.Empty<Player>();

	/// Raised when the carrier's AI decides to pass (Main validates + executes).
	public event Action<Player>? PassRequested;

	private const float WallMargin = 70f;      // steer away from walls inside this margin
	private const float SafeDistance = 260f;   // non-holders flee the hound inside this
	private const float StandoffDistance = 150f; // non-holders hover this far from the carrier
	private const float SeparationDistance = 80f;
	private const float Acceleration = 2600f;  // px/s²: velocity ramps toward the steer target

	// Kite-charge-release loop (user): the carrier KITES the hound in
	// circles while its KAMEHAME-HAAA charge builds, then RELEASES at the
	// right time: the charge climbing to ReleaseCharge, or the hound's
	// time-to-bite dropping to ReleaseMargin — whichever comes first.
	private const float ReleaseCharge = 1.25f; // release once the hound's charge hits this
	private const float ReleaseMargin = 0.35f; // s of time-to-bite that forces a release
	private const float FumbleTime = 0.4f;     // s a panicked carrier hesitates (≈ lethal)
	// Planned-sling reaction delay is a FRACTION of ReactionTime (user: the
	// soft delay was insta-killing the bots — they were bitten before the
	// delayed sling could fire). Scaled down so planned slings land in time;
	// the EMERGENCY (danger) sling has no delay at all (fast reflex).
	private const float PlannedReactionScale = 0.5f;
	private const float KiteRadius = 340f;     // hound closer than this -> kite it
	private const float KiteWeight = 1.3f;     // tangential (circling) pull strength

	private Vector2 _lastDir = Vector2.Right;
	private float _aiThink;
	private float _flash;
	private int _dbgPrints;
	private float _kiteSign = 1f; // circle direction, fixed per hold
	private bool _wasHolder;      // catch detection (kite direction per hold)
	private bool _releaseRolled;  // panic rolled for the current release window
	private bool _releasePending; // a human reaction delay is counting down to the sling
	private float _releaseDelay;  // s left before the sling fires (reaction time)
	private float _fumble;        // s left of a panicked hesitation
	// Pass-skill cooldown (user): throwing the stone starts a cooldown — while
	// it runs you CANNOT pass again, you run and hope it ends. Length syncs to
	// the hound's KAMEHAME charge reaching release strength (ChargeDelay 1.2 s
	// + the +0.25 needed at ChargeRate 0.25/s = 2.2 s), so the natural rhythm
	// is catch -> kite -> charge ready -> cooldown done -> full-strength pass.
	// A ring on the carrier counts it down (see _Draw); humans AND AI share it.
	public const float PassCooldownSeconds = 2.2f;
	private float _passCooldown; // s left before the next pass is allowed
	private bool _ringWanted;    // whether the cooldown ring was last drawn
	// Human perception lag (user): the bot steers from the hound's LAST-seen
	// spot (sampled one decision-beat earlier), not the live omniscient
	// position — it reacts to slightly stale information like a human does.
	private Vector2 _seenHoundPos;
	private Vector2 _seenHoundVel;
	private bool _seenHound;      // false until the first sample
	private CircleBlob _body = null!;
	private CircleBlob _holderGlow = null!;
	private Label _tag = null!;
	private float _tagTextWidth; // measured at build; 0 = tag not built
	private float _tagScrollX;   // marquee offset (only moves when over-long)
	private const float TagBoxWidth = 56f; // ~ the body's width: the marker never out-shouts the character

	/// Bite feedback: brief red flash on the victim (visual only).
	public void Flash() => _flash = 0.35f;

	/// Seconds left before the next pass is allowed (0 = ready to pass).
	public float PassCooldown => _passCooldown;
	public bool PassReady => _passCooldown <= 0f;
	/// Start the cooldown (Main calls this when the stone leaves a hand).
	public void StartPassCooldown() => _passCooldown = PassCooldownSeconds;
	/// Clear the cooldown (round boundary / new match). QueueRedraw so the
	/// countdown ring clears the SAME frame — Godot caches _Draw output and
	/// moving the body never re-invokes it, so without this a stale ring
	/// lingers after a bite / round reset.
	public void ResetPassCooldown()
	{
		_passCooldown = 0f;
		QueueRedraw();
	}

	public void Setup(string name, Color color, bool isHuman, AiProfile profile)
	{
		PlayerName = name;
		PlayerColor = color;
		IsHuman = isHuman;
		Profile = profile;

		// No collision geometry: the true-circle arena has no wall bodies —
		// containment is exact radial projection (ContainToArena below),
		// contestants move THROUGH each other (user), and the hound's bite is
		// distance-based (see Felhound.Bites), so nothing ever blocks anyone.

		BuildVisuals();
	}

	public void Eliminate()
	{
		Eliminated = true;
		Visible = false;
		Velocity = Vector2.Zero;
	}

	/// Back in play for a new match (clears the elimination).
	public void ResetForNewGame()
	{
		Eliminated = false;
		Visible = true;
	}

	private void BuildVisuals()
	{
		// Placeholder visuals: body blob + holder glow. Sprites/shaders come later.
		// CircleBlobs draw runtime circles (optionally anti-aliased) in place
		// of the old circular Polygon2Ds.
		_holderGlow = new CircleBlob
		{
			Color = new Color(0.95f, 0.55f, 0.15f, 0.35f),
			Radius = Radius + 10f,
			Visible = false,
		};
		AddChild(_holderGlow);

		_body = new CircleBlob { Color = PlayerColor, Radius = Radius };
		AddChild(_body);

		// Nose marker shows facing/movement direction.
		AddChild(new CircleBlob
		{
			Color = PlayerColor.Lightened(0.4f),
			Radius = 7f,
			Offset = new Vector2(Radius - 4f, 0f),
		});

		// Floating name tag (user): a unique, QUIET marker above each
		// contestant — small shadowed text, no plate: subtle enough not to
		// out-shout the blob, still readable on every palette (same
		// white-on-shadow trick as the hound's charge label). The box caps
		// the footprint at ~the body's width; a name longer than the box
		// SCROLLS through it (marquee, see _PhysicsProcess) instead of
		// widening the marker. Hidden with the body when eliminated.
		var box = new Control
		{
			Size = new Vector2(TagBoxWidth, 14f),
			Position = new Vector2(-TagBoxWidth * 0.5f, -Radius - 28f),
			ClipContents = true,
		};
		AddChild(box);
		_tag = new Label
		{
			Text = PlayerName.ToUpperInvariant(),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_tag.AddThemeFontSizeOverride("font_size", 10);
		_tag.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
		_tag.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.7f));
		_tag.AddThemeConstantOverride("shadow_offset_x", 1);
		_tag.AddThemeConstantOverride("shadow_offset_y", 1);
		box.AddChild(_tag);

		_tagTextWidth = _tag.GetCombinedMinimumSize().X;
		if (_tagTextWidth > TagBoxWidth)
		{
			// Over-long name: left-align inside a text-width label and
			// enter from the right edge of the box (marquee).
			_tag.HorizontalAlignment = HorizontalAlignment.Left;
			_tag.Size = new Vector2(_tagTextWidth, 14f);
			_tagScrollX = TagBoxWidth;
		}
		else
		{
			_tag.Size = box.Size;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Eliminated || !SimEnabled)
		{
			Velocity = Vector2.Zero;
			return;
		}

		float dt = (float)delta;

		// Pass-skill cooldown ticks down.
		if (_passCooldown > 0f)
		{
			_passCooldown = Mathf.Max(0f, _passCooldown - dt);
		}

		// Cooldown ring: redraw while shown (animate the depleting arc) AND once
		// when it turns off (holder cleared / cooldown reset after a bite or a
		// round start). Godot caches _Draw output and moving the body never
		// re-invokes it — without this a stale ring lingers after the carrier
		// is bitten or the cooldown resets.
		bool ring = !Eliminated && IsHolder && _passCooldown > 0f;
		if (ring != _ringWanted || ring)
		{
			_ringWanted = ring;
			QueueRedraw();
		}

		// Catch detection (user: kite-charge-release loop): pick the circle
		// direction for this hold; clear the release state on stone changes.
		if (IsHolder && !_wasHolder)
		{
			_wasHolder = true;
			_releaseRolled = false;
			_fumble = 0f;
			PickKiteDirection();
		}
		else if (!IsHolder)
		{
			_wasHolder = false;
			_releaseRolled = false;
			_fumble = 0f;
		}

		Vector2 direction = IsHuman ? HumanInput() : RunAi(dt);
		// Acceleration-limited movement: velocity approaches the steer target
		// (and decays to zero when idle) instead of snapping — momentum feel,
		// and it keeps the per-frame speed cap a hard bound the checks assert.
		Vector2 vBefore = Velocity;
		Velocity = Velocity.MoveToward(direction * (BaseSpeed * Profile.SpeedMult), Acceleration * dt);
		// Bounded diagnostic: an over-cap velocity at tick START (vBefore) with
		// dirLen=1 means an external/engine transient, not our steering; the
		// sampler's sustained-overshoot guard covers it without flaking.
		float dbgCap = BaseSpeed * Profile.SpeedMult * 1.001f + 0.5f;
		if (vBefore.Length() > dbgCap && _dbgPrints < 3)
		{
			_dbgPrints++;
			GD.PrintErr($"[player-dbg] {PlayerName} vBefore={vBefore.Length():F1} " +
				$"dirLen={direction.Length():F3} dt={dt:F4}");
		}
		MoveAndSlide();
		ContainToArena();
		ContainmentWatchdog();

		_holderGlow.Visible = IsHolder;
		if (direction.LengthSquared() > 0.01f)
		{
			// Smooth facing (wrap-safe exponential approach) instead of snapping.
			float diff = Mathf.Wrap(direction.Angle() - _body.Rotation, -Mathf.Pi, Mathf.Pi);
			_body.Rotation += diff * (1f - Mathf.Exp(-12f * dt));
		}

		// Bite flash decay (visual feedback on the victim).
		if (_flash > 0f)
		{
			_flash -= dt;
			// The old Polygon2D flash tinted via Modulate; with CircleBlob the
			// colour carries it (player colour × white→red tint).
			_body.Color = PlayerColor * Colors.White.Lerp(Colors.Red, Mathf.Clamp(_flash / 0.35f, 0f, 1f));
		}
		else
		{
			_body.Color = PlayerColor;
		}

		// Marquee: an over-long name scrolls through the tag box instead of
		// widening it (see BuildVisuals). Short names stay put — zero cost.
		if (_tagTextWidth > TagBoxWidth)
		{
			_tagScrollX -= 26f * dt;
			if (_tagScrollX < -_tagTextWidth)
			{
				_tagScrollX = TagBoxWidth;
			}
			_tag.Position = new Vector2(_tagScrollX, 0f);
		}
	}

	/// The pass-cooldown countdown ring (user): drawn around the carrier while
	/// the cooldown runs — a faint full track plus a bright arc that depletes
	/// as the cooldown completes. The ring vanishing = ready to pass. Hidden
	/// when not holding (a cooling non-holder has nothing to count down for).
	private const float RingRadius = Radius + 14f; // just outside the holder glow
	public override void _Draw()
	{
		if (Eliminated || !IsHolder || _passCooldown <= 0f)
		{
			return;
		}
		float frac = Mathf.Clamp(_passCooldown / PassCooldownSeconds, 0f, 1f);
		// Faint full-ring track so the countdown reads against a known total.
		DrawCircle(Vector2.Zero, RingRadius, new Color(0.6f, 0.8f, 1f, 0.22f), false, 2f, VisualOptions.Antialiased);
		// Bright depleting arc from the top, clockwise: full at cooldown start,
		// gone when the cooldown ends.
		float sweep = frac * Mathf.Tau;
		if (sweep > 0.02f)
		{
			DrawArc(Vector2.Zero, RingRadius, -Mathf.Pi / 2f, -Mathf.Pi / 2f + sweep, 48,
				new Color(0.5f, 0.82f, 1f, 0.9f), 3f, VisualOptions.Antialiased);
		}
	}

	/// True-circle containment: keep the contestant's disc inside the play
	/// circle — project back onto it and cancel the outward velocity so the
	/// body slides along the wall (the same feel the old chord colliders
	/// gave via MoveAndSlide).
	private void ContainToArena()
	{
		if (GetParent() is Arena arena)
		{
			arena.Contain(this, arena.InnerRadius - Radius);
		}
	}

	/// Hard guarantee: a contestant can never escape the arena or disappear.
	/// ContainToArena should already do this — the watchdog is the
	/// belt-and-braces net (solver glitches, NaN physics, visibility bugs):
	/// anything off-model is corrected and logged, so the sim self-heals
	/// instead of losing a player.
	private void ContainmentWatchdog()
	{
		Vector2 pos = GlobalPosition;

		if (float.IsNaN(pos.X) || float.IsNaN(pos.Y))
		{
			GD.PrintErr($"[watchdog] {PlayerName}: NaN position — resetting to arena centre");
			if (GetParent() is Arena arena)
			{
				GlobalPosition = arena.Bounds.GetCenter();
			}
			Velocity = Vector2.Zero;
			return;
		}

		if (GetParent() is Arena table)
		{
			// The arena is a true circle: ClampInside projects back onto it
			// exactly (ContainToArena already keeps everyone inside).
			Vector2 clamped = table.ClampInside(pos);
			if (clamped.DistanceSquaredTo(pos) > 0.01f)
			{
				GD.PrintErr($"[watchdog] {PlayerName}: escaped to {pos} — pulled back to {clamped}");
				GlobalPosition = clamped;
			}
		}

		if (!Visible)
		{
			GD.PrintErr($"[watchdog] {PlayerName}: disappeared — restoring visibility");
			Visible = true;
		}
	}

	// Mouse-follow (user): on mouse devices the contestant RUNS TOWARDS the
	// cursor and idles inside the dead zone. Keyboard stays as a fallback;
	// touch devices keep the stick (a touch would otherwise read as a mouse
	// position there). Gameplay only — the menu is untouched.
	private const float MouseDeadZone = 40f;
	private static readonly bool TouchDevice = DisplayServer.IsTouchscreenAvailable();

	private Vector2 HumanInput()
	{
		// Keyboard wins when it is used; then mouse-follow; stick last.
		Vector2 keyboard = Input.GetVector("move_left", "move_right", "move_up", "move_down");
		if (keyboard.LengthSquared() > 0.001f)
		{
			return keyboard;
		}
		if (!TouchDevice)
		{
			Vector2 toMouse = GetGlobalMousePosition() - GlobalPosition;
			if (toMouse.LengthSquared() > MouseDeadZone * MouseDeadZone)
			{
				return toMouse.Normalized();
			}
		}
		return TouchStick.Direction;
	}

	/// AI steering: decisions happen on a reaction-time cadence; movement
	/// persists between decisions so the contestant keeps running.
	private Vector2 RunAi(float dt)
	{
		// Countdown phase: the AI holds its spawn position while everyone
		// (the human especially) picks a spot (user).
		if (HoldPosition)
		{
			_lastDir = Vector2.Zero;
			return Vector2.Zero;
		}

		// The pass window is checked EVERY tick, but the sling fires after a
		// human reaction delay (~ReactionTime) — see TryPass. The carrier
		// kites, the charge builds, and the release waits for the bot to react.
		TryPass(dt);

		_aiThink -= dt;
		if (_aiThink > 0f)
		{
			return _lastDir;
		}
		_aiThink = Profile.ReactionTime * (float)GD.RandRange(0.7, 1.3);

		Vector2 dir = IsHolder ? FleeDirection() : SupportDirection();

		// Sample the hound's CURRENT spot for the NEXT decision beat: the
		// steering above used the previous beat's sample (human perception lag).
		if (Hound != null && GodotObject.IsInstanceValid(Hound))
		{
			_seenHoundPos = Hound.GlobalPosition;
			_seenHoundVel = Hound.Velocity;
			_seenHound = true;
		}

		if (Profile.Jitter > 0f)
		{
			dir += new Vector2((float)GD.RandRange(-1f, 1f), (float)GD.RandRange(-1f, 1f)) * Profile.Jitter;
		}

		_lastDir = dir.LengthSquared() > 0.001f ? dir.Normalized() : _lastDir;

		return _lastDir;
	}

	/// The carrier's skill moment, calculated (user): HOLD while kiting the
	/// hound — let its KAMEHAME-HAAA charge build — then RELEASE. The
	/// EMERGENCY release (time-to-bite <= ReleaseMargin — the hound is about
	/// to bite) fires IMMEDIATELY as a fast human reflex (no delay — a soft
	/// delay here insta-kills the bot). The PLANNED release (charge >=
	/// ReleaseCharge) fires after a SHORT reaction delay (ReactionTime *
	/// PlannedReactionScale, difficulty-scaled) — Hard stays F1-fast, Easy a
	/// touch slow. The panic roll happens ONCE per release window: a fumble
	/// freezes the carrier for FumbleTime — with the hound at margin distance,
	/// that is a bite.
	private void TryPass(float dt)
	{
		if (ForceHold)
		{
			return; // catch check: the carrier holds and kites, never passes.
		}
		if (!IsHolder || Hound == null)
		{
			return;
		}
		// Pass-skill cooldown (user): a cooling carrier CANNOT pass — it runs
		// and hopes the cooldown ends. No fumble/weak-pass state: the only
		// failure is the hound catching them while the ring closes.
		if (_passCooldown > 0f)
		{
			return;
		}
		// Panicked hesitation: the release was fumbled — frozen while the
		// hound eats the distance (this is how contestants get bitten).
		if (_fumble > 0f)
		{
			_fumble -= dt;
			return;
		}

		bool chargeReady = Hound.ChargeMultiplier >= ReleaseCharge;

		// Calculated release: how long until the hound reaches us at its
		// CURRENT (charged) closing speed?
		float biteRange = Felhound.Radius + Radius;
		float closing = Mathf.Max(60f, Hound.CurrentSpeed() - BaseSpeed * Profile.SpeedMult);
		float timeToBite = (GlobalPosition.DistanceTo(Hound.GlobalPosition) - biteRange) / closing;
		bool danger = timeToBite <= ReleaseMargin;

		if (!chargeReady && !danger)
		{
			// Window closed — cancel any pending sling; re-roll next window.
			_releaseRolled = false;
			_releasePending = false;
			return;
		}
		if (!_releaseRolled)
		{
			_releaseRolled = true;
			if ((float)GD.RandRange(0.0, 1.0) < Profile.PanicChance)
			{
				_fumble = FumbleTime;
				return;
			}
		}
		// EMERGENCY reflex (user): the hound is about to bite — a human reacts
		// FAST. Sling IMMEDIATELY (no reaction delay); a soft delay here is
		// what was insta-killing the bots.
		if (danger)
		{
			PassRequested?.Invoke(this);
			return;
		}
		// Planned (charge) sling: a SHORT human reaction delay (scaled down so
		// it lands in time) — Hard stays F1-fast, Easy still a touch slow.
		if (!_releasePending)
		{
			_releasePending = true;
			_releaseDelay = Profile.ReactionTime * PlannedReactionScale * (float)GD.RandRange(0.7, 1.3);
		}
		_releaseDelay -= dt;
		if (_releaseDelay <= 0f)
		{
			_releasePending = false;
			PassRequested?.Invoke(this);
		}
	}

	/// Carrier: run away from the hound, off the walls, and clear of rivals.
	/// While the hound closes in, KITE it (user): a tangential component
	/// makes the carrier run an ARC around the hound instead of a straight
	/// line — with the hound's drift, the chase becomes a loop around the
	/// carrier, letting the stone's charge build. The circle direction is
	/// fixed per hold (picked toward the arena centre) so it never jitters.
	private Vector2 FleeDirection()
	{
		Vector2 dir = Vector2.Zero;

		if (Hound != null)
		{
			// Flee from where the hound is heading (it seeks us), not just
			// where it is. Human perception (user): use the LAST-seen spot
			// (sampled one decision-beat earlier), not the live position — the
			// bot reacts to slightly stale info. Falls back to live on the
			// first beat (no sample yet).
			Vector2 seenPos = _seenHound ? _seenHoundPos : Hound.GlobalPosition;
			Vector2 seenVel = _seenHound ? _seenHoundVel : Hound.Velocity;
			Vector2 houndFuture = seenPos + seenVel * 0.35f;
			Vector2 away = (GlobalPosition - houndFuture).Normalized();
			dir += away * 2f;

			if (GlobalPosition.DistanceTo(Hound.GlobalPosition) < KiteRadius)
			{
				// Tangential: perpendicular to the away-vector in our fixed
				// circle direction — the circling component. (Kite trigger uses
				// the LIVE distance so kiting stays reliable.)
				dir += new Vector2(-away.Y, away.X) * (_kiteSign * KiteWeight);
			}
		}

		dir += WallAvoidance() * 1.5f;
		dir += Separation() * 0.8f;
		return dir;
	}

	/// Choose the kite circle direction: the tangent (perpendicular to the
	/// hound) that heads more toward the arena centre, so the circling stays
	/// off the walls. Fixed for the whole hold.
	private void PickKiteDirection()
	{
		_kiteSign = 1f;
		if (Hound == null)
		{
			return;
		}
		Vector2 away = GlobalPosition - Hound.GlobalPosition;
		if (away.LengthSquared() < 1f)
		{
			return;
		}
		Vector2 tangent = new Vector2(-away.Y, away.X).Normalized();
		if (GetParent() is Arena arena)
		{
			Vector2 toCenter = arena.Bounds.GetCenter() - GlobalPosition;
			if (toCenter.LengthSquared() > 1f)
			{
				_kiteSign = tangent.Dot(toCenter) >= 0f ? 1f : -1f;
			}
		}
	}

	/// Non-carrier: stay safe, but hover near the carrier so we remain a
	/// sensible receiving option (and keep the game flowing).
	private Vector2 SupportDirection()
	{
		Vector2 dir = Vector2.Zero;
		Player? carrier = FindCarrier();

		if (Hound != null && GlobalPosition.DistanceTo(Hound.GlobalPosition) < SafeDistance)
		{
			dir += (GlobalPosition - Hound.GlobalPosition).Normalized() * 2f;
		}
		else if (carrier != null)
		{
			Vector2 toCarrier = carrier.GlobalPosition - GlobalPosition;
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

		dir += WallAvoidance() * 1.5f;
		dir += Separation() * 0.8f;
		return dir;
	}

	private Player? FindCarrier()
	{
		foreach (Player other in Others)
		{
			if (other.IsHolder && !other.Eliminated)
			{
				return other;
			}
		}
		return null;
	}

	/// Steer back inside the arena when close to the (true-circle) wall.
	private Vector2 WallAvoidance()
	{
		if (GetParent() is not Arena arena)
		{
			return Vector2.Zero;
		}
		// Distance from the body's centre to the wall, along the radius.
		float wallDistance = arena.InnerRadius - GlobalPosition.DistanceTo(arena.Center);
		if (wallDistance >= WallMargin)
		{
			return Vector2.Zero;
		}
		Vector2 toCenter = arena.Center - GlobalPosition;
		float len = toCenter.Length();
		if (len < 0.001f)
		{
			return Vector2.Zero; // at the centre: nowhere to steer to
		}
		// Stronger the closer to the wall (same ramp as the old face loop).
		float strength = 1f - Mathf.Clamp(wallDistance, 0f, WallMargin) / WallMargin;
		return toCenter / len * strength;
	}

	/// Push away from crowded rivals (keeps receiving options spread out).
	private Vector2 Separation()
	{
		Vector2 dir = Vector2.Zero;
		foreach (Player other in Others)
		{
			if (other.Eliminated || other == this)
			{
				continue;
			}
			Vector2 away = GlobalPosition - other.GlobalPosition;
			float dist = away.Length();
			if (dist > 0.1f && dist < SeparationDistance)
			{
				dir += away.Normalized() * (1f - dist / SeparationDistance);
			}
		}
		return dir;
	}
}
