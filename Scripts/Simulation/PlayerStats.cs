namespace HungryHungryFellhounds;

/// Per-contestant match statistics. Recorded by MatchSimulation at the existing
/// event sites (pass / catch / bite / blink / per-tick accumulation) and shown
/// on the game-over screen. PER-MATCH only: ResetMatch zeroes them (no
/// cross-match persistence). Plain C# — no Godot node APIs.
public sealed class PlayerStats
{
	/// Successful throws launched by this contestant.
	public int Passes { get; set; }

	/// Times the stone landed on this contestant.
	public int Catches { get; set; }

	/// Teleports (blinks) fired.
	public int Blinks { get; set; }

	/// SLING KILLS: passes launched while the hound was within Balance.SlingKillRange
	/// of the thrower — the pass redirects the hound, so its pursuit is "killed".
	public int SlingKills { get; set; }

	/// Seconds alive during LIVE play only — the 3-2-1 countdown and the frozen
	/// post-bite message beat do NOT count (gated on the hound being active).
	public float AliveSeconds { get; set; }

	/// Seconds of the hold in progress; flushed into LongestHold/TotalHold on
	/// every pass, bite, and match end (FinalizeStats).
	public float CurrentHold { get; set; }

	/// Longest continuous carry (seconds).
	public float LongestHold { get; set; }

	/// Cumulative carry time (seconds).
	public float TotalHold { get; set; }

	/// Close the hold in progress into the longest/total accumulators.
	public void FlushHold()
	{
		if (CurrentHold > LongestHold)
		{
			LongestHold = CurrentHold;
		}
		TotalHold += CurrentHold;
		CurrentHold = 0f;
	}

	public void Reset()
	{
		Passes = 0;
		Catches = 0;
		Blinks = 0;
		SlingKills = 0;
		AliveSeconds = 0f;
		CurrentHold = 0f;
		LongestHold = 0f;
		TotalHold = 0f;
	}
}