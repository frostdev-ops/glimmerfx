#!/usr/bin/env python3
"""Tests of tools/measure.py with made films whose answers are known. python3 -I -B tests/measure_test.py"""
import importlib.util
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location("measure", Path(__file__).resolve().parents[1] / "tools" / "measure.py")
measure = importlib.util.module_from_spec(spec)
spec.loader.exec_module(measure)

W, H, FPS = 320, 180, 30
SMALL, LARGE = (30, 30), (80, 60)     # pixels; a quarter of a 10 degree field is 1600 of them


def film(seconds=2.0, back=0.02):
    return np.full((int(seconds * FPS), H, W, 3), back, np.float32)


def blink(times, size, color=(0.8, 0.8, 0.8), off=None, seconds=3.0):
    """A square that comes and goes `times` a second."""
    f = film(seconds)
    w, h = size
    y, x = (H - h) // 2, (W - w) // 2
    for i in range(len(f)):
        on = (i * times * 2 // FPS) % 2 == 1
        if on:
            f[i, y:y + h, x:x + w] = color
        elif off is not None:
            f[i, y:y + h, x:x + w] = off
    return f


def disc(radius, first=15, last=45, grow=False, n=60, back=0.02):
    f = film(n / FPS, back)
    yy, xx = np.mgrid[:H, :W]
    for i in range(first, last + 1):
        r = radius * (1 - abs(i - 30) / 40) if grow else radius
        f[i][(xx + 0.5 - W / 2) ** 2 + (yy + 0.5 - H / 2) ** 2 <= r * r] = 0.7
    return f


def write(path, frames):
    """Linear frames as an mp4 film, as the film tool makes them."""
    srgb = np.where(frames <= 0.0031308, frames * 12.92, 1.055 * np.maximum(frames, 0) ** (1 / 2.4) - 0.055)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-threads", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p", str(path)], input=(srgb * 255 + 0.5).astype(np.uint8).tobytes(), check=True)


class Flashes(unittest.TestCase):
    def test_blinks_in_a_second(self):
        for times, over, kind in ((1, False, "one flash"), (2, False, "flashes"), (3, False, "flashes"), (4, True, "flashes")):
            r = measure.flashes(blink(times, LARGE), FPS)
            self.assertEqual((r["perSecond"], r["over"], measure.verdict(r)), (times, over, kind), times)
            self.assertGreater(r["field"], 0.6)
            self.assertAlmostEqual(r["picture"], 4800 / (W * H), places=3)

    def test_a_churning_area_is_not_one_blinking_patch(self):
        self.assertEqual(measure.flashes(blink(4, LARGE), FPS)["patch"], 4)
        a, b = blink(4, LARGE), blink(4, LARGE)
        b = np.roll(b, 4, 0)                    # the same square an eighth of a second later
        yy, xx = np.mgrid[:H, :W]
        f = np.where((((xx // 4) + (yy // 4)) % 2 == 0)[None, :, :, None], a, b)
        r = measure.flashes(f, FPS)
        self.assertTrue(r["over"])
        self.assertLessEqual(r["patch"], 3)

    def test_a_small_square_is_no_flash(self):
        for times in (2, 3, 4):
            r = measure.flashes(blink(times, SMALL), FPS)
            self.assertEqual((r["perSecond"], r["over"], measure.verdict(r)), (0, False, "calm"), times)
            self.assertAlmostEqual(r["field"], 900 / 6400, places=2)

    def test_the_viewer_stands_at_five_metres(self):
        # filmed from three times as far, the small square is nine times as large for the viewer
        r = measure.flashes(blink(4, SMALL), FPS, enlarged=3)
        self.assertTrue(r["over"])
        r = measure.flashes(blink(4, LARGE), FPS, enlarged=0.4)
        self.assertFalse(r["over"])

    def test_small_steps_and_bright_ones_are_no_flash(self):
        self.assertEqual(measure.flashes(blink(4, LARGE, color=(0.11, 0.11, 0.11)), FPS)["perSecond"], 0)          # a step of 0.09
        self.assertEqual(measure.flashes(blink(4, LARGE, color=(1.0, 1.0, 1.0), off=(0.85, 0.85, 0.85)), FPS)["perSecond"], 0)    # both above 0.8

    def test_coming_to_stay_is_no_flash_and_a_fading_burst_is_one(self):
        f = film()
        f[20:, 40:140, 40:200] = 0.7
        self.assertEqual(measure.verdict(measure.flashes(f, FPS)), "calm")
        f = film()
        for i in range(20, 60):
            f[i, 40:140, 40:200] = max(0.8 - (i - 20) * 0.03, 0.02)
        self.assertEqual(measure.verdict(measure.flashes(f, FPS)), "one flash")

    def test_red(self):
        grey = (0.2126,) * 3
        r = measure.flashes(blink(4, LARGE, color=(1.0, 0.0, 0.0), off=grey), FPS)      # the same luminance, only the colour flashes
        self.assertTrue(r["over"])
        self.assertEqual(r["red"], 4)
        r = measure.flashes(blink(4, LARGE, color=(0.0, 0.2973, 0.0), off=grey), FPS)   # green of that luminance: nothing
        self.assertEqual((r["perSecond"], r["red"]), (0, 0))

    def test_three_a_second_and_twice_as_fast(self):
        once = film(1.0)
        once[3:6, 40:140, 40:200] = 0.7
        self.assertEqual(measure.flashes(measure.stream(once, FPS), FPS)["perSecond"], 3)
        self.assertFalse(measure.flashes(measure.stream(once, FPS), FPS)["over"])
        twice = once.copy()
        twice[8:10, 40:140, 40:200] = 0.7
        self.assertFalse(measure.flashes(twice, FPS)["over"])
        self.assertTrue(measure.flashes(measure.stream(twice, FPS), FPS)["over"])
        slow = blink(2, LARGE)
        self.assertFalse(measure.flashes(slow, FPS)["over"])
        self.assertTrue(measure.flashes(slow[::2], FPS)["over"])


class Seen(unittest.TestCase):
    camera = dict(eye=[0, 0, -10], target=[0, 0, 0], fov=60, at=[0, 0, 0], start=0.5, stop=1.0)

    def test_a_disc_of_two_metres(self):
        # at 10 m and 60 degrees, 180 pixels high show 11.547 m: a disc of 1 m radius is 15.6 pixels
        r = measure.seen(disc(15.59), FPS, geo=self.camera)
        self.assertAlmostEqual(r["wide"], 2.0, delta=0.12)
        self.assertAlmostEqual(r["high"], 2.0, delta=0.12)
        self.assertEqual(r["seconds"], round(31 / FPS, 2))
        self.assertEqual(r["fade"], round(46 / FPS - 1.0, 2))
        self.assertFalse(r["endless"])
        self.assertFalse(r["clipped"])
        self.assertGreater(r["brightness"], 70)

    def test_best_moment_length_and_loops(self):
        r = measure.seen(disc(40, grow=True), FPS, geo=self.camera)
        self.assertAlmostEqual(r["best"], 1.0 - 0.5, delta=0.04)
        self.assertIsNone(measure.seen(disc(20), FPS)["wide"])      # no camera, no metres
        self.assertTrue(measure.seen(disc(20, last=59), FPS)["endless"])
        self.assertTrue(measure.seen(disc(400), FPS)["clipped"])
        self.assertEqual(measure.seen(film(), FPS)["seconds"], 0)


    def test_something_left_on_and_the_noise_of_a_film(self):
        f = disc(20, first=3, last=20, n=120)
        f[10:, 150:170, 20:45] = 0.3        # a light on a wall that never goes out
        one = dict(film="x", effect="x", adjust="", view="near", sky="day", placed=False, flash=measure.flashes(f, FPS), seen=measure.seen(f, FPS))
        self.assertAlmostEqual(one["seen"]["still"], 21 / FPS, delta=0.04)
        r = measure.combine([one], dict(seconds=0.7))
        self.assertTrue(r["left_on"])
        self.assertAlmostEqual(r["seconds"], 18 / FPS, delta=0.04)
        self.assertEqual(measure.combine([one], dict(seconds=0))["seconds"], 0)
        f = disc(20, first=3, last=20, n=60)
        f[30:, 5:7, 5:13] = 0.3             # 16 pixels that stay: a film's noise, not an effect
        r = measure.seen(f, FPS)
        self.assertEqual((r["seconds"], r["endless"], r["still"]), (round(18 / FPS, 2), False, None))


class Cost(unittest.TestCase):
    def record(self, x=0.0, z=5.0, mesh=1):
        words = np.zeros(44, np.float32)
        words[11:14] = x, 0, z
        words[15:19] = 0, 0, 0, 1
        words[19:22] = 1, 1, 1
        words.view(np.uint32)[5] = mesh
        return np.frombuffer(words.tobytes(), np.uint8)

    def test_layers_over_one_pixel(self):
        records = np.stack([self.record(), self.record(z=6), self.record(x=0.3), self.record(x=3), self.record(mesh=2), self.record(z=-5)])
        self.assertEqual(measure.layers(records, (0, 0, 0), (0, 0, 0, 1), (0, 0, 5)), 3)
        self.assertEqual(measure.layers(records[:0], (0, 0, 0), (0, 0, 0, 1), (0, 0, 5)), 0)


class Films(unittest.TestCase):
    def test_two_workers_while_a_game_runs(self):
        self.assertEqual(measure.workers(None, playing=True), 2)
        self.assertEqual(measure.workers(8, playing=True), 2)
        self.assertEqual(measure.workers(1, playing=True), 1)
        self.assertEqual(measure.workers(12, playing=False), 12)
        with tempfile.TemporaryDirectory() as t:
            (Path(t) / "7").mkdir()
            (Path(t) / "7" / "comm").write_text("bash\n")
            self.assertFalse(measure.game_running(t))
            (Path(t) / "8").mkdir()
            (Path(t) / "8" / "comm").write_text("enshrouded.exe\n")
            self.assertTrue(measure.game_running(t))

    def test_names(self):
        self.assertEqual(measure.film_name("x/hit-star~blue-near-night.mp4"), ("hit-star", "blue", "near", "night"))
        self.assertEqual(measure.film_name("aura-motes-black.mp4"), ("aura-motes", "", "", "black"))
        self.assertEqual(measure.film_name("spell-bless-caster.mp4"), ("spell-bless", "", "caster", "day"))

    def test_only_the_wanted_value_of_a_catalog_entry_changes(self):
        text = '{\n    "about": "a \\"flash\\": of light",\n    "flash": null,\n    "adjust": {"flash": [1,  2]}\n}\n'
        out = measure.put(measure.put(text, "flash", "one flash"), "best", 0.25)
        self.assertEqual(out, '{\n    "about": "a \\"flash\\": of light",\n    "flash": "one flash",\n    "adjust": {"flash": [1,  2]},\n    "best": 0.25\n}\n')
        self.assertEqual(json.loads(measure.put("{}", "metres", 2))["metres"], 2)

    def test_what_the_film_tool_writes(self):
        with tempfile.TemporaryDirectory() as t:
            t = Path(t)
            write(t / "disc-black.mp4", disc(40, first=1, last=29, back=0))
            write(t / "disc-white.mp4", disc(40))
            write(t / "aura-thing-near.mp4", disc(20, first=3, last=107, n=120))
            (t / "films.json").write_text(json.dumps({"disc": dict(metres=8.0, loop=False, seconds=2.0)}))
            results, films = measure.measure([t], jobs=1)
            self.assertEqual((sorted(results), films), (["aura-thing", "disc"], 2))     # no -white film
            self.assertAlmostEqual(results["disc"]["metres"], 80 / W * 8, delta=0.12)   # a disc 80 of 320 pixels wide, the picture 8 m
            self.assertNotIn("metres", results["aura-thing"])
            # an effect that runs until stopped: seen until 3.6 s, stopped at 3.1 s by the film tool
            entry = dict(seconds=0)
            one = measure.measure_film((str(t / "aura-thing-near.mp4"), 30))
            r = measure.combine([one], entry)
            self.assertEqual(r["seconds"], 0)
            self.assertAlmostEqual(r["fade"], 108 / FPS - 3.1, delta=0.02)
            self.assertNotIn("thrice", r["flash"])

    def test_from_film_files_to_the_catalog(self):
        with tempfile.TemporaryDirectory() as t:
            t = Path(t)
            (t / "films").mkdir()
            (t / "catalog").mkdir()
            f = blink(4, LARGE, seconds=2.0)
            f[49:] = 0.02     # ends while the square is off, so that the end adds no flash of its own
            write(t / "films" / "blink-near.mp4", f)
            (t / "films" / "blink-near.json").write_text(json.dumps(dict(eye=[0, 0, -5], target=[0, 0, 0], fov=36, at=[0, 0, 0], sprites=12, layers=3)))
            (t / "catalog" / "blink.json").write_text('{\n  "class": "small",\n  "flash": null,\n  "metres": 1\n}\n')
            results, films = measure.measure([t / "films"], jobs=1, catalog=t / "catalog")
            r = results["blink"]
            self.assertEqual(films, 1)
            self.assertTrue(r["flash"]["over"])
            self.assertEqual(r["flash"]["verdict"], "flashes")
            self.assertEqual((r["sprites"], r["layers"]), (12, 3))
            self.assertAlmostEqual(r["metres"], 80 / W * 2 * 5 * np.tan(np.radians(18)) * W / H, delta=0.08)
            self.assertIn("| blink | flashes OVER |", measure.report(results, films))
            self.assertEqual(measure.write_catalog(results, t / "catalog"), ["blink.json"])
            entry = json.loads((t / "catalog" / "blink.json").read_text())
            self.assertEqual((entry["flash"]["verdict"], entry["flash"]["over"], entry["flash"]["day"]["perSecond"]), ("flashes", True, 4))
            self.assertIn("brightness", entry["measured"])
            self.assertEqual(entry["class"], "small")
            self.assertGreater(entry["metres"], 1)
            self.assertEqual(measure.write_catalog(results, t / "catalog"), [])
            # the second step, on the machine that has the checkout
            (t / "catalog" / "blink.json").write_text('{\n  "class": "small"\n}\n')
            (t / "measured.json").write_text(json.dumps(results))
            self.assertEqual(measure.main(["--from", str(t / "measured.json"), "--catalog", str(t / "catalog"), "--write"]), 0)
            self.assertEqual(json.loads((t / "catalog" / "blink.json").read_text())["flash"]["verdict"], "flashes")


if __name__ == "__main__":
    unittest.main()
