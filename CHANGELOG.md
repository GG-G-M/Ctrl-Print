# Changelog

All notable changes to Ctrl-Print are recorded here. Versions follow SemVer and each phase is a tagged release.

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
