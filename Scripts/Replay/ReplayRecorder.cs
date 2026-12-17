using System.Collections.Generic;
using System.IO;

using Godot;

namespace HungryHungryFellhounds;

/// Records the HUMAN PlayerCommands of a live match (replay system Phase 1).
/// Hooked at the command seam: MatchSimulation.EnqueueCommand (the solo human
/// router) + ApplyInput (every remote human command in Phase 5 multiplayer).
/// Both filter IsHuman, so AI commands are NOT recorded — the re-run re-decides
/// them identically (seeded RNG + identical state trajectory).
///
/// Dedupe: a pure-move command identical to the player's last recorded move is
/// dropped — the playback synthesizes the held move for ticks without a
/// recorded command, so the re-run steers identically (files stay tiny).
///
/// Tick stamps are RELATIVE to match start (tick 0 = first tick): a replay
/// re-runs in a sim whose TickIndex starts at the replay's own start tick.
public sealed class ReplayRecorder
{
	private readonly MatchSimulation _sim;
	private readonly MatchConfig _config;
	private readonly long _startTick;
	private readonly float _startSimTime;
	private readonly Vector2[] _lastMove;
	private readonly List<PlayerCommand> _commands = [];

	public ReplayRecorder(MatchSimulation sim, MatchConfig config)
	{
		_sim = sim;
		_config = config;
		_startTick = sim.TickIndex;
		_startSimTime = sim.SimTime;
		_lastMove = new Vector2[config.PlayerCount];
	}

	/// Record one command (the caller already filtered IsHuman). Unchanged pure
	/// moves are dropped; pass / blink requests always record.
	public void Record(PlayerCommand cmd)
	{
		int index = cmd.PlayerIndex;
		if (!cmd.PassRequested && !cmd.BlinkRequested)
		{
			if (cmd.Move == _lastMove[index])
			{
				return; // no-op: the steer is unchanged — playback holds it
			}
			_lastMove[index] = cmd.Move;
		}
		var stamped = cmd;
		stamped.Tick = cmd.Tick - _startTick;
		_commands.Add(stamped);
	}

	/// Capture the replay at match end — call AFTER FinalizeStats (the last
	/// carrier's hold must be closed into longest/total before the capture).
	public ReplayData Build()
	{
		var data = new ReplayData
		{
			// Deep-copy the config through the SAME binary format (task 42ee2a):
			// _config is the LIVE session config — a deferred save must not
			// serialize later mutations (a replay watched in between would
			// rewrite it). Recorded matches are seeded BY CONSTRUCTION:
			// StartGame assigns a seed whenever a recorder attaches, so the
			// re-run reproduces every RNG site (spawns, carrier pick,
			// hound-mode roll, AI rolls).
			Config = SnapshotConfig(_config),
			RecordedTicks = (int)(_sim.TickIndex - _startTick),
			DurationSeconds = _sim.SimTime - _startSimTime,
			WinnerIndex = _sim.Players.FindIndex(p => !p.Eliminated),
			TeleportEnabled = _sim.TeleportEnabled,
		};
		for (int i = 0; i < _sim.Players.Count; i++)
		{
			SimPlayer p = _sim.Players[i];
			data.Names.Add(p.Name);
			data.Colors.Add(p.Color.ToHtml());
			if (p.IsHuman)
			{
				data.HumanIndices.Add(i);
			}
			data.Stats.Add(new RecordedStats
			{
				Passes = p.Stats.Passes,
				Catches = p.Stats.Catches,
				Blinks = p.Stats.Blinks,
				SlingKills = p.Stats.SlingKills,
				AliveSeconds = p.Stats.AliveSeconds,
				LongestHold = p.Stats.LongestHold,
				TotalHold = p.Stats.TotalHold,
				Eliminated = p.Eliminated,
			});
		}
		data.Commands = _commands;
		return data;
	}

	/// Deep-copy a config through the same binary format it serializes with.
	private static MatchConfig SnapshotConfig(MatchConfig config)
	{
		using var ms = new MemoryStream();
		// leaveOpen: the writer/reader disposals must NOT close the stream —
		// the outer using owns it.
		using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
		{
			config.WriteTo(w);
		}
		ms.Position = 0;
		using var r = new BinaryReader(ms, System.Text.Encoding.UTF8, true);
		return MatchConfig.ReadFrom(r);
	}
}
