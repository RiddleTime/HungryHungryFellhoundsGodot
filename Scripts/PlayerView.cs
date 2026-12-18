using Godot;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// A contestant VIEW (Phase 3a — 3D): renders one movable contestant. All
/// gameplay state (position, velocity, lives, holder, eliminated, cooldowns,
/// AI steering, bite/blink feedback timers) lives in the simulation's
/// SimPlayer; this node only renders it. Main/AppFlow syncs its world
/// position each frame; the view owns the facing, the bite flash, the holder
/// glow and the countdown rings.
///
/// Geometry: capsule body + nose sphere under a facing root (yaw = -sim
/// heading), a translucent holder glow, a floating Label3D name tag, and
/// three Ring3D cooldown rings (pass / teleport / departure echo) with the
/// SAME sweep-depletion readability as the 2D build.
public partial class PlayerView : Node3D
{
	public const float Radius = MatchSimulation.PlayerRadius;

	/// The simulation state this view renders.
	public SimPlayer State { get; set; } = null!;

	// Pass-throughs the HUD reads (backed by the sim state).
	public string PlayerName => State.Name;
	public Color PlayerColor => State.Color;
	public bool IsHuman => State.IsHuman;
	public int Lives => State.Lives;
	public bool IsHolder => State.IsHolder;
	public bool Eliminated => State.Eliminated;

	/// Hidden while the menu is up (AppFlow toggles this so the frozen match
	/// entities don't clutter the attract chase).
	public bool MenuHidden { get; set; }

	// Body layout (world units): the capsule stands on the floor; the facing
	// root carries the yaw so the nose points along the steer direction.
	private const float BodyHeight = 44f; // capsule total height (>= 2 x radius)
	private const float BodyCentre = BodyHeight * 0.5f;

	private Node3D _facingRoot = null!;
	private MeshInstance3D _body = null!;
	private StandardMaterial3D _bodyMaterial = null!;
	private MeshInstance3D _holderGlow = null!;
	private Label3D _tag = null!;

	private Ring3D _passRing = null!;
	private Ring3D _tpRing = null!;
	private Ring3D _echoRing = null!;

	private float _yaw; // smoothed facing (radians, sim convention)

	public void BuildVisuals()
	{
		// Translucent holder glow around the body (shown while carrying).
		_holderGlow = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Radius + 10f, Height = (Radius + 10f) * 2f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.95f, 0.55f, 0.15f, 0.35f),
				Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			},
			Visible = false,
			Position = new Vector3(0f, BodyCentre, 0f),
		};
		AddChild(_holderGlow);

		// Capsule body + nose under the facing root.
		_facingRoot = new Node3D { Name = "FacingRoot" };
		AddChild(_facingRoot);
		_bodyMaterial = new StandardMaterial3D { AlbedoColor = State.Color, Roughness = 0.8f };
		_body = new MeshInstance3D
		{
			Mesh = new CapsuleMesh { Radius = Radius, Height = BodyHeight, RadialSegments = 24, Rings = 6 },
			MaterialOverride = _bodyMaterial,
			Position = new Vector3(0f, BodyCentre, 0f),
		};
		_facingRoot.AddChild(_body);
		_facingRoot.AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 7f, Height = 14f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = State.Color.Lightened(0.4f),
				Roughness = 0.8f,
			},
			Position = new Vector3(Radius - 4f, BodyCentre, 0f),
		});

		// Floating name tag: a billboarded Label3D above the body. (The 2D
		// marquee scrolling is deferred — the roster names are all short;
		// the polish pass can revisit.)
		_tag = new Label3D
		{
			Text = State.Name.ToUpperInvariant(),
			FontSize = 32,
			PixelSize = 0.45f,
			Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
			NoDepthTest = true,
			Modulate = new Color(1f, 1f, 1f, 0.85f),
			OutlineSize = 4,
			OutlineModulate = new Color(0f, 0f, 0f, 0.7f),
			Position = new Vector3(0f, BodyHeight + 18f, 0f),
		};
		AddChild(_tag);

		// Countdown rings: pass (light blue) / teleport (violet) / echo.
		_passRing = new Ring3D { Position = new Vector3(0f, 1.5f, 0f) };
		AddChild(_passRing);
		_tpRing = new Ring3D { Position = new Vector3(0f, 1f, 0f) };
		AddChild(_tpRing);
		_echoRing = new Ring3D { Visible = false };
		AddChild(_echoRing);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		// The view's visibility tracks the sim: eliminated contestants are
		// hidden (the checks' visibility invariant reads this); the menu hides
		// all of them while the attract chase plays.
		Visible = !State.Eliminated && !MenuHidden;
		if (State.Eliminated || MenuHidden)
		{
			return;
		}

		_holderGlow.Visible = State.IsHolder;

		if (State.LastSteer.LengthSquared() > 0.01f)
		{
			// Smooth facing (wrap-safe exponential approach) instead of snapping.
			float diff = Mathf.Wrap(State.LastSteer.Angle() - _yaw, -Mathf.Pi, Mathf.Pi);
			_yaw += diff * (1f - Mathf.Exp(-12f * dt));
			ViewSpace.SetYaw(_facingRoot, _yaw);
		}

		// Bite flash decay (visual feedback on the victim; timer ticks in the sim).
		_bodyMaterial.AlbedoColor = State.Flash > 0f
			? State.Color * Colors.White.Lerp(Colors.Red, Mathf.Clamp(State.Flash / BiteFlashSeconds, 0f, 1f))
			: State.Color;

		UpdateRings();
	}

	/// Countdown rings: the pass ring on the carrier (light blue, depletes),
	/// the teleport ring on EVERYONE (violet), and the fading departure echo
	/// at the spot the player blinked FROM.
	private void UpdateRings()
	{
		if (State.IsHolder && State.PassCooldown > 0f)
		{
			float frac = Mathf.Clamp(State.PassCooldown / PassCooldownSeconds, 0f, 1f);
			_passRing.Update(Radius + 14f, frac, new Color(0.5f, 0.82f, 1f), 0.9f);
		}
		else
		{
			_passRing.Update(0f, 0f, Colors.Transparent, 0f);
		}

		if (State.TeleportCooldown > 0f)
		{
			float frac = Mathf.Clamp(State.TeleportCooldown / TeleportCooldownSeconds, 0f, 1f);
			_tpRing.Update(Radius + 24f, frac, new Color(0.72f, 0.5f, 0.95f), 0.85f);
		}
		else
		{
			_tpRing.Update(0f, 0f, Colors.Transparent, 0f);
		}

		if (State.EchoTimer > 0f)
		{
			float progress = 1f - State.EchoTimer / EchoTime; // 0 at the blink, 1 when gone
			Vector3 offset = ViewSpace.World(State.EchoPos - State.Position);
			_echoRing.Position = offset + new Vector3(0f, 1.2f, 0f);
			_echoRing.Update(Radius + 34f * progress, 1f,
				new Color(0.72f, 0.5f, 0.95f), 0.7f * (1f - progress));
		}
		else
		{
			_echoRing.Update(0f, 0f, Colors.Transparent, 0f);
		}
	}
}
