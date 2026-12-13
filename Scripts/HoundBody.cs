using Godot;

namespace HungryHungryFellhounds;

/// The felhound's reusable BODY: the drawn visual (dark blob + snout + eyes),
/// the elastic squash & stretch, and the always-ball-facing gaze. ONE
/// implementation shared by the game's FelhoundView (which layers the charge
/// label + demo arc on top) and the menu attract chase — so the dressing is
/// never duplicated. Whoever drives the hound (the sim-backed view, or the
/// menu's free chase) calls Update() each frame with its ball + speed.
///
/// The hound node itself never rotates; only its visual root does (the drawn
/// body always faces the ball, wherever the body heads).
public partial class HoundBody : Node2D
{
	// Elastic squash & stretch (visual only — physics stay rigid-body correct):
	// an underdamped spring makes the hound wobble/overshoot like jelly while
	// it runs, and a bite fires a squash impulse that rebounds.
	private const float StretchStiffness = 90f;
	private const float StretchDamping = 9f; // < 2*sqrt(k): underdamped on purpose
	private const float StretchSpeedScale = 640f; // speed -> squash-target divisor
	private float _stretch;
	private float _stretchVel;

	// The visual's rotation: ALWAYS toward the ball, independent of heading.
	private float _lookAngle;
	private Node2D _visualRoot = null!;

	public HoundBody()
	{
		BuildVisuals();
	}

	/// Face the drawn body at `ball` and apply the elastic squash from `speed`
	/// (the underdamped spring wobble). Called every frame by whoever drives the
	/// hound — the game's view (sim state) or the menu's free chase.
	public void Update(Vector2 position, Vector2 ball, float speed, float dt)
	{
		Vector2 to = ball - position;
		if (to.LengthSquared() > 1f)
		{
			_lookAngle = to.Angle();
		}

		float target = Mathf.Clamp(speed / StretchSpeedScale, 0.08f, 0.5f);
		_stretchVel += ((target - _stretch) * StretchStiffness - _stretchVel * StretchDamping) * dt;
		_stretch += _stretchVel * dt;
		_stretch = Mathf.Clamp(_stretch, -0.35f, 0.7f);

		// The DRAWN hound always rotates toward the ball; the elastic squash
		// rides along the visual's rotation.
		_visualRoot.Rotation = _lookAngle;
		_visualRoot.Scale = new Vector2(1f + _stretch, 1f - _stretch * 0.55f);
	}

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	public void OnBite() => _stretchVel -= 7f;

	private void BuildVisuals()
	{
		// Placeholder visuals: dark hound blob + snout + eyes, all under one
		// root that gets the elastic scale + the always-ball-facing rotation.
		_visualRoot = new Node2D { Name = "VisualRoot" };
		AddChild(_visualRoot);

		float radius = MatchSimulation.HoundRadius;
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(0.55f, 0.12f, 0.12f),
			Radius = radius,
		});
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(0.4f, 0.08f, 0.08f),
			Radius = 10f,
			Offset = new Vector2(radius - 6f, 0f),
		});
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Radius = 4f,
			Offset = new Vector2(radius * 0.4f, -radius * 0.4f),
		});
		_visualRoot.AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.2f),
			Radius = 4f,
			Offset = new Vector2(radius * 0.4f, radius * 0.4f),
		});
	}
}
