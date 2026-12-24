// shoot.mjs — renders the Ctrl-Print UI mockups to PNG with headless Chrome.
// Deterministic: hand-written HTML + real ₱ amounts, never an image model.
//
//   cd design/mockups && npm install && node shoot.mjs
//
// Output: design/shots/<nn>-<direction>-<screen>.png  (1800 × 1125 at 1.25×)

import { mkdir } from "node:fs/promises";
import { existsSync } from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import puppeteer from "puppeteer-core";

const here = path.dirname(fileURLToPath(import.meta.url));
const outDir = path.resolve(here, "..", "shots");
await mkdir(outDir, { recursive: true });

const CHROME =
  [
    "C:/Program Files/Google/Chrome/Application/chrome.exe",
    "C:/Program Files (x86)/Google/Chrome/Application/chrome.exe",
    "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
    "C:/Program Files/Microsoft/Edge/Application/msedge.exe",
  ].find((p) => existsSync(p)) || "";

const DIRECTIONS = [
  ["01-counter-pos", "01-counter-pos"],
  ["02-ocean-studio", "02-ocean-studio"],
  ["03-night-counter", "03-night-counter"],
  ["04-paper-minimal", "04-paper-minimal"],
  ["05-ink-playful", "05-ink-playful"],
];

const SCREENS = [
  ["dashboard", "dashboard"],
  ["new-job", "new-job"],
];

// The chosen direction (04 Paper Minimal) also has a Printing / Processing screen.
const WINNER_SCREENS = {
  "04-paper-minimal": [["printing", "printing"]],
};

const only = process.argv[2]; // optional direction prefix filter
const browser = await puppeteer.launch({
  executablePath: CHROME || undefined,
  headless: "new",
  args: ["--no-sandbox", "--font-render-hinting=none", "--force-color-profile=srgb"],
});
const page = await browser.newPage();
await page.setViewport({ width: 1500, height: 1000, deviceScaleFactor: 1.25 });

for (const [file, slug] of DIRECTIONS) {
  if (only && !slug.startsWith(only)) continue;
  const url = pathToFileURL(path.join(here, `${file}.html`)).href;
  await page.goto(url, { waitUntil: "networkidle0", timeout: 60000 });
  await page.evaluate(() => document.fonts && document.fonts.ready);
  for (const [id, name] of [...SCREENS, ...(WINNER_SCREENS[slug] || [])]) {
    const el = await page.$(`#screen-${id}`);
    if (!el) {
      console.error(`missing #screen-${id} in ${file}.html`);
      continue;
    }
    const out = path.join(outDir, `${slug}-${name}.png`);
    await el.screenshot({ path: out, type: "png" });
    console.log(out);
  }
}
await browser.close();
console.log("done");
