using Godot;
using System.Collections.Generic;

/// The play table: floor visual + static walls + bounds used for spawning and checks.
/// The floor/wall palette rotates per round (grass/ice/lava/dirt) like the
/// reference WC3 footage's arena variants — visual only, physics unchanged.
public partial class Arena : Node2D
{
	/// Inner playable area (walls sit just outside this rect).
	public Rect2 Bounds { get; } = new Rect2(140, 110, 1000, 500);

	private const float WallThickness = 14f;

	public static readonly (string Name, Color Floor, Color Wall)[] Variants =
	{
		("grass", new Color("#1e5631"), new Color("#5c3a21")),
		("ice", new Color("#6ea8cc"), new Color("#3f6486")),
		("lava", new Color("#a83a1a"), new Color("#40201a")),
		("dirt", new Color("#8a5a3a"), new Color("#4f3524")),
	};

	/// Name of the currently applied variant (shown in the HUD round label).
	public string CurrentVariantName { get; private set; } = Variants[0].Name;

	private ColorRect _floor = null!;
	private readonly List<ColorRect> _wallVisuals = new();

	public override void _Ready()
	{
		BuildFloor();
		BuildWalls();
	}

	/// Campaign pins one palette for a whole level (theme per rung).
	public int? PinnedVariant { get; set; }

	/// Rotate the arena palette (called per round); a pinned variant wins.
	public void ApplyVariant(int index)
	{
		int pick = PinnedVariant ?? index;
		var variant = Variants[Mathf.PosMod(pick, Variants.Length)];
		_floor.Color = variant.Floor;
		foreach (ColorRect wall in _wallVisuals)
		{
			wall.Color = variant.Wall;
		}
		CurrentVariantName = variant.Name;
	}

	private void BuildFloor()
	{
		_floor = new ColorRect
		{
			Color = Variants[0].Floor,
			Position = Bounds.Position,
			Size = Bounds.Size,
		};
		AddChild(_floor);
	}

	private void BuildWalls()
	{
		var body = new StaticBody2D { Name = "Walls" };
		AddChild(body);

		var rect = Bounds.Grow(WallThickness);
		AddWall(body, new Rect2(rect.Position, new Vector2(rect.Size.X, WallThickness)));                    // top
		AddWall(body, new Rect2(rect.Position with { Y = rect.End.Y }, new Vector2(rect.Size.X, WallThickness))); // bottom
		AddWall(body, new Rect2(rect.Position with { X = rect.Position.X }, new Vector2(WallThickness, rect.Size.Y))); // left
		AddWall(body, new Rect2(new Vector2(rect.End.X, rect.Position.Y), new Vector2(WallThickness, rect.Size.Y))); // right

		// Wall visuals follow the variant palette.
		AddWallVisual(new Rect2(rect.Position, new Vector2(rect.Size.X, WallThickness)));
		AddWallVisual(new Rect2(rect.Position with { Y = rect.End.Y }, new Vector2(rect.Size.X, WallThickness)));
		AddWallVisual(new Rect2(rect.Position with { X = rect.Position.X }, new Vector2(WallThickness, rect.Size.Y)));
		AddWallVisual(new Rect2(new Vector2(rect.End.X, rect.Position.Y), new Vector2(WallThickness, rect.Size.Y)));
	}

	private void AddWall(Node parent, Rect2 wall)
	{
		var shape = new RectangleShape2D { Size = wall.Size };
		parent.AddChild(new CollisionShape2D
		{
			Shape = shape,
			Position = wall.GetCenter(),
		});
	}

	private void AddWallVisual(Rect2 wall)
	{
		var rect = new ColorRect { Color = Variants[0].Wall, Position = wall.Position, Size = wall.Size };
		_wallVisuals.Add(rect);
		AddChild(rect);
	}
}