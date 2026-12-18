using Godot;

namespace HungryHungryFellhounds;

/// The arena VIEW (Phase 3a — 3D): the true-circle play area + the hound-only
/// band, rendered as flat floor discs + wall torus rings. All geometry lives in
/// the simulation's SimArena (this node only renders it and owns the per-round
/// palette). Nothing here carries gameplay math.
///
/// Layout (world units = sim px):
/// - outer floor disc (radius OuterRadius, darkened floor) sits 1 below the
///   inner floor (radius InnerRadius) — layered, no z-fighting;
/// - wall rings: torus at InnerRadius and OuterRadius, protruding above the
///   floors (the hound-only band beyond the inner wall is preserved).
/// The floor/wall palette rotates per round (grass/ice/lava/dirt) — visual
/// only, applied as material colour swaps.
public partial class ArenaView : Node3D
{
	private readonly SimArena _arena;

	public ArenaView(SimArena arena)
	{
		_arena = arena;
		BuildGeometry();
		ApplyVariant(0);
	}

	private const float WallThickness = 14f;

	private Rect2 Bounds => _arena.Bounds;
	private Vector2 Center => _arena.Center;
	private float InnerRadius => _arena.InnerRadius;
	private float OuterRadius => _arena.OuterRadius;

	private static readonly (string Name, Color Floor, Color Wall)[] Variants =
	{
		("grass", new Color("#1e5631"), new Color("#5c3a21")),
		("ice", new Color("#6ea8cc"), new Color("#3f6486")),
		("lava", new Color("#a83a1a"), new Color("#40201a")),
		("dirt", new Color("#8a5a3a"), new Color("#4f3524")),
	};

	/// Name of the currently applied variant (shown in the HUD round label).
	public string CurrentVariantName { get; private set; } = Variants[0].Name;

	private StandardMaterial3D _outerWall = null!;
	private StandardMaterial3D _outerFloor = null!;
	private StandardMaterial3D _innerWall = null!;
	private StandardMaterial3D _innerFloor = null!;

	/// Campaign pins one palette for a whole level (theme per rung).
	public int? PinnedVariant { get; set; }

	/// Rotate the arena palette (called per round); a pinned variant wins.
	public void ApplyVariant(int index)
	{
		int pick = PinnedVariant ?? index;
		var variant = Variants[Mathf.PosMod(pick, Variants.Length)];
		_innerFloor.AlbedoColor = variant.Floor;
		_outerFloor.AlbedoColor = variant.Floor.Darkened(0.45f);
		_innerWall.AlbedoColor = variant.Wall;
		_outerWall.AlbedoColor = variant.Wall.Darkened(0.45f);
		CurrentVariantName = variant.Name;
	}

	private void BuildGeometry()
	{
		_outerWall = MakeMaterial();
		_outerFloor = MakeMaterial();
		_innerWall = MakeMaterial();
		_innerFloor = MakeMaterial();

		// Outer floor (hound-only band): radius OuterRadius, top face 1 below
		// the inner floor's top face (layered, no z-fighting).
		var outerFloor = new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = OuterRadius, BottomRadius = OuterRadius, Height = 4f, RadialSegments = 64 },
			MaterialOverride = _outerFloor,
			Position = ViewSpace.World(Center, -3f),
		};
		AddChild(outerFloor);

		// Play floor: radius InnerRadius, top face at y=0.
		var innerFloor = new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = InnerRadius, BottomRadius = InnerRadius, Height = 4f, RadialSegments = 64 },
			MaterialOverride = _innerFloor,
			Position = ViewSpace.World(Center, -2f),
		};
		AddChild(innerFloor);

		// Wall rings: torus tubes at both circle edges, protruding above the
		// floors (the wall reads as a raised rim from the 3/4 camera).
		// `Rings` = slices around the major circle (the visible circular edge);
		// `RingSegments` = the tube cross-section.
		AddChild(new MeshInstance3D
		{
			Mesh = new TorusMesh
			{
				InnerRadius = InnerRadius - WallThickness * 0.5f,
				OuterRadius = InnerRadius + WallThickness * 0.5f,
				Rings = 64,
				RingSegments = 16,
			},
			MaterialOverride = _innerWall,
			Position = ViewSpace.World(Center, WallThickness * 0.5f),
		});
		AddChild(new MeshInstance3D
		{
			Mesh = new TorusMesh
			{
				InnerRadius = OuterRadius - WallThickness * 0.5f,
				OuterRadius = OuterRadius + WallThickness * 0.5f,
				Rings = 64,
				RingSegments = 16,
			},
			MaterialOverride = _outerWall,
			Position = ViewSpace.World(Center, WallThickness * 0.5f),
		});
	}

	private static StandardMaterial3D MakeMaterial() => new StandardMaterial3D { Roughness = 1f };
}
