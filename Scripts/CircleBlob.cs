using Godot;

namespace HungryHungryFellhounds;

/// A filled circle drawn at runtime — the replacement for the circular
/// Polygon2D blobs (player bodies, hound, stone, …). Polygon2D has no
/// antialiased parameter and the Compatibility renderer has no 2D MSAA, so
/// the optional edge feather comes from the draw parameter instead
/// (VisualOptions.Antialiased).
///
/// The engine caches _Draw output: the feather geometry is generated once
/// per state change (colour / flag), not per frame — moves, rotations and
/// scales are canvas transforms and cost nothing.
///
/// Node2D (not CanvasItem) so callers can keep setting Scale/Rotation on
/// the blob (stone glow pulse, player facing).
public partial class CircleBlob : Node2D
{
	public float Radius { get; set; }

	/// Local-space centre (a blob can sit offset inside its parent, e.g. a nose).
	public Vector2 Offset { get; set; }

	private Color _color = Colors.White;

	/// Fill colour; changing it schedules a redraw.
	public Color Color
	{
		get => _color;
		set
		{
			if (_color == value)
			{
				return;
			}
			_color = value;
			QueueRedraw();
		}
	}

	public override void _Ready()
	{
		VisualOptions.Changed += Repaint;
	}

	public override void _ExitTree()
	{
		VisualOptions.Changed -= Repaint;
	}

	private void Repaint() => QueueRedraw();

	public override void _Draw()
	{
		DrawCircle(Offset, Radius, _color, true, -1f, VisualOptions.Antialiased);
	}
}