# SPDX-License-Identifier: MIT
"""The half of film.py that runs on the film machine: `python3 -I -B jobs/ID/film_job.py jobs/ID/job.json`, in the job's kept folder.

It builds the previewer and Kiln's cooker once, cooks the effects that the job names (kept while nothing changes), films them in a
few processes side by side and writes films, stills, sheets and report.json to $KILN_OUT/films. The previewer (preview/, from
More Spells' tools/vfx-preview) draws exactly as the game's shaders do; this file only sets the stage, plays the effect and cuts
the film. Kiln's source is in kiln/, the files of the effects in store/."""
import hashlib
import json
import math
import os
import shutil
import subprocess
import sys
import time
import traceback
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

KEEP = Path.cwd()
FPS = 30
START = 0.1             # when a play begins, seconds into the film
LOOP_RUN = 3.0          # how long an effect that runs until stopped is let run before it is stopped
CAP = 18.0              # no film is longer
BLACK_BYTES = 400_000   # the page's limit for each film on black and on white


def say(*words):
    print("film:", *words, flush=True)


def run(cmd, **more):
    r = subprocess.run(cmd, capture_output=True, text=True, **more)
    if r.returncode:
        raise RuntimeError(f"{' '.join(map(str, cmd[:6]))}: rc {r.returncode}\n{(r.stdout + r.stderr)[-3000:]}")
    return r.stdout


def sha(*parts):
    h = hashlib.sha256()
    for p in parts:
        h.update(p if isinstance(p, bytes) else str(p).encode())
        h.update(b"\0")
    return h.hexdigest()[:20]


# ---- what has to be there before a film can be made -----------------------------------------------------------------------------

def python():
    """A Python with NumPy and Pillow, kept between jobs."""
    venv = KEEP / "venv"
    exe = venv / "bin/python"
    if not exe.exists() or subprocess.run([exe, "-I", "-B", "-c", "import numpy, PIL"], capture_output=True).returncode:
        say("making the Python environment")
        run(["python3", "-m", "venv", "--clear", "--system-site-packages", str(venv)])
        run([str(exe), "-I", "-m", "pip", "install", "--disable-pip-version-check", "--no-cache-dir", "-q", "numpy", "pillow"])
    return str(exe)


def library(job):
    """libvfxgpu, which simulates and draws: the previewer's own build.sh."""
    out = KEEP / "build" / job["kiln_commit"]
    env = dict(os.environ, KILN_SRC=str(KEEP / "kiln"), KILN_OUT=str(out))
    run(["bash", str(KEEP / "preview/build.sh")], env=env)
    return out


def cooker(job):
    """kiln-vfxcook from Kiln's own source."""
    out = KEEP / "cooker" / job["kiln_commit"]
    exe = out / "kiln-vfxcook"
    if exe.exists():
        return exe
    say("building Kiln's cooker (once for this Kiln version)")
    began = time.time()
    src = KEEP / "kiln"
    cook, third = src / "native/services/vfx/cook", src / "native/third_party"
    sources = [src / "tools/vfxcook/native/src/main.cpp", *sorted(cook.glob("*.cpp")), third / "bc7enc/bc7enc.cpp", third / "bc7enc/rgbcx.cpp"]
    (out / "obj").mkdir(parents=True, exist_ok=True)

    def compile_(s):
        o = out / "obj" / (s.stem + ".o")
        run(["clang++", "-std=c++23", "-O2", "-ffp-contract=off", "-fno-fast-math", "-w", f"-I{cook}", f"-I{third}", "-c", str(s), "-o", str(o)])
        return str(o)

    with ThreadPoolExecutor(8) as pool:
        objects = list(pool.map(compile_, sources))
    run(["clang++", *objects, "-o", str(exe) + ".new"])
    os.replace(str(exe) + ".new", exe)
    say(f"cooker built in {time.time() - began:.0f} s")
    return exe


def cook(job, exe, effects):
    """One cooked folder for these effects; the same effects with the same files are cooked once and kept."""
    key = sha(job["kiln_commit"], json.dumps({n: [e["block"], e["files"]] for n, e in sorted(effects.items())}, sort_keys=True))
    done = KEEP / "cooked" / key
    if (done / "report.json").exists():
        os.utime(done)
        return done, {}
    began = time.time()
    work = KEEP / "tmp" / f"cook-{key}-{os.getpid()}"
    shutil.rmtree(work, ignore_errors=True)
    mod = work / "mod"
    (mod / "blocks").mkdir(parents=True)
    (mod / "kiln.mod.json").write_text(json.dumps(dict(id="glimmerfx", name="film", version="1.0.0", side="both", clients="mod")))
    bad, shaders = {}, {}
    for name, e in effects.items():
        shutil.copyfile(KEEP / e["block"], mod / "blocks" / f"{name}.json")
        for path, stored in e["files"].items():
            to = mod / path
            to.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(KEEP / stored, to)
            if path.endswith(".hlsl"):
                shaders[path] = stored
    # shader modules, compiled once for the same source (an include beside them counts too)
    together = sha(job["kiln_commit"], json.dumps(shaders, sort_keys=True))
    spv = KEEP / "spv" / together
    if not spv.exists() and shaders:
        log = work / "shader.log"
        r = subprocess.run([str(exe), "shader", "build", "--mod", str(mod)], capture_output=True, text=True, env=dict(os.environ, KILN_SRC=str(KEEP / "kiln")))
        log.write_text(r.stdout + r.stderr)
        if r.returncode:
            say("shader build failed:\n" + (r.stdout + r.stderr)[-4000:])
        built = sorted((mod / "shaders/build").glob("*.spv"))
        (KEEP / "spv").mkdir(exist_ok=True)
        fresh = KEEP / "tmp" / f"spv-{together}-{os.getpid()}"
        fresh.mkdir(parents=True, exist_ok=True)
        for f in built:
            shutil.copyfile(f, fresh / f.name)
        if r.returncode == 0:
            shutil.rmtree(spv, ignore_errors=True)
            os.replace(fresh, spv)
    elif spv.exists():
        (mod / "shaders/build").mkdir(parents=True, exist_ok=True)
        for f in spv.glob("*.spv"):
            shutil.copyfile(f, mod / "shaders/build" / f.name)
        os.utime(spv)
    out = work / "cooked"
    (KEEP / "texcache").mkdir(exist_ok=True)
    r = subprocess.run([str(exe), "cook", "--mod", str(mod), "--out", str(out), "--cache", str(KEEP / "texcache")], capture_output=True, text=True,
                       env=dict(os.environ, KILN_SRC=str(KEEP / "kiln")))
    text = r.stdout + r.stderr
    if not (out / "report.json").exists():
        raise RuntimeError("the cook failed:\n" + text[-4000:])
    cooked = {b["name"] for b in json.loads((out / "report.json").read_text())["blocks"] if b.get("guid")}
    for name in effects:
        if name not in cooked:
            why = [line.strip() for line in text.splitlines() if name in line]
            bad[name] = "Kiln's cooker left it out: " + " | ".join(why[-4:])[:600]
            say(f"{name}: {bad[name]}")
    if not bad:
        (KEEP / "cooked").mkdir(exist_ok=True)
        shutil.rmtree(done, ignore_errors=True)
        os.replace(out, done)
        shutil.rmtree(work, ignore_errors=True)
        out = done
    say(f"cooked {len(effects) - len(bad)} effects in {time.time() - began:.1f} s")
    return out, bad


def clean():
    """Old jobs and cooks go, so that the kept folder stays small."""
    now = time.time()
    for folder, days, keep in (("cooked", 3, 12), ("spv", 7, 30), ("jobs", 1, 200), ("tmp", 0.25, 100)):
        entries = sorted((KEEP / folder).glob("*"), key=lambda p: -p.stat().st_mtime)
        for i, p in enumerate(entries):
            if i >= keep or now - p.stat().st_mtime > days * 86400:
                shutil.rmtree(p, ignore_errors=True) if p.is_dir() else p.unlink(missing_ok=True)


# ---- the job -------------------------------------------------------------------------------------------------------------------

def main(job_path):
    began = time.time()
    job = json.loads(Path(job_path).read_text())
    exe_py = python()
    if Path(sys.prefix).resolve() != (KEEP / "venv").resolve():
        os.execv(exe_py, [exe_py, "-I", "-B", __file__, job_path])
    for tool in ("glslangValidator", "ffmpeg", "clang++"):
        if not shutil.which(tool):
            raise SystemExit(f"film: missing on the film machine: {tool}")
    out = Path(os.environ["KILN_OUT"]) / "films"
    out.mkdir(parents=True, exist_ok=True)
    (KEEP / "tmp").mkdir(exist_ok=True)
    clean()
    build = library(job)
    exe = cooker(job)
    banks, report = {}, dict(films={}, bad={})
    for bank, effects in job["banks"].items():
        folder, bad = cook(job, exe, effects)
        banks[bank] = str(folder)
        report["bad"].update({f"{bank}:{n}": why for n, why in bad.items()})
    work = KEEP / "tmp" / f"job-{job['id']}"
    shutil.rmtree(work, ignore_errors=True)
    work.mkdir(parents=True)

    def sequence(f):
        return job.get("sequences", {}).get(f["bank"], {}).get(f["effect"])

    def needs(f):
        """The effects a film plays."""
        return [s["effect"] for s in sequence(f)["steps"]] if sequence(f) else [f["effect"]]

    def usable(f):
        return not any(f"{f['bank']}:{n}" in report["bad"] for n in needs(f))

    def start(films, bank, name, extra=None):
        spec = dict(job=job_path, bank=bank, cooked=banks[bank], films=films, out=str(out), work=str(work), build=str(build), report=str(work / f"{name}.json"), **(extra or {}))
        (work / f"{name}-spec.json").write_text(json.dumps(spec))
        log = open(work / f"{name}.log", "w")
        return subprocess.Popen([sys.executable, "-I", "-B", __file__, "--worker", str(work / f"{name}-spec.json")], stdout=log, stderr=subprocess.STDOUT), work / f"{name}.log", spec

    def finish(workers):
        for p, log, spec in workers:
            rc = p.wait()
            text = log.read_text(errors="replace")
            for line in text.splitlines():
                if line.startswith("film:") or "Error" in line or "Traceback" in line:
                    print(line, flush=True)
            got = Path(spec["report"])
            if got.exists():
                report["films"].update(json.loads(got.read_text()))
            if rc:
                say(f"a render process ended with rc {rc}:\n{text[-3000:]}")

    films = [f for f in job["films"] if usable(f)]
    if job.get("same"):
        names = sorted({f["effect"] for f in films})
        for i in range(0, len(names), 6):       # in batches: the old pictures wait on disk for the new ones
            part = set(names[i:i + 6])
            for bank in ("old", "new"):
                some = [f for f in films if f["bank"] == bank and f["effect"] in part]
                if some:
                    finish([start(some, bank, f"same-{i}-{bank}")])
    else:
        # all films of one effect stay together: its camera is measured once
        groups = {}
        for f in films:
            groups.setdefault((f["bank"], f["effect"]), []).append(f)
        count = job.get("workers") or min(4, max(1, len(films) // 5), len(groups))
        parts = [[] for _ in range(max(count, 1))]
        for _, group in sorted(groups.items(), key=lambda g: -len(g[1]) * (1 + (sequence(g[1][0]) or job["banks"][g[0][0]][g[0][1]])["info"]["seconds"])):
            min(parts, key=len).extend(group)
        by_bank = [[start([f for f in part if f["bank"] == b], b, f"w{i}-{b}") for b in banks if any(f["bank"] == b for f in part)] for i, part in enumerate(parts)]
        finish([w for some in by_bank for w in some])
    for f in job["films"]:
        if f["id"] not in report["films"]:
            why = [report["bad"][f"{f['bank']}:{n}"] for n in needs(f) if f"{f['bank']}:{n}" in report["bad"]]
            report["films"][f["id"]] = dict(ok=False, error=why[0] if why else "no film came out")
    if job.get("sheets"):
        try:
            import film_sheets
            report["sheets"] = film_sheets.make(job, report, work, out)
        except Exception:
            report["bad"]["sheets"] = traceback.format_exc()[-1500:]
            say("sheets failed:\n" + report["bad"]["sheets"])
    report["took"] = round(time.time() - began, 1)
    (out / "report.json").write_text(json.dumps(report))
    good = sum(1 for r in report["films"].values() if r.get("ok"))
    say(f"{good} of {len(job['films'])} films in {report['took']:.0f} s")
    shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    if sys.argv[1] == "--worker":
        import film_render
        film_render.worker(sys.argv[2])
    else:
        main(sys.argv[1])
