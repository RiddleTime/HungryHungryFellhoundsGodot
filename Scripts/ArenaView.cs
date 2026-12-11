using Godot;

namespace HungryHungryFellhounds;

/// The arena VIEW: draws the true-circle play area + the hound-only band. All
/// geometry lives in the simulation's SimArena (this node only renders it and
/// owns the per-round palette). The eventual 3D conversion flips this to a 3D
/// floor/wall mesh; nothing here carries gameplay math.
///
/// A TRUE CIRCLE arena PLUS a hound-only band beyond the walls: an outer circle
/// (inner radius + HoundBand) that only the felhound may enter. Both circles are
/// drawn as layered filled circles, so the arena is a mathematically true circle
/// at any window size. The floor/wall palette rotates per round (grass/ice/lava/
/// dirt) — visual only.
public partial class ArenaView : Node2D
{
	private readonly SimArena _arena;

	public ArenaView(SimArena arena)
	{
		_arena = arena;
		VisualOptions.Changed += QueueRedraw;
	}

	private const float WallThickness = 14f;

	public Rect2 Bounds => _arena.Bounds;
	public Vector2 Center => _arena.Center;
	public float InnerRadius => _arena.InnerRadius;
	public float OuterRadius => _arena.OuterRadius;

	public static readonly (string Name, Color Floor, Color Wall)[] Variants =
	{
		("grass", new Color("#1e5631"), new Color("#5c3a21")),
		("ice", new Color("#6ea8cc"), new Color("#3f6486")),
		("lava", new Color("#a83a1a"), new Color("#40201a")),
		("dirt", new Color("#8a5a3a"), new Color("#4f3524")),
	};

	/// Name of the currently applied variant (shown in the HUD round label).
	public string CurrentVariantName { get; private set; } = Variants[0].Name;

	private Color _outerWallColor;
	private Color _outerFloorColor;
	private Color _wallColor;
	private Color _floorColor;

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

	public override void _Draw()
	{
		// Four layered filled circles, outermost first — each smaller circle
		// paints over the larger one, leaving clean true-circle rings: outer
		// wall band, hound-only floor, inner wall band, play floor.
		bool aa = VisualOptions.Antialiased;
		DrawCircle(Center, OuterRadius + WallThickness, _outerWallColor, true, -1f, aa);
		DrawCircle(Center, OuterRadius, _outerFloorColor, true, -1f, aa);
		DrawCircle(Center, InnerRadius + WallThickness, _wallColor, true, -1f, aa);
		DrawCircle(Center, InnerRadius, _floorColor, true, -1f, aa);
	}
}
