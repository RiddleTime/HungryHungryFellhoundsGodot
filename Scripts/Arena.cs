using Godot;

/// The play table: floor visual + static walls + bounds used for spawning and checks.
public partial class Arena : Node2D
{
	/// Inner playable area (walls sit just outside this rect).
	public Rect2 Bounds { get; } = new Rect2(140, 110, 1000, 500);

	private const float WallThickness = 14f;

	public override void _Ready()
	{
		BuildFloor();
		BuildWalls();
	}

	private void BuildFloor()
	{
		AddChild(new ColorRect
		{
			Color = new Color("#1e5631"), // felt green
			Position = Bounds.Position,
			Size = Bounds.Size,
		});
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

		// Wall visuals (dark wood-ish border).
		var wallColor = new Color("#5c3a21");
		AddWallVisual(new Rect2(rect.Position, new Vector2(rect.Size.X, WallThickness)), wallColor);
		AddWallVisual(new Rect2(rect.Position with { Y = rect.End.Y }, new Vector2(rect.Size.X, WallThickness)), wallColor);
		AddWallVisual(new Rect2(rect.Position with { X = rect.Position.X }, new Vector2(WallThickness, rect.Size.Y)), wallColor);
		AddWallVisual(new Rect2(new Vector2(rect.End.X, rect.Position.Y), new Vector2(WallThickness, rect.Size.Y)), wallColor);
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

	private void AddWallVisual(Rect2 wall, Color color)
	{
		AddChild(new ColorRect { Color = color, Position = wall.Position, Size = wall.Size });
	}
}