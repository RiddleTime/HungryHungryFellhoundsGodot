using Godot;

namespace HungryHungryFellhounds;

/// Full-screen dim + centred title/subtitle. Used for the game-over screen
/// (the main menu lives in MenuScreen.cs).
public partial class Overlay : CanvasLayer
{
	private ColorRect _dim = null!;
	private Label _titleLabel = null!;
	private Label _subtitleLabel = null!;

	public void Setup(string title, string subtitle)
	{
		if (_dim == null)
		{
			BuildUi();
		}

		_titleLabel.Text = title;
		_subtitleLabel.Text = subtitle;
	}

	public void ShowOverlay()
	{
		Visible = true;
	}

	public void HideOverlay()
	{
		Visible = false;
	}

	private void BuildUi()
	{
		_dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f) };
		_dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_dim);

		_titleLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_titleLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_titleLabel.AddThemeFontSizeOverride("font_size", 56);
		_titleLabel.AddThemeColorOverride("font_color", Colors.White);
		AddChild(_titleLabel);

		// Offset below centre so the subtitle sits under the title.
		_subtitleLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Position = new Vector2(0f, 140f),
		};
		_subtitleLabel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_subtitleLabel.AddThemeFontSizeOverride("font_size", 26);
		_subtitleLabel.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
		AddChild(_subtitleLabel);
	}
}