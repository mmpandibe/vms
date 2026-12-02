// Checks the approved colour pairs against WCAG 2.2 AA.
import { readFileSync } from 'node:fs';

const css = readFileSync(new URL('../src/styles/tokens.css', import.meta.url), 'utf8');
const token = Object.fromEntries([...css.matchAll(/--([\w-]+):\s*(#[0-9a-f]{6})/gi)].map((m) => [m[1], m[2]]));
const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
const over = (top, alpha, under) => top.map((c, i) => c * alpha + under[i] * (1 - alpha));
const light = (c) => {
  const [r, g, b] = c.map((v) => v / 255).map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const ratio = (a, b) => {
  const [x, y] = [light(a), light(b)].sort((p, q) => q - p);
  return (x + 0.05) / (y + 0.05);
};
const back = rgb(token['bg-strong']);
const places = { background: back, panel: over([255, 255, 255], 0.68, back), surface: rgb(token.surface) };
const checks = [];
for (const [place, colour] of Object.entries(places)) {
  for (const text of ['ink', 'muted', 'brand', 'danger']) checks.push([text, place, ratio(rgb(token[text]), colour), 4.5]);
  checks.push(['control', place, ratio(rgb(token.control), colour), 3]);
}
for (const [text, on] of [['on-brand', 'brand'], ['on-brand', 'brand-strong'], ['on-brand', 'ink'], ['ink', 'soft-green'], ['brand', 'soft-green'], ['danger', 'danger-bg'], ['done', 'done-bg'], ['ai', 'ai-bg'], ['brand', 'info-bg']])
  checks.push([text, on, ratio(rgb(token[text]), rgb(token[on])), 4.5]);
const bad = checks.filter(([, , r, min]) => !(r >= min));
for (const [a, b, r, min] of bad) console.error(`${a} on ${b}: ${r.toFixed(2)}, needs ${min}`);
console.log(`${checks.length} colour pairs checked, lowest text pair ${Math.min(...checks.filter((c) => c[3] === 4.5).map((c) => c[2])).toFixed(2)}, ${bad.length} below AA`);
process.exit(bad.length ? 1 : 0);
