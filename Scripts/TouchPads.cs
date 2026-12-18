using Godot;

namespace HungryHungryFellhounds;

/// On-screen touch UI: a big PASS pad for P1 in the bottom-right corner and a
/// smaller BLINK (teleport) pad beside it — bound to the "pass_p1" and
/// "teleport_p1" actions (same as Space / E on desktop). AppFlow builds it
/// ALWAYS (Phase 4: Touch mode is forceable on any device); AppFlow shows it
/// only when InputMode == Touch and the match is live (ApplyTouchUi).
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
			TextureNormal = Ui.MakeDiscTexture(new Color(0.91f, 0.30f, 0.24f, 0.42f), PadRadius, 5f, 2f),
			TexturePressed = Ui.MakeDiscTexture(new Color(0.91f, 0.30f, 0.24f, 0.78f), PadRadius, 5f, 2f),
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
			TextureNormal = Ui.MakeDiscTexture(new Color(0.62f, 0.42f, 0.85f, 0.42f), BlinkRadius, 5f, 2f),
			TexturePressed = Ui.MakeDiscTexture(new Color(0.62f, 0.42f, 0.85f, 0.78f), BlinkRadius, 5f, 2f),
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
}
