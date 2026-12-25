# SPDX-License-Identifier: MIT
"""The catalog of the library: mod/catalog/<effect>.json says what a modder has to know about each effect in mod/blocks.

  python3 -I tools/catalog.py                          writes mod/fx.json (built into the DLL) and PIECES.md
  python3 -I tools/catalog.py --check                  checks everything, writes nothing
  python3 -I tools/catalog.py --check hit-star,bolt-star    only these effects (or sequences)
  python3 -I tools/catalog.py --check --family cast    only the effects of one family
  python3 -I tools/catalog.py --refresh NAMES          writes what follows from the block into their entries: sprites, pictures, fire
  python3 -I tools/catalog.py --new NAME               a first entry for an effect that has none

--check ends with 0 (all good), 1 (something is wrong) or 3 (all good, but mod/fx.json or PIECES.md is older than the catalog:
run this tool without arguments). With names or --family the generated files are not looked at."""
import argparse
import json
import math
import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MOD = ROOT / "mod"
BLOCKS, CATALOG, SEQUENCES = MOD / "blocks", MOD / "catalog", MOD / "sequences"
SCHEMA = json.loads((MOD / "catalog.schema.json").read_text())["properties"]

FACTORS = ("tint", "size", "speed", "brightness", "count")
WHERE = {"cast": "at the hand", "bolt": "in flight", "hit": "where something is struck", "blast": "a big impact", "wave": "a ring that runs out over the ground",
         "beam": "a line from one point to another", "cone": "forward from one point", "aura": "around a body", "ground": "lies on or grows out of the ground",
         "cloud": "fills a place", "hole": "a hole that eats light", "column": "stands on a place", "sky": "comes from above", "orb": "a thing of its own"}
FAMILIES = {
    "cast": ("cast-*",), "bolt": ("bolt-*",), "hit": ("hit-*",), "blast": ("blast-*", "wave-*"), "beam": ("beam-*",),
    "sky": ("cloud-*", "hole-*", "column-*", "sky-*"),
    "things": ("cone-*", "orb-*", "aura-chain", "aura-feathers", "aura-guardians", "aura-plates", "aura-swords"),
    "aura": tuple("aura-" + n for n in "drip flame heal heat mark motes shadow shield silk spark wind".split()),
    "ground1": tuple("ground-" + n for n in "bite bloom briar crack dial flame frost pool rim roots".split()),
    "ground2": tuple("ground-" + n for n in "scorch sigil silk smoke snare spikes tether thorns web wolves".split()),
}
STEP_WORDS = ("tint", "size", "speed", "brightness", "count", "at", "for", "along", "up", "ahead", "side", "yaw", "pitch")
FIELDS = ("about", "class", "where", "tags", "metres", "seconds", "fade", "line", "pitch", "up", "fire", "sprites", "pictures", "adjust", "flash", "best", "measured")


def jsonc(path):
    """JSON with // comments, as Kiln's blocks have them."""
    return json.loads(re.sub(r'("(?:\\.|[^"\\])*")|//[^\n]*', lambda m: m[1] or "", Path(path).read_text()))


def block(name):
    """The one effect of mod/blocks/<name>.json."""
    vfx = jsonc(BLOCKS / f"{name}.json")["vfx"]
    if list(vfx) != [name]:
        raise ValueError(f"mod/blocks/{name}.json holds {', '.join(vfx)}: a file has one effect, of its own name")
    return vfx[name]


# ---- what follows from the effect itself ----------------------------------------------------------------------------------------

def texture_of(layer):
    t = layer.get("texture")
    return t if t is None or isinstance(t, str) else t["file"]


def files_of(effect):
    """The pictures and shaders one effect needs, relative to mod/."""
    pictures = {texture_of(p) for p in effect["particles"]} - {None}
    shaders = {p["shader"]["file"] for p in effect["particles"] if "shader" in p}
    return pictures, shaders


def life(layer):
    v = layer.get("lifetime", 1)
    return max(v) if isinstance(v, list) else v


def loops(effect):
    """Runs until stopped."""
    return any(p.get("loop") or "rate" in p and "duration" not in p for p in effect["particles"])


def span(effect):
    """How long one play is seen, seconds, at speed 1."""
    return max(p.get("delay", 0) + min(p.get("duration", 0), 10) + min(life(p), 30) for p in effect["particles"])


def fade(effect):
    """Seconds until it is gone after a stop: what is born lives on. A body that goes with a flight (lifetime 30) goes with it."""
    last = max([life(p) for p in effect["particles"] if life(p) < 30] + [effect.get("light", {}).get("fadeOut", 0)])
    return last if loops(effect) else min(last, span(effect))


def flags(layer):
    """The shader and the flags of a layer: its mode number carries them behind the point."""
    shader = layer.get("shader")
    return (Path(shader["file"]).stem, int((shader.get("constants", [0])[0] % 1) * 32 + 0.1)) if shader else ("", 0)


def sprites(effect):
    """The most sprites it has alive at once, by its own numbers."""
    total = 0
    for p in effect["particles"]:
        shader, bits = flags(p)
        if shader in ("motion", "motion-flow", "motion-bodies") and bits & 1:        # the grey twin of a layer of real fire: a play wakes one of the two
            continue
        n = p.get("burst", 0)
        if "rate" in p:
            n += p["rate"] * min(life(p), p.get("duration", 1e9))
        total += min(math.ceil(n), p.get("maxCount", 4096))
    return total


def fire(effect):
    """Has layers in the colours of real fire that only a warm tint wakes; other tints wake their grey twins."""
    return any(shader in ("motion", "motion-flow", "motion-bodies") and bits & 2 for shader, bits in map(flags, effect["particles"]))


def memory(picture):
    """Bytes in memory: BC7 is a byte a pixel, with its mip chain."""
    w, h = struct.unpack(">II", (MOD / picture).read_bytes()[16:24])
    return w * h * 4 / 3


def measured_from(effect):
    return dict(sprites=sprites(effect), pictures=round(sum(map(memory, files_of(effect)[0])) / 1e6, 2), fire=fire(effect))


# ---- the entries ----------------------------------------------------------------------------------------------------------------

def one_line(value):
    return json.dumps(value, ensure_ascii=False)


def write_entry(name, entry):
    """One field a line, in the schema's order, so that a change reads well."""
    keys = [k for k in FIELDS if k in entry] + [k for k in entry if k not in FIELDS and k != "$schema"]
    lines = ['  "$schema": "../catalog.schema.json"']
    for k in keys:
        if k == "adjust":
            lines.append('  "adjust": {\n' + ",\n".join(f"    {one_line(f)}: {one_line(entry[k][f])}" for f in entry[k]) + "\n  }")
        else:
            lines.append(f"  {one_line(k)}: {one_line(entry[k])}")
    (CATALOG / f"{name}.json").write_text("{\n" + ",\n".join(lines) + "\n}\n")


def first_entry(name, effect, about="", cls="small", metres=1.0, tags=()):
    """What can be said of an effect without looking at it. Everything in "adjust" still has to be seen on a film."""
    where = name.split("-")[0]
    one = [p.get("burst") == 1 and "rate" not in p for p in effect["particles"]]
    count = {"no": "made of single pictures"} if all(one) else [0.5, 2] if any(one) else "ok"
    entry = dict(about=about or "Not described yet.", **{"class": cls}, where=where, tags=list(tags) or ["arcane"], metres=metres,
                 seconds=0 if loops(effect) else max(round(span(effect), 1), 0.1), fade=round(fade(effect), 1))
    if where == "beam":
        entry["line"] = True
    entry.update(measured_from(effect))
    entry["adjust"] = {"tint": "ok", "size": "ok", "speed": "ok", "brightness": "ok", "count": count}
    return entry


def number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def adjust_problem(value):
    if value == "ok":
        return None
    if isinstance(value, list):
        return None if len(value) == 2 and all(map(number, value)) and 0 < value[0] < value[1] else "a range is [lowest, highest]"
    if isinstance(value, dict) and list(value) == ["only"] and isinstance(value["only"], list) and value["only"] and all(map(number, value["only"])):
        return None
    if isinstance(value, dict) and list(value) == ["no"] and isinstance(value["no"], str) and value["no"]:
        return None
    return 'it is "ok", [lowest, highest], {"only": [values]} or {"no": "why"}'


def entry_problems(name, entry, effect):
    """What catalog.schema.json asks, and what the block says."""
    bad = []
    unknown = sorted(set(entry) - set(SCHEMA))
    if unknown:
        bad.append(f"unknown fields: {', '.join(unknown)}")
    need = json.loads((MOD / "catalog.schema.json").read_text())["required"]
    lacking = [k for k in need if k not in entry]
    if lacking:
        return bad + [f"lacks {', '.join(lacking)}"]
    about = entry["about"]
    if not isinstance(about, str) or not 8 <= len(about) <= SCHEMA["about"]["maxLength"]:
        bad.append(f"about: a line of at most {SCHEMA['about']['maxLength']} characters")
    elif re.search(r"\b(spell|spells|our|we)\b|[\u2014!]", about, re.I):
        bad.append('about: no "spell", "our" or "we", no long dash, no exclamation mark')
    for key in ("class", "where"):
        if entry[key] not in SCHEMA[key]["enum"]:
            bad.append(f"{key}: one of {', '.join(SCHEMA[key]['enum'])}")
    if entry["where"] != name.split("-")[0]:
        bad.append(f"where: the name begins with {name.split('-')[0]}")
    known = [t["const"] for t in SCHEMA["tags"]["items"]["oneOf"]]
    tags = entry["tags"]
    if not isinstance(tags, list) or not tags or len(set(map(str, tags))) != len(tags) or any(t not in known for t in tags):
        bad.append(f"tags: one or more of {', '.join(known)}")
    for key in ("metres", "seconds", "fade"):
        if not number(entry[key]) or entry[key] < 0:
            bad.append(f"{key}: a number")
    if entry["metres"] == 0:
        bad.append("metres: more than 0")
    if entry.get("line", False) not in (True, False) or bool(entry.get("line")) != name.startswith("beam-"):
        bad.append('line: true for a beam-, absent otherwise')
    if "pitch" in entry and not (number(entry["pitch"]) and -180 <= entry["pitch"] <= 180):
        bad.append("pitch: degrees")
    if "up" in entry and not (number(entry["up"]) and -5 <= entry["up"] <= 5):
        bad.append("up: metres above the feet, -5 to 5")
    adjust = entry["adjust"]
    if not isinstance(adjust, dict) or sorted(adjust) != sorted(FACTORS):
        bad.append(f"adjust: exactly {', '.join(FACTORS)}")
    else:
        bad += [f"adjust.{f}: {why}" for f, v in adjust.items() if (why := adjust_problem(v))]
    if (entry["seconds"] == 0) != loops(effect):
        bad.append("seconds: " + ("the block runs until stopped, that is 0" if loops(effect) else "0 is for what runs until stopped; this block ends by itself"))
    for key, value in measured_from(effect).items():
        if entry.get(key) != value:
            bad.append(f"{key} is {one_line(entry.get(key))}, the block gives {one_line(value)}: run tools/catalog.py --refresh {name}")
    return bad


# ---- sequences ------------------------------------------------------------------------------------------------------------------

def is_line(seq, entries):
    """It goes from one point to another as soon as one of its effects does."""
    return any(entries.get(s.split()[0], {}).get("line") for s in seq["steps"])


def sequence_problems(name, seq, effects, entries):
    bad = []
    if set(seq) - {"$schema", "about", "class", "steps"} or not {"about", "class", "steps"} <= set(seq):
        return [f"a sequence has about, class and steps"]
    if not isinstance(seq["about"], str) or not seq["about"] or re.search(r"\bspell|[\u2014!]", seq["about"], re.I):
        bad.append('about: one plain line, no "spell"')
    if seq["class"] not in SCHEMA["class"]["enum"]:
        bad.append(f"class: one of {', '.join(SCHEMA['class']['enum'])}")
    if not isinstance(seq["steps"], list) or not seq["steps"] or not all(isinstance(s, str) and s.split() for s in seq["steps"]):
        return bad + ['steps: lines like "hit-star up=1.3 at=500"']
    line = is_line(seq, entries)
    for step in seq["steps"]:
        first, *words = step.split()
        if first not in effects:
            bad.append(f"no effect {first}")
            continue
        for word in words:
            key, _, value = word.partition("=")
            if key not in STEP_WORDS or not value:
                bad.append(f"{step}: no word {word}; there are {', '.join(STEP_WORDS)}")
            elif key == "tint":
                if not re.fullmatch(r"#[0-9a-fA-F]{6}", value):
                    bad.append(f"{step}: a tint is #rrggbb")
            else:
                try:
                    if key in ("size", "speed", "brightness", "count", "at", "for") and float(value) < 0:
                        raise ValueError
                    if key == "along" and not 0 <= float(value) <= 1:
                        bad.append(f"{step}: along is from 0, the start, to 1, the end")
                    float(value)
                except ValueError:
                    bad.append(f"{step}: {key} is a number")
            if key == "along" and not line:
                bad.append(f"{step}: along needs a beam- in the sequence; without one it has a single place")
    return bad


# ---- the generated files --------------------------------------------------------------------------------------------------------

def stems(folder):
    return sorted(p.stem for p in folder.glob("*.json"))


def good(entry):
    return [f for f in FACTORS if not (isinstance(entry["adjust"][f], dict) and "no" in entry["adjust"][f])]


def fx_json(entries, sequences):
    """The shape mod/src/Fx.cs reads: effects and sequences by name. "good" and the fields up to "pitch" are what it reads today."""
    lines = []
    for name, e in entries.items():
        out = {k: e[k] for k in ("about", "class", "metres", "seconds")}
        out["good"] = good(e)
        if e.get("line"):
            out["line"] = True
        for key in ("pitch", "up"):
            if key in e:
                out[key] = e[key]
        out |= {k: e[k] for k in ("where", "tags", "fade")}
        if e.get("fire"):
            out["fire"] = True
        limits = {f: v for f, v in e["adjust"].items() if v != "ok"}
        if limits:
            out["adjust"] = limits
        out |= {k: e[k] for k in ("flash", "best") if k in e}
        lines.append(f"    {one_line(name)}: {one_line(out)}")
    steps = [f"    {one_line(n)}: {one_line({k: s[k] for k in ('about', 'class', 'steps')})}" for n, s in sequences.items()]
    return '{\n  "effects": {\n' + ",\n".join(lines) + '\n  },\n  "sequences": {\n' + ",\n".join(steps) + "\n  }\n}\n"


def limits(entry):
    said = []
    for f, v in entry["adjust"].items():
        if isinstance(v, list):
            said.append(f"{f} {v[0]:g} to {v[1]:g}")
        elif isinstance(v, dict):
            said.append(f"{f} only {', '.join(f'{x:g}' for x in v['only'])}" if "only" in v else f"no {f}: {v['no']}")
    return said


def totals(effects):
    used = sorted(set().union(*(files_of(e)[0] for e in effects.values())))
    return used, sum(map(memory, used)) / 1e6, sum((MOD / p).stat().st_size for p in used) / 1e6


def pieces_md(effects, entries, sequences):
    names = json.loads((ROOT / "tools/names.json").read_text())["effects"] if (ROOT / "tools/names.json").exists() else {}
    today = {new: old for old, new in names.items()}
    used, unpacked, packed = totals(effects)
    out = ["# The effects", "",
           "Made by `tools/catalog.py` from `mod/catalog` and `mod/blocks`: change those, not this file. \"More Spells\" is the name the effect has there, where it differs.",
           "", f"**{len(effects)} effects**, {sum(map(loops, effects.values()))} of them run until stopped, and {len(sequences)} sequence(s). "
           f"**{len(used)} pictures**: {packed:.1f} MB in the package, {unpacked:.1f} MB in memory. The game has one definition for each effect."]
    for where, says in WHERE.items():
        rows = [(n, e) for n, e in entries.items() if e["where"] == where]
        if not rows:
            continue
        out += ["", f"## {where}-: {says}", "", "| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |", "|---|---|---|---|---|---|---|---|---|"]
        for n, e in rows:
            notes = limits(e) + (["a line"] if e.get("line") else []) + (["laid flat by the library"] if "pitch" in e else []) + (["warm tints burn like real fire"] if e.get("fire") else [])
            old = today.get(n, n)
            out.append(f"| `{n}` | {'' if old == n else '`' + old + '`'} | {e['about']} | {e['class']} | {e['metres']:g} | "
                       f"{'until stopped' if e['seconds'] == 0 else format(e['seconds'], 'g') + ' s'} | {e['sprites']} | {e['pictures']:.1f} MB | {'; '.join(notes)} |")
    if sequences:
        out += ["", "## Sequences", "", "| Name | What happens | Class | Steps |", "|---|---|---|---|"]
        out += [f"| `{n}` | {s['about']} | {s['class']}{', a line' if is_line(s, entries) else ''} | {', '.join('`' + t + '`' for t in s['steps'])} |" for n, s in sequences.items()]
    return "\n".join(out) + "\n"


# ---- what the tool is asked to do -----------------------------------------------------------------------------------------------

def load(path, problems, label):
    try:
        return jsonc(path)
    except (OSError, ValueError) as e:
        problems.append(f"{label}: {e}")
        return None


def check(only):
    """Everything, or only the named effects and sequences. Returns the problems and what could be read."""
    problems, effects, entries, sequences = [], {}, {}, {}
    block_names, entry_names, sequence_names = stems(BLOCKS), stems(CATALOG), stems(SEQUENCES)
    if only is not None:
        unknown = sorted(set(only) - set(block_names) - set(entry_names) - set(sequence_names))
        problems += [f"{n}: no effect or sequence of that name" for n in unknown]
    chosen = lambda n: only is None or n in only
    for name in sorted(set(block_names) | set(entry_names)):
        if not chosen(name):
            continue
        if name not in block_names:
            problems.append(f"{name}: a catalog entry without mod/blocks/{name}.json")
            continue
        try:
            effect = block(name)
            pictures, shaders = files_of(effect)
            missing = [f for f in sorted(pictures | shaders) if not (MOD / f).is_file()]
        except (OSError, ValueError, KeyError, TypeError) as e:
            problems.append(f"{name}: {e}")
            continue
        problems += [f"{name}: {f} is not there" for f in missing]
        if missing:
            continue
        effects[name] = effect
        if name not in entry_names:
            problems.append(f"{name}: no catalog entry (tools/catalog.py --new {name})")
            continue
        entry = load(CATALOG / f"{name}.json", problems, f"mod/catalog/{name}.json")
        if entry is None:
            continue
        entry.pop("$schema", None)
        found = entry_problems(name, entry, effect)
        problems += [f"{name}: {p}" for p in found]
        if not found:
            entries[name] = entry
    everything = set(block_names)
    lines = {n: {"line": n.startswith("beam-")} for n in everything}
    for name in sequence_names:
        if only is None or name in only:
            seq = load(SEQUENCES / f"{name}.json", problems, f"mod/sequences/{name}.json")
        else:        # a sequence that was not chosen: looked at only when it uses a chosen effect and can be read
            seq = load(SEQUENCES / f"{name}.json", [], name)
            if not seq or not any(isinstance(s, str) and s.split() and s.split()[0] in only for s in seq.get("steps", [])):
                continue
        if seq is None:
            continue
        found = sequence_problems(name, seq, everything, lines)
        if name in everything:
            found.append("an effect has this name")
        problems += [f"sequence {name}: {p}" for p in found]
        if not found:
            sequences[name] = seq
    if only is None:
        published = (MOD / "names.txt").read_text().split()
        problems += [f"{n}: a published name (mod/names.txt) is gone" for n in published if n not in block_names and n not in sequence_names]
        used = set().union(*(set().union(*files_of(e)) for e in effects.values())) if effects else set()
        there = {f"vfx/{p.name}" for p in (MOD / "vfx").glob("*.png")} | {f"shaders/build/{p.name}" for p in (MOD / "shaders/build").glob("*.spv")}
        if len(effects) == len(block_names):
            for_authors = {"shaders/build/motion-keys.spv"}  # the keyframe module: the Effect Builder writes an author's own keys into a copy of it
            problems += [f"mod/{f}: no effect uses it" for f in sorted(there - used - for_authors)]
        problems += [f"mod/shaders/build/{p.name}: no source mod/shaders/{p.stem}.hlsl" for p in (MOD / "shaders/build").glob("*.spv") if not (MOD / f"shaders/{p.stem}.hlsl").is_file()]
        if len(block_names) > 256:
            problems.append(f"{len(block_names)} block files: Kiln reads at most 256 of them")
    return problems, effects, entries, sequences


def family(name):
    patterns = FAMILIES[name]
    return [n for n in stems(BLOCKS) if any(n == p or p.endswith("*") and n.startswith(p[:-1]) for p in patterns)]


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--check", nargs="?", const="", metavar="NAMES")
    a.add_argument("--family", choices=sorted(FAMILIES))
    a.add_argument("--refresh", metavar="NAMES")
    a.add_argument("--new", metavar="NAME")
    o = a.parse_args()
    split = lambda s: [n for n in re.split(r"[,\s]+", s or "") if n]
    if o.new:
        if (CATALOG / f"{o.new}.json").exists():
            sys.exit(f"mod/catalog/{o.new}.json is there")
        write_entry(o.new, first_entry(o.new, block(o.new)))
        print(f"wrote mod/catalog/{o.new}.json: say what it looks like (about), and check class, metres and tags")
        return
    if o.refresh:
        for name in split(o.refresh):
            entry = jsonc(CATALOG / f"{name}.json")
            entry.pop("$schema", None)
            write_entry(name, entry | measured_from(block(name)))
        return
    only = None
    if o.check is not None and (o.check or o.family) or o.check is None and o.family:
        only = split(o.check) + (family(o.family) if o.family else [])
    problems, effects, entries, sequences = check(only)
    for p in problems:
        print("error:", p)
    if problems:
        print(f"{len(problems)} problem(s)")
        sys.exit(1)
    if o.check is None and not o.family:
        (MOD / "fx.json").write_text(fx_json(entries, sequences))
        (ROOT / "PIECES.md").write_text(pieces_md(effects, entries, sequences))
    used, unpacked, packed = totals(effects) if effects else ([], 0, 0)
    print(f"ok: {len(effects)} effect(s), {len(sequences)} sequence(s); {len(used)} pictures, {packed:.1f} MB in the package, {unpacked:.1f} MB in memory")
    if o.check is not None and only is None:
        stale = [p.relative_to(ROOT) for p, text in ((MOD / "fx.json", fx_json(entries, sequences)), (ROOT / "PIECES.md", pieces_md(effects, entries, sequences)))
                 if not p.is_file() or p.read_text() != text]
        if stale:
            print(f"warning: {', '.join(map(str, stale))} is older than the catalog: run python3 -I tools/catalog.py and commit them")
            sys.exit(3)


if __name__ == "__main__":
    main()
