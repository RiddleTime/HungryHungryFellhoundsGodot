using Godot;

/// A single marble: top-down rigid body (no gravity), damped, slightly bouncy.
public partial class Marble : RigidBody2D
{
	public const float Radius = 14f;

	/// Set when a fellhound has grabbed this marble (excluded from AI/targeting).
	public bool Claimed { get; set; }

	private static readonly Color[] Palette =
	{
		new Color("#e74c3c"), new Color("#f1c40f"), new Color("#2ecc71"),
		new Color("#3498db"), new Color("#9b59b6"), new Color("#e67e22"),
		new Color("#1abc9c"), new Color("#fd79a8"),
	};

	public override void _Ready()
	{
		AddToGroup("marbles");
		GravityScale = 0f; // top-down game
		LinearDamp = 0.45f;
		PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.08f, Bounce = 0.35f };
		// Continuous collision detection: pile-up impulses can spike velocities;
		// CCD stops fast marbles from tunnelling through the thin walls
		// (especially on slow devices with long physics steps).
		ContinuousCd = RigidBody2D.CcdMode.CastShape;

		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });

		// Placeholder visual: filled circle polygon, random palette colour.
		var polygon = new Polygon2D
		{
			Color = Palette[GD.RandRange(0, Palette.Length - 1)],
			Polygon = CirclePoints(Radius, 16),
		};
		AddChild(polygon);

		// Small highlight dot so spin/motion is readable later.
		var highlight = CirclePoints(Radius * 0.35f, 10);
		var offset = new Vector2(-Radius * 0.3f, -Radius * 0.3f);
		for (int i = 0; i < highlight.Length; i++)
		{
			highlight[i] += offset;
		}
		AddChild(new Polygon2D
		{
			Color = new Color(1, 1, 1, 0.55f),
			Polygon = highlight,
		});
	}

	private static Vector2[] CirclePoints(float radius, int segments)
	{
		var points = new Vector2[segments];
		for (int i = 0; i < segments; i++)
		{
			float angle = Mathf.Tau * i / segments;
			points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
		}
		return points;
	}
}