#!/usr/bin/env python3
"""Phase 2: derive vertical-squash k from natively-SQUARE UI slot grids.

WC3 inventory slots and ability/skill boxes are SQUARE natively. If the
recording is vertically squashed by k, each observed slot cell reads
cell_h/cell_w == k. We detect the gray bevel border lines of a slot grid in a
window, take consecutive spacings, and report k = median(cell_h)/median(cell_w).

Usage: python measure-grid.py <frame.png> <x0> <y0> <x1> <y1>
"""
import sys
import numpy as np
from PIL import Image


def border_lines(proj, thresh):
    """Return indices where the projection exceeds thresh (line centers)."""
    idx = np.nonzero(proj > thresh)[0]
    if idx.size == 0:
        return []
    groups = []
    start = idx[0]
    prev = idx[0]
    for i in idx[1:]:
        if i - prev > 1:
            groups.append((start + prev) // 2)
            start = i
        prev = i
    groups.append((start + prev) // 2)
    return groups


def spacings(lines):
    return [b - a for a, b in zip(lines, lines[1:]) if b - a > 4]


def main():
    path, x0, y0, x1, y1 = sys.argv[1], *map(int, sys.argv[2:6])
    img = np.asarray(Image.open(path).convert("RGB")).astype(int)
    win = img[y0:y1, x0:x1]
    r, g, b = win[:, :, 0], win[:, :, 1], win[:, :, 2]
    gray = (np.abs(r - g) < 25) & (np.abs(g - b) < 25) & (r > 45) & (r < 150)
    xs = border_lines(gray.sum(axis=0), gray.shape[0] * 0.5)
    ys = border_lines(gray.sum(axis=1), gray.shape[1] * 0.5)
    wx = spacings(xs)
    wy = spacings(ys)
    kw = np.median(wx) if wx else float("nan")
    kh = np.median(wy) if wy else float("nan")
    print(f"{path}: x-lines={xs} y-lines={ys}")
    print(f"  cell_w median={kw:.1f} cell_h median={kh:.1f} k=h/w={kh/kw:.3f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
