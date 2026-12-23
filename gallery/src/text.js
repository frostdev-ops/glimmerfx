// SPDX-License-Identifier: MIT
// The words of the page: one line of a sequence ("hit-star up=1.3 at=500 tint=#ffd080") to a step and back, the text a modder copies, and
// the address. No page in here, so node can test it (tests/text.test.mjs).

const FACTORS = ["size", "speed", "brightness", "count"];
const PLACED = ["at", "for", "up", "ahead", "side"];           // the page shows these; every other word goes through as it came
const OTHER = /^(yaw|pitch|spin|in|out|radius|fly|arc|slot)=[\w.-]+$/;
let named = {};                                                 // the library's tints by name, and their names by colour
let nameOf = {};
function useTints(tints) { named = tints; nameOf = Object.fromEntries(Object.entries(tints).reverse().map(([k, v]) => [v, k])); }

/** 0.5 -> "0.5", 2 -> "2", 1.234 -> "1.23" */
const num = n => String(Math.round(n * 100) / 100);

const step = (name, more = {}) => ({ name, tint: null, size: 1, speed: 1, brightness: 1, count: 1, at: 0, up: 0, ...more });

function parseStep(line) {
  const [name, ...words] = line.trim().split(/\s+/);
  const s = step(name);
  for (const w of words) {
    const cut = w.indexOf("="), key = w.slice(0, cut), value = w.slice(cut + 1), n = Number(value);
    if (key === "tint") s.tint = named[value.toLowerCase()] ?? colour(value);
    else if (FACTORS.includes(key) || PLACED.includes(key)) { if (value !== "" && Number.isFinite(n) && (n >= 0 || !FACTORS.includes(key))) s[key] = n; }
    else if (key === "along") { if (value !== "" && n >= 0) s.along = Math.min(1, n); }
    else if (OTHER.test(w)) s.more = [...s.more ?? [], w];
  }
  return s;
}

/** "#AABBCC" or "aabbcc" -> "#aabbcc"; null when it is no colour */
function colour(text) {
  const m = /^#?([0-9a-f]{6})$/i.exec(text ?? "");
  return m ? "#" + m[1].toLowerCase() : null;
}

/** The words that differ from the effect as it was made. */
function words(s) {
  const out = [];
  if (s.tint) out.push(`tint=${nameOf[s.tint] ?? s.tint}`);
  for (const k of [...FACTORS, "up", "ahead", "side"]) if (num(s[k] ?? 0) !== (FACTORS.includes(k) ? "1" : "0")) out.push(`${k}=${num(s[k])}`);
  if (s.along !== undefined) out.push(`along=${num(s.along)}`);
  if (s.at) out.push(`at=${Math.round(s.at)}`);
  if (s.for) out.push(`for=${Math.round(s.for)}`);
  return [...out, ...s.more ?? []];
}

const line = s => [s.name, ...words(s)].join(" ");

const rgb = hex => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16));

/** What a step is seen in when it has no tint: what burns has the colours of fire, everything else is white (mod/src/Show.cs, Part.Own). */
const bare = info => info.fire ? named.fire ?? "#ff7a2e" : "#ffffff";
/** The colour a step is seen in. */
const wears = (s, info) => s.tint ?? bare(info);
/** The tint a step needs to be seen in a colour: none when it has it by itself. */
const given = (colour, info) => colour === bare(info) ? null : colour;

/** Loops that show a fixed number of things at any speed: Show.Steady in mod/src/Show.cs. */
const STEADY = ["aura-chain", "aura-guardians", "aura-swords", "bolt-shard", "ground-silk", "orb-blade"];

/** In a block file nobody keeps a slowed loop from piling up, so its count follows its speed, as the library does by itself (Show.Crowd). */
const blockCount = (s, info) => info.seconds === 0 && !STEADY.includes(s.name) ? s.count * s.speed : s.count;

/** Puts parts beside each other, as many as fit in a line. */
function fill(head, parts, tail, indent, most = 56) {
  let out = head, wide = head.length;
  parts.forEach((p, i) => {
    const piece = p + (i < parts.length - 1 ? "," : "");
    if (i && wide + 1 + piece.length > most) { out += "\n" + indent; wide = indent.length; } else if (i) { out += " "; wide++; }
    out += piece; wide += piece.length;
  });
  return out + tail;
}

function blockText(s, info, lib) {
  const parts = [`"name": "${lib.id}:${s.name}"`];
  if (wears(s, info) !== "#ffffff") parts.push(`"tint": "${wears(s, info)}"`);         // a block file goes straight to Kiln, which knows no fire: it says every colour
  if (num(s.size) !== "1") parts.push(`"size": ${num(s.size)}`);
  if (s.up) parts.push(`"offset": [0, ${num(s.up)}, 0]`);
  const more = [["speed", s.speed], ["brightness", s.brightness], ["count", blockCount(s, info)]].filter(([, v]) => num(v) !== "1");
  if (more.length) parts.push(`"parameters": { ${more.map(([k, v]) => `"${k}": ${num(v)}`).join(", ")} }`);
  return fill('"vfx": { ', parts, " }", "         ");
}

/** A sequence with one of these is played on somebody, and each part then sits where its kind belongs on a body (mod/src/Show.cs, Belongs). */
const onSomebody = (steps, infoOf) => steps.some(s => ["aura", "cast", "orb", "cone"].includes(infoOf(s.name).where));

/** A sequence with a beam in it goes from one point to another. Only there "along" says where a step stands: 0 the start, 1 the end. */
const onLine = (steps, infoOf) => steps.length > 1 && steps.some(s => infoOf(s.name).line);

/** Takes out every "along" that has no line to stand on. */
function tidy(steps, infoOf) {
  const line = onLine(steps, infoOf);
  for (const s of steps) if (s.along !== undefined && (!line || infoOf(s.name).line)) delete s.along;
  return steps;
}

/** How the library plays an effect of this kind: the call in C#, the contract's member and what they take. */
function waysOf(info) {
  if (info.where === "beam") return { call: "Line", takes: "from, to", member: "Line", values: "from.X, from.Y, from.Z, to.X, to.Y, to.Z", fx: " line", hint: "\"from\" and \"to\" are places, players or creatures. The line follows them." };
  if (info.where === "bolt") return { call: "Fly", takes: "from, to", member: "Line", values: "from.X, from.Y, from.Z, to.X, to.Y, to.Z", fx: " line fly=20", more: " fly=20", hint: "It flies from one to the other. Add .Then(\"hit-star\") for what comes when it arrives." };
  if (info.where === "aura" || info.where === "cast") return { call: "Play", takes: "who", member: "PlayOn", values: "who.Value", fx: " on me", hint: info.where === "cast" ? "\"who\" is a player or a creature. It plays in their right hand." : "\"who\" is a player or a creature. It moves with them" + (info.seconds ? "." : " until you stop it.") };
  return { call: "Play", takes: "at", member: "Play", values: "at.X, at.Y, at.Z", fx: "", hint: "\"at\" is a place, a player or a creature." };
}

/** The library's own text for steps that differ from its sequence in nothing but the tint. The tints in a sequence are its own colours, and one that is
    asked for takes the place of all of them: so its name says it all, or its name and one tint. Null when the parts have other colours. */
function shortFor(steps, infoOf, whole) {
  if (steps.every((s, i) => s.tint === whole.parts[i].tint)) return whole.name;
  const worn = [...new Set(steps.map(s => wears(s, infoOf(s.name))))];
  return worn.length === 1 ? `${whole.name} tint=${nameOf[worn[0]] ?? worn[0]}` : null;
}

/** Everything that can be copied for the steps on the bench: [{ id, label, text, where, note }]. whole: the library's sequence { name, parts } with just
    these steps, whatever their tints. */
function copies(steps, infoOf, lib, whole) {
  const ready = whole?.name, short = whole ? shortFor(steps, infoOf, whole) : null;
  steps = tidy(steps.map(s => ({ ...s })), infoOf);
  const [s] = steps, info = infoOf(s.name), many = steps.length > 1, all = steps.map(line);
  if (many) steps.forEach((x, i) => { if (infoOf(x.name).where === "bolt" && x.along === undefined && !/ fly=/.test(all[i])) all[i] += " fly=20"; });
  const goes = many && steps.some(x => ["beam", "bolt"].includes(infoOf(x.name).where)), together = goes ? { ...waysOf({ where: "beam" }), hint: "\"from\" and \"to\" are places, players or creatures." }
    : onSomebody(steps, infoOf) ? { ...waysOf({ where: "aura" }), hint: "\"who\" is a player or a creature." } : waysOf({});
  const way = many ? together : waysOf(info), text = short ?? all.join("; ");
  const contract = `var play = Context.Libraries.Bind(Kiln.Contracts.${lib.space}.Server.${way.member});\nplay.TryCall(Context.Libraries.World,\n    ("${text}${way.more ?? ""}", ${way.values}));`;
  return [
    many ? { id: "block", label: "Block file", text: null, note: "A block file plays one effect and cannot wait, so it cannot hold a sequence. Use one of the others." }
      : { id: "block", label: "Block file", text: blockText(s, info, lib), where: "For mods without code. Goes wherever a block takes a \"vfx\".", note: blockNote(s, info) },
    many && !short ? { id: "csharp", label: "C#", text: `Fx.Add("my-mod:my-effect",\n${all.map(x => `    "${x}"`).join(",\n")});\nFx.${way.call}("my-mod:my-effect", ${way.takes});`, where: (ready ? `This makes your own version. The library has it too, as it was made: Fx.${way.call}("${ready}", ${way.takes}); ` : "Add it once when your mod loads, then play it by its name. ") + way.hint }
      : { id: "csharp", label: "C#", text: `Fx.${way.call}("${text}", ${way.takes});`, where: !short ? way.hint : (short === ready ? "The library has it under this name. " : "The library has it under this name. A tint takes the place of all its colours. ") + way.hint },
    { id: "contract", label: "Contract", text: contract, where: `Without our DLL. Your project needs ${lib.id}.contract.json, and "uses" in your kiln.mod.json an entry for ${lib.id}:server.${way.member[0].toLowerCase()}${way.member.slice(1)}. Bind once, call from your own tick.` },
    { id: "fx", label: "/fx", text: `/fx ${text}${way.fx}`, where: "For admins, in the game's chat. Only you see it." },
  ];
}

function blockNote(s, info) {
  if (s.more || s.ahead || s.side || s.at || s.for) return "This line leaves out the place, the turn and the time.";
  if (info.line) return "In a block file a line keeps its 10 metres and points where the block points.";
  if (info.pitch) return "A block file cannot turn an effect, so this one would stand upright there.";
  if (info.seconds === 0 && num(blockCount(s, info)) !== num(s.count)) return "\"count\" follows the speed, so that the loop keeps its density.";
  if (info.fire && !s.tint) return "In a block file only the tint gives it the colours of fire.";
  return null;
}

// The address: "#hit-star~tint=40a0ff~size=2,wave-light~at=300&where=hit&q=ice". A link shows the same effects and the same filter.
function toHash(steps, filter) {
  const effects = steps ? steps.map(s => line(s).replaceAll("#", "").replaceAll(" ", "~")).join(",") : "";
  const rest = Object.entries(filter).filter(([, v]) => v).map(([k, v]) => `&${k}=${encodeURIComponent(v)}`).join("");
  return effects || rest ? "#" + effects + rest : "";
}

function fromHash(hash) {
  const [effects, ...rest] = hash.replace(/^#/, "").split("&"), filter = {};
  for (const part of rest) {
    const cut = part.indexOf("=");
    if (cut > 0) try { filter[part.slice(0, cut)] = decodeURIComponent(part.slice(cut + 1)); } catch { /* a broken address: leave it out */ }
  }
  let text = effects;
  try { text = decodeURIComponent(effects); } catch { /* as it is */ }
  return { steps: text.split(/[,;]/).filter(Boolean).map(t => parseStep(t.replaceAll("~", " "))), filter };
}

if (typeof module !== "undefined") module.exports = { num, step, parseStep, colour, words, line, blockText, copies, toHash, fromHash, useTints, onSomebody, onLine, tidy, wears, given };
