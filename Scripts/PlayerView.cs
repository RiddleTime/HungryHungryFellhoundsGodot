using Godot;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// A contestant VIEW: renders one movable contestant. All gameplay state
/// (position, velocity, lives, holder, eliminated, cooldowns, AI steering,
/// bite/blink feedback timers) lives in the simulation's SimPlayer; this node
/// only draws it — body blob, nose, name tag, holder glow, the countdown rings,
/// the bite flash, the departure echo, the facing and the marquee. Main syncs
/// its position each frame and routes human input through the simulation.
public partial class PlayerView : Node2D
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

	private CircleBlob _body = null!;
	private CircleBlob _holderGlow = null!;
	private Label _tag = null!;
	private float _tagTextWidth; // measured at build; 0 = tag not built
	private float _tagScrollX;   // marquee offset (only moves when over-long)
	private const float TagBoxWidth = 56f; // ~ the body's width
	private bool _ringWanted;    // whether any ring/echo visual was last drawn

	private const float RingRadius = Radius + 14f;      // pass ring
	private const float TpRingRadius = Radius + 24f;    // teleport ring

	public void BuildVisuals()
	{
		// Placeholder visuals: body blob + holder glow + nose + name tag.
		_holderGlow = new CircleBlob
		{
			Color = new Color(0.95f, 0.55f, 0.15f, 0.35f),
			Radius = Radius + 10f,
			Visible = false,
		};
		AddChild(_holderGlow);

		_body = new CircleBlob { Color = State.Color, Radius = Radius };
		AddChild(_body);

		AddChild(new CircleBlob
		{
			Color = State.Color.Lightened(0.4f),
			Radius = 7f,
			Offset = new Vector2(Radius - 4f, 0f),
		});

		// Floating name tag (user): a unique, QUIET marker above each
		// contestant — small shadowed text, no plate. The box caps the footprint
		// at ~the body's width; a longer name SCROLLS through it (marquee).
		var box = new Control
		{
			Size = new Vector2(TagBoxWidth, 14f),
			Position = new Vector2(-TagBoxWidth * 0.5f, -Radius - 28f),
			ClipContents = true,
		};
		AddChild(box);
		_tag = new Label
		{
			Text = State.Name.ToUpperInvariant(),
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
			_tag.HorizontalAlignment = HorizontalAlignment.Left;
			_tag.Size = new Vector2(_tagTextWidth, 14f);
			_tagScrollX = TagBoxWidth;
		}
		else
		{
			_tag.Size = box.Size;
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		// The view's visibility tracks the sim: eliminated contestants are
		// hidden (the checks' visibility invariant reads this).
		Visible = !State.Eliminated;
		if (State.Eliminated)
		{
			return;
		}

		// Ring/echo redraw gate (the _Draw caching lesson): Godot caches _Draw
		// output and moving the body never re-invokes it. Queue a redraw EVERY
		// frame while ANY ring or the echo is shown AND once when the last turns
		// off — otherwise a stale ring lingers after a bite / round reset / blink.
		bool wantsVisual = !State.Eliminated &&
			((State.IsHolder && State.PassCooldown > 0f) || State.TeleportCooldown > 0f || State.EchoTimer > 0f);
		if (wantsVisual != _ringWanted || wantsVisual)
		{
			_ringWanted = wantsVisual;
			QueueRedraw();
		}

		_holderGlow.Visible = State.IsHolder;

		if (State.LastSteer.LengthSquared() > 0.01f)
		{
			// Smooth facing (wrap-safe exponential approach) instead of snapping.
			float diff = Mathf.Wrap(State.LastSteer.Angle() - _body.Rotation, -Mathf.Pi, Mathf.Pi);
			_body.Rotation += diff * (1f - Mathf.Exp(-12f * dt));
		}

		// Bite flash decay (visual feedback on the victim; timer ticks in the sim).
		if (State.Flash > 0f)
		{
			_body.Color = State.Color * Colors.White.Lerp(Colors.Red, Mathf.Clamp(State.Flash / 0.35f, 0f, 1f));
		}
		else
		{
			_body.Color = State.Color;
		}

		// Marquee: an over-long name scrolls through the tag box.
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

	/// Countdown rings: the pass ring on the carrier (light blue, depletes) and
	/// the teleport ring on EVERYONE (violet). The departure echo is a fading,
	/// expanding ring at the spot the player blinked FROM. Hidden when eliminated.
	public override void _Draw()
	{
		if (State.Eliminated)
		{
			return;
		}

		if (State.IsHolder && State.PassCooldown > 0f)
		{
			float frac = Mathf.Clamp(State.PassCooldown / PassCooldownSeconds, 0f, 1f);
			DrawCircle(Vector2.Zero, RingRadius, new Color(0.6f, 0.8f, 1f, 0.22f), false, 2f, VisualOptions.Antialiased);
			float sweep = frac * Mathf.Tau;
			if (sweep > 0.02f)
			{
				DrawArc(Vector2.Zero, RingRadius, -Mathf.Pi / 2f, -Mathf.Pi / 2f + sweep, 48,
					new Color(0.5f, 0.82f, 1f, 0.9f), 3f, VisualOptions.Antialiased);
			}
		}

		if (State.TeleportCooldown > 0f)
		{
			float frac = Mathf.Clamp(State.TeleportCooldown / TeleportCooldownSeconds, 0f, 1f);
			DrawCircle(Vector2.Zero, TpRingRadius, new Color(0.7f, 0.55f, 0.95f, 0.2f), false, 2f, VisualOptions.Antialiased);
			float sweep = frac * Mathf.Tau;
			if (sweep > 0.02f)
			{
				DrawArc(Vector2.Zero, TpRingRadius, -Mathf.Pi / 2f, -Mathf.Pi / 2f + sweep, 48,
					new Color(0.72f, 0.5f, 0.95f, 0.85f), 3f, VisualOptions.Antialiased);
			}
		}

		if (State.EchoTimer > 0f)
		{
			float progress = 1f - State.EchoTimer / EchoTime; // 0 at the blink, 1 when gone
			Vector2 offset = State.EchoPos - GlobalPosition;
			float radius = Radius + 34f * progress;
			float alpha = 0.7f * (1f - progress);
			DrawCircle(offset, radius, new Color(0.72f, 0.5f, 0.95f, alpha), false, 3f, VisualOptions.Antialiased);
		}
	}
}
