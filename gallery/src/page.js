// SPDX-License-Identifier: MIT
// The page: find an effect, try it, copy it. text.js has the words, stage.js the large picture.

const DATA = JSON.parse(document.getElementById("data").textContent);
const $ = id => document.getElementById(id);
const make = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const icon = name => { const s = document.createElementNS("http://www.w3.org/2000/svg", "svg"), u = document.createElementNS("http://www.w3.org/2000/svg", "use"); u.setAttribute("href", "#" + name); s.append(u); s.setAttribute("aria-hidden", "true"); return s; };

// where an effect plays: [in the row at the top, heading, one line]
const PLACES = {
  cast: ["hand", "In the hand", "Something begins: light gathers at a palm or a weapon."],
  bolt: ["flight", "In flight", "What is thrown or shot, with its tail."],
  hit: ["hit", "On a hit", "The moment somebody or something is struck."],
  blast: ["blast", "A big impact", "Several metres of light, dust and debris."],
  wave: ["wave", "Out over the ground", "A ring that runs away from the middle."],
  beam: ["beam", "From one point to another", "You give both ends. The size is the thickness."],
  cone: ["cone", "Forward", "Breath and gusts that open out in front of somebody."],
  aura: ["body", "On a body", "Stays on a player or a creature and moves with them."],
  ground: ["ground", "On the ground", "Marks and growth that stay for a while."],
  cloud: ["cloud", "Filling a place", "Gas, mist and thick air one can walk into."],
  hole: ["hole", "A hole in the light", "Black in the middle, and everything bends into it."],
  column: ["column", "Standing on a place", "Light that comes down from high above."],
  sky: ["sky", "From the sky", "Large, and overhead."],
  orb: ["thing", "Things of their own", "They hang in the air until you stop them."],
  seq: ["together", "Several as one", "Sequences: open one to see its parts and change them."],
};
const TAGS = { nature: "nature and beasts", life: "life and healing", light: "plain light", force: "pure force" };
// words people try that no effect has in its name or its line
const SAME = {
  ice: "frost", cold: "frost", snow: "frost", freeze: "frost", heal: "life", healing: "life", dark: "shadow", death: "shadow", black: "shadow", curse: "shadow", acid: "poison", toxic: "poison", burn: "fire", flame: "fire", lava: "fire", electric: "lightning", shock: "lightning thunder", magic: "arcane", rune: "arcane sign", explosion: "blast", explode: "blast burst", bomb: "blast",
  projectile: "bolt", missile: "bolt", arrow: "bolt", laser: "beam", ray: "beam", impact: "hit", hand: "cast", breath: "cone", buff: "aura", body: "aura", shield: "shield plates", decal: "ground", circle: "ground ring", portal: "hole", smoke: "smoke", fog: "mist cloud", mist: "mist", rain: "rain", sword: "sword blade", animal: "wolves", horse: "beast four", mount: "beast", footstep: "step stride skid ground-land", web: "web silk", plant: "nature", teleport: "column rune", divine: "holy", angel: "holy", ring: "ring wave", storm: "storm", weather: "sky", meteor: "boulder blast sky",
};
const SIZES = { s: m => m <= 2, m: m => m > 2 && m <= 6, l: m => m > 6 };
const CLASS = { small: "for what happens all the time", strong: "for a hit that matters", event: "for something rare and big" };
const DIALS = { size: "Size", speed: "Speed", brightness: "Brightness", count: "Amount" };
const PLACE = { up: { label: "Height", unit: " m", low: -5, high: 20, min: -1, max: 5, by: .1 }, along: { label: "On the line", unit: "", low: 0, high: 1, min: 0, max: 1, by: .05 } };        // where a step stands, beside its look
const SPAN = [.25, 4];

const effects = Object.fromEntries(DATA.effects.map(e => [e.name, e])), tints = DATA.tints, tintName = Object.fromEntries(Object.entries(tints).map(([k, v]) => [v, k]));
useTints(tints);
// the colour of its element; null: it has colours by itself, as what burns and most sequences, or takes none
const infoOf = name => effects[name], own = e => e.parts ? e.parts.some(p => p.tint || effects[p.name].fire) ? null : own(effects[e.parts[0].name]) : e.fire || e.adjust?.tint?.no ? null : tints[e.tags[0]] ?? null;
const sequences = DATA.sequences.map(s => ({ ...s, where: "seq", parts: s.steps.map(parseStep).filter(p => effects[p.name]) })).filter(s => s.parts.length);
const all = [...DATA.effects, ...sequences], filmed = Object.fromEntries(all.map(e => [e.name, e]));
// the library's sequence that is on the bench, whatever its tints
const ready = steps => { const plain = list => list.map(s => line({ ...s, tint: null })).join(); return steps.length > 1 ? sequences.find(q => plain(q.parts) === plain(steps)) : undefined; };
const flashes = e => e.parts ? e.parts.some(p => flashes(effects[p.name])) : !!e.flash && (e.flash === "flashes" || e.flash.verdict === "flashes" || !!e.flash.over);
// the film or the still of an effect; what burns has a second pair without its colours, for the tints that take them
const fileOf = (name, kind, tint) => { const e = filmed[name] ?? {}, file = (isCold(e, tint) ? e.film?.[kind === "still" ? "paleStill" : "pale"] : null) ?? e.film?.[kind]; return file ? DATA.films + file : null; };
const wide = matchMedia("(min-width: 68rem)"), still = matchMedia("(prefers-reduced-motion: reduce)");

// wear: "own" while every effect has the colour of its element, "same" when all wear the one that was chosen. every: a tint goes to all parts on the bench
const state = { steps: [], sel: 0, wear: "own", every: false, filter: { q: "", where: "", tag: "", size: "", runs: "" }, copy: "block", touched: false, allowed: new Set() };
const kept = (key, value) => { try { if (value === undefined) return localStorage.getItem("gallery-" + key); localStorage.setItem("gallery-" + key, value); } catch { return null; } };   // a page from the disk may not keep anything

/* ---------------------------------------------------------------- the grid */
const tiles = new Map();

function tileOf(e) {
  const [family, ...rest] = e.name.split("-"), isSeq = e.where === "seq";
  const film = make("span", { className: "film" });
  if (fileOf(e.name, "still")) film.append(make("img", { alt: "", loading: "lazy", decoding: "async", src: fileOf(e.name, "still", own(e)) }));
  if (!film.children.length) film.append(make("span", { className: "words", textContent: e.about }));
  const name = isSeq || !PLACES[family] ? make("span", { className: "name" }, e.name) : make("span", { className: "name" }, make("i", { textContent: family + "-" }), rest.join("-"));
  if (!isSeq && e.seconds === 0) name.append(icon("i-loop"));
  if (flashes(e)) name.append(make("b", { textContent: "flashes" }));
  const a = make("a", { className: "tile" + (isSeq ? " several" : "") + (e.film?.pack?.includes("A") ? " mixed" : ""), href: toHash(isSeq ? e.parts : [step(e.name, { tint: own(e) })], {}), title: e.about }, film, name);
  const colour = own(e); if (colour) { a.style.setProperty("--own", colour); a.style.setProperty("--owned", 1); }
  a.setAttribute("aria-label", `${e.name}. ${e.about}${!isSeq && e.seconds === 0 ? " Runs until stopped." : ""}${flashes(e) ? " Flashes." : ""}`);
  a.dataset.name = e.name;
  a.addEventListener("click", ev => { if (ev.ctrlKey || ev.metaKey || ev.shiftKey) return; ev.preventDefault(); choose(e); });
  const t = { e, a, film, video: null, seen: false, rested: performance.now() - Math.random() * 4000, begun: 0 };
  a.addEventListener("pointerenter", ev => { if (ev.pointerType !== "touch") { t.hover = true; tick(); } });
  a.addEventListener("pointerleave", () => { t.hover = false; if (calm()) stop(t); });
  a.addEventListener("focus", () => { t.hover = a.matches(":focus-visible"); if (t.hover) tick(); });
  a.addEventListener("blur", () => { t.hover = false; if (calm()) stop(t); });
  tiles.set(e.name, t);
  return a;
}

function buildGrid() {
  for (const [where, [, heading, line]] of Object.entries(PLACES)) {
    const list = all.filter(e => e.where === where).sort((a, b) => a.name.localeCompare(b.name));
    if (!list.length) continue;
    const box = make("div", { className: "tiles" }, ...list.map(tileOf));
    const section = make("section", { className: "family" }, make("header", {}, make("h2", { textContent: heading, id: "f-" + where }), make("p", { textContent: line })), box);
    section.dataset.where = where; section.setAttribute("aria-labelledby", "f-" + where);
    $("grid").append(section);
  }
  $("grid").addEventListener("keydown", walkGrid);
}

// arrow keys go from light to light, as the eye does
function walkGrid(ev) {
  const step = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[ev.key], from = ev.target.closest(".tile");
  if (!step || !from) return;
  ev.preventDefault();
  const list = [...document.querySelectorAll(".tile:not([hidden])")].filter(a => !a.closest(".family").hidden), i = list.indexOf(from);
  if (step[0]) return void list[i + step[0]]?.focus();
  const r = from.getBoundingClientRect(), mid = r.left + r.width / 2;
  const away = list.map(a => [a, a.getBoundingClientRect()]).filter(([, b]) => step[1] > 0 ? b.top > r.top + 8 : b.top < r.top - 8);
  away.sort(([, a], [, b]) => (a.top - b.top) * step[1] * 100 + Math.abs(a.left + a.width / 2 - mid) - Math.abs(b.left + b.width / 2 - mid));
  away[0]?.[0].focus();
}

// Films in the grid. Only a few run at a time, the others rest on their best moment, so the page stays calm and light with all of them in it.
// Nothing that flashes ever starts here.
const chosen = () => wears(now(), infoOf(now().name)), dress = e => state.wear === "own" ? own(e) : given(chosen(), e);                 // the tint of an effect in the grid
function dressFires() {
  for (const t of tiles.values()) if (t.e.fire) {
    const real = !isCold(t.e, dress(t.e)), img = t.film.querySelector("img");
    if (t.real === real) continue;
    t.real = real; t.a.classList.toggle("real", real); if (img) img.src = fileOf(t.e.name, "still", dress(t.e)); stop(t);
  }
}
const videos = [], calm = () => $("calm").getAttribute("aria-pressed") === "true";
const seen = new IntersectionObserver(list => { for (const x of list) { const t = x.target.tile; t.seen = x.isIntersecting; if (!t.seen) stop(t); } }, { rootMargin: "0px", threshold: .4 });

function start(t) {
  const src = fileOf(t.e.name, "film", dress(t.e));
  if (!src || t.video || flashes(t.e)) return;
  const v = videos.pop() ?? Object.assign(document.createElement("video"), { muted: true, playsInline: true, preload: "auto", disableRemotePlayback: true });
  v.setAttribute("aria-hidden", "true"); v.tabIndex = -1;
  t.video = v; t.begun = performance.now();
  v.loop = t.e.seconds === 0 || !!t.hover;
  v.onended = () => stop(t);
  // a film that plays once is shown from its first light to its last: a dark tile looks like a hole in the page
  const [from, to] = v.loop ? [0, Infinity] : t.e.film.lit ?? [0, Infinity];
  v.onplaying = () => { t.film.classList.add("on"); clearTimeout(t.end); if (to < Infinity) t.end = setTimeout(stop, (to - v.currentTime) * 1000, t); };
  v.onerror = () => { t.broken = true; stop(t); };
  if (v.src !== new URL(src, location.href).href) v.src = src;
  v.currentTime = from;
  t.film.prepend(v);
  v.play().catch(() => stop(t));
}

function stop(t) {
  const v = t.video;
  if (!v) return;
  t.film.classList.remove("on"); t.video = null; t.rested = performance.now();
  clearTimeout(t.end); v.onplaying = v.onended = v.onerror = null;
  setTimeout(() => { v.pause(); v.remove(); videos.push(v); }, 260);
}

function tick() {
  if (document.hidden || (!wide.matches && document.body.classList.contains("open"))) { for (const t of tiles.values()) stop(t); return; }
  const now = performance.now(), here = [...tiles.values()].filter(t => t.seen && !t.a.hidden && !t.broken), most = wide.matches ? 12 : 5;
  for (const t of here) if (t.hover) start(t);
  if (calm()) return;
  let running = here.filter(t => t.video).length;
  const waiting = here.filter(t => !t.video && !flashes(t.e) && fileOf(t.e.name, "film") && now - t.rested > 1500).sort((a, b) => a.rested - b.rested);
  if (running >= most && waiting.length) { const long = here.find(t => t.video && !t.hover && t.video.loop && now - t.begun > 6000); if (long) { stop(long); running--; } }
  if (running < most && waiting.length) start(waiting[0]);
}

/* ---------------------------------------------------------------- finding */
function matches(e, f) {
  if (f.where && e.where !== f.where) return false;
  const parts = e.where === "seq" ? e.parts.map(p => effects[p.name]) : [e];
  if (f.tag && !parts.some(p => p.tags.includes(f.tag))) return false;
  if (f.size && !parts.some(p => p.line || SIZES[f.size]?.(p.metres))) return false;
  if (f.runs && (e.where === "seq" ? f.runs !== "once" : (e.seconds === 0) !== (f.runs === "on"))) return false;
  if (!f.q) return true;
  const text = [e.name.replaceAll("-", " "), e.name, e.about, e.where, PLACES[e.where].slice(0, 2).join(" "), e.class, ...parts.flatMap(p => p.tags)].join(" ").toLowerCase();
  return f.q.toLowerCase().split(/\s+/).filter(Boolean).every(w => text.includes(w) || (w.length > 3 && w.endsWith("s") && text.includes(w.slice(0, -1))) || (SAME[w] ?? SAME[w.replace(/s$/, "")] ?? "").split(" ").some(x => x && text.includes(x)));
}

function filter() {
  const f = state.filter, on = Object.values(f).some(Boolean);
  let n = 0;
  for (const t of tiles.values()) { const ok = matches(t.e, f); t.a.hidden = !ok; if (ok) n++; else stop(t); }
  for (const s of document.querySelectorAll(".family")) s.hidden = !s.querySelector(".tile:not([hidden])");
  for (const b of $("places").children) {
    const where = b.dataset.where, count = all.filter(e => e.where === where && matches(e, { ...f, where: "" })).length;
    b.setAttribute("aria-pressed", f.where === where); b.querySelector("small").textContent = count; b.disabled = !count && f.where !== where;
  }
  for (const id of ["tag", "size", "runs"]) { $(id).value = f[id]; $(id).parentElement.classList.toggle("set", !!f[id]); }
  if ($("q").value !== f.q) $("q").value = f.q;
  const found = $("found"); found.replaceChildren();
  if (on) found.append(n === 1 ? "1 effect" : n ? `${n} effects` : "", make("button", { type: "button", textContent: "Show all", onclick: clear }));
  $("grid").querySelector(".none")?.remove();
  if (!n) $("grid").append(make("p", { className: "none" }, "No effect fits all of that. Take one filter away, or ", make("button", { type: "button", textContent: "show all of them", onclick: clear }), "."));
}
const clear = () => { state.filter = { q: "", where: "", tag: "", size: "", runs: "" }; filter(); remember(); };
const setFilter = (key, value) => { state.filter[key] = value; filter(); remember(); };

/* ---------------------------------------------------------------- the address */
let writing = 0;
function remember(push) {
  clearTimeout(writing);
  const go = () => { const hash = toHash(state.touched ? state.steps : null, state.filter); if (hash === location.hash || !hash && !location.hash) return; try { history[push ? "pushState" : "replaceState"](null, "", hash || location.pathname + location.search); } catch { /* some browsers refuse for a file on the disk */ } };
  if (push) go(); else writing = setTimeout(go, 250);
}

function readAddress() {
  const { steps, filter: f } = fromHash(location.hash), known = steps.filter(s => effects[s.name]).slice(0, 6);
  for (const k of Object.keys(state.filter)) state.filter[k] = f[k] ?? "";
  if (state.filter.where && !PLACES[state.filter.where]) state.filter.where = "";
  state.touched = known.length > 0;
  if (known.length) { const whole = ready(known); state.wear = known[0].tint === (whole?.parts[0].tint ?? own(effects[known[0].name])) ? "own" : "same"; state.every = !!whole; }
  if (known.length) { state.steps = known; state.sel = 0; } else if (!state.steps.length) { const e = effects[DATA.first] ?? DATA.effects[0]; state.steps = [step(e.name, { tint: own(e) })]; }
  filter(); show();
  document.body.classList.toggle("open", !wide.matches && state.touched); stage.show(wide.matches || state.touched);
}

/* ---------------------------------------------------------------- trying */
const stage = makeStage($("stage"), { infoOf, filmOf: s => fileOf(s.name, "film", s.tint), stillOf: s => fileOf(s.name, "still", s.tint), onTime });
const now = () => state.steps[state.sel];

function choose(e) {
  const single = state.steps.length === 1, tint = e.where === "seq" ? null : dress(e);
  state.every = e.where === "seq";          // a tint reaches all of a sequence, as in the library
  if (state.every) { state.steps = e.parts.map(p => ({ ...p, tint: (state.wear === "own" ? p.tint : null) ?? dress(effects[p.name]) })); state.sel = 0; }
  else if (single) state.steps = [step(e.name, { tint })];
  else state.steps[state.sel] = { ...now(), name: e.name, tint, up: LOW.has(e.where) ? 0 : now().up }, lift([now()]);
  opened();
}

// next to something on the ground, what hits a body would otherwise begin between the blades of grass
function lift(steps) {
  if (state.steps.length < 2 || onLine(state.steps, infoOf) || onSomebody(state.steps, infoOf) || !state.steps.some(s => LOW.has(effects[s.name].where))) return;
  for (const s of steps) if (!s.up && ["hit", "orb"].includes(effects[s.name].where)) s.up = 1.2;
}

function opened() {
  state.touched = true;
  const push = !wide.matches && !document.body.classList.contains("open");
  if (push) { document.body.classList.add("open"); $("bench").scrollTop = 0; }
  show(); remember(push); stage.show(true);
  if (push) $("close").focus({ preventScroll: true });
}

function changed() { state.touched = true; show(); remember(); }

let last = "";
function show() {
  tidy(state.steps, infoOf);
  const s = now(), e = effects[s.name], names = state.steps.map(x => x.name).join(), whole = ready(state.steps);
  document.documentElement.style.setProperty("--tint", chosen());
  document.documentElement.style.setProperty("--tinted", chosen() === "#ffffff" ? 0 : 1);
  document.body.classList.toggle("own", state.wear === "own"); dressFires();
  for (const t of tiles.values()) if (state.steps.some(x => x.name === t.e.name)) t.a.setAttribute("aria-current", t.e.name === s.name); else if (t.e === whole) t.a.setAttribute("aria-current", true); else t.a.removeAttribute("aria-current");

  $("whole").hidden = !whole; $("whole").replaceChildren(make("b", { textContent: whole?.name ?? "" }), " " + (whole?.about ?? ""));
  $("name").textContent = s.name; $("about").textContent = e.about;
  $("facts").textContent = [e.line ? `10 m long, ${size(e.metres)} thick` : `${size(e.metres)} wide`, e.seconds ? `${num(e.seconds)} s, plays once` : "runs until stopped", CLASS[e.class]].join(" · ");
  $("stage").setAttribute("aria-label", state.steps.map(x => `${x.name}: ${effects[x.name].about}`).join(" "));
  showTints(s, e); showDials(s, e); showLanes(); showCopies();

  stage.set(state.steps);
  if (names !== last) {
    last = names;
    const held = state.steps.some(x => flashes(effects[x.name]) && !state.allowed.has(x.name));
    $("flash").hidden = !held;
    if (held || still.matches) { stage.pause(); stage.seek(state.steps.length > 1 ? stage.length * .3 : (e.best ?? (e.film?.seconds ?? e.seconds) * .3) / s.speed); } else stage.play();      // held on its best moment
    showPlay();
  }
  $("reset").hidden = state.steps.length === 1 && !words({ ...s, tint: null }).length; $("reset").textContent = state.steps.length > 1 ? "Back to one effect" : "Undo changes";
}
const size = m => m < 1 ? `${Math.round(m * 100)} cm` : `${num(m)} m`;

function showPlay() { $("play").firstElementChild.firstElementChild.setAttribute("href", stage.playing ? "#i-pause" : "#i-play"); $("play").setAttribute("aria-label", stage.playing ? "Pause" : "Play"); }
let scrubbing = false;
function onTime(t, end) {
  if (!scrubbing) $("time").value = end ? t / end * 1000 : 0;
  $("clock").textContent = `${t.toFixed(1)} / ${end.toFixed(1)} s`;
}

function showTints(s, e) {
  const box = $("tints");
  if (!box.children.length) {
    const swatch = (value, title) => { const b = make("button", { type: "button", title }); b.setAttribute("aria-label", title); b.style.setProperty("--c", value); if (value === "#ffffff") b.className = "plain"; b.dataset.tint = value; b.onclick = () => put(value); return b; };
    const put = value => { for (const x of state.every ? state.steps : [now()]) x.tint = given(value, effects[x.name]); state.wear = "same"; changed(); };
    const each = make("button", { type: "button", className: "own", textContent: "natural", title: "each effect in the colour of its element, a sequence in its own colours", onclick: () => { state.wear = "own"; const whole = ready(state.steps); state.steps.forEach((x, i) => { x.tint = whole?.parts[i].tint ?? own(effects[x.name]); }); changed(); } });
    const every = make("button", { type: "button", className: "every", textContent: "all parts", title: "a tint goes to all parts, or only to the marked one", onclick: () => { state.every = !state.every; show(); } });
    const any = make("input", { type: "color" }); any.setAttribute("aria-label", "Any colour"); any.oninput = () => put(any.value);
    box.append(each, every, swatch("#ffffff", "white"), ...Object.entries(tints).filter(([, v]) => v !== "#ffffff").map(([k, v]) => swatch(v, k)), make("label", { title: "any colour" }, any));
  }
  box.querySelector(".every").hidden = state.steps.length < 2;
  for (const b of box.querySelectorAll("button")) b.setAttribute("aria-pressed", b.className === "own" ? state.wear === "own" : b.className === "every" ? state.every : state.wear !== "own" && b.dataset.tint === chosen());
  const any = box.querySelector("label"); any.classList.toggle("set", !!s.tint && !tintName[s.tint]); any.firstChild.value = chosen();
  $("tint-name").textContent = s.tint ? `${tintName[s.tint] ?? ""} ${s.tint}`.trim() : `${tintName[chosen()] ?? chosen()}, as made`;
}

const spanOf = rule => { const list = Array.isArray(rule) ? rule : rule?.only ?? []; return [Math.min(SPAN[0], ...list), Math.max(SPAN[1], ...list)]; };
const neat = v => v < 1 ? Math.max(.05, Math.round(v * 20) / 20) : v < 10 ? Math.round(v * 10) / 10 : Math.round(v);

/** What the catalog says about a value: null when it is fine. */
function doubt(rule, v) {
  if (rule === "ok" || rule === undefined || num(v) === "1") return null;
  if (Array.isArray(rule)) return v < rule[0] || v > rule[1] ? `Looks right from ${num(rule[0])} to ${num(rule[1])}.` : null;
  if (rule.only) return rule.only.some(x => num(x) === num(v)) ? null : `Looks right only at ${rule.only.map(num).join(", ").replace(/, ([^,]*)$/, " and $1")}.`;
  return `Better left at 1: ${rule.no}.`;
}

function showDials(s, e) {
  const box = $("dials");
  if (!box.children.length) for (const [key, label] of [...Object.entries(DIALS), ...Object.entries(PLACE).map(([k, p]) => [k, p.label])]) {
    const range = make("input", { type: "range", min: -1000, max: 1000 }), text = make("input", { type: "text", inputMode: "decimal" }), note = make("p", { hidden: true });
    range.setAttribute("aria-label", label); text.setAttribute("aria-label", label + ", exact");
    const d = make("div", { className: "dial" }, make("span", { textContent: label }), text, range, note); d.dataset.key = key;
    const spot = PLACE[key], tidied = v => Math.round(Math.round(v / spot.by) * spot.by * 100) / 100;
    const put = v => { now()[key] = spot ? Math.max(spot.low, Math.min(spot.high, v)) : Math.max(.05, Math.min(16, v)); if (key === "along" && !now().along) delete now().along; changed(); };
    range.oninput = () => { if (spot) return put(tidied(+range.value / 200)); const [lo, hi] = d.span, only = effects[now().name].adjust[key]?.only; let v = neat(lo * (hi / lo) ** ((+range.value + 1000) / 2000)); if (Math.abs(Math.log2(v)) < .07) v = 1; if (only) { const near = only.reduce((a, b) => Math.abs(Math.log2(b / v)) < Math.abs(Math.log2(a / v)) ? b : a); if (Math.abs(Math.log2(near / v)) < .18) v = near; } put(v); };
    range.onkeydown = ev => { const by = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1, PageUp: 5, PageDown: -5 }[ev.key]; if (!by) return; ev.preventDefault(); const v = now()[key] ?? 0; put(spot ? tidied(v + by * spot.by) : neat(v + by * (v < 1 || v === 1 && by < 0 ? .05 : .1))); };
    range.ondblclick = () => put(spot ? 0 : 1);
    text.onchange = () => { const v = parseFloat(text.value.replace(",", ".")); if (Number.isFinite(v)) put(v); else show(); };
    box.append(d);
  }
  for (const d of box.children) {
    const key = d.dataset.key, v = s[key] ?? 0, spot = PLACE[key], [, text, range, note] = d.children;
    text.value = num(v) + (spot?.unit ?? "");
    if (spot) {
      d.hidden = key === "up" ? state.steps.length < 2 : !onLine(state.steps, infoOf) || e.line || e.where === "bolt";
      range.min = spot.min * 200; range.max = spot.max * 200; range.value = v * 200; d.classList.toggle("changed", v !== 0);
      range.setAttribute("aria-valuetext", key === "up" ? `${num(v)} metres` : v === 0 ? "at the start" : v === 1 ? "at the end" : `${Math.round(v * 100)} percent of the way`); continue;
    }
    const rule = e.adjust?.[key], [lo, hi] = d.span = spanOf(rule), at = x => Math.log(x / lo) / Math.log(hi / lo) * 100;
    range.value = at(Math.min(hi, Math.max(lo, v))) * 20 - 1000; range.setAttribute("aria-valuetext", `${num(v)} times`);
    d.classList.toggle("changed", num(v) !== "1");
    // the part of the track that was seen to look right is solid, the rest is dotted
    const solid = "#857e73", dots = "repeating-linear-gradient(90deg, rgb(255 248 235 / .34) 0 2px, transparent 2px 7px)", one = `linear-gradient(90deg, transparent calc(${at(1)}% - 1px), #fff calc(${at(1)}% - 1px) calc(${at(1)}% + 1px), transparent calc(${at(1)}% + 1px))`;
    const [a, b] = Array.isArray(rule) ? [at(rule[0]), at(rule[1])] : rule === "ok" || !rule ? [0, 100] : [at(1), at(1)];
    const marks = (rule?.only ?? []).map(x => `linear-gradient(90deg, transparent calc(${at(x)}% - 3px), #fff calc(${at(x)}% - 3px) calc(${at(x)}% + 3px), transparent calc(${at(x)}% + 3px))`);
    range.style.setProperty("--track", [one, ...marks, `linear-gradient(90deg, transparent ${a}%, ${solid} ${a}% ${b}%, transparent ${b}%)`, dots].join(","));
    const wrong = doubt(rule, v); note.hidden = !wrong; note.textContent = wrong ?? "";
  }
  const hints = [];
  if (num(s.count) !== "1") hints.push("The film can only hint at the amount: fewer is drawn fainter, more is drawn twice. The game makes fewer or more sprites.");
  if (isCold(e, s.tint)) hints.push("Without a tint this one has the colours of real fire, and a warm tint shifts them. With any other it burns in that colour alone.");
  if (s.tint && e.adjust?.tint?.no) hints.push(`A tint does not suit this one: ${e.adjust.tint.no}.`);
  $("hint").textContent = hints.join(" "); $("hint").hidden = !hints.length;
}

/* ---------------------------------------------------------------- several together */
function showLanes() {
  const box = $("lanes"), many = state.steps.length > 1;
  box.hidden = !many; $("run").classList.toggle("many", many); $("add").hidden = many;
  if (!many || box.dragging) { if (box.dragging) place(); return; }
  box.replaceChildren(...state.steps.map((s, i) => {
    const pick = make("button", { type: "button", className: "who-is", textContent: s.name, title: s.name, onclick: () => { state.sel = i; state.every = false; show(); } });
    const bar = make("div", { className: "play", tabIndex: 0 }), rail = make("div", { className: "rail" }, bar), loop = effects[s.name].seconds === 0;
    bar.setAttribute("role", "slider"); bar.setAttribute("aria-label", `${s.name} begins`); bar.setAttribute("aria-valuemin", 0); bar.setAttribute("aria-valuemax", 20000);
    if (loop) bar.append(make("span", { className: "end", title: "Drag to say how long it runs" }));
    bar.onpointerdown = ev => {
      ev.preventDefault(); bar.setPointerCapture(ev.pointerId); state.sel = i; box.dragging = true;
      const x = ev.clientX, from = s.at, end = ev.target.className === "end", ran = s.for || lanesEnd() * 1000 - s.at, per = lanesEnd() * 1000 / rail.clientWidth;
      bar.onpointermove = m => { const by = (m.clientX - x) * per; if (end) s.for = Math.max(200, Math.round((ran + by) / 50) * 50); else s.at = Math.max(0, Math.min(15000, Math.round((from + by) / 10) * 10)); changed(); };
      bar.onpointerup = bar.onpointercancel = () => { bar.onpointermove = bar.onpointerup = bar.onpointercancel = null; box.dragging = false; show(); };
      show();
    };
    bar.onkeydown = ev => { const by = { ArrowLeft: -50, ArrowRight: 50 }[ev.key]; if (!by) return; ev.preventDefault(); if (ev.shiftKey && loop) s.for = Math.max(200, (s.for || lanesEnd() * 1000 - s.at) + by); else s.at = Math.max(0, s.at + by); state.sel = i; changed(); $("lanes").children[i].querySelector(".play").focus(); };
    const off = make("button", { type: "button", className: "off", onclick: () => { state.steps.splice(i, 1); state.sel = Math.min(state.sel, state.steps.length - 1); changed(); } }, icon("i-close")); off.setAttribute("aria-label", `Take ${s.name} out`);
    return make("li", { className: i === state.sel ? "sel" : "" }, pick, rail, off);
  }));
  if (state.steps.length < 6) box.append(make("button", { type: "button", className: "quiet", textContent: "Add another effect", onclick: addStep }));
  place();
}
const lengthOf = s => { const e = effects[s.name]; return e.seconds ? (e.film?.seconds ?? e.seconds) / s.speed : (s.for ?? 0) / 1000; };
const lanesEnd = () => { const ends = state.steps.map(s => s.at / 1000 + lengthOf(s)); const open = state.steps.filter(s => effects[s.name].seconds === 0 && !s.for).map(s => s.at / 1000 + 3); return Math.max(1, ...ends, ...open); };
function place() {
  const end = lanesEnd();
  state.steps.forEach((s, i) => {
    const li = $("lanes").children[i], bar = li?.querySelector(".play"); if (!bar) return;
    const open = effects[s.name].seconds === 0 && !s.for;
    li.className = i === state.sel ? "sel" : "";
    bar.style.left = s.at / 10 / end + "%"; bar.style.width = (open ? 100 - s.at / 10 / end : lengthOf(s) / end * 100) + "%"; bar.classList.toggle("on", open); bar.style.setProperty("--c", wears(s, effects[s.name]));
    bar.setAttribute("aria-valuenow", s.at); bar.setAttribute("aria-valuetext", `after ${num(s.at / 1000)} seconds`);
  });
}

function addStep() {
  const s = now(), likes = { hit: "wave-light", cast: "ground-sigil", blast: "ground-scorch", ground: "column-light", wave: "hit-star", column: "wave-light", aura: "hit-star" }[effects[s.name].where] ?? "hit-star";
  const name = effects[likes] && likes !== s.name ? likes : DATA.effects.find(e => e.name !== s.name).name, at = Math.max(...state.steps.map(x => x.at)) + 300;
  state.every = false;
  state.steps.push(step(name, { tint: dress(effects[name]), at, along: 1 }));         // beside a beam it begins at the far end; without one, show() takes that out
  state.sel = state.steps.length - 1; lift(state.steps);
  changed();
  $("hint").hidden = false; $("hint").textContent = "Now click any effect to put it into the marked row. Drag its bar to move it in time.";
}

/* ---------------------------------------------------------------- copying */
function showCopies() {
  const list = [...copies(state.steps, infoOf, DATA.lib, ready(state.steps)), { id: "link", label: "Link", text: location.href.split("#")[0] + toHash(state.steps, {}), where: "Opens this page with just these settings." }], at = list.find(c => c.id === state.copy) ?? list[0];
  const tabs = $("tabs");
  if (!tabs.children.length) for (const c of list) {
    const b = make("button", { type: "button", textContent: c.label, onclick: () => { state.copy = c.id; kept("copy", c.id); showCopies(); } }); b.setAttribute("role", "tab"); b.dataset.id = c.id;
    b.onkeydown = ev => { const by = { ArrowLeft: -1, ArrowRight: 1 }[ev.key]; if (!by) return; const next = tabs.children[(list.findIndex(x => x.id === c.id) + by + list.length) % list.length]; next.click(); next.focus(); };
    tabs.append(b);
  }
  for (const b of tabs.children) { b.setAttribute("aria-selected", b.dataset.id === at.id); b.tabIndex = b.dataset.id === at.id ? 0 : -1; }
  $("code").textContent = at.text ?? at.note; $("code").classList.toggle("says", !at.text); $("copy").disabled = !at.text;
  $("copy-where").replaceChildren(...[at.where, at.text && at.note && make("b", { textContent: (at.where ? " " : "") + at.note })].filter(Boolean));
}

async function copy(text, button) {
  const was = button.dataset.was ??= button.textContent;
  let ok = true;
  try { await navigator.clipboard.writeText(text); } catch {
    const box = make("textarea", { value: text }); box.style.cssText = "position:fixed;opacity:0"; document.body.append(box); box.select();
    try { ok = document.execCommand("copy"); } catch { ok = false; } box.remove(); button.focus({ preventScroll: true });
  }
  button.textContent = ok ? "Copied" : "Press Ctrl+C";
  if (!ok) getSelection().selectAllChildren(button.parentElement.querySelector("pre") ?? $("code"));
  clearTimeout(button.wait); button.wait = setTimeout(() => { button.textContent = was; }, 1600);
}

/* ---------------------------------------------------------------- begin */
for (const [where, [label]] of Object.entries(PLACES)) {
  if (!all.some(e => e.where === where)) continue;
  const pic = icon("p-" + where), b = make("button", { type: "button", onclick: () => setFilter("where", state.filter.where === where ? "" : where) }, pic, label, make("small"));
  b.dataset.where = where; $("places").append(b);
}
const tags = [...new Set(DATA.effects.flatMap(e => e.tags))].sort();
$("tag").append(make("option", { value: "", textContent: "any element" }), ...tags.map(t => make("option", { value: t, textContent: TAGS[t] ?? t })));
$("q").addEventListener("input", () => setFilter("q", $("q").value.trim()));
for (const id of ["tag", "size", "runs"]) $(id).addEventListener("change", () => setFilter(id, $(id).value));

buildGrid();
for (const t of tiles.values()) { t.a.tile = t; seen.observe(t.a); }
const setCalm = on => { $("calm").setAttribute("aria-pressed", on); $("calm").textContent = on ? "Play films" : "Pause films"; if (on) for (const t of tiles.values()) if (!t.hover) stop(t); };
setCalm((kept("calm") ?? String(still.matches || !!navigator.connection?.saveData)) === "true");
$("calm").onclick = () => { setCalm(!calm()); kept("calm", calm()); };
setInterval(tick, 320);

state.copy = kept("copy") ?? "block";
const setSky = sky => { stage.background = sky; for (const b of document.querySelectorAll("[data-sky]")) b.setAttribute("aria-pressed", b.dataset.sky === sky); kept("sky", sky); stage.resize(); };
for (const b of document.querySelectorAll("[data-sky]")) b.onclick = () => setSky(b.dataset.sky);
$("man").onclick = () => { stage.man = !stage.man; $("man").setAttribute("aria-pressed", stage.man); stage.resize(); };
$("play").onclick = () => { if (stage.playing) stage.pause(); else if ($("flash").hidden) stage.play(); else $("flash").click(); showPlay(); };
$("flash").onclick = () => { for (const s of state.steps) state.allowed.add(s.name); $("flash").hidden = true; stage.play(); showPlay(); };
$("time").onpointerdown = () => { scrubbing = stage.playing ? "was" : "still"; stage.pause(); };
$("time").oninput = () => { const to = $("time").value / 1000 * stage.length; if (stage.playing) { stage.pause(); showPlay(); } stage.seek(to); };
$("time").onchange = () => { if (scrubbing === "was") stage.play(); scrubbing = false; showPlay(); };
$("add").onclick = addStep;
$("reset").onclick = () => { const s = now(); state.steps = [state.steps.length > 1 ? { ...s, at: 0, up: 0, for: undefined } : step(s.name, { tint: s.tint })]; state.sel = 0; changed(); };
$("copy").onclick = () => copy($("code").textContent, $("copy"));
const walk = by => { const list = [...tiles.values()].filter(t => !t.a.hidden && t.e.where !== "seq"), i = list.findIndex(t => t.e.name === now().name), t = list[(i + by + list.length) % list.length]; if (t) { choose(t.e); if (wide.matches) t.a.scrollIntoView({ block: "nearest" }); } };
$("prev").onclick = () => walk(-1); $("next").onclick = () => walk(1);
$("close").onclick = () => { document.body.classList.remove("open"); stage.show(false); state.touched = false; remember(); tiles.get(now().name)?.a.focus({ preventScroll: true }); };
$("start").onclick = () => $("steps").showModal();
$("steps").addEventListener("click", ev => { if (ev.target === $("steps")) $("steps").close(); });
for (const b of document.querySelectorAll("[data-copy]")) b.onclick = () => copy(b.previousElementSibling.textContent, b);
document.addEventListener("keydown", ev => {
  const typing = /^(INPUT|SELECT|TEXTAREA)$/.test(document.activeElement?.tagName) && document.activeElement.type !== "range";
  if (ev.key === "Escape" && document.body.classList.contains("open") && !$("steps").open) $("close").click();
  else if (ev.key === "/" && !typing) { ev.preventDefault(); $("q").focus(); }
});
addEventListener("popstate", readAddress); addEventListener("hashchange", readAddress);
new ResizeObserver(() => stage.resize()).observe($("stage"));
wide.addEventListener("change", () => { document.body.classList.remove("open"); stage.show(wide.matches); });

readAddress();
setSky(["day", "night", "plain"].includes(kept("sky")) ? kept("sky") : "night");
showPlay();
