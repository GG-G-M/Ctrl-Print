# Changelog

All notable changes to Ctrl-Print are recorded here. Versions follow SemVer and each phase is a tagged release.

## [v1.0.0] — 2026-12-25 — Phase 1 · MVP acceptance

### Added
- `CtrlPrint.Shell`: WinForms + WebView2 desktop window. Starts the local app on `127.0.0.1` (port 5188, or a free port if busy), waits for it to answer, shows the UI, and stops the child process when the window closes. Finds the built app in the repo (dev) or in an `app/` folder beside the shell (published).
- Phase 1 acceptance: the sample thesis PDF is priced end-to-end offline (₱112 B&W / ₱127 colour, saves ₱15), saved as job #1042, the ticket records the B&W choice, and Today updates.
- 31 tests passing.

## [v0.5.0] — 2026-12-25 — Phase 1 · Paper Minimal app

### Added
- `CtrlPrint.App` (Blazor Server, net8.0) implementing **04 · Paper Minimal**: masthead nav, Today dashboard with live sales / colour mix / queue, New job calculator, Job ticket, Job board, Rate card editor and Settings.
- New job flow: drop or pick a PDF/image, page count + paper size appear immediately (`DocumentIntake.Probe`), pages stream in as colour tiers as they are analysed, per-page override, copies, duplex, paper, print mode, add-ons, and the small-colour ask panel with both quotes and savings. Binding is ticked by default, so the sample lands on ₱112 vs ₱127.
- Customer choice is recorded on save (B&W enforces grayscale output); ticket prints via the browser print dialog.
- Rate card saves as a new version while old jobs keep their snapshot; settings cover shop profile, colour preset, ticket footer and auto-delete of uploaded files.
- Data stored in `%LOCALAPPDATA%\CtrlPrint` (`CTRLPRINT_DATA` overrides): `ctrlprint.db` and `uploads/`.

## [v0.4.0] — 2026-12-25 — Phase 1 · intake and storage

### Added
- `CtrlPrint.Analysis`: PDF page count and MediaBox paper class (A4 / Legal / A3 / Photo 4R), PDFium render at 150 DPI, per-page chroma metrics and tier; PNG/JPG single-page intake; friendly errors for unreadable files.
- `samples/Reyes_Thesis_Ch1-3.pdf` + generator script: 24 A4 pages (18 B&W, 3 small colour on p5/p9/p17, 3 full colour on p4/p11/p22) for offline acceptance.
- End-to-end intake test: sample PDF → A4 → 18/3/3 tiers → quotes ₱112 as B&W vs ₱127 as colour with binding (saves ₱15).
- `CtrlPrint.Storage`: SQLite schema (settings, versioned rate cards, jobs, files, pages, charges), job save with immutable snapshot, daily summary, status updates, rate-card versioning that keeps old job snapshots intact.
- `PricingEngine.PrintsColour` and `ColourThresholds.FromPreset` helpers; 30 tests passing.

## [v0.3.0] — 2026-12-25 — Phase 1 · core engine

### Added
- `CtrlPrint.sln` with `src/CtrlPrint.Core` (net8.0) and `tests/CtrlPrint.Core.Tests` (xUnit, 15 tests), pinned to SDK 8.0.418 via `global.json`.
- Pricing engine: per-side B&W/colour rates, duplex sheet math, fixed/percentage add-ons, centavo rounding, dual quotes for the small-colour ask (sample thesis ₱112 vs ₱127, save ₱15), deterministic rate-card input.
- Colour classifier: pixel chroma analysis → area %, bounding-box % and largest connected region %; B&W / small colour / full colour tiers with Strict / Balanced / Lenient presets and manual per-page override.

## [v0.2.0] — 2026-12-25 — Phase 0 · design lock

### Added
- Paper Minimal **Printing / Processing** screen (`design/mockups/04-paper-minimal.html#screen-printing` → `design/shots/04-paper-minimal-printing.png`): progress 38%, recorded B&W choice, ticket preview ₱112, printer status, queue.
- `shoot.mjs` renders the winner's extra screen.

### Changed
- Locked **04 · Paper Minimal** as the UI direction (README, design README).
- Documented versioning and phase roadmap in README.

## [v0.1.0] — 2026-12-25 — Phase 0 · scaffold

### Added
- Repo scaffold: README, `.gitignore`, `design/README.md`.
- Five hand-built UI directions (Counter POS, Ocean Studio, Night Counter, Paper Minimal, Ink Playful), each with Dashboard + New job HTML and 10 screenshots rendered by `shoot.mjs` (puppeteer-core).
- Vault project notes: hub, Overview, Requirements, Architecture, Prototypes, Decision Log, Runtime, Tasks.
