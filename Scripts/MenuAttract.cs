using Godot;

namespace HungryHungryFellhounds;

/// The menu's attract animation (like the real map's menu), 3D edition
/// (Phase 3a): the felstone flies around the ARENA in world space trailing
/// its comet tail, and the felhound chases it. Both REUSE the game's own
/// pieces — no duplicated visuals or movement math:
///   - the stone is the game's FelStoneView (body, glow, pulse, comet trail,
///     comet head), driven along a Lissajous path over the arena disc;
///   - the hound is the game's HoundBody (body, elastic squash, ball-facing
///     gaze), driven by the SAME committed-chase carve the simulation runs
///     (MatchSimulation.CarveHeading), so it turns exactly like the real hound.
///
/// The hound trails the stone at a fraction of its speed, so it only TRIES to
/// chase — the stone always outruns it. Main adds this to the world; the menu
/// backdrop is translucent enough to see it sweep over the arena, behind the
/// buttons. The path adapts to the arena every frame (resize-safe).
public partial class MenuAttract : Node3D
{
	// The stone's Lissajous path over the arena disc (a figure-eight that
	// wanders the arena at flight-like speed). Spans are fractions of the
	// arena's inner radius.
	private const float StoneFreqX = 0.9f;
	private const float StoneFreqY = 1.4f;
	private const float StoneSpanX = 0.80f; // fraction of InnerRadius (x)
	private const float StoneSpanY = 0.80f; // fraction of InnerRadius (z)
	private const float PathHeight = 45f;   // fly height above the floor

	// The hound trails the stone at this fraction of its speed: it stays close
	// but never catches (the stone outruns it, like a real match).
	private const float HoundSpeedFraction = 0.8f;
	private const float HoundStartGap = 90f; // world units the hound starts behind

	private readonly float _spanX;
	private readonly float _spanZ;
	private readonly Vector3 _center;

	private FelStoneView _stone = null!;
	private HoundBody _hound = null!;

	private float _time;
	private Vector3 _stonePos;
	private Vector3 _houndPos;
	private float _houndHeading;
	private bool _houndHasHeading;

	public MenuAttract(ArenaView arena)
	{
		_center = ViewSpace.World(arena.Center, PathHeight);
		_spanX = arena.InnerRadius * StoneSpanX;
		_spanZ = arena.InnerRadius * StoneSpanY;

		// The stone: the shared game view, dressed as a stone mid-flight (trail
		// + bright head active exactly like in a real match).
		_stone = new FelStoneView
		{
			Name = "MenuFelStone",
			State = new SimStone { State = FelStoneState.Flying, Visible = true },
		};
		// The hound: the shared game body (body + elastic squash + gaze).
		_hound = new HoundBody { Name = "MenuFelhound" };
	}

	public override void _Ready()
	{
		AddChild(_hound); // drawn first (behind)
		AddChild(_stone);

		// Start both on the path: the stone at the path's t=0 point, the hound
		// just behind it along the stone's initial heading.
		_stonePos = StonePoint(0f);
		_stone.GlobalPosition = _stonePos;
		Vector3 startVel = StoneVelocity(0f);
		Vector3 behind = startVel.LengthSquared() > 1f
			? -startVel.Normalized() * HoundStartGap
			: new Vector3(HoundStartGap, 0f, 0f);
		_houndPos = _stonePos + behind;
		_hound.GlobalPosition = _houndPos;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		_stonePos = StonePoint(_time);
		_stone.GlobalPosition = _stonePos;

		// The stone's analytic speed — the hound mirrors it at HoundSpeedFraction
		// so the chase stays close but never lands.
		float stoneSpeed = StoneVelocity(_time).Length();
		float houndSpeed = stoneSpeed * HoundSpeedFraction;

		// The committed-chase carve toward the stone (the SAME shared carve the
		// simulation runs): the heading turns toward the stone at a rate that
		// caps the turn radius; the hound runs along its heading.
		Vector3 to = _stonePos - _houndPos;
		if (to.LengthSquared() > 1f)
		{
			float desired = Mathf.Atan2(to.Z, to.X);
			_houndHeading = _houndHasHeading
				? MatchSimulation.CarveHeading(_houndHeading, desired, houndSpeed, dt)
				: desired;
			_houndHasHeading = true;
		}
		_houndPos += new Vector3(Mathf.Cos(_houndHeading), 0f, Mathf.Sin(_houndHeading)) * (houndSpeed * dt);
		_hound.GlobalPosition = _houndPos;

		// The drawn hound faces the stone + wobbles elastically from its speed.
		_hound.Update(_houndPos, _stonePos, houndSpeed, dt);
	}

	// The stone's path point at game-time `t` (a Lissajous figure-eight over
	// the arena disc, phase-shifted so it starts at an edge, not the centre).
	private Vector3 StonePoint(float t)
	{
		return _center + new Vector3(
			_spanX * Mathf.Sin(t * StoneFreqX + Mathf.Pi * 0.5f),
			0f,
			_spanZ * Mathf.Sin(t * StoneFreqY));
	}

	// The stone's path velocity at game-time `t` (the analytic derivative of
	// the path) — drives the hound's trailing speed.
	private Vector3 StoneVelocity(float t)
	{
		return new Vector3(
			_spanX * StoneFreqX * Mathf.Cos(t * StoneFreqX + Mathf.Pi * 0.5f),
			0f,
			_spanZ * StoneFreqY * Mathf.Cos(t * StoneFreqY));
	}
}
