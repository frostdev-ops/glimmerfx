# SPDX-License-Identifier: MIT
"""thread.py OUT.png : a thread of silk seen from the side, two strands and a little dew, 32 wide and 512 high. White, the thread is in alpha.
NumPy and Pillow. In More Spells it was drawn by a single command, kept here as it was."""
import sys

import numpy as np
from PIL import Image

H, Wd, S = 512, 32, 4
y = (np.arange(H * S) + .5) / (H * S)
x = ((np.arange(Wd * S) + .5) / (Wd * S) * 2 - 1)[None]
r = np.random.default_rng(3)
al = np.zeros((H * S, Wd * S))
for amp, w, ph, f in ((.30, .13, 0, 2.2), (.34, .09, .45, 2.7), (.12, .06, .2, 1.1)):
    al = np.maximum(al, np.clip(1.4 - np.abs(x - (amp * np.sin(6.283 * (f * y + ph)))[:, None]) / w, 0, 1))
for _ in range(9):
    t = r.random()
    al = np.maximum(al, np.clip(1.5 - np.hypot((x - .2 * (r.random() - .5)) * Wd / 2, (y[:, None] - t) * H) / 2.6, 0, 1))
al = al.reshape(H, S, Wd, S).mean((1, 3))
Image.fromarray((np.dstack([np.ones_like(al)] * 3 + [al]) * 255 + .5).astype(np.uint8)).save(sys.argv[1])
