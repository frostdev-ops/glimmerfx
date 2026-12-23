#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes the page with all effects into a folder: index.html, films/, data.json. Plain files: it works on any web server and from the disk.

  python3 -I gallery/build.py OUT [--films DIR]        DIR: the films folder; films/ in the repository without it

Everything the page says comes from mod/catalog, mod/sequences and the names in mod/kiln.mod.json. The films come from tools/film.py:
<effect>-black.mp4 and .jpg, films.json with what the camera saw, <effect>-white.mp4, from which the page learns how much of the background comes
through, and <effect>~own-black.mp4 with tint=#272727: what keeps its colour under a tint. What burns has the colours of fire in these films. A tint that
is not warm wakes other layers, so there is a second pair with tint=white: <effect>~pale-black.mp4 and .jpg, <effect>~pale-white.mp4.
All of them may be missing: then the page shows less, and this says what."""
import argparse
import base64
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
FILMS = ROOT / "films"
FIRST = "ground-sigil"                       # shown when nobody has chosen yet


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def contract_class(mod):
    """The class under Kiln.Contracts that Kiln makes from a mod's id (KilnLibraryKeys.OwnerName)."""
    name = "".join(c if c.isascii() and c.isalnum() else f"_{ord(c):02X}" for c in mod)
    return ("_" if mod[0].isdigit() else mod[0].upper()) + name[0 if mod[0].isdigit() else 1:]


def library():
    m = read(ROOT / "mod/kiln.mod.json")
    kiln = re.sub(r"^[^0-9]*", "", m["dependencies"]["kiln"])
    return dict(id=m["id"], name=m["name"], space=contract_class(m["id"]), version=m["version"], kiln=kiln, range=m["version"].rsplit(".", 1)[0])


def tints():
    """The library's named colours, read from the list C# has, so there is only one."""
    path = ROOT / "mod/src/FxTint.cs"
    if not path.exists():
        print("mod/src/FxTint.cs is not there: the page has no named colours, and every effect is white")
    source = path.read_text(encoding="utf-8") if path.exists() else ""
    return {name: "#" + rgb.lower() for name, rgb in re.findall(r'Add\("([\w-]+)", 0x([0-9a-fA-F]{6})\)', source)}


def small(path):
    """A film as five tiny pictures a second, 32 x 32 points of three bytes: enough to see what is in it."""
    return subprocess.run(["ffmpeg", "-v", "error", "-threads", "1", "-i", path, "-vf", "fps=5,scale=32:32:flags=area", "-pix_fmt", "rgb24", "-f", "rawvideo", "-"],
                          check=True, capture_output=True).stdout


DARK = 0.0203         # the "own" films wear #272727: this much light, in linear terms. The shaders undo no tint darker than 0.02, so black would leave nothing


def kept(own, light):
    """What is left of a point under the dark tint, without the trace of what does take the tint. 0 to 255."""
    return 255 * max(0, ((own / 255) ** 2.2 - DARK * (light / 255) ** 2.2) / (1 - DARK) - .0005) ** (1 / 2.2)


def seen_in(black, white, own):
    """What the page has to know beside the light: "T" when the effect hides some of the background, "A" when a part of it keeps its own colour under
    a tint. Whether the light runs over the picture's edge. And from when to when there is something to see, in seconds."""
    light, needs = small(black), ""
    if white:
        covered = sum(1 for i, (c, w) in enumerate(zip(light, small(white))) if i % 3 == 1 and c < 200 and (w - c) * 100 < (255 - c) * 86)
        needs += "T" if covered >= 4 else ""
    if own:
        needs += "A" if sum(x for x in map(kept, small(own), light) if x > 14) * 20 > sum(light) else ""
    edge = [light[i] for i in range(0, len(light), 3) if (i // 3) % 32 in (0, 31) or (i // 96) % 32 in (0, 31)]
    shown = [sum(x for x in light[i:i + 3072] if x > 14) for i in range(0, len(light), 3072)]
    lit = [i for i, x in enumerate(shown) if x * 14 > max(shown)] or [0]
    return needs, sum(1 for x in edge if x > 46) * 100 > len(edge), [round(max(0, lit[0] - .5) / 5, 2), round((lit[-1] + 1) / 5, 2)]


def fits(film, light, cameras):
    """Whether two films can lie on each other: taken from the same place, and equally long. A loop may have been cut elsewhere."""
    a, b = cameras.get(film.stem), cameras.get(light.stem)
    if a and b and any(abs(x - y) > .02 for k in ("eye", "target") for x, y in zip(a[k], b[k])):
        return False
    frames = [subprocess.run(["ffmpeg", "-v", "error", "-i", p, "-map", "0:v", "-c", "copy", "-f", "framecrc", "-"], check=True, capture_output=True).stdout.count(b"\n0,") for p in (film, light)]
    return frames[0] == frames[1]


def packed(light, black, white, own, needs, out):
    """One film with up to three squares side by side: the light, then what "needs" says. T: how much of the background comes through (255: all of it).
    A: the light that keeps its own colour, filmed with a dark tint, without the trace of the rest (as in kept).

    The white film is light + through * (1 - light), so through is (white - light) / (1 - light). Where the light itself is near white nobody can tell:
    all of it."""
    files, graph, squares = [light], "[0]format=yuv420p[c];", "[c]"
    if "T" in needs:
        files += [black, white]
        graph += "[1]format=gray[l];[2]format=gray[w];[w][l]blend=all_expr='if(gt(B,235),255,clip((A-B)*255/(255-B),0,255))':shortest=1,format=yuv420p[t];"
        squares += "[t]"
    if "A" in needs:
        graph += (f"[{len(files)}]format=gbrp[o];[{len(files) + 1}]format=gbrp[b];[o][b]blend=all_expr='255*pow(max(0,(pow(A/255,2.2)-{DARK}*pow(B/255,2.2))"
                  f"/{1 - DARK}-0.0005),1/2.2)':shortest=1,format=yuv420p[a];")
        files += [own, black]
        squares += "[a]"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-filter_complex_threads", "1", *(x for f in files for x in ("-threads", "1", "-i", f)),
                    "-filter_complex", f"{graph}{squares}hstack=inputs={1 + len(needs)}:shortest=1", "-c:v", "libx264", "-threads", "1", "-crf", "24", "-preset", "slow",
                    "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", out], check=True)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("out", type=Path)
    a.add_argument("--films", type=Path, default=FILMS)
    o = a.parse_args()
    lib, seen = library(), read(o.films / "films.json") if (o.films / "films.json").exists() else {}
    (o.out / "films").mkdir(parents=True, exist_ok=True)

    cameras = read(o.films / "cameras.json") if (o.films / "cameras.json").exists() else {}
    missing, over, apart, colourful, weight = [], [], [], [], 0
    known = o.out / "films" / ".seen.json"                  # what the films had in them last time, so that only new ones are looked at
    looked = read(known) if known.exists() else {}

    def entry(path):
        """What the page knows about an effect or a sequence: its file, and its films, which this puts in their place."""
        nonlocal weight
        e = {"name": path.stem, **{k: v for k, v in read(path).items() if k not in ("$schema", "measured")}}
        film = {k: v for k, v in seen.get(path.stem, {}).items() if k in ("metres", "ground", "horizon", "seconds")}
        black, white, own, pale, pale_white = (o.films / f"{path.stem}{rest}.mp4" for rest in ("-black", "-white", "~own-black", "~pale-black", "~pale-white"))
        burns = bool(e.get("fire"))
        under = pale if burns else black                        # the film that a tint is laid on, and what keeps its colour there
        date = max((f.stat().st_mtime for f in (black, white, own, pale, pale_white) if f.exists()), default=0)
        if black.exists():
            if len(looked.get(path.stem, [])) != 6 or looked[path.stem][0] != date:
                pairs = {white: black, own: under, pale_white: pale}
                good = {f: f.exists() and on.exists() and fits(f, on, cameras) for f, on in pairs.items()}
                seen_here = seen_in(black, white if good[white] else None, own if good[own] and not burns else None)
                cold = seen_in(pale, pale_white if good[pale_white] else None, own if good[own] else None)[0] if burns and pale.exists() else ""
                looked[path.stem] = [date, *seen_here, [f.stem for f, on in pairs.items() if f.exists() and on.exists() and not good[f]], cold]
            _, needs, cut, film["lit"], strays, cold = looked[path.stem]
            needs = needs if path.parent.name == "catalog" else ""         # the large picture plays a sequence from its parts
            over.extend([path.stem] if cut else [])
            apart.extend(strays)
            colourful.extend([path.stem] if burns and not pale.exists() else [])
        kinds = [("film", black), ("still", black.with_suffix(".jpg"))] + ([("pale", pale), ("paleStill", pale.with_suffix(".jpg"))] if burns else [])
        for kind, source in kinds:
            target = o.out / "films" / (path.stem + ("-pale" if "pale" in kind else "") + source.suffix)
            if not source.exists():
                if kind == "film":
                    missing.append(path.stem)
                continue
            wants = needs if kind == "film" else cold if kind == "pale" else ""
            if not target.exists() or target.stat().st_mtime < max(source.stat().st_mtime, date):
                packed(source, *((pale, pale_white) if kind == "pale" else (black, white)), own, wants, target) if wants else shutil.copyfile(source, target)
            film[kind] = target.name
            if wants:
                film["pack" if kind == "film" else "palePack"] = wants
            weight += target.stat().st_size
        return {**e, "film": film} if film else e

    effects = [entry(p) for p in sorted((ROOT / "mod/catalog").glob("*.json"))]
    sequences = [entry(p) for p in sorted((ROOT / "mod/sequences").glob("*.json"))]
    known.write_text(json.dumps(looked))
    data = dict(lib=lib, films="films/", first=FIRST, tints=tints(), effects=effects, sequences=sequences)
    (o.out / "data.json").write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")

    src = {p.name: p.read_text(encoding="utf-8") for p in (HERE / "src").iterdir()}
    css = re.sub(r"\{\{font:([\w-]+)\}\}", lambda m: "data:font/woff2;base64," + base64.b64encode((HERE / "fonts" / f"{m[1]}.woff2").read_bytes()).decode(), src["page.css"])
    parts = dict(css=css, icons=src["icons.svg"], js="(() => {\n" + "\n".join(src[n] for n in ("text.js", "stage.js", "page.js")) + "\n})();",
                 data=json.dumps(data, separators=(",", ":"), ensure_ascii=False).replace("<", "\\u003c"), count=str(len(effects)), **lib)
    page = re.sub(r"\{\{(\w+)\}\}", lambda m: parts[m[1]], src["page.html"])
    (o.out / "index.html").write_text(page, encoding="utf-8")
    shutil.copyfile(HERE / "fonts/AlegreyaSans-OFL.txt", o.out / "font-licence-alegreya-sans.txt")
    shutil.copyfile(HERE / "fonts/Inconsolata-OFL.txt", o.out / "font-licence-inconsolata.txt")
    print(f"{o.out / 'index.html'}: {len(page.encode()) / 1024:.0f} KB, {len(effects)} effects, {len(sequences)} sequences, {weight / 1048576:.1f} MB of films and stills")
    if missing:
        print(f"no film for {len(missing)}: {', '.join(missing[:12])}{' ...' if len(missing) > 12 else ''}")
    if colourful:
        print(f"no pale film for {len(colourful)}, so the page only takes the colours out of the other one: {', '.join(colourful)}")
    if over:
        print(f"the light runs over the edge of {len(over)}: {', '.join(over)}")
    if apart:
        print(f"left out, because the camera or the length is not that of the film without a tint: {len(apart)}: {', '.join(apart)}")


if __name__ == "__main__":
    sys.exit(main())
