# SPDX-License-Identifier: MIT
"""The contract's members, written into mod/kiln.mod.json ("provides") and examples/contract/kiln.mod.json ("uses").

  python3 -I tools/both/manifest.py

A published member never changes its name, its fields or its answer. A new wish is a new member."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent


def field(name, kind, **more):
    return {"name": name, "type": kind, **more}


def record(*fields):
    return {"fields": list(fields)}


EFFECT, WHO, PLAY = field("effect", "text", maxBytes=4096), field("who", "u32"), field("play", "i32")
AT = [field(n, "f64") for n in ("x", "y", "z")]
TO = [field(n, "f64") for n in ("toX", "toY", "toZ")]
MEANING = record(field("where", "text", maxBytes=64), field("tag", "text", maxBytes=64))
LIST = {"type": "text", "maxBytes": 16384}

MEMBERS = {     # name: takes, gives, what the answer is
    "play": (record(EFFECT, *AT), "i32", "playNumber"),
    "playOn": (record(EFFECT, WHO), "i32", "playNumber"),
    "line": (record(EFFECT, *AT, *TO), "i32", "playNumber"),
    "lineFrom": (record(EFFECT, WHO, *TO), "i32", "playNumber"),
    "between": (record(EFFECT, WHO, field("whom", "u32")), "i32", "playNumber"),
    "change": (record(PLAY, field("change", "text", maxBytes=1024)), "bool", "stillPlaying"),
    "move": (record(PLAY, *AT), "bool", "moved"),
    "moveLine": (record(PLAY, *AT, *TO), "bool", "moved"),
    "stop": (record(PLAY, field("fade", "i32")), "bool", "stopped"),
    "see": (record(PLAY, WHO, field("sees", "bool")), "bool", "stillPlaying"),
    "playing": ("i32", "bool", "stillPlaying"),
    "find": (MEANING, LIST, "effectNames"),
    "pick": (MEANING, {"type": "text", "maxBytes": 1024}, "effectText"),
    "info": ({"type": "text", "maxBytes": 256}, LIST, "json"),
}
SERVER_ONLY = {"see"}
EXAMPLE = ("client.play", "server.change", "server.lineFrom", "server.pick", "server.play", "server.playOn", "server.stop")


def member(name, used=False):
    role, leaf = name.split(".")
    takes, gives, units = MEMBERS[leaf]
    head = {"id": f"{MOD['id']}:{name}", "major": 1, "range": "^1.0"} if used else {"name": name, "version": "1.0.0"}
    return {**head, "kind": "call", "role": "authority" if role == "server" else "client", "thread": role + "Tick", "scope": "world",
            "effect": "query", "input": takes, "output": gives, "units": units}


def text(value, indent=0):
    """JSON with short things on one line."""
    flat = json.dumps(value)
    if len(flat) < 150 - indent or not isinstance(value, (dict, list)):
        return flat
    pad, end = " " * (indent + 2), " " * indent
    if isinstance(value, dict):
        return "{\n" + ",\n".join(f"{pad}{json.dumps(k)}: {text(v, indent + 2)}" for k, v in value.items()) + f"\n{end}}}"
    return "[\n" + ",\n".join(pad + text(v, indent + 2) for v in value) + f"\n{end}]"


MOD = json.loads((ROOT / "mod/kiln.mod.json").read_text())
names = sorted(f"{role}.{leaf}" for role in ("server", "client") for leaf in MEMBERS if role == "server" or leaf not in SERVER_ONLY)
for path, key, members in (("mod/kiln.mod.json", "provides", [member(n) for n in names]), ("examples/contract/kiln.mod.json", "uses", [member(n, True) for n in EXAMPLE])):
    manifest = json.loads((ROOT / path).read_text())
    manifest["libraries"][key] = members
    (ROOT / path).write_text(text(manifest) + "\n")
print(len(names), "members")
