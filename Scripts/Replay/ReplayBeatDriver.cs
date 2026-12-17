namespace HungryHungryFellhounds;

/// The headless replay beat contract — single source (task a579c0): intro
/// countdown -> GO, bites straight to the next round (re-resolving the hound
/// mode), the victory beat (bites suppressed) then stop. Tick-aligned, and the
/// beats advance BEFORE feed+tick — the same ordering as the live ProcessBeat.
/// Used by ReplayHarness and the determinism tests; AppFlow keeps its live
/// wiring (HUD / bite-message beat / EndGame) and mirrors this contract in its
/// headless branch (OnSimBitten straight-to-next-round + ProcessBeat).
public sealed class ReplayBeatDriver
{
	private readonly MatchSimulation _sim;
	private readonly float _introDuration;
	private float _intro;
	private float _victory;

	public ReplayBeatDriver(MatchSimulation sim, float introDuration)
	{
		_sim = sim;
		_introDuration = introDuration;
		_intro = introDuration;
		_sim.Bitten += OnBitten;
	}

	private void OnBitten(int victimIndex, string reason)
	{
		int survivors = 0;
		foreach (SimPlayer p in _sim.Players)
		{
			if (!p.Eliminated)
			{
				survivors++;
			}
		}
		if (survivors <= 1)
		{
			_sim.BitesEnabled = false; // victory beat: bites suppressed
			_victory = Balance.VictoryBeatSeconds;
		}
		else
		{
			_sim.StartRound();
			_sim.Hound.Mode = _sim.ResolveHoundMode();
			_intro = _introDuration;
		}
	}

	/// Advance one tick's beats (call BEFORE feed+tick). Returns false once the
	/// victory beat ran out — the recorded run stopped there too.
	public bool Step(float dt)
	{
		if (_victory > 0f)
		{
			_victory -= dt;
			return _victory > 0f;
		}
		if (_intro > 0f)
		{
			_intro -= dt;
			if (_intro <= 0f)
			{
				_sim.BeginPlay();
			}
		}
		return true;
	}
}
