"""webs.py OUT : kit-silk.png (standing webs) and kit-thorn.png (clusters of thorns). Grey, light from above left. NumPy and Pillow. Written
for More Spells."""
import sys, math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
D = Path(sys.argv[1]); rng = np.random.default_rng(5)

exec(compile((Path(__file__).with_name("briar.py")).read_text().split("def cane")[0], "briar", "exec"))        # Cell, noise, N, S, n
def save(cells, name, foot=7):
    out = np.zeros((2 * N, 4 * N, 4), np.uint8)
    for c, im in enumerate(cells):
        im = im.reshape(N, S, N, S, 4); a = im[..., 3:].mean((1, 3)); rgb = (im[..., :3] * im[..., 3:]).mean((1, 3)) / np.maximum(a, 1e-4)
        a = a * np.clip((np.arange(N)[::-1, None, None] + 1) / foot, 0, 1)
        out[c // 4 * N:(c // 4 + 1) * N, c % 4 * N:(c % 4 + 1) * N] = (np.clip(np.dstack([rgb, a]), 0, 1) * 255 + .5).astype(np.uint8)
    Image.fromarray(out).save(D / name)
# thorns: a tall crooked one, two or three lower ones that lean away from it
cells = []
for c in range(8):
    cell = Cell(); r = np.random.default_rng(70 + c); s = (-1) ** c
    for b in range(4, -1, -1):
        t = np.linspace(0, 1, 26); far = b > 0
        h = (.95 - .10 * r.random()) if not far else (.30 + .34 * r.random()); lean = s * (.10 + .18 * r.random()) if not far else (-1) ** b * (.16 + .34 * r.random())
        x0 = 0.02 * s if not far else (-1) ** b * (.12 + .16 * r.random()); hook = -.9 * lean if not far else .5 * lean
        x = x0 + lean * t + hook * t ** 3 + .02 * np.sin(t * 7 + 6 * r.random()); y = h * t - .03
        w = (.150 if not far else .095) * (.85 + .3 * r.random()); R = w * (1 - t) ** .85 + .0012
        before = cell.a.copy(); cb = cell.c.copy(); cell.tube(np.stack([x, y], 1), R, 300 + 10 * c + b, .92 if not far else .72)
        # bark at the foot, pale and polished towards the point
        m = np.clip(Y / max(h, .1), 0, 1); new = np.abs(cell.c - cb) + np.abs(cell.a - before) > 1e-4
        cell.c = np.where(new, np.clip(cell.c * (.58 + 1.35 * m ** 2.4), 0, 1), cell.c)
    cells.append(np.dstack([cell.c / np.maximum(cell.a, 1e-4)] * 3 + [cell.a]))
save(cells, "kit-thorn.png")
# silk: a torn curtain that hangs between some points in the air and runs out to the ground on both sides: swags, ties between them, a film that catches the light
K = 4; m = N * K; cells = []
for c in range(8):
    r = np.random.default_rng(900 + c); film, lines = Image.new("L", (m, m), 0), Image.new("L", (m, m), 0); df, dl = ImageDraw.Draw(film), ImageDraw.Draw(lines)
    P = lambda p: [((a + 1) / 2 * m, (1 - b) * m) for a, b in p]
    u = np.linspace(0, 1, 25)[:, None]; k = 2 + (c % 3 == 2); xs = np.linspace(-.46, .46, k) + (r.random(k) - .5) * .16; hs = .44 + .16 * r.random(k); hs[c % k] = (.74, .60, .68, .80)[c % 4]
    for back in (1, 0):                                             # a second curtain behind it, dimmer and lower
        g = 150 if back else 240; q = .72 if back else 1; off = .16 if back else 0
        pts = [np.array([-.98, 0.0])] + [np.array([x + off, h * q]) for x, h in zip(xs, hs)] + [np.array([.98, 0.0])]
        for i in range(len(pts) - 1):
            A, B = pts[i], pts[i + 1]; end = i in (0, len(pts) - 2); d = abs(B[0] - A[0]); rows = []
            for j in range(8):
                f = 1 - j * .125; a_, b_ = A * [1, f], B * [1, f]
                if end: a_, b_ = (A * [1 - .10 * j, 1], b_) if i == 0 else (a_, B * [1 - .10 * j, 1])   # the outer threads come down fanwise
                t = a_ + (b_ - a_) * u; sag = (.13 + .05 * r.random() + .012 * j) * d * (1.2 if not end else 1.45); t[:, 1:] -= sag * 4 * u * (1 - u); t[:, 1] = np.maximum(t[:, 1], 0); rows.append(t)
                if j == 0 or r.random() < .86: dl.line(P(t), fill=int(g * (1 if j % 3 == 0 else .8)), width=int((6 if j == 0 else 3.4) * 1.4), joint="curve")
            for j in range(7):
                for e in range(int(3 + 4 * d)):
                    w = r.integers(1, 24); w2 = int(np.clip(w + r.integers(-1, 2), 0, 24)); dl.line(P([rows[j][w], rows[j + 1][w2]]), fill=int(g * .62), width=4)
                if r.random() < (.75 if j < 4 else .45):
                    x0 = r.integers(0, 10); x1 = r.integers(15, 25); df.polygon(P(np.concatenate([rows[j][x0:x1], rows[j + 1][x0:x1][::-1]])), fill=int((95 + 95 * r.random()) * (.7 if back else 1)))
        for x, h in pts[1:-1]:                                       # where it hangs, threads run on into the air, and one straight down
            dl.line(P([(x, h), (x + .05 * (r.random() - .5), 0)]), fill=int(g * .7), width=5)
            for e in range(3): z = np.array([x, h]); w = z + [(r.random() - .5) * .16, .03 + .05 * r.random()]; dl.line(P([z, w]), fill=int(g * .7), width=3)
    a = lambda im, b: np.asarray(im.filter(ImageFilter.GaussianBlur(b)), np.float32) / 255
    yy, xx = np.mgrid[0:m, 0:m].astype(np.float32) / m; g = .30 + .95 * noise(xx * 1.0, yy * .5, 22, 3 + c) * (.5 + noise(xx, yy, 6, 30 + c))
    f = np.clip(a(film, 8) * g, 0, 1); l = np.clip(a(lines, 1.2) * 1.25 + .40 * a(lines, 7), 0, 1); al = np.clip(l + f * (1 - l), 0, 1); col = (.74 + .26 * l) * (1.04 - .24 * yy)
    side = np.clip((1 - np.abs(xx * 2 - 1)) / .05, 0, 1); im = np.dstack([col] * 3 + [al * side]); im = im.reshape(N, K, N, K, 4).mean((1, 3)); cells.append(np.repeat(np.repeat(im, S, 0), S, 1))
save(cells, "kit-silk.png", 36)
