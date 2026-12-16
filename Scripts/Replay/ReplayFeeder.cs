using System;
using System.Collections.Generic;

using Godot;

namespace HungryHungryFellhounds;

/// Feeds a recorded replay back into a live MatchSimulation (replay system
/// Phase 2): one Feed call per physics tick, BEFORE the tick — exactly where
/// the human router feeds its commands, so the re-run's command consumption
/// ordering matches the recorded match.
///
/// Dedup-safe re-run: the recorder drops unchanged pure-move commands; the
/// feeder synthesizes the player's HELD move for every tick without a recorded
/// move command, so unchanged steers persist and the re-run steers identically.
public sealed class ReplayFeeder
{
	private readonly IReadOnlyList<PlayerCommand> _commands;
	private readonly IReadOnlyList<int> _humans;
	private readonly long _startTick;
	private readonly Vector2[] _lastMove;
	private readonly bool[] _moveFed;
	private int _index;

	public ReplayFeeder(
		IReadOnlyList<PlayerCommand> commands,
		IReadOnlyList<int> humans,
		long startTick,
		int playerCount)
	{
		_commands = commands;
		_humans = humans;
		_startTick = startTick;
		_lastMove = new Vector2[playerCount];
		_moveFed = new bool[playerCount];
	}

	/// Ticks elapsed since the replay started (for the HUD duration bar;
	/// clamped at 0 — the sim tick never runs before the recorded start).
	public long Elapsed(long simTick) => Math.Max(0L, simTick - _startTick);

	/// Feed the tick about to run: recorded commands stamped for this tick (or
	/// older — defensive catch-up), then the synthesized held move for every
	/// human without a recorded move command this tick.
	public void Feed(MatchSimulation sim)
	{
		long relative = sim.TickIndex - _startTick;
		for (int i = 0; i < _moveFed.Length; i++)
		{
			_moveFed[i] = false;
		}
		while (_index < _commands.Count && _commands[_index].Tick <= relative)
		{
			PlayerCommand cmd = _commands[_index];
			sim.EnqueueCommand(cmd);
			if (!cmd.PassRequested && !cmd.BlinkRequested)
			{
				_lastMove[cmd.PlayerIndex] = cmd.Move;
				_moveFed[cmd.PlayerIndex] = true;
			}
			_index++;
		}
		foreach (int human in _humans)
		{
			if (!_moveFed[human])
			{
				// No recorded move this tick: hold the last steer (the dedup
				// dropped an unchanged one — the re-run must keep running).
				sim.EnqueueCommand(new PlayerCommand
				{
					PlayerIndex = human,
					Move = _lastMove[human],
					Tick = sim.TickIndex,
				});
			}
		}
	}
}
