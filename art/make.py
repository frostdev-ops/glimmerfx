# SPDX-License-Identifier: MIT
"""Draws the library's pictures again from the scripts beside this one, under the names of mod/vfx (tools/names.json).

  python3 -I art/make.py OUT [script ...] [--keep DIR] [--blender PATH]

OUT is any folder; give mod/vfx to put the pictures back. Without script names: all that need only NumPy and Pillow.

  dots drawn water liquid shapes eclipse billow briar webs tendril wolf thread venom strand     NumPy and Pillow
  models                                                                      Blender renders, then model-sheets.py
  gas                                                                         Blender burns and blows gas, then gas-sheets.py
  fluid plume                                                                 need an OpenGL 4.6 graphics card

--keep DIR holds what models and gas make on the way, and uses it again: colours and sheets can change without a new render or
simulation. PICTURES.md says which script makes which picture, how long it takes and how close a new run comes.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
NAMES = json.loads((HERE.parent / "tools/names.json").read_text())["pictures"]
PLAIN = ["dots", "drawn", "water", "liquid", "shapes", "eclipse", "billow", "briar", "webs", "tendril", "wolf", "thread", "venom", "strand"]
ORDER = ["models"] + PLAIN + ["gas", "fluid", "plume"]                      # webs lays its chain out of a link that models renders
GAS = (("fireball", 144), ("flame", 128), ("dust", 144))                    # shot, cells


def python(script, *args):
    subprocess.run([sys.executable, "-I", "-B", str(HERE / script), *map(str, args)], check=True)


def blender(program, script, *args):
    subprocess.run([program, "-b", "--factory-startup", "-noaudio", "--python-exit-code", "3", "-P", str(HERE / script), "--", *map(str, args)],
                   check=True, stdout=subprocess.DEVNULL)


def draw(name, new, out, keep, program):
    """one script: its pictures into the empty folder "new", under its own names"""
    if name == "models":
        frames = keep / "frames"
        if not (frames / "done").exists():
            blender(program, "models.py", frames)
            (frames / "done").write_text("")
        python("model-sheets.py", frames, new)
    elif name == "gas":
        (keep / "gas").mkdir(exist_ok=True)
        for shot, cells in GAS:
            seen = keep / "gas" / f"{shot}.npz"
            if not seen.exists():
                cache = keep / f"{shot}-{cells}"
                blender(program, "gas.py", "bake", shot, cells, cache)
                blender(program, "gas.py", "look", shot, cache, seen)
        python("gas-sheets.py", keep / "gas", new)
    elif name == "briar":
        python("briar.py", new / "kit-briar.png")
    elif name == "tendril":
        python("tendril.py", new / "kit-tendril.png")
    elif name == "thread":
        python("thread.py", new / "kit-thread.png")
    elif name == "strand":
        python("strand.py", new / "strand.png")
    else:
        python(f"{name}.py", new)


def main(argv):
    args, keep, program = [], None, os.environ.get("BLENDER") or shutil.which("blender") or "/Applications/Blender.app/Contents/MacOS/Blender"
    rest = iter(argv)
    for a in rest:
        if a == "--keep":
            keep = Path(next(rest)).resolve()
        elif a == "--blender":
            program = next(rest)
        else:
            args.append(a)
    if not args or set(args[1:]) - set(ORDER):
        sys.exit(__doc__)
    out = Path(args[0]).resolve()
    wanted = [n for n in ORDER if n in (args[1:] or PLAIN)]
    out.mkdir(parents=True, exist_ok=True)
    failed = []
    with tempfile.TemporaryDirectory() as tmp:
        keep = keep or Path(tmp) / "keep"
        keep.mkdir(parents=True, exist_ok=True)
        for name in wanted:
            new = Path(tmp) / name
            new.mkdir()
            start = time.monotonic()
            try:
                draw(name, new, out, keep, program)
            except (subprocess.CalledProcessError, OSError) as e:
                failed.append(name)
                print(f"== {name}: failed, {e}", flush=True)
                continue
            made = []
            for p in sorted(new.glob("*.png")):
                if p.stem in NAMES:
                    shutil.copyfile(p, out / f"{NAMES[p.stem]}.png")
                    made.append(NAMES[p.stem])
                else:
                    print(f"  {p.name} is not in tools/names.json: left out")
            print(f"== {name}: {time.monotonic() - start:.1f} s, {len(made)} pictures: {' '.join(made)}", flush=True)
    if failed:
        sys.exit(f"failed: {' '.join(failed)}")


if __name__ == "__main__":
    main(sys.argv[1:])
