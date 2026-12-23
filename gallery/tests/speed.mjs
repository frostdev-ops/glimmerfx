// SPDX-License-Identifier: MIT
// How smoothly the page runs with a film for every effect: scrolls through all of it for ten seconds, then stands still for ten, and counts the pictures. Effects without a film
// borrow one of the others, so this can run before all films are made. SHOTS=gallery/tests/speed.mjs node gallery/tests/shots.mjs OUT PICTURES
export default async function speed({ open, wrong }) {
  for (const [name, size, more] of [["wide", { width: 1440, height: 900 }, {}], ["phone", { width: 390, height: 844 }, { deviceScaleFactor: 2, hasTouch: true, isMobile: true }]]) {
    const { page, context } = await open(name, size, more, "", d => { const have = d.effects.filter(e => e.film?.film && !/beam-hold|orb-sun|cone-flame/.test(e.name)); d.effects.forEach((e, i) => { e.film ??= have[i % have.length].film; }); });
    await page.waitForTimeout(1500);
    for (const moving of [true, false]) {                 // once through the page, then ten seconds in one place, where as many films run as may
    if (!moving) { await page.locator("[data-name=ground-rim]").scrollIntoViewIfNeeded(); await page.waitForTimeout(4500); }
    const r = await page.evaluate(moving => new Promise(done => {
      const gaps = [], most = document.documentElement.scrollHeight - innerHeight, begun = performance.now(); let last = begun, films = 0;
      const next = now => {
        gaps.push(now - last); last = now; films = Math.max(films, document.querySelectorAll(".tile video").length);
        const part = (now - begun) / 10000;
        if (moving) scrollTo(0, most * part);
        if (part < 1) return requestAnimationFrame(next);
        gaps.sort((a, b) => a - b); done({ pictures: gaps.length, typical: gaps[gaps.length >> 1], slow: gaps[Math.floor(gaps.length * .95)], longest: gaps.at(-1), films, heap: performance.memory?.usedJSHeapSize / 1048576, nodes: document.querySelectorAll("*").length });
      };
      requestAnimationFrame(next);
    }), moving);
    console.log(`${name}, ${moving ? "scrolling" : "standing still"}: ${(r.pictures / 10).toFixed(0)} pictures a second, typical ${r.typical.toFixed(0)} ms, 95% under ${r.slow.toFixed(0)} ms, longest ${r.longest.toFixed(0)} ms, at most ${r.films} films at once, ${r.heap?.toFixed(0)} MB of script memory, ${r.nodes} elements`);
    if (r.films > 14) wrong.push(`${name}: ${r.films} films at once`);
    }
    await context.close();
  }
}
