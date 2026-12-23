#!/usr/bin/env python3
"""The film tool has some of the library's rules a second time, in Python. This holds them against the source.
python3 -I -B tests/film_test.py"""
import re
import sys
import unittest
from pathlib import Path

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import film_render as tool  # noqa: E402

SHOW = (ROOT / "mod/src/Show.cs").read_text()
PAINTER = (ROOT / "mod/src/Painter.cs").read_text()
TINTS = (ROOT / "mod/src/FxTint.cs").read_text()
WORDS = (ROOT / "mod/src/Words.cs").read_text()


class Speeds(unittest.TestCase):
    def test_the_steady_loops_are_the_same(self):
        listed = re.search(r"HashSet<string> Steady = \[(.*?)\];", SHOW, re.S)[1]
        self.assertEqual(tool.STEADY, set(re.findall(r'"([a-z0-9-]+)"', listed)))

    def test_the_limits_are_the_same(self):
        got = re.search(r"const float Slowest = ([0-9.]+)f, Most = ([0-9.]+)", SHOW)
        self.assertEqual((tool.SLOWEST, tool.MOST), (float(got[1]), float(got[2])))

    def test_the_count(self):
        # the library's line: when it changes, change crowd() and this
        self.assertIn("info is { Loops: true } && !Steady.Contains(info.Name) ? count * speed : count;", SHOW)
        self.assertEqual(tool.crowd("cloud-front", True, 2, 0.5), 1)
        self.assertEqual(tool.crowd("cloud-front", True, 1, 2), 2)
        self.assertEqual(tool.crowd("aura-chain", True, 1, 0.5), 1)
        self.assertEqual(tool.crowd("hit-star", False, 1, 0.5), 1)
        self.assertEqual(tool.Look(dict(speed=2, count=10), True, "cloud-front").values()["count"], 16)
        self.assertNotIn("count", tool.Look(dict(speed=0.5), True, "aura-chain").values())

    def test_a_slowed_one_shot(self):
        self.assertIn("TimeSpan.FromSeconds((part.Info.Seconds + 0.5) / Math.Clamp(shades.Speed, Show.Slowest, 1))", PAINTER)
        self.assertIn("part.Info.Loops || shades.Speed < 1 ? told : null", PAINTER)
        self.assertEqual(tool.told(1.1, 0.5), 3.2)
        self.assertIsNone(tool.told(1.1, 1))
        self.assertIsNone(tool.told(1.1, 2))


class Colours(unittest.TestCase):
    def test_what_burns_has_the_colour_of_fire(self):
        self.assertIn("step.Default ?? (info is { Fire: true } ? FxTint.Fire : null);", SHOW)
        self.assertEqual(tool.FIRE[1:], re.search(r'Add\("fire", 0x([0-9a-fA-F]{6})\)', TINTS)[1].lower())
        fire = (0xff, 0x7a, 0x2e, 255)
        self.assertEqual(tool.Look({}, False, "hit-flame", True).values()["color"], fire)
        self.assertEqual(tool.Look(dict(size=2), False, "hit-flame", True).values(everything=True)["color"], fire)
        self.assertEqual(tool.Look(dict(tint="#ffffff"), False, "hit-flame", True).values()["color"], (255,) * 4)
        self.assertIsNone(tool.Look({}, False, "hit-star").values())

    def test_a_tint_reaches_all_of_a_sequence(self):
        self.assertIn("Default = Look.Tint", WORDS)
        self.assertEqual(tool.joined(dict(tint="#ffd060", size=2), dict(tint="#6a3dff", size=0.5)), dict(tint="#6a3dff", size=1))
        self.assertEqual(tool.joined(dict(tint="#ffd060"), dict(size=2)), dict(tint="#ffd060", size=2))
        self.assertEqual(tool.joined({}, dict(tint="#6a3dff")), dict(tint="#6a3dff"))


if __name__ == "__main__":
    unittest.main()
