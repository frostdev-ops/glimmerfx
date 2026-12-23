// SPDX-License-Identifier: MIT
// Opens the built page in a browser without a window, uses it, and takes pictures: node shots.mjs PAGE_DIR OUT_DIR [disk|web]
// It says what went wrong in the page (errors, requests to anywhere else, sideways scrolling) and ends with 1 then.
import { createRequire } from "node:module";
import { createServer } from "node:http";
import { readFile, mkdir } from "node:fs/promises";
import { join, resolve, extname } from "node:path";
import { pathToFileURL } from "node:url";

const [dir, out, how = "web"] = process.argv.slice(2), { chromium } = createRequire(import.meta.url)(process.env.KILN_PW_PKG ?? "playwright");
const KINDS = { ".html": "text/html", ".json": "application/json", ".mp4": "video/mp4", ".jpg": "image/jpeg", ".txt": "text/plain" };
const server = createServer(async (q, a) => {
  try {
    const path = join(dir, decodeURIComponent(new URL(q.url, "http://x").pathname).replace(/\/$/, "/index.html")), body = await readFile(path), m = /bytes=(\d+)-(\d*)/.exec(q.headers.range ?? "");
    const head = { "Content-Type": KINDS[extname(path)] ?? "application/octet-stream", "Accept-Ranges": "bytes" };
    if (!m) return a.writeHead(200, { ...head, "Content-Length": body.length }).end(body);
    const from = +m[1], to = m[2] ? +m[2] : body.length - 1;
    a.writeHead(206, { ...head, "Content-Range": `bytes ${from}-${to}/${body.length}`, "Content-Length": to - from + 1 }).end(body.subarray(from, to + 1));
  } catch { a.writeHead(404).end(); }
}).listen(0, "127.0.0.1");
await new Promise(r => server.once("listening", r));
const base = how === "disk" ? pathToFileURL(resolve(dir, "index.html")).href : `http://127.0.0.1:${server.address().port}/`;
await mkdir(out, { recursive: true });
const browser = await chromium.launch(), wrong = [];

// data: a function that changes what the page knows before it starts, for what the catalog does not have today
async function open(name, size, more = {}, hash = "", data) {
  const context = await browser.newContext({ viewport: size, ...more }), page = await context.newPage();
  page.on("pageerror", e => wrong.push(`${name}: ${e.message}`));
  page.on("console", m => { if (m.type() === "error" && !/favicon/.test(m.text()) && !(process.env.SOME_FILMS && /404|ERR_FILE_NOT_FOUND/.test(m.text()))) wrong.push(`${name}: ${m.text()}`); });      // SOME_FILMS=1: not all films are there, and that is known
  page.on("request", r => { if (!r.url().startsWith(base.replace(/index\.html$/, "")) && !/^(data|blob):/.test(r.url())) wrong.push(`${name}: asks for ${r.url()}`); });
  if (data) await page.route(u => u.href.startsWith(base) && /(\/|index\.html)$/.test(u.pathname), async r => {
    const text = await readFile(join(dir, "index.html"), "utf8"), [head, rest] = text.split('<script type="application/json" id="data">'), end = rest.indexOf("</script>"), all = JSON.parse(rest.slice(0, end)); data(all);
    await r.fulfill({ contentType: "text/html", body: head + '<script type="application/json" id="data">' + JSON.stringify(all).replaceAll("<", "\\u003c") + rest.slice(end) });
  });
  await page.goto(base + hash);
  const shot = async (what, wait = 700) => { await page.waitForTimeout(wait); await page.screenshot({ path: join(out, `${name}-${what}.png`) }); const over = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth); if (over > 0) wrong.push(`${name}-${what}: ${over} px too wide`); };
  return { page, shot, context };
}
const { default: run } = await import(pathToFileURL(resolve(process.env.SHOTS ?? join(import.meta.dirname, "tour.mjs"))).href);
await run({ open, wrong });
await browser.close(); server.close();
console.log(wrong.length ? [...new Set(wrong)].join("\n") : "nothing wrong in the page");
process.exit(wrong.length ? 1 : 0);
