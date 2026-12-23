# SPDX-License-Identifier: MIT
"""billow.py OUT : orbital-impact-billow.png (the library calls it billow), 256 px: a bank of soft dust with a lit rim, cool folds and
curls where it breaks, straight alpha.

NumPy and Pillow. In More Spells this is one picture of tools/orbital-impact-art.mjs (JavaScript and ImageMagick), written out here in
NumPy with the same numbers, the same random series and the same order of steps."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

PI = np.pi
clamp = lambda x: np.minimum(1, np.maximum(0, x))
smooth = lambda x: x * x * (3 - 2 * x)
ramp = lambda a, b, x: smooth(clamp((x - a) / (b - a)))
gauss = lambda x, w: np.exp(-(x * x) / (w * w))
mix = lambda a, b, t: a + (b - a) * t

seed = 72631


def random():
    global seed
    seed = (1664525 * seed + 1013904223) & 0xffffffff
    return seed / 4294967296


lattice = np.array([2 * random() - 1 for _ in range(65536)], np.float32).astype(np.float64)


def cell(x, y):
    return lattice[(x & 255) | ((y & 255) << 8)]


def noise(x, y):
    i, j = np.floor(x), np.floor(y)
    u, v = smooth(x - i), smooth(y - j)
    i, j = i.astype(np.int64), j.astype(np.int64)
    return mix(mix(cell(i, j), cell(i + 1, j), u), mix(cell(i, j + 1), cell(i + 1, j + 1), u), v)


def turbulence(x, y, n=6):
    total, a = 0, .52
    for _ in range(n):
        total = total + a * noise(x, y)
        u = x * 1.65 + y * 1.25 + 15
        y = y * 1.65 - x * 1.25 - 8
        x = u
        a *= .56
    return total


# overlapping round lobes; a distorted height field gives the cloud its rim and folds
lobes = [(0, 0, .59)]
for i in range(13):
    a = (i + .26 * random()) * PI * 2 / 13
    r = .43 + .18 * random()
    lobes.append((r * np.cos(a), r * np.sin(a), .74 + .105 * random() - r))


def billow(x, y, r):
    dx, dy = turbulence(5 * x, 5 * y), turbulence(5 * x + 91, 5 * y)
    u, v = x + .26 * dx, y + .26 * dy
    lump = turbulence(u * 9, v * 9)
    thread = turbulence(u * 26 + 2 * lump, v * 26 + 2 * dy, 4)
    hull = np.full_like(x, -2)
    for cx, cy, radius in lobes:
        hull = np.maximum(hull, radius - np.sqrt((u - cx) ** 2 + (v - cy) ** 2))
    h = hull + .09 * lump + .03 * thread
    opacity = ramp(-.068, .108, h) * ramp(1, .8, r)
    edge = gauss(h - .06, .115)
    light = .42 - .17 * v + .21 * edge + .32 * lump + .25 * dx + .18 * thread
    out = np.stack([light + .12 * edge, light + .035 * edge, light, opacity], -1)
    return np.where(r[..., None] >= 1, 0.0, out)


if __name__ == "__main__":
    n = 256
    v = (2 * np.arange(n) + 1) / n - 1
    x, y = np.meshgrid(v, v)
    rgba = billow(x, y, np.hypot(x, y))
    pixels = np.floor(255 * clamp(rgba) + .5).astype(np.uint8)          # as JavaScript's Math.round
    Image.fromarray(pixels, "RGBA").save(Path(sys.argv[1]) / "orbital-impact-billow.png")
