using Godot;

namespace HungryHungryFellhounds;

/// On-screen touch UI: a big PASS pad for P1 in the bottom-right corner and a
/// smaller BLINK (teleport) pad beside it — bound to the "pass_p1" and
/// "teleport_p1" actions (same as Space / E on desktop). Main builds it ALWAYS
/// (Phase 4: Touch mode is forceable on any device); Main shows it only when
/// InputMode == Touch and the match is live (ApplyTouchUi).
public partial class TouchPads : CanvasLayer
{
	private const float PadRadius = 72f;
	private const float BlinkRadius = 54f;
	private const float EdgeMargin = 10f;
	private const float PadGap = 12f;

	private TouchScreenButton _pad = null!;
	private TouchScreenButton _blinkPad = null!;

	public override void _Ready()
	{
		_pad = new TouchScreenButton
		{
			Name = "P1PassPad",
			Action = "pass_p1",
			Shape = new CircleShape2D { Radius = PadRadius },
			TextureNormal = MakeCircleTexture(new Color(0.91f, 0.30f, 0.24f, 0.42f), PadRadius),
			TexturePressed = MakeCircleTexture(new Color(0.91f, 0.30f, 0.24f, 0.78f), PadRadius),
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

		_blinkPad = new TouchScreenButton
		{
			Name = "P1BlinkPad",
			Action = "teleport_p1",
			Shape = new CircleShape2D { Radius = BlinkRadius },
			TextureNormal = MakeCircleTexture(new Color(0.62f, 0.42f, 0.85f, 0.42f), BlinkRadius),
			TexturePressed = MakeCircleTexture(new Color(0.62f, 0.42f, 0.85f, 0.78f), BlinkRadius),
		};
		AddChild(_blinkPad);

		var blinkLabel = new Label
		{
			Text = "BLINK",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		blinkLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		blinkLabel.AddThemeFontSizeOverride("font_size", 17);
		blinkLabel.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.9f));
		_blinkPad.AddChild(blinkLabel);

		UpdatePadPosition();
	}

	/// Keep the pads hugging the bottom-right corner of the viewport, whatever
	/// the window/aspect ratio is (stretch mode "expand" changes the size).
	public override void _Process(double delta)
	{
		UpdatePadPosition();
	}

	private void UpdatePadPosition()
	{
		if (_pad == null || _blinkPad == null)
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		Vector2 passPos = viewport - new Vector2(2f * PadRadius + EdgeMargin, 2f * PadRadius + EdgeMargin);
		_pad.Position = passPos;
		// BLINK sits to the LEFT of PASS on the same row, vertically centred
		// with it (smaller disc).
		_blinkPad.Position = passPos + new Vector2(-(2f * BlinkRadius + PadGap), PadRadius - BlinkRadius);
	}

	/// Simple filled circle with a white rim, drawn at runtime (no asset files).
	private static ImageTexture MakeCircleTexture(Color color, float radius)
	{
		int size = (int)(radius * 2f);
		var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		image.Fill(Colors.Transparent);

		float center = size / 2f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float dist = new Vector2(x - center + 0.5f, y - center + 0.5f).Length();
				if (dist <= radius)
				{
					// Bright rim near the edge so the pad reads on any background.
					// The outer 2 px fade in alpha: a feathered silhouette instead
					// of a hard aliased edge (the Compatibility renderer has no 2D
					// MSAA, so textures get their own feather).
					Color c = dist > radius - 5f
						? new Color(1, 1, 1, Mathf.Min(1f, color.A + 0.15f))
						: color;
					c.A *= Mathf.Clamp((radius - dist) / 2f, 0f, 1f);
					image.SetPixel(x, y, c);
				}
			}
		}
		return ImageTexture.CreateFromImage(image);
	}
}
