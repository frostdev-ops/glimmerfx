# SPDX-License-Identifier: MIT
"""strand.py OUT.png : one thread of a web between two points, eight pictures of how far it sags, 512 x 512, 4 x 2 of 128 x 256. White, the thread is in alpha.
Its ends are at the middle of the top and the foot of a picture, and it sags to the right. In the first six it is taut to a fifth of its length deep; the
seventh is drawn for a square, two fifths deep; the eighth has let go: it hangs and curls. shaders/motion-fields.hlsl (THREAD) picks one and widens it to
the sag it needs. NumPy and Pillow."""
import sys

import numpy as np
from PIL import Image

W, H, S = 128, 256, 4
MARGIN = 0.03                                               # of the height, above and below the ends
SAG = [0.0, 0.03, 0.07, 0.12, 0.17, 0.21, 0.42, 0.0]        # share of the length; the same numbers are in the shader
WIDE = [1, 1, 1, 1, 1, 1, 2, 1]                             # how much wider than drawn a picture is shown
r = np.random.default_rng(11)
yy, xx = np.mgrid[0:H * S, 0:W * S].astype(np.float32)
yy, xx = (yy + 0.5) / S, (xx + 0.5) / S


def line(points, thick, strong, wide):
    """How much of a thread through points lies on each pixel: thick (pixels) thins a little to its middle"""
    out = np.zeros_like(xx)
    for (ax, ay, ta), (bx, by, tb) in zip(points[:-1], points[1:]):
        reach = 2.5 * thick + 3
        lo, hi = max(int((min(ay, by) - reach) * S), 0), min(int((max(ay, by) + reach) * S) + 1, H * S)
        if lo >= hi:
            continue
        px, py = (xx[lo:hi] - ax) * wide, yy[lo:hi] - ay
        dx, dy = (bx - ax) * wide, by - ay
        f = np.clip((px * dx + py * dy) / max(dx * dx + dy * dy, 1e-6), 0, 1)
        d = np.hypot(px - f * dx, py - f * dy)
        t = thick * (ta + (tb - ta) * f) * 0.5
        out[lo:hi] = np.maximum(out[lo:hi], np.clip(t + 0.5 - d, 0, 1) * strong)
    return out


def curve(sag, wide, wave=0.0, lean=0.0, n=40):
    top, length = MARGIN * H, (1 - 2 * MARGIN) * H
    g = np.linspace(0, 1, n)
    a, b = r.random() * 6.28, r.random() * 6.28
    bow = 4 * g * (1 - g) * (1 + lean * (g - 0.5))
    x = W / 2 + (sag * length * bow + wave * length * np.sin(np.pi * g) * (np.sin(9 * g + a) + 0.5 * np.sin(19 * g + b))) / wide
    y = top + length * g
    return [(float(p), float(q), 0.75 + 0.5 * abs(2 * h - 1) ** 1.5) for p, q, h in zip(x, y, g)]


def picture(i):
    sag, wide = SAG[i], WIDE[i]
    if i == 7:                      # let go: it hangs from its upper end, its foot curls up
        g = np.linspace(0, 1, 60)
        x = W / 2 + 7 * np.sin(5.2 * g + 0.3) * g + np.where(g > 0.72, 26 * np.sin((g - 0.72) / 0.28 * 4.4) * (g - 0.72) / 0.28, 0)
        y = MARGIN * H + (1 - 2 * MARGIN) * H * np.where(g > 0.72, 0.72 + 0.20 * np.sin((g - 0.72) / 0.28 * 2.5), g)
        main_ = [(float(p), float(q), 1.1 - 0.6 * h) for p, q, h in zip(x, y, g)]
        a = line(main_, 2.4, 0.95, 1)
        second = [(p + 5 * np.sin(8 * h) * h, q * 0.86, t) for (p, q, t), h in zip(main_, g)]
        a = np.maximum(a, line(second, 1.4, 0.55, 1))
        beads = main_
    else:
        main_ = curve(sag, wide, 0.003, 0.25)
        a = line(main_, 2.3, 0.95, wide)
        # a finer one beside it that hangs a little deeper or less deep, and a third; short ones between them
        second = curve(sag * 0.55 + 0.016, wide, 0.004, -0.5)
        third = curve(sag * (1.12 if i == 5 else 1.3) + 0.010, wide, 0.005, 0.6)
        a = np.maximum(a, line(second, 1.6, 0.6, wide))
        a = np.maximum(a, line(third, 1.3, 0.45, wide))
        if sag > 0.05:
            for _ in range(9):
                k = int(4 + r.random() * 31)
                m, n = main_[k], second[min(max(k + int(r.integers(-3, 4)), 0), 39)]
                a = np.maximum(a, line([(m[0], m[1], 1), (n[0], n[1], 1)], 1.4, 0.45, wide))
        # it splays where it sticks
        for end, way in ((main_[0], 1), (main_[-1], -1)):
            for _ in range(4):
                dx, dy = (r.random() - 0.5) * 17 / wide, way * (6 + 12 * r.random())
                a = np.maximum(a, line([(end[0] + dx, end[1] - way * 3, 0.6), (end[0], end[1] + dy, 1)], 1.8, 0.6, wide))
        beads = main_
    # dew: a few drops on it, larger where it hangs lowest
    for _ in range(13):
        x, y, _t = beads[int(2 + r.random() * (len(beads) - 4))]
        big = 1.3 + 1.6 * r.random() ** 2
        a = np.maximum(a, np.clip(big + 0.5 - np.hypot((xx - x) * wide, yy - y), 0, 1))
    return a.reshape(H, S, W, S).mean((1, 3))


sheet = np.zeros((2 * H, 4 * W))
for i in range(8):
    sheet[i // 4 * H:(i // 4 + 1) * H, i % 4 * W:(i % 4 + 1) * W] = picture(i)
Image.fromarray((np.dstack([np.ones_like(sheet)] * 3 + [sheet]) * 255 + 0.5).astype(np.uint8)).save(sys.argv[1])
