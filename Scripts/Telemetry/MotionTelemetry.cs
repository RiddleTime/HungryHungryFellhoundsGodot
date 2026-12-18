using System;
using System.Globalization;
using System.IO;
using System.Text;

using Godot;

namespace HungryHungryFellhounds;

/// Motion telemetry: a capped ring buffer of per-tick motion samples + a capped
/// event log, exported to CSV (or JSONL) on flush. OFF by default — the instance is null
/// without --telemetry and every record path is a null-conditional call (`Telemetry?.`), so
/// a run without --telemetry allocates nothing and pays no cost beyond one null check per tick.
///
/// Ring-buffer layout: one flat float[] with a fixed stride per tick (players are
/// padded to MatchConfig.MaxPlayers so the layout never changes mid-match).
/// When capacity is exceeded the OLDEST sample is overwritten (ring semantics) —
/// the buffer bounds memory for arbitrarily long sessions.
///
/// CSV schema (one file, two row kinds via the `kind` column):
///   tick rows:  kind,t,round,hound_x,hound_y,hound_vx,hound_vy,hound_speed,
///               hound_heading,hound_target,stone_x,stone_y,stone_state,
///               stone_holder,p0_x..p7_y (8 x [x,y,vx,vy])
///   event rows: kind,t,event,a,b   (pass/catch/bite/blink/charge; a/b = indices)
public sealed class MotionTelemetry
{
	/// Tick samples kept (60 ticks/s -> 200 s of game time).
	public const int TickCapacity = 12000;
	/// Events kept (pass/catch/bite/blink/charge are rare; 2000 is ample).
	public const int EventCapacity = 2000;

	/// Fixed floats per tick sample (see CSV schema above).
	private const int Stride = 1 + 1 + 6 + 1 + 4 + MatchConfig.MaxPlayers * 4; // 45

	private readonly string _path;
	private readonly float[] _ticks = new float[TickCapacity * Stride];
	private int _tickCount;   // samples written (capped at TickCapacity)
	private int _tickHead;    // next write slot (ring wrap)

	private readonly float[] _eventT = new float[EventCapacity];
	private readonly int[] _eventKind = new int[EventCapacity]; // kind id
	private readonly int[] _eventA = new int[EventCapacity];
	private readonly int[] _eventB = new int[EventCapacity];
	private int _eventCount;
	private int _eventHead;

	private static readonly string[] EventNames = { "pass", "catch", "bite", "blink", "charge" };

	public MotionTelemetry(string path)
	{
		_path = path;
	}

	/// Record one tick's motion state. Called from MatchSimulation.Tick — the
	/// caller null-checks the instance (`Telemetry?.`), so the off-path never
	/// reaches here.
	public void RecordTick(float t, int round, SimHound hound, SimStone stone,
		System.Collections.Generic.IReadOnlyList<SimPlayer> players)
	{
		_lastTickTime = t; // event stamps read this
		int slot = _tickHead * Stride;
		float[] buf = _ticks;
		buf[slot + 0] = t;
		buf[slot + 1] = round;
		buf[slot + 2] = hound.Position.X;
		buf[slot + 3] = hound.Position.Y;
		buf[slot + 4] = hound.Velocity.X;
		buf[slot + 5] = hound.Velocity.Y;
		buf[slot + 6] = hound.CurrentSpeed;
		buf[slot + 7] = hound.Heading;
		buf[slot + 8] = hound.TargetIndex;
		buf[slot + 9] = stone.Position.X;
		buf[slot + 10] = stone.Position.Y;
		buf[slot + 11] = (int)stone.State;
		buf[slot + 12] = stone.HolderIndex;
		for (int i = 0; i < MatchConfig.MaxPlayers; i++)
		{
			int pbase = slot + 13 + i * 4;
			if (i < players.Count)
			{
				SimPlayer p = players[i];
				buf[pbase + 0] = p.Position.X;
				buf[pbase + 1] = p.Position.Y;
				buf[pbase + 2] = p.Velocity.X;
				buf[pbase + 3] = p.Velocity.Y;
			}
			else
			{
				buf[pbase + 0] = float.NaN;
				buf[pbase + 1] = float.NaN;
				buf[pbase + 2] = float.NaN;
				buf[pbase + 3] = float.NaN;
			}
		}
		_tickHead = (_tickHead + 1) % TickCapacity;
		if (_tickCount < TickCapacity)
		{
			_tickCount++;
		}
	}

	/// Record one event (pass/catch/bite/blink/charge) with two index payloads.
	public void RecordEvent(string name, int a, int b)
	{
		int kind = Array.IndexOf(EventNames, name);
		if (kind < 0)
		{
			return;
		}
		_eventT[_eventHead] = _lastTickTime;
		_eventKind[_eventHead] = kind;
		_eventA[_eventHead] = a;
		_eventB[_eventHead] = b;
		_eventHead = (_eventHead + 1) % EventCapacity;
		if (_eventCount < EventCapacity)
		{
			_eventCount++;
		}
	}

	private float _lastTickTime;

	/// Write the CSV (or .jsonl by extension). Flush on exit; idempotent —
	/// repeated calls (check-quit path + tree exit) write once. NEVER throws:
	/// QuitClean runs this before GC/Quit — an exception here skips the quit and
	/// the check loop re-enters TryFinish forever (task 68340b).
	public void Flush()
	{
		if (_flushed)
		{
			return;
		}
		_flushed = true;
		try
		{
			string text = _path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase)
				? BuildJsonl()
				: BuildCsv();
			File.WriteAllText(_path, text);
			// The ring wrapped = the oldest samples were overwritten before the
			// flush; say so in the log so the CSV's length is trusted.
			string note = _tickCount >= TickCapacity ? " — buffer FULL, oldest samples dropped" : "";
			GD.Print($"[telemetry] wrote {_path}: {_tickCount} ticks, {_eventCount} events{note}");
		}
		catch (Exception e)
		{
			GD.PrintErr($"[telemetry] flush failed ({_path}): {e.Message}");
		}
	}

	private bool _flushed;

	private string BuildCsv()
	{
		var sb = new StringBuilder(TickCapacity * 96 + EventCapacity * 48);
		sb.Append("kind,t,round,hound_x,hound_y,hound_vx,hound_vy,hound_speed,hound_heading,hound_target,");
		sb.Append("stone_x,stone_y,stone_state,stone_holder");
		for (int i = 0; i < MatchConfig.MaxPlayers; i++)
		{
			sb.Append(CultureInfo.InvariantCulture, $",p{i}_x,p{i}_y,p{i}_vx,p{i}_vy");
		}
		sb.Append('\n');

		int start = _tickCount < TickCapacity ? 0 : _tickHead; // chronological
		for (int n = 0; n < _tickCount; n++)
		{
			int slot = ((start + n) % TickCapacity) * Stride;
			sb.Append("tick,");
			AppendFloat(sb, _ticks[slot + 0]);
			sb.Append(',');
			sb.Append((int)_ticks[slot + 1]);
			for (int f = 2; f < Stride; f++)
			{
				sb.Append(',');
				AppendFloat(sb, _ticks[slot + f]);
			}
			sb.Append('\n');
		}

		int estart = _eventCount < EventCapacity ? 0 : _eventHead;
		for (int n = 0; n < _eventCount; n++)
		{
			int e = (estart + n) % EventCapacity;
			sb.Append($"event,");
			AppendFloat(sb, _eventT[e]);
			sb.Append(',');
			sb.Append(EventNames[_eventKind[e]]);
			sb.Append(',');
			sb.Append(_eventA[e]);
			sb.Append(',');
			sb.Append(_eventB[e]);
			sb.Append('\n');
		}
		return sb.ToString();
	}

	private string BuildJsonl()
	{
		var sb = new StringBuilder(TickCapacity * 128 + EventCapacity * 64);
		int start = _tickCount < TickCapacity ? 0 : _tickHead;
		for (int n = 0; n < _tickCount; n++)
		{
			int slot = ((start + n) % TickCapacity) * Stride;
			sb.Append("{\"kind\":\"tick\",\"t\":");
			AppendFloat(sb, _ticks[slot + 0]);
			sb.Append(CultureInfo.InvariantCulture, $",\"round\":{(int)_ticks[slot + 1]},\"hound_x\":");
			AppendFloat(sb, _ticks[slot + 2]);
			sb.Append(",\"hound_y\":");
			AppendFloat(sb, _ticks[slot + 3]);
			sb.Append(",\"hound_vx\":");
			AppendFloat(sb, _ticks[slot + 4]);
			sb.Append(",\"hound_vy\":");
			AppendFloat(sb, _ticks[slot + 5]);
			sb.Append(",\"hound_speed\":");
			AppendFloat(sb, _ticks[slot + 6]);
			sb.Append(",\"hound_heading\":");
			AppendFloat(sb, _ticks[slot + 7]);
			sb.Append(CultureInfo.InvariantCulture, $",\"hound_target\":{(int)_ticks[slot + 8]},\"stone_x\":");
			AppendFloat(sb, _ticks[slot + 9]);
			sb.Append(",\"stone_y\":");
			AppendFloat(sb, _ticks[slot + 10]);
			sb.Append(CultureInfo.InvariantCulture, $",\"stone_state\":{(int)_ticks[slot + 11]},\"stone_holder\":{(int)_ticks[slot + 12]}");
			for (int i = 0; i < MatchConfig.MaxPlayers; i++)
			{
				int pbase = slot + 13 + i * 4;
				sb.Append(CultureInfo.InvariantCulture, $",\"p{i}_x\":");
				AppendFloat(sb, _ticks[pbase + 0]);
				sb.Append(",\"p{i}_y\":");
				AppendFloat(sb, _ticks[pbase + 1]);
				sb.Append(",\"p{i}_vx\":");
				AppendFloat(sb, _ticks[pbase + 2]);
				sb.Append(",\"p{i}_vy\":");
				AppendFloat(sb, _ticks[pbase + 3]);
			}
			sb.Append("}\n");
		}

		int estart = _eventCount < EventCapacity ? 0 : _eventHead;
		for (int n = 0; n < _eventCount; n++)
		{
			int e = (estart + n) % EventCapacity;
			sb.Append($"{{\"kind\":\"event\",\"t\":");
			AppendFloat(sb, _eventT[e]);
			sb.Append(CultureInfo.InvariantCulture, $",\"event\":\"{EventNames[_eventKind[e]]}\",\"a\":{_eventA[e]},\"b\":{_eventB[e]}}}");
			sb.Append('\n');
		}
		return sb.ToString();
	}

	private static void AppendFloat(StringBuilder sb, float value)
	{
		sb.Append(value.ToString("F3", CultureInfo.InvariantCulture));
	}
}
