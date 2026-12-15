using Godot;
using System.Collections.Generic;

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
	private readonly List<Vector3> _trail = [];  // recent world positions while flying
	private readonly List<MeshInstance3D> _trailDots = [];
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
			_trail.Add(GlobalPosition);
			if (_trail.Count > TrailPoints) _trail.RemoveAt(0);
		}
		else
		{
			_trail.Clear();
		}

		UpdateTrail(flying);
	}

	/// Place the trail pool along the recent flight path: additive violet
	/// spheres with interpolated midpoints, shrinking toward the tail. Hidden
	/// entirely when not flying. The midpoints keep the streak CONTINUOUS at
	/// flight speed (800 px/s samples are ~13 px apart — without them the
	/// trail reads as a dotted line).
	private void UpdateTrail(bool flying)
	{
		int count = flying ? _trail.Count : 0;
		int dots = 0;
		for (int i = 0; i < count; i++)
		{
			float t = (i + 1f) / count; // 0 at the tail -> 1 at the head
			PlaceDot(dots, _trail[i] - GlobalPosition, t);
			dots++;
			if (i < count - 1)
			{
				PlaceDot(dots, (_trail[i] + _trail[i + 1]) * 0.5f - GlobalPosition, t + 0.5f / count);
				dots++;
			}
		}
		for (int i = dots; i < _trailDots.Count; i++)
		{
			_trailDots[i].Visible = false;
		}
	}

	private void PlaceDot(int index, Vector3 offset, float t)
	{
		EnsureDot(index);
		_trailDots[index].Position = offset;
		float s = Mathf.Max(0.4f, t);
		_trailDots[index].Scale = new Vector3(s, s, s);
		_trailDots[index].Visible = true;
	}

	private void EnsureDot(int index)
	{
		while (_trailDots.Count <= index)
		{
			_trailDots.Add(new MeshInstance3D
			{
				Mesh = new SphereMesh { Radius = 5f, Height = 10f },
				MaterialOverride = _trailMaterial,
				Visible = false,
			});
			AddChild(_trailDots[^1]);
		}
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
	}
}
