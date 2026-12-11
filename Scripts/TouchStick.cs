using Godot;

namespace HungryHungryFellhounds;

/// On-screen virtual joystick for P1 movement on touch devices (Chromebook /
/// Android) — the bottom-left mirror of TouchPads (PASS, bottom-right).
/// Analog: the stick direction has magnitude 0..1, so a half-deflected stick
/// runs at half speed. Feeds Player.HumanInput() through its Direction
/// property (Main wires the stick to every contestant — no static singleton);
/// keyboard input wins whenever it is non-zero. Only created on touch devices.
///
/// Main gates it with Active: while the menu / game-over overlay is up the
/// stick ignores touches (MouseFilter Ignore) so "tap to start" works anywhere,
/// including over the stick's corner.
public partial class TouchStick : CanvasLayer
{
	private const float BaseRadius = 90f;
	private const float KnobRadius = 36f;
	private const float EdgeMargin = 10f;

	/// Current stick direction (analog, magnitude 0..1). Zero when idle.
	public Vector2 Direction { get; private set; } = Vector2.Zero;

	private bool _active;
	private Control _base = null!;
	private Control _knob = null!;
	private int _activeTouch = -1;

	public bool Active
	{
		get => _active;
		set
		{
			if (_active == value)
			{
				return;
			}
			_active = value;
			if (_base != null)
			{
				_base.MouseFilter = value
					? Control.MouseFilterEnum.Stop
					: Control.MouseFilterEnum.Ignore;
			}
			if (!value)
			{
				ReleaseStick();
			}
		}
	}

	public override void _Ready()
	{
		if (!DisplayServer.IsTouchscreenAvailable())
		{
			QueueFree();
			return;
		}

		// Base: a square Control hugging the bottom-left corner. MouseFilter is
		// gated by Active (see above) so it only eats touches during play.
		_base = new Control
		{
			Name = "StickBase",
			Size = new Vector2(BaseRadius * 2f, BaseRadius * 2f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_base.AddChild(new TextureRect
		{
			Texture = MakeRingTexture(),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		});
		AddChild(_base);

		// Knob rides along with the finger, clamped inside the base ring.
		_knob = new Control
		{
			Name = "StickKnob",
			Size = new Vector2(KnobRadius * 2f, KnobRadius * 2f),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_knob.AddChild(new TextureRect
		{
			Texture = MakeKnobTexture(),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		});
		_base.AddChild(_knob);

		_base.GuiInput += OnGuiInput;
		RecenterKnob();
		UpdateBasePosition();
	}

	/// Keep the stick hugging the bottom-left corner of the viewport, whatever
	/// the window/aspect ratio is (stretch mode "expand" changes the size).
	public override void _Process(double delta)
	{
		UpdateBasePosition();
	}

	private void UpdateBasePosition()
	{
		if (_base == null)
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		_base.Position = new Vector2(EdgeMargin, viewport.Y - BaseRadius * 2f - EdgeMargin);
	}

	private void OnGuiInput(InputEvent e)
	{
		switch (e)
		{
			case InputEventScreenTouch touch:
				if (touch.Pressed && _activeTouch == -1)
				{
					_activeTouch = touch.Index;
					UpdateStick(touch.Position);
				}
				else if ((!touch.Pressed || touch.Canceled) && touch.Index == _activeTouch)
				{
					ReleaseStick();
				}
				break;

			case InputEventScreenDrag drag:
				if (drag.Index == _activeTouch)
				{
					UpdateStick(drag.Position);
				}
				break;
		}
	}

	private void UpdateStick(Vector2 touchPosition)
	{
		Vector2 center = _base.Position + _base.Size / 2f;
		Vector2 offset = touchPosition - center;
		if (offset.Length() > BaseRadius)
		{
			offset = offset.Normalized() * BaseRadius;
		}

		Direction = offset / BaseRadius; // analog magnitude 0..1
		_knob.Position = _base.Size / 2f - new Vector2(KnobRadius, KnobRadius) + offset;
	}

	private void ReleaseStick()
	{
		_activeTouch = -1;
		Direction = Vector2.Zero;
		RecenterKnob();
	}

	private void RecenterKnob()
	{
		// Non-touch devices free this node in _Ready (no stick is built), so
		// knob/base stay null and the Active setter must not dereference them.
		if (_knob == null || _base == null)
		{
			return;
		}
		_knob.Position = _base.Size / 2f - new Vector2(KnobRadius, KnobRadius);
	}

	/// Translucent disk with a bright outer rim, drawn at runtime (no asset
	/// files) — same style as the PASS pad.
	private static Texture2D MakeRingTexture()
	{
		int size = (int)(BaseRadius * 2f);
		var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		image.Fill(Colors.Transparent);

		float center = size / 2f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float dist = new Vector2(x - center + 0.5f, y - center + 0.5f).Length();
				if (dist <= BaseRadius)
				{
					image.SetPixel(x, y, dist > BaseRadius - 5f
						? new Color(1f, 1f, 1f, 0.5f)
						: new Color(0.2f, 0.7f, 0.95f, 0.28f));
				}
			}
		}
		return ImageTexture.CreateFromImage(image);
	}

	/// Solid knob with a white rim, drawn at runtime.
	private static Texture2D MakeKnobTexture()
	{
		int size = (int)(KnobRadius * 2f);
		var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		image.Fill(Colors.Transparent);

		float center = size / 2f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float dist = new Vector2(x - center + 0.5f, y - center + 0.5f).Length();
				if (dist <= KnobRadius)
				{
					image.SetPixel(x, y, dist > KnobRadius - 4f
						? new Color(1f, 1f, 1f, 0.85f)
						: new Color(0.2f, 0.7f, 0.95f, 0.6f));
				}
			}
		}
		return ImageTexture.CreateFromImage(image);
	}
}