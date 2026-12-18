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
///
/// Framing is aspect-aware (mobile fix 2026-12-18): the distance is computed
/// from the CURRENT window aspect, so portrait screens pull the camera back
/// until the tilted arena disc fits horizontally. At the design 16:9 aspect
/// the horizontal ratio is looser than the vertical one, so the rig returns
/// the legacy fixed distance — desktop framing is unchanged. Re-applied on
/// window resize / orientation change.
public partial class CameraRig : Node3D
{
	private const float Elevation = 60f;
	private const float Margin = 1.75f;

	private readonly Camera3D _camera = null!;
	private readonly Vector3 _center;
	private readonly float _framingRadius;
	private readonly Vector2 _arenaCenter;

	/// `center` is the world centre (sim centre mapped); `framingRadius` is
	/// the outer arena radius the camera must fit (plus margin).
	public CameraRig(Vector3 center, float framingRadius, Vector2 arenaCenterSim)
	{
		_center = center;
		_framingRadius = framingRadius;
		_arenaCenter = arenaCenterSim;

		// Top-down 3/4 view: 60 degrees above the horizon. The camera sits on
		// the +Z side looking toward -Z, which matches the old 2D screen
		// convention exactly: screen right = world +X (= sim +x) and screen up
		// = world -Z (= sim -y) — so screen-convention input (WASD/stick/cursor)
		// needs NO flipping.
		_camera = new Camera3D
		{
			Current = true,
			Fov = 60f,
			Near = 1f,
			Far = 4000f,
		};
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
				BackgroundColor = Ui.Backdrop,
				AmbientLightSource = Environment.AmbientSource.Color,
				AmbientLightColor = new Color(0.55f, 0.6f, 0.7f),
				AmbientLightEnergy = 0.7f,
			},
		};
		AddChild(env);
	}

	public override void _Ready()
	{
		base._Ready();
		GetWindow().SizeChanged += ApplyFit;
		ApplyFit();
	}

	/// Distance that fits the tilted disc of radius `framingRadius` inside the
	/// vertical FOV of a viewport with the given `aspect`: at the design aspect
	/// the horizontal fit is looser than the vertical one, so the pull-back
	/// factor is 1 and this returns exactly Margin * framingRadius (the legacy
	/// desktop framing). Narrow (portrait) viewports scale up until the disc
	/// fits horizontally. Pure math — unit-tested engine-free.
	public static float FitDistance(float framingRadius, float vFovDeg, float aspect, float margin = Margin)
	{
		float vHalf = Mathf.DegToRad(vFovDeg) * 0.5f;
		float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * aspect);
		float pull = Mathf.Max(1f, Mathf.Tan(vHalf) / Mathf.Tan(hHalf));
		return framingRadius * margin * pull;
	}

	private void ApplyFit()
	{
		Vector2 size = GetWindow().Size;
		float aspect = size.X / Mathf.Max(1f, size.Y);
		float distance = FitDistance(_framingRadius, _camera.Fov, aspect);
		_camera.Position = _center + new Vector3(0f,
			distance * Mathf.Sin(Mathf.DegToRad(Elevation)),
			distance * Mathf.Cos(Mathf.DegToRad(Elevation)));
		_camera.LookAtFromPosition(_camera.Position, _center);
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
