using Godot;
using System.Collections.Generic;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The felhound VIEW (Phase 3a — 3D): renders the chaser. All gameplay state
/// (heading carve, speed ramp, charge / pass-unleash, reaction delay,
/// swept-bite segment) lives in the simulation's SimHound; this node only
/// renders it and owns the gameplay-specific dressing: the KAMEHAME-HAAA
/// charge label and the demo arc preview. The hound's BODY (visual + elastic
/// squash + ball-facing gaze) is the shared HoundBody — the same one the menu
/// attract chase uses, so the dressing is never duplicated.
///
/// The arc preview (demo-only) is a pool of small emissive spheres along the
/// forward-simulated carve — the SAME committed chase the tick runs.
public partial class FelhoundView : Node3D
{
	public const float Radius = MatchSimulation.HoundRadius;

	private readonly MatchSimulation _sim;
	/// Charge hum/chant driver (task f9c74a): the view reads the charge state
	/// every frame and feeds Sfx.ChargeFeedback; headless (dummy driver) is a
	/// silent no-op inside Sfx.
	private readonly Sfx _sfx;

	public FelhoundView(MatchSimulation sim, Sfx sfx)
	{
		_sim = sim;
		_sfx = sfx;
	}

	private SimHound Hound => _sim.Hound;
	private SimStone Stone => _sim.Stone;

	/// Demo-only (user): when true the hound renders a dotted preview of the
	/// carve it is about to run. Main sets this only for the all-AI demo.
	public bool ShowArc { get; set; }

	// The shared hound body (visual + elastic squash + ball-facing gaze).
	private HoundBody _body = null!;
	private Label3D _chargeLabel = null!;

	// Arc preview: a pool of small spheres (grows on demand), one shared
	// warm emissive material; the fade reads as shrinking toward the tail.
	private const int ArcPoolMax = 64;
	private readonly List<MeshInstance3D> _arcDots = [];
	private StandardMaterial3D _arcMaterial = null!;
	private SphereMesh _arcMesh = null!;

	public override void _Ready()
	{
		_body = new HoundBody { Name = "HoundBody" };
		AddChild(_body);
		BuildChargeLabel();
		BuildArcPool();
	}

	private void BuildChargeLabel()
	{
		// KAMEHAME-HAAA live multiplier counter: billboarded above the hound,
		// hidden until the charge starts.
		_chargeLabel = new Label3D
		{
			Name = "ChargeLabel",
			Visible = false,
			FontSize = 40,
			PixelSize = 0.5f,
			Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
			NoDepthTest = true,
			Modulate = Colors.White,
			OutlineSize = 5,
			OutlineModulate = new Color(0f, 0f, 0f, 0.75f),
			Position = new Vector3(0f, Radius * 2f + 30f, 0f),
		};
		AddChild(_chargeLabel);
	}

	private void BuildArcPool()
	{
		_arcMaterial = new StandardMaterial3D
		{
			AlbedoColor = new Color(1f, 0.85f, 0.45f, 0.55f),
			EmissionEnabled = true,
			Emission = new Color(1f, 0.8f, 0.4f),
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		};
		_arcMesh = new SphereMesh { Radius = 3f, Height = 6f };
	}

	/// Squash impulse when a bite lands — the elastic body splats and rebounds.
	/// (AppFlow calls this on the Bitten event.)
	public void OnBite() => _body.OnBite();

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		// The hound ALWAYS VISUALLY looks at the BALL: the rendered body
		// rotates toward the stone's direction every frame, even while the sim
		// is frozen (round intros too). This is gaze, not movement.
		Vector3 ball = Stone.Visible
			? ViewSpace.World(Stone.Position, Radius)
			: (Hound.TargetIndex >= 0
				? ViewSpace.World(_sim.Players[Hound.TargetIndex].Position, Radius)
				: ViewSpace.World(Hound.Position, Radius));

		// The shared body faces the ball + wobbles elastically from the speed.
		_body.Update(ViewSpace.World(Hound.Position), ball, _sim.HoundCurrentSpeed(), dt);

		UpdateChargeLabel();
		UpdateChargeAudio();
		UpdateArcPreview();
	}

	/// The charge hum/chant (task f9c74a): rides the hound while its charge
	/// builds (ChargeBonus) or the pass-burst decays (UnleashTimer); frozen
	/// states (SimEnabled=false: intros / bite message / victory) go quiet.
	/// Sfx auto-stops when the feeds stop arriving (round end / game over).
	private void UpdateChargeAudio()
	{
		bool active = Hound.SimEnabled && (Hound.ChargeBonus > 0f || Hound.UnleashTimer > 0f);
		_sfx.ChargeFeedback(active, Hound.ChargeProgress, Hound.Position);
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

	/// Forward-simulate the hound's OWN carve — the SAME shared committed chase
	/// (MatchSimulation.CarveHeading) the tick runs — and place the dot pool
	/// along it. Recomputed every tick while shown.
	private void UpdateArcPreview()
	{
		bool show = ShowArc && Hound.SimEnabled && Hound.HasHeading && Hound.TargetIndex >= 0 &&
			!_sim.Players[Hound.TargetIndex].Eliminated;
		if (!show)
		{
			foreach (MeshInstance3D dot in _arcDots)
			{
				dot.Visible = false;
			}
			return;
		}

		Vector2 ball = Stone.Visible
			? Stone.Position
			: _sim.Players[Hound.TargetIndex].Position;
		float speed = _sim.HoundCurrentSpeed();
		float heading = Hound.Heading;
		Vector2 pos = Hound.Position;
		float travelled = ArcDotSpacing * 0.5f;
		int steps = Mathf.CeilToInt(ArcSeconds / ArcStep);

		int used = 0;
		for (int i = 0; i < steps && used < ArcPoolMax; i++)
		{
			Vector2 to = ball - pos;
			if (to.LengthSquared() > 1f)
			{
				// The SAME effective kite the tick uses (task 8c922d): OG-fidelity
				// previews a straight committed chase, not the legacy kite arc.
				float desired = to.Angle() + Mathf.DegToRad(_sim.EffectiveKiteDegrees);
				heading = MatchSimulation.CarveHeading(heading, desired, speed, ArcStep);
			}
			pos += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (speed * ArcStep);
			travelled += speed * ArcStep;
			if (travelled >= ArcDotSpacing)
			{
				travelled -= ArcDotSpacing;
				EnsureDot(used);
				_arcDots[used].Position = ViewSpace.World(pos - Hound.Position, 2f);
				// The fade reads as shrinking toward the tail.
				float fade = Mathf.Max(0.4f, 1f - used * 0.012f);
				_arcDots[used].Scale = new Vector3(fade, fade, fade);
				_arcDots[used].Visible = true;
				used++;
			}
		}
		for (int i = used; i < _arcDots.Count; i++)
		{
			_arcDots[i].Visible = false;
		}
	}

	private void EnsureDot(int index)
	{
		while (_arcDots.Count <= index)
		{
			_arcDots.Add(new MeshInstance3D
			{
				Mesh = _arcMesh,
				MaterialOverride = _arcMaterial,
				Visible = false,
			});
			AddChild(_arcDots[^1]);
		}
	}
}
