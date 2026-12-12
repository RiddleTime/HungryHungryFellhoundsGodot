using System.Collections.Generic;
using Godot;

namespace HungryHungryFellhounds;

/// The felstone VIEW: renders the hot-potato item. All gameplay state (held /
/// flying, position, holder) lives in the simulation's SimStone; this node only
/// draws it and owns the fel-energy pulse + the comet trail. Main syncs its
/// position each frame.
public partial class FelStoneView : Node2D
{
	public const float Radius = MatchSimulation.StoneRadius;
	private const float HoldOffset = 34f; // (positioning is the sim's job; kept for reference)

	private float _pulse;
	private CircleBlob _glow = null!;
	private const int TrailPoints = 14;          // comet-trail sample count (tapered tail)
	private readonly List<Vector2> _trail = [];  // recent global positions while flying

	public SimStone State { get; set; } = null!;

	public override void _Ready()
	{
		BuildVisuals();
	}

	public override void _Process(double delta)
	{
		_pulse += (float)delta;
		// Fel-energy pulse so the stone reads as "the attracted item".
		float scale = 1f + 0.12f * Mathf.Sin(_pulse * 6f);
		_glow.Scale = new Vector2(scale, scale);
		// Tapered magical comet trail while the stone is mid-flight (cosmetic).
		if (State != null && State.State == FelStoneState.Flying)
		{
			_trail.Add(GlobalPosition);
			if (_trail.Count > TrailPoints) _trail.RemoveAt(0);
		}
		else
		{
			_trail.Clear();
		}
	}

	// The comet tail: a tapered line behind the flying stone — thin/faint at the
	// tail, thick/bright at the head (view-only; the sim owns the flight).
	public override void _Draw()
	{
		if (State == null || State.State != FelStoneState.Flying || _trail.Count < 2) return;
		Vector2 head = GlobalPosition;
		int n = _trail.Count;
		for (int i = 0; i < n - 1; i++)
		{
			float t = (i + 1f) / n; // 0 at the tail -> 1 at the head
			var a = _trail[i] - head;
			var b = _trail[i + 1] - head;
			DrawLine(a, b, new Color(0.72f, 0.35f, 0.95f, 0.15f + 0.55f * t), 2f + 10f * t);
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
	}
}