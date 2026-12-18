using Godot;

namespace HungryHungryFellhounds;

/// The felstone VIEW (Phase 3a — 3D): renders the hot-potato item. All
/// gameplay state (held / flying, position, holder) lives in the simulation's
/// SimStone; this node only renders it and owns the fel-energy pulse + the
/// comet trail. AppFlow syncs its world position each frame.
///
/// The trail is a luminous violet comet: a pool of small emissive spheres
/// along the recent flight path, additive-blended so the layered samples
/// brighten into a glow (the renderer-agnostic stand-in for the 2D tapered
/// streak; the 3b ribbon/particle trail refines it). The stone body stays
/// fel-orange; only its head brightens while flying.
public partial class FelStoneView : Node3D
{
	public const float Radius = MatchSimulation.StoneRadius;

	private float _pulse;
	private MeshInstance3D _glow = null!;
	private MeshInstance3D _headGlow = null!;
	private StandardMaterial3D _bodyMaterial = null!;

	private const int TrailPoints = 80;          // comet-trail sample count (smooth, long tail like the OG beam)
	// Ring-buffered trail samples (task 2e1907): pre-allocated, no per-frame
	// List churn — _trailHead = next write slot, _trailCount = valid samples.
	private readonly Vector3[] _trailBuf = new Vector3[TrailPoints];
	private int _trailHead;
	private int _trailCount;
	// Pre-allocated ribbon buffers + ONE reused ArrayMesh (task 2e1907): the
	// surface is rebuilt in place while flying — no native mesh orphaned per
	// frame, no managed array churn.
	private readonly Vector3[] _trailDirs = new Vector3[TrailPoints - 1];
	private readonly Vector3[] _trailVerts = new Vector3[TrailPoints * 2];
	private readonly int[] _trailIdx = new int[(TrailPoints - 1) * 6];
	private ArrayMesh _trailMesh = null!;
	private Godot.Collections.Array _trailArrays = null!;
	private MeshInstance3D _trailRibbon = null!; // continuous tapered strip, rebuilt per frame while flying
	private StandardMaterial3D _trailMaterial = null!;

	public SimStone State { get; set; } = null!;

	public override void _Ready()
	{
		BuildVisuals();
		BuildTrailPool();
	}

	public override void _Process(double delta)
	{
		_pulse += (float)delta;
		// Fel-energy pulse so the stone reads as "the attracted item".
		float scale = 1f + 0.12f * Mathf.Sin(_pulse * 6f);
		_glow.Scale = new Vector3(scale, scale, scale);

		bool flying = State != null && State.State == FelStoneState.Flying;
		// Bright comet head while flying (a white-violet core over the orange body).
		_headGlow.Visible = flying;
		// Record the comet trail while the stone is mid-flight (cosmetic).
		if (flying)
		{
			_trailBuf[_trailHead] = GlobalPosition;
			_trailHead = (_trailHead + 1) % TrailPoints;
			if (_trailCount < TrailPoints)
			{
				_trailCount++;
			}
		}
		else
		{
			_trailCount = 0;
		}

		UpdateTrail(flying);
	}

	/// The comet tail: ONE continuous tapered ribbon strip along the recent
	/// flight path (additive violet), rebuilt per frame while flying — the
	/// streak reads like the old 2D tapered beam, no dots. Hidden when not
	/// flying. The 3b ribbon/particle trail refines it.
	private void UpdateTrail(bool flying)
	{
		if (!flying || _trailCount < 2)
		{
			_trailRibbon.Visible = false;
			return;
		}
		_trailRibbon.Visible = true;

		int n = _trailCount;
		int oldest = (_trailHead - _trailCount + TrailPoints) % TrailPoints; // ring read start
		// Per-sample direction (horizontal) -> perpendicular for the ribbon width.
		for (int i = 0; i < n - 1; i++)
		{
			Vector3 d = _trailBuf[(oldest + i + 1) % TrailPoints] - _trailBuf[(oldest + i) % TrailPoints];
			d.Y = 0f;
			_trailDirs[i] = d.LengthSquared() > 1e-6f ? d.Normalized() : Vector3.Zero;
		}

		for (int i = 0; i < n; i++)
		{
			// Average the adjacent segment directions (clamped at the ends).
			Vector3 d = i == 0 ? _trailDirs[0]
				: i == n - 1 ? _trailDirs[n - 2]
				: (_trailDirs[i - 1] + _trailDirs[i]).Normalized();
			Vector3 perp = new Vector3(-d.Z, 0f, d.X);
			float t = (i + 1f) / n; // 0 at the tail -> 1 at the head
			float half = 1.5f + 4.5f * t;
			Vector3 p = _trailBuf[(oldest + i) % TrailPoints] - GlobalPosition + new Vector3(0f, Radius, 0f);
			_trailVerts[i * 2] = p - perp * half;
			_trailVerts[i * 2 + 1] = p + perp * half;
		}
		for (int i = 0; i < n - 1; i++)
		{
			int a = i * 2;
			_trailIdx[i * 6] = a;
			_trailIdx[i * 6 + 1] = a + 1;
			_trailIdx[i * 6 + 2] = a + 2;
			_trailIdx[i * 6 + 3] = a + 1;
			_trailIdx[i * 6 + 4] = a + 3;
			_trailIdx[i * 6 + 5] = a + 2;
		}
		// Shrink safety: the buffer keeps the previous (longer) trail's tail
		// indices — zero them to degenerate triangles so nothing draws past n.
		for (int i = n - 1; i < TrailPoints - 1; i++)
		{
			_trailIdx[i * 6] = 0;
			_trailIdx[i * 6 + 1] = 0;
			_trailIdx[i * 6 + 2] = 0;
			_trailIdx[i * 6 + 3] = 0;
			_trailIdx[i * 6 + 4] = 0;
			_trailIdx[i * 6 + 5] = 0;
		}

		_trailArrays[(int)Mesh.ArrayType.Vertex] = _trailVerts;
		_trailArrays[(int)Mesh.ArrayType.Index] = _trailIdx;
		_trailMesh.ClearSurfaces();
		_trailMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _trailArrays);
	}

	private void BuildVisuals()
	{
		// Additive-blended glow ring around the stone body (fel-orange halo).
		_glow = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Radius + 8f, Height = (Radius + 8f) * 2f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.95f, 0.45f, 0.1f, 0.4f),
				Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			},
			Position = new Vector3(0f, Radius, 0f),
		};
		AddChild(_glow);

		_bodyMaterial = new StandardMaterial3D
		{
			AlbedoColor = new Color(0.9f, 0.55f, 0.2f),
			EmissionEnabled = true,
			Emission = new Color(0.5f, 0.25f, 0.1f),
		};
		AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2f },
			MaterialOverride = _bodyMaterial,
			Position = new Vector3(0f, Radius, 0f),
		});
		AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Radius * 0.4f, Height = Radius * 0.8f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(1f, 0.85f, 0.5f),
				EmissionEnabled = true,
				Emission = new Color(0.6f, 0.5f, 0.3f),
			},
			Position = new Vector3(-Radius * 0.3f, Radius * 1.4f, -Radius * 0.3f),
		});
		// Bright comet head (white-violet core), shown only while flying.
		_headGlow = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = Radius * 0.55f, Height = Radius * 1.1f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.9f, 0.72f, 1.0f),
				EmissionEnabled = true,
				Emission = new Color(0.9f, 0.72f, 1.0f),
			},
			Visible = false,
			Position = new Vector3(0f, Radius, 0f),
		};
		AddChild(_headGlow);
	}

	private void BuildTrailPool()
	{
		_trailMaterial = new StandardMaterial3D
		{
			AlbedoColor = new Color(0.75f, 0.38f, 0.96f),
			EmissionEnabled = true,
			Emission = new Color(0.6f, 0.3f, 0.8f),
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BlendMode = BaseMaterial3D.BlendModeEnum.Add,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		};
		_trailMesh = new ArrayMesh();
		_trailArrays = new Godot.Collections.Array();
		_trailArrays.Resize((int)Mesh.ArrayType.Max);
		_trailRibbon = new MeshInstance3D
		{
			Mesh = _trailMesh,
			MaterialOverride = _trailMaterial,
			Visible = false,
		};
		AddChild(_trailRibbon);
	}
}
