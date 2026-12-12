# OG Map-Data Extraction — "Hungry Hungry Felhounds 0.99" (bonus source)

Provenance: epicwar.com map 22588, "Hungry Hungry Felhounds 0.99" by RaVeN.34
(submitted 2007-06-21; tileset Outland/other; **32x32 tileset, playable 32x32**;
game version 1.19-1.21b; Clan KE6 / RaVeN.34-ReZorTeR). Downloaded to
`tools/video-analysis/src/hhf-0.99.w3x` (368,935 B). Container = 512-byte HM3W
pre-header + MPQ at offset 512.

Extraction method: no StormLib/smpq on this machine → brute-force zlib block
scan (`tools/video-analysis/mpq-zlib-recover.py`). Recovered members:
`war3map.j` (77,812 B JASS, **tail truncated mid-statement** — final block needs
the MPQ block table), plus binary `w3e` (terrain), `blp`, `doo`, `wtg`.
Object/unit data (`war3map.w3u`, `Units\*.sl2`/`*.slk`) is stored raw/other
compression → **NOT recoverable by this method** → unit MOVE SPEEDS, turn
settings and ability cooldowns remain VIDEO-DERIVED (Phase 5/6), documented as
gated per the plan's fallback clause.

Caveat: 0.99 (2007) is an early OG-era version; the LemexWC3 showcase may play a
later version. Values below are map-file reference; video + live playtest are the
feel ground truth (feel-first rule).

## Unit / entity ids (from JASS)

- Felhound: unit id `'nfel'`, spawned via `CreateNUnitsAtLoc(1,'nfel',Player(11),O11420,270.00)`;
  count ramps while `O13723 < O13769` (max hounds); on spawn: optional ability
  `'ANpi'` (if flag `O11935`), optional walk anim (if flag `O11709`),
  `SetUnitTimeScalePercent(400.00)` (observed; likely spawn/behavior scale —
  move speed itself is object data, gated), DarkPortal target effect, color 12,
  userData = hound index.
- Contestants: unit group `O7516`; per-player unit array `O5725[O13661]`.
- Felstone: item id `'kpin'`, single instance `O7298`, created hidden at round
  start at `O11420` (`CreateItemLoc('kpin',...)` + `SetItemVisibleBJ(false)`).

## Stone / pass mechanics (exact, from JASS)

- Pass = **spell cast onto target unit** (`EVENT_PLAYER_UNIT_SPELL_EFFECT`,
  condition `O17343`, action `O17770`): `UnitRemoveItemSwapped(O7298, caster)` +
  `SetItemVisibleBJ(false, O7298)` + `UnitRemoveBuffBJ('BHab', caster)` →
  **instant item swap, NO projectile** (stone never flies; it teleports to the
  receiver). Receiver = `GetSpellTargetUnit()` (`O6853`); receiver player id
  stored `O13661`.
- Stone given back to a unit via `O17884`: `UnitAddItemSwapped(O7298, trigger)`
  + `SetUnitManaPercentBJ(trigger, 100)` (mana = ability resource; the pass
  cooldown is presumably mana/ability-cooldown in object data — gated).
- Carrier checks: eight `UnitHasItem(GetTriggerUnit(), O7298)` conditions
  (`O23459`..`O23749`) chained in `O23780` with 1.00 s `TriggerSleepAction`
  steps + `O23331` (life >= 25) — per-second carrier/liveness gating.
- Catch/kill: `KillUnit(O5725[O13661])`, group remove, death-explosion effects
  (lines ~954-969); round end: "<name> wins this round and gets a point!"
  (line 1048), MassTeleport effect, `RemoveUnit` cleanup (line 1056).

## KAMEHAME-HAAA charge system (exact, from JASS) — matches the hhf3 video tags

- Trigger `O9530` on `EVENT_PLAYER_UNIT_PICKUP_ITEM` → action `O23780`: nested
  1-second checks; on success: `O14130 = 0.00` (charge multiplier reset), play
  charge sound `O12871`, display "<name> Ka ... Me ... Ha ... Me ... Ha...",
  set `O11933 = true` (charge active), create unit text tag
  **"KAMEHAMEHA X" + R2S(O14130)**, enable ramp trigger `O9637`.
  → This is the source of the `[x1.560]`-style tags seen in `video-src/hhf3.mp4`.
- Ramp trigger `O9637` periodic **0.06 s** → `O23901`:
  `O14130 += 0.09 * I2R(O13922)`; text tag updated to "KAMEHAMEHA X<value>".
  (charge multiplier ramps linearly while held).
- Hound displacement trigger `O9598` periodic **0.02 s** → `O23864`:
  `SetUnitPositionLoc(hound, PolarProjectionBJ(houndLoc, O14130, houndFacing))`
  — the charge multiplier drives hound displacement per tick while active.
- On pass while charged (`O17770`, `O11933==true`): stop `O12871`, play `O12872`,
  `O11933=false`, display "<name> SEND A KAMEHAMEHA!!!", enable `O9598` for
  **0.65 s** then disable (charge burst applied on the pass), camera fade/noise
  effects (`O17352/O17442/O17480`).

## Hound chase / retarget / blink (from JASS)

- Hound attack order: `IssueTargetOrderBJ(O6723, "deathcoil", GroupPickRandomUnit(O7516))`
  (lines 558, 747, 1007) — hound commits to a random contestant; retarget guard
  `if GetIssuedOrderIdBJ() == "smart"` re-issues `deathcoil` (line 569-575).
- Round start: contestants issued `"move"` to `O11522` (arena center) (line 743).
- Blink/teleport: Blink target effect on player unit `O5725[O13661]` (line 1650)
  then hound `deathcoil` re-targeted over map rect (line 1651, condition `O26422`);
  also line 1602 re-targets over entire map rect (condition `O25675`).
- Hound charge-flavored reposition: line 1431 `PolarProjectionBJ(..., O14130, facing)`
  (charge displacement), death effects at polar distances 50..400 (lines 2025-2039).

## Arena bounds

- EpicWar metadata: tileset 32x32, playable area 32x32 (tile world-unit mapping
  deferred to Phase 4's engine-neutral convention).
- JASS extent hints: `DefineStartLocation` coords at (-640, 256), (-384, 0),
  (384, 0), (0, -640) etc. (lines ~tail); arena center `O11522`; hound spawn at
  `O11420`; charge polar distances up to 400 units.

## Delta vs current Godot constants (for Phase 6/8)

- OG pass = instant swap (no projectile, no flight time) → our straight-line lerp
  + charge burst is a stylized extension; OG charge ramp = linear `+0.09×k` per
  0.06 s with visible "KAMEHAMEHA X" tag and 0.65 s burst on pass — closely
  parallels our KAMEHAME two-stage charge (keep as optional layer per Phase 8).
- OG hound chase = committed target order ("deathcoil") with retarget guard, not
  continuous steering → our drifting-carve hound is a feel extension.
- OG blink exists (Blink effect + re-target) → parallels our teleport blink.
- Speeds/turn/cooldown: gated (object data unrecoverable) → measure from video.

## World scale + charge system — og-physics-charge-fidelity Phase 0 (2026-12-12)

### Arena world scale (D_wc3)
- Convention: 1 tile = 128 world units; the 32×32 tileset spans 4096 units across
  the MAP extent. The lava arena is the inner circle, smaller than the map.
- **JASS geometry anchors** (solid): hound spawns at `O11420 = Location(0,0)`; the
  8 contestant start locations sit on a ring of radius ~690 ((±640,±256)/(±256,±640)),
  two more at (±384,0); the round gather point `O11522` is 384–640 units from the
  hound spawn; charge polar death effects run 50..400 units.
- **Best estimate `D_wc3 ≈ 1200 world units` (range ~850–1400).** Derivation: the
  charge-tag arithmetic (hhf3 "KAMEHAMEHA [x1.560]" / "[x20.510]") gives a lunge of
  32.5×O14130 units; x1.56 → ~4–6% of arena and x20.5 → ~50–80% bracket D at
  ~850–1300 (centered ~1200). The spawn ring (~690 radius → ~1380 diameter) is the
  upper bracket if spawns sit on the rim. Video cross-check: arena:player ≈ 17.4:1
  (arena ~1460 px, player health-bar ~84 px @1080p) → player body ≈ 69 world units
  at D=1200. Honest uncertainty: ±~30% (object/terrain data gated).
- **Replica scale factor**: the replica arena is 560 px (SimArena InnerRadius 280)
  ↔ D_wc3 1200 → **0.467 px per world unit (≈ 2.14 world units per replica px)**.
  Player body 32 px ↔ ~69 world units; hound 38 px ↔ ~81; stone 20 px ↔ ~43.

### KAMEHAME charge system (exact, re-confirmed from 0.99 JASS)
- **Activation gate ≈ 7 s PER-RECEIVE** (solid): `O23780` (pickup trigger `O9530`)
  is a chain of **7× `TriggerSleepAction(1.00)`** interleaved with `UnitHasItem`
  hold-checks (lines ~1382–1424). The carrier must STILL hold the stone at every
  1 s step; passing before the gate completes cancels the charge. On success:
  `O14130=0`, charge sound `O12871`, "Ka ... Me ... Ha ..." text, `O11933=true`,
  tag "KAMEHAMEHA X0", ramp trigger `O9637` enabled.
- **Ramp** (`O9637` periodic 0.06 s → `O23901`): `O14130 += 0.09 × I2R(O13922)`
  → **+1.5/s at level 1, UNCAPPED** (levels 2–5 selectable via `O13922`). Tag
  updated live to "KAMEHAMEHA X<value>".
- **Pass burst** (`O17770` when `O11933==true`): stop `O12871`, play `O12872`,
  `O11933=false`, "<name> SEND A KAMEHAMEHA!!!", camera noise `O14130×2` (`O17352`),
  enable burst trigger `O9598` for **0.65 s** then disable; destroy the tag.
- **Burst displacement** (`O9598` periodic 0.02 s → `O23864`):
  `SetUnitPositionLoc(hound, PolarProjectionBJ(houndLoc, O14130, GetUnitFacing(hound)))`
  → the hound is moved **O14130 world units per tick along its OWN FACING** for the
  0.65 s window. Effective burst speed = O14130 × 50 units/s; **total lunge ≈
  32.5 × O14130 world units**. DIRECTION settled: the hound's facing (during the
  committed chase it points at the ball / NEW carrier, so the lunge drives toward
  the new carrier). Camera noise O14130×2.

### Lunge magnitude + feel clamp
- Lunge as arena-fraction (D_wc3=1200): x1.56 → ~4.2%; x4.5 (≈10 s hold) → ~12%;
  x20.5 → ~56%. Uncapped magnitude at high charge can overshoot the arena →
  **feel clamp**: cap the charge used for the burst at ~16 (≈43% of the replica
  arena lunge, ~239 px). Replica burst velocity ≈ 23 px/s per charge unit, clamped.
- Optional later-version cross-check: epicwar "Hungry Hung. Felhounds 2.9" (map
  48274, 2008, 32×32) downloaded (472,234 B) but its JASS is **protected / not
  recoverable** by the zlib scan (war3map.j = 0 B) → the 0.99 gate (7 s) stands.
