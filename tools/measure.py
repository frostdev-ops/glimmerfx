#!/usr/bin/env python3
"""What a film tells about an effect: flashes, size, length, brightness, the best still, and the cost of its sprites.

  python3 -I tools/measure.py FILMS... --out DIR [--catalog mod/catalog [--write]] [--jobs N]

While a game runs on this machine it uses two workers at most, at low priority, whatever --jobs says.

FILMS are films, folders of films, or folders of numbered frames (--fps says how fast). Film names as tools/FILMS.md gives them:
<effect>[~<adjustment>]-<view>[-night|-black].mp4. Any other name is measured as one effect of its own.
--out gets measured.json and REPORT.md. --write puts flash, metres, seconds, fade, best and "measured" into
mod/catalog/<effect>.json. To measure on another machine, or in a copy of the checkout, measure there and then write the
entries here from its result, which takes no time:

  python3 -I tools/measure.py --from DIR/measured.json --catalog mod/catalog --write

Geometry. How a film was taken is read from the first of these that says it:
- <film>.json beside it, or the entry of the film's name (without .mp4) in cameras.json in its folder: the previewer's score
  ({"views": ..., "plays": ...}) or {"eye": [x, y, z], "target": [x, y, z], "fov": vertical degrees, "at": [x, y, z],
  "start": s, "stop": s, "loop": bool, "sprites": n, "layers": n};
- for a -black film without adjustment, films.json as tools/film.py writes it: {"<effect>": {"metres": the picture's width at
  the effect, "loop": bool}}.
Without it the flash rule takes the picture as the player sees it and no size in metres is given.

Flashes (WCAG 2.2, success criterion 2.3.1, "general flash and red flash thresholds"):
- A general flash is a rise and a fall (or a fall and a rise) of relative luminance by 0.1 or more, the darker side below 0.8.
  A red flash is the same with a saturated red (R/(R+G+B) >= 0.8) on one side and a step of more than 0.2 in the CIE 1976
  u'v' diagram.
- Too much is more than three in one second on more than a quarter of any 10 degree field of the eye. WCAG's estimate of a
  10 degree field is a third of the picture's width by a third of its height (341x256 of 1024x768).
- The viewer stands 5 m from the effect and the game's picture is 60 degrees wide. A film taken from elsewhere is scaled to that.
- Flashes that end within 0.1 s of each other count as happening together, so that a ring that runs out is not a wall of light.
The verdict counts pixel by pixel, the careful way. "patch" is a second number: the flashes a second of the average brightness of
a quarter of a 10 degree field. Where the verdict says OVER and "patch" is 3 or less, the area churns (flames, things passing
again and again) and does not blink as one.
Verdict per effect: "calm" (no whole flash on a large area), "one flash" (at most one and a half a second: fine alone, not
repeated faster than three times a second), "flashes" (more). "over" says that it breaks the limit of three.

Size is what differs from the empty background by a colour distance (CIE76) of 8 or more, about four times the smallest step
an eye notices, without single stray pixels and the outermost half percent. Brightness is that colour distance for the strongest
tenth of the effect's pixels, by day and by night: 0 is unseen, about 100 is white on black. Glare is the part of the viewer's
picture that turns nearly white at night.
"""
import argparse
import json
import math
import os
import re
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

for _name in ("OPENBLAS_NUM_THREADS", "OMP_NUM_THREADS", "MKL_NUM_THREADS"):    # one core a worker: the workers are the parallelism
    os.environ.setdefault(_name, "1")

import numpy as np  # noqa: E402

VIEWER_M = 5.0              # the viewer's distance from the effect
VIEWER_FOV = 60.0           # how wide the game's picture is, degrees
FIELD = 1 / 3               # a 10 degree field: this much of the viewer's picture, in width and in height
AREA = 0.25                 # the part of that field that may flash
STEP, DARK = 0.1, 0.8       # WCAG: a step of relative luminance, and what the darker side must be below
RED_SHARE, RED_STEP = 0.8, 0.2
TOGETHER = 0.1              # seconds within which flashes count as concurrent
TOO_MANY = 7                # changes in one second: more than three flashes
SEEN = 8.0                  # colour distance from the background that counts as seen
WHITE = 90.0                # CIE lightness that counts as glare
ANALYSE = 320               # width in pixels the flashes and sizes are measured at
NAME = re.compile(r"^(?P<effect>[a-z0-9]+(?:-[a-z0-9]+)*?)(?:~(?P<adjust>.+?))?(?:-(?P<view>near|far|side|above|caster))?(?:-(?P<sky>night|black|day))?$")
VERDICTS = ("calm", "one flash", "flashes")

LINEAR = np.where(np.arange(256) / 255 <= 0.04045, np.arange(256) / 255 / 12.92, ((np.arange(256) / 255 + 0.055) / 1.055) ** 2.4).astype(np.float32)
XYZ = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]], np.float32)
WHITE_XYZ = XYZ.sum(1)


# ---------------------------------------------------------------- reading

def probe(path):
    r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,r_frame_rate", "-of", "json", str(path)],
                       capture_output=True, text=True, check=True)
    s = json.loads(r.stdout)["streams"][0]
    top, _, under = s["r_frame_rate"].partition("/")
    return s["width"], s["height"], float(top) / float(under or 1)


def frames_of(path, width=None, fps=30.0):
    """(frames as n x h x w x 3 bytes, frames a second) of a film or of a folder of numbered pictures."""
    path = Path(path)
    if path.is_dir():
        from PIL import Image
        files = sorted(p for p in path.iterdir() if p.suffix.lower() in (".png", ".jpg"))
        first = Image.open(files[0])
        w = min(width or first.width, first.width)
        h = max(round(first.height * w / first.width), 2)
        return np.stack([np.asarray(Image.open(p).convert("RGB").resize((w, h), Image.BOX)) for p in files]), fps
    sw, sh, rate = probe(path)
    w = min(width or sw, sw)
    h = max(round(sh * w / sw), 2)
    raw = subprocess.run(["ffmpeg", "-v", "error", "-filter_threads", "1", "-threads", "1", "-i", str(path), "-vf", f"scale={w}:{h}:flags=area", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         capture_output=True, check=True).stdout
    n = len(raw) // (w * h * 3)
    return np.frombuffer(raw, np.uint8)[:n * w * h * 3].reshape(n, h, w, 3), rate


def constant(name, fallback):
    """A timing of the film tool (tools/film_job.py beside this file)."""
    try:
        found = re.search(rf"^{name}\s*=\s*([0-9.]+)", (Path(__file__).parent / "film_job.py").read_text(), re.M)
    except OSError:
        found = None
    return float(found[1]) if found else fallback


def geometry(film):
    """How a film was taken (see the top of this file); None if nothing says so."""
    film = Path(str(film).rstrip("/"))
    name = film.name if film.is_dir() else film.stem
    effect, adjust, view, sky = film_name(film)
    side = film.parent / f"{name}.json"
    j = json.loads(side.read_text()) if side.exists() else None
    for listed, key in (("cameras.json", name), ("films.json", effect if sky == "black" and not adjust else None)):
        if j is None and key and (film.parent / listed).exists():
            j = json.loads((film.parent / listed).read_text()).get(key)
            if j and listed == "films.json":
                j = dict(across=j["metres"], loop=j.get("loop"))
    if j and "views" in j:    # a previewer score
        v = j["views"].get(view) or j["views"].get(sky) or next(iter(j["views"].values()))
        plays = [p for p in j.get("plays", []) if p.get("view") in (None, view, sky)]
        first = plays[0] if plays else {}
        j = dict(j, eye=v["eye"], target=v.get("target"), turn=v.get("turn"), fov=v.get("fov", 60), at=first.get("pos"), start=first.get("at", 0), stop=first.get("stop"))
    return j


def across(geo, width, height):
    """How many metres the picture is wide where the effect is; None if unknown."""
    if geo and geo.get("across"):
        return float(geo["across"])
    if geo and geo.get("eye") and geo.get("at") is not None:
        return 2 * distance(geo) * math.tan(math.radians(geo.get("fov", 60)) / 2) * width / height
    return None


def enlargement(geo, width, height):
    """How much larger the viewer at 5 m sees things than the film shows them."""
    wide = across(geo, width, height)
    return wide / (2 * VIEWER_M * math.tan(math.radians(VIEWER_FOV) / 2)) if wide else 1.0


def distance(geo):
    """How far the effect is from the film's camera, along its view."""
    eye, at = np.array(geo["eye"], float), np.array(geo["at"], float)
    if geo.get("target") is not None:
        ahead = np.array(geo["target"], float) - eye
    elif geo.get("turn") is not None:
        x, y, z, w = geo["turn"]
        ahead = np.array([2 * (x * z + w * y), 2 * (y * z - w * x), 1 - 2 * (x * x + y * y)])
    else:
        ahead = at - eye
    return max(float(np.dot(at - eye, ahead) / np.linalg.norm(ahead)), 0.1)


# ---------------------------------------------------------------- flashes

def general_changes(light):
    """Where relative luminance (n x h x w) has made a step of 0.1 against its last direction: True at the frame it is made."""
    lo, hi, way = light[0].copy(), light[0].copy(), np.zeros(light.shape[1:], np.int8)
    out = np.zeros(light.shape, bool)
    for i in range(1, len(light)):
        v = light[i]
        up = (way != 1) & (v - lo >= STEP) & (lo < DARK)
        down = (way != -1) & (hi - v >= STEP) & (v < DARK)
        new = up | down
        out[i] = new
        way[up], way[down] = 1, -1
        lo = np.where(new, v, np.minimum(lo, v))
        hi = np.where(new, v, np.maximum(hi, v))
    return out


def saturated_red(f):
    return (f[..., 0] >= 0.03) & (f[..., 0] >= RED_SHARE * f.sum(-1))


def red_changes(rgb):
    """Where the colour (linear, n x h x w x 3) has made a WCAG red transition."""
    out = np.zeros(rgb.shape[:3], bool)
    ever = saturated_red(rgb).any(0)    # only a pixel that is red at some time can have one
    if not ever.any():
        return out
    rgb = rgb[:, ever]
    def state(f):
        x, y, z = (f @ XYZ[i] for i in range(3))
        under = x + 15 * y + 3 * z
        dark = y < 0.004    # black has no colour of its own: take it as white's
        safe = np.where(under > 0, under, 1)
        u, v = np.where(dark, 0.1978, 4 * x / safe), np.where(dark, 0.4683, 9 * y / safe)
        return u, v, saturated_red(f)
    u0, v0, red0 = state(rgb[0])
    for i in range(1, len(rgb)):
        u, v, red = state(rgb[i])
        new = (red | red0) & (np.hypot(u - u0, v - v0) > RED_STEP)
        out[i, ever] = new
        u0, v0, red0 = np.where(new, u, u0), np.where(new, v, v0), np.where(new, red, red0)
    return out


def field_part(mask, wide, high, above=0.0):
    """Per frame, the largest part of any 10 degree field (wide x high pixels, possibly larger than the picture) that `mask` covers.
    Frames whose whole picture holds no more than `above` of a field are not looked into: their value is only an upper bound."""
    n, h, w = mask.shape
    bw, bh = min(max(int(round(wide)), 1), w), min(max(int(round(high)), 1), h)
    nominal = max(wide * high, 1.0)
    out = np.minimum(mask.sum((1, 2)) / nominal, 1.0)
    if bw == w and bh == h:
        return out
    busy = np.nonzero(out > above)[0]
    step_y, step_x = max(bh // 8, 1), max(bw // 8, 1)
    ys = np.unique(np.r_[np.arange(0, h - bh + 1, step_y), h - bh])
    xs = np.unique(np.r_[np.arange(0, w - bw + 1, step_x), w - bw])
    for at in range(0, len(busy), 32):
        some = busy[at:at + 32]
        s = np.zeros((len(some), h + 1, w + 1), np.int32)
        s[:, 1:, 1:] = mask[some].cumsum(1, np.int32).cumsum(2, np.int32)
        a, b = s[:, ys + bh], s[:, ys]
        box = a[:, :, xs + bw] - a[:, :, xs] - b[:, :, xs + bw] + b[:, :, xs]
        out[some] = np.minimum(box.max((1, 2)) / nominal, 1.0)
    return out


def rate(changes, fps, wide, high):
    """What a set of changes amounts to under the area rule."""
    if not changes.any():
        return dict(perSecond=0.0, field=0.0, picture=0.0, over=False, when=None)
    second = max(int(round(fps)), 1)
    soon = max(int(round(TOGETHER * fps)), 1)
    total = changes.cumsum(0, np.int16)
    counted, lately = total.copy(), total.copy()
    counted[second:] -= total[:-second]
    lately[soon:] -= total[:-soon]
    recent = lately > 0
    level, when = 0, 0
    top = int(counted.max())
    while level < top:      # the area only shrinks as the number grows: look for the highest that is still large
        middle = (level + top + 1) // 2
        part = field_part((counted >= middle) & recent, wide, high, AREA)
        if part.max() > AREA:
            level, when = middle, int(part.argmax())
        else:
            top = middle - 1
    flash = (counted >= 2) & recent
    field = field_part(flash, wide, high)
    return dict(perSecond=level / 2, field=round(float(field.max()), 3), picture=round(float(flash.mean((1, 2)).max()), 4),
                over=bool(level >= TOO_MANY), when=round(when / fps, 2) if level else None)


def box_of(rgb, black=False):
    """The rows and columns in which anything happens: elsewhere nothing flashes and nothing is seen."""
    spread = rgb.max(0) if black else rgb.max(0) - rgb.min(0)
    change = spread.max(-1) > 0.0015
    if not change.any():
        return slice(0, 1), slice(0, 1)
    rows, cols = np.nonzero(change.any(1))[0], np.nonzero(change.any(0))[0]
    return slice(int(rows[0]), int(rows[-1]) + 1), slice(int(cols[0]), int(cols[-1]) + 1)


def patch_rate(light, fps, wide, high):
    """Flashes a second of the average luminance (n x h x w) of any patch a quarter as large as a 10 degree field."""
    n, h, w = light.shape
    bw, bh = min(max(int(round(wide / 2)), 1), w), min(max(int(round(high / 2)), 1), h)
    s = np.zeros((n, h + 1, w + 1))
    s[:, 1:, 1:] = light.cumsum(1, np.float64).cumsum(2)
    ys = np.unique(np.r_[np.arange(0, h - bh + 1, max(bh // 4, 1)), h - bh])
    xs = np.unique(np.r_[np.arange(0, w - bw + 1, max(bw // 4, 1)), w - bw])
    a, b = s[:, ys + bh], s[:, ys]
    box = (a[:, :, xs + bw] - a[:, :, xs] - b[:, :, xs + bw] + b[:, :, xs]) / max(wide * high / 4, bw * bh)
    total = general_changes(box.astype(np.float32)).cumsum(0, np.int16)
    second = max(int(round(fps)), 1)
    counted = total.copy()
    counted[second:] -= total[:-second]
    return float(counted.max()) / 2


def flashes(rgb, fps, enlarged=1.0, width=None):
    """The flash numbers of linear frames (n x h x w x 3): the worse of general and red flashes. `width` is the whole picture's, when
    the frames are a part of it. A "share of the picture" is of these frames' pixels."""
    w = width or rgb.shape[2]
    wide, high = w * FIELD / enlarged, w * 9 / 16 * FIELD / enlarged
    light = rgb @ XYZ[1]
    plain = rate(general_changes(light), fps, wide, high)
    red = rate(red_changes(rgb), fps, wide, high)
    worst = dict(red if red["perSecond"] > plain["perSecond"] else plain)
    worst["field"], worst["picture"] = max(plain["field"], red["field"]), max(plain["picture"], red["picture"])
    worst["over"] = plain["over"] or red["over"]
    worst["red"] = red["perSecond"]
    worst["patch"] = patch_rate(light, fps, wide, high)
    return worst


def verdict(one):
    return "calm" if one["perSecond"] < 1 else "one flash" if one["perSecond"] < 2 else "flashes"


def worse(a, b):
    if a is None:
        return b
    top = dict(a if (a["over"], a["perSecond"], a["field"]) >= (b["over"], b["perSecond"], b["field"]) else b)
    for key in ("field", "picture", "red", "patch"):
        top[key] = max(a[key], b[key])
    top["over"] = a["over"] or b["over"]
    return top


def stream(rgb, fps, times=3.0, lasting=2.0):
    """The film played `times` a second for `lasting` seconds: each copy adds what it changes on the empty background (frame 0)."""
    back = rgb[0]
    gap = max(int(round(fps / times)), 1)
    copies = int(math.ceil(lasting * times))
    n = len(rgb)
    out = np.repeat(back[None], n + gap * (copies - 1), 0)
    change = rgb - back
    for c in range(copies):
        out[c * gap:c * gap + n] += change
    return np.clip(out, 0, 1, out)


# ---------------------------------------------------------------- what is seen

def lab(rgb):
    """CIE L*a*b* of linear RGB."""
    t = (rgb @ XYZ.T) / WHITE_XYZ
    f = np.where(t > 0.008856, np.cbrt(np.maximum(t, 0)), 7.787 * t + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def with_neighbour(mask):
    """Without stray pixels: one stays when two of the four beside it are lit too."""
    near = np.zeros(mask.shape, np.uint8)
    near[..., 1:, :] += mask[..., :-1, :]
    near[..., :-1, :] += mask[..., 1:, :]
    near[..., :, 1:] += mask[..., :, :-1]
    near[..., :, :-1] += mask[..., :, 1:]
    return mask & (near >= 2)


def extent(mask, trim=0.005):
    """Width and height in pixels of what is seen in one frame, without the outermost half percent."""
    out = []
    for axis in (0, 1):     # columns, then rows
        count = mask.sum(axis)
        run = count.cumsum()
        total = run[-1]
        lo = int(np.searchsorted(run, total * trim, "right"))
        hi = int(np.searchsorted(run, total * (1 - trim), "left"))
        out.append(hi - lo + 1)
    return out


def seen(rgb, fps, black=False, geo=None, enlarged=1.0):
    """Size, length, brightness, glare and best moment from linear frames. The background is black, or the first frame."""
    n, full_h, full_w = rgb.shape[:3]
    ys, xs = box_of(rgb, black)
    top, left = ys.start, xs.start
    rgb = rgb[:, ys, xs]
    h, w = rgb.shape[1:3]
    back = np.zeros((h, w, 3), np.float32) if black else rgb[0]
    may = np.zeros((n, h, w), bool)     # where the colour distance is worth working out
    for i in range(n):
        may[i] = np.abs(rgb[i] - back).max(-1) > 0.0015
    there = lab(rgb[may])
    ground = lab(back)
    away, bright = np.zeros((n, h, w), np.float32), np.zeros((n, h, w), np.float32)
    away[may] = np.sqrt(((there - np.broadcast_to(ground, (n, h, w, 3))[may]) ** 2).sum(-1))
    bright[may] = there[..., 0]
    mask = with_neighbour(away >= SEEN)
    count = mask.sum((1, 2))
    enough = max(int(0.0005 * full_w * full_h), 6)     # fewer pixels are the film's own noise
    lit = np.nonzero(count >= enough)[0]
    out = dict(frames=n, fps=fps, seconds=0.0, first=None, last=None, wide=None, high=None, clipped=False, brightness=0.0, glare=0.0, best=None, endless=False, fade=None,
               still=None)
    if not len(lit):
        return out
    first, last = int(lit[0]), int(lit[-1])
    start = float(geo.get("start") or 0) if geo else 0.0
    stop = geo.get("stop") if geo else None
    out.update(first=round(first / fps, 2), last=round(last / fps, 2), seconds=round((last - first + 1) / fps, 2))
    out["endless"] = bool(geo and geo.get("loop")) or (stop is None and last >= n - 1)
    if last >= n - 1:       # does the end of the film only stand still? then something was left on
        bh, bw = -(-h // 8) * 8, -(-w // 8) * 8     # in blocks of 8x8, so that a new key frame's noise is no movement
        blocks = lambda i: np.pad(rgb[i], ((0, bh - h), (0, bw - w), (0, 0)), "edge").reshape(bh // 8, 8, bw // 8, 8, 3).mean((1, 3))
        end, moved = blocks(-1), n - 1
        while moved > 0 and np.abs(blocks(moved - 1) - end).max() <= 0.02:
            moved -= 1
        if n - moved >= fps:
            out["still"] = round(moved / fps, 2)
    if stop is not None:
        out["fade"] = round(max((last + 1) / fps - stop, 0), 2)
    boxes = [extent(mask[i]) for i in lit]
    wide, high = max(b[0] for b in boxes), max(b[1] for b in boxes)
    edge = np.zeros((full_h, full_w), bool)
    edge[:2], edge[-2:], edge[:, :2], edge[:, -2:] = True, True, True, True
    edge = edge[ys, xs]
    out["clipped"] = bool((mask[lit] & edge).sum((1, 2)).max() > 4)
    metres = across(geo, full_w, full_h)
    if metres:
        out["wide"] = round(wide / full_w * metres, 2)
        out["high"] = round(high / full_w * metres, 2)
    strong = []
    for i in lit:
        values = away[i][mask[i]]
        k = max(len(values) // 10, 1)
        strong.append(float(np.partition(values, -k)[-k:].mean()))
    out["brightness"] = round(float(np.percentile(strong, 90)), 1)
    white = ((bright >= WHITE) & mask).sum((1, 2)).max() / (full_w * full_h)
    out["glare"] = round(float(min(white * enlarged ** 2 * (full_h / full_w) / (9 / 16), 1.0)), 4)
    worth = (np.minimum(away, 40) * mask).sum((1, 2))
    out["best"] = round(max(int(worth.argmax()) / fps - start, 0), 2)
    return out


# ---------------------------------------------------------------- cost, for the tool that films

def layers(records, eye, turn, point, near=0.1):
    """How many sprites lie over the pixel where `point` is seen. `records` are the previewer's (n x 176 bytes), `eye` and `turn` the
    camera's position and quaternion. Called once a frame by the film tool; the largest of all frames is the effect's overdraw."""
    if not len(records):
        return 0
    words = np.ascontiguousarray(records).view(np.float32).reshape(len(records), 44)
    mesh = words.view(np.uint32)[:, 5]
    corners = np.array([[-.5, .5, 0], [-.5, -.5, 0], [.5, -.5, 0], [.5, .5, 0]], np.float32)
    local = np.repeat(corners[None], len(words), 0)
    local[mesh == 2] = local[mesh == 2][..., [0, 2, 1]]     # quad-xz lies flat
    local *= words[:, None, 19:22]
    q, qw = words[:, None, 15:18], words[:, None, 18:19]
    world = local + 2 * np.cross(q, np.cross(q, local) + qw * local) + words[:, None, 11:14]     # relative to the eye
    x, y, z, w = turn
    axes = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y + w * z), 2 * (x * z - w * y)],
                     [2 * (x * y - w * z), 1 - 2 * (x * x + z * z), 2 * (y * z + w * x)],
                     [2 * (x * z + w * y), 2 * (y * z - w * x), 1 - 2 * (x * x + y * y)]], np.float32)
    v = world @ axes.T
    p = (np.array(point, np.float32) - np.array(eye, np.float32)) @ axes.T
    if p[2] <= near:
        return 0
    front = (v[..., 2] > near).all(1)
    flat = v[..., :2] / np.where(v[..., 2:] > near, v[..., 2:], 1)
    a = flat - p[:2] / p[2]
    b = np.roll(a, -1, 1)
    turns = a[..., 0] * b[..., 1] - a[..., 1] * b[..., 0]
    return int((front & ((turns > 0).all(1) | (turns < 0).all(1))).sum())


# ---------------------------------------------------------------- one film, then all of them

def film_name(path):
    stem = Path(str(path).rstrip("/")).name if Path(path).is_dir() else Path(path).stem
    m = NAME.match(stem)
    if not m:
        return stem, "", "", ""
    return m["effect"], m["adjust"] or "", m["view"] or "", m["sky"] or "day"


def measure_film(job):
    path, fps = job
    effect, adjust, view, sky = film_name(path)
    out = dict(film=str(path), effect=effect, adjust=adjust, view=view, sky=sky)
    try:
        geo = geometry(path)
        w, h = (None, None)
        if not Path(path).is_dir():
            w, h, _ = probe(path)
        width = ANALYSE
        if w and geo:   # a camera far off: finer, so that a 10 degree field still has its pixels
            width = max(ANALYSE, min(int(24 / FIELD * enlargement(geo, w, h)), 640, w))
        pictures, rate_ = frames_of(path, width, fps)
        rgb = LINEAR[pictures]
        n, h, w = rgb.shape[:3]
        k = enlargement(geo, w, h)
        out["placed"] = across(geo, w, h) is not None
        timing = dict(geo or {})
        if view or sky == "black":      # one of the film tool's: it says when a play begins
            timing.setdefault("start", 1 / 30 if sky == "black" else constant("START", 0.0))
        out["seen"] = seen(rgb, rate_, sky == "black", timing, k)
        if geo:
            out["sprites"], out["layers"] = geo.get("sprites"), geo.get("layers")
        ys, xs = box_of(rgb)
        moving, share = rgb[:, ys, xs], (ys.stop - ys.start) * (xs.stop - xs.start) / (w * h)

        def measured(pictures_):
            r = flashes(pictures_, rate_, k, w)
            r["picture"] = round(r["picture"] * share, 4)
            return r
        out["flash"] = measured(moving)
        if not adjust:
            out["fast"] = measured(moving[::2])          # twice as fast, made from the film
            if not out["seen"]["endless"]:
                out["stream"] = measured(stream(moving, rate_))
    except (subprocess.CalledProcessError, OSError, ValueError, KeyError, IndexError) as e:
        out["error"] = f"{type(e).__name__}: {e}"
    return out


def pick(films, skies, key):
    """The film to read a value from: first by sky, then the side and near views."""
    order = {"side": 0, "near": 1, "": 2, "far": 3, "caster": 4, "above": 5}
    found = [f for f in films if f["sky"] in skies and not f["adjust"] and f["seen"].get(key) not in (None, False)]
    return min(found, key=lambda f: (skies.index(f["sky"]), order.get(f["view"], 9))) if found else None


def moves(effect):
    """Whether the film tool flies it across its stage, so that its stop depends on the way it has."""
    try:
        stages = json.loads((Path(__file__).parent / "stages.json").read_text())
    except (OSError, ValueError):
        return effect.startswith("bolt-")
    family = stages.get("families", {}).get(effect.split("-")[0], {})
    return dict(family, **stages.get("effects", {}).get(effect, {})).get("layout") in ("flight", "roll")


def combine(films, entry=None):
    """What all films of one effect say. `entry` is its catalog entry, for what a film cannot tell (a line, runs until stopped)."""
    entry = entry or {}
    good = [f for f in films if "error" not in f]
    if not good:
        return dict(errors=[f["error"] for f in films])
    flash = {}
    for f in good:
        if not f["adjust"]:
            sky = "night" if f["sky"] == "night" else "day"
            flash[sky] = worse(flash.get(sky), f["flash"])
            for key, name in (("fast", "speed2"), ("stream", "thrice")):
                if key in f:
                    flash[name] = worse(flash.get(name), f[key])
        else:
            name = "speed2" if re.search(r"speed[-_=]?2\b", f["adjust"]) else f["adjust"]
            flash[name] = worse(flash.get(name), f["flash"])
    if entry.get("seconds") == 0:
        flash.pop("thrice", None)       # what runs until stopped is not played again and again
    alone = None
    for sky in ("day", "night"):
        if sky in flash:
            alone = worse(alone, flash[sky])
    out = {}
    loop = entry.get("seconds") == 0
    if alone:
        out["flash"] = dict(verdict=verdict(alone), over=alone["over"], **{k: {a: b for a, b in v.items() if a != "when"} for k, v in flash.items()})
    size = pick(good, ["black", "night", "day"], "wide")
    if size:
        s = size["seen"]
        out["metres"] = s["high"] if entry.get("line") else s["wide"]
        out["high"], out["clipped"] = s["high"], s["clipped"]
    lasting = [f for f in good if not f["adjust"] and f["seen"]["first"] is not None]
    if lasting:
        # an effect that should end, and a film that ends standing still: a light or a sprite that never goes out
        left = [f for f in lasting if not loop and f["seen"]["still"] is not None and f["sky"] != "black"]
        endless = loop or any(f["seen"]["endless"] for f in lasting if f not in left)
        length = lambda f: max(f["seen"]["still"] - f["seen"]["first"], 0) if f in left else f["seen"]["seconds"]
        out["seconds"] = 0 if endless else round(max(length(f) for f in lasting), 2)
        if left:
            out["left_on"] = True
        fades = [f["seen"]["fade"] for f in lasting if f["seen"]["fade"] is not None]
        if not fades and loop and not moves(good[0]["effect"]):
            # the film tool stops what stands still after LOOP_RUN seconds and films on until it is gone
            stop = constant("START", 0.1) + constant("LOOP_RUN", 3.0)
            fades = [round(max(f["seen"]["last"] + 1 / f["seen"]["fps"] - stop, 0), 2) for f in lasting
                     if f["view"] and f["sky"] != "black" and not f["seen"]["endless"] and f["seen"]["last"] > stop - 1]
        if fades:
            out["fade"] = max(fades)
    for sky in ("day", "night"):
        f = pick(good, [sky], "best")
        if f:
            out.setdefault("brightness", {})[sky] = f["seen"]["brightness"]
            if sky == "night":
                out["glare"] = f["seen"]["glare"]
    f = pick(good, ["day", "night", "black"], "best")
    if f:
        out["best"] = f["seen"]["best"]
    for key in ("sprites", "layers"):
        values = [f[key] for f in good if f.get(key) is not None and not f["adjust"]]
        if values:
            out[key] = max(values)
    out["films"] = len(good)
    out["placed"] = any(f["placed"] for f in good)
    if len(good) < len(films):
        out["errors"] = [f["error"] for f in films if "error" in f]
    return out


def find(paths):
    out = []
    for p in map(Path, paths):
        if p.is_dir():
            films = sorted(f for f in p.glob("*.mp4") if not f.stem.endswith("-white"))
            if films:
                out += films
            elif any(p.glob("*.png")):
                out.append(p)
            else:
                out += sorted(d for d in p.iterdir() if d.is_dir() and any(d.glob("*.png")))
        else:
            out.append(p)
    return out


# ---------------------------------------------------------------- the report and the catalog

def flash_rank(result):
    f = result.get("flash")
    if not f:
        return (-1, 0, 0, 0)
    every = [v for v in f.values() if isinstance(v, dict)]
    return (int(f["over"]), max(f.get(s, {}).get("perSecond", 0) for s in ("day", "night")), int(any(v["over"] for v in every)),
            max(v["field"] for v in every))


def cell(f, name):
    v = f.get(name)
    return "-" if not v else f"{v['perSecond']:g}/s {v['field'] * 100:.0f}%" + (f" OVER (patch {v['patch']:g})" if v["over"] else "")


def report(results, films):
    lines = ["# Measured from films", "", f"{len(results)} effects, {films} films. Flash cells: flashes a second on a large area, and the largest part of a 10 degree",
             "field that flashes at all. A large area is over a quarter of the field; more than three a second there is OVER.",
             "patch: flashes a second of the average brightness of a quarter of a field. At 3 or less the area churns and does not blink as one.", "",
             "| effect | verdict | day | night | speed 2 | 3 a second | share of picture |", "|---|---|---|---|---|---|---|"]
    for name, r in sorted(results.items(), key=lambda x: (tuple(-v for v in flash_rank(x[1])), x[0])):
        f = r.get("flash")
        if not f:
            lines.append(f"| {name} | not measured | {'; '.join(r.get('errors', ['no film']))[:80]} | | | | |")
            continue
        share = max(v["picture"] for v in f.values() if isinstance(v, dict))
        lines.append(f"| {name} | {f['verdict']}{' OVER' if f['over'] else ''} | {cell(f, 'day')} | {cell(f, 'night')} | {cell(f, 'speed2')} | {cell(f, 'thrice')} | {share * 100:.1f}% |")
    lines += ["", "## Size and length", "", "| effect | metres | high | seconds | fade | best | sprites | layers |", "|---|---|---|---|---|---|---|---|"]
    for name, r in sorted(results.items()):
        show = lambda k: "-" if r.get(k) is None else f"{r[k]:g}"
        lines.append(f"| {name} | {show('metres')}{'+' if r.get('clipped') else ''} | {show('high')} | {show('seconds')} | {show('fade')} | {show('best')} | {show('sprites')} | {show('layers')} |")
    lines += ["", "`+`: it reaches the edge of the picture, so it is at least that wide."]
    left = sorted(n for n, r in results.items() if r.get("left_on"))
    if left:
        lines += ["", "## Left on", "", "These should end, but their films end with something still lit and standing still: " + ", ".join(left) + "."]
    for title, value in (("Brightness by day", lambda r: r.get("brightness", {}).get("day")), ("Brightness at night", lambda r: r.get("brightness", {}).get("night")),
                         ("Glare at night, part of the picture", lambda r: r.get("glare"))):
        ranked = sorted((value(r), n) for n, r in results.items() if value(r) is not None)
        if not ranked:
            continue
        lines += ["", f"## {title}", "", f"Middle value {ranked[len(ranked) // 2][0]:g}."]
        if not title.startswith("Glare"):
            lines.append("Weakest ten: " + ", ".join(f"{n} {v:g}" for v, n in ranked[:10]) + ".")
        lines.append("Strongest ten: " + ", ".join(f"{n} {v:g}" for v, n in ranked[::-1][:10]) + ".")
    unplaced = sorted(n for n, r in results.items() if r.get("films") and not r.get("placed"))
    if unplaced:
        lines += ["", "## Without camera geometry", "", f"{len(unplaced)} effects had no <film>.json: their flash numbers take the picture as the player sees it, and they have no size.",
                  ", ".join(unplaced[:40]) + (" ..." if len(unplaced) > 40 else "")]
    return "\n".join(lines) + "\n"


def game_running(proc="/proc"):
    """Whether Enshrouded runs here: its frames come before our numbers."""
    for comm in Path(proc).glob("[0-9]*/comm"):
        try:
            if comm.read_text().lower().startswith("enshrouded"):
                return True
        except OSError:
            continue
    return False


def workers(asked=None, playing=False):
    return min(asked or os.cpu_count() or 4, 2 if playing else asked or 8)


def measure(paths, fps=30.0, jobs=None, catalog=None):
    films = find(paths)
    playing = game_running()
    jobs = workers(jobs, playing)
    if playing:
        os.nice(max(10 - os.nice(0), 0))
        print(f"a game runs here: {jobs} workers", flush=True)
    todo = [(str(p), fps) for p in films]
    if jobs > 1 and len(todo) > 1:
        with ProcessPoolExecutor(jobs) as pool:
            measured = list(pool.map(measure_film, todo))
    else:
        measured = [measure_film(t) for t in todo]
    groups = {}
    for m in measured:
        groups.setdefault(m["effect"], []).append(m)
    entries = {}
    if catalog:
        for name in groups:
            p = Path(catalog) / f"{name}.json"
            if p.exists():
                entries[name] = json.loads(p.read_text())
    return {name: combine(group, entries.get(name)) for name, group in sorted(groups.items())}, len(films)


def catalog_values(result):
    """What goes into a catalog entry. A value that was not measured is left out."""
    out = {}
    f = result.get("flash")
    if f:
        out["flash"] = {k: f[k] for k in ("verdict", "over", "day", "night", "speed2", "thrice") if k in f}
    for key in ("metres", "seconds", "fade", "best"):
        if result.get(key) is not None and not (key == "metres" and (result.get("clipped") or not result[key])):
            out[key] = result[key]
    more = {k: result[k] for k in ("high", "brightness", "glare", "layers") if result.get(k) is not None}
    if more:
        out["measured"] = more
    return out


def put(text, key, value):
    """The text of a JSON object with one top-level value changed or added, everything else as it was."""
    want = json.dumps(value)
    old = json.loads(text)
    if key in old:
        depth, i, n = 0, 0, len(text)
        decoder = json.JSONDecoder()
        while i < n:
            c = text[i]
            if c == '"':
                word, end = decoder.raw_decode(text, i)
                rest = re.compile(r"\s*:\s*").match(text, end)
                if depth == 1 and rest and word == key:
                    _, stop = decoder.raw_decode(text, rest.end())
                    return text[:rest.end()] + want + text[stop:]
                i = end
                continue
            depth += (c in "{[") - (c in "}]")
            i += 1
    close = text.rindex("}")
    head = text[:close].rstrip()
    indent = re.search(r'\n([ \t]+)"', text)
    gap = f"\n{indent[1]}" if indent else " "
    return head + ("," if old else "") + f"{gap}{json.dumps(key)}: {want}" + ("\n" if indent else " ") + text[close:]


def write_catalog(results, folder):
    changed = []
    for name, result in results.items():
        path = Path(folder) / f"{name}.json"
        if not path.exists():
            continue
        text = before = path.read_text()
        for key, value in catalog_values(result).items():
            if json.loads(text).get(key) != value:
                text = put(text, key, value)
        if text != before:
            json.loads(text)
            path.write_text(text)
            changed.append(path.name)
    return changed


def main(argv=None):
    a = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    a.add_argument("films", nargs="*")
    a.add_argument("--out")
    a.add_argument("--from", dest="measured", help="a measured.json of an earlier run: measure nothing, only write it into the catalog")
    a.add_argument("--fps", type=float, default=30.0, help="for folders of frames")
    a.add_argument("--jobs", type=int)
    a.add_argument("--catalog")
    a.add_argument("--write", action="store_true", help="put the numbers into the catalog entries")
    o = a.parse_args(argv)
    if o.write and not o.catalog:
        a.error("--write needs --catalog")
    if o.measured:
        if o.films or not o.write:
            a.error("--from goes with --catalog and --write, without films")
        print(f"catalog entries changed: {len(write_catalog(json.loads(Path(o.measured).read_text()), o.catalog))}")
        return 0
    if not o.films or not o.out:
        a.error("films and --out are needed")
    results, films = measure(o.films, o.fps, o.jobs, o.catalog)
    out = Path(o.out)
    out.mkdir(parents=True, exist_ok=True)
    (out / "measured.json").write_text(json.dumps(results, indent=1) + "\n")
    (out / "REPORT.md").write_text(report(results, films))
    failed = sum(len(r.get("errors", [])) for r in results.values())
    over = sorted(n for n, r in results.items() if r.get("flash", {}).get("over"))
    print(f"{len(results)} effects from {films} films, {failed} films failed, {len(over)} over the flash limit{': ' + ', '.join(over[:30]) if over else ''}")
    print(f"{out / 'measured.json'}\n{out / 'REPORT.md'}")
    if o.write:
        print(f"catalog entries changed: {len(write_catalog(results, o.catalog))}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
