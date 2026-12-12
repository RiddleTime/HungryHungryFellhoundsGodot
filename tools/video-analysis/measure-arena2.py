#!/usr/bin/env python3
"""Phase 0: resolution-independent arena + body-length measurement.

Central play region = proportional crop (excludes UI bands at any resolution).
Arena floor = largest connected WARM/LAVA component (reddish-orange) in the
central region; bounding-box WIDTH = arena diameter (px). Vertical squash does
not affect width.
Player body-length = median width of bar-like green health-bar components.

Usage: python measure-arena2.py <frame.png> ...
"""
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image


def central(img):
    H, W = img.shape[:2]
    x0, x1 = int(0.06 * W), int(0.94 * W)
    y0, y1 = int(0.07 * H), int(0.90 * H)
    return img[y0:y1, x0:x1], (x0, y0)


def arena_width(core):
    r, g, b = core[:, :, 0], core[:, :, 1], core[:, :, 2]
    # Lava floor: reddish-orange, R clearly above G and B. Capture floor + rim.
    mask = (r > 100) & (r > g + 30) & (b < 90)
    n, lab, stats, cent = cv2.connectedComponentsWithStats(mask.astype(np.uint8), 8)
    if n <= 1:
        return None
    i = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    x, y, w, h, a = stats[i]
    return int(w), int(h), int(a)


def body_lengths(core):
    r, g, b = core[:, :, 0], core[:, :, 1], core[:, :, 2]
    mask = (g > 150) & (r < 120) & (b < 120)
    n, lab, stats, cent = cv2.connectedComponentsWithStats(mask.astype(np.uint8), 8)
    widths = []
    for i in range(1, n):
        w = stats[i, cv2.CC_STAT_WIDTH]
        h = stats[i, cv2.CC_STAT_HEIGHT]
        a = stats[i, cv2.CC_STAT_AREA]
        if w >= 6 and h <= 9 and w / max(h, 1) >= 1.5 and a >= 6:
            widths.append(int(w))
    return widths


def main():
    aw = []
    bl = []
    for path in sys.argv[1:]:
        img = np.asarray(Image.open(path).convert("RGB")).astype(int)
        core, _ = central(img)
        ac = arena_width(core)
        bars = body_lengths(core)
        line = f"{Path(path).name} [{img.shape[1]}x{img.shape[0]}]: "
        if ac:
            w, h, a = ac
            line += f"arena w={w} h={h} area={a} | "
            aw.append(w)
        else:
            line += "arena none | "
        if bars:
            bars.sort()
            med = bars[len(bars) // 2]
            line += f"bars n={len(bars)} med={med}"
            bl.append(med)
        else:
            line += "bars none"
        print(line)
    if aw:
        aw.sort()
        print(f"\narena width px: n={len(aw)} median={aw[len(aw)//2]} min={aw[0]} max={aw[-1]}")
    if bl:
        bl.sort()
        print(f"body-length px: n={len(bl)} median={bl[len(bl)//2]}")
    if aw and bl:
        print(f"arena:body = {aw[len(aw)//2]/bl[len(bl)//2]:.2f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
