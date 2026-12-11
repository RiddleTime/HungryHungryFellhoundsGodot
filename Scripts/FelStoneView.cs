using Godot;

namespace HungryHungryFellhounds;

/// The felstone VIEW: renders the hot-potato item. All gameplay state (held /
/// flying, position, holder) lives in the simulation's SimStone; this node only
/// draws it and owns the fel-energy pulse. Main syncs its position each frame.
public partial class FelStoneView : Node2D
{
	public const float Radius = MatchSimulation.StoneRadius;
	private const float HoldOffset = 34f; // (positioning is the sim's job; kept for reference)

	private float _pulse;
	private CircleBlob _glow = null!;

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
