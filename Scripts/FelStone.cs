using Godot;
using System;

namespace HungryHungryFellhounds;

public enum FelStoneState
{
	Held,
	Flying,
}

/// The felstone: the hot-potato item whose dark energy draws the felhound.
/// The current carrier holds it; a pass launches it toward the receiver, and
/// (handled by Main) the hound retargets the moment the stone leaves a hand.
public partial class FelStone : Node2D
{
	public const float Radius = 14f;
	// Passes zip: the stone is a hot potato, not a lob — ~2200 u/s crosses the
	// arena in ~0.45 s so the hound (and the receiver) must react now.
	public const float FlySpeed = 2200f;
	private const float HoldOffset = 34f; // carried slightly ahead of the carrier

	public FelStoneState State { get; private set; } = FelStoneState.Held;
	public Player? Holder { get; private set; }

	/// The intended receiver while a pass is in flight (null when held).
	public Player? FlyTarget { get; private set; }

	/// Fired when a pass lands on the intended receiver.
	public event Action<FelStone>? Arrived;

	private Vector2 _flyFrom;
	private float _flyT;
	private float _flyDist;
	private float _pulse;
	private CircleBlob _glow = null!;

	public override void _Ready()
	{
		BuildVisuals();
	}

	public void AttachTo(Player holder)
	{
		State = FelStoneState.Held;
		Holder = holder;
		FlyTarget = null;
		Visible = true;
	}

	public void FlyTo(Player target)
	{
		State = FelStoneState.Flying;
		Holder = null;
		FlyTarget = target;
		_flyFrom = GlobalPosition;
		_flyDist = Mathf.Max(1f, _flyFrom.DistanceTo(target.GlobalPosition));
		_flyT = 0f;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_pulse += dt;

		switch (State)
		{
			case FelStoneState.Held:
				if (Holder != null && GodotObject.IsInstanceValid(Holder))
				{
					Vector2 ahead = Holder.Velocity.LengthSquared() > 1f
						? Holder.Velocity.Normalized()
						: Vector2.Up;
					GlobalPosition = Holder.GlobalPosition + ahead * HoldOffset;
				}
				break;

			case FelStoneState.Flying:
				_flyT += FlySpeed * dt / _flyDist;
				GlobalPosition = _flyFrom.Lerp(FlyTarget!.GlobalPosition, Mathf.Clamp(_flyT, 0f, 1f));
				if (_flyT >= 1f)
				{
					Arrived?.Invoke(this);
				}
				break;
		}

		// Fel-energy pulse so the stone reads as "the attracted item".
		float scale = 1f + 0.12f * Mathf.Sin(_pulse * 6f);
		_glow.Scale = new Vector2(scale, scale);
	}

	private void BuildVisuals()
	{
		// CircleBlobs draw runtime circles (optionally anti-aliased) in place
		// of the old circular Polygon2Ds.
		_glow = new CircleBlob
		{
			Color = new Color(0.95f, 0.45f, 0.1f, 0.4f),
			Radius = Radius + 8f,
		};
		AddChild(_glow);
		AddChild(new CircleBlob
		{
			Color = new Color(0.9f, 0.55f, 0.2f),
			Radius = Radius,
		});
		AddChild(new CircleBlob
		{
			Color = new Color(1f, 0.85f, 0.5f, 0.8f),
			Radius = Radius * 0.4f,
			Offset = new Vector2(-Radius * 0.3f, -Radius * 0.3f),
		});
	}
}
