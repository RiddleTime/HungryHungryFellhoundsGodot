using Godot;

namespace HungryHungryFellhounds;

/// The camera rig (Phase 3a): one top-down 3/4 Camera3D framing the whole
/// arena (the current "whole arena visible" readability), one
/// DirectionalLight3D + a flat ambient/background environment. Near/Far are
/// set for depth precision (near=1, far=4000 — no z-fighting at this scale).
///
/// The rig also owns the screen -> arena-plane unprojection the input router
/// needs: the mouse cursor is a screen point; the sim wants arena (x, y).
/// ProjectRayOrigin/ProjectRayNormal give the pick ray; it is intersected
/// with the y=0 floor plane. (The camera sits on the -Z side, so sim +y is
/// screen up.)
public partial class CameraRig : Node3D
{
	private readonly Camera3D _camera = null!;
	private readonly Vector2 _arenaCenter;

	/// `center` is the world centre (sim centre mapped); `framingRadius` is
	/// the outer arena radius the camera must fit (plus margin).
	public CameraRig(Vector3 center, float framingRadius, Vector2 arenaCenterSim)
	{
		_arenaCenter = arenaCenterSim;

		// Top-down 3/4 view: 60 degrees above the horizon. The camera sits on
		// the +Z side looking toward -Z, which matches the old 2D screen
		// convention exactly: screen right = world +X (= sim +x) and screen up
		// = world -Z (= sim -y) — so screen-convention input (WASD/stick/cursor)
		// needs NO flipping. The distance is sized so the tilted disc of
		// `framingRadius` fits the 60-degree vertical FOV with HUD margin
		// (1.75x the vertical-fit minimum).
		const float elevation = 60f;
		float distance = framingRadius * 1.75f;
		_camera = new Camera3D
		{
			Current = true,
			Fov = 60f,
			Near = 1f,
			Far = 4000f,
			Position = center + new Vector3(0f,
				distance * Mathf.Sin(Mathf.DegToRad(elevation)),
				distance * Mathf.Cos(Mathf.DegToRad(elevation))),
		};
		_camera.LookAtFromPosition(_camera.Position, center);
		AddChild(_camera);

		// Basic lighting: one directional light + flat ambient (no shadows
		// yet — keep the Compatibility fallback viable).
		var light = new DirectionalLight3D
		{
			RotationDegrees = new Vector3(-55f, -30f, 0f),
			LightEnergy = 1.1f,
		};
		AddChild(light);

		var env = new WorldEnvironment
		{
			Environment = new Environment
			{
				BackgroundMode = Environment.BGMode.Color,
				BackgroundColor = new Color(0.05f, 0.06f, 0.11f),
				AmbientLightSource = Environment.AmbientSource.Color,
				AmbientLightColor = new Color(0.55f, 0.6f, 0.7f),
				AmbientLightEnergy = 0.7f,
			},
		};
		AddChild(env);
	}

	/// Screen point -> arena-plane sim (x, y) via the camera pick ray.
	/// Falls back to the arena centre when the ray misses the floor plane
	/// (cursor above the horizon — rare; the sim clamps everything anyway).
	public Vector2 CursorOnArena(Vector2 screen)
	{
		Vector3 origin = _camera.ProjectRayOrigin(screen);
		Vector3 dir = _camera.ProjectRayNormal(screen);
		if (dir.Y < -1e-4f)
		{
			float t = -origin.Y / dir.Y;
			if (t > 0f)
			{
				Vector3 hit = origin + dir * t;
				return new Vector2(hit.X, hit.Z);
			}
		}
		return _arenaCenter;
	}
}
