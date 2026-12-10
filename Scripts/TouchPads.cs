using Godot;

/// On-screen touch UI: a big CHOMP pad for P1 in the bottom-right corner,
/// bound to the "chomp_p1" action (same as Space on desktop). Only created
/// on touch devices (Chromebook / Android / touch screens).
public partial class TouchPads : CanvasLayer
{
	private const float PadRadius = 72f;
	private const float EdgeMargin = 10f;

	private TouchScreenButton _pad = null!;

	public override void _Ready()
	{
		if (!DisplayServer.IsTouchscreenAvailable())
		{
			QueueFree();
			return;
		}

		_pad = new TouchScreenButton
		{
			Name = "P1PassPad",
			Action = "pass_p1",
			Shape = new CircleShape2D { Radius = PadRadius },
			TextureNormal = MakeCircleTexture(new Color(0.91f, 0.30f, 0.24f, 0.42f)),
			TexturePressed = MakeCircleTexture(new Color(0.91f, 0.30f, 0.24f, 0.78f)),
		};
		AddChild(_pad);

		// Label rides along with the pad; Ignore mouse filter so touches
		// still reach the button underneath.
		var label = new Label
		{
			Text = "PASS",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		label.AddThemeFontSizeOverride("font_size", 22);
		label.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.9f));
		_pad.AddChild(label);

		UpdatePadPosition();
	}

	/// Keep the pad hugging the bottom-right corner of the viewport, whatever
	/// the window/aspect ratio is (stretch mode "expand" changes the size).
	public override void _Process(double delta)
	{
		UpdatePadPosition();
	}

	private void UpdatePadPosition()
	{
		if (_pad == null)
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		_pad.Position = viewport - new Vector2(2f * PadRadius + EdgeMargin, 2f * PadRadius + EdgeMargin);
	}

	/// Simple filled circle with a white rim, drawn at runtime (no asset files).
	private static Texture2D MakeCircleTexture(Color color)
	{
		int size = (int)(PadRadius * 2f);
		var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		image.Fill(Colors.Transparent);

		float center = size / 2f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float dist = new Vector2(x - center + 0.5f, y - center + 0.5f).Length();
				if (dist <= PadRadius)
				{
					// Bright rim near the edge so the pad reads on any background.
					// The outer 2 px fade in alpha: a feathered silhouette instead
					// of a hard aliased edge (the Compatibility renderer has no 2D
					// MSAA, so textures get their own feather).
					Color c = dist > PadRadius - 5f
						? new Color(1, 1, 1, Mathf.Min(1f, color.A + 0.15f))
						: color;
					c.A *= Mathf.Clamp((PadRadius - dist) / 2f, 0f, 1f);
					image.SetPixel(x, y, c);
				}
			}
		}
		return ImageTexture.CreateFromImage(image);
	}
}
