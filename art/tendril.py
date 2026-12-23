"""tendril.py OUT.png : strands of life along a line, 8 pictures that repeat for ever, each 128 wide and 512 high. The foe is at the top, the hand at
the foot; everything in them runs to the foot. NumPy and Pillow. Written for More Spells."""
import sys
import numpy as np
from PIL import Image
H, WD, S = 512, 128, 2; h, w = H * S, WD * S; rng = np.random.default_rng(4)
y = 1 - (np.arange(h) + .5) / h; x = ((np.arange(w) + .5) / w * 2 - 1)[None, :]; T = 2 * np.pi                       # y 0 at the hand, 1 at the foe
env = (.04 + .96 * np.sin(np.pi * np.clip(y, 0, 1) ** 1.7) ** 1.0) * .66 + .16 * y; strands = []
for i in range(5):
    fat = i < 3; strands.append(dict(a=rng.uniform(.45, 1.0) * (1 if fat else 1.15), f=rng.uniform(.6, 1.2), n=1, p=rng.random(), b=rng.uniform(.10, .30), g=rng.uniform(2.2, 4), m=int(rng.integers(1, 3)), q=rng.random(), w=rng.uniform(.105, .140) if fat else rng.uniform(.026, .040), k=int(rng.integers(2, 4)), o=rng.random(), side=(-1) ** i * rng.uniform(.0, .5)))
frames = []
for fr in range(8):
    t = fr / 8; lum, al = np.zeros((h, w)), np.zeros((h, w))
    for s in sorted(strands, key=lambda s: s["w"]):
        c = env * (s["side"] + s["a"] * np.sin(T * (s["f"] * y + s["n"] * t + s["p"])) * .62 + s["b"] * np.sin(T * (s["g"] * y + s["m"] * t + s["q"])))
        ph = (y * s["k"] + t + s["o"]) % 1; bead = np.exp(-((ph - .5) / .13) ** 2)                                      # drops that run down the strand
        r = s["w"] * (.40 + .75 * y ** .7) * (.62 + 1.25 * bead); slope = np.gradient(c, 1 / h) * (WD / H) * .5; r = r * np.sqrt(1 + np.minimum(slope ** 2, 4))
        d = np.abs(x - c[:, None]) / r[:, None]; a = np.clip((1.12 - d) / .30, 0, 1); core = np.clip(1 - d ** 2, 0, 1)
        side = np.clip(1 - np.abs(x - c[:, None] + .30 * r[:, None]) / (.55 * r[:, None]), 0, 1)
        l = .10 + .34 * core + .80 * side ** 2 * (.35 + .9 * bead[:, None]); lum = l * a + lum * (1 - a); al = a + al * (1 - a)
        halo = np.exp(-(d / 2.4) ** 2) * .20; lum = np.where(al > 0, lum, .3); al = al + halo * (1 - al)
    fade = np.clip(y / .05, 0, 1) * np.clip((1 - y) / .04, 0, 1); al = al * fade[:, None] * np.clip((1 - np.abs(x)) / .08, 0, 1)
    im = np.dstack([lum] * 3 + [al]).reshape(H, S, WD, S, 4); a = im[..., 3:].mean((1, 3)); rgb = (im[..., :3] * im[..., 3:]).mean((1, 3)) / np.maximum(a, 1e-4); frames.append(np.clip(np.dstack([rgb, a]), 0, 1))
o = (np.concatenate(frames, 1) * 255 + .5).astype(np.uint8); Image.fromarray(o).save(sys.argv[1])
