#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Draws the panel of /fx as a picture, without the game: what stands where, how much of the screen it takes, and the longest texts.

    GLIMMERFX_LAYOUT=<folder> dotnet test tests/GlimmerFX.Tests.csproj --filter The_layout_can_be_drawn
    python3 -I tools/panel_layout.py <folder>

The test writes layout.json from the page's own drawing calls, so this knows no numbers of its own but the window's frame. The colours are the ones
Kiln's game look starts with; the letters are not the game's. Needs Pillow.
"""
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
FONTS = pathlib.Path("/usr/share/fonts/noto")
NAMES = "Ink Sub Muted Panel PanelDark ListTop ListBottom Field Rail Bar Edge FieldEdge Rule Hover HoverControl Selected SelectedBar Trim Gold TabRule FocusFill FocusInk FocusSub Ember Ok Info Warn Bad".split()
COLOURS = dict(zip(NAMES, """fbecff c0cdd5 a8b2c2 313146 252531 2e3042 262b3a 202431 1c202d 1b202d 565a69 636575 5c5d6a 393e50 464756 424454 cfb481 ffcb8b f5c558 dfbd7c
d6d5c6 222635 3d4550 ed854a a1d59d a7d5ed ffe09b ff9c99""".split()))
COLOURS |= {"CaptionGold": "d9bc8a"}
FRAME = (22, 68)        # left and top of the content in the window; the title row is above it


def rgb(text, back=(37, 37, 49)):
    name, _, alpha = text.partition(" ")
    h = name[1:] if name.startswith("#") else COLOURS[name]
    a = float(alpha or 1)
    return tuple(round(int(h[i:i + 2], 16) * a + back[i // 2] * (1 - a)) for i in (0, 2, 4))


class Pen:
    def __init__(self, size, scale):
        self.s = scale
        self.image = Image.new("RGB", (round(size[0] * scale), round(size[1] * scale)), (58, 74, 62))
        self.d = ImageDraw.Draw(self.image)
        self.fonts = {}
        self.stills = Image.open(ROOT / "mod/panel/stills.png").convert("RGB")
        self.list = json.loads((ROOT / "mod/panel/stills.json").read_text())

    def font(self, size, bold):
        key = (round(size * self.s * 0.86), bold)      # as wide as the game's letters are
        if key not in self.fonts:
            self.fonts[key] = ImageFont.truetype(FONTS / ("NotoSans-Bold.ttf" if bold else "NotoSans-Regular.ttf"), key[0])
        return self.fonts[key]

    def box(self, x, y, w, h):
        return [round(x * self.s), round(y * self.s), round((x + w) * self.s) - 1, round((y + h) * self.s) - 1]

    def write(self, x, y, text, size, colour, most, align="Left", bold=False):
        f = self.font(size, bold)
        while text and f.getlength(text) > most * self.s + 1:
            text = text[:-2] + "\u2026" if text.endswith("\u2026") else text[:-1] + "\u2026"
        wide = f.getlength(text) / self.s
        x -= {"Center": wide / 2, "Right": wide}.get(align, 0)
        self.d.text((x * self.s, y * self.s), text, font=f, fill=colour)

    def tell(self, x, y, w, text, size, colour):
        f, line = self.font(size, False), ""
        for word in text.split(" "):
            if line and f.getlength(line + " " + word) > w * self.s:
                self.d.text((x * self.s, y * self.s), line, font=f, fill=colour)
                y, line = y + size * 1.1, word
            else:
                line = (line + " " + word).strip()
        self.d.text((x * self.s, y * self.s), line, font=f, fill=colour)

    def window(self, x, y, w, h, title, sheet):
        self.d.rectangle(self.box(x, y, w, h), fill=(37, 40, 54), outline=rgb("Trim"), width=max(1, round(2 * self.s)))
        top = y + (FRAME[1] if title else 20)
        if title:
            self.write(x + w / 2, y + 16, title, 28, rgb("Ink"), w - 90, "Center", True)
            self.write(x + w - 30, y + 18, "x", 24, rgb("Sub"), 20, "Center")
        self.draw(sheet, x + FRAME[0], top)

    def draw(self, sheet, ox, oy):
        clip = None
        for what, x, y, w, h, text, colour, size, align, bold in sheet["Marks"]:
            x, y = x + ox, y + oy
            if what == "scroll":
                keep, clip = self.image.copy(), (x, y, w, h, size)
                continue
            if what == "end":
                x, y, w, h, high = clip
                b = self.box(x, y, w, h)
                part = self.image.crop((b[0], b[1], b[2] + 1, b[3] + 1))
                self.image.paste(keep)
                self.image.paste(part, (b[0], b[1]))
                if high > h:
                    self.d.rectangle(self.box(x + w - 8, y + 6, 3, h - 12), fill=rgb("Rail"))
                    self.d.rectangle(self.box(x + w - 9, y + 6, 5, (h - 12) * h / high), fill=rgb("Gold"))
                clip = None
                continue
            if clip and (y > clip[1] + clip[3] or y + h < clip[1]):
                continue
            if what == "fill":
                self.d.rectangle(self.box(x, y, w, h), fill=rgb(colour))
            elif what == "edge":
                self.d.rectangle(self.box(x, y, w, h), outline=rgb(colour), width=max(1, round(size * self.s)))
            elif what == "text":
                self.write(x, y, text, size, rgb(colour), w, align, bold)
            elif what == "tell":
                self.tell(x, y, w, text, size, rgb(colour))
            elif what == "picture":
                self.picture(x, y, w, h, text)
            elif what == "choice":
                self.d.rectangle(self.box(x, y, w, h), fill=rgb("Field"), outline=rgb("FieldEdge"))
                self.write(x + 12, y + (h - size * 1.3) / 2, text, size, rgb("Ink"), w - 44)
                self.write(x + w - 22, y + (h - size * 1.3) / 2, "v", 17, rgb("Sub"), 20)
            elif what == "mixer":
                self.d.rectangle(self.box(x, y, w, h), fill=text, outline=rgb("Edge"))
                self.d.rectangle(self.box(x + w + 8, y, 20, h), fill=(150, 60, 160), outline=rgb("Edge"))

    def picture(self, x, y, w, h, name):
        b = self.box(x, y, w, h)
        size = (b[2] - b[0] + 1, b[3] - b[1] + 1)
        if name not in self.list["names"]:
            cx, cy, r = (b[0] + b[2]) / 2, (b[1] + b[3]) / 2, size[1] / 4
            self.d.polygon([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill=(130, 130, 150))
            return
        n, wide, high = self.list["names"].index(name), self.list["width"], self.list["height"]
        cx, cy = n % self.list["columns"] * wide, n // self.list["columns"] * high
        self.image.paste(self.stills.crop((cx, cy, cx + wide, cy + high)).resize(size, Image.LANCZOS), (b[0], b[1]))


def main():
    folder = pathlib.Path(sys.argv[1])
    sheets = json.loads((folder / "layout.json").read_text())
    titles = {"en": "Effects", "fr": "Effets", "de": "Effekte"}
    page = sheets["en"]
    w, h = page["Width"] + 2 * FRAME[0], page["Height"] + FRAME[1] + 24
    # on the whole screen, the panel on the right and the strip where it would stand
    pen = Pen((1920, 1080), 0.75)
    pen.d.rectangle(pen.box(640, 270, 640, 540), outline=(90, 110, 95))
    pen.write(960, 520, "the middle third of the screen", 22, (120, 140, 125), 600, "Center")
    pen.window(1920 - w - 6, (1080 - h) / 2, w, h, titles["en"], page)
    strip = sheets["en-strip"]
    pen.window(1920 - w - 40 - strip["Width"] - 44, 1080 - strip["Height"] - 60, strip["Width"] + 44, strip["Height"] + 40, "", strip)
    pen.image.save(folder / "screen.png")
    for language, title in titles.items():
        pen = Pen((2 * w + 30, h + 20), 1.0)
        pen.window(10, 10, w, h, title, sheets[language])
        pen.window(w + 20, 10, w, h, title, sheets[language + "-mix"])
        pen.image.save(folder / f"panel-{language}.png")
    print("screen.png", *(f"panel-{x}.png" for x in titles), "in", folder)


if __name__ == "__main__":
    main()
