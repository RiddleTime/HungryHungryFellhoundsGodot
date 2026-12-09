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
	public bool Eliminated { get; private set; }

	/// Main freezes simulation during the menu / round intro.
	public bool SimEnabled { get; set; }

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

	private Vector2 _lastDir = Vector2.Right;
	private float _aiThink;
	private float _flash;
	private int _dbgPrints;
	private Polygon2D _body = null!;
	private Polygon2D _holderGlow = null!;

	/// Bite feedback: brief red flash on the victim (visual only).
	public void Flash() => _flash = 0.35f;

	public void Setup(string name, Color color, bool isHuman, AiProfile profile)
	{
		PlayerName = name;
		PlayerColor = color;
		IsHuman = isHuman;
		Profile = profile;

		// CharacterBody2D has no built-in shape: MoveAndSlide only collides
		// (with the arena walls) when a shape child exists.
		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });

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
		_holderGlow = new Polygon2D
		{
			Color = new Color(0.95f, 0.55f, 0.15f, 0.35f),
			Polygon = CirclePoints(Radius + 10f, 20),
			Visible = false,
		};
		AddChild(_holderGlow);

		_body = new Polygon2D { Color = PlayerColor, Polygon = CirclePoints(Radius, 18) };
		AddChild(_body);

		// Nose marker shows facing/movement direction.
		AddChild(new Polygon2D
		{
			Color = PlayerColor.Lightened(0.4f),
			Polygon = CirclePoints(7f, 10, new Vector2(Radius - 4f, 0f)),
		});
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Eliminated || !SimEnabled)
		{
			Velocity = Vector2.Zero;
			return;
		}

		float dt = (float)delta;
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
			_body.Modulate = Colors.White.Lerp(Colors.Red, Mathf.Clamp(_flash / 0.35f, 0f, 1f));
		}
		else
		{
			_body.Modulate = Colors.White;
		}
	}

	/// Hard guarantee: a contestant can never escape the arena or disappear.
	/// Walls should already do this — the watchdog is the belt-and-braces net
	/// (solver glitches, NaN physics, visibility bugs): anything off-model is
	/// corrected and logged, so the sim self-heals instead of losing a player.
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
			Rect2 bounds = table.Bounds;
			Vector2 clamped = pos;
			bool escaped = false;
			if (clamped.X < bounds.Position.X) { clamped.X = bounds.Position.X; escaped = true; }
			if (clamped.X > bounds.End.X) { clamped.X = bounds.End.X; escaped = true; }
			if (clamped.Y < bounds.Position.Y) { clamped.Y = bounds.Position.Y; escaped = true; }
			if (clamped.Y > bounds.End.Y) { clamped.Y = bounds.End.Y; escaped = true; }
			if (escaped)
			{
				GD.PrintErr($"[watchdog] {PlayerName}: escaped to {pos} — clamped back to {clamped}");
				GlobalPosition = clamped;
			}
		}

		if (!Visible)
		{
			GD.PrintErr($"[watchdog] {PlayerName}: disappeared — restoring visibility");
			Visible = true;
		}
	}

	private static Vector2 HumanInput()
	{
		// Keyboard wins when it is used; otherwise the touch joystick drives.
		Vector2 keyboard = Input.GetVector("move_left", "move_right", "move_up", "move_down");
		return keyboard.LengthSquared() > 0.001f ? keyboard : TouchStick.Direction;
	}

	/// AI steering: decisions happen on a reaction-time cadence; movement
	/// persists between decisions so the contestant keeps running.
	private Vector2 RunAi(float dt)
	{
		_aiThink -= dt;
		if (_aiThink > 0f)
		{
			return _lastDir;
		}
		_aiThink = Profile.ReactionTime * (float)GD.RandRange(0.7, 1.3);

		Vector2 dir = IsHolder ? FleeDirection() : SupportDirection();

		if (Profile.Jitter > 0f)
		{
			dir += new Vector2((float)GD.RandRange(-1f, 1f), (float)GD.RandRange(-1f, 1f)) * Profile.Jitter;
		}

		_lastDir = dir.LengthSquared() > 0.001f ? dir.Normalized() : _lastDir;

		// The carrier's skill moment: pass when the hound is close enough.
		// Panic check: weak AI sometimes freezes and skips the pass — that
		// fumble is how contestants get bitten.
		if (IsHolder && Hound != null &&
			GlobalPosition.DistanceTo(Hound.GlobalPosition) <= Profile.PassThreshold)
		{
			if ((float)GD.RandRange(0.0, 1.0) >= Profile.PanicChance)
			{
				PassRequested?.Invoke(this);
			}
		}

		return _lastDir;
	}

	/// Carrier: run away from the hound, off the walls, and clear of rivals.
	private Vector2 FleeDirection()
	{
		Vector2 dir = Vector2.Zero;

		if (Hound != null)
		{
			// Flee from where the hound is heading (it seeks us), not just where it is.
			Vector2 houndFuture = Hound.GlobalPosition + Hound.Velocity * 0.35f;
			dir += (GlobalPosition - houndFuture).Normalized() * 2f;
		}

		dir += WallAvoidance() * 1.5f;
		dir += Separation() * 0.8f;
		return dir;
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

	/// Steer back inside the arena when close to a wall.
	private Vector2 WallAvoidance()
	{
		if (GetParent() is not Arena arena)
		{
			return Vector2.Zero;
		}
		Rect2 bounds = arena.Bounds;
		Vector2 dir = Vector2.Zero;
		if (GlobalPosition.X < bounds.Position.X + WallMargin) dir.X += 1f;
		if (GlobalPosition.X > bounds.End.X - WallMargin) dir.X -= 1f;
		if (GlobalPosition.Y < bounds.Position.Y + WallMargin) dir.Y += 1f;
		if (GlobalPosition.Y > bounds.End.Y - WallMargin) dir.Y -= 1f;
		return dir;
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
