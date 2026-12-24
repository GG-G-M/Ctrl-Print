# Ctrl+Print

**Windows print-shop billing: detects pages, paper size and colour, then prices each job from your own B&W/colour rate card.**

Drop a PDF or image on the counter PC. Ctrl+Print counts the pages, reads the paper size, classifies every page as **B&W**, **small colour**, or **full colour**, and prices the job from the shop's own rates — offline, no cloud, no login.

> Status: **Phase 1 complete — `v1.0.0` MVP calculator.** The Paper Minimal app runs offline on .NET 8 + SQLite with a WebView2 desktop shell: drop a PDF or image, see pages / paper / colour tiers, answer the small-colour ask, and save a printable job ticket. See [`CHANGELOG.md`](CHANGELOG.md) for versions.

---

## Run it

```powershell
# Build and test
dotnet build CtrlPrint.sln
dotnet test CtrlPrint.sln

# Desktop window (starts the local app itself)
src\CtrlPrint.Shell\bin\Debug\net8.0-windows\CtrlPrint.Shell.exe

# Or just the web app in a browser
dotnet run --project src\CtrlPrint.App     # http://127.0.0.1:5188
```

- **Data:** `%LOCALAPPDATA%\CtrlPrint\ctrlprint.db` and `uploads\` (set `CTRLPRINT_DATA` to use another folder).
- **Try it:** drop `samples/Reyes_Thesis_Ch1-3.pdf` on New job. It detects 24 A4 pages (18 B&W, 3 small colour, 3 full colour) and quotes **₱112** as B&W vs **₱127** as colour with binding selected.
- **Desktop shell:** starts `CtrlPrint.App` in the background on `127.0.0.1:5188` (or a free port), opens it in WebView2, and stops it when the window closes. Log: `%LOCALAPPDATA%\CtrlPrint\shell-app.log`.

## Project layout

```
src/CtrlPrint.Core        pricing engine, colour classifier, models
src/CtrlPrint.Analysis    PDF/image intake (PdfPig + PDFtoImage/PDFium + SkiaSharp)
src/CtrlPrint.Storage     SQLite store (settings, rate cards, jobs, snapshots)
src/CtrlPrint.App         Blazor Server UI — Paper Minimal (Today, New job, Ticket, Job board, Rate card, Settings)
src/CtrlPrint.Shell       WinForms + WebView2 desktop shell
tests/CtrlPrint.Core.Tests  pricing, classifier, intake and storage tests
samples/                  acceptance sample PDF + generator script
design/                   five UI directions, screenshots, shoot.mjs
```

---

## The pricing idea

**Charge by the print mode the customer chooses — not by what is only inside the file.**

A page with a small logo, stamp, or coloured table header is classified **small colour**. The app quotes both options and asks the customer:

> **3 pages have small colour**
> Print as **B&W — ₱112** (save ₱15) · Print as **Colour — ₱127**

Choosing B&W also switches the printer to grayscale (`PrintTicket`), so the receipt and the printed output always agree.

### Colour tiers

| Tier | Default rule | What happens |
|---|---|---|
| **B&W** | colour area < 0.3% (anti-aliasing noise) | priced at the B&W rate |
| **Small colour** | 0.3% – 5%, or colour confined to a small region (logo, stamp, header) | quote B&W and Colour, **ask the customer** |
| **Full colour** | > 5%, or a large colour region / photo | priced at the Colour rate |

Thresholds are shop-configurable (Strict 0.5% · Balanced 2% · Lenient 5%) and every page can be overridden by hand. Spot colour is handled by the same ask (B&W vs Colour) rather than a third rate row by default.

### How a job is priced

```
sides  = pages × copies
sheets = ceil(sides / 2)            // duplex only
total  = rate[paper][B&W] × bw_sides
       + rate[paper][Colour] × colour_sides
       + add-ons (binding, lamination, rush …)
```

Sample rate card used throughout the mockups (A4 · Short): **B&W ₱3.00 / side · Colour ₱8.00 / side**; Legal ₱4/₱10; A3 ₱6/₱15; Photo 4R ₱12/₱20. Add-ons: Binding ₱25, Lamination ₱20, Rush +20%.

---

## UI direction — 04 · Paper Minimal (chosen)

Each direction was a complete style — not a recolour — with a **Dashboard** and a **New job (calculator)** screen, built as hand-written HTML at 1440×900 and screenshotted with headless Chrome (crisp real text and real ₱ amounts). **Paper Minimal** was selected on 2026-12-25 and also has the third screen — **Printing / Processing** (job progress, recorded B&W choice, ticket preview, printer status, queue).

| # | Direction | Feel | Screens |
|---|---|---|---|
| 01 | Counter POS | dense light UI, icon rail, compact rows, bottom total bar — fast walk-ins | [Dashboard](design/shots/01-counter-pos-dashboard.png) · [New job](design/shots/01-counter-pos-new-job.png) |
| 02 | Ocean Studio | airy cards, 16px radius, ocean-gradient hero, KPIs — modern SaaS | [Dashboard](design/shots/02-ocean-studio-dashboard.png) · [New job](design/shots/02-ocean-studio-new-job.png) |
| 03 | Night Counter | dark slate `#0b1322`, cyan/amber accents, mono figures — evening shifts | [Dashboard](design/shots/03-night-counter-dashboard.png) · [New job](design/shots/03-night-counter-new-job.png) |
| **04** | **Paper Minimal — chosen** | warm near-monochrome, serif headings, 1px rules, one blue accent | [Dashboard](design/shots/04-paper-minimal-dashboard.png) · [New job](design/shots/04-paper-minimal-new-job.png) · [Printing](design/shots/04-paper-minimal-printing.png) |
| 05 | Ink Playful | rounded 20px, thick ink borders, colour-coded badges, motion-forward | [Dashboard](design/shots/05-ink-playful-dashboard.png) · [New job](design/shots/05-ink-playful-new-job.png) |

### Rebuild the mockups

```powershell
cd design/mockups
npm install
node shoot.mjs            # all five directions
node shoot.mjs 02         # just Ocean Studio
```

The mockups live in `design/mockups/*.html`; output goes to `design/shots/*.png` (1800×1125 at 1.25×). `shoot.mjs` looks for Chrome or Edge. The chosen direction `04-paper-minimal` has a third screen (`#screen-printing`) in the same HTML file.

---

## The nine UI/UX plays

The interface is built around the bookmarked motion and interaction plays — mapped to Ctrl-Print in the project's `Prototypes.md` note:

1. **Pulse to Confirm** — page B&W/Colour toggles, the recalculated total, "Add file"
2. **Expand the same element** — a file card expands in place into page thumbnails and colour badges
3. **Crossfade icons with blur** — print mode, duplex, printer status
4. **Rubber band past the edge** — page-thumbnail strip, job-board columns, copies stepper
5. **Reveal with masks** — thumbnails wipe in as pages finish analysing; new job cards
6. **Stage the focus** — the small-colour customer prompt spotlights the affected pages
7. **Fitts's Law** — big primary action, 44px steppers and toggles, total pinned to the bottom
8. **Hick's Law** — three print modes max on the job screen; full rate editor behind "More"
9. **Doherty Threshold** — page count + size appear instantly on drop; thumbnails stream in with skeletons

---

## Pages

**Phase 1 (MVP) — built in `v0.5.0`–`v1.0.0`:**

1. **Dashboard** — today's sales, jobs, pages, colour mix, queue, rate card summary, quick drop link.
2. **New job / Calculator** — drop or pick a file, page count + paper size instantly, page tiles with B&W / Small colour / Colour badges and per-page override, print mode, copies, duplex, paper size, add-ons, the customer ask panel, and the sticky total bar.
3. **Job ticket** — breakdown, recorded customer choice, per-page print summary, rate-card snapshot, print button, status advance.
4. **Job board** — every saved job with status actions (Queued → Printing → Ready → Claimed).
5. **Rate card** — per paper size B&W / Colour / duplex discount and add-ons; saving becomes a new version.
6. **Settings** — shop profile, colour threshold preset, ticket footer, auto-delete uploaded files.

**Later:** Receipt printer (58 mm thermal) · Customers / ledger ("listahan") · Inventory · Daily sales & reports · PDF toolbox (merge/split/images→PDF) · Printers (spooler, ink levels, page counters).

---

## Roadmap & versioning

Versions follow [SemVer](https://semver.org): every phase is a tagged release (`v0.x.0` while building, `v1.0.0` at Phase 1 MVP acceptance). Each release adds its entry to [`CHANGELOG.md`](CHANGELOG.md).

| Phase | Version | Deliverable | Gate |
|---|---|---|---|
| **0 — Scaffold + design pick** | `v0.1.0` → `v0.2.0` | repo, vault notes, 5 UI directions + 10 screenshots; pick Paper Minimal + its Printing screen | direction chosen ✅ |
| **1 — MVP calculator** | `v0.3.0` → `v1.0.0` | PDF/image intake, page/size/colour detection, print-as mode, copies/duplex, rate card, live total, job ticket, SQLite | a real job priced end-to-end offline |
| **2 — Shop floor** | `v1.1.0`+ | job board, receipts, daily sales, PDF toolbox, customer ledger, inventory | a day's jobs run through the board |
| **3 — Auto-billing** | `v2.0.0`+ | Windows spooler watcher, DEVMODE (colour/duplex/size/copies), `PrintTicket` grayscale enforcement, printer status | a printed job prices itself |
| **4 — Fleet & extras** | later | SNMP ink/page counters, quotations, multi-branch sync | optional |

## Planned stack

- **App:** .NET 8 · Blazor / ASP.NET Core hosted locally · WebView2 desktop shell → single Windows exe
- **Storage:** SQLite (jobs, rate cards, customers, inventory) — one file, offline
- **PDF:** PDFium via `PDFtoImage` + `PdfPig` for page boxes, page count, and rendering for colour analysis
- **Spooler (Phase 3):** `System.Printing` (`PrintQueue`, `PrintSystemJobInfo`, `PrintTicket`) — no custom driver
- **Receipts (Phase 2):** 58 mm thermal via ESC/POS, plus printable A4 job ticket
- **Design mockups:** hand-written HTML + `puppeteer-core` (this repo, `design/mockups`)

Colour detection pipeline, security/privacy rules, printer recommendations (PH market), and decisions are recorded in the project notes outside this repo until `docs/` is populated in Phase 1.
