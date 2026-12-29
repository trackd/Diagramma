import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'ishikawa-beta\nSlow delivery\n  People\n    Training\n    Capacity\n  Process\n    Review';
const init = value => '%%{init: ' + JSON.stringify({ ishikawa: { diagramPadding: value } }) + '}%%\n' + body;
const entries = [
  ['defaults', body, null],
  ...[0, 5, 20, 64, 12.5].map(value => ['padding-' + value, init(value), value]),
  ['numeric-string', init('32'), 32],
  ['exponent', init('1e2'), 100],
  ['hex', init('0x20'), 32],
  ['yaml', '---\nconfig:\n  ishikawa:\n    diagramPadding: 32\n---\n' + body, 32],
  ['precedence', '---\nconfig: {ishikawa: {diagramPadding: 64}}\n---\n' + init(8), 8],
  ['null-omitted', '---\nconfig: {ishikawa: {diagramPadding: 64}}\n---\n' + init(null), 64],
  ['effect-only', init(8).replace(body, 'ishikawa-beta\nSingle effect'), 8],
  ['caption', '---\ntitle: Delivery analysis\nconfig: {ishikawa: {diagramPadding: 32}}\n---\n' + body, 32],
];
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const cases = [];
for (const [id, source, expected] of entries) {
  const prepared = await mermaid.prepare(source);
  if (Number(prepared.config.ishikawa.diagramPadding) !== (expected ?? 20))
    throw new Error('Native padding preparation mismatch: ' + id);
  const { svg } = await mermaid.render('ishikawa-padding-' + id, source);
  const viewBox = svg.match(/viewBox="([^"]+)"/)?.[1].split(' ').map(Number);
  if (!viewBox || viewBox.some(value => !Number.isFinite(value))) throw new Error('Invalid native bounds: ' + id);
  cases.push({ id, source, expected, viewBox });
}
const baseline = cases.find(entry => entry.id === 'padding-0').viewBox;
for (const entry of cases.filter(entry => entry.id.startsWith('padding-'))) {
  if (Math.abs(entry.viewBox[2] - baseline[2] - entry.expected * 2) > 0.02 || Math.abs(entry.viewBox[3] - baseline[3] - entry.expected * 2) > 0.02)
    throw new Error('Native padding bounds mismatch: ' + entry.id);
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/ishikawa-padding.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Ishikawa padding configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered Ishikawa padding cases verified.`);
