"""wolf.py OUT : kit-wolf.png, a wolf of light at a gallop, 8 pictures that repeat, 4 x 2 cells of 256 x 128 (2 m x 1 m, it runs to the right);
kit-paw.png, one print, 128 px, toes up. NumPy and Pillow. Written for More Spells."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image
D = Path(sys.argv[1]); W, H, S = 256, 128, 3; T = 2 * np.pi
yy, xx = np.mgrid[0:H * S, 0:W * S]; X = (xx + .5) / (W * S) * 2 - 1.06; Y = 1 - (yy + .5) / (H * S) - .03
def noise(x, y, s):
    g = np.random.default_rng(s).random((64, 64)); i, j = np.floor(x).astype(int), np.floor(y).astype(int); a, b = x - i, y - j; a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    q = lambda p, o: g[p % 64, o % 64]
    return (q(i, j) * (1 - a) + q(i + 1, j) * a) * (1 - b) + (q(i, j + 1) * (1 - a) + q(i + 1, j + 1) * a) * b
def cap(p, q, r0, r1):
    dx, dy = q[0] - p[0], q[1] - p[1]; t = np.clip(((X - p[0]) * dx + (Y - p[1]) * dy) / (dx * dx + dy * dy + 1e-9), 0, 1); return np.hypot(X - p[0] - t * dx, Y - p[1] - t * dy) - (r0 + (r1 - r0) * t)
def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def go(p, a, l): return (p[0] + l * np.sin(a), p[1] - l * np.cos(a))
def leg(J, ph, t, front):
    s, c = np.sin(T * (t + ph)), np.cos(T * (t + ph)); fold = max(c, 0) ** .8
    if front:
        a = .10 + .80 * s; e = go(J, a - .25, .17); w = go(e, a + .10 - 1.35 * fold, .19); f = go(w, a + .35 - 1.7 * fold, .07); return [(J, e, .070, .046), (e, w, .042, .028), (w, f, .028, .025)]
    a = .05 + .78 * s; k = go(J, a + .42, .19); h = go(k, a - .62 - .55 * fold, .19); f = go(h, a + .25 - .75 * fold, .15); g = (f[0] + .045, f[1] - .004); return [(J, k, .092, .052), (k, h, .046, .026), (h, f, .030, .023), (f, g, .025, .020)]
def tri(a, b, c):
    e = lambda p, q: (X - p[0]) * (q[1] - p[1]) - (Y - p[1]) * (q[0] - p[0]); n = lambda p, q: np.hypot(q[0] - p[0], q[1] - p[1]); return -np.minimum(np.minimum(e(a, b) / n(a, b), e(b, c) / n(b, c)), e(c, a) / n(c, a))
cells = []
for fr in range(8):
    t = fr / 8; bob = .030 * np.sin(T * (t + .10)); pit = .055 * np.sin(T * (t + .35)); st = .035 * np.sin(T * (t + .15))                  # up and down, nose up and down, stretched and gathered
    P = lambda x, y: (x * (1 + st) , y + bob + pit * x)
    hip, sh = P(-.33, .55), P(.24, .55); d = cap(P(-.31, .565), P(-.08, .575), .098, .088)
    d = smin(d, cap(P(-.10, .575), P(.16, .550), .088, .134), .05); d = smin(d, cap(P(.16, .55), P(.28, .55), .134, .108), .05)
    d = smin(d, cap(P(.22, .60), P(.46, .665), .122, .080), .05); d = smin(d, cap(P(.48, .690), P(.54, .682), .076, .064), .03); d = smin(d, cap(P(.56, .668), P(.685, .640), .048, .031), .025)                     # neck, skull, muzzle
    d = np.minimum(d, cap(P(.440, .735), P(.405, .825), .036, .006)); d = np.minimum(d, cap(P(.500, .740), P(.485, .835), .034, .006))
    w = .05 * np.sin(T * (t + .55)); a, b, c, e = P(-.40, .60), P(-.56, .585 + w * .5), P(-.76, .545 + w), P(-.93, .520 + w * 1.4); d = smin(d, cap(a, b, .034, .046), .03); d = smin(d, cap(b, c, .046, .050), .02); d = smin(d, cap(c, e, .048, .012), .02)
    far = np.full_like(d, 9.)
    for J, ph, fnt, near in ((hip, .02, 0, 1), (sh, .55, 1, 1), (hip, .13, 0, 0), (sh, .66, 1, 0)):
        for p, q, r0, r1 in leg((J[0] + (.03 if not near else 0), J[1] - .05), ph, t, fnt):
            c_ = cap(p, q, r0, r1)
            if near: d = smin(d, c_, .022)
            else: far = np.minimum(far, c_)
    back = np.clip(.45 - X, 0, 1.2); fur = (.020 + .030 * back) * (noise(X * 9 + Y * 6 + fr * .5, Y * 34 - X * 5, 3) - .5) + (.014 + .014 * back) * (noise(X * 22 + fr, Y * 60, 5) - .5); trunk = np.clip((Y - .34) / .16, 0, 1); fur = fur * trunk + .030 * (1 - trunk) * (noise(X * 11 + fr * .7, Y * 9, 6) - .5); d = d + fur; far = far + fur
    # not a drawing in light but mist that has a wolf's shape: brightest along the back, torn at the edge, streaming away behind and at the feet
    flow = noise(X * 4 + fr * .8 + Y * 2, Y * 21 - X * 3, 11); lump = noise(X * 6 + fr * .5, Y * 8, 12)
    def light(d):
        g = -np.gradient(d, axis=0) * H * S / 1.0; up = .30 + .70 * np.clip(g * .5 + .35, 0, 1); rim = np.exp(np.minimum(d, 0) / .046) * up * np.clip(.25 + 1.25 * lump, 0, 1); deep = np.exp(np.minimum(d, 0) / .10)
        solid = np.clip(.42 + .75 * (X + .75), .30, 1) * np.clip(.40 + 1.5 * (Y - .02), .40, 1)
        return np.clip(-d / .022 + .5, 0, 1) * np.clip((.16 + .46 * (flow * trunk + .5 * (1 - trunk)) * deep + .92 * rim) * (solid + .35 * lump), 0, 1), rim
    a1, r1 = light(d); a0, r0 = light(far); a = a1 + a0 * .6 * (1 - a1); l = np.where(a1 > .01, .52 + .5 * r1, .45 + .3 * r0); halo = .22 * np.exp(-np.maximum(np.minimum(d, far), 0) / .045); a = a + halo * (1 - a)
    # it leaves light behind: smeared towards the tail, torn into streaks
    tr = np.zeros_like(a); px = W * S / 2
    for i in range(1, 30): m = i * .028; k = int(m * px); z = np.zeros_like(a); z[:, :-k] = a1[:, k:]; tr = np.maximum(tr, z * np.exp(-m / .30))
    tr *= np.clip(1.9 * noise(X * 3 + 9 * t * 0 + fr * .7, Y * 26, 8) - .50, 0, 1) * .95; a = a + tr * (1 - a); a *= np.clip((X + 1.05) / .10, 0, 1)
    im = np.dstack([np.clip(l, 0, 1)] * 3 + [np.clip(a, 0, 1)]).reshape(H, S, W, S, 4); al = im[..., 3:].mean((1, 3)); rgb = (im[..., :3] * im[..., 3:]).mean((1, 3)) / np.maximum(al, 1e-4); cells.append(np.dstack([rgb, al]))
o = np.concatenate([np.concatenate(cells[:4], 1), np.concatenate(cells[4:], 1)]); i = Image.fromarray((o * 255 + .5).astype(np.uint8)); i.save(D / "kit-wolf.png")
n = 128 * 4; yy, xx = np.mgrid[0:n, 0:n]; X, Y = (xx + .5) / n * 2 - 1, 1 - (yy + .5) / n * 2
def ell(x, y, a, b, r): c, s = np.cos(r), np.sin(r); u, v = (X - x) * c + (Y - y) * s, -(X - x) * s + (Y - y) * c; return (np.hypot(u / a, v / b) - 1) * min(a, b)
d = smin(smin(ell(0, -.22, .27, .24, 0), ell(-.20, -.36, .15, .14, .4), .1), ell(.20, -.36, .15, .14, -.4), .1)
for x, y, r in ((-.42, .14, .35), (-.16, .42, .10), (.16, .42, -.10), (.42, .14, -.35)): d = np.minimum(d, ell(x, y, .125, .20, r)); d = np.minimum(d, cap((x * 1.08, y + .25), (x * 1.14, y + .34), .030, .008))
a = np.clip(-d / .02 + .5, 0, 1) * (.55 + .45 * np.exp(np.minimum(d, 0) / .05)) * (.75 + .5 * noise(X * 7, Y * 7, 2)); a = np.clip(a + .40 * np.exp(-np.maximum(d, 0) / .09) * (1 - a), 0, 1) * np.clip((1 - np.maximum(abs(X), abs(Y))) / .1, 0, 1)
p = np.dstack([np.ones_like(a)] * 3 + [a]).reshape(128, 4, 128, 4, 4).mean((1, 3)); pi = Image.fromarray((p * 255 + .5).astype(np.uint8)); pi.save(D / "kit-paw.png")
