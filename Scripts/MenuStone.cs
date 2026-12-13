using Godot;

namespace HungryHungryFellhounds;

/// The menu's attract animation (like the real map's menu): the felstone flies
/// around the menu screen trailing its comet tail. This node owns NOTHING of
/// the stone's look — it reuses the game's own FelStoneView (body, glow,
/// pulse, comet trail, bright comet head), dressed as a stone in flight via a
/// decorative SimStone. Zero duplicated visuals: every pixel of the stone and
/// its tail comes from the shared view; this node only drives the path.
///
/// The path is a slow Lissajous sweep across the viewport — a figure-eight
/// that wanders the whole screen at flight-like speed, so the trail reads like
/// a real mid-flight stone. MenuScreen adds it between the backdrop and the
/// buttons: it sweeps over the backdrop and behind the panel.
public partial class MenuStone : Node2D
{
	// Path shape (fractions of the viewport + angular frequencies). The
	// resulting speed (~400-600 px/s at typical window sizes) keeps the comet
	// trail at the same scale as a real pass in flight.
	private const float FreqX = 0.9f;
	private const float FreqY = 1.4f;
	private const float SpanX = 0.42f;
	private const float SpanY = 0.40f;

	private FelStoneView _stone = null!;
	private float _time;

	public MenuStone()
	{
		// The shared game view, dressed as a stone mid-flight: the trail and
		// the bright head stay active exactly like in a real match.
		_stone = new FelStoneView
		{
			Name = "MenuFelStone",
			State = new SimStone { State = FelStoneState.Flying, Visible = true },
		};
	}

	public override void _Ready() => AddChild(_stone);

	public override void _Process(double delta)
	{
		_time += (float)delta;

		// The path adapts to the window every frame (resize-safe).
		Rect2 view = GetViewport().GetVisibleRect();
		Vector2 center = view.GetCenter();

		// Phase-shifted so the stone starts at a screen edge, not the centre.
		float x = center.X + view.Size.X * SpanX * Mathf.Sin(_time * FreqX + Mathf.Pi * 0.5f);
		float y = center.Y + view.Size.Y * SpanY * Mathf.Sin(_time * FreqY);

		_stone.GlobalPosition = new Vector2(x, y);
	}
}
