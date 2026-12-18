using System;

using Godot;

namespace HungryHungryFellhounds;

/// Replay playback owner class (task 689afc): the feed, pause, speed, seek and
/// the save prompt live here — they used to span 6 AppFlow fields plus Main's
/// tick loop (Main is construction + wiring only). AppFlow delegates: Main
/// calls ONE method (AppFlow.StepReplay -> Step), which runs the playback
/// frame: paused freezes everything; otherwise the beat advances by dt*Speed
/// and Speed sim ticks run, feed + HUD refresh before each tick (the exact
/// point the human router feeds), then view sync + physics sampling.
public sealed class ReplayPlayback
{
	/// Seek step (A/D keys and the -10s/+10s buttons).
	public const float SeekSeconds = 10f;

	private readonly MatchSimulation _sim;
	private readonly Hud _hud;
	private readonly ReplayControls _controls;
	/// Advance the beats (AppFlow owns the countdown / bite-message / victory).
	private readonly Action<float> _processBeat;
	/// Sync the view adapters from the sim state (AppFlow owns them).
	private readonly Action _syncViews;
	/// Per-frame physics-quality sampling (AppFlow's CheckRunner).
	private readonly Action _samplePhysics;
	/// Restart the watched replay from tick 0 (AppFlow.StartReplay).
	private readonly Action<ReplayData> _restart;
	/// Live state reader — the control gates and the seek stop read it.
	private readonly Func<GameState> _state;

	/// The watched replay (the save target once a live match captures one).
	public ReplayData? Data { get; private set; }
	/// The playback feeder during a replay re-run.
	public ReplayFeeder? Feed { get; private set; }
	/// Total recorded ticks of the watched replay (duration-bar denominator).
	public long TotalTicks { get; private set; }
	/// Pause / resume state (Space or the PAUSE button).
	public bool Paused { get; private set; }
	/// Re-run speed 1x / 2x / 4x (F or the SPEED button).
	public int Speed { get; private set; } = 1;
	/// True while watching a recorded replay (score-screen re-watch gate).
	public bool InSession { get; private set; }
	/// Auto-save OFF: the game-over screen asks "Save replay?" (Space = save).
	public bool AwaitingSave { get; private set; }

	public ReplayPlayback(
		MatchSimulation sim,
		Hud hud,
		ReplayControls controls,
		Action<float> processBeat,
		Action syncViews,
		Action samplePhysics,
		Action<ReplayData> restart,
		Func<GameState> state)
	{
		_sim = sim;
		_hud = hud;
		_controls = controls;
		_processBeat = processBeat;
		_syncViews = syncViews;
		_samplePhysics = samplePhysics;
		_restart = restart;
		_state = state;
	}

	// ---------- Session lifecycle ----------

	/// Start watching (AppFlow.StartReplay): fresh feeder at the sim's current
	/// tick, duration-bar denominator, controls visible — pause resets, speed
	/// carries over from the previous watch.
	public void Begin(ReplayData data)
	{
		Data = data;
		Feed = new ReplayFeeder(data.Commands, data.HumanIndices, _sim.TickIndex, data.PlayerCount);
		TotalTicks = data.RecordedTicks;
		Paused = false;
		AwaitingSave = false;
		InSession = true;
		_controls.Visible = true;
		_controls.SetPauseLabel(false);
		_controls.SetSpeedLabel(Speed);
	}

	/// Leave the session (AppFlow.ExitToMenu): drop the watched data, the
	/// feeder and the save prompt.
	public void Clear()
	{
		Data = null;
		Feed = null;
		InSession = false;
		AwaitingSave = false;
	}

	/// A live match captured its replay at game over (recorder side): it
	/// becomes the save target for the auto-save / save-prompt flow.
	public void Capture(ReplayData data) => Data = data;

	/// Auto-save OFF: arm the game-over "Save replay?" prompt.
	public void ArmSavePrompt() => AwaitingSave = true;

	/// Replay controls live while the re-run plays AND on its score screen
	/// (restart / backward seek re-enter playback from the stats table).
	private bool Active =>
		_state() == GameState.Replay || (_state() == GameState.GameOver && InSession);

	// ---------- Tick driver (Main calls ONE method through AppFlow) ----------

	/// One physics frame of playback (Main calls it only in the Replay state):
	/// paused freezes everything; otherwise the beat advances by dt*Speed and
	/// Speed sim ticks run — feed + HUD refresh before each tick (the ordering
	/// the human router feeds), then view sync + physics sampling.
	public void Step(float dt)
	{
		if (Paused)
		{
			return;
		}
		_processBeat(dt * Speed);
		for (int i = 0; i < Speed; i++)
		{
			if (_state() != GameState.Replay)
			{
				break; // the beat ended the match mid-loop (EndGame) — no ghost ticks past the recorded end
			}
			Feed?.Feed(_sim);
			UpdateUi();
			_sim.Tick(dt);
		}
		_syncViews();
		_samplePhysics();
	}

	// ---------- Controls ----------

	/// Pause / resume the re-run (Space or the PAUSE button).
	public void TogglePause()
	{
		if (_state() != GameState.Replay)
		{
			return;
		}
		Paused = !Paused;
		UpdateUi();
	}

	/// Cycle the re-run speed 1x -> 2x -> 4x -> 1x (F or the SPEED button).
	public void CycleSpeed()
	{
		if (_state() != GameState.Replay)
		{
			return;
		}
		Speed = Speed >= 4 ? 1 : Speed * 2;
		UpdateUi();
	}

	/// Seek +/- SeekSeconds (A/D, arrows, or the buttons). Backward seeks
	/// restart from tick 0 and fast-forward to the target (the sim is fast and
	/// deterministic — a few hundred ticks are instant). From the score screen,
	/// backward re-enters playback; forward is a no-op (the match is over).
	public void Seek(float seconds)
	{
		if (!Active || Data is null || Feed is null)
		{
			return;
		}
		int ticks = (int)(seconds * CheckRunner.TicksPerSecond); // physics ticks at the project tick rate
		if (ticks < 0)
		{
			long target = Feed.Elapsed(_sim.TickIndex) + ticks;
			_restart(Data); // restart, then fast-forward to the target
			if (target > 0)
			{
				FastForward((int)Math.Min(target, int.MaxValue));
			}
		}
		else
		{
			FastForward(ticks);
		}
		UpdateUi();
	}

	/// Restart the watched replay from tick 0 (R or the RESTART button) —
	/// works from playback AND the replay score screen.
	public void Restart()
	{
		if (Active && Data is not null)
		{
			_restart(Data);
		}
	}

	/// Save the captured replay (auto-save ON, or the game-over confirm when
	/// OFF). No-op when nothing is captured.
	public void Save()
	{
		if (Data is null)
		{
			return;
		}
		string? path = ReplayFile.Save(Data);
		if (path is not null)
		{
			GD.Print($"[replay] saved {path}");
		}
	}

	/// The game-over save prompt consumed (Space): save, then clear the prompt.
	public void ConsumeSavePrompt()
	{
		Save();
		AwaitingSave = false;
	}

	/// Run the sim forward `ticks` ticks with the recorded feed AND the beat
	/// (countdown / bite message / victory advance too — without the beat the
	/// intro never ends and the sim stays frozen at the round start); stops
	/// early if the match ends mid-seek.
	private void FastForward(int ticks)
	{
		float dt = 1f / CheckRunner.TicksPerSecond;
		for (int i = 0; i < ticks; i++)
		{
			if (_state() != GameState.Replay)
			{
				break;
			}
			_processBeat(dt);
			Feed?.Feed(_sim);
			_sim.Tick(dt);
		}
		_syncViews();
	}

	/// Push the current playback state to the HUD bar + control buttons.
	private void UpdateUi()
	{
		if (Feed is null)
		{
			return;
		}
		_hud.SetReplayProgress(Feed.Elapsed(_sim.TickIndex), TotalTicks, Speed, Paused);
		_controls.SetPauseLabel(Paused);
		_controls.SetSpeedLabel(Speed);
	}
}