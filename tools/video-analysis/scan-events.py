#!/usr/bin/env python3
"""Phase 3: full-runtime event scan.

Reads scaled frames (fps=1/2, 320x180) and computes per-frame pixel signatures:
  bright  = explosion / catch burst / charge flash pixels
  yellow  = KAMEHAMEHA charge glow / charge tag pixels
  green   = health bars / selection rings
  lava    = arena floor presence (round boundary proxy)
Writes a CSV (frame,t,bright,yellow,green,lava) and prints contiguous event
windows where bright/yellow exceed thresholds.

Usage: python scan-events.py <framesdir> <out.csv> [bright_th] [yellow_th]
"""
import csv
import sys
from pathlib import Path
import numpy as np
from PIL import Image


def stats(path):
    img = np.asarray(Image.open(path).convert("RGB")).astype(int)
    r, g, b = img[:, :, 0], img[:, :, 1], img[:, :, 2]
    bright = int(((r > 200) & (g > 200) & (b > 140)).sum())
    yellow = int(((r > 190) & (g > 140) & (b < 110)).sum())
    green = int(((g > 150) & (r < 120) & (b < 120)).sum())
    lava = int(((r > 120) & (g < 80) & (b < 80)).sum())
    return bright, yellow, green, lava


def windows(ts, vals, th, gap=6):
    """Contiguous runs where vals>th, merged across gaps <= gap samples."""
    out = []
    cur = None
    last_i = None
    for i, v in enumerate(vals):
        if v > th:
            if cur is None or i - last_i > gap:
                if cur:
                    out.append(cur)
                cur = [i, i]
            else:
                cur[1] = i
            last_i = i
    if cur:
        out.append(cur)
    return [(ts[a], ts[b]) for a, b in out]


def main():
    fdir, outcsv = Path(sys.argv[1]), Path(sys.argv[2])
    bright_th = float(sys.argv[3]) if len(sys.argv) > 3 else 300
    yellow_th = float(sys.argv[4]) if len(sys.argv) > 4 else 150
    paths = sorted(fdir.glob("frame_*.png"))
    rows = []
    for n, p in enumerate(paths, start=1):
        t = (n - 1) * 2.0
        b, y, g, l = stats(p)
        rows.append((n, t, b, y, g, l))
    with open(outcsv, "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["frame", "t", "bright", "yellow", "green", "lava"])
        w.writerows(rows)
    ts = [r[1] for r in rows]
    bright = [r[2] for r in rows]
    yellow = [r[3] for r in rows]
    print(f"frames={len(rows)} bright_th={bright_th} yellow_th={yellow_th}")
    print("bright windows:", windows(ts, bright, bright_th))
    print("yellow windows:", windows(ts, yellow, yellow_th))
    return 0


if __name__ == "__main__":
    sys.exit(main())
