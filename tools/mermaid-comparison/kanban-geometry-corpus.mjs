import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
const body = 'kanban\n  todo[To do]\n    a[Design]\n    b[Build]\n  done[Done]\n    c[Ship]';
const init = kanban => '%%{init: ' + JSON.stringify({ kanban }) + '}%%\n' + body;
// 13.0.0 raises a column narrower than MIN_SECTION_WIDTH (wrapInset 35 + minWrap 1) to 36px.
const entries = [
  ['defaults', body, {}],
  ...[0, 8, 32, 12.5].map(padding => ['padding-' + padding, init({ padding }), { padding }]),
  ...[0, 120, 320, 25, 26].map(value => ['width-' + value, init({ sectionWidth: value }), { sectionWidth: value === 0 ? 200 : Math.max(36, value) }]),
  ['combined', init({ padding: 32, sectionWidth: 320 }), { padding: 32, sectionWidth: 320 }],
  ['strings', init({ padding: '16', sectionWidth: '2.4e2' }), { padding: 16, sectionWidth: 240 }],
  ['yaml', '---\nconfig:\n  kanban:\n    padding: 24\n    sectionWidth: 300\n---\n' + body, { padding: 24, sectionWidth: 300 }],
  ['null-omitted', '---\nconfig: {kanban: {padding: 24, sectionWidth: 300}}\n---\n' + init({ padding: null, sectionWidth: null }), { padding: 24, sectionWidth: 300 }],
  ['precedence', '---\nconfig: {kanban: {padding: 24, sectionWidth: 300}}\n---\n' + init({ padding: 0, sectionWidth: 120 }), { padding: 0, sectionWidth: 120 }],
];
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const cases = [];
for (const [id, source, expected] of entries) {
  const { svg } = await mermaid.render('kanban-geometry-' + id, source);
  const widths = [...svg.matchAll(/<g class="cluster section-[^"]*"[^>]*>\s*<rect[^>]* width="([^"]+)"/g)].map(match => Number(match[1]));
  if (widths.length !== 2 || widths.some(width => Math.abs(width - (expected.sectionWidth ?? 200)) > 0.02)) throw new Error('Native column widths mismatch: ' + id);
  const viewBox = svg.match(/viewBox="([^"]+)"/)?.[1].split(' ').map(Number);
  if (!viewBox || viewBox.some(value => !Number.isFinite(value))) throw new Error('Invalid native bounds: ' + id);
  cases.push({ id, source, expected, viewBox, widths });
}
const baseline = cases.find(entry => entry.id === 'padding-0').viewBox;
for (const entry of cases.filter(entry => entry.id.startsWith('padding-')))
  if (Math.abs(entry.viewBox[2] - baseline[2] - entry.expected.padding * 2) > 0.02 || Math.abs(entry.viewBox[3] - baseline[3] - entry.expected.padding * 2) > 0.02)
    throw new Error('Native outer padding mismatch: ' + entry.id);
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/kanban-geometry.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Kanban geometry configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered Kanban geometry cases verified.`);
