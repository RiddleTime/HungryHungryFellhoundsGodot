using Godot;

namespace HungryHungryFellhounds;

/// Top-left MENU touch button (2026-12-18, phone feedback: there was no touch
/// path back to the menu — Esc was the only exit, and touch users got stuck
/// mid-match / on the game-over screen). The TouchScreenButton fires the
/// existing "to_menu" action, so AppFlow's exit path is unchanged; AppFlow shows
/// it in Touch mode in every non-menu state (Playing/Demo/Replay/GameOver).
/// Sized by Ui.TouchUiScale like the other touch UI (re-applied on resize).
public partial class TouchMenuButton : CanvasLayer
{
	private const float Radius = 48f;
	private const float EdgeMargin = 24f;
	private const int FontSize = 16;
	private static readonly Color IdleFill = new(0.75f, 0.78f, 0.85f, 0.30f);
	private static readonly Color PressedFill = new(0.75f, 0.78f, 0.85f, 0.65f);

	private TouchScreenButton _button = null!;
	private Label _label = null!;
	private float _scale = 1f;

	public override void _Ready()
	{
		_button = new TouchScreenButton
		{
			Name = "MenuButton",
			Action = "to_menu",
		};
		AddChild(_button);

		// Label rides along with the button; Ignore mouse filter so touches
		// still reach the button underneath.
		_label = new Label
		{
			Text = "MENU",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_button.AddChild(_label);

		GetViewport().SizeChanged += OnResize;
		ApplyScale(Ui.TouchUiScale(GetViewport().GetVisibleRect().Size));
	}

	private void OnResize() =>
		ApplyScale(Ui.TouchUiScale(GetViewport().GetVisibleRect().Size));

	private void ApplyScale(float scale)
	{
		_scale = scale;
		float r = Radius * scale;
		_button.Shape = new CircleShape2D { Radius = r };
		_button.TextureNormal = Ui.MakeDiscTexture(IdleFill, r, 5f, 2f);
		_button.TexturePressed = Ui.MakeDiscTexture(PressedFill, r, 5f, 2f);
		_label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(FontSize * scale));
		float margin = EdgeMargin * scale;
		_button.Position = new Vector2(margin, margin);
	}
}
