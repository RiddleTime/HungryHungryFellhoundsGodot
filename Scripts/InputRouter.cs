using Godot;
using System;

using static HungryHungryFellhounds.Balance;

namespace HungryHungryFellhounds;

/// The input router (Phase 1 split from Main): turns human input
/// (keyboard / mouse / touch — routed by InputOptions.Mode) into
/// PlayerCommand instances the simulation consumes. Every input is a command
/// (Phase 1): move vectors + the discrete pass / blink requests. The AI brain
/// emits its own commands; this router is the human side of the same currency.
///
/// The app-state gates (Playing / Demo, the round-intro countdown) read the
/// AppFlow state machine — the router never duplicates the state machine.
public sealed class InputRouter
{
	/// How far along the facing the direction-based pass aim point sits
	/// (Phase 4: Touch / KeyboardOnly aim along the steer direction).
	private const float AimDistance = 600f;

	private readonly MatchSimulation _sim;
	private readonly TouchStick _touchStick;
	private readonly Func<Vector2> _getMousePos;

	/// The app state machine (wired by Main after construction; the state
	/// gates below read it).
	public AppFlow Flow { get; set; } = null!;

	public InputRouter(MatchSimulation sim, TouchStick touchStick, Func<Vector2> getMousePos)
	{
		_sim = sim;
		_touchStick = touchStick;
		_getMousePos = getMousePos;
	}

	/// True when the input scheme uses the mouse (clicks to pass / blink).
	public static bool MouseMode =>
		InputOptions.Mode == InputMode.KeyboardMouse || InputOptions.Mode == InputMode.MouseOnly;

	/// Feed player 0's move command (human input only — AI contestants steer
	/// through their own brains). Called at physics-tick time, exactly where
	/// the old InputState.Move was sampled.
	public void FeedHumanMove()
	{
		if (_sim.Players.Count == 0 || !_sim.Players[0].IsHuman)
		{
			return;
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = 0,
			Move = HumanMoveVector(),
			Tick = _sim.TickIndex,
		});
	}

	/// Human pass (Space / PASS pad / left-click): enqueue a pass command —
	/// the sim validates (holder / cooldown) and executes it on the next tick;
	/// the Passed event fires the SFX + log. The aim point is routed by the
	/// input mode (cursor for mouse modes, steer direction otherwise).
	public void RequestPass(int fromIndex)
	{
		if ((Flow.State != GameState.Playing && Flow.State != GameState.Demo)
			|| Flow.RoundIntro > 0f)
		{
			return;
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = fromIndex,
			PassRequested = true,
			AimPoint = AimPointFor(fromIndex),
			Tick = _sim.TickIndex,
		});
	}

	/// Human teleport entry (E key / right-click / BLINK pad, per the input
	/// mode): enqueue a blink command — the sim checks the cooldown and fires
	/// the blink (Blinked / BlinkDenied events). Mouse modes blink to the
	/// cursor; Touch / KeyboardOnly blink along the steer direction.
	public void RequestBlink()
	{
		if (Flow.State != GameState.Playing || Flow.RoundIntro > 0f)
		{
			return;
		}
		SimPlayer p1 = _sim.Players[0];
		Vector2 destination;
		switch (InputOptions.Mode)
		{
			case InputMode.KeyboardMouse:
			case InputMode.MouseOnly:
				destination = _getMousePos();
				break;
			default:
			{
				Vector2 dir = HumanMoveVector();
				if (dir.LengthSquared() < 0.001f)
				{
					return; // not steering: nowhere to blink
				}
				destination = p1.Position + dir.Normalized() * TouchBlinkDistance;
				break;
			}
		}
		_sim.EnqueueCommand(new PlayerCommand
		{
			PlayerIndex = 0,
			BlinkRequested = true,
			BlinkDestination = destination,
			Tick = _sim.TickIndex,
		});
	}

	/// Mouse input: a left click PASSES and a right click TELEPORTS during
	/// play. Only in the mouse input modes (KeyboardMouse / MouseOnly); the
	/// menu, demo, and keyboard/touch modes keep their own handling. Called
	/// from Main._UnhandledInput.
	public void HandleMouseClick(InputEvent @event)
	{
		if (Flow.State != GameState.Playing || !MouseMode)
		{
			return;
		}
		if (@event is InputEventMouseButton { Pressed: true } btn)
		{
			int button = (int)btn.ButtonIndex;
			if (button == 1)
			{
				RequestPass(0);
			}
			else if (button == 2)
			{
				RequestBlink();
			}
		}
	}

	/// The human pass aim point, routed by the input mode (Phase 4): mouse modes
	/// aim at the cursor; Touch / KeyboardOnly aim along the steer direction (a
	/// point far along the facing — the contestant nearest it wins). Both reuse
	/// the cursor-nearest choice.
	private Vector2 AimPointFor(int fromIndex)
	{
		switch (InputOptions.Mode)
		{
			case InputMode.KeyboardMouse:
			case InputMode.MouseOnly:
				return _getMousePos();
			default:
			{
				SimPlayer p = _sim.Players[fromIndex];
				Vector2 dir = HumanMoveVector();
				if (dir.LengthSquared() < 0.001f)
				{
					return p.Position; // stationary: aim at self -> nearest rival
				}
				return p.Position + dir.Normalized() * AimDistance;
			}
		}
	}

	/// Human movement steer (player 0), routed by the input mode (Phase 4):
	/// Touch -> stick; KeyboardOnly / KeyboardMouse -> keyboard (in Keyboard+mouse
	/// the mouse does NOT steer — it only clicks/aims); MouseOnly -> mouse-follow.
	///
	/// Orientation (Phase 3a): the 3D view maps sim +y to screen UP (the camera
	/// sits on -Z), while screen-convention input (GetVector / stick) reports
	/// down-positive y. The screen-convention paths flip y at this boundary so
	/// W / stick-up move UP on screen. Mouse-follow is already in sim space
	/// (cursor unprojection) — no flip.
	private Vector2 HumanMoveVector()
	{
		switch (InputOptions.Mode)
		{
			case InputMode.Touch:
			{
				Vector2 stick = _touchStick?.Direction ?? Vector2.Zero;
				return new Vector2(stick.X, -stick.Y);
			}

			case InputMode.KeyboardOnly:
			case InputMode.KeyboardMouse:
			{
				Vector2 v = Input.GetVector("move_left", "move_right", "move_up", "move_down");
				return new Vector2(v.X, -v.Y);
			}

			case InputMode.MouseOnly:
				return MouseFollowSteer();

			default:
				return Vector2.Zero;
		}
	}

	/// Mouse-follow steer: the cursor direction beyond the dead zone.
	private Vector2 MouseFollowSteer()
	{
		Vector2 toMouse = _getMousePos() - _sim.Players[0].Position;
		if (toMouse.LengthSquared() > MouseDeadZone * MouseDeadZone)
		{
			return toMouse.Normalized();
		}
		return Vector2.Zero;
	}
}