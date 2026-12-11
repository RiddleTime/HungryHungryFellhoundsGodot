using Godot;

namespace HungryHungryFellhounds;

/// The play table: a TRUE CIRCLE arena PLUS a hound-only band beyond the
/// walls: an outer circle (inner radius + HoundBand) that only the felhound
/// may enter — players are contained by the inner circle. Both circles are
/// drawn as layered filled circles (_Draw + DrawCircle), so the arena is a
/// mathematically true circle at any window size — no polygon chords
/// anywhere. Containment is exact too: radial distance tests and projection
/// (see Contain), not chord colliders. The circle is the largest one that
/// fits the bounds (radius = half the rect's short side), centred in it.
/// The floor/wall palette rotates per round (grass/ice/lava/dirt) like the
/// reference WC3 footage's arena variants — visual only, physics unchanged.
public partial class Arena : Node2D
{
	/// Reference rect: the circle is the largest one that fits it, centred
	/// inside (radius = half the rect's short side). Checks, spawn sampling
	/// and the watchdog use it as the containment reference for PLAYERS; the
	/// hound is judged against the outer circle instead. The height is the
	/// window-fit budget: 560 keeps the outer circle + wall bands (y 6..714)
	/// inside the 720px-tall window with margins.
	public Rect2 Bounds { get; } = new Rect2(140, 80, 1000, 560);

	private const float WallThickness = 14f;
	/// How far beyond the inner walls the hound may roam (user: "just
	/// slightly"): the visible dark band between the two circles. Players
	/// can never enter it; the hound is stopped by the outer circle.
	public const float HoundBand = 60f;

	/// Arena centre — the common centre of both true circles.
	public Vector2 Center => Bounds.GetCenter();

	/// Radius of the inner true circle: the players' play area (each body's
	/// own radius is subtracted at its containment site — see Player /
	/// Felhound ContainToArena).
	public float InnerRadius { get; }

	/// Radius of the outer true circle — the hound-only band's limit.
	public float OuterRadius { get; }

	/// Radius of the largest circle fully inside the arena: exactly the
	/// play circle now that the walls are true circles (spawn rings derive
	/// from it).
	public float InscribedRadius => InnerRadius;

	public static readonly (string Name, Color Floor, Color Wall)[] Variants =
	{
		("grass", new Color("#1e5631"), new Color("#5c3a21")),
		("ice", new Color("#6ea8cc"), new Color("#3f6486")),
		("lava", new Color("#a83a1a"), new Color("#40201a")),
		("dirt", new Color("#8a5a3a"), new Color("#4f3524")),
	};

	/// Name of the currently applied variant (shown in the HUD round label).
	public string CurrentVariantName { get; private set; } = Variants[0].Name;

	// Colours of the four drawn rings (the currently applied variant).
	private Color _outerWallColor;
	private Color _outerFloorColor;
	private Color _wallColor;
	private Color _floorColor;

	public Arena()
	{
		InnerRadius = Mathf.Min(Bounds.Size.X, Bounds.Size.Y) * 0.5f;
		OuterRadius = InnerRadius + HoundBand;
		ApplyVariant(0);
		VisualOptions.Changed += QueueRedraw;
	}

	public override void _ExitTree()
	{
		VisualOptions.Changed -= QueueRedraw;
	}

	/// Campaign pins one palette for a whole level (theme per rung).
	public int? PinnedVariant { get; set; }

	/// Rotate the arena palette (called per round); a pinned variant wins.
	public void ApplyVariant(int index)
	{
		int pick = PinnedVariant ?? index;
		var variant = Variants[Mathf.PosMod(pick, Variants.Length)];
		_floorColor = variant.Floor;
		_outerFloorColor = variant.Floor.Darkened(0.45f);
		_wallColor = variant.Wall;
		_outerWallColor = variant.Wall.Darkened(0.45f);
		CurrentVariantName = variant.Name;
		QueueRedraw();
	}

	/// True when `point` sits inside the play circle with at least `margin`
	/// clearance from the wall (a negative margin allows slack outside it).
	public bool IsInside(Vector2 point, float margin = 0f) =>
		point.DistanceTo(Center) <= InnerRadius - margin;

	/// True when `point` sits inside the OUTER circle — the hound-only
	/// band's limit — with at least `margin` clearance.
	public bool IsInsideOuter(Vector2 point, float margin = 0f) =>
		point.DistanceTo(Center) <= OuterRadius - margin;

	/// Pull `point` back inside the play circle (exact radial projection).
	/// A last-resort net — Contain does the real job for moving bodies.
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

	/// True-circle containment for a moving body — call after MoveAndSlide:
	/// if the body's centre is farther than `limit` from the arena centre,
	/// project it back onto the circle and cancel the outward velocity
	/// component, so it slides along the wall (the old chord colliders did
	/// the same via the solver — no bounce was ever added).
	public void Contain(CharacterBody2D body, float limit)
	{
		Vector2 offset = body.GlobalPosition - Center;
		float distSq = offset.LengthSquared();
		if (!(distSq > limit * limit))
		{
			return; // inside (or NaN — the watchdog owns NaN recovery)
		}
		Vector2 normal = offset / Mathf.Sqrt(distSq);
		body.GlobalPosition = Center + normal * limit;
		float outward = body.Velocity.Dot(normal);
		if (outward > 0f)
		{
			body.Velocity -= normal * outward;
		}
	}

	public override void _Draw()
	{
		// Four layered filled circles, outermost first — each smaller
		// circle paints over the larger one, leaving clean true-circle
		// rings: outer wall band, hound-only floor, inner wall band, play
		// floor. The 2D rasteriser runs the draw commands at the current
		// canvas scale, so the circles stay crisp at any window size.
		// `antialiased` adds edge feathers when the option is on.
		bool aa = VisualOptions.Antialiased;
		DrawCircle(Center, OuterRadius + WallThickness, _outerWallColor, true, -1f, aa);
		DrawCircle(Center, OuterRadius, _outerFloorColor, true, -1f, aa);
		DrawCircle(Center, InnerRadius + WallThickness, _wallColor, true, -1f, aa);
		DrawCircle(Center, InnerRadius, _floorColor, true, -1f, aa);
	}
}