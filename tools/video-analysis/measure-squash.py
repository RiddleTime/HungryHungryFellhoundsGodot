#!/usr/bin/env python3
"""Phase 2: measure the vertical-squash factor k from native-circle UI refs.

WC3 draws the minimap disc and the player-dot ring as CIRCLES natively. If the
recording was vertically squashed (e.g. a 4:3 frame stretched to 16:9), those
circles become ellipses whose height/width ratio == k. We locate:

  - the yellow player-dot ring (high R, mid G, low B) in the minimap window,
  - the blue/green minimap globe disc (high B, mid G, low R) in the same window,

and report each bbox's h/w ratio per frame. k = observed h/w (circle -> ellipse).
A ratio ~1.0 means NO squash (k=1, no correction needed).

Usage: python measure-squash.py <frame.png> ...
"""
import sys
import numpy as np
from PIL import Image

WIN = (880, 8, 1040, 72)  # minimap disc+dot-ring window in the 1920x1080 frame


def bbox_ratio(mask):
    ys, xs = np.nonzero(mask)
    if len(xs) == 0:
        return None
    w = xs.max() - xs.min() + 1
    h = ys.max() - ys.min() + 1
    return w, h, h / w


def measure(path):
    img = np.asarray(Image.open(path).convert("RGB")).astype(int)
    x0, y0, x1, y1 = WIN
    win = img[y0:y1, x0:x1]
    r, g, b = win[:, :, 0], win[:, :, 1], win[:, :, 2]
    yellow = (r > 200) & (g > 160) & (b < 100)
    globe = (b > 120) & (g > 90) & (r < 100)
    yr = bbox_ratio(yellow)
    gr = bbox_ratio(globe)
    return path, yr, gr


def main():
    for path in sys.argv[1:]:
        _, yr, gr = measure(path)
        ys = f"dot-ring w={yr[0]} h={yr[1]} h/w={yr[2]:.3f}" if yr else "dot-ring: none"
        gs = f"globe w={gr[0]} h={gr[1]} h/w={gr[2]:.3f}" if gr else "globe: none"
        print(f"{path}: {ys} | {gs}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
