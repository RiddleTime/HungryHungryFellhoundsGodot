using Godot;
using System.Collections.Generic;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The felhound VIEW: renders the chaser. All gameplay state (heading carve,
/// speed ramp, charge / pass-unleash, reaction delay, swept-bite segment) lives
/// in the simulation's SimHound; this node only draws it and owns the
/// gameplay-specific dressing: the KAMEHAME-HAAA charge label and the demo arc
/// preview. The hound's BODY (visual blobs, elastic squash, ball-facing gaze)
/// is the shared HoundBody — the same one the menu attract chase uses, so the
/// dressing is never duplicated. Main syncs its position each frame.
///
/// Move mechanic (the sim's job): the hound runs WHERE ITS BODY POINTS — a
/// heading that turns toward the aim at a rate limit, velocity along the
/// heading (carve/arc, never a strafe). The DRAWN hound is decoupled: the whole
/// visual always rotates toward the ball, wherever the body heads.
public partial class FelhoundView : Node2D
{
	public const float Radius = MatchSimulation.HoundRadius;

	private readonly MatchSimulation _sim;

	public FelhoundView(MatchSimulation sim)
	{
		_sim = sim;
	}

	private SimHound Hound => _sim.Hound;
	private SimStone Stone => _sim.Stone;

	/// Demo-only (user): when true the hound draws a dotted preview of the
	/// carve it is about to run. Main sets this only for the all-AI demo.
	public bool ShowArc { get; set; }

	// The shared hound body (visual blobs + elastic squash + ball-facing gaze) —
	// the same HoundBody the menu attract chase uses. The gameplay-specific
	// charge label + arc preview stay on this view.
	private HoundBody _body = null!;
	private Label _chargeLabel = null!;

	public override void _Ready()
	{
		_body = new HoundBody { Name = "HoundBody" };
		AddChild(_body);
		BuildChargeLabel();
	}

	private void BuildChargeLabel()
	{
		// KAMEHAME-HAAA live multiplier counter: centered above the hound,
		// upright (the hound node never rotates — only its visual root does),
		// hidden until the charge starts.
		_chargeLabel = new Label
		{
			Name = "ChargeLabel",
			Visible = false,
			Size = new Vector2(260f, 0f),
			Position = new Vector2(-130f, -Radius - 46f),
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_chargeLabel.AddThemeFontSizeOverride("font_size", 22);
		_chargeLabel.AddThemeColorOverride("font_color", Colors.White);
		_chargeLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.75f));
		AddChild(_chargeLabel);
	}

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	/// (Main calls this on the Bitten event.)
	public void OnBite() => _body.OnBite();

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		// The hound ALWAYS VISUALLY looks at the BALL: the drawn body rotates
		// toward the stone's direction every frame, even while the sim is frozen
		// (round intros too). This is gaze, not movement.
		Vector2 ball = Stone.Visible ? Stone.Position : (Hound.TargetIndex >= 0
			? _sim.Players[Hound.TargetIndex].Position
			: Hound.Position);

		// The shared body faces the ball + wobbles elastically from the speed.
		_body.Update(Hound.Position, ball, _sim.HoundCurrentSpeed(), dt);

		UpdateChargeLabel();
		UpdateArcPreview();
	}

	/// The live multiplier counter: floats above the hound once the charge
	/// starts or the burst is active; shouts KAMEHAME-HAAA during the ×2.00
	/// release and counts down as it ramps back toward base.
	private void UpdateChargeLabel()
	{
		if (Hound.ChargeBonus <= 0f && Hound.UnleashTimer <= 0f)
		{
			_chargeLabel.Visible = false;
			return;
		}
		bool bursting = Hound.UnleashTimer > 0f;
		_chargeLabel.Visible = true;
		_chargeLabel.Text = bursting
			? $"KAMEHAME-HAAA! x{Hound.ChargeMultiplier:0.00}"
			: $"x{Hound.ChargeMultiplier:0.00}";
		// Yellow -> angry red with the charge intensity.
		_chargeLabel.Modulate = new Color(1f, 0.95f, 0.4f)
			.Lerp(new Color(1f, 0.25f, 0.15f), Hound.ChargeProgress);
	}

	// --- Demo arc preview (user) ------------------------------------------
	private const float ArcStep = 1f / 30f;    // sim step of the forward sim
	private const float ArcSeconds = 1.5f;     // how far ahead it peeks
	private const float ArcDotSpacing = 16f;   // gap between the dots
	private readonly List<Vector2> _arcDots = [];

	/// Forward-simulate the hound's OWN carve — the SAME shared committed chase
	/// (MatchSimulation.CarveHeading) the tick runs — and collect dotted samples
	/// along it. Recomputed every tick while shown.
	private void UpdateArcPreview()
	{
		bool had = _arcDots.Count > 0;
		_arcDots.Clear();
		bool show = ShowArc && Hound.SimEnabled && Hound.HasHeading && Hound.TargetIndex >= 0 &&
			!_sim.Players[Hound.TargetIndex].Eliminated;
		if (show)
		{
			Vector2 ball = Stone.Visible ? Stone.Position : _sim.Players[Hound.TargetIndex].Position;
			float speed = _sim.HoundCurrentSpeed();
			float heading = Hound.Heading;
			Vector2 pos = Hound.Position;
			float travelled = ArcDotSpacing * 0.5f;
			int steps = Mathf.CeilToInt(ArcSeconds / ArcStep);
			for (int i = 0; i < steps; i++)
			{
				Vector2 to = ball - pos;
				if (to.LengthSquared() > 1f)
				{
					float desired = to.Angle() + Mathf.DegToRad(KiteOffsetDegrees);
					heading = MatchSimulation.CarveHeading(heading, desired, speed, ArcStep);
				}
				pos += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (speed * ArcStep);
				travelled += speed * ArcStep;
				if (travelled >= ArcDotSpacing)
				{
					travelled -= ArcDotSpacing;
					_arcDots.Add(pos - Hound.Position);
				}
			}
		}
		if (show || had)
		{
			QueueRedraw();
		}
	}

	public override void _Draw()
	{
		// The dotted preview: warm dots, strongest at the hound and fading
		// toward the tail. An empty list (the normal case) draws nothing.
		for (int i = 0; i < _arcDots.Count; i++)
		{
			float fade = 1f - (float)i / _arcDots.Count;
			var dot = new Color(1f, 0.85f, 0.45f, 0.3f + 0.45f * fade);
			DrawCircle(_arcDots[i], 3f, dot, true, -1f, VisualOptions.Antialiased);
		}
	}
}
