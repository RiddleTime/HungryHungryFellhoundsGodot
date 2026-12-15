using Godot;
using System.IO;

namespace HungryHungryFellhounds;

/// A serializable snapshot of the match state — the net seam (Phase 4).
/// The host broadcasts these (~30 Hz, delta-encoded against each client's
/// last ack); clients reconcile their own player and interpolate everyone
/// else against them. Plain value data only: no node references, no RNG
/// state, binary-serializable.
public sealed class SimSnapshot
{
	public long Tick { get; set; }
	public float SimTime { get; set; }
	public int Round { get; set; }
	public float RoundTimeLeft { get; set; }

	// The felhound.
	public Vector2 HoundPosition { get; set; }
	public Vector2 HoundVelocity { get; set; }
	public float HoundHeading { get; set; }
	public bool HoundHasHeading { get; set; }
	public bool HoundSimEnabled { get; set; }

	// The felstone.
	public FelStoneState StoneState { get; set; }
	public int StoneHolderIndex { get; set; }
	public bool StoneVisible { get; set; }
	public Vector2 StonePosition { get; set; }

	// Every contestant's transform + holder / elimination state.
	public SimPlayerSnapshot[] Contestants { get; set; } = [];

	public void WriteTo(BinaryWriter w)
	{
		w.Write(Tick);
		w.Write(SimTime);
		w.Write(Round);
		w.Write(RoundTimeLeft);
		w.Write(HoundPosition.X);
		w.Write(HoundPosition.Y);
		w.Write(HoundVelocity.X);
		w.Write(HoundVelocity.Y);
		w.Write(HoundHeading);
		w.Write(HoundHasHeading);
		w.Write(HoundSimEnabled);
		w.Write((int)StoneState);
		w.Write(StoneHolderIndex);
		w.Write(StoneVisible);
		w.Write(StonePosition.X);
		w.Write(StonePosition.Y);
		w.Write(Contestants.Length);
		foreach (SimPlayerSnapshot contestant in Contestants)
		{
			contestant.WriteTo(w);
		}
	}

	public static SimSnapshot ReadFrom(BinaryReader r)
	{
		var snapshot = new SimSnapshot
		{
			Tick = r.ReadInt64(),
			SimTime = r.ReadSingle(),
			Round = r.ReadInt32(),
			RoundTimeLeft = r.ReadSingle(),
			HoundPosition = new Vector2(r.ReadSingle(), r.ReadSingle()),
			HoundVelocity = new Vector2(r.ReadSingle(), r.ReadSingle()),
			HoundHeading = r.ReadSingle(),
			HoundHasHeading = r.ReadBoolean(),
			HoundSimEnabled = r.ReadBoolean(),
			StoneState = (FelStoneState)r.ReadInt32(),
			StoneHolderIndex = r.ReadInt32(),
			StoneVisible = r.ReadBoolean(),
			StonePosition = new Vector2(r.ReadSingle(), r.ReadSingle()),
		};
		int count = r.ReadInt32();
		snapshot.Contestants = new SimPlayerSnapshot[count];
		for (int i = 0; i < count; i++)
		{
			snapshot.Contestants[i] = SimPlayerSnapshot.ReadFrom(r);
		}
		return snapshot;
	}
}

/// One contestant's transform + match-relevant state inside a snapshot.
public sealed class SimPlayerSnapshot
{
	public int Index { get; set; }
	public Vector2 Position { get; set; }
	public Vector2 Velocity { get; set; }
	public int Lives { get; set; }
	public bool IsHolder { get; set; }
	public bool Eliminated { get; set; }

	public void WriteTo(BinaryWriter w)
	{
		w.Write(Index);
		w.Write(Position.X);
		w.Write(Position.Y);
		w.Write(Velocity.X);
		w.Write(Velocity.Y);
		w.Write(Lives);
		w.Write(IsHolder);
		w.Write(Eliminated);
	}

	public static SimPlayerSnapshot ReadFrom(BinaryReader r) => new()
	{
		Index = r.ReadInt32(),
		Position = new Vector2(r.ReadSingle(), r.ReadSingle()),
		Velocity = new Vector2(r.ReadSingle(), r.ReadSingle()),
		Lives = r.ReadInt32(),
		IsHolder = r.ReadBoolean(),
		Eliminated = r.ReadBoolean(),
	};
}