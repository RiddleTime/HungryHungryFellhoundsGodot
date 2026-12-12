# Phase 6 — OG Movement Reference Profiles (coarse, feel-first)

Sources: recovered map JASS (`og-map-data.md`, mechanics settled) + S1 track
robust aggregates (`track-s1.csv`, true px at 1920x1080) + event timing
(`og-events.csv`). Per-frame tracking is noisy (documented Phase 5 limits), so
speeds are coarse ranges with uncertainty, not tight numbers — feel-first.

## FELSTONE (orb) — corrected by footage (t≈1101)
- OG pass = **visible thrown projectile** (NOT an instant swap). The t≈1101
  showcase frames show a violet comet flying through the open arena and landing
  on the receiver — a real projectile with flight time, not an invisible swap.
- Measured flight (clean mid-flight head track, ~500 px of travel): **straight**
  (perpendicular residuals to a fitted line: max 13 px, RMS 6.4 px) at **constant
  speed** (~300–460 px/s in video px, avg ~430). Constant x/y velocity, no
  steering, no speed change. → our throw is a straight constant-velocity vector
  that LEADS the receiver so it lands on a running player.
- The earlier "instant item swap / no projectile" reading (from map JASS) was
  WRONG — superseded by the footage. Cooldown/wind-up live in object data
  (gated); our 1.1 s pass cooldown is a feel choice.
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
- flight time : distance — OG throw is straight constant-speed (~430 video px/s);
  flight time ≈ distance / speed (measured t≈1101). Our FlySpeedValue 375 px/s.

## Delta vs current Godot constants
- PlayerSpeed 275 — MATCHES video robust median range (200-300). Keep.
- HoundSpeed 310 — OG not measurable; keep (chaser > player). Uncertainty wide.
- MinTurnRate 1.25 / MaxTurnRadius 200 / KiteOffset 10° — OG committed chase,
  not kite; keep as feel extension.
- ice-ramp 300→500 — OG uses a charge burst on pass (0.65 s), different shape;
  keep our ramp as feel or align in Phase 8 (user decision).

## Provenance / caveats
Map speeds gated (object data unrecoverable) → no map-data speed corroboration;
video speeds coarse (noisy tracking). Settleable mechanics: charge ramp/burst,
committed chase, blink, round flow are map-data corroborated; the pass is a
visible straight constant-speed projectile per the t≈1101 footage (the earlier
"instant swap" map-data reading was wrong). Feel-first: ship only when live
playtest confirms.

## Physics profile — og-physics-charge-fidelity Phase 0 (2026-12-12)

Measured from the showcase tracking (S1 committed `track-s1.csv` + newly tracked
S2 `track-s2.csv` 248–298 s, S8 `track-s8.csv` 1534–1632 s, both 640×360 @30 fps,
y squash-corrected k=0.75) + the JASS world scale (`og-map-data.md` Phase 0).
Coarse / feel-first; per-frame tracking is bone-locked-noisy (documented limits).

### Speeds (dimensionless)
References: replica arena D = 560 px; player body-length = 32 px (player diameter).
- **Players**: robust ~200–300 true px/s (contestant p90 = 402 / 269 / 315 true
  px/s across S1/S2/S8; medians bone-locked at 0). **Corroborates `PlayerSpeed
  275`.** Dimensionless: ≈ **0.19 arena-diameters/s**, ≈ **3.3 body-lengths/s**.
- **Felhound**: NOT cleanly measurable (static bone lock; S2/S8 median/p90 = 0,
  S1 p90 ~227 true px/s). Keep `HoundSpeed 310` (chaser > player, ratio 1.13),
  wide uncertainty (±30%). Dimensionless: ≈ **0.21 arena/s**, ≈ **3.7 body-len/s**.

### Turn behaviour (coarse / gated)
- OG committed chase ("deathcoil" target order + retarget guard), not continuous
  steering; kite offset 0 in the OG-fidelity default. Turn radius not cleanly
  measurable → keep current feel (`MinTurnRate 1.25`, `MaxTurnRadius 200`).
  `MaxTurnRadius 200 px` = **0.36 arena-diameters** (replica).

### Charge activation + multiplier effect (JASS-solid, see og-map-data.md)
- **Activation gate ≈ 7 s per-receive** (7×1 s hold-check chain, `O23780`).
- **Ramp +1.5/s (level 1), uncapped** (`O23901`: +0.09×level / 0.06 s).
- **Pass burst**: 0.65 s hound displacement along its facing, total lunge ≈
  32.5 × O14130 world units ≈ **15.2 × charge replica px** (arena-fraction
  ≈ charge × 0.027). Direction = hound facing → toward the NEW carrier.
  Feel clamp: cap the burst charge at ~16 (≈43% arena lunge).

### Delta vs current Godot constants
- PlayerSpeed 275 — MATCHES the measured ~200–300. KEEP.
- HoundSpeed 310 — OG not measurable; KEEP (chaser > player). Wide uncertainty.
- Turn/kite — committed chase is the OG-fidelity default; keep feel settings.
- Charge — OG literal semantics (7 s gate, 1.5/s uncapped, 0.65 s displacement
  burst on pass, carrier tag) become the DEFAULT; legacy hound-speed charge stays
  behind `--legacy-charge`. See Phase 2 implementation.
