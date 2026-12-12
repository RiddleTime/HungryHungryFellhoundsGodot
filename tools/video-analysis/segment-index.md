# Phase 3 — Full-video scan & segment catalog (showcase, 1697 s)

Method: frames every 2 s (849 frames) at 320x180 under `frames/phase3/f2`
(gitignored); per-frame pixel signatures via `scan-events.py` → committed
`tools/video-analysis/og-events.csv` (frame,t,bright,yellow,green,lava).
Signatures: `bright` = catch/bite burst / charge flash; `yellow` = KAMEHAMEHA
charge glow/tag; `green` = health bars/rings; `lava` = arena-floor presence
(round-boundary proxy). Contact sheets `frames/phase3/sheet_0..3` (fps=1/5,
tile 10x10) reviewed for round structure and camera motion.

## Event windows (from og-events.csv)

- Catch/bite bursts (`bright`): 6-40, 68-80, 94-104, 160-184, 224-238, 260-298,
  318-336, 370-382, 400-410, 626-656, 720-736, 862-880, 1106-1136, 1186-1198,
  1260-1288, 1302-1320, 1382-1394, 1456-1478, 1506-1514, 1534-1632, 1672-1678
  (+ single-frame spikes).
- KAMEHAMEHA charge glows (`yellow`): 248-260, 318-330, 720-730, 1276-1286,
  1592-1604, 1692-1696 (+ single-frame glows).

## Representative segments (chase + catch + charge), static camera

- S1 chase/catch 160-184
- S2 charge→catch 248-298 (charge 248-260, catch 260-298)
- S3 chase/catch 626-656
- S4 charge→catch 720-736
- S5 chase/catch 1106-1136
- S6 charge→catch 1260-1288
- S7 chase/catch 1456-1478
- S8 long chase 1534-1632

Camera: STATIC throughout (arena rim position consistent across the contact
sheets); all selected segments are static-camera.

## Pass segments (deferred to Phase 5)

OG pass = instant hidden item swap (`UnitRemoveItemSwapped`/`UnitAddItemSwapped`,
stone kept invisible) → NO visual cue before entity tracking. The ≥3 pass
sequences are cataloged in Phase 5 via carrier/stone tracking (documented
deviation; Phase 3's pass clause is confirmed there).

## Round structure

Rounds recur across the runtime; catch bursts mark catches/round ends; lava
fraction stays high throughout (arena present); round boundaries inferred from
burst clusters + unit cleanup.
