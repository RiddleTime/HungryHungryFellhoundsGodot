using Godot;

namespace HungryHungryFellhounds;

/// The menu's attract animation (like the real map's menu): the felstone flies
/// around the screen trailing its comet tail, and the felhound chases it. Both
/// REUSE the game's own pieces — no duplicated visuals or movement math:
///   - the stone is the game's FelStoneView (body, glow, pulse, comet trail,
///     comet head), driven along a Lissajous path across the viewport;
///   - the hound is the game's HoundBody (blobs, elastic squash, ball-facing
///     gaze), driven by the SAME committed-chase carve the simulation runs
///     (MatchSimulation.CarveHeading), so it turns exactly like the real hound.
///
/// The hound trails the stone at a fraction of its speed, so it only TRIES to
/// chase — the stone always outruns it, like a real match where the stone
/// outruns even the hound's Kamehameha burst. MenuScreen adds it between the
/// backdrop and the buttons: it sweeps over the backdrop, behind the panel.
/// The path adapts to the window every frame (resize-safe).
public partial class MenuAttract : Node2D
{
	// The stone's Lissajous path across the viewport (a figure-eight that
	// wanders the whole screen at flight-like speed).
	private const float StoneFreqX = 0.9f;
	private const float StoneFreqY = 1.4f;
	private const float StoneSpanX = 0.42f; // fraction of viewport width (radius)
	private const float StoneSpanY = 0.40f; // fraction of viewport height (radius)

	// The hound trails the stone at this fraction of its speed: it stays close
	// but never catches (the stone outruns it, like a real match).
	private const float HoundSpeedFraction = 0.8f;
	private const float HoundStartGap = 90f; // px the hound starts behind the stone

	private FelStoneView _stone = null!;
	private HoundBody _hound = null!;

	private float _time;
	private Vector2 _stonePos;
	private Vector2 _houndPos;
	private float _houndHeading;
	private bool _houndHasHeading;

	public MenuAttract()
	{
		// The stone: the shared game view, dressed as a stone mid-flight (trail +
		// bright head active exactly like in a real match).
		_stone = new FelStoneView
		{
			Name = "MenuFelStone",
			State = new SimStone { State = FelStoneState.Flying, Visible = true },
		};
		// The hound: the shared game body (blobs + elastic squash + gaze).
		_hound = new HoundBody { Name = "MenuFelhound" };
	}

	public override void _Ready()
	{
		AddChild(_hound); // drawn first (behind)
		AddChild(_stone);

		// Start both on the path: the stone at the path's t=0 point (a screen
		// edge), the hound just behind it along the stone's initial heading.
		_stonePos = StonePoint(0f);
		_stone.GlobalPosition = _stonePos;
		Vector2 startVel = StoneVelocity(0f);
		Vector2 behind = startVel.LengthSquared() > 1f
			? -startVel.Normalized() * HoundStartGap
			: new Vector2(HoundStartGap, 0f);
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
		Vector2 to = _stonePos - _houndPos;
		if (to.LengthSquared() > 1f)
		{
			float desired = to.Angle();
			_houndHeading = _houndHasHeading
				? MatchSimulation.CarveHeading(_houndHeading, desired, houndSpeed, dt)
				: desired;
			_houndHasHeading = true;
		}
		_houndPos += new Vector2(Mathf.Cos(_houndHeading), Mathf.Sin(_houndHeading)) * (houndSpeed * dt);
		_hound.GlobalPosition = _houndPos;

		// The drawn hound faces the stone + wobbles elastically from its speed.
		_hound.Update(_houndPos, _stonePos, houndSpeed, dt);
	}

	// The stone's path point at game-time `t` (a Lissajous figure-eight over the
	// viewport, phase-shifted so it starts at a screen edge, not the centre).
	private Vector2 StonePoint(float t)
	{
		Rect2 v = GetViewport().GetVisibleRect();
		Vector2 center = v.GetCenter();
		return new Vector2(
			center.X + v.Size.X * StoneSpanX * Mathf.Sin(t * StoneFreqX + Mathf.Pi * 0.5f),
			center.Y + v.Size.Y * StoneSpanY * Mathf.Sin(t * StoneFreqY));
	}

	// The stone's path velocity at game-time `t` (the analytic derivative of the
	// path) — drives the hound's trailing speed.
	private Vector2 StoneVelocity(float t)
	{
		Rect2 v = GetViewport().GetVisibleRect();
		return new Vector2(
			v.Size.X * StoneSpanX * StoneFreqX * Mathf.Cos(t * StoneFreqX + Mathf.Pi * 0.5f),
			v.Size.Y * StoneSpanY * StoneFreqY * Mathf.Cos(t * StoneFreqY));
	}
}
