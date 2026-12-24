// What the Effect Builder's page says about random plays with motions: its own export (the file and the words) and, at moments of each play, where
// every effect stands, how it is turned and what Kiln is told. tests/PageTests.cs plays the same in the library.
// tests/page-plays.json is 24 plays of seed 7 with 6 moments each; a larger one can take its place for a run.
//   node page-plays.mjs <the page's src/lib/effect-builder> <seed> <plays> <moments> <out.json>
import { readFileSync, writeFileSync } from 'node:fs';
import { registerHooks } from 'node:module';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

// neither of the two packages is used by what is asked here
const names = ['strToU8', 'strFromU8', 'zipSync', 'unzipSync', 'zlibSync', 'unzlibSync', 'deflateSync', 'inflateSync', 'parse', 'printParseErrorCode', 'Unzip', 'UnzipInflate', 'Inflate', 'Unzlib'];
const empty = `data:text/javascript,${encodeURIComponent(names.map((n) => `export const ${n} = () => { throw new Error('${n}'); };`).join('\n'))}`;
registerHooks({ resolve: (name, context, next) => (name === 'fflate' || name === 'jsonc-parser' ? { url: empty, shortCircuit: true } : next(name, context)) });

const [folder, seed, plays, moments, out] = process.argv.slice(2);
const at = (file) => import(pathToFileURL(join(resolve(folder), file)).href);
const { exportLibrary } = await at('model/export-library.ts');
const { addStep, newProject } = await at('model/project.ts');
const { EASES } = await at('model/keys.ts');
const rules = await at('engine/rules.ts');
const library = JSON.parse(readFileSync(join(resolve(folder), '../../../public/projects/kiln/effect-builder/library.json'), 'utf8'));

let state = Number(seed) >>> 0;
const random = () => {
  state = (state + 0x6d2b79f5) >>> 0;
  let t = Math.imul(state ^ (state >>> 15), 1 | state);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const chance = (p) => random() < p, pick = (list) => list[Math.floor(random() * list.length)];
const between = (low, high, digits = 2) => Number((low + (high - low) * random()).toFixed(digits));
const hex = () => `#${Math.floor(random() * 0x1000000).toString(16).padStart(6, '0')}`;

function keysOf(kind) {
  const long = pick([300, 1200, 4000, 60000]);
  const track = (to) => {
    const n = chance(0.1) ? 32 : 1 + Math.floor(random() * 7), times = new Set(chance(0.5) ? [0] : []);
    while (times.size < n) times.add(Math.round(random() * long));
    return [...times].sort((a, b) => a - b).map((t) => ({ at: t, to: to(), ease: pick(EASES) }));
  };
  const wide = chance(0.1) ? 64 : 4, turn = chance(0.1) ? 3600 : 180, keys = {};
  if (chance(0.7)) keys.place = track(() => [between(-wide, wide, 3), between(-wide, wide, 3), between(-wide, wide, 3)]);
  if (kind === 'on' && chance(0.5)) keys.turn = track(() => [between(-turn, turn, 1), between(-turn, turn, 1)]);
  for (const name of ['size', 'brightness', 'count']) if (chance(0.5)) keys[name] = track(() => (chance(0.1) ? 0 : chance(0.05) ? 16 : between(0, 3, 3)));
  if (chance(0.4)) keys.tint = track(hex);
  if (chance(0.5)) keys.curved = true;
  if (chance(0.4)) keys.loop = true;
  return keys;
}
const kindOf = (e) => (e.where === 'beam' ? 'line' : e.where === 'bolt' ? 'fly' : 'on');
// what sits in the hand stands elsewhere on the page's figure than on a player
const usable = library.effects.filter((e) => !(e.where === 'cast' && e.up === 1.3));
const by = { on: usable.filter((e) => kindOf(e) === 'on'), line: usable.filter((e) => kindOf(e) === 'line'), fly: usable.filter((e) => kindOf(e) === 'fly') };

const cases = [], round = (n) => Number(n.toPrecision(9));
const shown = (c) => Math.round(255 * (c <= 0.0031308 ? c * 12.92 : 1.055 * c ** (1 / 2.4) - 0.055));
const seenOf = (p, t) => Math.min(1, Math.max(0, Math.min(p.step.in > 0 ? t / (p.step.in / 1000) : 1, p.step.out > 0 ? (p.ends - t) / (p.step.out / 1000) : 1)));
while (cases.length < Number(plays)) {
  const kind = pick(['on', 'on', 'on', 'on', 'line', 'fly']), many = kind === 'on' && chance(0.3) ? 2 + Math.floor(random() * 3) : 1;
  let project = newProject('Proof');
  for (let i = 0; i < many; i++) {
    const effect = pick(by[kind]), some = (p, make) => (chance(p) ? make() : undefined);
    const change = {
      size: some(0.5, () => between(0.2, 3)), speed: some(0.5, () => between(0.1, 4)), brightness: some(0.3, () => between(0, 3)), count: some(0.3, () => between(0, 3)), tint: some(0.3, hex),
      // a bolt leaves in the tick after its time has come
      at: some(kind === 'fly' ? 0 : many > 1 ? 0.7 : 0.3, () => Math.round(random() * 1500)), for: some(kind === 'fly' ? 0 : 0.4, () => 300 + Math.round(random() * 5000)), in: some(0.3, () => Math.round(random() * 600)),
      side: some(0.3, () => between(-3, 3)), up: some(0.3, () => between(0.2, 3)), ahead: some(0.3, () => between(-3, 3)), spin: some(0.3, () => between(-300, 300, 0)),
      yaw: kind === 'on' ? some(0.3, () => between(-180, 180, 0)) : undefined, pitch: kind === 'on' ? some(0.3, () => between(-80, 80, 0)) : undefined,
      fly: kind === 'fly' ? between(3, 20) : undefined, arc: kind === 'fly' ? some(0.4, () => between(-2, 4)) : undefined,
      keys: chance(0.9) ? keysOf(kind) : undefined,
    };
    // of the words of an effect that plays alone the library turns side, up and ahead too, which the page does not show
    if (many === 1 && (change.yaw || change.pitch || change.spin)) change.side = change.up = change.ahead = undefined;
    // something that never ends has no moment to fade out before
    if (change.for !== undefined) change.out = some(0.4, () => Math.round(random() * 600));
    project = addStep(project, effect.name, change).project;
  }
  if (!project.steps.some((s) => s.keys)) continue;
  const lib = rules.known(library), parts = project.steps.map((s) => rules.partOf(s, project, lib));
  const made = exportLibrary(library, project, 'user');
  // what plays once is over when it is, however long it was asked for
  const endOf = (p) => Math.min(p.ends, p.loops || p.flight !== null ? Infinity : library.effects.find((e) => e.name === p.effect).seconds / Math.max(p.step.speed, 0.05));
  // and it fades out before it is over, which the page does not show when more time was asked for
  if (parts.some((p) => p.step.out > 0 && endOf(p) < p.ends)) continue;
  const ends = Math.max(...parts.map((p) => p.step.at / 1000 + Math.min(endOf(p), 8)));
  // some moments anywhere, some at a key
  const times = new Set();
  while (times.size < Number(moments)) {
    const p = pick(parts), key = pick(Object.values(p.step.keys ?? {}).filter(Array.isArray).flat().concat({ at: 0 }));
    // just after it: a key that comes after "hold" is a jump
    const t = chance(0.3) ? p.step.at / 1000 + key.at / 1000 / p.step.speed + 1e-5 : random() * ends;
    times.add(round(Math.min(t, ends)));
  }
  const list = [...times].sort((a, b) => a - b).map((t) => ({
    t,
    parts: parts.map((p) => {
      const own = t - p.step.at / 1000;
      if (own < 1e-6 || own > endOf(p) - 1e-4) return null;
      const { position, rotation, scale } = rules.placeAt(p, own), w = rules.wordsAt(p, own);
      // size 0 as the library takes it: a sprite keeps a hundredth of its size and fades instead
      const alpha = Math.round(Math.sqrt(seenOf(p, own)) * Math.min(1, w.size / 0.01) * 255), size = Math.max(w.size, 0.01);
      return [...position, ...rotation, scale, ...w.tint.map(shown), alpha, size, w.speed, w.brightness, w.count].map(round);
    }),
  }));
  cases.push({ kind, play: made.text, ...(made.files ? { file: made.files.text } : {}), at: list });
}
writeFileSync(out, `[\n${cases.map((c) => JSON.stringify(c)).join(',\n')}\n]\n`);
console.log(`${cases.length} plays, ${cases.reduce((n, c) => n + c.at.length, 0)} moments`);
