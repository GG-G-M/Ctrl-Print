// Builds samples/Reyes_Thesis_Ch1-3.pdf — the acceptance fixture mirrored from the mockups.
// 24 A4 pages: 18 B&W, 3 small-colour (p5 logo 1.4%, p9 header 0.9%, p17 stamp 2.1%),
// 3 full-colour (p4 34%, p11 22%, p22 41%). Pure Node, no dependencies.
import { writeFileSync, mkdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const W = 595.28, H = 841.89;
const AREA = W * H;

// x, y (from bottom-left), w, h in PDF points → area % of page
const marks = {
  4:  { x: 58,  y: 360, w: 480, h: 355, rgb: [0.18, 0.42, 0.72], label: "Figure 4.1 — Colour plate" },   // 34.0%
  5:  { x: 60,  y: 700, w: 84,  h: 84,  rgb: [0.78, 0.12, 0.12], label: "University seal" },              // 1.41%
  9:  { x: 60,  y: 795, w: 190, h: 24,  rgb: [0.12, 0.32, 0.68], label: "Chapter header" },               // 0.91%
  11: { x: 110, y: 250, w: 360, h: 306, rgb: [0.15, 0.52, 0.36], label: "Figure 11.1 — Map" },            // 22.0%
  22: { x: 38,  y: 300, w: 520, h: 395, rgb: [0.78, 0.46, 0.10], label: "Appendix plate — Survey" },      // 41.0%
  17: { x: 430, y: 90,  w: 112, h: 94,  rgb: [0.72, 0.10, 0.18], label: "Received stamp" },               // 2.10%
};

const esc = (s) => s.replace(/\\/g, "\\\\").replace(/\(/g, "\\(").replace(/\)/g, "\\)");

function content(page) {
  const ops = [];
  ops.push("BT /F1 15 Tf 60 770 Td (Reyes, J. — Thesis Chapters 1 to 3) Tj ET");
  ops.push("BT /F1 11 Tf 60 740 Td (Page " + page + " of 24) Tj ET");
  const body = [
    "This chapter discusses the research methodology, data gathering and analysis.",
    "Respondents were selected using purposive sampling from three study sites.",
    "The results are presented in tables and figures throughout this chapter.",
    "All calculations were verified against the source documents.",
  ];
  body.forEach((line, i) => ops.push("BT /F1 10 Tf 60 " + (700 - i * 16) + " Td (" + esc(line) + ") Tj ET"));

  const m = marks[page];
  if (m) {
    ops.push(`${m.rgb[0]} ${m.rgb[1]} ${m.rgb[2]} rg ${m.x} ${m.y} ${m.w} ${m.h} re f`);
    ops.push(`BT /F1 10 Tf ${m.x + 8} ${m.y + m.h + 8} Td (${esc(m.label)}) Tj ET`);
  }
  return ops.join("\n");
}

const pages = Array.from({ length: 24 }, (_, i) => i + 1);
const objects = [];
objects.push("<< /Type /Catalog /Pages 2 0 R >>"); // 1
const kids = pages.map((p) => `${3 + (p - 1) * 2} 0 R`).join(" ");
objects.push(`<< /Type /Pages /Kids [${kids}] /Count ${pages.length} >>`); // 2
for (const p of pages) {
  const contentId = 4 + (p - 1) * 2;
  objects.push(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${W} ${H}] /Resources << /Font << /F1 ${3 + pages.length * 2} 0 R >> >> /Contents ${contentId} 0 R >>`);
  const stream = content(p);
  objects.push(`<< /Length ${Buffer.byteLength(stream, "latin1")} >>\nstream\n${stream}\nendstream`);
}
const fontId = 3 + pages.length * 2;
objects.push("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman >>");

const chunks = [];
let offset = 0;
const push = (s) => { const b = Buffer.from(s, "latin1"); chunks.push(b); offset += b.length; };
push("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
const offsets = [0];
objects.forEach((body, i) => {
  offsets.push(offset);
  push(`${i + 1} 0 obj\n${body}\nendobj\n`);
});
const xrefStart = offset;
push(`xref\n0 ${objects.length + 1}\n`);
push("0000000000 65535 f \n");
for (let i = 1; i <= objects.length; i++) push(String(offsets[i]).padStart(10, "0") + " 00000 n \n");
push(`trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xrefStart}\n%%EOF\n`);

const out = join(here, "Reyes_Thesis_Ch1-3.pdf");
writeFileSync(out, Buffer.concat(chunks));
console.log("wrote", out, "objects:", objects.length);
for (const [p, m] of Object.entries(marks)) {
  console.log(`p${p}: ${(m.w * m.h * 100 / AREA).toFixed(2)}% ${m.label}`);
}
