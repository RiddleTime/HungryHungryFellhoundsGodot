# Phase 6 — OG Movement Reference Profiles (coarse, feel-first)

Sources: recovered map JASS (`og-map-data.md`, mechanics settled) + S1 track
robust aggregates (`track-s1.csv`, true px at 1920x1080) + event timing
(`og-events.csv`). Per-frame tracking is noisy (documented Phase 5 limits), so
speeds are coarse ranges with uncertainty, not tight numbers — feel-first.

## FELSTONE (orb) — SETTLED by map data
- OG pass = **instant item swap** (spell cast onto target; stone kept invisible).
  NO projectile, NO flight time, NO throw arc. Cooldown/wind-up live in object
  data (gated) — not measurable; treat pass as instantaneous with a skill
  cooldown (our 1.1 s is a feel choice).
- Charge layer: OG has a KAMEHAMEHA ramp (`+0.09×k` per 0.06 s) + 0.65 s burst
  applied on the pass (map data) — parallels our two-stage charge; keep as an
  optional layer (Phase 8 decision).

## FELHOUND
- Chase = **committed target order** (`deathcoil`) with a retarget guard, not
  continuous steering (map data). Our drifting-carve hound is a feel extension.
- Speed: video track unreliable (static bone lock; median 0, p90 ~227 true
  px/s). OG hound speed NOT cleanly measurable → keep current `HoundSpeed 310`
  (slightly above player speed, consistent with a chaser that must catch
  fleeing players). Uncertainty: wide (±30%).
- Turn/aim: not cleanly measurable from noisy tracks → keep current turn
  settings (`MinTurnRate 1.25`, `MaxTurnRadius 200`, kite 10°) as feel choices.
- Catch behavior: burst/explosion at catch (event `bright` windows); no lunge/
  stun measurable → keep current bite.

## PLAYERS
- Speed (video robust medians, true px/s): ~150-275 median, p90 ~380-600 across
  several contestant tracks → OG player speed ≈ 200-300 px/s. **Corroborates our
  `PlayerSpeed 275`.**
- Turning/separation: not cleanly measurable → keep current movement model.

## Ratios table (with uncertainty)
- hound : player speed — OG not cleanly measurable; ours 310:275 ≈ 1.13 (feel).
- turn radius : arena diameter — not measurable; keep current (200 px carve).
- flight time : distance — N/A (pass instant per map data).

## Delta vs current Godot constants
- PlayerSpeed 275 — MATCHES video robust median range (200-300). Keep.
- HoundSpeed 310 — OG not measurable; keep (chaser > player). Uncertainty wide.
- MinTurnRate 1.25 / MaxTurnRadius 200 / KiteOffset 10° — OG committed chase,
  not kite; keep as feel extension.
- ice-ramp 300→500 — OG uses a charge burst on pass (0.65 s), different shape;
  keep our ramp as feel or align in Phase 8 (user decision).

## Provenance / caveats
Map speeds gated (object data unrecoverable) → no map-data speed corroboration;
video speeds coarse (noisy tracking). Every settleable mechanic (pass instant,
charge ramp/burst, committed chase, blink, round flow) is map-data corroborated.
Feel-first: ship only when live playtest (Phase 9) confirms.
