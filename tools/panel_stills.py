#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The pictures in the panel of /fx: one small still per effect, all in one image (mod/panel/stills.png, with its list in stills.json).

    python3 -I tools/panel_stills.py FOLDER [--ending=-near-night.jpg]

FOLDER has one still per effect, <effect><ending>, as tools/film.py leaves them. Run it again when the looks of effects have changed. An effect
without a still is named here and gets the panel's plain mark. Takes a few seconds and needs Pillow and numpy.
"""
import argparse
import json
import pathlib
import sys

import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
CELL = (96, 64)     # the panel draws them 84 units wide
COLUMNS = 12
MOST = 1_000_000    # bytes; the package is not to grow by more


def cut(path):
    """The part of the still where the effect is, in the shape of a cell: the light that the ground and the sky do not have."""
    image = Image.open(path).convert("RGB")
    shape = CELL[0] / CELL[1]
    a = np.asarray(image).astype(np.float32)
    grey = np.median(a.reshape(-1, 3), axis=0)
    if image.width < image.height * shape:      # a square still: a tall effect needs more room beside it than there is
        wider = Image.new("RGB", (round(image.height * shape), image.height), tuple(int(c) for c in grey))
        wider.paste(image, ((wider.width - image.width) // 2, 0))
        a = np.asarray(wider).astype(np.float32)
    seen = np.abs(a - grey).sum(axis=2)
    seen = np.clip(seen - 60, 0, 240)
    high, wide = seen.shape
    if seen.sum() < 1000:
        box = (wide / 2, high / 2, high)
    else:
        def span(line):
            s = np.cumsum(line) / line.sum()
            return np.searchsorted(s, 0.03), np.searchsorted(s, 0.97)
        (x0, x1), (y0, y1) = span(seen.sum(axis=0)), span(seen.sum(axis=1))
        tall = max(y1 - y0, (x1 - x0) / shape) * 1.25
        box = ((x0 + x1) / 2, (y0 + y1) / 2, min(max(tall, high * 0.24), high))
    x, y, tall = box
    broad = tall * shape
    x = min(max(x, broad / 2), wide - broad / 2)
    y = min(max(y, tall / 2), high - tall / 2)
    # the night around it goes darker and the effect lighter: these are small
    a = np.maximum(a - 0.8 * grey, 0)
    light = np.percentile(a.max(axis=2), 99.7)
    a = np.clip(a * min(235 / max(light, 1), 2.6), 0, 255)
    return Image.fromarray(a.astype(np.uint8)).resize(CELL, Image.LANCZOS, box=(x - broad / 2, y - tall / 2, x + broad / 2, y + tall / 2))


def main():
    p = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("folder", type=pathlib.Path)
    p.add_argument("--ending", default="-black.jpg")
    p.add_argument("--out", type=pathlib.Path, default=ROOT / "mod" / "panel")
    o = p.parse_args()
    names = sorted(f.stem for f in (ROOT / "mod" / "catalog").glob("*.json"))
    have = [n for n in names if (o.folder / (n + o.ending)).exists()]
    for n in sorted(set(names) - set(have)):
        print("no still:", n)
    if not have:
        sys.exit("no still in " + str(o.folder))
    rows = -(-len(have) // COLUMNS)
    sheet = Image.new("RGB", (COLUMNS * CELL[0], rows * CELL[1]))
    for i, n in enumerate(have):
        sheet.paste(cut(o.folder / (n + o.ending)), (i % COLUMNS * CELL[0], i // COLUMNS * CELL[1]))
    o.out.mkdir(parents=True, exist_ok=True)
    png = o.out / "stills.png"
    sheet.quantize(256, Image.Quantize.MEDIANCUT, dither=Image.Dither.FLOYDSTEINBERG).save(png, optimize=True)
    (o.out / "stills.json").write_text(json.dumps({"columns": COLUMNS, "width": CELL[0], "height": CELL[1], "names": have}) + "\n")
    size = png.stat().st_size
    print(f"{len(have)} of {len(names)} effects, {sheet.width} x {sheet.height}, {size / 1000:.0f} kB")
    if size > MOST:
        sys.exit(f"more than {MOST / 1000:.0f} kB: make CELL smaller")


if __name__ == "__main__":
    main()
