# SPDX-License-Identifier: MIT
"""dots.py OUT : the three small soft pictures.

glow.png     128 px, a soft round light (no alpha: for "additive")
sparkle.png  64 px, a small star with four points (no alpha: for "additive")
smoke.png    128 px, a soft lumpy puff, white, the shape in alpha

Pillow only. They were first drawn for More Spells by single commands, which are kept here as they were, so that a new run gives the
same files."""
import math
import random
import sys

from PIL import Image, ImageChops, ImageFilter

out = sys.argv[1] + "/"


def radial(S, f):
    """a picture from how far a point is from the middle (1: the edge)"""
    im = Image.new("L", (S, S), 0)
    p = im.load()
    for y in range(S):
        for x in range(S):
            r = math.hypot(x - S / 2 + 0.5, y - S / 2 + 0.5) / (S / 2)
            p[x, y] = max(0, min(255, int(255 * f(r, x, y))))
    return im


def noise(S, cells, seed):
    rnd = random.Random(seed)
    small = Image.new("L", (cells, cells))
    small.putdata([rnd.randint(0, 255) for _ in range(cells * cells)])
    return small.resize((S, S), Image.BICUBIC).filter(ImageFilter.GaussianBlur(S / cells / 2))


# glow: a bright core and a smooth fall to black at the edge
S = 128
im = Image.new("L", (S, S), 0)
p = im.load()
for y in range(S):
    for x in range(S):
        r = math.hypot(x - S / 2 + 0.5, y - S / 2 + 0.5) / (S / 2)
        v = 0 if r >= 1 else (1 - r) ** 2.2 * 0.85 + (0.15 if r < 0.12 else 0) * (1 - r / 0.12)
        p[x, y] = int(255 * min(1, v))
Image.merge("RGB", (im, im, im)).save(out + "glow.png")

# sparkle: a small round light and four thin points
S = 64
im = Image.new("L", (S, S), 0)
p = im.load()
for y in range(S):
    for x in range(S):
        dx, dy = abs(x - S / 2 + 0.5) / (S / 2), abs(y - S / 2 + 0.5) / (S / 2)
        r = math.hypot(dx, dy)
        v = max(0, 1 - r) ** 3 + max(0, 1 - dx * 12) * max(0, 1 - dy) ** 2 + max(0, 1 - dy * 12) * max(0, 1 - dx) ** 2
        p[x, y] = int(255 * min(1, v))
Image.merge("RGB", (im, im, im)).save(out + "sparkle.png")

# smoke: a soft disc broken up by noise
S = 128
base = radial(S, lambda r, x, y: 0 if r >= 1 else (1 - r) ** 1.1)
n = noise(S, 6, 23)
puff = ImageChops.multiply(base, n.point(lambda v: int(110 + v * 0.57))).point(lambda v: min(255, int(v * 1.5)))
puff = puff.filter(ImageFilter.GaussianBlur(3))
white = Image.new("L", (S, S), 255)
Image.merge("RGBA", (white, white, white, puff)).save(out + "smoke.png")
