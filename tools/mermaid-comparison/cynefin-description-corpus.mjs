import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'cynefin-beta\ntitle Decisions\nclear "Routine"\ncomplicated "Analyze"\ncomplex "Experiment"\nchaotic "Act"\nconfusion "Investigate"\ncomplex --> complicated: "Learn"';
const init = value => '%%{init: ' + JSON.stringify({ cynefin: { showDomainDescriptions: value } }) + '}%%\n' + body;
const entries = [
  ['defaults', body, null],
  ...[true, false, 0, 1, -1, '', 'false', [], {}].map((value, i) => ['value-' + i, init(value), Boolean(value)]),
  ['yaml-hidden', '---\nconfig:\n  cynefin:\n    showDomainDescriptions: false\n---\n' + body, false],
  ['null-omitted', '---\nconfig: {cynefin: {showDomainDescriptions: false}}\n---\n' + init(null), false],
  ['precedence', '---\nconfig: {cynefin: {showDomainDescriptions: false}}\n---\n' + init(true), true],
];
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const cases = [];
for (const [id, source, expected] of entries) {
  const prepared = await mermaid.prepare(source);
  if (Boolean(prepared.config.cynefin.showDomainDescriptions) !== (expected ?? true)) throw new Error('Native description preparation mismatch: ' + id);
  const { svg } = await mermaid.render('cynefin-description-' + id, source);
  const subtitles = (svg.match(/class="cynefinSubtitle"/g) ?? []).length;
  const domains = (svg.match(/class="cynefinDomainLabel"/g) ?? []).length;
  if (subtitles !== ((expected ?? true) ? 9 : 0) || domains !== 5) throw new Error('Native description drawing mismatch: ' + id);
  cases.push({ id, source, expected, subtitles, domains });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/cynefin-descriptions.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Cynefin description configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered Cynefin description cases verified.`);
