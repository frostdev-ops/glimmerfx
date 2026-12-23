# SPDX-License-Identifier: MIT
"""Says how close newly drawn pictures come to the library's: python3 -I art/check.py NEW [REFERENCE]   (REFERENCE: mod/vfx)

For each picture in NEW: the same file, the same pixels, or how far apart. The distances are in steps of 0 to 255, on what is seen:
colour times alpha, and alpha. Needs NumPy and Pillow.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def seen(path):
    a = np.asarray(Image.open(path).convert("RGBA"), np.float32)
    return np.concatenate([a[..., :3] * a[..., 3:] / 255, a[..., 3:]], -1)


def main(new, old):
    counts = {}
    for p in sorted(Path(new).glob("*.png")):
        q = Path(old) / p.name
        if not q.exists():
            kind, note = "not in the library", ""
        elif p.read_bytes() == q.read_bytes():
            kind, note = "same file", ""
        elif np.array_equal(np.asarray(Image.open(p).convert("RGBA")), np.asarray(Image.open(q).convert("RGBA"))):
            kind, note = "same pixels", ""
        else:
            a, b = seen(p), seen(q)
            if a.shape != b.shape:
                kind, note = "another size", f"{a.shape[1]}x{a.shape[0]} for {b.shape[1]}x{b.shape[0]}"
            else:
                d = np.abs(a - b).max(-1)
                kind, note = "differs", f"mean {d.mean():.3f}, 99.9 % within {np.quantile(d, 0.999):.0f}, most {d.max():.0f}"
        counts[kind] = counts.get(kind, 0) + 1
        print(f"{p.stem:16} {kind:12} {note}")
    print(", ".join(f"{n} {k}" for k, n in counts.items()))


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else Path(__file__).resolve().parent.parent / "mod/vfx")
