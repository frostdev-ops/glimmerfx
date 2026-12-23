// SPDX-License-Identifier: MIT
// What shots.mjs does on the page, and the pictures it takes on the way. PART=wide, phone, quiet or line does one part.
export default async function tour({ open, wrong }) {
  const is = (what, got, want) => { if (String(got) !== String(want)) wrong.push(`${what}: ${got}, not ${want}`); };
  const at = (page, part) => page.evaluate(p => { const t = document.getElementById("time"); t.value = p * 1000; t.dispatchEvent(new Event("input")); }, part);   // a moment of the film, held
  const code = async page => (await page.textContent("#code")).replace(/\s+/g, " "), hash = page => page.evaluate(() => location.hash), running = page => page.locator(".film.on").count();
  const parts = process.env.PART ? [process.env.PART] : ["wide", "phone", "quiet", "line"];
  if (parts.includes("wide")) {
    const { page, shot, context } = await open("wide", { width: 1440, height: 900 });
    await shot("1-start", 2500);
    await page.waitForSelector(".film.on", { timeout: 8000 }).catch(() => wrong.push("no film runs in the grid"));
    await page.click("[data-name=hit-star]"); is("its own colour", await code(page), `"vfx": { "name": "glimmerfx:hit-star", "tint": "#fff0c8" }`);
    await page.click("[title=frost]"); await page.waitForTimeout(600); await at(page, .12); await shot("2-frost", 500);
    is("tint in the text", await code(page), `"vfx": { "name": "glimmerfx:hit-star", "tint": "#8fd9ff" }`);
    await page.click("[data-sky=day]"); await shot("3-day", 500);
    await page.fill("#q", "ice"); await page.waitForTimeout(400); await shot("4-search");
    is("the address", await hash(page), "#hit-star~tint=frost&q=ice");
    await page.fill("#q", ""); await page.click("#tints .own"); await page.click("[data-sky=night]"); await page.click("[data-name=ground-rim]"); await page.click("#add"); await page.waitForTimeout(600); await at(page, .25); await shot("5-two", 500);
    is("two lanes", await page.locator("#lanes li").count(), 2);
    await page.click("[role=tab]:nth-child(2)"); await page.click("[title=holy]"); await page.click("[data-sky=plain]"); await shot("6-plain", 500);
    await page.click("#start"); await shot("7-steps", 400); await page.keyboard.press("Escape");
    await page.click("#reset"); await page.click("[data-name=bolt-flame]"); await page.click("[data-sky=night]"); await page.waitForTimeout(500); await at(page, .4); await shot("8-line", 500);
    await page.click("#tints .own"); await page.click("[data-name=hit-flame]"); is("fire has its own colour", await page.textContent("#tint-name"), "fire, as made");
    is("and needs no word in C#", await code(page), `Fx.Play("hit-flame", at);`);
    await page.click("[role=tab]:nth-child(1)"); is("but one in a block file", await code(page), `"vfx": { "name": "glimmerfx:hit-flame", "tint": "#ff7a2e" }`); await page.click("[role=tab]:nth-child(2)");
    await page.click("[title=white]"); is("a pale fire", await code(page), `Fx.Play("hit-flame tint=white", at);`); await page.waitForTimeout(400); await at(page, .3); await shot("9-pale", 400);
    await context.close();
  }
  if (parts.includes("phone")) {
    const { page, shot, context } = await open("phone", { width: 390, height: 844 }, { deviceScaleFactor: 2, hasTouch: true, isMobile: true });
    await shot("1-start", 1800);
    await page.tap("[data-name=hit-star]"); await page.waitForTimeout(900); await at(page, .12); await shot("2-effect", 500);
    await page.evaluate(() => document.getElementById("bench").scrollTo(0, 9999)); await shot("3-below", 300);
    await page.goBack(); await page.waitForTimeout(400);
    is("back closes the effect", await page.evaluate(() => document.body.classList.contains("open")), false);
    await context.close();
  }
  if (parts.includes("line")) {
    // a sequence with a beam in it: each part at its place along the line, and the text that plays it from one point to another
    const lance = { name: "test-lance", about: "A hand opens, a ray crosses, a star flares at the end.", class: "strong", steps: ["cast-star tint=#ffd070 size=0.8", "beam-ray at=120 tint=#ffb84d size=1.15", "hit-star along=1 at=180 tint=#ffe08a size=0.7"] };
    const { page, shot, context } = await open("line", { width: 1200, height: 800 }, {}, "", d => { d.sequences.push(lance); });
    await page.click("[data-name=test-lance]"); await page.click("[role=tab]:nth-child(2)"); await page.waitForTimeout(700); await at(page, .3); await shot("1-made", 600);
    is("a line by its name", await code(page), `Fx.Line("test-lance", from, to);`);
    // a tint reaches all of it, and "natural" gives it its own colours back
    await page.click("[title=violet]"); await page.waitForTimeout(400); await at(page, .3); await shot("1-tinted", 400);
    is("a tint for all of it", await code(page), `Fx.Line("test-lance tint=violet", from, to);`);
    await page.click("#tints .own"); is("its own colours again", await code(page), `Fx.Line("test-lance", from, to);`);
    is("three lanes", await page.locator("#lanes li").count(), 3);
    const spot = page.locator("[data-key=along]"); is("the hand has a place on the line", await spot.isVisible(), true);
    await page.click("#lanes li:nth-child(2) .who-is"); is("the beam has none", await spot.isVisible(), false);
    await page.click("#lanes li:nth-child(3) .who-is"); is("the star's place", await spot.locator("[type=text]").inputValue(), "1");
    await spot.locator("[type=range]").focus(); for (let i = 0; i < 10; i++) await page.keyboard.press("ArrowLeft"); await at(page, .3); await shot("2-middle", 600);
    is("the star in the middle", (await code(page)).includes(`"hit-star tint=#ffe08a size=0.7 along=0.5 at=180"); Fx.Line("my-mod:my-effect", from, to);`), true);
    await page.click("#lanes li:nth-child(2) .off"); is("without the beam", /along|Fx.Line/.test(await code(page)), false); is("and no place", await spot.isVisible(), false);
    await page.click("#reset"); await page.click("[data-name=beam-hold]"); await page.click("#add"); await page.waitForTimeout(500); await at(page, .3); await shot("3-own", 600);
    is("what is added to a beam begins at its end", / along=1 at=300/.test(await code(page)), true);
    await context.close();
  }
  if (parts.includes("quiet")) {
    // somebody who asked for less motion, an effect that flashes, and the page used with the keyboard alone
    const { page, shot, context } = await open("quiet", { width: 1200, height: 800 }, { reducedMotion: "reduce" }, "", d => { d.effects.find(e => e.name === "hit-star").flash = { verdict: "flashes", over: 5 }; });
    await page.waitForTimeout(1500); is("films with less motion", await running(page), 0);
    is("the stage waits", await page.getAttribute("#play", "aria-label"), "Play");
    await page.click("#calm"); await page.waitForTimeout(1200);
    await page.locator("[data-name=hit-star]").scrollIntoViewIfNeeded(); await page.hover("[data-name=hit-star]"); await page.waitForTimeout(1200);
    is("a flashing film in the grid", await page.locator("[data-name=hit-star] video").count(), 0);
    await page.click("[data-name=hit-star]"); await shot("1-flash", 900);
    is("it asks first", await page.isVisible("#flash"), true); is("and does not play", await page.getAttribute("#play", "aria-label"), "Play");
    await page.click("#flash"); await page.waitForTimeout(300); is("then it plays", await page.getAttribute("#play", "aria-label"), "Pause");
    await page.focus("[data-name=hit-star]"); await page.keyboard.press("ArrowRight"); await page.keyboard.press("Enter"); await page.waitForTimeout(300);
    const next = await page.textContent("#name"); if (next === "hit-star" || !next.startsWith("hit-")) wrong.push(`the arrow key went to ${next}`);
    await page.keyboard.press("/"); await page.keyboard.type("wolves"); await page.waitForTimeout(400); is("found with the keyboard", await page.locator(".tile:not([hidden])").count() > 0, true);
    await context.close();
  }
}
