using Godot;

namespace HungryHungryFellhounds;

/// A flat countdown ring drawn in 3D (Phase 3a): an annular arc strip built
/// as an ArrayMesh, unshaded + translucent, lying in the local XZ plane.
/// Replaces the 2D DrawArc cooldown rings with the SAME readability: the
/// sweep depletes from the top (-90 degrees, sim convention) as the cooldown
/// runs down.
///
/// The mesh is rebuilt only when the radius changes by >0.5 or the sweep by
/// >1% (the 2D "_Draw caching lesson" adapted: transforms and material alpha
/// are free; geometry is not). CullMode disabled so the winding never matters.
public partial class Ring3D : Node3D
{
	private const float Segments = 48f; // arc resolution at full sweep

	private readonly MeshInstance3D _mesh = null!;
	private readonly StandardMaterial3D _material = null!;
	private readonly float _thickness;

	private float _builtRadius = -1f;
	private float _builtSweep = -1f;

	public Ring3D(float thickness = 3f)
	{
		_thickness = thickness;
		_material = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		};
		_mesh = new MeshInstance3D { MaterialOverride = _material };
		AddChild(_mesh);
		Visible = false;
	}

	/// Show the ring at `radius` sweeping `sweepFraction` of the full circle
	/// (0..1) in `color` at `alpha`. sweep <= 0 hides the ring.
	public void Update(float radius, float sweepFraction, Color color, float alpha)
	{
		if (sweepFraction <= 0.005f)
		{
			Visible = false;
			return;
		}
		Visible = true;
		sweepFraction = Mathf.Clamp(sweepFraction, 0f, 1f);

		if (Mathf.Abs(radius - _builtRadius) > 0.5f || Mathf.Abs(sweepFraction - _builtSweep) > 0.01f)
		{
			Rebuild(radius, sweepFraction);
		}
		_material.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
	}

	/// Build the annular strip: inner+outer vertices along the arc, quads
	/// between consecutive samples. Angles follow the sim convention: the arc
	/// starts at -Pi/2 (screen top) and sweeps CCW in sim angle (world +y).
	private void Rebuild(float radius, float sweep)
	{
		_builtRadius = radius;
		_builtSweep = sweep;

		int steps = Mathf.Max(8, (int)Mathf.Ceil(sweep * Segments));
		float half = _thickness * 0.5f;
		var vertices = new Vector3[2 * (steps + 1)];
		var indices = new int[6 * steps];
		for (int i = 0; i <= steps; i++)
		{
			float a = -Mathf.Pi / 2f + sweep * Mathf.Tau * ((float)i / steps);
			float cos = Mathf.Cos(a);
			float sin = Mathf.Sin(a);
			vertices[i * 2] = new Vector3(cos * (radius - half), 0f, sin * (radius - half));
			vertices[i * 2 + 1] = new Vector3(cos * (radius + half), 0f, sin * (radius + half));
		}
		for (int i = 0; i < steps; i++)
		{
			int inner0 = i * 2;
			int outer0 = i * 2 + 1;
			int inner1 = (i + 1) * 2;
			int outer1 = (i + 1) * 2 + 1;
			indices[i * 6] = inner0;
			indices[i * 6 + 1] = outer0;
			indices[i * 6 + 2] = inner1;
			indices[i * 6 + 3] = outer0;
			indices[i * 6 + 4] = outer1;
			indices[i * 6 + 5] = inner1;
		}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		_mesh.Mesh = mesh;
	}
}
