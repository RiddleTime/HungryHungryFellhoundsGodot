#!/usr/bin/env python3
"""Phase 5: entity tracking across a segment (felhound + contestants).

Felhound = fiery orange blob (r high, g mid, b low — distinct from dark-red lava).
Contestants = green health-bar blobs (g high, r/b low); the bar sits above the
unit, so the tracked centroid is offset upward from the unit (noted, not corrected
here — Phase 6 accounts for the offset).
Tracks are greedy nearest-neighbor across frames; unmatched candidates spawn new
tracks; tracks unmatched for > stale frames are dropped.
y is squash-corrected: y_true = y_observed / K (K=0.75, Phase 2).

Usage: python track.py <framesdir> <out.csv> <fps> <t0> [K]
"""
import csv
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

K_DEFAULT = 0.75
MAX_DIST = 40      # px (640x360 scaled) match radius
STALE = 5          # frames before a track is dropped
GATE = 15          # px (scaled) felhound continuity gate per frame


def blobs(mask, min_area):
    n, lab, stats, cent = cv2.connectedComponentsWithStats(mask.astype(np.uint8), 8)
    out = []
    for i in range(1, n):
        a = stats[i, cv2.CC_STAT_AREA]
        if a >= min_area:
            cx, cy = cent[i]
            out.append((float(cx), float(cy), int(a), int(stats[i, cv2.CC_STAT_WIDTH]), int(stats[i, cv2.CC_STAT_HEIGHT])))
    return out


def barlike(b):
    _, _, a, w, h = b
    return w >= 8 and h <= 8 and w / max(h, 1) >= 1.8


def main():
    fdir, outcsv = Path(sys.argv[1]), Path(sys.argv[2])
    fps = float(sys.argv[3])
    t0 = float(sys.argv[4])
    K = float(sys.argv[5]) if len(sys.argv) > 5 else K_DEFAULT
    paths = sorted(fdir.glob("f_*.png"))
    rows = []
    tracks = {}   # cid -> [x, y, last_idx]
    next_id = 1
    fh_seen = 0
    fh_prev = None
    for idx, p in enumerate(paths):
        t = t0 + idx / fps
        img = np.asarray(Image.open(p).convert("RGB")).astype(int)
        r, g, b = img[:, :, 0], img[:, :, 1], img[:, :, 2]
        # Felhound anchor: pale bone/cream horns+feet (high R, high G, mid-high B).
        # Lava / gold UI trim / charge glow all have LOW blue, so a bone mask
        # isolates the hound. Restrict to the play area (exclude top/bottom UI).
        bone = (r > 190) & (g > 150) & (b > 90)
        bone[:30, :] = False
        bone[300:, :] = False
        fhblobs = blobs(bone, 6)
        if fhblobs:
            if fh_prev is None:
                fhblobs.sort(key=lambda c: -c[2])
                fh_prev = (fhblobs[0][0], fhblobs[0][1])
            else:
                best, bd = None, GATE
                for c in fhblobs:
                    d = ((c[0] - fh_prev[0]) ** 2 + (c[1] - fh_prev[1]) ** 2) ** 0.5
                    if d < bd:
                        best, bd = c, d
                if best is not None:
                    fh_prev = (best[0], best[1])
            if fh_prev is not None:
                fh_seen += 1
                rows.append((idx, t, "felhound", fh_prev[0], fh_prev[1] / K))
        green = (g > 150) & (r < 120) & (b < 120)
        cand = [b for b in blobs(green, 8) if barlike(b)]
        used = set()
        for cid in list(tracks):
            best, bd = None, MAX_DIST
            for ci, c in enumerate(cand):
                if ci in used:
                    continue
                d = ((c[0] - tracks[cid][0]) ** 2 + (c[1] - tracks[cid][1]) ** 2) ** 0.5
                if d < bd:
                    best, bd = ci, d
            if best is not None:
                used.add(best)
                tracks[cid][0], tracks[cid][1], tracks[cid][2] = cand[best][0], cand[best][1], idx
                rows.append((idx, t, f"contestant{cid}", cand[best][0], cand[best][1] / K))
        for ci, c in enumerate(cand):
            if ci in used:
                continue
            tracks[next_id] = [c[0], c[1], idx]
            rows.append((idx, t, f"contestant{next_id}", c[0], c[1] / K))
            next_id += 1
        for cid in list(tracks):
            if idx - tracks[cid][2] > STALE:
                del tracks[cid]
    # Post-filter: drop noise tracks (green effects/chat flashes) that are too
    # short to be a real contestant; keep long-lived tracks.
    MINLEN = 40
    counts = {}
    for row in rows:
        counts[row[2]] = counts.get(row[2], 0) + 1
    rows = [r for r in rows if counts[r[2]] >= MINLEN]
    with open(outcsv, "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["frame", "t", "entity", "x", "y_corrected"])
        w.writerows(rows)
    ents = {}
    for row in rows:
        ents.setdefault(row[2], 0)
        ents[row[2]] += 1
    print(f"frames={len(paths)} felhound_rows={fh_seen} entities={len(ents)}")
    print("per-entity rows:", ents)
    return 0


if __name__ == "__main__":
    sys.exit(main())
