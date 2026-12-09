using Godot;
using System.Collections.Generic;

/// The play table: a CIRCULAR arena (a 48-segment polygon — visually a true
/// circle) PLUS a hound-only band beyond the walls: an outer circle (inner
/// radius + HoundBand) that only the felhound may enter — players are walled
/// into the inner circle. Floor visual + static walls + the bounds rect used
/// for spawning and checks. The circle is the largest one that fits the
/// bounds (radius = half the rect's short side), centred in it. The
/// floor/wall palette rotates per round (grass/ice/lava/dirt) like the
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

	/// Collision layer bit: the INNER walls — the players' boundary. Players
	/// mask these + each other; the hound does NOT mask them (it passes
	/// through into the band). See Player.Setup / Felhound._Ready.
	public const uint InnerWallLayer = 1;
	/// Collision layer bit: the OUTER walls — the hound-only band's limit.
	/// Only the hound masks these.
	public const uint OuterWallLayer = 8;

	private const float WallThickness = 14f;
	/// How far beyond the inner walls the hound may roam (user: "just
	/// slightly"): the visible dark band between the two circles. Players
	/// can never enter it (the inner walls block them); the hound is stopped
	/// by the outer walls.
	public const float HoundBand = 60f;

	/// One wall face: endpoints + the inward unit normal.
	public readonly record struct Face(Vector2 A, Vector2 B, Vector2 InwardNormal)
	{
		public Vector2 Center => (A + B) * 0.5f;
		public float Length => A.DistanceTo(B);
	}

	/// The wall faces of the inner circle (CircleSegments chords), clockwise.
	/// Built once.
	public IReadOnlyList<Face> Faces { get; }

	/// The wall faces of the outer circle — the hound-only band's limit.
	public IReadOnlyList<Face> OuterFaces { get; }

	/// Distance from the arena centre to the nearest inner face line: the
	/// radius of the largest circle fully inside the arena (spawn rings
	/// derive from it).
	public float InscribedRadius { get; }

	public static readonly (string Name, Color Floor, Color Wall)[] Variants =
	{
		("grass", new Color("#1e5631"), new Color("#5c3a21")),
		("ice", new Color("#6ea8cc"), new Color("#3f6486")),
		("lava", new Color("#a83a1a"), new Color("#40201a")),
		("dirt", new Color("#8a5a3a"), new Color("#4f3524")),
	};

	/// Name of the currently applied variant (shown in the HUD round label).
	public string CurrentVariantName { get; private set; } = Variants[0].Name;

	private Polygon2D _outerFloor = null!;
	private Polygon2D _floor = null!;
	private readonly List<Polygon2D> _wallVisuals = new();
	private readonly List<Polygon2D> _outerWallVisuals = new();

	public Arena()
	{
		Vector2 center = Bounds.GetCenter();
		float innerRadius = Mathf.Min(Bounds.Size.X, Bounds.Size.Y) * 0.5f;
		Faces = BuildCircleFaces(center, innerRadius);
		OuterFaces = BuildCircleFaces(center, innerRadius + HoundBand);

		float min = float.MaxValue;
		foreach (Face face in Faces)
		{
			float d = (center - face.A).Dot(face.InwardNormal);
			if (d < min)
			{
				min = d;
			}
		}
		InscribedRadius = min;
	}

	/// Campaign pins one palette for a whole level (theme per rung).
	public int? PinnedVariant { get; set; }

	/// Rotate the arena palette (called per round); a pinned variant wins.
	public void ApplyVariant(int index)
	{
		int pick = PinnedVariant ?? index;
		var variant = Variants[Mathf.PosMod(pick, Variants.Length)];
		_floor.Color = variant.Floor;
		_outerFloor.Color = variant.Floor.Darkened(0.45f);
		foreach (Polygon2D wall in _wallVisuals)
		{
			wall.Color = variant.Wall;
		}
		foreach (Polygon2D wall in _outerWallVisuals)
		{
			wall.Color = variant.Wall.Darkened(0.45f);
		}
		CurrentVariantName = variant.Name;
	}

	/// True when `point` sits inside the inner octagon (the players' arena)
	/// with at least `margin` clearance from every face (conservative near
	/// corners — exactly what spawn sampling needs).
	public bool IsInside(Vector2 point, float margin = 0f) =>
		IsInsideImpl(Faces, point, margin);

	/// True when `point` sits inside the OUTER octagon — the hound-only
	/// band's limit — with at least `margin` clearance from every face.
	public bool IsInsideOuter(Vector2 point, float margin = 0f) =>
		IsInsideImpl(OuterFaces, point, margin);

	private static bool IsInsideImpl(IReadOnlyList<Face> faces, Vector2 point, float margin)
	{
		foreach (Face face in faces)
		{
			if ((point - face.A).Dot(face.InwardNormal) < margin)
			{
				return false;
			}
		}
		return true;
	}

	/// Pull `point` back inside the inner octagon: project out of every
	/// violated face half-plane (a few passes converge for a convex polygon).
	/// A last-resort net — the wall colliders already do the real job.
	public Vector2 ClampInside(Vector2 point)
	{
		for (int pass = 0; pass < 3; pass++)
		{
			bool moved = false;
			foreach (Face face in Faces)
			{
				float d = (point - face.A).Dot(face.InwardNormal);
				if (d < 0f)
				{
					point -= face.InwardNormal * d; // d < 0: push inward
					moved = true;
				}
			}
			if (!moved)
			{
				break;
			}
		}
		return point;
	}

	public override void _Ready()
	{
		BuildFloor();
		BuildWalls();
	}

	// Segments per circle wall: 48 chords keep the wall visually a TRUE
	// circle (sagitta < 1 px at this radius) while staying cheap convex
	// half-planes for spawning/avoidance/containment.
	private const int CircleSegments = 48;

	private static Face[] BuildCircleFaces(Vector2 center, float radius)
	{
		var faces = new Face[CircleSegments];
		for (int i = 0; i < CircleSegments; i++)
		{
			float a0 = Mathf.Tau * i / CircleSegments;
			float a1 = Mathf.Tau * (i + 1) / CircleSegments;
			Vector2 p0 = center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
			Vector2 p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
			// Inward normal: from the segment midpoint toward the centre.
			Vector2 normal = (center - (p0 + p1) * 0.5f).Normalized();
			faces[i] = new Face(p0, p1, normal);
		}
		return faces;
	}

	private void BuildFloor()
	{
		// The hound-only band: a darker outer circle drawn UNDER the inner
		// floor — the ring visible between the two is ground only the hound
		// may touch.
		_outerFloor = new Polygon2D
		{
			Color = Variants[0].Floor.Darkened(0.45f),
			Polygon = FacePoints(OuterFaces),
		};
		AddChild(_outerFloor);

		_floor = new Polygon2D
		{
			Color = Variants[0].Floor,
			Polygon = FacePoints(Faces),
		};
		AddChild(_floor);
	}

	private static Vector2[] FacePoints(IReadOnlyList<Face> faces)
	{
		var pts = new Vector2[faces.Count];
		for (int i = 0; i < faces.Count; i++)
		{
			pts[i] = faces[i].A;
		}
		return pts;
	}

	private void BuildWalls()
	{
		var body = new StaticBody2D { Name = "Walls" };
		// INNER walls: the players' boundary — they block players. Players
		// move through each other (user), so PlayerLayer in this mask exists
		// only as the walls' side of the player-vs-wall collision check.
		// The hound's mask excludes this layer: it passes through into the
		// band beyond.
		body.CollisionLayer = InnerWallLayer;
		body.CollisionMask = InnerWallLayer | Player.PlayerLayer;
		AddChild(body);

		var outer = new StaticBody2D { Name = "OuterWalls" };
		// OUTER walls: the hound-only band's limit — only the hound masks
		// this layer (players are long contained by the inner walls).
		outer.CollisionLayer = OuterWallLayer;
		outer.CollisionMask = OuterWallLayer | Felhound.HoundLayer;
		AddChild(outer);

		foreach (Face face in Faces)
		{
			AddWall(body, face);
			AddWallVisual(face, _wallVisuals, Variants[0].Wall);
		}
		foreach (Face face in OuterFaces)
		{
			AddWall(outer, face);
			AddWallVisual(face, _outerWallVisuals, Variants[0].Wall.Darkened(0.45f));
		}
	}

	private void AddWall(StaticBody2D parent, Face face)
	{
		// One rotated rectangle per face, sitting just OUTSIDE the face line:
		// the playable area is inside the face. The extra length overlaps the
		// corner joints so no gap can leak a body.
		Vector2 outward = -face.InwardNormal;
		var shape = new RectangleShape2D
		{
			Size = new Vector2(face.Length + WallThickness * 2f, WallThickness),
		};
		parent.AddChild(new CollisionShape2D
		{
			Shape = shape,
			Position = face.Center + outward * (WallThickness * 0.5f),
			Rotation = (face.B - face.A).Angle(),
		});
	}

	private void AddWallVisual(Face face, List<Polygon2D> into, Color color)
	{
		// The visible band: from the face line outward by WallThickness.
		Vector2 outward = -face.InwardNormal * WallThickness;
		var quad = new Polygon2D
		{
			Color = color,
			Polygon = new[]
			{
				face.A,
				face.B,
				face.B + outward,
				face.A + outward,
			},
		};
		into.Add(quad);
		AddChild(quad);
	}
}