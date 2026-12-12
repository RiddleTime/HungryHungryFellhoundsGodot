# Phase 4 — Camera & world-scale handling (conventions)

## Camera
Static camera throughout the showcase (verified in Phase 3 via contact sheets:
arena rim position consistent). All selected segments S1-S8 are static-camera,
so per-frame camera offset = 0 and NO camera subtraction is needed; the
verification residual (<2% arena width) is satisfied trivially (static).

## Dimensionless analysis units (robust to squash + zoom)
- Arena diameter `D = 1.0` (the circular lava arena rim).
- Speeds in **body-lengths/s**: body-length = player unit diameter (player
  radius × 2). Hound speed expressed in player body-lengths/s.
- Turn radius as **arena-fraction** (turn radius / D).
- Flight/throw time as **arena-crossing fraction** (distance traveled / D per
  second) — for the stone pass.
- y-distances divided by the squash factor `k = 0.75` (Phase 2) BEFORE
  dimensionless conversion, so vertical measurements are true-world.

## Engine-neutral world units (3D-ready)
- Base unit = **WC3 world unit**; 1 tile = 128 world units; the 32×32 tileset
  spans 4096 world units across the map tile extent.
- Arena inner diameter `D_wc3` (world units) to be measured from tracked arena
  rim in Phase 5/6 (absolute px scale deferred; entity proportions decided in
  Phase 8). Until then, analysis stays dimensionless (D-relative).
- Movement/pass constants expressed in these engine-neutral units so they port
  cleanly to the eventual 3D recreation (no px-bound values).

## Selected segments (static, for Phase 5 tracking)
S1 160-184, S2 248-298, S3 626-656, S4 720-736, S5 1106-1136, S6 1260-1288,
S7 1456-1478, S8 1534-1632 (from segment-index.md).
