#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Films of any effect with any adjustment, made on a machine with a graphics chip. tools/FILMS.md has examples.

  tools/film.py EFFECT[,EFFECT...] [...] | --family NAME[,NAME] | --all        (a name of mod/sequences plays like an effect)
      [--adjust "tint=#40a0ff size=2"]... [--probe] [--same-as COMMIT]
      [--view near,far,side,above,caster] [--sky day,night,black,white] [--size WxH] [--out DIR] [--sheet] [--strip] [--on being|ground] [--dry-run]

One call is one job, whatever the number of films, handed to the job runner that KILN_RUN names. The runner and the previewer are
not part of this repository. The tool reads only the effects it was asked for, as they are on disk, uncommitted changes included.
Exit: 0 all films made (--same-as: all the same), 1 a film is missing or an effect is different, 2 wrong arguments, 4 the film
machine does not answer.

Set by the environment: VFX_FILMS (where films go; films/ without it), VFX_PREVIEW (More Spells' tools/vfx-preview), KILN_REPO (a
Kiln clone, read only), KILN_RUN (the job runner), VFX_FILM_CACHE (what this tool keeps between calls)."""
import argparse
import fcntl
import hashlib
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import threading
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TOOLS = ROOT / "tools"
HOME = Path.home()
FILMS = Path(os.environ.get("VFX_FILMS") or ROOT / "films")
PREVIEW = Path(os.environ.get("VFX_PREVIEW") or ROOT.parent / "more-spells/tools/vfx-preview")      # More Spells' previewer
KILN_REPO = Path(os.environ.get("KILN_REPO") or ROOT.parent / "kiln")
KILN_COMMIT = "c8a650f750"      # Kiln's cooker and test harness: 0.2.0-dev.33.27 with the emitter of the patch after it, which the library asks for
CACHE = Path(os.environ.get("VFX_FILM_CACHE") or HOME / ".cache/vfx-film")
RUN = os.environ.get("KILN_RUN")     # takes: exec DIR --need TAG --send FROM:TO --result FROM:TO -- COMMAND

VIEWS = ("near", "far", "side", "above", "caster")
SKIES = ("day", "night", "black", "white")
NAMED = dict(ice="#5fb4ff")
WHITE = "#ffffff"       # an effect as it is made; what burns wears the colour of fire without it (film_render.py, FIRE)
FPS = 30        # as in film_job.py
MOVES = {"speed", "count", "at", "for"}     # words after which another picture comes at another time: such a loop finds its own cut
NUMBERS = ("size", "speed", "brightness", "count", "yaw", "pitch", "at", "for", "long", "up", "ahead", "side")
PROBE = ["plain:", "ice: tint=#5fb4ff", "violet: tint=#6a3dff", "green: tint=#7ddc3a", "orange: tint=#ff8a30", "size0.4: size=0.4", "size2: size=2",
         "size4: size=4", "speed0.5: speed=0.5", "speed2: speed=2", "bright0.4: brightness=0.4", "bright2: brightness=2",
         "count0.4: count=0.4", "count2: count=2"]
PROBE_AT_NIGHT = ("plain", "ice", "violet", "green", "orange", "bright0.4", "bright2")


class Wrong(Exception):
    """What the caller has to put right."""


def jsonc(text):
    """JSON with // comments and trailing commas, as block files have them."""
    text = re.sub(r'("(?:\\.|[^"\\])*")|//[^\n]*|/\*.*?\*/', lambda m: m[1] or "", text, flags=re.S)
    text = re.sub(r'("(?:\\.|[^"\\])*")|,(?=\s*[}\]])', lambda m: m[1] or "", text)
    return json.loads(text)


def git(repo, *args):
    r = subprocess.run(["git", "-C", str(repo), *args], capture_output=True)
    if r.returncode:
        raise Wrong(f"git {' '.join(args[:3])}: {r.stderr.decode(errors='replace').strip()}")
    return r.stdout


# ---- where an effect comes from -----------------------------------------------------------------------------------------------

class Library:
    """The effects of this checkout as they are on disk, or as they were in a commit."""

    def __init__(self, commit=None):
        self.commit = commit
        if commit:
            git(ROOT, "rev-parse", "--verify", commit + "^{commit}")
            self.tree = git(ROOT, "ls-tree", "-r", "--name-only", commit, "mod/blocks", "mod/sequences").decode().split()

    def read(self, path):
        if self.commit:
            return git(ROOT, "show", f"{self.commit}:mod/{path}")
        return (ROOT / "mod" / path).read_bytes()

    def block(self, name):
        files = [f"blocks/{name}.json"]
        if self.commit:
            have = [f[4:] for f in self.tree if f.startswith("mod/blocks/")]
            files = [f for f in files if f in have] or [f for f in have if f.endswith(".json")]
        elif not (ROOT / "mod" / files[0]).exists():
            raise Wrong(f"{name}: no mod/blocks/{name}.json")
        for f in files:
            try:
                got = jsonc(self.read(f).decode()).get("vfx", {})
            except (ValueError, UnicodeDecodeError) as e:
                if len(files) > 1:
                    continue
                raise Wrong(f"{name}: mod/{f} is not readable: {e}")
            if name in got:
                return got[name]
        raise Wrong(f"{name}: not in {'commit ' + self.commit if self.commit else 'mod/blocks/' + name + '.json'}")

    def names(self):
        return sorted(p.stem for p in (ROOT / "mod/blocks").glob("*.json") if p.stem != "effects")

    def sequences(self):
        return sorted(p.stem for p in (ROOT / "mod/sequences").glob("*.json"))

    def is_sequence(self, name):
        if self.commit:
            return f"mod/sequences/{name}.json" in self.tree and f"mod/blocks/{name}.json" not in self.tree
        return (ROOT / "mod/sequences" / f"{name}.json").exists() and not (ROOT / "mod/blocks" / f"{name}.json").exists()


def tints():
    """The library's names for colours, which work here as they do in a mod."""
    try:
        text = (ROOT / "mod/src/FxTint.cs").read_text()
    except OSError:
        return NAMED
    return {name: "#" + rgb for name, rgb in re.findall(r'Add\("([a-z]+)", 0x([0-9a-fA-F]{6})\)', text)} | NAMED


def used_files(block):
    """The pictures, shader sources and meshes a block names."""
    found = set()

    def walk(v):
        if isinstance(v, dict):
            for x in v.values():
                walk(x)
        elif isinstance(v, list):
            for x in v:
                walk(x)
        elif isinstance(v, str) and re.match(r"(vfx|meshes|shaders)/", v):
            found.add(re.sub(r"^shaders/build/(.*)\.spv$", r"shaders/\1.hlsl", v))
    walk(block)
    return sorted(found)


def about(name, block, overrides):
    """What the stage has to know about an effect."""
    loops, seconds, life = False, 0.0, 0.2
    for p in block.get("particles", []):
        lived = p.get("lifetime", 1)
        lived = max(lived) if isinstance(lived, list) else lived
        loops |= bool(p.get("loop") or "rate" in p and "duration" not in p)
        seconds = max(seconds, p.get("delay", 0) + min(p.get("duration", 0), 10) + min(lived, 10))
        if lived < 20:
            life = max(life, lived)
    pitch, where, up, listed, fire = overrides.get("pitch"), name.split("-")[0], None, None, False
    catalog = ROOT / "mod/catalog" / f"{name}.json"
    if catalog.exists():
        try:
            entry = jsonc(catalog.read_text())
            entry = entry.get(name, entry)
            pitch, where, up, listed = entry.get("pitch", pitch), entry.get("where", where), entry.get("up"), entry.get("seconds")
            fire = bool(entry.get("fire"))
        except (ValueError, AttributeError):
            pass
    return dict(loops=loops, seconds=round(seconds, 2), life=round(life, 2), pitch=pitch or 0, where=where, up=up, listed=listed, fire=fire)


# ---- what is asked for --------------------------------------------------------------------------------------------------------

def adjustment(text):
    """'blue: tint=#40a0ff size=2 ; @1500 size=3' -> (label, words, changes [[ms, words]], text for the sheet)."""
    head = re.match(r"\s*([A-Za-z0-9_.-]+):\s*", text)
    label, text = (head[1], text[head.end():]) if head else (None, text.strip())
    parts = []
    for i, piece in enumerate(text.split(";")):
        words, at = {}, 0.0
        for word in piece.split():
            if word == "plain":
                continue
            if i and word.startswith("@"):
                at = float(word[1:])
                continue
            key, _, value = word.partition("=")
            key = dict(turn="yaw", length="long", amount="count", delay="at", lifetime="for").get(key, key)
            if key == "tint":
                value = tints().get(value, value)
                if not re.fullmatch(r"#[0-9a-fA-F]{6}", value):
                    raise Wrong(f"{word}: a tint is #rrggbb or one of {', '.join(tints())}")
                words[key] = value.lower()
            elif key in NUMBERS:
                try:
                    words[key] = float(value)
                except ValueError:
                    raise Wrong(f"{word}: {key} wants a number")
                if words[key] < 0 and key in ("size", "speed", "brightness", "count", "at", "for", "long") or key in ("size", "speed", "long") and words[key] == 0:
                    raise Wrong(f"{word}: {key} has to be above 0")
            else:
                raise Wrong(f"{word}: there is no \"{key}\"; there are: tint, {', '.join(NUMBERS)}")
        parts.append((at, words))
    words = parts[0][1]
    changes = [[at, w] for at, w in parts[1:]]
    if label is None:
        def short(w):
            return "-".join(k + (v[1:] if k == "tint" else f"{v:g}") for k, v in w.items())
        label = "-".join(x for x in [short(words), *(f"at{at:g}-{short(w)}" for at, w in changes)] if x) or "plain"
    said = " ".join(f"{k}={v}" if k == "tint" else f"{k}={v:g}" for k, v in words.items()) or "as made"
    return label, words, changes, said if not changes else said + " then changes"


def wanted(o, stages, lib):
    names = []
    have = lib.names()
    for group in (o.family or "").split(","):
        if not group:
            continue
        if group == "sequences":
            names += lib.sequences()
            continue
        rules = stages["groups"].get(group)
        if rules is None:
            raise Wrong(f"--family {group}: there are {', '.join(stages['groups'])}")
        names += [n for n in have if any(n.startswith(r) if r.endswith("-") else n == r for r in rules)]
    if o.all:
        names += have
    for part in o.effects:
        names += [n for n in part.split(",") if n]
    names = list(dict.fromkeys(names))
    if not names:
        raise Wrong("name effects, --family or --all")
    return names


def effect_entry(lib, name, stages, store):
    """One effect for the job: its block and files in the store, and how it is staged."""
    block = lib.block(name)
    family = name.split("-")[0]
    if family not in stages["families"]:
        raise Wrong(f"{name}: no family in stages.json for it")
    stage = dict(stages["families"][family], **stages["effects"].get(name, {}))
    files = {}
    for path in used_files(block):
        try:
            files[path] = store.put(lib.read(path), Path(path).suffix)
        except (OSError, Wrong):
            raise Wrong(f"{name}: names {path}, which is not there")
    doc = json.dumps(dict(format=1, vfx={name: block}), sort_keys=True).encode()
    return dict(block=store.put(doc, ".json"), files=files, stage=stage, info=about(name, block, stage))


def sequence_entry(lib, name, stages, bank, store, on):
    """Several effects as one (mod/sequences/<name>.json): its steps for the job, and its effects into the bank."""
    try:
        lines = jsonc(lib.read(f"sequences/{name}.json").decode())["steps"]
        parts = [line.split() for line in lines]
    except (ValueError, KeyError, AttributeError, UnicodeDecodeError, OSError) as e:
        raise Wrong(f"{name}: mod/sequences/{name}.json is not readable: {e}")
    steps = []
    line = any(part[0].startswith("beam-") for part in parts if part)        # with a beam it goes from one point to another
    for member, *words in parts:
        if member not in bank:
            bank[member] = effect_entry(lib, member, stages, store)
        try:
            along = [w[6:] for w in words if w.startswith("along=")]
            look = adjustment(" ".join(w for w in words if not w.startswith("along=")))[1]
            if along:
                if not line:
                    raise Wrong("along= needs a beam- in the sequence")
                try:
                    look["along"] = float(along[-1])
                except ValueError:
                    raise Wrong("along= wants a number")
                if not 0 <= look["along"] <= 1:
                    raise Wrong("along is from 0, the start, to 1, the end")
            steps.append(dict(effect=member, look=look))
        except Wrong as e:
            raise Wrong(f"{name}: step \"{member}\": {e}")
    if not steps:
        raise Wrong(f"{name}: it has no steps")
    on = on or ("being" if any(bank[s["effect"]]["info"]["where"] in ("aura", "orb", "cast") for s in steps) else "ground")
    seconds, loops = 0.0, False
    for step in steps:
        info, words = bank[step["effect"]]["info"], step["look"]
        lasts = words["for"] / 1000 if "for" in words else info["seconds"] / max(words.get("speed", 1), 0.01)
        seconds = max(seconds, words.get("at", 0) / 1000 + lasts)
        loops |= info["loops"] and "for" not in words
    info = dict(loops=loops, seconds=round(seconds, 2), life=max(bank[s["effect"]]["info"]["life"] for s in steps), pitch=0)
    sky = any(s["effect"].startswith("sky-") for s in steps)
    family = stages["families"]["beam" if line else "sky"] if line or sky else stages["sequences"][on]
    return dict(steps=steps, on=on, line=line, stage=dict(family, **stages["effects"].get(name, {})), info=info)


class Store:
    """Files by what is in them, so that only new ones are sent."""

    def __init__(self, folder):
        self.folder = folder
        folder.mkdir(parents=True, exist_ok=True)
        for f in folder.iterdir():
            try:
                if time.time() - f.stat().st_mtime > 5 * 86400:
                    f.unlink()
            except OSError:
                pass

    def put(self, data, suffix):
        name = hashlib.sha256(data).hexdigest()[:24] + suffix
        to = self.folder / name
        if to.exists():
            os.utime(to)
        else:
            fresh = self.folder / f".{name}.{os.getpid()}"
            fresh.write_bytes(data)
            os.replace(fresh, to)
        return "store/" + name


# ---- the job --------------------------------------------------------------------------------------------------------------------

def kiln_source():
    """Kiln's files that the job needs, from the commit: whatever that clone has checked out stays as it is."""
    to = CACHE / f"kiln-{KILN_COMMIT}"
    if to.is_dir():
        return to
    if not KILN_REPO.is_dir():
        raise Wrong(f"set KILN_REPO to a Kiln clone that has commit {KILN_COMMIT}")
    fresh = Path(tempfile.mkdtemp(dir=CACHE, prefix="kiln-"))
    tar = git(KILN_REPO, "archive", KILN_COMMIT, "native/services/vfx", "native/third_party", "tools/vfxcook", "tools/kfc")
    subprocess.run(["tar", "xf", "-", "-C", str(fresh)], input=tar, check=True)
    try:
        os.rename(fresh, to)
    except OSError:
        shutil.rmtree(fresh)
    return to


def preview_copy():
    """The previewer as it is now, in a folder that only ever holds whole files."""
    if not (PREVIEW / "stage.py").is_file():
        raise Wrong(f"set VFX_PREVIEW to More Spells' tools/vfx-preview (not at {PREVIEW})")
    to = CACHE / "preview"
    for src in PREVIEW.rglob("*"):
        if not src.is_file() or "__pycache__" in src.parts:
            continue
        dst = to / src.relative_to(PREVIEW)
        dst.parent.mkdir(parents=True, exist_ok=True)
        if not dst.exists() or dst.read_bytes() != src.read_bytes():
            fresh = dst.with_name(f".{dst.name}.{os.getpid()}")
            shutil.copy2(src, fresh)
            os.replace(fresh, dst)
    return to


def job_repo():
    """The job runner wants a Git worktree. Ours holds nothing: what the job needs goes with --send, so a half-written file in
    this checkout never gets in the way. Its name is the name of the kept folder on the film machine."""
    repo = CACHE / "vfx-film"
    with open(CACHE / "repo.lock", "w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        if not (repo / ".git").is_dir():
            repo.mkdir(exist_ok=True)
            (repo / "README").write_text("The empty checkout under which tools/film.py runs its jobs.\n")
            for args in (["init", "-q"], ["add", "README"], ["-c", "user.name=film", "-c", "user.email=film@localhost", "commit", "-q", "-m", "empty"]):
                git(repo, *args)
    return repo


def send_and_run(job, store):
    """The job on the film machine; tries again while it is busy or away. Returns (folder with the results or None, exit code)."""
    folder = CACHE / "jobs" / job["id"]
    folder.mkdir(parents=True)
    for name in ("film_job.py", "film_render.py", "film_sheets.py"):
        shutil.copy(TOOLS / name, folder / name)
    # the measuring tool as committed, so that a half-written one does no harm
    (folder / "measure.py").write_bytes(git(ROOT, "show", "HEAD:tools/measure.py"))
    (folder / "job.json").write_text(json.dumps(job))
    results = CACHE / "results" / job["id"]
    log = CACHE / "logs" / f"{job['id']}.log"
    log.parent.mkdir(exist_ok=True)
    cmd = [RUN, "exec", str(job_repo()), "--need", "mac-gpu",
           "--send", f"{kiln_source()}:kiln", "--send", f"{preview_copy()}:preview", "--send", f"{store.folder}:store",
           "--send", f"{folder}:jobs/{job['id']}", "--result", f"@out/films:{results}", "--",
           "bash", "-c", f'cd "$KILN_KEEP" && python3 -I -B jobs/{job["id"]}/film_job.py jobs/{job["id"]}/job.json']
    began, rc, over = time.time(), 1, threading.Event()

    def waiting():          # one film job runs at a time: say that this one is still in line
        while not over.wait(300):
            print(f"film: still waiting or filming after {(time.time() - began) / 60:.0f} min", flush=True)
    threading.Thread(target=waiting, daemon=True).start()
    try:
        while True:
            with open(log, "a") as out:
                p = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace")
                try:
                    for line in p.stdout:
                        out.write(line)
                        if "film:" in line or "waiting for" in line or "Error" in line:
                            print(line.rstrip(), flush=True)
                    rc = p.wait()
                finally:
                    if p.poll() is None:
                        p.terminate()
            if (results / "report.json").exists():
                return results, rc
            if rc not in (3, 4, 255) or time.time() - began > 2400:
                print("".join(log.read_text(errors="replace").splitlines(True)[-30:]), file=sys.stderr)
                return None, rc
            wait = 60 if rc == 4 else 10
            print(f"film: the job did not get through (rc {rc}: the film machine is away or busy); again in {wait} s", flush=True)
            time.sleep(wait)
    finally:
        over.set()
        shutil.rmtree(folder, ignore_errors=True)
        print(f"film: the whole log: {log}", flush=True)
        for old in (CACHE / "logs").glob("*.*"):
            if time.time() - old.stat().st_mtime > 3 * 86400:
                old.unlink(missing_ok=True)


def collect(results, out):
    """Everything the job made goes into --out, one whole file at a time."""
    for f in sorted(results.rglob("*")):
        if not f.is_file() or f.name == "report.json":
            continue
        to = out / f.relative_to(results)
        to.parent.mkdir(parents=True, exist_ok=True)
        fresh = to.with_name(f".{to.name}.{os.getpid()}")
        shutil.copyfile(f, fresh)
        os.replace(fresh, to)


def stored_cut(folders, name):
    """Where the plain loop on black of a films folder was cut: [pictures before the film (None: not noted), pictures in it]."""
    def read(path):
        try:
            return json.loads(path.read_text())
        except (OSError, ValueError):
            return {}
    for folder in folders:
        shots = read(folder / "cameras.json")
        for tail in ("-black", "-white"):
            cut = shots.get(name + tail, {}).get("cut")
            if cut:
                return cut
        seen = read(folder / "films.json").get(name, {})
        if seen.get("loop") and seen.get("seconds"):        # a film from before the cut was noted: its length is
            return [None, round(seen["seconds"] * FPS)]
    return None


def note_cameras(out, file, entries):
    """films.json: what the camera of each black film saw. cameras.json: how each film was taken, for tools/measure.py.
    Others may be writing them at the same time."""
    out.mkdir(parents=True, exist_ok=True)
    with open(out / f".{file}.lock", "w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        path = out / file
        have = json.loads(path.read_text()) if path.exists() else {}
        have.update(entries)
        fresh = out / f".{file}.{os.getpid()}"
        fresh.write_text("{\n" + ",\n".join(f"  {json.dumps(k)}: {json.dumps(v)}" for k, v in sorted(have.items())) + "\n}\n")
        os.replace(fresh, path)


def options(argv):
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("effects", nargs="*")
    a.add_argument("--family", help="cast, bolt, hit, ..., or one of the sets: things, sky, ground1, ground2")
    a.add_argument("--all", action="store_true")
    a.add_argument("--adjust", action="append", default=[], help="one film more with these words; 'plain' for none; 'name: words' names it")
    a.add_argument("--probe", action="store_true", help="the standard set of adjustments")
    a.add_argument("--same-as", metavar="COMMIT", help="is it still the picture it was in that commit?")
    a.add_argument("--view", default="near")
    a.add_argument("--sky")
    a.add_argument("--size")
    a.add_argument("--out")
    a.add_argument("--sheet", action="store_true")
    a.add_argument("--strip", action="store_true")
    a.add_argument("--on", choices=("being", "ground"), help="where a sequence is played; without it: on a being when it has an aura, orb or cast")
    a.add_argument("--dry-run", action="store_true")
    a.add_argument("--workers", type=int, help=argparse.SUPPRESS)
    return a.parse_args(argv)


def plan(o, stages, store):
    """The job: the effects, the films and the sheets."""
    lib = Library()
    names = wanted(o, stages, lib)
    views = o.view.split(",")
    skies = (o.sky or ("day,night" if o.same_as else "day")).split(",")
    for v in views:
        if v not in VIEWS:
            raise Wrong(f"--view {v}: there are {', '.join(VIEWS)}")
    for s in skies:
        if s not in SKIES:
            raise Wrong(f"--sky {s}: there are {', '.join(SKIES)}")
    size = None
    if o.size:
        m = re.fullmatch(r"(\d{2,4})x(\d{2,4})", o.size)
        if not m or int(m[1]) % 2 or int(m[2]) % 2:
            raise Wrong("--size is WIDTHxHEIGHT, both even")
        size = [int(m[1]), int(m[2])]
    banks, sequences = {"new": {}}, {"new": {}}
    missing, good = [], []

    def take(source, bank, name):
        """An effect or a sequence, as this source has it, into the job."""
        if source.is_sequence(name):
            sequences.setdefault(bank, {})[name] = sequence_entry(source, name, stages, banks.setdefault(bank, {}), store, o.on)
        elif name not in banks.setdefault(bank, {}):
            banks[bank][name] = effect_entry(source, name, stages, store)
    for name in names:
        try:
            take(lib, "new", name)
            good.append(name)
        except Wrong as e:
            missing.append(str(e))
    stamp = time.strftime("%m%d-%H%M%S")
    job = dict(id=f"{stamp}-{os.getpid()}", kiln_commit=KILN_COMMIT, banks=banks, sequences=sequences, films=[], sheets=[])
    if o.workers:
        job["workers"] = o.workers
    films = job["films"]

    def film(bank, name, label, words, changes, said, view, sky, **more):
        stem = name + ("" if label == "plain" else f"~{label}")
        if sky in ("black", "white"):
            stem, view = stem, "near"
        else:
            stem += f"-{view}" + ("-night" if sky == "night" else "")
        f = dict(id=f"f{len(films)}", bank=bank, effect=name, out=stem, look=words, sets=changes, view=view, sky="black" if sky == "white" else sky,
                 size=size or ([480, 480] if sky in ("black", "white") else [480, 270] if o.same_as else [640, 360]),
                 label=" ".join(x for x in (name, "" if label == "plain" else f"~{label}", "" if sky in ("black", "white") else view, "" if sky == "day" else sky) if x),
                 row=said, **more)
        films.append(f)
        return f

    def burns(name):
        return name in banks["new"] and banks["new"][name]["info"]["fire"]

    if o.same_as:
        job["same"] = True
        old = Library(o.same_as)
        before = []
        for name in good:
            try:
                take(old, "old", name)
                before.append(name)
            except Wrong as e:
                missing.append(str(e))
        for name in before:
            # what burns has other layers under any tint that is not warm: they are compared too
            for label, words in [("plain", {})] + ([("pale", dict(tint=WHITE))] if burns(name) else []):
                for view in views:
                    for sky in skies:
                        if sky in ("black", "white"):
                            raise Wrong("--same-as compares day and night films")
                        key = f"{name}-{label}-{view}-{sky}"
                        film("old", name, label, words, [], "old", view, sky, temporary=True, frames_to=f"{key}-a.npz")
                        film("old", name, label, words, [], "old", view, sky, temporary=True, frames_to=f"{key}-b.npz")
                        film("new", name, label, words, [], "new", view, sky, temporary=True, compare=[f"{key}-a.npz", f"{key}-b.npz"])
        return job, missing

    texts = (PROBE if o.probe else []) + o.adjust or ["plain:"]
    looks = sorted((adjustment(t) for t in texts), key=lambda l: bool(l[1] or l[2]))       # plain first: the others take its cut
    labels = [l[0] for l in looks]
    if len(set(labels)) != len(labels):
        raise Wrong("two adjustments have the same name")
    as_made = {}
    for name in good:
        for label, words, changes, said in looks:
            if words == dict(tint=WHITE) and not changes and any(not l[1] and not l[2] for l in looks) and name in banks["new"] and not burns(name):
                as_made[label] = as_made.get(label, 0) + 1
                continue
            night = o.probe and label in PROBE_AT_NIGHT
            for sky in (["day"] + (["night"] if night else []) if o.probe else skies):
                if sky == "white" and "black" in skies:
                    continue
                for view in (views if sky in ("day", "night") else ["near"]):
                    more = {}
                    if sky in ("black", "white"):
                        more = dict(black="black" in skies, white="white" in skies)
                        if words and not changes and not MOVES & set(words):
                            more["take"] = True
                    if o.probe:
                        more["quick"] = True
                    keep = 8 if o.strip else 6 if o.probe and o.sheet else 1 if o.sheet else 0
                    film("new", name, label, words, changes, said, view, sky, keep=keep, **more)
    for label, n in as_made.items():
        print(f"film: ~{label} is left out for {n} effects: white is how they are made, so it is their plain film", flush=True)
    if o.sheet and films:
        if o.probe:
            for name in good:
                for sky, tail in (("day", ""), ("night", "-night")):
                    cells = [f["id"] for f in films if f["effect"] == name and f["sky"] == sky and f["view"] == views[0]]
                    job["sheets"].append(dict(out=f"{name}-probe{tail}.jpg", kind="rows", title=f"{name}, {sky}: a row per adjustment, moments left to right", cells=cells, moments=6))
        else:
            groups = {}
            for f in films:
                groups.setdefault(f["effect"].split("-")[0] if o.family or o.all else "", []).append(f["id"])
            for family, cells in groups.items():
                first = family or (names[0] if len(names) == 1 else f"{names[0]}+{len(names) - 1}")
                tag = f"{first}-{'-'.join(s for s in skies)}" + ("-adjusted" if o.adjust else "")
                job["sheets"].append(dict(out=f"sheets/{tag}{'' if o.family or o.all else '-' + stamp}.jpg", kind="best", title=tag, cells=cells))
    if o.strip:
        for f in films:
            job["sheets"].append(dict(out=f"{f['out']}{'' if f['sky'] != 'black' else '-black'}-strip.jpg", kind="strip", title=f["label"] + "  " + f["row"], cells=[f["id"]], moments=8))
    return job, missing


def main(argv=None):
    for number in (signal.SIGTERM, signal.SIGHUP):      # a call that is stopped takes its queued job with it
        signal.signal(number, lambda n, _: sys.exit(128 + n))
    o = options(argv)
    CACHE.mkdir(parents=True, exist_ok=True)
    stages = json.loads((TOOLS / "stages.json").read_text())
    try:
        if o.probe and o.same_as:
            raise Wrong("--probe and --same-as are two calls")
        store = Store(CACHE / "store")
        job, missing = plan(o, stages, store)
        for text in missing:
            print(f"film: {text}", flush=True)
        if not job["films"]:
            raise Wrong("nothing to film")
        out = Path(o.out).resolve() if o.out else FILMS / "probe" if o.probe else FILMS / "same" if o.same_as else FILMS
        for f in job["films"]:
            if f.get("take"):       # the plain film of this job comes first; without one, the one that is there
                f["cut"] = stored_cut([out, FILMS], f["effect"])
        if o.dry_run:
            for f in job["films"]:
                print(f["out"], f["sky"], f["size"], json.dumps(f["look"]) if f["look"] else "", f"cut {f['cut']}" if f.get("cut") else "")
            print(f"{len(job['films'])} films of {len({f['effect'] for f in job['films']})} effects -> {out}")
            return 0
        if not RUN:
            raise Wrong("set KILN_RUN to the job runner that films (see the top of this file)")
        print(f"film: {len(job['films'])} films of {len({f['effect'] for f in job['films']})} effects", flush=True)
        results, rc = send_and_run(job, store)
    except Wrong as e:
        print(f"film: {e}", file=sys.stderr)
        return 2
    if results is None:
        print(f"film: nothing came back (rc {rc})", file=sys.stderr)
        return 4 if rc == 4 else 1
    report = json.loads((results / "report.json").read_text())
    shutil.copyfile(results / "report.json", CACHE / "logs" / f"{job['id']}.report.json")
    collect(results, out)
    shutil.rmtree(results, ignore_errors=True)
    films, got = {f["id"]: f for f in job["films"]}, report["films"]
    failed = [f"{films[i]['out']}: {r.get('error', '?')}" for i, r in got.items() if not r.get("ok")]
    cameras = {films[i]["effect"]: r["black"] for i, r in got.items() if r.get("black") and not films[i]["look"] and not films[i]["sets"]}
    if cameras:
        note_cameras(out, "films.json", cameras)
    shots = {name: shot for r in got.values() for name, shot in r.get("cameras", {}).items()}
    if shots:
        note_cameras(out, "cameras.json", shots)
    different = []
    if o.same_as:
        for name in sorted({f["effect"] for f in job["films"]}):
            mine = [(films[i], r) for i, r in got.items() if films[i]["effect"] == name and films[i]["bank"] == "new"]
            if any(not r.get("ok") for _, r in mine):
                continue
            worst = max(mine, key=lambda m: (not m[1]["same"], m[1]["largest"]))
            f, r = worst
            seen = ", ".join(sorted({f"{m[0]['view']} {m[0]['sky']}" for m in mine}))
            if r["same"]:
                print(f"{name}: same (largest difference of a pixel {r['largest']}, two films of the old file differ by {r['noise']}; {seen})")
            else:
                different.append(name)
                extra = f"; {r['note']}" if r.get("note") else ""
                print(f"{name}: different (largest difference of a pixel {r['largest']} at {r['at']:.2f} s, {f['label']}, "
                      f"up to {100 * r['share']:.2f} % of the picture; two films of the old file differ by {r['noise']}{extra})")
                print(f"    old, new, difference: {out / 'same' / (f['out'] + '-diff.jpg')}")
    empty = [films[i]["out"] for i, r in got.items() if r.get("empty")]
    if empty:
        print(f"film: nothing to see in: {', '.join(empty)}")
    big = [f"{films[i]['out']} {max(r.get('bytes', 0), r.get('white_bytes', 0)) // 1000} KB" for i, r in got.items()
           if films[i]["sky"] == "black" and max(r.get("bytes", 0), r.get("white_bytes", 0)) > 400_000]
    if big:
        print(f"film: over 400 KB: {', '.join(big)}")
    for text in failed + list(report.get("bad", {}).values()):
        print(f"film: MISSING {text}")
    good = sum(1 for r in got.values() if r.get("ok"))
    print(f"film: {good} of {len(job['films'])} films in {report['took']:.0f} s" + ("" if o.same_as else f" -> {out}"))
    for sheet in report.get("sheets", []):
        print(f"film: sheet {out / sheet}")
    return 1 if failed or missing or different or len(got) < len(job["films"]) else 0


if __name__ == "__main__":
    sys.exit(main())
