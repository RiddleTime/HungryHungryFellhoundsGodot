using Godot;

namespace HungryHungryFellhounds;

/// On-screen virtual joystick for P1 movement — the bottom-left mirror of
/// TouchPads (PASS, bottom-right). Analog: the stick direction has magnitude
/// 0..1, so a half-deflected stick runs at half speed. AppFlow reads it through
/// its Direction property in Touch input mode. AppFlow builds it ALWAYS (Phase 4:
/// Touch mode is forceable on any device); AppFlow activates it only when
/// InputMode == Touch and the match is live (ApplyTouchUi).
///
/// AppFlow gates it with Active: while the menu / game-over overlay is up (or the
/// mode is not Touch) the stick ignores touches (MouseFilter Ignore) so
/// "tap to start" works anywhere, including over the stick's corner.
///
/// Sizing is touch-scale aware (2026-12-18, phone feedback): base/knob radii and
/// the edge margin scale by Ui.TouchUiScale (portrait phones stretch the canvas
/// only ~1.1x, leaving a small stick); rebuilt when the scale changes. Desktop
/// and landscape keep scale 1 = the legacy sizing.
public partial class TouchStick : CanvasLayer
{
	private const float BaseRadius = 90f;
	private const float KnobRadius = 36f;
	private const float EdgeMargin = 24f;

	/// Current stick direction (analog, magnitude 0..1). Zero when idle.
	public Vector2 Direction { get; private set; } = Vector2.Zero;

	private bool _active;
	private Control _base = null!;
	private Control _knob = null!;
	private TextureRect _baseTex = null!;
	private TextureRect _knobTex = null!;
	private int _activeTouch = -1;
	private float _scale = 1f;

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
		// Base: a square Control hugging the bottom-left corner. MouseFilter is
		// gated by Active (see above) so it only eats touches during play.
		_base = new Control
		{
			Name = "StickBase",
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_baseTex = new TextureRect { MouseFilter = Control.MouseFilterEnum.Ignore };
		_base.AddChild(_baseTex);
		AddChild(_base);

		// Knob rides along with the finger, clamped inside the base ring.
		_knob = new Control
		{
			Name = "StickKnob",
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_knobTex = new TextureRect { MouseFilter = Control.MouseFilterEnum.Ignore };
		_knob.AddChild(_knobTex);
		_base.AddChild(_knob);

		_base.GuiInput += OnGuiInput;
		ApplyScale(Ui.TouchUiScale(GetViewport().GetVisibleRect().Size));
	}

	/// Keep the stick hugging the bottom-left corner of the viewport, whatever
	/// the window/aspect ratio is (stretch mode "expand" changes the size);
	/// re-scale when the touch scale changes (orientation flip).
	public override void _Process(double delta)
	{
		float scale = Ui.TouchUiScale(GetViewport().GetVisibleRect().Size);
		if (Mathf.Abs(scale - _scale) > 0.01f)
		{
			ApplyScale(scale);
		}
		UpdateBasePosition();
	}

	private float BaseR => BaseRadius * _scale;

	private float KnobR => KnobRadius * _scale;

	private void ApplyScale(float scale)
	{
		_scale = scale;
		float br = BaseR;
		float kr = KnobR;
		_base.Size = new Vector2(br * 2f, br * 2f);
		_baseTex.Texture = Ui.MakeDiscTexture(new Color(0.2f, 0.7f, 0.95f, 0.28f), br, 5f, 0f);
		_knob.Size = new Vector2(kr * 2f, kr * 2f);
		_knobTex.Texture = Ui.MakeDiscTexture(new Color(0.2f, 0.7f, 0.95f, 0.6f), kr, 4f, 0f);
		RecenterKnob();
		UpdateBasePosition();
	}

	private void UpdateBasePosition()
	{
		if (_base == null)
		{
			return;
		}
		Vector2 viewport = GetViewport().GetVisibleRect().Size;
		float margin = EdgeMargin * _scale;
		_base.Position = new Vector2(margin, viewport.Y - BaseR * 2f - margin);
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
		float br = BaseR;
		Vector2 center = _base.Position + _base.Size / 2f;
		Vector2 offset = touchPosition - center;
		if (offset.Length() > br)
		{
			offset = offset.Normalized() * br;
		}

		Direction = offset / br; // analog magnitude 0..1
		_knob.Position = _base.Size / 2f - new Vector2(KnobR, KnobR) + offset;
	}

	private void ReleaseStick()
	{
		_activeTouch = -1;
		Direction = Vector2.Zero;
		RecenterKnob();
	}

	private void RecenterKnob()
	{
		// Defensive guard: knob/base are built in _Ready (the stick is always
		// created now), but never dereference a null just in case.
		if (_knob == null || _base == null)
		{
			return;
		}
		_knob.Position = _base.Size / 2f - new Vector2(KnobR, KnobR);
	}
}
