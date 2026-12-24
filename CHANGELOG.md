# Changelog

All notable changes to Ctrl-Print are recorded here. Versions follow SemVer and each phase is a tagged release.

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
