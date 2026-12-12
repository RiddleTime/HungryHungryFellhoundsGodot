using System.Collections.Generic;
using Godot;

namespace HungryHungryFellhounds;

/// The felstone VIEW: renders the hot-potato item. All gameplay state (held /
/// flying, position, holder) lives in the simulation's SimStone; this node only
/// draws it and owns the fel-energy pulse + the comet trail. Main syncs its
/// position each frame.
///
/// The trail is a luminous violet comet (additive blend): a smooth tapered
/// streak with a bright head and a fading tail — the magical fell-stone look
/// from the WC3 footage. The stone body stays fel-orange; only its head
/// brightens while flying.
public partial class FelStoneView : Node2D
{
	public const float Radius = MatchSimulation.StoneRadius;
	private const float HoldOffset = 34f; // (positioning is the sim's job; kept for reference)

	private float _pulse;
	private CircleBlob _glow = null!;
	private CircleBlob _headGlow = null!;
	private const int TrailPoints = 30;          // comet-trail sample count (smooth, long tail)
	private readonly List<Vector2> _trail = [];  // recent global positions while flying

	public SimStone State { get; set; } = null!;

	public override void _Ready()
	{
		// Additive blend so the trail's layered passes brighten into a glow.
		// Godot 4 sets blend via a CanvasItemMaterial (no direct blend property
		// on CanvasItem). Only this node's own _Draw (the trail) is additive;
		// the stone's child blobs keep the normal blend.
		Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
		BuildVisuals();
	}

	public override void _Process(double delta)
	{
		_pulse += (float)delta;
		// Fel-energy pulse so the stone reads as "the attracted item".
		float scale = 1f + 0.12f * Mathf.Sin(_pulse * 6f);
		_glow.Scale = new Vector2(scale, scale);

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
	}

	// The comet tail: a smooth, tapered, glowing violet streak behind the flying
	// stone — a soft halo + body + a bright core that whitens toward the head.
	// Additive blending (set in _Ready) makes the layered passes luminous.
	public override void _Draw()
	{
		if (State == null || State.State != FelStoneState.Flying || _trail.Count < 2) return;
		Vector2 head = GlobalPosition;
		int n = _trail.Count;
		for (int i = 0; i < n - 1; i++)
		{
			float t = (i + 1f) / n; // 0 at the tail -> 1 at the head
			Vector2 a = _trail[i] - head;
			Vector2 b = _trail[i + 1] - head;

			// Halo: wide, soft violet outer glow (faint at the tail).
			DrawLine(a, b, new Color(0.5f, 0.22f, 0.8f, 0.06f + 0.10f * t), 24f + 10f * t);
			// Body: medium violet-magenta.
			DrawLine(a, b, new Color(0.72f, 0.35f, 0.95f, 0.14f + 0.40f * t), 9f + 7f * t);
			// Core: thin, brightening toward white at the head.
			var core = new Color(
				Mathf.Lerp(0.70f, 1.0f, t),
				Mathf.Lerp(0.34f, 0.92f, t),
				Mathf.Lerp(0.95f, 1.0f, t),
				0.30f + 0.55f * t);
			DrawLine(a, b, core, 3f + 3.5f * t);
		}
	}

	private void BuildVisuals()
	{
		_glow = new CircleBlob
		{
			Color = new Color(0.95f, 0.45f, 0.1f, 0.4f),
			Radius = Radius + 8f,
		};
		AddChild(_glow);
		AddChild(new CircleBlob
		{
			Color = new Color(0.9f, 0.55f, 0.2f),
			Radius = Radius,
		});
		AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.5f, 0.8f),
			Radius = Radius * 0.4f,
			Offset = new Vector2(-Radius * 0.3f, -Radius * 0.3f),
		});
		// Bright comet head (white-violet core), shown only while flying — sits
		// on top of the orange body so the stone reads as a glowing comet head.
		_headGlow = new CircleBlob
		{
			Color = new Color(0.9f, 0.72f, 1.0f, 0.9f),
			Radius = Radius * 0.55f,
			Visible = false,
		};
		AddChild(_headGlow);
	}
}