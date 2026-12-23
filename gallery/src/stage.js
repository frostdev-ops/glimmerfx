// SPDX-License-Identifier: MIT
// The large picture: one to six films over a background, tinted and sped up while they run. The films are white light on black, so everything is
// done with a canvas' blend modes. That also works from the disk, where a page may draw a film but not read its pixels (WebGL would refuse).

const GROUND = "#15130f";                      // the page's own ground, as in page.css
const MAN = new Path2D("M0-180C6-180 10-175 10-168C10-161 7-156 4.5-154L5-150C11-149 18-147 21-141C24-132 25-112 26-92C27-70 29-52 30-34C24-29 17-27 11-27L10-4C11-2 15-2 15 0L2 0L1.5-27L-1.5-27L-2 0L-15 0C-15-2 -11-2 -10-4L-11-27C-17-27 -24-29 -30-34C-29-52 -27-70 -26-92C-25-112 -24-132 -21-141C-18-147 -11-149 -5-150L-4.5-154C-7-156 -10-161 -10-168C-10-175 -6-180 0-180Z");
// an animal on four legs seen from the side, head to the right, for the effects that are made for one (-beast). Its two far legs are drawn first
const BEAST_FAR = new Path2D("M44-105L40-8L34 0L52 0L58-100ZM-50-108L-32-62L-28-6L-34 0L-16 0L-16-10L-18-66L-30-112Z");
const BEAST = new Path2D("M-112-148C-100-168-60-170-20-160C5-155 30-160 48-170C70-195 82-215 98-226L104-244L114-228C128-222 142-205 160-188C164-178 154-170 142-173C128-180 116-188 108-190C98-170 94-140 84-116L78-72L80-10L86 0L68 0L64-70L56-100C30-90-30-90-62-104L-66-62L-58-8L-52 0L-72 0L-82-58L-98-100C-108-110-114-122-116-136C-130-124-134-100-132-72C-146-98-144-136-112-148Z");
const BEAST_SIZE = 1.25;                        // as large as the one of the films (tools/film_render.py, horse)
const isBeast = info => info.name.endsWith("-beast");
const LOW = new Set(["ground", "blast", "wave", "column", "cloud", "sky", "hole"]);     // these are placed on the ground, the others at a height
const HEIGHT = { cast: 1.15, hit: 1.15, bolt: 1.25, beam: 1.25, cone: 1.25, aura: 1, orb: 1.3 }, OWN = { "orb-flame": .6, "orb-blade": 1, "orb-lamp": 1.6, "orb-sun": 1.5 };      // as tools/stages.json has them
// on somebody each kind sits here, metres above the feet, when nobody says a height (mod/src/Show.cs, Belongs)
const belongs = info => info.up ?? ({ aura: 1, orb: 1, hit: 1.05, bolt: 1.05, beam: 1.15, cone: 1.15, cast: 1.25 }[info.where] ?? 0);
const LINE = { half: 2.5, high: HEIGHT.beam, man: 2.9 };        // the films of beams: 5 m long at this height, somebody a little beyond each end
const FIRE = [255, 122, 46];                   // FxTint.Fire: what burns is filmed in it
// a tint under which it burns in the colours of real fire; any other makes flames of its own colour (mod/shaders/motion.hlsl, warm: in linear light)
const isWarm = tint => { const [r, g, b] = rgb(tint); return r > g && g > b && (r / 255) ** 2.2 > 2.5 * (b / 255) ** 2.2; };
const isCold = (info, tint) => !!info.fire && !!tint && !isWarm(tint);

// What the camera saw when nobody wrote it down: metres across the picture, and where ground and horizon are (0 top, 1 bottom)
function cameraOf(info) {
  const f = info.film ?? {}, low = LOW.has(info.where), high = info.up ?? OWN[info.name] ?? HEIGHT[info.where] ?? 0;
  const metres = f.metres ?? Math.max(1, info.metres) * (info.line ? 7 / Math.max(1, info.metres) : 1.35);
  const ground = f.ground ?? (low || high === 0 ? .62 : .5 + high / metres);        // what stands at the feet leaves room for somebody above them
  return { metres, ground, horizon: f.horizon ?? (low ? .12 : .4), own: ground - high / metres };
}

const SKIES = {
  day: { sky: ["#54738f", "#8fa3ab", "#c3c2b2"], hills: ["#9aa59b", "#7c8b78", "#5c6b50"], tree: "#46543e", ground: ["#8b9067", "#66713f", "#48532c"], blades: ["#7f8a4c", "#93995c", "#5a6735", "#a39f6b"], patch: ["rgba(150,146,96,.20)", "rgba(52,64,30,.24)"], haze: "rgba(150,160,132,.85)", man: "#2b2925", rim: "rgba(255,246,224,.35)", glow: .16 },
  night: { sky: ["#06080f", "#0f1522", "#1f2938"], hills: ["#161e29", "#10161e", "#0b1014"], tree: "#080c10", ground: ["#1a2325", "#131b1a", "#0c110f"], blades: ["#202c29", "#2a3a35", "#18221f", "#30403a"], patch: ["rgba(60,74,76,.12)", "rgba(0,0,0,.25)"], haze: "rgba(20,28,34,.9)", man: "#05070b", rim: "rgba(160,185,225,.42)", glow: .55 },
};

const canvasOf = (w, h) => Object.assign(document.createElement("canvas"), { width: w, height: h });
const chance = (x, y, n) => { const v = Math.sin(x * 127.1 + y * 311.7 + n * 74.7) * 43758.5453; return v - Math.floor(v); };

/** A meadow in true perspective, so that a larger effect really looks larger: blades of grass and patches lie at fixed places in the world. */
function paintLand(c, W, H, sky, horizon, ground, perMetre, focal) {
  const k = SKIES[sky], high = (ground - horizon) / perMetre, fill = (y0, y1, stops) => { const g = c.createLinearGradient(0, y0, 0, y1); stops.forEach((s, i) => g.addColorStop(i / (stops.length - 1), s)); return g; };
  if (horizon > 0) {
    c.fillStyle = fill(Math.min(0, horizon - H * .8), horizon, k.sky); c.fillRect(0, 0, W, horizon + 1);
    if (sky === "night") for (let i = 0; i < 90; i++) { c.fillStyle = `rgba(220,230,255,${.1 + .4 * chance(i, 1, 1) ** 3})`; c.fillRect(chance(i, 2, 2) * W, chance(i, 3, 3) * horizon * .85, 1.3, 1.3); }
    k.hills.forEach((tone, i) => {
      const lift = H * [.13, .08, .035][i], wide = W * [.9, .62, .45][i];
      c.fillStyle = tone; c.beginPath(); c.moveTo(0, horizon + 2);
      for (let x = 0; x <= W + 8; x += 8) c.lineTo(x, horizon - lift * (.55 + .3 * Math.sin(x / wide * 6.3 + i * 2.1) + .15 * Math.sin(x / wide * 17 + i)));
      c.lineTo(W, horizon + 2); c.fill();
      if (i === 1) for (let n = 0; n < 46; n++) {
        const x = chance(n, 7, 1) * W, tall = H * (.022 + .035 * chance(n, 8, 2)), foot = horizon - H * .012 - chance(n, 9, 3) * H * .02;
        c.fillStyle = k.tree; c.beginPath(); c.moveTo(x, foot - tall); c.lineTo(x + tall * .24, foot); c.lineTo(x - tall * .24, foot); c.fill();
      }
    });
  }
  const top = Math.max(0, horizon);
  c.save(); c.beginPath(); c.rect(0, top, W, H - top); c.clip();
  c.fillStyle = fill(horizon, Math.max(H, horizon + (ground - horizon) * 1.9), k.ground); c.fillRect(0, top, W, H - top);
  const at = (x, z) => [W / 2 + x * focal / z, horizon + high * focal / z, focal / z], far = focal / perMetre;
  const cells = (size, from, to, draw) => {
    for (let z = Math.ceil((far + to) / size); z > (far + from) / size; z--) {
      const half = W / 2 / (focal / Math.max(.2, z * size)) + size;
      for (let x = Math.floor(-half / size); x <= half / size; x++) draw((x + chance(x, z, 1)) * size, Math.max(.3, (z - chance(x, z, 2)) * size), x, z);
    }
  };
  const wide = W / perMetre, size = 2 ** Math.round(Math.log2(wide / 46));
  cells(size * 9, -far, far * 4, (x, z, i, j) => {
    const [px, py, s] = at(x, z), r = size * (4 + 6 * chance(i, j, 3)) * s;
    if (py - r > H || r < 2) return;
    const tone = k.patch[chance(i, j, 4) > .5 ? 1 : 0], soft = c.createRadialGradient(0, 0, 0, 0, 0, r); soft.addColorStop(0, tone); soft.addColorStop(.4, tone); soft.addColorStop(1, tone.replace(/[\d.]+\)$/, "0)"));
    c.save(); c.translate(px, py); c.scale(1, Math.max(.02, Math.min(.9, high / z))); c.fillStyle = soft; c.fillRect(-r, -r, 2 * r, 2 * r); c.restore();
  });
  c.lineCap = "round";
  cells(size, -far, far * 2.4, (x, z, i, j) => {
    const [px, py, s] = at(x, z), tall = (.12 + .2 * chance(i, j, 5)) * Math.max(1, size * 1.3) * s;
    if (py - tall > H || tall < 1.4 || chance(i, j, 9) < .3) return;
    c.strokeStyle = k.blades[Math.floor(chance(i, j, 6) * 4)]; c.lineWidth = Math.max(.7, tall * .07);
    c.globalAlpha = Math.min(1, tall / 5) * .8;
    for (let b = 0; b < 4; b++) {
      const lean = (chance(i, j, 10 + b) - .5) * tall * .9, foot = (chance(i, j, 20 + b) - .5) * tall * .7, up = tall * (.55 + .45 * chance(i, j, 30 + b));
      c.beginPath(); c.moveTo(px + foot, py); c.quadraticCurveTo(px + foot + lean * .2, py - up * .6, px + foot + lean, py - up); c.stroke();
    }
  });
  c.globalAlpha = 1; c.restore();
  if (horizon > 0) { const haze = c.createLinearGradient(0, horizon, 0, horizon + (ground - horizon) * .7); haze.addColorStop(0, k.haze); haze.addColorStop(1, k.haze.replace(/[\d.]+\)$/, "0)")); c.fillStyle = haze; c.fillRect(0, horizon - 1, W, (ground - horizon) * .7); }
}

/** makeStage(canvas, { infoOf, filmOf, onTime }): set(steps), play(), pause(), seek(t), background, man, resize() */
function makeStage(canvas, { infoOf, filmOf, stillOf, onTime }) {
  const N = 480, c = canvas.getContext("2d", { alpha: false }), light = canvasOf(N, N), through = canvasOf(N, N), rim = canvasOf(N, N), kept = canvasOf(N, N), core = canvasOf(N, N), glow = canvasOf(24, 24), land = canvasOf(8, 8);
  const lc = light.getContext("2d"), cc = core.getContext("2d"), gc = glow.getContext("2d"), bc = land.getContext("2d"), tc = through.getContext("2d"), kc = kept.getContext("2d"), rc = rim.getContext("2d");
  // black round the rim, clear inside: a film that runs over its edge fades out there and is not cut
  for (const [x, y] of [[1, 0], [0, 1]]) for (const far of [0, N]) { const g = rc.createLinearGradient(x * far, y * far, x * Math.abs(far - N * .07), y * Math.abs(far - N * .07)); g.addColorStop(0, "#000"); g.addColorStop(1, "transparent"); rc.fillStyle = g; rc.fillRect(0, 0, N, N); }
  let voices = [], t = 0, last = 0, playing = false, shown = true, dirty = true, landKey = "", W = 0, H = 0, dpr = 1;
  const self = { background: "night", man: true, set, play, pause, seek, resize, show, get playing() { return playing; }, get time() { return t; }, get length() { return cycle(); } };

  function set(steps) {
    const old = voices;
    voices = steps.map((s, i) => {
      const src = filmOf(s), same = old.find(v => v.src === src && v.info.name === s.name && !v.taken) ?? null;       // without films every src is null
      if (same) { same.taken = true; same.step = s; return same; }
      const video = src ? Object.assign(document.createElement("video"), { muted: true, playsInline: true, preload: "auto", src }) : null, still = new Image();
      const v = { src, video, still, step: s, info: infoOf(s.name), taken: true };
      still.onload = () => { dirty = true; }; if (video) { video.onseeked = still.onload; video.onloadeddata = () => { if (!playing) place(v, true); dirty = true; }; }
      const at = stillOf(s); if (at) still.src = at;
      return v;
    });
    for (const v of old) if (!v.taken) { v.video?.pause(); v.video?.removeAttribute("src"); v.video?.load(); }
    const fresh = voices.length !== old.length || voices.some((v, i) => v !== old[i]);
    for (const v of voices) v.taken = false;
    if (fresh) { t = 0; for (const v of voices) v.video?.pause(); }
    dirty = true;
  }

  const lasts = v => (v.video?.duration || v.info.film?.seconds || v.info.seconds || 3);
  const loops = v => v.info.seconds === 0;
  const free = () => voices.length === 1 && loops(voices[0]) && !voices[0].step.for;     // one loop by itself never starts again
  function cycle() {
    if (!voices.length) return 0;
    if (free()) return lasts(voices[0]) / voices[0].step.speed;
    const ends = voices.map(v => v.step.at / 1000 + (loops(v) ? (v.step.for ?? 0) / 1000 : lasts(v) / v.step.speed));
    const end = Math.max(...ends);
    return voices.some(v => loops(v) && !v.step.for) ? Math.max(end, Math.max(...voices.filter(v => loops(v) && !v.step.for).map(v => v.step.at / 1000)) + 3) : end;
  }

  function play() { playing = true; last = 0; }
  function pause() { playing = false; for (const v of voices) v.video?.pause(); onTime?.(t, cycle(), false); }
  function seek(to) { t = to; dirty = true; for (const v of voices) place(v, true); onTime?.(t, cycle(), playing); }
  function show(on) { shown = on; if (!on) for (const v of voices) v.video?.pause(); last = 0; dirty = true; }

  // where in its film a voice is now; null: it has not begun or is over
  function local(v) {
    const since = t - v.step.at / 1000;
    if (since < 0) return null;
    if (loops(v)) return v.step.for && since > v.step.for / 1000 ? null : since * v.step.speed % lasts(v);
    return since * v.step.speed < lasts(v) ? since * v.step.speed : null;
  }

  function place(v, exact) {
    const now = local(v), video = v.video;
    v.on = now !== null;
    if (!video || video.readyState < 1) return;
    if (!v.on) { if (!video.paused) video.pause(); return; }
    const off = Math.abs(video.currentTime - now), away = Math.min(off, lasts(v) - off);
    if (exact || away > (video.paused ? .04 : .25)) if (!video.seeking) video.currentTime = now;
    if (playing && shown) {
      video.loop = loops(v);
      const rate = Math.min(16, Math.max(.0625, v.step.speed));
      if (video.playbackRate !== rate) video.playbackRate = rate;
      if (video.paused) video.play().catch(() => {});
    } else if (!video.paused) video.pause();
  }

  function resize() {
    dpr = Math.min(2, devicePixelRatio || 1);
    const r = canvas.getBoundingClientRect(), w = Math.round(r.width * dpr), h = Math.round(r.height * dpr);
    if (w && h && (w !== W || h !== H)) { canvas.width = W = w; canvas.height = H = h; }
    dirty = true;
  }

  // pixels for a metre, the ground's height and each film's box
  function layout() {
    const cams = voices.map(v => cameraOf(v.info)), high = H - 38 * dpr, fit = Math.min(W, high) * .97, many = voices.length > 1;          // the buttons lie over the last strip
    // several: at a place all of them are at that place and "up" counts from there; on somebody each sits where its kind belongs. Ahead is to the right
    // with a beam: from one end of the line to the other, each at its place along it
    const steps = voices.map(v => v.step), lined = onLine(steps, infoOf), being = many && !lined && onSomebody(steps, infoOf), air = many && !being && !voices.some(v => LOW.has(v.info.where)) ? 1.15 : 0;
    const spots = voices.map((v, i) => {
      if (!many) return { x: v.step.side ?? 0, up: (cams[i].ground - cams[i].own) * cams[i].metres + v.step.up };
      const lean = being && v.info.where === "cast" ? .36 : v.info.where === "cone" ? cams[i].metres * v.step.size * .36 : 0;
      if (lined && v.info.line) return { x: v.step.ahead ?? 0, up: LINE.high + v.step.up, near: v.step.side ?? 0 };
      if (lined) {
        const { where } = v.info, along = v.step.along ?? (where === "bolt" ? .5 : 0), end = along === 0 || along === 1, body = where === "aura" || where === "orb";        // a bolt without a place flies: it is shown on its way
        return { x: (2 * along - 1) * (end && body ? LINE.man : LINE.half) + lean + (v.step.ahead ?? 0), near: v.step.side ?? 0,
          up: end ? v.step.up || (v.info.up ?? (body ? belongs(v.info) : LOW.has(where) ? 0 : LINE.high)) : LINE.high + v.step.up };
      }
      return { x: lean + (v.step.ahead ?? 0), up: air + (v.step.up || (being ? belongs(v.info) : 0)), near: v.step.side ?? 0 };
    });
    const across = voices.map((v, i) => cams[i].metres * (v.info.line ? 1 : v.step.size));               // a line gets thicker with its size, not longer
    const ends = voices.map((v, i) => [spots[i].x - across[i] / 2, spots[i].x + across[i] / 2]);
    if (lined) ends.push([-LINE.man - .3, LINE.man + .3]);
    const left = Math.min(...ends.map(e => e[0])), right = Math.max(...ends.map(e => e[1])), middle = many ? (left + right) / 2 : 0;
    const grown = many ? Math.max((right - left) * Math.max(.6, fit / (W * .96)), ...across) : across[0], plain = Math.max(...cams.map(k => k.metres));
    // never closer than this: a person has to fit in, or nobody can tell how small it is
    const tall = voices.some(v => isBeast(v.info)) ? 3.3 : 2.15;          // metres that have to fit above the ground
    const S = Math.min(high / tall, many ? fit / grown : fit / Math.sqrt(grown * plain)), lead = cams[voices.findIndex((v, i) => cams[i].metres === plain)];
    const ground = Math.min(high - 4 * dpr, high / 2 + (lead.ground - .5) * lead.metres * S);
    const horizon = Math.min(ground - .5 * S * Math.min(1, lead.metres / 4), ground - (lead.ground - lead.horizon) * Math.max(fit, 2 * S));
    const boxes = voices.map((v, i) => {
      const k = cams[i], wide = across[i] * S, high = k.metres * v.step.size * S, y = ground - spots[i].up * S + (spots[i].near ?? 0) * S * .3;    // its place: it grows from there
      return { x: W / 2 - wide / 2 + (spots[i].x - middle) * S, y: y - k.own * high, wide, high };
    });
    return { S, ground, horizon, boxes, being, lined, middle, focal: 1.072 * fit, lead: voices[cams.indexOf(lead)] };
  }

  function men({ info }, { S, being, lined, middle }) {
    if (lined) return [-LINE.man - middle, LINE.man - middle];
    if (being) return [-middle];
    const beside = Math.min(W / 2 / S - .5, Math.max(.75, info.metres / 2 + .45));
    if (info.line) { const x = Math.min(W / 2 / S - .3, 2.9); return [-x, x]; }
    if (info.where === "bolt") return [-Math.min(W / 2 / S - .5, cameraOf(info).metres * .46)];         // who threw it, behind the tail
    return { cast: [-.36], aura: [0], hit: [.24], wave: [0], cone: [-cameraOf(info).metres * .4] }[info.where] ?? [-beside];
  }

  function drawLand(at) {
    const key = [W, H, self.background, self.man, at.S.toFixed(2), at.ground | 0, at.horizon | 0, at.lead.info.name, at.being, at.lined, at.middle.toFixed(2), voices.some(v => isBeast(v.info))].join();
    if (key === landKey) return;
    landKey = key;
    if (land.width !== W || land.height !== H) { land.width = W; land.height = H; }
    const k = SKIES[self.background];
    if (k) paintLand(bc, W, H, self.background, at.horizon, at.ground, at.S, at.focal);
    else {
      bc.fillStyle = GROUND; bc.fillRect(0, 0, W, H);
      if (self.man) { bc.strokeStyle = "rgba(255,255,255,.14)"; bc.lineWidth = dpr; bc.beginPath(); bc.moveTo(W * .06, at.ground); bc.lineTo(W * .94, at.ground); bc.stroke(); }
    }
    if (!self.man) return;
    const beast = voices.some(v => isBeast(v.info));
    for (const x of men(at.lead, at)) {
      const px = W / 2 + x * at.S;
      if (k) { bc.fillStyle = "rgba(0,0,0,.28)"; bc.beginPath(); bc.ellipse(px, at.ground, (beast ? 1.3 : .42) * at.S, .1 * at.S, 0, 0, 7); bc.fill(); }
      const size = at.S / 100 * (beast ? BEAST_SIZE : 1);
      bc.save(); bc.translate(px - (beast ? 15 * size : 0), at.ground); bc.scale(size, size);                    // the animal's middle, not its hips
      bc.fillStyle = k ? k.man : "#3a362f"; if (beast) bc.fill(BEAST_FAR); bc.fill(beast ? BEAST : MAN);
      if (k) { bc.strokeStyle = k.rim; bc.lineWidth = Math.max(1.4, 110 * dpr / at.S) / (beast ? BEAST_SIZE : 1); bc.stroke(beast ? BEAST : MAN); }
      bc.restore();
    }
  }

  // one film's light, in this step's tint and brightness, into "light"
  function shine(v) {
    const { step: s, info, video, still } = v, from = video && video.readyState >= 2 ? video : still.complete && still.naturalWidth ? still : null;
    if (!from || from === still && playing && !v.on) return false;
    const cold = isCold(info, s.tint), real = info.fire && !cold, pack = from === video ? (cold && info.film?.pale ? info.film.palePack : info.film?.pack) ?? "" : "", sh = from.videoHeight || from.naturalHeight, square = (from.videoWidth || from.naturalWidth) / (1 + pack.length);      // the squares of a film: gallery/build.py, packed
    const draw = (ctx, what, mirrored) => { ctx.save(); if (mirrored) { ctx.translate(N, 0); ctx.scale(-1, 1); } ctx.drawImage(from, square * (pack.indexOf(what) + 1), 0, square, sh, 0, 0, N, N); ctx.restore(); };
    // the amount cannot be seen in a film: fewer is drawn fainter, more is drawn again the other way round
    const pour = (ctx, what) => {
      ctx.globalCompositeOperation = "source-over"; ctx.globalAlpha = 1; ctx.fillStyle = "#000"; ctx.fillRect(0, 0, N, N); ctx.globalCompositeOperation = "lighter";
      for (const [gain, mirrored] of [[s.brightness * Math.min(1, s.count)], [s.count > 1 ? s.brightness * Math.min(1.5, s.count - 1) * .8 : 0, true]])
        for (let g = Math.min(4, gain); g > .01; g -= 1) { ctx.globalAlpha = Math.min(1, g); draw(ctx, what, mirrored); }
      ctx.globalAlpha = 1;
    };
    pour(lc, "light");
    const keeps = pack.includes("A") && s.tint && !real;                                    // leaves, dust, bone: a tint passes them by, so they wait outside
    if (keeps) { pour(kc, "A"); lc.globalCompositeOperation = "difference"; lc.drawImage(kept, 0, 0); }
    if (real) {                 // a warm tint only shifts it
      lc.globalCompositeOperation = "multiply"; lc.fillStyle = `rgb(${rgb(wears(s, info)).map((x, i) => Math.min(255, x / FIRE[i] * 255)).join()})`; lc.fillRect(0, 0, N, N);
    } else if (s.tint) {
      const [r, g, b] = rgb(s.tint);
      if (cold) { lc.globalCompositeOperation = "saturation"; lc.fillStyle = "#808080"; lc.fillRect(0, 0, N, N); }
      // where it is brightest a tinted light still looks white: that part is the film times itself, twice
      cc.globalCompositeOperation = "copy"; cc.drawImage(light, 0, 0);
      cc.globalCompositeOperation = "multiply"; cc.drawImage(core, 0, 0); cc.drawImage(core, 0, 0);
      cc.fillStyle = `rgb(${[r, g, b].map(x => (255 - x) * .8).join()})`; cc.fillRect(0, 0, N, N);
      lc.globalCompositeOperation = "multiply"; lc.fillStyle = s.tint; lc.fillRect(0, 0, N, N);
      lc.globalCompositeOperation = "lighter"; lc.drawImage(core, 0, 0);
    }
    if (keeps) { lc.globalCompositeOperation = "lighter"; lc.drawImage(kept, 0, 0); }
    lc.globalCompositeOperation = "source-over"; lc.drawImage(rim, 0, 0);
    if (!pack.includes("T")) return "light";
    tc.globalCompositeOperation = "copy"; draw(tc, "T");
    tc.globalCompositeOperation = "destination-out"; tc.drawImage(rim, 0, 0);                  // clear at the rim: nothing is taken away there
    return "both";
  }

  function draw() {
    if (!W || !H || !voices.length) return;
    const at = layout();
    drawLand(at);
    c.globalCompositeOperation = "source-over"; c.globalAlpha = 1; c.drawImage(land, 0, 0);
    voices.forEach((v, i) => {
      if (playing && !v.on) return;
      const lit = shine(v), { x, y, wide, high } = at.boxes[i];
      if (!lit) return;
      const k = SKIES[self.background];
      if (k) {            // its light on the grass: the film, shrunk to a few pixels and laid flat
        gc.globalCompositeOperation = "copy"; gc.drawImage(light, 0, 0, 24, 24);
        gc.globalCompositeOperation = "destination-in"; const g = gc.createRadialGradient(12, 12, 0, 12, 12, 12); g.addColorStop(0, "#000"); g.addColorStop(1, "transparent"); gc.fillStyle = g; gc.fillRect(0, 0, 24, 24);
        const flat = Math.min(.5, Math.max(.16, (at.ground - at.horizon) / at.focal));
        c.globalCompositeOperation = "screen"; c.globalAlpha = k.glow; c.drawImage(glow, x - wide * .4, at.ground - wide * .9 * flat, wide * 1.8, wide * 1.8 * flat);
      }
      c.globalAlpha = 1;
      if (lit === "both") { c.globalCompositeOperation = "multiply"; c.drawImage(through, x, y, wide, high); }
      c.globalCompositeOperation = "screen"; c.drawImage(light, x, y, wide, high);
    });
  }

  function frame(now) {
    requestAnimationFrame(frame);
    if (!shown || document.hidden) { last = 0; return; }
    const ready = voices.every(v => !v.video || v.video.readyState >= 3 || v.video.error);
    if (playing && voices.length && ready) {
      if (last) t += Math.min(.1, (now - last) / 1000);
      const end = cycle();
      if (free()) t %= end * 1000; else if (t > end + .7) t = 0;
      for (const v of voices) place(v);
      onTime?.(free() ? t % end : Math.min(t, end), end, true);
      dirty = true;
    }
    last = now;
    if (dirty) { dirty = false; draw(); }
  }
  requestAnimationFrame(frame);
  return self;
}
