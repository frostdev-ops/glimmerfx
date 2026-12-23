# SPDX-License-Identifier: MIT
"""One render process of film_job.py: it sets the stage for each effect, plays it and writes its films. Runs on the film machine.

A film in the job file: id, bank, effect, look (the modder's words as numbers), sets (changes mid-play), view, sky, size, out (file
name without ending), black, white, keep (which pictures for a sheet). Stages: stages.json, and the layouts below."""
import inspect
import json
import math
import os
import struct
import subprocess
import sys
import time
import traceback
from pathlib import Path

import numpy as np
from PIL import Image

from film_job import BLACK_BYTES, CAP, FPS, KEEP, LOOP_RUN, START, say
import measure      # tools/measure.py, sent along: how many sprites lie over each other


def load(build):
    """The previewer's modules: they want their folders in the environment before they are imported."""
    os.environ["KILN_SRC"] = str(KEEP / "kiln")
    os.environ["KILN_OUT"] = build
    sys.path.insert(0, str(KEEP / "preview"))
    global show, sim, stage, shaders, gpu
    import sim as s         # puts Kiln's harness on the path
    import gpu as g
    import show as w
    # Kiln's own runner has no host-side readback buffer, the previewer's copy of it has
    if "read" not in inspect.signature(g.Gpu.buffer).parameters:
        plain = g.Gpu.buffer
        g.Gpu.buffer = lambda self, size, read=False: plain(self, size)
    import shaders as sh
    # flat ground round the stage: with the previewer's bumps a ring on the ground is half under them. The hills far off stay.
    bumps = "(fbm(p * 0.06) - 0.5) * 1.2 * smoothstep(0.0, 14.0, r)"
    for name in dir(sh):
        text = getattr(sh, name)
        if isinstance(text, str) and bumps in text:
            setattr(sh, name, text.replace(bumps, "0.0"))
    import stage as st
    st.SKIES["black"] = dict(st.SKIES["day"], haze=0.0, fog=(0.0, 0.0, 0.0), zenith=(0.0, 0.0, 0.0))
    show, sim, stage, shaders, gpu = w, s, st, sh, g


MATTE_FS = """#version 460
layout(location = 0) in vec2 uv; layout(location = 0) out vec4 color;
layout(set = 0, binding = 0) uniform texture2D onWhite; layout(set = 0, binding = 1) uniform texture2D onBlack;
layout(set = 0, binding = 2) uniform sampler smooth_;
void main() {
    // how much of what lies behind comes through, as the screen counts it
    vec3 t = clamp(texture(sampler2D(onWhite, smooth_), uv).rgb - texture(sampler2D(onBlack, smooth_), uv).rgb, 0.0, 1.0);
    color = vec4(mix(t * 12.92, 1.055 * pow(t, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, t)), 1);
}"""


def make_stage(width, height):
    class Film(stage.Stage):
        """The previewer's stage with our own things on it: figures, 1 m marks, and trees that keep clear of the camera."""

        def __init__(self):
            self.scene = ([], 30.0)
            self.bare = False       # no land, no sky: the effect alone
            super().__init__(width, height, "day", (0, 0, 0), [], 5)
            self.on_white = self._image(width, height, stage.RGBA16F, 8, 3)
            self.through = self._image(width, height, stage.RGBA8, 4, 1)
            self.through_back = stage.Buf(width * height * 4, read=True)
            self.matte_set = self._layout((stage.IMAGE, 1, 0), (stage.IMAGE, 1, 0), (stage.SAMPLER, 1, stage.IMMUTABLE))
            self._bind_image(self.matte_set, 0, self.on_white)
            self._bind_image(self.matte_set, 1, self.hdr)
            import tempfile
            with tempfile.TemporaryDirectory() as folder:
                self.matte_p = self._pipeline(self.matte_set, shaders.SCREEN_VS, MATTE_FS, folder, target=stage.RGBA8)

        def _props(self, people, seed):
            things, clear = self.scene

            def solid(points, faces):
                out = []
                for f in faces:
                    a, b, c = (np.array(points[k], dtype=np.float32) for k in f)
                    n = np.cross(b - a, c - a)
                    n = n / (np.linalg.norm(n) + 1e-9)
                    mid = (a + b + c) / 3 - np.array([0, 0.5, 0])
                    n = n if n @ mid >= 0 else -n
                    out += [np.concatenate([v, n]) for v in (a, b, c)]
                return np.array(out, dtype=np.float32)
            box = [(x, y, z) for x in (-0.5, 0.5) for y in (0, 1) for z in (-0.5, 0.5)]
            quads = [(0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)]
            cube = solid(box, [t for q in quads for t in (q[:3], (q[2], q[3], q[0]))])
            ring = [(0.5 * math.cos(a), 0, 0.5 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 9)]
            cone = solid(ring + [(0, 1, 0)], [(i, i + 1, 9) for i in range(8)])
            rnd = np.random.default_rng(5)
            boxes, cones = [list(t) for t in things], []
            for a, r in ((0.6, 48), (2.4, 58), (4.1, 95)):
                if r > clear + 6:
                    boxes.append([r * math.cos(a), r * math.sin(a), a, -0.5, 7, 4.5, 9, 3])
            n = 0.0
            while n < 900:
                r, a = 380 * math.sqrt(rnd.random()), rnd.random() * 2 * math.pi
                x, z = r * math.cos(a), r * math.sin(a)
                if r < clear or math.sin(x * 0.043) + math.cos(z * 0.051 + x * 0.02) < 0.35:
                    n += 0.2
                    continue
                t = 6 + 8 * rnd.random()
                boxes.append([x, z, 0, 0, 0.4, t * 0.4, 0.4, 1])
                cones.append([x, z, rnd.random() * 6, t * 0.16, t * 0.45, t * 0.9, t * 0.45, 0])
                n += 1
            mesh = np.concatenate([cube, cone])
            places = np.array(boxes + cones, dtype=np.float32)
            if self.mesh is None:
                self.mesh, self.places = stage.Buf(mesh.nbytes), stage.Buf(places.nbytes)
                self.mesh.bind(self.prop_set, 1)
                self.places.bind(self.prop_set, 2)
            self.mesh.put(mesh)
            self.places.put(places)
            self.props = [(len(cube), len(boxes), 0, 0), (len(cone), len(cones), len(cube), len(boxes))]

        def set_scene(self, sky, things, clear, distance=0.0):
            self.scene = (things, clear)
            self.bare = sky == "black"
            self.set(sky, (0, 0, 0), [])
            if distance > 40:       # a huge effect is filmed from far off: without this the haze washes it out
                self.sky = dict(self.sky, haze=self.sky["haze"] * 40 / distance)

        def draw(self, t, view, records, lights, matte=False):
            """One picture, H x W x 3; with matte also how much of the background each pixel lets through."""
            eye, q, fov = view
            ax = stage.axes(q)
            f = 1 / math.tan(math.radians(fov) / 2)
            s = self.sky
            sun = np.array(s["sun"]) / np.linalg.norm(s["sun"])
            lights = sorted(lights, key=lambda l: -max(l["color"]) * l["radius"])[:16]
            rows = [(*eye, t), (*ax[0], 0), (*ax[1], 0), (*ax[2], 0), (f * self.h / self.w, f, stage.NEAR, self.w / self.h),
                    (*sun, s["power"]), (*s["color"], s["haze"]), (*s["ambient"], 0), (*s["fog"], 0), (*s["zenith"], 0),
                    (0, 0, 0, 20), (0, 0, 0, 0), (len(lights), 0, 0, 0)]
            rows += [(*l["pos"], l["radius"]) for l in lights] + [(0, 0, 0, 0)] * (16 - len(lights))
            rows += [(*l["color"], 0) for l in lights] + [(0, 0, 0, 0)] * (16 - len(lights))
            self.ubo.put(np.array(rows, dtype=np.float32))
            self.final_ubo.put(np.frombuffer(struct.pack("<3fi", self.w, self.h, 0.10, 0) + bytes(48 * 16), np.uint8))
            if len(records):
                # far to near; sprites on the same spot by what they are, not by the order the GPU's threads wrote them in,
                # so that two films of one file are the same picture
                words = records.view(np.uint32).reshape(len(records), 44)
                at = records.view(np.float32).reshape(len(records), 44)[:, 11:14]
                order = np.lexsort(tuple(words[:, i] for i in (43, 42, 18, 17, 25, 24, 23, 22, 20, 19, 13, 12, 11, 6, 5)) + (-np.einsum("ij,ij->i", at, at),))
                self.records.put(records[order])
            lib = gpu.GPU.lib
            black, white = (stage.ctypes.c_float * 4)(), (stage.ctypes.c_float * 4)(1, 1, 1, 1)
            share = (stage.ctypes.c_float * 4)(0.62, 0.62, 0.62, 0.62)
            gpu.GPU.begin()
            self._pass(self.hdr, depth=self.depth, clear=black)
            if not self.bare:
                lib.vg_cmd_draw(self.sky_p, self.sky_set, 3, 1, 0, 0)
                lib.vg_cmd_draw_indexed(self.ground_p, self.ground_set, self.land_index.id, self.land_n, 1)
                for part in self.props:
                    lib.vg_cmd_draw(self.prop_p, self.prop_set, *part)
            lib.vg_cmd_pass_end()
            if len(records):
                lib.vg_cmd_sample(self.depth)
                self._pass(self.hdr, keep=True, clear=black)
                lib.vg_cmd_draw(self.sprite_p, self.sprite_set, 6, len(records), 0, 0)
                lib.vg_cmd_pass_end()
            lib.vg_cmd_sample(self.hdr)
            if matte:
                self._pass(self.on_white, clear=white)
                if len(records):
                    lib.vg_cmd_draw(self.sprite_p, self.sprite_set, 6, len(records), 0, 0)
                lib.vg_cmd_pass_end()
                lib.vg_cmd_sample(self.on_white)
                self._pass(self.through, clear=black)
                lib.vg_cmd_draw(self.matte_p, self.matte_set, 3, 1, 0, 0)
                lib.vg_cmd_pass_end()
                lib.vg_cmd_copy_image(self.through, self.through_back.id)
            w, h = self.w, self.h
            for layout, (mip, mw, mh) in zip(self.down_sets, self.mips):
                self._pass(mip, clear=black)
                self._texel(layout, w, h)
                lib.vg_cmd_draw(self.down_p, layout, 3, 1, 0, 0)
                lib.vg_cmd_pass_end()
                lib.vg_cmd_sample(mip)
                w, h = mw, mh
            for i in range(len(self.mips) - 1, 0, -1):
                _, mw, mh = self.mips[i]
                target = self.mips[i - 1][0]
                self._pass(target, keep=True, clear=black)
                lib.vg_cmd_blend_constants(share)
                self._texel(self.up_sets[i - 1], mw, mh)
                lib.vg_cmd_draw(self.up_p, self.up_sets[i - 1], 3, 1, 0, 0)
                lib.vg_cmd_pass_end()
                lib.vg_cmd_sample(target)
            self._pass(self.ldr, clear=black)
            lib.vg_cmd_draw(self.final_p, self.final_set, 3, 1, 0, 0)
            lib.vg_cmd_pass_end()
            lib.vg_cmd_copy_image(self.ldr, self.readback.id)
            gpu.GPU.submit(stage.DRAW_MS)
            picture = self._pixels(self.readback)
            return (picture, self._pixels(self.through_back)) if matte else picture

        def _pixels(self, buf):
            pixels = bytes(memoryview(buf.view)[:self.w * self.h * 4])
            return np.frombuffer(pixels, dtype=np.uint8).reshape(self.h, self.w, 4)[:, :, :3].copy()

    return Film()


# ---- geometry --------------------------------------------------------------------------------------------------------------------

def turn(yaw=0.0, pitch=0.0):
    """Degrees, as the library counts them: yaw turns ahead (+z) to the right (+x), pitch lifts it."""
    y, p = math.radians(yaw) / 2, math.radians(-pitch) / 2
    return np.array([math.cos(y) * math.sin(p), math.sin(y) * math.cos(p), -math.sin(y) * math.sin(p), math.cos(y) * math.cos(p)])


def times(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz])


def local(x, z, face, lx, lz):
    """A spot beside a figure that looks toward `face` degrees: lx to its right hand, lz ahead of it."""
    c, s = math.cos(math.radians(face)), math.sin(math.radians(face))
    return x + lx * c + lz * s, z - lx * s + lz * c


def figure(x, z, face, armed=False):
    """A person, 1.8 m, as boxes: (x, z, turn, height of the bottom, width, height, depth, material). Armed: the right arm held out."""
    yaw = math.radians(face)

    def box(lx, lz, y, sx, sy, sz, material):
        px, pz = local(x, z, face, lx, lz)
        return (px, pz, yaw, y, sx, sy, sz, material)
    out = [box(-0.11, 0, 0.0, 0.17, 0.82, 0.19, 1), box(0.11, 0, 0.0, 0.17, 0.82, 0.19, 1), box(0, 0, 0.82, 0.46, 0.68, 0.26, 2),
           box(0, 0, 1.53, 0.26, 0.28, 0.26, 3), box(-0.30, 0, 0.80, 0.11, 0.66, 0.13, 2)]
    if armed:
        out += [box(0.29, 0.22, 1.24, 0.11, 0.11, 0.48, 2), box(0.29, 0.50, 1.23, 0.12, 0.13, 0.12, 3)]
    else:
        out.append(box(0.30, 0, 0.80, 0.11, 0.66, 0.13, 2))
    return out


def horse(x, z, face):
    """An animal on four legs as boxes."""
    yaw = math.radians(face)

    def box(lx, lz, y, sx, sy, sz, material):
        px, pz = local(x, z, face, lx, lz)
        return (px, pz, yaw, y, sx, sy, sz, material)
    out = [box(0, 0, 1.25, 0.72, 0.85, 2.3, 2), box(0, 1.15, 1.75, 0.30, 0.55, 0.45, 2), box(0, 1.35, 2.1, 0.26, 0.55, 0.38, 2), box(0, 1.75, 2.28, 0.24, 0.34, 0.70, 3), box(0, -1.28, 0.8, 0.12, 1.1, 0.14, 1)]
    for lx in (-0.26, 0.26):
        for lz in (-0.88, 0.80):
            out.append(box(lx, lz, 0.0, 0.17, 1.3, 0.2, 1))
    return out


def hand(x, z, face):
    hx, hz = local(x, z, face, 0.29, 0.56)
    return np.array([hx, 1.30, hz])


def mark(x, z):
    """A bar 1 m long on the ground, with a tick at each end."""
    return [(x, z, 0, 0.004, 1.0, 0.012, 0.05, 3), (x - 0.5, z, 0, 0.004, 0.04, 0.02, 0.18, 3), (x + 0.5, z, 0, 0.004, 0.04, 0.02, 0.18, 3)]


def clamp(v, lo, hi):
    return min(max(v, lo), hi)


# the way each layout turns an effect before the modder's words
YAW = dict(hand=90, flight=90, target=90, burst=90, ring=90, line=90, cone=90, body=180, ground=0, cloud=0, place=0, sky=0, thing=0, roll=90,
           sequence=90, being=180)
MOVING = ("flight", "roll")


def layout(kind, p, lo, hi):
    """Where the effect, the figures and the mark go. lo, hi: the box of the effect round where it is played, in metres."""
    up = p.get("up") if kind in ("hand", "target", "body", "thing") else None
    if up is not None:      # the entry's own height above the feet of somebody (mod/src/Show.cs, Belongs), before the stage's
        p = dict(p, height=up)
    hx, hz = max(-lo[0], hi[0], 0.3), max(-lo[2], hi[2], 0.3)
    out = dict(yaw=YAW[kind], figures=[], marks=[], path=None, scale=1.0, caster=None, fwd=90.0, armed=False)

    def fig(x, z, face, armed=False):
        out["figures"].append((x, z, face, armed))
    if kind == "hand":
        fig(-0.5, 0.0, 90, True)
        out.update(origin=hand(-0.5, 0.0, 90) if up is None else np.array([-0.5, up, 0.0]), caster=0)
        out["marks"].append((0.1, -0.85))
    elif kind == "flight":
        length = p.get("length", 8)
        a, b = np.array([-length / 2, 1.30, 0.0]), np.array([length / 2, 1.20, 0.0])
        fig(a[0] - 0.56, 0.29, 90, True)
        fig(length / 2 + 0.3, 0.0, -90)
        out.update(origin=a, path=(a, b, p.get("speed", 6)), caster=0)
        out["marks"].append((0.0, -0.8))
    elif kind == "target":
        fig(0.0, 0.0, -90)
        out.update(origin=np.array([-0.24, p.get("height", 1.15), 0.0]))
        out["marks"].append((0.0, -0.8))
    elif kind == "burst":
        x = clamp(0.6 * hx, 1.3, 5.0)
        fig(x, 0.9, -90)
        out.update(origin=np.array([0.0, 0.03, 0.0]))
        out["marks"].append((x, 0.15))
    elif kind == "ring":
        fig(0.0, 0.0, 90, True)
        fig(clamp(0.6 * hx, 2.0, 7.0), clamp(0.3 * hz, 1.0, 3.0), -90)
        out.update(origin=np.array([0.0, 0.03, 0.0]), caster=0)
        out["marks"].append((0.0, -1.0))
    elif kind == "line":
        length = p["long"]
        a, b = np.array([-length / 2, 1.30, 0.0]), np.array([length / 2, 1.20, 0.0])
        fig(a[0] - 0.56, 0.29, 90, True)
        fig(length / 2 + 0.25, 0.0, -90)
        out.update(origin=a, end=b, scale=length / 10, caster=0, pitch=math.degrees(math.atan2(b[1] - a[1], length)))
        out["marks"].append((0.0, -0.8))
    elif kind == "cone":
        fig(-3.3, 0.0, 90, True)
        fig(0.7, 1.0, -90)
        fig(2.6, 0.7, -90)
        out.update(origin=hand(-3.3, 0.0, 90), caster=0)
        out["marks"].append((-0.5, -0.9))
    elif kind == "body":
        fig(0.0, 0.0, 180)
        out.update(origin=np.array([0.0, p.get("height", 1.0), 0.0]), caster=0, fwd=180.0)
        out["marks"].append((0.95, -0.35))
    elif kind == "ground":
        fig(clamp(hx + 0.35, 1.0, 6.0), 0.4, -90)
        out.update(origin=np.array([0.0, 0.02, 0.0]), fwd=0.0)
        out["marks"].append((0.0, -(min(hz, 5.0) + 0.35)))
    elif kind == "cloud":
        fig(0.35, 0.25, 180)
        fig(clamp(hx + 0.6, 1.4, 9.0), 0.0, -90)
        out.update(origin=np.array([0.0, 0.02, 0.0]), fwd=0.0)
        out["marks"].append((0.0, -(min(hz, 6.0) + 0.4)))
    elif kind == "place":
        fig(clamp(hx + 0.6, 1.0, 6.0), 0.5, -90)
        out.update(origin=np.array([0.0, 0.02, 0.0]), fwd=0.0)
        out["marks"].append((0.0, -(min(hz, 5.0) + 0.3)))
    elif kind == "sky":
        fig(0.6, 0.0, 180)
        fig(-2.2, 1.5, 90)
        out.update(origin=np.array([0.0, 0.02, 0.0]), fwd=0.0)
        out["marks"].append((0.0, -1.2))
    elif kind == "thing":
        fig(clamp(hx + 0.55, 1.1, 5.0), 0.4, -90)
        out.update(origin=np.array([0.0, p.get("height", 1.3), 0.0]), fwd=0.0)
        out["marks"].append((0.0, -0.8))
    elif kind == "roll":
        length, r = p.get("length", 8), p.get("height", 0.6)
        a, b = np.array([-length / 2, r, 0.0]), np.array([length / 2, r, 0.0])
        fig(0.0, 1.8, 180)
        out.update(origin=a, path=(a, b, p.get("speed", 4)))
        out["marks"].append((0.0, -0.9))
    elif kind == "sequence":                # several effects at one point on the ground
        fig(clamp(hx + 0.6, 1.0, 6.0), 0.5, -90)
        out.update(origin=np.array([0.0, 0.02, 0.0]))
        out["marks"].append((0.0, -(min(hz, 5.0) + 0.3)))
    elif kind == "being":                   # several effects on somebody
        fig(0.0, 0.0, 180, p.get("armed", False))
        out.update(origin=np.array([0.0, 0.02, 0.0]), caster=0, fwd=180.0)
        out["marks"].append((0.95, -0.35))
    else:
        raise ValueError(f"stages.json: no layout {kind!r}")
    return out


def corners(lo, hi, at, ground=True):
    """The corners of a box round something at `at`. With ground under it, nothing is looked at below that."""
    under = -at[1] if ground else -math.inf
    return [np.array([x, max(y, under), z]) + at for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]


def camera_from(points, az, el, fov, aspect, fill, least, floor=0.35):
    """An eye and a target from which all points are in the picture, az degrees round the stage and el degrees down."""
    a, e = math.radians(az), math.radians(el)
    back = np.array([math.sin(a) * math.cos(e), math.sin(e), -math.cos(a) * math.cos(e)])
    forward = -back
    right = np.cross((0, 1, 0), forward)
    right /= np.linalg.norm(right)
    up = np.cross(forward, right)
    pts = np.array(points)
    u, v, w = pts @ right, pts @ up, pts @ forward
    target = right * (u.min() + u.max()) / 2 + up * (v.min() + v.max()) / 2 + forward * (w.min() + w.max()) / 2
    q = pts - target
    ty = math.tan(math.radians(fov) / 2) * fill
    tx = ty * aspect
    d = max(least, float(np.max(np.abs(q @ right) / tx - q @ forward)), float(np.max(np.abs(q @ up) / ty - q @ forward)))
    eye = target + back * d
    if eye[1] < floor:
        eye[1] = floor
    return eye, target, d


# mod/src/Show.cs: Steady, Slowest and Most. tests/film_test.py holds these and the two rules below against the source.
STEADY = {"aura-chain", "aura-guardians", "aura-swords", "bolt-shard", "ground-silk", "orb-blade"}
SLOWEST, MOST = 0.05, 16


def crowd(name, loops, count, speed):
    """How many sprites a play asks Kiln for (mod/src/Show.cs, Crowd): a loop gets count times speed, so that as many are there at any
    speed; the steady loops and what plays once keep their count."""
    return count * speed if loops and name not in STEADY else count


def told(seconds, speed):
    """How long Kiln is told a slowed one-shot takes (mod/src/Painter.cs, Start). None: it ends it by itself."""
    return (seconds + 0.5) / min(max(speed, SLOWEST), 1) if speed < 1 else None


FIRE = "#ff7a2e"        # mod/src/FxTint.cs: what burns has this colour until a tint is asked for


class Look:
    """A modder's words for one play, with the library's rules (mod/src/Show.cs, Shade). fire: the effect burns (Part.Own there)."""

    def __init__(self, words, loops, name, fire=False):
        self.words, self.loops, self.name = words, loops, name
        for key in ("size", "speed", "brightness", "count"):
            setattr(self, key, float(words.get(key, 1)))
        self.tint = words.get("tint") or (FIRE if fire else None)

    def values(self, everything=False):
        count = min(max(crowd(self.name, self.loops, self.count, self.speed), 0), MOST)
        out = {}
        if self.tint:
            out["color"] = tuple(int(self.tint[i:i + 2], 16) for i in (1, 3, 5)) + (255,)
        for name, v in (("size", self.size), ("speed", self.speed), ("brightness", self.brightness), ("count", count)):
            if everything or v != 1:
                out[name] = v
        return out or None


def rotation(effect, place, words):
    """The stage's turn, the modder's yaw and pitch, and the turn that lays an effect flat."""
    pitch = effect["info"].get("pitch", 0) + float(words.get("pitch", 0))
    q = turn(place["yaw"] + effect["stage"].get("turn", 0), place.get("pitch", 0))
    return tuple(times(q, turn(float(words.get("yaw", 0)), pitch)))


def offset(place, words, size=1.0):
    """up, ahead and side, in the frame of the turn. As the library moves things: what a play says is in metres, what a step of a
    sequence says grows with the play's size."""
    ahead, side = float(words.get("ahead", 0)) * size, float(words.get("side", 0)) * size
    a = math.radians(place["yaw"])
    return np.array([side * math.cos(a) + ahead * math.sin(a), float(words.get("up", 0)) * size, -side * math.sin(a) + ahead * math.cos(a)])


class Run:
    """One play on the stage, step by step: what each picture's sprites and lights are."""

    def __init__(self, bank, name, pos, moving, rot, scale, params, sets, start, stop, seed=3):
        self.bank, self.name, self.pos, self.moving, self.rot, self.scale = bank, name, pos, moving, rot, scale
        self.params, self.sets, self.start, self.stop = params, sorted(sets, key=lambda s: s[0]), start, stop
        self.seed = seed
        self.play, self.done, self.frame, self.peak = None, False, 0, 0
        after = getattr(bank, "stops", {}).get(name)
        if after is not None:       # it ends by itself: Kiln stops it after stopAfterSeconds, and its light fades out
            after = told(bank.seconds.get(name, after), (params or {}).get("speed", 1)) or after
            self.stop = start + after if stop is None else min(stop, start + after)

    def step(self, camera):
        """The next picture's records and lights; camera: seconds -> (eye, quaternion, fov)."""
        t = self.frame / FPS
        records, lights = np.zeros((0, sim.RECORD), np.uint8), []
        for k in (1, 0):
            now = t - k / 60
            if self.play is None and not self.done and now + 1e-9 >= self.start:
                self.play = self.bank.play(self.name, self.pos(now), self.rot, self.scale, self.params, self.seed)
            w = self.play
            if w is None:
                continue
            while self.sets and self.sets[0][0] <= now:
                w.w.set_play(**self.sets.pop(0)[1])
            if self.stop is not None and now >= self.stop and not w.stopped:
                w.stop()
            if self.moving:
                w.move(self.pos(now), self.rot)
            eye, q, _ = camera(now)
            records, lights = w.tick(eye, q)
            self.peak = max(self.peak, w.peak)
            if (w.stopped or w.age > 0.5) and not len(records) and not lights and not w.alive:
                self.close()
        self.frame += 1
        return records, lights

    def close(self):
        if self.play is not None:
            self.play.close()
            self.play = None
        self.done = True


def on_body(info, place, who=0):
    """Where an effect of its kind belongs on somebody who has the feet at the origin (mod/src/Show.cs, Belongs)."""
    if info.get("up") is not None:
        return np.array([0.0, info["up"], 0.0])
    where = info.get("where")
    if where == "cast" and place["figures"]:
        x, z, face, _ = place["figures"][who]
        return hand(x, z, face) - np.array([x, 0.0, z])
    return np.array([0.0, dict(aura=1.0, orb=1.0, hit=1.05, bolt=1.05, beam=1.15, cone=1.15).get(where, 0.0), 0.0])


def on_line(info, own, place, raised):
    """Where a step of a sequence with a beam stands (mod/src/Show.cs, Place): a beam- at the start of the line; any other at
    along= of it, on who casts at 0 and on who is hit at 1. raised: a height was said, which is then from the feet."""
    a, b = place["origin"], place["end"]
    if info.get("where") == "beam":
        return a
    along = own.get("along", 0)
    if 0 < along < 1:
        return a + (b - a) * along
    who = 0 if along <= 0 else 1
    x, z = place["figures"][who][:2]
    return np.array([x, 0.02, z]) + (0 if raised else on_body(info, place, who))


def joined(words, outer):
    """A step's words inside a play of its sequence that has its own (mod/src/Words.cs, FxStep.In). The tints in a sequence are its
    default colours: one that is asked for takes the place of all of them."""
    out = dict(words)
    for key in ("size", "speed", "brightness", "count"):
        if key in outer:
            out[key] = words.get(key, 1) * outer[key]
    if "tint" in outer:
        out["tint"] = outer["tint"]
    return out


class Together:
    """The plays of a sequence, stepped as one."""

    def __init__(self, runs):
        self.runs, self.frame, self.peak = runs, 0, 0

    def step(self, camera):
        got = [r.step(camera) for r in self.runs]
        self.frame += 1
        records = np.concatenate([records for records, _ in got])
        self.peak = max(self.peak, len(records))
        return records, [light for _, lights in got for light in lights]

    @property
    def done(self):
        return all(r.done for r in self.runs)

    @property
    def stop(self):
        """When the last of them is stopped; None when one is never."""
        ends = [r.stop for r in self.runs]
        return None if None in ends else max(ends)

    def close(self):
        for r in self.runs:
            r.close()


def probe(bank, st, effect, name, kind, stage_of, scale, settled=False):
    """The box round what one sees of an effect played without adjustments, relative to where it is (moving: to where it is now).
    First a rough box from the sprites' own sizes, then the effect is drawn alone from the front and from above, and what shows
    in those pictures is measured: most pictures of fire and smoke are far smaller than their sprites.
    settled: a loop as it goes on, without its beginning."""
    q = tuple(times(turn(YAW[kind] + effect["stage"].get("turn", 0), 0), turn(0, effect["info"].get("pitch", 0))))
    speed = stage_of.get("speed", 6) if kind in MOVING else 0
    ahead = np.array([1.0, 0, 0])
    base = np.array([0.0, 50.0, 0.0])       # high up: nothing to run into

    def pos(now):
        return tuple(base + ahead * speed * max(now - START, 0))
    seconds = effect["info"]["seconds"]
    length = 2.2 if effect["info"]["loops"] else clamp(seconds, 0.6, 9.0)
    begin = START + clamp(max(1.8, 1.5 * effect["info"].get("life", 1.0)), 1.8, 7.0) if settled else 0.0

    def steps(camera):
        run_ = Run(bank, name, pos, speed > 0, q, scale, None, [], START, None)
        for i in range(int((max(begin, START) + length) * FPS)):
            records, lights = run_.step(camera)
            if i % 3 == 1 and len(records) and i / FPS >= begin:
                yield i / FPS, records, lights
        run_.close()

    def far(now):
        eye = np.array(pos(now)) + (0, 3.0, -22.0)
        return eye, show.look_at(eye, np.array(pos(now))), 45

    clear, faint = [], []
    for t, records, _ in steps(far):
        f = records.view(np.float32).reshape(len(records), 44)
        seen = f[:, 25] * np.max(f[:, 22:25], axis=1) > 0.04
        solid = (f[:, 25] > 0.15) & (records.view(np.uint32).reshape(len(records), 44)[:, 39] & 1 == 0)     # dark smoke counts too
        for keep, into in ((seen | solid, clear), (f[:, 25] > 0.002, faint)):
            g = f[keep]
            if len(g):
                at = g[:, 11:14] + far(t)[0] - np.array(pos(t))
                r = 0.36 * np.maximum(np.abs(g[:, 19]), np.abs(g[:, 20]))[:, None]
                into.append((at - r, at + r))
    clear = clear or faint      # nothing but a faint wide glow: without this the camera would stand inside it
    if not clear:
        return np.array([-0.6, -0.2, -0.6]), np.array([0.6, 1.2, 0.6])
    lo = np.percentile(np.concatenate([a for a, _ in clear]), 1.0, axis=0)
    hi = np.percentile(np.concatenate([b for _, b in clear]), 99.0, axis=0)
    centre, half = (lo + hi) / 2, np.maximum((hi - lo) / 2, 0.2)

    size, fov = st.w, 50
    spread = math.tan(math.radians(fov) / 2)
    distance = clamp(1.1 * float(half.max()) / spread + 0.5, 2.0, 70.0)
    found = []
    for el in (0.0, 89.4):
        e = math.radians(el)
        away = np.array([0.0, math.sin(e), -math.cos(e)]) * distance

        def camera(now):
            target = np.array(pos(now)) + centre
            return target + away, show.look_at(target + away, target), fov
        lit = np.zeros((size, size), np.float32)
        for t, records, lights in steps(camera):
            image, through = st.draw(t, camera(t), records, lights, matte=True)
            lit += (image.max(axis=2) > 26) | (through.min(axis=2) < 225)
        if lit.sum() < 4:
            found.append(None)
            continue
        ends = []
        for axis in (0, 1):     # columns, rows
            share = np.cumsum(lit.sum(axis=axis))
            share /= share[-1]
            first, last = int(np.searchsorted(share, 0.004)), int(np.searchsorted(share, 0.996))
            ends.append((first, last + 1))
        metres = 2 * distance * spread / size
        across = [(ends[0][0] - size / 2) * metres, (ends[0][1] - size / 2) * metres]
        upward = [(size / 2 - ends[1][1]) * metres, (size / 2 - ends[1][0]) * metres]
        found.append((across, upward))
    front, top = found
    real_lo, real_hi = centre - half, centre + half
    if front or top:
        xs = [v for seen in (front, top) if seen for v in seen[0]]
        real_lo[0], real_hi[0] = centre[0] + min(xs), centre[0] + max(xs)
    if front:
        real_lo[1], real_hi[1] = centre[1] + front[1][0], centre[1] + front[1][1]
    if top:
        real_lo[2], real_hi[2] = centre[2] + top[1][0], centre[2] + top[1][1]
    centre, half = (real_lo + real_hi) / 2, np.maximum((real_hi - real_lo) / 2, 0.12)
    return centre - half, centre + half


# ---- films -----------------------------------------------------------------------------------------------------------------------

def encode(frames, path, crf, preset, limit=None):
    height, width = frames[0].shape[:2]
    data = b"".join(f.tobytes() for f in frames)
    while True:
        r = subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{width}x{height}", "-r", str(FPS), "-i", "-",
                            "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", preset, "-crf", str(crf),
                            "-color_primaries", "bt709", "-color_trc", "iec61966-2-1", "-colorspace", "bt709", "-color_range", "tv",
                            "-movflags", "+faststart", "-an", str(path)], input=data, capture_output=True)
        if r.returncode:
            raise RuntimeError(f"ffmpeg: {r.stderr.decode(errors='replace')[-800:]}")
        size = path.stat().st_size
        if limit is None or size <= limit or crf >= 45:
            return size
        crf += 3 if size < limit * 1.6 else 6


def strength(picture, background):
    """How much of the effect a picture shows: pixels that differ from the empty stage, weighted."""
    d = np.abs(picture.astype(np.int16) - background).max(axis=2)
    return float(np.minimum(d[::2, ::2], 90).sum()) / 90


def moments(scores, loops, n):
    """n pictures that show the whole of it: evenly for what stays, closer together at the start for what happens once."""
    top = max(scores) if scores else 0
    seen = [i for i, s in enumerate(scores) if s > max(0.02 * top, 0.5)]
    first, last = (seen[0], seen[-1]) if seen else (0, len(scores) - 1)
    bend = 1.0 if loops else 1.5
    return [int(round(first + (last - first) * ((k + 0.5) / n) ** bend)) for k in range(n)]


def best_of(scores):
    top = max(scores)
    return next(i for i, s in enumerate(scores) if s >= 0.9 * top)


class Studio:
    def __init__(self, spec):
        self.spec = spec
        self.job = json.loads(Path(spec["job"]).read_text())
        self.effects = self.job["banks"][spec["bank"]]
        self.sequences = self.job.get("sequences", {}).get(spec["bank"], {})
        self.bank = sim.Bank(spec["cooked"])
        # from the cook: after how many seconds Kiln stops each effect that ends by itself
        cooked = json.loads((Path(spec["cooked"]) / "report.json").read_text())
        self.bank.stops = {b["name"]: b["stopAfterSeconds"] for b in cooked["blocks"] if "stopAfterSeconds" in b}
        self.bank.seconds = {n: e["info"]["listed"] for n, e in self.effects.items() if e["info"].get("listed")}
        self.bank.start(sorted({n for f in spec["films"] for n in ([s["effect"] for s in self.sequences[f["effect"]]["steps"]]
                                                                  if f["effect"] in self.sequences else [f["effect"]])}))
        self.stages, self.boxes, self.cuts = {}, {}, {}      # cuts: where each plain loop of this job was cut
        self.out, self.work = Path(spec["out"]), Path(spec["work"])

    def stage(self, size):
        if size not in self.stages:
            st = make_stage(*size)
            st.textures(self.bank)
            self.stages[size] = st
        return self.stages[size]

    def box(self, name, kind, long, settled=False):
        effect = self.effects[name]
        settled = settled and effect["info"]["loops"]
        key = (name, kind, round(long, 2), settled)
        if key not in self.boxes:
            frozen = self.work / f"box-{name}-{kind}-{round(long, 2)}{'-settled' if settled else ''}.json"
            if self.job.get("same") and frozen.exists():        # the new file is seen by the old one's camera
                self.boxes[key] = tuple(np.array(v) for v in json.loads(frozen.read_text()))
            else:
                small = self.stage((192, 192))
                small.set_scene("black", [], 27.0)
                self.boxes[key] = probe(self.bank, small, effect, name, kind, effect["stage"], long / 10 if kind == "line" else 1.0, settled)
                if self.job.get("same"):
                    frozen.write_text(json.dumps([v.tolist() for v in self.boxes[key]]))
        return self.boxes[key]

    # -- one film ------------------------------------------------------------------------------------------------------------------

    def sequence_box(self, seq, kind, place, settled=False):
        """The box round all steps of a sequence, each at its own size and place."""
        los, his = [], []
        for step in seq["steps"]:
            words = step["look"]
            lo, hi = self.box(step["effect"], kind, 8.0, settled)
            size = words.get("size", 1)
            lo, hi = lo * size, hi * size
            if words.get("yaw"):
                r = max(-lo[0], hi[0], -lo[2], hi[2])
                lo, hi = np.array([-r, lo[1], -r]), np.array([r, hi[1], r])
            at = offset(place, words)
            if seq["on"] == "being" and "up" not in words:
                at = at + on_body(self.effects[step["effect"]]["info"], place)
            los.append(lo + at)
            his.append(hi + at)
        return np.min(los, axis=0), np.max(his, axis=0)

    def line_box(self, seq, place, long, settled=False):
        """The box round all steps of a sequence with a beam, from the start of its line."""
        los, his = [], []
        for step in seq["steps"]:
            words = step["look"]
            info = self.effects[step["effect"]]["info"]
            beam = info.get("where") == "beam"
            lo, hi = self.box(step["effect"], "line" if beam else "sequence", long if beam else 8.0, settled)
            lo, hi = lo.copy(), hi.copy()
            for i in (1, 2) if beam else (0, 1, 2):       # a beam's length is the line's
                lo[i] *= words.get("size", 1)
                hi[i] *= words.get("size", 1)
            if words.get("yaw") and not beam:
                r = max(-lo[0], hi[0], -lo[2], hi[2])
                lo, hi = np.array([-r, lo[1], -r]), np.array([r, hi[1], r])
            at = on_line(info, words, place, "up" in words) + offset(place, words) - place["origin"]
            los.append(lo + at)
            his.append(hi + at)
        return np.min(los, axis=0), np.max(his, axis=0)

    def sequence_runs(self, seq, place, origin, words, sets, start, stop, loopcut):
        """One play per step. A step's time runs on the clock of the whole, which goes with the play's speed."""
        runs, pace = [], max(float(words.get("speed", 1)), 0.01)
        last = max(step["look"].get("at", 0) for step in seq["steps"]) / 1000 / pace
        for i, step in enumerate(seq["steps"]):
            name, own = step["effect"], step["look"]
            info, stage_of = self.effects[name]["info"], self.effects[name]["stage"]
            all_ = joined(own, words)
            look = Look(all_, info["loops"], name, info.get("fire"))
            at = start + own.get("at", 0) / 1000 / pace
            ends = stop
            if "for" in own:
                ends = min(at + own["for"] / 1000 / pace, stop if stop is not None else 1e9)
            elif ends is None and info["loops"] and not loopcut:
                ends = start + last + LOOP_RUN
            where = origin + offset(place, own, float(words.get("size", 1)))
            scale = place["scale"]
            beam = seq.get("line") and info.get("where") == "beam"
            if seq.get("line"):
                where = where + on_line(info, own, place, "up" in own or "up" in words) - place["origin"]
                scale = scale if beam else 1.0
            elif seq["on"] == "being" and "up" not in own and "up" not in words:
                where = where + on_body(info, place)
            if beam:        # it lies along the line, whatever else is said
                q = times(turn(place["yaw"] + stage_of.get("turn", 0), place.get("pitch", 0)), turn(0, info.get("pitch", 0)))
            else:
                q = times(turn(place["yaw"] + stage_of.get("turn", 0), 0),
                          turn(own.get("yaw", 0) + words.get("yaw", 0), info.get("pitch", 0) + own.get("pitch", 0) + words.get("pitch", 0)))
            changes = []
            for t, more in sets:
                value = Look(joined(own, more), info["loops"], name, info.get("fire")).values(everything=True)
                value.setdefault("color", (255, 255, 255, 255))
                changes.append((t, value))
            runs.append(Run(self.bank, name, lambda now, where=where: tuple(where), False, tuple(q), scale, look.values(), changes, at, ends, seed=3 + i))
        return Together(runs)

    def film(self, f):
        began = time.time()
        name = f["effect"]
        seq = self.sequences.get(name)
        effect = seq or self.effects[name]
        info, p, words = effect["info"], effect["stage"], f["look"]
        kind, view, sky = p["layout"], f["view"], f["sky"]
        black = sky == "black"
        loops = info["loops"]
        size = tuple(f["size"])
        look = Look(words, loops, name, info.get("fire"))
        long = float(words.get("long", p.get("blackLength", 5) if black else p.get("length", 8))) if kind == "line" else 8.0
        if seq and seq.get("line"):
            ends = layout("line", dict(p, long=long), np.zeros(3), np.zeros(3))
            lo, hi = self.line_box(seq, ends, long, black and loops)
        elif seq:
            if seq["stage"]["layout"] != "sky":
                kind = "being" if seq["on"] == "being" else "sequence"
            p = dict(p, armed=any(self.effects[s["effect"]]["info"].get("where") == "cast" for s in seq["steps"]))
            rough = dict(yaw=YAW[kind], figures=[(0.0, 0.0, 180.0, True)])
            lo, hi = self.sequence_box(seq, kind, rough, black and loops)
        else:
            lo, hi = self.box(name, kind, long if kind == "line" else 8.0, black and loops)
        grow = max(look.size, 1.0)
        lo, hi = lo.copy(), hi.copy()
        axes_ = (1, 2) if kind == "line" else (0, 1, 2)
        for i in axes_:
            lo[i] *= grow
            hi[i] *= grow
        if kind == "flight":
            p = dict(p, length=clamp(3.0 + 1.5 * float(hi[0] - lo[0]), 3.8, 12.0))
        place = layout(kind, dict(p, long=long, up=info.get("up")), lo, hi)
        rot = None if seq else rotation(effect, place, words)
        origin = place["origin"] + offset(place, words)

        # where it is, second by second
        start = START + float(words.get("at", 0)) / 1000
        stop = start + float(words["for"]) / 1000 if "for" in words else None
        path, moving = place["path"], place["path"] is not None
        loopcut = black and loops
        if moving:
            a, b, speed = path
            a, b = a + offset(place, words), b + offset(place, words)
            way = b - a
            length = float(np.linalg.norm(way))
            ahead = way / length
            if black:       # the camera flies with it
                def pos(now):
                    return tuple(a + ahead * speed * max(now - start, 0))
            else:
                def pos(now):
                    return tuple(a + way * clamp((now - start) * speed / length, 0, 1))
                if stop is None and loops:
                    stop = start + length / speed
        else:
            def pos(now):
                return tuple(origin)
        if stop is None and loops and not loopcut and not seq:
            stop = start + LOOP_RUN

        # the camera
        width, height = size
        aspect = width / height
        fov, camera, floor = self.camera(place, p, view, black, kind, lo, hi, origin, aspect)
        eye0, target0 = camera
        quat = show.look_at(eye0, target0)
        if moving and black:
            anchor = np.array(pos(start))
            eye_rel, rel_q = eye0 - anchor, quat

            def cam(now):
                return eye_rel + np.array(pos(now)), rel_q, fov
        else:
            def cam(now):
                return eye0, quat, fov

        st = self.stage(size)
        things = []
        if not black:
            for x, z, face, armed in place["figures"]:
                things += horse(x, z, face) if p.get("who") == "horse" else figure(x, z, face, armed)
            for x, z in place["marks"]:
                things += mark(x, z)
            if view == "caster" and place["caster"] is None:
                x, z, face = self.stand(place, origin, hi)
                things += figure(x, z, face, True)
        reach = float(np.hypot(eye0[0], eye0[2]))
        clear_, far_ = max(27.0, reach * 1.3 + 6), float(np.linalg.norm(eye0 - target0))
        shown, there = p.get("shown") if not black else None, [None]

        def people(t):      # as a mod does it: the figure is there only for a part of the film
            now = shown is None or shown[0] <= t - start < shown[1]
            if now != there[0]:
                there[0] = now
                st.set_scene(sky, things if now else [b for b in things if b[3] == 0.004], clear_, far_)
        people(0.0)

        sets = []
        for at_ms, more in f.get("sets", []):
            sets.append((start + at_ms / 1000, Look(more, loops, name, info.get("fire")).values(everything=True)))
            sets[-1][1].setdefault("color", (255, 255, 255, 255))
        if seq:
            run_ = self.sequence_runs(seq, place, origin, words, [(start + at_ms / 1000, more) for at_ms, more in f.get("sets", [])], start, stop, loopcut)
        else:
            run_ = Run(self.bank, name, pos, moving, rot, place["scale"], look.values(), sets, start, stop)
        matte = black
        frames, whites, scores, lit = [], [], [], 0
        background = st.draw(0.0, cam(start), np.zeros((0, sim.RECORD), np.uint8), []).astype(np.int16)
        times_, layers = [], 0          # when each picture is, and how many sprites lie over each other where it is densest

        def picture(records, lights, t):
            nonlocal layers
            people(t)
            times_.append(t)
            eye, turned, _ = cam(t)
            layers = max(layers, measure.layers(records, eye, turned, pos(t)))
            if matte:
                image, through = st.draw(t, cam(t), records, lights, matte=True)
                # nothing but black where there is nothing: the bloom's faint haze goes
                image = (np.maximum(image.astype(np.int16) - 2, 0) * 255 // 253).astype(np.uint8)
                frames.append(image)
                whites.append(np.minimum(image + through.astype(np.uint16) * (255 - image) // 255, 255).astype(np.uint8))
                scores.append(strength(image, 0) + strength(whites[-1], 255))
            else:
                frames.append(st.draw(t, cam(t), records, lights))
                scores.append(strength(frames[-1], background))

        count = f.get("frames")
        if loopcut:
            life = info.get("life", 1.0)
            warm = clamp(max(1.8, 1.5 * life) / max(look.speed, 0.25), 1.8, 7.0)
            shortest, longest, blend = 1.5, 4.0, 0.4
            # "take": it moves as the plain film does, so it starts and ends where that one was cut and the two lie on each other
            take = (self.cuts.get(name) or f.get("cut")) if f.get("take") else None
            first = take[0] if take and take[0] is not None else int(warm * FPS)
            for i in range(first):
                run_.step(cam)
            for i in range(int((longest + blend) * FPS)):
                records, lights = run_.step(cam)
                picture(records, lights, run_.frame / FPS - 1 / FPS)
        else:
            tail = 0
            while True:
                records, lights = run_.step(cam)
                t = (run_.frame - 1) / FPS
                if black and t + 1e-9 < start - 1 / FPS:
                    continue
                picture(records, lights, t)
                if count:
                    if len(frames) >= count:
                        break
                    continue
                tail = tail + 1 if run_.done else 0
                if tail > 5 or t >= CAP:
                    break
        run_.close()

        loop_len = None
        if loopcut:
            frames, whites, scores, loop_len = cut_loop(frames, whites, scores, take and take[1])
            if not words and not f.get("sets"):
                self.cuts[name] = [first, loop_len]

        out = dict(box=[[round(float(v), 2) for v in lo], [round(float(v), 2) for v in hi]], eye=[round(float(v), 2) for v in eye0], layers=layers)
        out.update(ok=True, frames=len(frames), seconds=round(len(frames) / FPS, 2), loop=loopcut, sprites=run_.peak)
        if not frames or max(scores) < 0.5:
            out["empty"] = True
        best = best_of(scores) if frames else 0
        settled = int((start + 1.0) * FPS)
        if loops and not loopcut and len(frames) > settled + FPS:    # the still of a loop is of how it goes on, not of its beginning
            best = settled + best_of(scores[settled:])
        if moving and not black and frames:    # a thing that flies: when it is half way and more, its tail behind it
            best = min(len(frames) - 1, int(round((start + 0.62 * length / path[2]) * FPS)))
        out["best"] = round(best / FPS, 2)
        stem = f["out"]
        if not f.get("temporary"):
            # how it was filmed, for tools/measure.py: times are seconds into the film. A loop that was cut out has run before it began.
            since = None if loopcut else times_[0] if times_ else 0.0
            at = np.array(pos(start)) if moving and black else (path[0] + path[1]) / 2 + offset(place, words) if moving else origin
            shot = dict(eye=[round(float(v), 3) for v in eye0], target=[round(float(v), 3) for v in target0], fov=fov, at=[round(float(v), 3) for v in at],
                        start=0.0 if loopcut else round(start - since, 3), stop=None if loopcut or run_.stop is None else round(run_.stop - since, 3),
                        loop=bool(loops), sprites=int(run_.peak), layers=int(layers))
            if loopcut:
                shot["cut"] = [first, loop_len]     # pictures before the film and in it: an adjusted film of this one takes them
            tails = [tail_ for tail_, wanted_ in (("-black", f.get("black")), ("-white", f.get("white"))) if wanted_] if black else [""]
            out["cameras"] = {stem + tail_: shot for tail_ in tails}
        if f.get("frames_to"):
            np.savez(self.work / f["frames_to"], frames=np.stack(frames))
        if f.get("compare"):
            out.update(compare(np.stack(frames), [self.work / c for c in f["compare"]], self.out / "same" / f"{stem}-diff.jpg"))
        if not f.get("temporary"):
            preset, crf = ("veryfast", 23) if f.get("quick") else ("medium", 22)
            if black:
                if f.get("black"):
                    out["bytes"] = encode(frames, self.out / f"{stem}-black.mp4", 22, "medium", BLACK_BYTES)
                    Image.fromarray(frames[best]).save(self.out / f"{stem}-black.jpg", quality=90)
                if f.get("white"):
                    out["white_bytes"] = encode(whites, self.out / f"{stem}-white.mp4", 22, "medium", BLACK_BYTES)
                d = float(np.dot(origin - eye0, forward_of(eye0, target0)))
                wide = 2 * d * math.tan(math.radians(fov) / 2) * aspect
                out["black"] = dict(metres=round(wide, 2), ground=round(height_in_picture(np.array([origin[0], 0.0, origin[2]]) - eye0, eye0, target0, fov), 3),
                                    horizon=round(horizon_in_picture(eye0, target0, fov), 3), seconds=out["seconds"], loop=bool(loopcut))
            else:
                out["bytes"] = encode(frames, self.out / f"{stem}.mp4", crf, preset)
                Image.fromarray(frames[best]).save(self.out / f"{stem}.jpg", quality=88)
        keep = f.get("keep", 0)
        if keep and frames:
            folder = self.work / f["id"]
            folder.mkdir(exist_ok=True)
            source = whites if black and not f.get("black") else frames

            def shown(i):       # a thing that flies is small in the picture of its whole flight: the sheet cuts to it
                if moving and not black and view == "near":
                    return cut_to(source[i], pos(i / FPS), eye0, target0, fov, path[1] - path[0])
                return source[i]
            Image.fromarray(shown(best)).save(folder / "best.png")
            picks = moments(scores, loops, keep)
            for k, i in enumerate(picks):
                Image.fromarray(shown(i)).save(folder / f"m{k}.png")
            out["moments"] = [round(i / FPS, 2) for i in picks]
        out["took"] = round(time.time() - began, 1)
        return out

    def stand(self, place, origin, hi):
        """Where somebody stands who casts it, when the layout has nobody who does."""
        face = place["fwd"]
        reach = clamp(1.6 * max(hi[0], hi[2], 0.3), 3.8, 18.0)
        x, z = local(origin[0], origin[2], face, -0.3, -reach)
        return x, z, face

    def camera(self, place, p, view, black, kind, lo, hi, origin, aspect):
        fam_az, fam_el = p.get("az", 0), p.get("el", 10)
        box = corners(lo, hi, origin, not black)
        if place["path"] and not black:
            a, b, _ = place["path"]
            box += corners(lo, hi, b + (origin - a))
        if black:
            el = p.get("blackEl", fam_el)
            eye, target, _ = camera_from(box, 0 if kind in MOVING + ("line",) else fam_az, el, 34, aspect, 0.9, 1.0, floor=-50)
            return 34, (eye, target), 0
        fov = 40
        people = [np.array([x, y, z]) for x, z, _, _ in place["figures"] for y in (0.0, 2.7 if p.get("who") == "horse" else 1.85)]
        everything = box + people
        floor = 1.6 if kind == "sky" else 0.35
        if view == "caster":
            if place["caster"] is not None:
                x, z, face, _ = place["figures"][place["caster"]]
            else:
                x, z, face = self.stand(place, origin, hi)
            sx, sz = local(x, z, face, 0.95, -2.3)
            eye = np.array([sx, 2.35, sz])
            target = place["path"][1] if place["path"] else (lo + hi) / 2 + origin
            if kind in ("hand", "body"):
                tx, tz = local(x, z, face, 0.1, 1.5)
                target = np.array([tx, 1.15, tz])
            fov = 55
            back = eye - target
            d = float(np.linalg.norm(back))
            back /= d
            forward = -back
            right = np.cross((0, 1, 0), forward)
            right /= np.linalg.norm(right)
            up = np.cross(forward, right)
            q = np.array(box) - target
            t = math.tan(math.radians(fov) / 2) * 0.95
            need = max(float(np.max(np.abs(q @ right) / (t * aspect) - q @ forward)), float(np.max(np.abs(q @ up) / t - q @ forward)))
            return fov, (target + back * max(d, need), target), floor
        az, el, least = fam_az, fam_el, p.get("min", 3.0)
        if view == "side":
            if kind in MOVING:      # from behind the one it flies to
                b = place["path"][1]
                return 40, (np.array([b[0] + 3.4, 2.3, -1.3]), np.array([0.0, 1.1, 0.0])), floor
            az += 62 if kind == "line" else 90
        elif view == "above":
            el = 66
        elif view == "far":
            el = max(el, 12)
        eye, target, d = camera_from(everything, az, el, fov, aspect, 0.9, least, floor)
        if view == "far":
            away = eye - target
            eye = target + away / np.linalg.norm(away) * max(3 * d, 16.0)
        return fov, (eye, target), floor


def cut_to(picture, point, eye, target, fov, travel, share=0.55):
    """The part of a picture round a thing that flies: it sits a little ahead of the middle, so that its tail has room."""
    height, width = picture.shape[:2]
    forward = forward_of(eye, target)
    right = np.cross((0, 1, 0), forward)
    right /= np.linalg.norm(right)
    up = np.cross(forward, right)
    rel = np.array(point, float) - eye
    scale = height / 2 / math.tan(math.radians(fov) / 2) / max(float(rel @ forward), 1e-3)
    x, y = width / 2 + float(rel @ right) * scale, height / 2 - float(rel @ up) * scale
    wide, high = int(width * share), int(height * share)
    lean = 0.15 if float(np.dot(travel, right)) > 0 else -0.15
    left = int(clamp(x - wide * (0.5 + lean), 0, width - wide))
    top = int(clamp(y - high * 0.45, 0, height - high))
    return picture[top:top + high, left:left + wide]


def forward_of(eye, target):
    f = np.array(target, float) - eye
    return f / np.linalg.norm(f)


def height_in_picture(rel, eye, target, fov):
    """Where something shows, from the top (0) to the bottom (1) of the picture."""
    forward = forward_of(eye, target)
    right = np.cross((0, 1, 0), forward)
    right /= np.linalg.norm(right)
    up = np.cross(forward, right)
    depth = max(float(rel @ forward), 1e-3)
    return 0.5 - 0.5 * float(rel @ up) / (depth * math.tan(math.radians(fov) / 2))


def horizon_in_picture(eye, target, fov):
    forward = forward_of(eye, target)
    level = np.array([forward[0], 0.0, forward[2]])
    return height_in_picture(level / np.linalg.norm(level), eye, target, fov)


def cut_loop(frames, whites, scores, n=None):
    """The piece of a running effect that joins itself best, its end faded into its start. n: take this many pictures."""
    blend, shortest = int(0.4 * FPS), int(1.5 * FPS)
    if n is None:
        small = np.stack([np.concatenate([f[::4, ::4], w[::4, ::4]]) for f, w in zip(frames, whites)]).astype(np.float32)
        lengths = list(range(shortest, len(frames) - blend + 1))
        error = [float(np.mean((small[m:m + blend] - small[:blend]) ** 2)) for m in lengths]
        best = min(error)
        n = next(m for m, e in zip(lengths, error) if e <= best * 1.12 + 0.05)
    n = min(n, len(frames) - blend)

    def cut(pictures):
        out = []
        for i in range(n):
            if i < blend:
                k = i / blend
                out.append(np.round(pictures[n + i] * (1 - k) + pictures[i] * k).astype(np.uint8))
            else:
                out.append(pictures[i])
        return out
    return cut(frames), cut(whites), [scores[(n + i) if i < blend else i] for i in range(n)], n


def compare(new, olds, diff_path):
    """The new film's pictures against two of the old file's: how far apart, and how far the old file is from itself."""
    runs = [np.load(o)["frames"] for o in olds]
    if runs[0].shape[1:] != new.shape[1:]:
        return dict(same=False, largest=255, at=0.0, share=1.0, noise=0, note="not the same picture size")
    shortest = min(len(r) for r in (*runs, new))
    noise = int(max(np.abs(a.astype(np.int16) - b).max() for a, b in zip(runs[0], runs[-1])))
    per = []
    for i in range(shortest):
        d = np.minimum(*[np.abs(new[i].astype(np.int16) - r[i]).max(axis=2) for r in (runs[0], runs[-1])])
        per.append((int(d.max()), float((d > noise).mean()), i, d))
    largest, _, at, _ = max(per, key=lambda x: (x[0], x[1]))
    share = max(x[1] for x in per)
    out = dict(same=largest <= noise, largest=largest, at=round(at / FPS, 2), share=round(share, 5), noise=noise)
    # it lasts longer or shorter than the old file does (which may itself differ by a picture from one film to the next)
    if abs(len(new) - len(runs[0])) > abs(len(runs[0]) - len(runs[-1])):
        out.update(same=False, note=f"it lasts {len(new) / FPS:.2f} s, the old file {len(runs[0]) / FPS:.2f} s")
    if not out["same"]:
        diff_path.parent.mkdir(parents=True, exist_ok=True)
        worst = max(per, key=lambda x: (x[0], x[1]))
        spot = worst[3] > noise
        for _ in range(3):                       # one pixel apart would be a dot nobody finds: make each spot wider
            spot = spot | np.roll(spot, 1, 0) | np.roll(spot, -1, 0) | np.roll(spot, 1, 1) | np.roll(spot, -1, 1)
        marked = (new[at] * 0.35).astype(np.uint8)
        marked[spot] = (255, 0, 255)
        Image.fromarray(np.concatenate([runs[0][at], new[at], marked], axis=1)).save(diff_path, quality=88)
    for o in olds:
        o.unlink(missing_ok=True)
    return out


def worker(path):
    spec = json.loads(Path(path).read_text())
    load(spec["build"])
    report, studio = {}, Studio(spec)
    for f in spec["films"]:
        try:
            report[f["id"]] = studio.film(f)
        except Exception as e:
            report[f["id"]] = dict(ok=False, error=f"{type(e).__name__}: {e}")
            say(f"{f['id']}: {traceback.format_exc()[-1500:]}")
        Path(spec["report"]).write_text(json.dumps(report))
