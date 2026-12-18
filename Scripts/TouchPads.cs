using Godot;

namespace HungryHungryFellhounds;

/// On-screen touch UI: a big PASS pad for P1 in the bottom-right corner and a
/// smaller BLINK (teleport) pad beside it — bound to the "pass_p1" and
/// "teleport_p1" actions (same as Space / E on desktop). AppFlow builds it
/// ALWAYS (Phase 4: Touch mode is forceable on any device); AppFlow shows it
/// only when InputMode == Touch and the match is live (ApplyTouchUi).
///
/// Sizing is touch-scale aware (2026-12-18, phone feedback): portrait
/// stretches the canvas only ~1.1x, leaving the pads physically small, so
/// every radius / margin / gap / label font scales by Ui.TouchUiScale
/// (rebuilt when the scale changes, e.g. an orientation flip). Desktop and
/// landscape keep scale 1 = the legacy sizing.
public partial class TouchPads : CanvasLayer
{
	private const float PadRadius = 72f;
	private const float BlinkRadius = 54f;
	private const float EdgeMargin = 24f;
	private const float PadGap = 20f;
	private const int PassFont = 22;
	private const int BlinkFont = 17;

	private TouchScreenButton _pad = null!;
	private TouchScreenButton _blinkPad = null!;
	private Label _passLabel = null!;
	private Label _blinkLabel = null!;
	private float _scale = 1f;

	public override void _Ready()
	{
		_pad = new TouchScreenButton
		{
			Name = "P1PassPad",
			Action = "pass_p1",
		};
		AddChild(_pad);

		// Label rides along with the pad; Ignore mouse filter so touches
		// still reach the button underneath.
		_passLabel = new Label
		{
			Text = "PASS",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_passLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_pad.AddChild(_passLabel);

		_blinkPad = new TouchScreenButton
		{
			Name = "P1BlinkPad",
			Action = "teleport_p1",
		};
		AddChild(_blinkPad);

		_blinkLabel = new Label
		{
			Text = "BLINK",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_blinkLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_blinkPad.AddChild(_blinkLabel);

		ApplyScale(Ui.TouchUiScale(GetViewport().GetVisibleRect().Size));
	}

	/// Keep the pads hugging the bottom-right corner of the viewport, whatever
	/// the window/aspect ratio is (stretch mode "expand" changes the size);
	/// re-scale when the touch scale changes (orientation flip).
	public override void _Process(double delta)
	{
		float scale = Ui.TouchUiScale(GetViewport().GetVisibleRect().Size);
		if (Mathf.Abs(scale - _scale) > 0.01f)
		{
			ApplyScale(scale);
		}
		UpdatePadPosition();
	}

	private void ApplyScale(float scale)
	{
		_scale = scale;

		float passR = PadRadius * scale;
		float blinkR = BlinkRadius * scale;
		_pad.Shape = new CircleShape2D { Radius = passR };
		_pad.TextureNormal = Ui.MakeDiscTexture(new Color(0.91f, 0.30f, 0.24f, 0.42f), passR, 5f, 2f);
		_pad.TexturePressed = Ui.MakeDiscTexture(new Color(0.91f, 0.30f, 0.24f, 0.78f), passR, 5f, 2f);
		_passLabel.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(PassFont * scale));

		_blinkPad.Shape = new CircleShape2D { Radius = blinkR };
		_blinkPad.TextureNormal = Ui.MakeDiscTexture(new Color(0.62f, 0.42f, 0.85f, 0.42f), blinkR, 5f, 2f);
		_blinkPad.TexturePressed = Ui.MakeDiscTexture(new Color(0.62f, 0.42f, 0.85f, 0.78f), blinkR, 5f, 2f);
		_blinkLabel.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(BlinkFont * scale));

		UpdatePadPosition();
	}

	private void UpdatePadPosition()
	{
		if (_pad == null || _blinkPad == null)
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		float passR = PadRadius * _scale;
		float blinkR = BlinkRadius * _scale;
		float margin = EdgeMargin * _scale;
		Vector2 passPos = viewport - new Vector2(2f * passR + margin, 2f * passR + margin);
		_pad.Position = passPos;
		// BLINK sits to the LEFT of PASS on the same row, vertically centred
		// with it (smaller disc).
		_blinkPad.Position = passPos + new Vector2(-(2f * blinkR + PadGap * _scale), passR - blinkR);
	}
}
