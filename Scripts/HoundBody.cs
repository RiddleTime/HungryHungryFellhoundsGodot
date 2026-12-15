using Godot;

namespace HungryHungryFellhounds;

/// The felhound's reusable BODY (Phase 3a — 3D): the rendered visual (dark
/// body sphere + snout + eyes), the elastic squash & stretch, and the
/// always-ball-facing gaze. ONE implementation shared by the game's
/// FelhoundView (which layers the charge label + demo arc on top) and the
/// menu attract chase — so the dressing is never duplicated. Whoever drives
/// the hound (the sim-backed view, or the menu's free chase) calls Update()
/// each frame with its ball + speed.
///
/// The hound node itself never rotates; only its visual root does (the
/// rendered body always faces the ball, wherever the body heads).
public partial class HoundBody : Node3D
{
	// Elastic squash & stretch (visual only — physics stay rigid-body correct):
	// an underdamped spring makes the hound wobble/overshoot like jelly while
	// it runs, and a bite fires a squash impulse that rebounds.
	private const float StretchStiffness = 90f;
	private const float StretchDamping = 9f; // < 2*sqrt(k): underdamped on purpose
	private const float StretchSpeedScale = 640f; // speed -> squash-target divisor
	private float _stretch;
	private float _stretchVel;

	// The visual's yaw: ALWAYS toward the ball, independent of heading.
	private float _lookAngle;
	private Node3D _visualRoot = null!;

	public HoundBody()
	{
		BuildVisuals();
	}

	/// Face the rendered body at `ball` and apply the elastic squash from
	/// `speed` (the underdamped spring wobble). `position`/`ball` are world
	/// positions (the mapping boundary already converted them).
	public void Update(Vector3 position, Vector3 ball, float speed, float dt)
	{
		Vector3 to = ball - position;
		if (to.LengthSquared() > 1f)
		{
			// Sim-convention heading from the world delta: the world delta is
			// (dx, 0, dy) with dy = sim y — the heading angle is atan2(dy, dx).
			_lookAngle = Mathf.Atan2(to.Z, to.X);
		}

		float target = Mathf.Clamp(speed / StretchSpeedScale, 0.08f, 0.5f);
		_stretchVel += ((target - _stretch) * StretchStiffness - _stretchVel * StretchDamping) * dt;
		_stretch += _stretchVel * dt;
		_stretch = Mathf.Clamp(_stretch, -0.35f, 0.7f);

		// The RENDERED hound always rotates toward the ball; the elastic
		// squash rides along the visual's yaw (stretch along the facing axis).
		ViewSpace.SetYaw(_visualRoot, _lookAngle);
		_visualRoot.Scale = new Vector3(1f + _stretch, 1f - _stretch * 0.55f, 1f - _stretch * 0.55f);
	}

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	public void OnBite() => _stretchVel -= 7f;

	private void BuildVisuals()
	{
		// Placeholder visuals: dark hound body + snout + eyes, all under one
		// root that gets the elastic scale + the always-ball-facing yaw.
		_visualRoot = new Node3D { Name = "VisualRoot" };
		AddChild(_visualRoot);

		float radius = MatchSimulation.HoundRadius;
		_visualRoot.AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.12f, 0.12f), Roughness = 0.9f },
			Position = new Vector3(0f, radius, 0f),
		});
		_visualRoot.AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 10f, Height = 20f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.08f, 0.08f), Roughness = 0.9f },
			Position = new Vector3(radius - 6f, radius, 0f),
		});
		_visualRoot.AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 4f, Height = 8f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.2f) },
			Position = new Vector3(radius * 0.4f, radius * 1.3f, -radius * 0.4f),
		});
		_visualRoot.AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 4f, Height = 8f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.2f) },
			Position = new Vector3(radius * 0.4f, radius * 1.3f, radius * 0.4f),
		});
	}
}
