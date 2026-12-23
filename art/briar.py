"""briar.py OUT.png : eight arching canes with thorns, side view, 4 x 2 cells of 256 px, foot in the middle of the lower edge. Grey, light from above left.
webs.py takes its helpers (Cell, noise) from the top of this file. NumPy and Pillow. Written for More Spells."""
import sys
import numpy as np
from PIL import Image
N, S = 256, 2                    # cell, supersampling
n = N * S; rng = np.random.default_rng(11)
yy, xx = np.mgrid[0:n, 0:n].astype(np.float32); X, Y = (xx + .5) / n * 2 - 1, 1 - (yy + .5) / n      # x -1..1, y 0 at the foot .. 1
def noise(x, y, f, s):
    r = np.random.default_rng(s); g = r.random((64, 64)); u, v = x * f + 100, y * f + 100; i, j = np.floor(u).astype(int), np.floor(v).astype(int); a, b = u - i, v - j; a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    q = lambda p, o: g[p % 64, o % 64]
    return (q(i, j) * (1 - a) + q(i + 1, j) * a) * (1 - b) + (q(i, j + 1) * (1 - a) + q(i + 1, j + 1) * a) * b
class Cell:
    def __init__(s): s.c, s.a = np.zeros((n, n), np.float32), np.zeros((n, n), np.float32)
    def over(s, c, a): s.c = c * a + s.c * (1 - a); s.a = a + s.a * (1 - a)
    def tube(s, P, R, seed, dark=1.0):
        """a round, tapering branch along the points P (x from -1..1 in half cells, y 0..1); R half widths"""
        best, off, rad = np.full((n, n), 9., np.float32), np.zeros((n, n), np.float32), np.ones((n, n), np.float32); along = np.zeros((n, n), np.float32)
        for k in range(len(P) - 1):
            (x0, y0), (x1, y1) = P[k], P[k + 1]; dx, dy = (x1 - x0) * .5, y1 - y0; L = dx * dx + dy * dy + 1e-9
            qx, qy = (X - x0) * .5, Y - y0; t = np.clip((qx * dx + qy * dy) / L, 0, 1); ex, ey = qx - t * dx, qy - t * dy
            r = R[k] + (R[k + 1] - R[k]) * t; d = np.hypot(ex, ey) / r; m = d < best
            best[m] = d[m]; sgn = (ex * -.62 + ey * .78) / np.maximum(r, 1e-6); off[m] = sgn[m]; rad[m] = r[m]; along[m] = k + t[m]
        z = np.sqrt(np.clip(1 - best ** 2, 0, 1)); lit = np.clip(.62 * off + .55 * z, 0, 1)
        c = (.13 + .75 * lit + .18 * np.clip(off, 0, 1) ** 6) * (.75 + .5 * noise(X * 3 + along * .2, Y, 18, seed)) * dark
        s.over(np.clip(c, 0, 1), np.clip((1 - best) * rad * n / 1.2, 0, 1))
def cane(cell, x0, lean, top, reach, w, seed, thorns):
    t = np.linspace(0, 1, 34); r = np.random.default_rng(seed)
    # up, over, and down again a little, with a wander
    x = x0 + lean * t + reach * t ** 2.2 + .035 * np.sin(t * 9 + r.random() * 6) ; y = top * (np.sin(np.clip(t * 1.18, 0, 1.18) * np.pi * .56)) - .16 * t ** 5
    y = np.where(t == 0, -.02, y); P = np.stack([x, y], 1); R = w * (1 - .82 * t) + .0022
    for i in range(thorns):                                    # behind and in front
        f = .07 + .88 * (i + r.random() * .5) / thorns; k = f * 33; a = int(k); p = P[a] + (P[min(a + 1, 33)] - P[a]) * (k - a); d = P[min(a + 1, 33)] - P[max(a - 1, 0)]; d = np.array([d[0] * .5, d[1]]); d /= np.hypot(*d) + 1e-9
        side = (-1) ** i; nrm = np.array([-d[1], d[0]]) * side; l = (.055 + .06 * r.random()) * (1.15 - .6 * f); rr = R[a]
        q = np.linspace(0, 1, 6)[:, None]; pts = nrm * (rr * .4 + l * q) + d * (-.55 * l * q ** 2)      # a thorn points out and bends back towards the foot
        T = p + pts * [2, 1]; cell.tube(T, (rr * .62 + .004) * (1 - q[:, 0]) ** .8 + .0008, seed + i, 1.18)
    cell.tube(P, R, seed)
out = np.zeros((2 * N, 4 * N, 4), np.uint8)
for c in range(8):
    cell = Cell(); r = np.random.default_rng(40 + c); s = (-1) ** c
    for b in range(2 + (c % 3 == 0)):
        s2 = s * (1 if b != 1 else -1); cane(cell, .05 * (b - 1), s2 * (.06 + .22 * r.random()), (.93, .66, .48)[b] * (.86 + .14 * r.random()), s2 * (.34 + .34 * r.random()), (.021, .017, .013)[b], 100 * c + 10 * b, (13, 10, 8)[b])
    im = np.dstack([cell.c / np.maximum(cell.a, 1e-4)] * 3 + [cell.a]); im = im.reshape(N, S, N, S, 4); a = im[..., 3:].mean((1, 3)); rgb = (im[..., :3] * im[..., 3:]).mean((1, 3)) / np.maximum(a, 1e-4)
    a = a * np.clip((np.arange(N)[::-1, None, None] + 1) / 7, 0, 1)                 # the foot sinks into the ground
    out[c // 4 * N:(c // 4 + 1) * N, c % 4 * N:(c % 4 + 1) * N] = (np.clip(np.dstack([rgb, a]), 0, 1) * 255 + .5).astype(np.uint8)
# the edge pixels keep the branch's grey, so that the smaller pictures don't darken it
Image.fromarray(out).save(sys.argv[1])
