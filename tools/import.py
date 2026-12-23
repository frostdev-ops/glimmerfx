# SPDX-License-Identifier: MIT
"""Brings More Spells' effects into the library, one file each, with the pictures and shaders they use, under the library's names.

  python3 -I tools/import.py <More Spells checkout> [--commit 7a1d04e] [--dry-run] [--force mod/blocks/x.json ...]

Only reads More Spells, and only what is committed there (git show). Safe to run again: a fingerprint of every file it wrote is in
tools/imported.json. A file that was changed here since then is kept and named, never overwritten (--force takes More Spells' one
again). Names come from tools/names.json; an effect, picture or shader without a name there stops the run."""
import argparse
import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
NAMES = ROOT / "tools/names.json"
PRINTS = ROOT / "tools/imported.json"
SCHEMA = "https://raw.githubusercontent.com/frostdev-ops/kiln/main/schema/kiln-blocks.schema.json"
SOURCES = ("blocks/kit", "looks/spare/kit-spare.json")        # blocks/kit*.json and the spare pieces no spell uses

# Pictures the library does without since the effect that used them was made anew: they are not brought back.
GONE = {"kit-chain": "chain", "kit-chain-rim": "chain-rim"}

# Comments of More Spells that speak of a spell, said again for a stranger. By the library's name.
SAID = {
    "wave-wind": "A front that rolls out to 5 m at size 1 and curls over higher than a person: earth, torn grass and clods in it and thrown ahead of it, a pale crest of pressed air. The middle stays clear.",
    "blast-glass": "The ground's dust is pulled in for a tenth of a second, then cracks stand in the air, taller than a person, and glass falls. 3 m at size 1.",
    "hit-chill": "Cold is drawn in while something closes, then it sinks down the body. At the chest. Goes with bolt-hand.",
    "cast-thunder": "In the hand: the air is drawn in from all round and gets tight; no sign, no circle.",
    "cast-gather": "A drop of what was drawn out arrives in the hand. Goes with beam-siphon.",
    "bolt-rift": "In flight: a ragged lance of darkness, 3.5 m long, with violet light that tears at its edges and small forks that jump off it.",
    "hit-rift": "A lance of darkness tears open. Black flames shoot out on all sides with violet light between them, forks jump, black smoke stays. At the chest, about 2.6 m wide at size 1. Goes with bolt-rift.",
    "bolt-comet": "A small comet that keeps its colour, one clean thread behind it that ends in a point.",
    "bolt-hand": "In flight: an open hand of bone that reaches ahead, cold smoke torn off its wrist.",
    "beam-rot": "Two thin threads that wind about each other and burn out where they stand; the air along them turns to soot, and ash and embers come down out of the whole line.",
    "bolt-venom": "A heavy, glossy drop that pulls a thread behind it and drips.",
    "ground-wolves": "Two wolves of light run in over the ground, leave prints and come to rest in the middle; leaves whirl round them.",
}


def git(repo, *args, raw=False):
    out = subprocess.run(["git", "-C", str(repo), *args], capture_output=True, check=True).stdout
    return out if raw else out.decode()


def jsonc(text):
    """JSON with // comments, as Kiln's blocks have them."""
    return json.loads(re.sub(r'("(?:\\.|[^"\\])*")|//[^\n]*', lambda m: m[1] or "", text))


def body(text, key):
    """The source text of "key": {...} from the opening brace to its end, and the comment lines right above the key."""
    at = re.search(r'^[ \t]*"%s"[ \t]*:[ \t]*' % re.escape(key), text, re.M)
    if not at:
        sys.exit(f"cannot find {key} in the source text")
    start, depth, i = at.end(), 0, at.end()
    while i < len(text):
        c = text[i]
        if c == '"':
            i += 1
            while text[i] != '"':
                i += 2 if text[i] == "\\" else 1
        elif text.startswith("//", i):
            i = text.index("\n", i)
        elif c in "{[":
            depth += 1
        elif c in "}]":
            depth -= 1
            if depth == 0:
                break
        i += 1
    above = []
    for line in reversed(text[:at.start()].rstrip().split("\n")):
        if not line.strip().startswith("//"):
            break
        above.insert(0, line.strip()[2:].strip())
    return text[start:i + 1], above


class Source:
    def __init__(self, repo, commit, names):
        self.repo, self.names = repo, names
        self.commit = git(repo, "rev-parse", "--short=7", commit + "^{commit}").strip()
        self.files = git(repo, "ls-tree", "-r", "--name-only", self.commit).split()

    def text(self, path):
        return git(self.repo, "show", f"{self.commit}:{path}")

    def data(self, path):
        return git(self.repo, "cat-file", "blob", f"{self.commit}:{path}", raw=True)

    def picture(self, name):
        for path in (f"vfx/{name}.png", f"looks/spare/vfx/{name}.png"):
            if path in self.files:
                return self.data(path)
        sys.exit(f"no picture {name}.png in More Spells")


def plan(src):
    """Every file the import writes: path in this repository -> bytes."""
    names = src.names
    effects, pictures, shaders = {}, set(), set()
    for path in src.files:
        if not (path.startswith(SOURCES[0]) and path.endswith(".json") or path == SOURCES[1]):
            continue
        text = src.text(path)
        for key, value in jsonc(text)["vfx"].items():
            today = key.removeprefix("kit-")
            if today in effects:
                sys.exit(f"{key} stands twice in More Spells")
            effects[today] = (text, key, value)
    lacking = sorted(set(effects) - set(names["effects"]))
    if lacking:
        sys.exit(f"no name in tools/names.json for: {', '.join(lacking)}")
    gone = sorted(set(names["effects"]) - set(effects))
    if gone:
        print(f"note: named in tools/names.json but not in More Spells {src.commit}: {', '.join(gone)}")

    def named(kind, old, what):
        if kind == "pictures" and old in GONE:
            return GONE[old]
        if old not in names[kind]:
            sys.exit(f"no name in tools/names.json ({kind}) for the {what} {old}")
        return names[kind][old]

    files, taken = {}, {}
    for today, (text, key, value) in sorted(effects.items(), key=lambda e: names["effects"][e[0]]):
        name = names["effects"][today]
        if name in taken:
            sys.exit(f"the name {name} is given twice: {taken[name]} and {today}")
        taken[name] = today
        for layer in value["particles"]:
            for field in ("texture", "mesh"):
                ref = layer.get(field)
                if isinstance(ref, str) and "/" in ref:
                    if field == "mesh" or not re.fullmatch(r"vfx/[\w-]+\.png", ref):
                        sys.exit(f"{name}: the import does not know the {field} {ref}")
                    pictures.add(ref[4:-4])
                elif isinstance(ref, dict):
                    sys.exit(f"{name}: the import does not know the {field} {ref}")
            if "shader" in layer:
                shaders.add(re.fullmatch(r"shaders/build/([\w-]+)\.spv", layer["shader"]["file"])[1])
        block, comment = body(text, key)
        comment = [SAID[name]] if name in SAID else comment
        comment = [re.sub(r"\bkit-([a-z][a-z-]*)", lambda m: names["effects"].get(m[1], m[1]), line) for line in comment]
        block = re.sub(r'"vfx/([\w-]+)\.png"', lambda m: f'"vfx/{named("pictures", m[1], "picture")}.png"', block)
        block = re.sub(r'"shaders/build/([\w-]+)\.spv"', lambda m: f'"shaders/build/{named("shaders", m[1], "shader")}.spv"', block)
        said = "".join(f"  // {line}\n" for line in comment)
        files[f"mod/blocks/{name}.json"] = (
            f'{{\n  "$schema": "{SCHEMA}",\n  "format": 1,\n{said}  "vfx": {{\n    "{name}": {block}\n  }}\n}}\n').encode()
    for old in sorted(pictures - GONE.keys()):
        files[f"mod/vfx/{named('pictures', old, 'picture')}.png"] = src.picture(old)
    for old in sorted(shaders):
        new = named("shaders", old, "shader")
        files[f"mod/shaders/{new}.hlsl"] = reword(src.text(f"shaders/{old}.hlsl"), names).encode()
        files[f"mod/shaders/build/{new}.spv"] = src.data(f"shaders/build/{old}.spv")
    return files


def reword(hlsl, names):
    """Only comments name other files: the compiled shader is the same."""
    for old in sorted(names["shaders"], key=len, reverse=True):
        hlsl = hlsl.replace(f"shaders/{old}.hlsl", f"shaders/{names['shaders'][old]}.hlsl")
    hlsl = re.sub(r'the library of looks(?: \(docs/VFX-LIBRARY\.md(?:, "[^"]*")?\))?', "the effect library", hlsl)
    left = [line for line in hlsl.split("\n") if re.search(r"\bkit\b|kit-|VFX-LIBRARY|library of looks", line)]
    if left:
        sys.exit("a shader still speaks of More Spells:\n" + "\n".join(left))
    return hlsl


def sha(data):
    return hashlib.sha256(data).hexdigest()


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("checkout", type=Path)
    a.add_argument("--commit", default="7a1d04e")
    a.add_argument("--dry-run", action="store_true", help="only say what would happen")
    a.add_argument("--force", nargs="*", default=[], metavar="PATH", help="take More Spells' file again although it was changed here")
    o = a.parse_args()
    names = json.loads(NAMES.read_text())
    src = Source(o.checkout.resolve(), o.commit, names)
    files = plan(src)
    before = json.loads(PRINTS.read_text())["files"] if PRINTS.exists() else {}
    after, wrote, kept = {}, [], []
    for path, data in files.items():
        here, new, old = ROOT / path, sha(data), before.get(path)
        now = sha(here.read_bytes()) if here.is_file() else None
        force = path in o.force
        if now == new:
            after[path] = new
            continue
        if not force and now is None and old:
            kept.append(f"{path}: removed here since the import")
        elif not force and now is not None and now != old:
            kept.append(f"{path}: changed here since the import" + ("; More Spells changed it too" if old and old != new else "" if old else " (it was never imported)"))
        else:
            wrote.append(path)
            after[path] = new
            if not o.dry_run:
                here.parent.mkdir(parents=True, exist_ok=True)
                here.write_bytes(data)
            continue
        if old:
            after[path] = old
    # A name that is gone from the plan (renamed): the old file goes only when nobody has changed it.
    for path, old in before.items():
        here = ROOT / path
        if path in files or not here.is_file():
            continue
        if sha(here.read_bytes()) == old:
            wrote.append(f"{path} (removed: no longer imported)")
            if not o.dry_run:
                here.unlink()
        else:
            after[path] = old
            kept.append(f"{path}: no longer imported, but changed here")
    if not o.dry_run:
        PRINTS.write_text(json.dumps({"about": "What tools/import.py wrote: a file that differs from its fingerprint was changed here and is kept.",
                                      "commit": src.commit, "files": dict(sorted(after.items()))}, indent=1) + "\n")
    for line in kept:
        print("kept:", line)
    blocks = sum(p.startswith("mod/blocks/") for p in files)
    print(f"More Spells {src.commit}: {blocks} effects, {sum(p.endswith('.png') for p in files)} pictures, {sum(p.endswith('.spv') for p in files)} shaders; "
          f"{len(wrote)} files {'would be ' if o.dry_run else ''}written, {len(kept)} kept as changed here")
    for path in wrote[:20]:
        print("  wrote" if not o.dry_run else "  would write", path)
    if len(wrote) > 20:
        print(f"  ... and {len(wrote) - 20} more")


if __name__ == "__main__":
    main()
