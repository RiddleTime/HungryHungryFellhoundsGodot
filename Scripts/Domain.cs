namespace HungryHungryFellhounds;

/// The game's small shared vocabulary: lifecycle, hound pursuit modes and the
/// stone's state. One file so the simulation (Phase 3) and every view can read
/// the same definitions without circular includes.

/// Where the match is in its lifecycle.
public enum GameState
{
	Menu,
	Playing,
	Demo,
	GameOver,
}

/// How the felhound pursues its target. The WC3 map's basic behaviour is the
/// straight-line seek; the other modes are skill variants for later rounds and
/// difficulties (see Main.ResolveHoundMode).
public enum HoundMode
{
	/// Straight line at the carrier (the classic behaviour).
	Seek,
	/// Aim ahead of the carrier's velocity — a predictive chase.
	Intercept,
	/// Herd the carrier toward the walls: aim past them, away from the
	/// arena centre, squeezing their escape space.
	CutOff,
	/// Random per round, weighted by difficulty (the menu/CLI default).
	Mix,
}

/// The felstone's state: carried by a holder, or mid-flight toward a receiver.
public enum FelStoneState
{
	Held,
	Flying,
}
