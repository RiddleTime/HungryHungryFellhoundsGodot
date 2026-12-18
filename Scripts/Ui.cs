using System;

using Godot;

namespace HungryHungryFellhounds;

/// Shared code-built UI pieces — ONE source for the widgets the screens used
/// to each copy (the copies had already drifted: three button heights/fonts).
/// The project is asset-free, so everything here is built at runtime.
public static class Ui
{
	/// The screen backdrop tint: the menu / settings / replays backdrops and
	/// the camera's background colour all derive from this one colour.
	public static readonly Color Backdrop = new Color(0.05f, 0.06f, 0.11f);

	/// The one menu button factory (was four near-identical MakeButton copies).
	/// No focus grab: Space/Enter belong to the game actions (start / demo),
	/// not to button navigation. `width` 0 = flexible (container-driven);
	/// height/fontSize default to the menu screens' sizes.
	public static Button Button(string text, Action onClick, float height = 50f, int fontSize = 22, float width = 0f)
	{
		var button = new Button
		{
			Text = text,
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(width, height),
		};
		button.AddThemeFontSizeOverride("font_size", fontSize);
		button.Pressed += onClick;
		return button;
	}

	/// Touch-UI scale (2026-12-18, phone feedback): the canvas stretch only
	/// scales portrait screens ~1.1x, which left the pads physically small
	/// for thumbs. Pads/stick radii, margins, gaps and label fonts scale by
	/// this (visible height / 720, halved, clamped 1..2): portrait gets ~2x,
	/// landscape/desktop keep the legacy sizing exactly.
	public static float TouchUiScale(Vector2 visibleSize) =>
		Mathf.Clamp(visibleSize.Y / 720f * 0.5f, 1f, 2f);

	/// Runtime-drawn filled disc (was three near-identical copies: the PASS/
	/// BLINK pads, the stick base ring, the stick knob). Fill `color`, bright
	/// white rim near the edge (rim alpha rides the fill's, so the disc reads
	/// on any background), optional feathered silhouette: `featherPx` > 0 fades
	/// the outer edge over that many pixels (the Compatibility renderer has no
	/// 2D MSAA, so textures get their own feather); 0 = hard edge.
	public static ImageTexture MakeDiscTexture(Color color, float radius, float rimPx, float featherPx)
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
				if (dist > radius)
				{
					continue;
				}

				Color c = dist > radius - rimPx
					? new Color(1f, 1f, 1f, Mathf.Min(1f, color.A + 0.15f))
					: color;
				if (featherPx > 0f)
				{
					c.A *= Mathf.Clamp((radius - dist) / featherPx, 0f, 1f);
				}
				image.SetPixel(x, y, c);
			}
		}
		return ImageTexture.CreateFromImage(image);
	}
}