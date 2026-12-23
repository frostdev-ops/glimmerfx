# SPDX-License-Identifier: MIT
"""The sheets and strips of film_job.py: the pictures that the render processes kept, side by side and labelled. Runs on the film machine.

A sheet in the job file: out (file name), kind ("best": one cell per film; "rows": one row of moments per film; "strip": one row),
title, cells (film ids)."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

LIMIT = 1_500_000
BACK = (24, 24, 26)


def font(size):
    for name in ("/System/Library/Fonts/Menlo.ttc", "Menlo.ttc", "DejaVuSansMono.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def label(draw, at, text, size=15):
    draw.text((at[0] + 1, at[1] + 1), text, fill=(0, 0, 0), font=font(size))
    draw.text(at, text, fill=(255, 255, 255), font=font(size))


def fitted(path, width, height):
    """A picture inside a cell of this size, centred, its shape kept."""
    cell = Image.new("RGB", (width, height), BACK)
    if Path(path).exists():
        with Image.open(path) as im:
            im = im.convert("RGB")
            grow = min(width / im.width, height / im.height)     # a cut-out fills its cell too
            im = im.resize((max(round(im.width * grow), 1), max(round(im.height * grow), 1)), Image.LANCZOS)
            cell.paste(im, ((width - im.width) // 2, (height - im.height) // 2))
    return cell


def save(image, path):
    """As a JPEG of at most 1.5 MB: less quality first, then fewer pixels."""
    path.parent.mkdir(parents=True, exist_ok=True)
    quality = 90
    while True:
        image.save(path, quality=quality)
        if path.stat().st_size <= LIMIT:
            return path
        if quality > 68:
            quality -= 8
        else:
            image = image.resize((int(image.width * 0.85), int(image.height * 0.85)), Image.LANCZOS)


def times(report, key):
    r = report["films"].get(key, {})
    if not r.get("ok"):
        return "FAILED: " + str(r.get("error", ""))[:60]
    return "NOTHING TO SEE" if r.get("empty") else ""


def make(job, report, work, out):
    films = {f["id"]: f for f in job["films"]}
    made = []
    for sheet in job["sheets"]:
        kind, cells = sheet["kind"], sheet["cells"]
        if kind == "best":
            square = all(films[c]["size"][0] == films[c]["size"][1] for c in cells)
            columns = min(5 if square else 4, len(cells))
            width, height = (360, 360) if square else (480, 270)
            per_page = columns * (6 if square else 8)
            for page in range((len(cells) + per_page - 1) // per_page):
                part = cells[page * per_page:(page + 1) * per_page]
                rows = (len(part) + columns - 1) // columns
                image = Image.new("RGB", (max(columns * (width + 4), 640), rows * (height + 4)), BACK)
                draw = ImageDraw.Draw(image)
                for i, c in enumerate(part):
                    x, y = i % columns * (width + 4), i // columns * (height + 4)
                    image.paste(fitted(work / c / "best.png", width, height), (x, y))
                    r = report["films"].get(c, {})
                    label(draw, (x + 6, y + 4), f"{films[c]['label']}  {r.get('best', 0):.2f} s")
                    if note := times(report, c):
                        label(draw, (x + 6, y + height // 2), note)
                name = sheet["out"] if not page else sheet["out"].replace(".jpg", f"-{page + 1}.jpg")
                made.append(str(save(image, out / name).relative_to(out)))
        else:
            count = sheet.get("moments", 6)
            if kind == "strip":
                width, height, left = 360, 202 if films[cells[0]]["size"][0] != films[cells[0]]["size"][1] else 360, 0
            else:
                width, height, left = 300, 169, 150
            top = 30
            image = Image.new("RGB", (left + count * (width + 3), top + len(cells) * (height + 3)), BACK)
            draw = ImageDraw.Draw(image)
            label(draw, (8, 6), sheet["title"], 17)
            for row, c in enumerate(cells):
                y = top + row * (height + 3)
                r = report["films"].get(c, {})
                for k in range(count):
                    x = left + k * (width + 3)
                    image.paste(fitted(work / c / f"m{k}.png", width, height), (x, y))
                    if r.get("moments"):
                        label(draw, (x + 5, y + 3), f"{r['moments'][k]:.2f} s", 12)
                if left:
                    words = films[c]["row"].split(" ")
                    lines, line = [], ""
                    for word in words:
                        if line and len(line) + len(word) > 15:
                            lines.append(line)
                            line = word
                        else:
                            line = f"{line} {word}".strip()
                    for n, text in enumerate([*lines, line]):
                        label(draw, (7, y + height // 2 - 12 + 19 * n - 9 * len(lines)), text, 15)
                if note := times(report, c):
                    label(draw, (left + 8, y + height - 24), note)
            made.append(str(save(image, out / sheet["out"]).relative_to(out)))
    return made
