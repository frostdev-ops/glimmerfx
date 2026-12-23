# SPDX-License-Identifier: MIT
"""Makes docs/effects.jpg, the sheet of effects in README.md, from the stills of the night films.

  python3 -I docs/picture.py <folder with the films>

It needs Pillow. When a still is missing it prints the film commands that make it (tools/FILMS.md)."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

# effect, tint, and the part of the 640 x 360 still that is shown: left, top, width (the height is three quarters of it)
TILES = [
    ("aura-shield", "ice", 120, 20, 400), ("hit-star", "orange", 120, 20, 400), ("beam-bolt", "ice", 120, 30, 400), ("orb-sun", "orange", 160, 30, 320),
    ("ground-sigil", "violet", 120, 60, 400), ("blast-flame", "orange", 150, 75, 320), ("aura-flame", "green", 160, 40, 320), ("hole-void", "violet", 160, 40, 320),
    ("ground-spikes", "ice", 120, 60, 400), ("aura-guardians", "ice", 120, 30, 400), ("wave-light", "green", 120, 50, 400), ("aura-swords", "ice", 120, 30, 400),
]
COLUMNS, WIDE, HIGH, MOST = 4, 320, 240, 400_000
OUT = Path(__file__).resolve().with_name("effects.jpg")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    films = Path(sys.argv[1])
    names = {(e, t): f"{e}~{t}-near-night.jpg" for e, t, *_ in TILES}
    found = {key: next((p for p in (films / name, films / "probe" / name) if p.is_file()), None) for key, name in names.items()}
    missing = [key for key, path in found.items() if path is None]
    if missing:
        for tint in sorted({t for _, t in missing}):
            effects = ",".join(e for e, t in missing if t == tint)
            print(f'tools/film.py {effects} --adjust "{tint}: tint={tint}" --view near --sky night')
        sys.exit(f"{len(missing)} stills are missing")

    sheet = Image.new("RGB", (COLUMNS * WIDE, (len(TILES) + COLUMNS - 1) // COLUMNS * HIGH))
    draw, font = ImageDraw.Draw(sheet), ImageFont.load_default(17)
    for n, (effect, tint, left, top, width) in enumerate(TILES):
        x, y = n % COLUMNS * WIDE, n // COLUMNS * HIGH
        still = Image.open(found[effect, tint]).convert("RGB").crop((left, top, left + width, top + width * 3 // 4))
        sheet.paste(still.resize((WIDE, HIGH), Image.LANCZOS), (x, y))
        draw.text((x + 8, y + HIGH - 26), effect, font=font, fill=(235, 235, 235), stroke_width=2, stroke_fill=(0, 0, 0))

    for quality in range(90, 40, -4):
        sheet.save(OUT, quality=quality, optimize=True, progressive=True)
        if OUT.stat().st_size < MOST:
            break
    print(f"{OUT.name}: {sheet.width} x {sheet.height}, {OUT.stat().st_size // 1000} KB, quality {quality}")


if __name__ == "__main__":
    main()
