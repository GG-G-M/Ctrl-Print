# Ctrl-Print — UI mockups

Five hand-built HTML directions, two screens each (Dashboard + New job), screenshotted at 1440×900
(1.25× = 1800×1125 PNG) with `puppeteer-core` + headless Chrome. Real text, real ₱ amounts — not
AI-generated images. The HTML doubles as a clickable prototype (open any file in a browser).

**Chosen direction: 04 · Paper Minimal** (2026-12-25) — it also carries a third screen,
`#screen-printing` → `shots/04-paper-minimal-printing.png`.

## The five directions

| # | File | Direction | One-line feel |
|---|---|---|---|
| 01 | `mockups/01-counter-pos.html` | **Counter POS** | Dense light UI, 64px icon rail, compact rows, bottom total bar. Built for fast walk-ins. |
| 02 | `mockups/02-ocean-studio.html` | **Ocean Studio** | Airy cards, 16px radius, soft shadows, ocean-gradient hero, KPI tiles. The modern SaaS look. |
| 03 | `mockups/03-night-counter.html` | **Night Counter** | Dark slate, cyan/amber accents, mono figures. Easy on the eyes for evening shifts. |
| **04** | `mockups/04-paper-minimal.html` | **Paper Minimal — chosen** | Warm near-monochrome, serif headings, 1px rules, one blue accent. Maximum legibility. |
| 05 | `mockups/05-ink-playful.html` | **Ink Playful** | Rounded 20px, thick ink borders, colour-coded badges, motion-forward. Friendly, student-facing. |

## The sample data (same in every direction, so the comparison is about style)

Shop: **Reyes Print & Copy**, Davao City · operator **Ana** · Fri, 25 Dec 2026.

- Today: **₱2,480** sales · **34** jobs · **412** pages · **5** ready for pickup
- Colour mix today: 268 B&W · 52 small colour · 92 full colour
- Queue: `#1042` Reyes, J. — Thesis Ch 1–3 (24 pp, A4, duplex, printing 38%) · `#1043` Bautista, R. — Food Menu × 4 (₱192) · `#1044` Lim, K. — SOC Report (60 pp, Legal, ₱240)
- Rate card (A4): **B&W ₱3.00 / side · Colour ₱8.00 / side**; Legal ₱4 / ₱10; A3 ₱6 / ₱15; Photo 4R ₱12 / ₱20. Add-ons: Binding ₱25 · Lamination ₱20 · Rush +20%.
- Calculator job: `Reyes_Thesis_Ch1-3.pdf` — 24 pp, A4, duplex, 1 copy, Binding ₱25; **18 B&W + 3 small colour (p5 1.4%, p9 0.9%, p17 2.1%) + 3 full colour (p4 34%, p11 22%, p22 41%)**
  - Small colour printed **B&W**: 21 × ₱3 + 3 × ₱8 + ₱25 = **₱112**
  - Small colour printed **Colour**: 18 × ₱3 + 6 × ₱8 + ₱25 = **₱127** (save ₱15)

## Screens

`shots/<nn>-<direction>-dashboard.png` and `shots/<nn>-<direction>-new-job.png` for each of the five,
plus `shots/04-paper-minimal-printing.png` for the chosen direction (Printing / Processing: progress
38%, recorded B&W choice, ticket preview ₱112, printer status, queue).

## Rebuild

```powershell
cd design/mockups
npm install
node shoot.mjs        # all five (10 PNGs)
node shoot.mjs 02     # one direction
```

Requires Chrome or Edge installed (path auto-detected in `shoot.mjs`).
