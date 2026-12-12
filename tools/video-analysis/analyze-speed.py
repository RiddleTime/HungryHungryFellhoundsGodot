#!/usr/bin/env python3
"""Phase 0: robust speed profile from a track CSV.

Reads a track.py CSV (frame,t,entity,x,y_corrected) and computes per-entity
robust speeds (median, p90) in the CSV's pixel space, then converts to
dimensionless units given arena-diameter and body-length references:
  - arena-fractions/s = speed_px / arena_diameter_px
  - body-lengths/s    = speed_px / body_length_px

The CSV pixel space is the tracked frame's native scale (S1 = 640x360). Pass
--scale to convert to 1920x1080 true px (scale=3 for a 640-wide frame).

Usage: python analyze-speed.py <track.csv> [--arena PX] [--body PX] [--scale N]
"""
import csv
import sys
from collections import defaultdict


def robust(vals):
    vals = sorted(vals)
    if not vals:
        return None
    n = len(vals)
    med = vals[n // 2]
    p90 = vals[min(n - 1, int(round(0.9 * (n - 1))))]
    return med, p90


def main():
    args = sys.argv[1:]
    path = args[0]
    arena = None
    body = None
    scale = 1.0
    for i, a in enumerate(args):
        if a == "--arena":
            arena = float(args[i + 1])
        elif a == "--body":
            body = float(args[i + 1])
        elif a == "--scale":
            scale = float(args[i + 1])

    tracks = defaultdict(list)  # entity -> [(t, x, y)]
    with open(path) as f:
        for row in csv.DictReader(f):
            tracks[row["entity"]].append((float(row["t"]), float(row["x"]), float(row["y_corrected"])))

    # Per-entity instantaneous speeds between consecutive samples.
    speed_by_kind = defaultdict(list)  # 'felhound' / 'contestant' -> px/s
    for ent, pts in tracks.items():
        pts.sort()
        kind = "felhound" if ent == "felhound" else "contestant"
        for (t0, x0, y0), (t1, x1, y1) in zip(pts, pts[1:]):
            dt = t1 - t0
            if dt <= 1e-6:
                continue
            d = ((x1 - x0) ** 2 + (y1 - y0) ** 2) ** 0.5
            speed_by_kind[kind].append(d / dt)

    print(f"{path}: entities={len(tracks)} scale={scale}")
    for kind in ("felhound", "contestant"):
        speeds = speed_by_kind.get(kind, [])
        if not speeds:
            print(f"  {kind}: no samples")
            continue
        med, p90 = robust(speeds)
        print(f"  {kind}: n={len(speeds)} median={med:.1f} p90={p90:.1f} (csv px/s)")
        print(f"     true-px/s (x{scale:g}): median={med*scale:.0f} p90={p90*scale:.0f}")
        if arena:
            print(f"     arena-fractions/s: median={med/arena:.4f} p90={p90/arena:.4f}")
        if body:
            print(f"     body-lengths/s: median={med/body:.3f} p90={p90/body:.3f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
