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

/// How the process is running: one enum replacing the scattered CLI bool
/// flags at every behavior site. Semantics (identical to the old flags):
/// checks disable teleport + force the deterministic holder (catch check);
/// demo disables human input.
public enum RuntimeMode
{
	/// Live play: menu, human contestant (P1), full input handling.
	Normal,
	/// All-AI attract/training mode (menu DEMO button, idle auto-demo, --demo).
	Demo,
	/// Headless self-check (physics / gameplay / catch / demo — the CI gate):
	/// all-AI, teleport disabled for determinism, no bite-message beat.
	HeadlessCheck,
}

/// The menu's picks (player count + AI difficulty index) as one value object.
/// Replaces the old statics that had to survive a scene reload — the picks
/// live on Main's instance, and a player-count change rebuilds the
/// contestants + HUD in place instead of reloading the whole scene.
public readonly record struct MenuSelection(int PlayerCount, int DifficultyIndex);
