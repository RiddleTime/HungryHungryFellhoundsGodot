using Godot;
using System.IO;

namespace HungryHungryFellhounds;

/// One player's intent for one simulation tick — the single input currency
/// every source feeds the match (Phase 1 foundations refactor):
///   - the human input router (keyboard / mouse / touch),
///   - the AI brain (PlayerBrain's decisions),
///   - the network layer (Phase 4: remote players' commands).
///
/// MatchSimulation.Tick consumes the command queue. Every command is a
/// REQUEST, not a fact: the sim validates it (holder / cooldown gates) when
/// it consumes it — that is what lets the host-authoritative netcode
/// (Phase 4) treat client input exactly like local input.
///
/// Serializable: WriteTo / ReadFrom round-trip through a binary stream (the
/// net phase sends these over the wire).
public struct PlayerCommand
{
	/// The contestant this command is for (SimPlayer.Index).
	public int PlayerIndex { get; set; }

	/// This tick's steer vector (the direction the contestant runs).
	public Vector2 Move { get; set; }

	/// A pass request this tick. AimPoint is where the passer aims (cursor /
	/// steer direction); the sim resolves the receiver when it consumes this.
	public bool PassRequested { get; set; }
	public Vector2 AimPoint { get; set; }

	/// A blink (teleport) request this tick. BlinkDestination is the requested
	/// spot; the sim clamps it inside the arena.
	public bool BlinkRequested { get; set; }
	public Vector2 BlinkDestination { get; set; }

	/// The simulation tick this command was made for (ordering / the net
	/// phase's reconciliation ring buffer).
	public long Tick { get; set; }

	public void WriteTo(BinaryWriter w)
	{
		w.Write(PlayerIndex);
		w.Write(Move.X);
		w.Write(Move.Y);
		w.Write(PassRequested);
		w.Write(AimPoint.X);
		w.Write(AimPoint.Y);
		w.Write(BlinkRequested);
		w.Write(BlinkDestination.X);
		w.Write(BlinkDestination.Y);
		w.Write(Tick);
	}

	public static PlayerCommand ReadFrom(BinaryReader r) => new()
	{
		PlayerIndex = r.ReadInt32(),
		Move = new Vector2(r.ReadSingle(), r.ReadSingle()),
		PassRequested = r.ReadBoolean(),
		AimPoint = new Vector2(r.ReadSingle(), r.ReadSingle()),
		BlinkRequested = r.ReadBoolean(),
		BlinkDestination = new Vector2(r.ReadSingle(), r.ReadSingle()),
		Tick = r.ReadInt64(),
	};
}