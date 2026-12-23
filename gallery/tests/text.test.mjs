// SPDX-License-Identifier: MIT
// node --test gallery/tests/text.test.mjs : what a modder copies, and the address
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
const m = { exports: {} };
new Function("module", readFileSync(new URL("../src/text.js", import.meta.url), "utf8"))(m);
const { step, parseStep, line, blockText, copies, toHash, fromHash, useTints, onLine, tidy, wears, given } = m.exports;
const KINDS = { hit: { seconds: 1, where: "hit" }, wave: { seconds: 1, where: "wave" }, aura: { seconds: 0, where: "aura" }, bolt: { seconds: 0, where: "bolt" }, cast: { seconds: 1, where: "cast" }, beam: { seconds: 1, where: "beam", line: true } };
const kindOf = name => KINDS[name.split("-")[0]];
useTints({ fire: "#ff7a2e", frost: "#8fd9ff", gold: "#ffd34d", white: "#ffffff" });
const lib = { id: "glimmerfx", space: "Glimmerfx" }, once = { seconds: 1, where: "hit" }, loop = { seconds: 0, where: "aura" };
const texts = (steps, info) => Object.fromEntries(copies(steps, () => info, lib).map(c => [c.id, c.text?.replace(/\s+/g, " ") ?? null]));

test("a step and its line are the same thing", () => {
  for (const text of ["hit-star tint=#ffd080 size=0.8 up=1.3 at=500", "hit-star tint=frost ahead=-2 for=900 yaw=30 slot=HandL", "hit-star along=0.5 at=100", "aura-motes along=0"]) assert.equal(line(parseStep(text)), text);
  assert.equal(parseStep("hit-star tint=frost").tint, "#8fd9ff");
  assert.equal(line(parseStep("hit-star size=-1 speed=abc nonsense=3 tint=red\" yaw=\"")), "hit-star");
});
test("block files", () => {
  assert.equal(blockText(step("hit-star"), once, lib), '"vfx": { "name": "glimmerfx:hit-star" }');
  const all = blockText(step("hit-star", { tint: "#40a0ff", size: 2, speed: .5, brightness: 1.5, count: .7 }), once, lib);
  assert.deepEqual(JSON.parse(`{${all}}`), { vfx: { name: "glimmerfx:hit-star", tint: "#40a0ff", size: 2, parameters: { speed: .5, brightness: 1.5, count: .7 } } });
  assert.ok(all.split("\n").length <= 4, all);
  assert.deepEqual(JSON.parse(`{${blockText(step("hit-star", { up: 1.2 }), once, lib)}}`), { vfx: { name: "glimmerfx:hit-star", offset: [0, 1.2, 0] } });
});
test("a slowed loop keeps its density in a block file, as the library does it", () => {
  assert.match(blockText(step("aura-motes", { speed: .7 }), loop, lib), /"speed": 0.7, "count": 0.7/);
  assert.match(blockText(step("aura-motes", { speed: .2 }), loop, lib), /"speed": 0.2, "count": 0.2/);
  assert.match(blockText(step("aura-motes", { speed: 2, count: .7 }), loop, lib), /"speed": 2, "count": 1.4/);
  // the loops that keep their count are the library's own list
  const steady = readFileSync(new URL("../../mod/src/Show.cs", import.meta.url), "utf8").match(/ Steady = \[([^\]]*)\]/)[1].match(/[\w-]+/g);
  assert.ok(steady.length > 0);
  for (const name of steady) assert.doesNotMatch(blockText(step(name, { speed: .5 }), loop, lib), /count/, name);
  const page = readFileSync(new URL("../src/text.js", import.meta.url), "utf8").match(/ STEADY = \[([^\]]*)\]/)[1].match(/[\w-]+/g);
  assert.deepEqual(page, steady);
  assert.doesNotMatch(blockText(step("hit-star", { speed: .5 }), once, lib), /count/);
});
test("what burns has the colours of fire by itself", () => {
  // the page and the library name the same colour
  assert.match(readFileSync(new URL("../../mod/src/FxTint.cs", import.meta.url), "utf8"), /Add\("fire", 0xff7a2e\)/i);
  const burns = { ...once, fire: true }, flame = tint => step("hit-flame", { tint });
  assert.deepEqual([wears(flame(null), burns), wears(flame("#8fd9ff"), burns), wears(step("hit-star"), once)], ["#ff7a2e", "#8fd9ff", "#ffffff"]);
  assert.deepEqual([given("#ff7a2e", burns), given("#ffffff", burns), given("#ffffff", once), given("#ff7a2e", once)], [null, "#ffffff", null, "#ff7a2e"]);
  // the library knows it, Kiln does not
  assert.equal(texts([flame(null)], burns).csharp, 'Fx.Play("hit-flame", at);');
  assert.equal(texts([flame("#ffffff")], burns).csharp, 'Fx.Play("hit-flame tint=white", at);');
  assert.equal(blockText(flame(null), burns, lib), '"vfx": { "name": "glimmerfx:hit-flame",\n         "tint": "#ff7a2e" }');
  assert.equal(blockText(flame("#ffffff"), burns, lib), '"vfx": { "name": "glimmerfx:hit-flame" }');
  // a sequence with a fire in it, as made and all in the colour of fire
  const parts = [parseStep("hit-star tint=gold"), parseStep("hit-flame at=100")], info = name => name === "hit-flame" ? burns : once;
  const of = steps => copies(steps, info, lib, { name: "hearth", parts })[1].text;
  assert.equal(of(parts), 'Fx.Play("hearth", at);');
  assert.equal(of([{ ...parts[0], tint: "#ff7a2e" }, parts[1]]), 'Fx.Play("hearth tint=fire", at);');
  assert.match(of([{ ...parts[0], tint: null }, parts[1]]), /^Fx\.Add\(/);
});
test("every kind is played the way it is meant", () => {
  assert.deepEqual(texts([step("hit-star", { tint: "#8fd9ff", size: 2 })], once), { block: '"vfx": { "name": "glimmerfx:hit-star", "tint": "#8fd9ff", "size": 2 }', csharp: 'Fx.Play("hit-star tint=frost size=2", at);', contract: 'var play = Context.Libraries.Bind(Kiln.Contracts.Glimmerfx.Server.Play); play.TryCall(Context.Libraries.World, ("hit-star tint=frost size=2", at.X, at.Y, at.Z));', fx: "/fx hit-star tint=frost size=2" });
  assert.equal(texts([step("aura-motes")], loop).csharp, 'Fx.Play("aura-motes", who);');
  assert.equal(texts([step("beam-ray")], { seconds: 1, line: true, where: "beam" }).csharp, 'Fx.Line("beam-ray", from, to);');
  assert.equal(texts([step("bolt-star")], { seconds: 0, where: "bolt" }).fx, "/fx bolt-star line fly=20");
});
test("a sequence", () => {
  const of = texts([parseStep("hit-star up=1.3 tint=gold"), parseStep("wave-light at=300")], once);
  assert.equal(of.csharp, 'Fx.Add("my-mod:my-effect", "hit-star tint=gold up=1.3", "wave-light at=300"); Fx.Play("my-mod:my-effect", at);');
  assert.equal(of.fx, "/fx hit-star tint=gold up=1.3; wave-light at=300");
  assert.equal(of.block, null);
  const called = (...lines) => Object.fromEntries(copies(lines.map(parseStep), n => KINDS[n.split("-")[0]], lib).map(c => [c.id, c.text]));
  assert.match(called("aura-motes for=900", "hit-star at=200").csharp, /Fx\.Play\("my-mod:my-effect", who\);$/);
  assert.equal(called("aura-motes for=900", "hit-star at=200").fx, "/fx aura-motes for=900; hit-star at=200 on me");
  assert.match(called("bolt-star", "wave-light").csharp, /"bolt-star fly=20",\n    "wave-light"\);\nFx\.Line\("my-mod:my-effect", from, to\);$/);
});
test("a sequence with a beam goes from one point to another", () => {
  const lance = () => ["cast-star tint=#ffd070 size=0.8", "beam-ray at=120 tint=#ffb84d size=1.15", "hit-star along=1 at=180 tint=#ffe08a size=0.7"].map(parseStep);
  const of = (steps, ...more) => Object.fromEntries(copies(steps, kindOf, lib, ...more).map(c => [c.id, c.text]));
  assert.equal(onLine(lance(), kindOf), true);
  // as the library made it: its name says it all
  const whole = { name: "solar-lance", parts: lance() }, tinted = tint => lance().map(s => ({ ...s, tint }));
  const made = of(lance(), whole);
  assert.equal(made.csharp, 'Fx.Line("solar-lance", from, to);');
  assert.match(made.contract, /Server\.Line\);\n[^]*\("solar-lance", from\.X, from\.Y, from\.Z, to\.X, to\.Y, to\.Z\)\);$/);
  assert.equal(made.fx, "/fx solar-lance line");
  // one tint for all of it: the library lays it on the whole sequence, white too
  assert.equal(of(tinted("#8fd9ff"), whole).csharp, 'Fx.Line("solar-lance tint=frost", from, to);');
  assert.match(of(tinted("#8fd9ff"), whole).contract, /\("solar-lance tint=frost", from\.X/);
  assert.equal(of(tinted("#123456"), whole).fx, "/fx solar-lance tint=#123456 line");
  assert.equal(of(tinted(null), whole).csharp, 'Fx.Line("solar-lance tint=white", from, to);');
  // changed: all its parts, still along a line
  const own = of(lance().map((s, i) => i ? s : { ...s, tint: "#ffd071" }), whole);
  assert.match(own.csharp, /"hit-star tint=#ffe08a size=0\.7 along=1 at=180"\);\nFx\.Line\("my-mod:my-effect", from, to\);$/);
  assert.match(copies(tinted("#8fd9ff").with(0, lance()[0]), kindOf, lib, whole)[1].where, /own version\. The library has it too, as it was made: Fx\.Line\("solar-lance", from, to\)/);
  assert.equal(own.fx, "/fx cast-star tint=#ffd071 size=0.8; beam-ray tint=#ffb84d size=1.15 at=120; hit-star tint=#ffe08a size=0.7 along=1 at=180 line");
  // without the beam there is no line to stand on
  const rest = lance().filter(s => s.name !== "beam-ray");
  assert.doesNotMatch(of(rest).csharp, /along|Fx\.Line/);
  assert.equal(rest[1].along, 1);                               // what is copied does not change the steps themselves
  assert.equal(tidy(rest, kindOf)[1].along, undefined);
  assert.equal(tidy([parseStep("beam-ray along=1"), parseStep("hit-star along=0.5")], kindOf).map(line).join("; "), "beam-ray; hit-star along=0.5");
  assert.equal(line(parseStep("hit-star along=7")), "hit-star along=1");
  // a bolt with a place on the line stands there; without one it flies
  assert.match(of([parseStep("beam-ray"), parseStep("bolt-star along=0"), parseStep("bolt-star")]).fx, /bolt-star along=0; bolt-star fly=20 line$/);
});
test("the address goes there and back", () => {
  const steps = [parseStep("hit-star tint=frost size=1.5"), parseStep("wave-light tint=#123456 at=300")], hash = toHash(steps, { q: "ice & snow", where: "" });
  assert.equal(hash, "#hit-star~tint=frost~size=1.5,wave-light~tint=123456~at=300&q=ice%20%26%20snow");
  assert.deepEqual(fromHash(hash), { steps, filter: { q: "ice & snow" } });
  assert.equal(toHash(null, { q: "" }), "");
  assert.deepEqual(fromHash("#%E0%A4%A&q=%"), { steps: [step("%E0%A4%A")], filter: {} });
});
