import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const graph = 'flowchart TD\nA[Read record] --> B[Validate record]\nA --> C[Store record]';
const cases = {
  defaults: graph,
  json: '%%{init: {flowchart: {nodeSpacing: 85, rankSpacing: 95, diagramPadding: 32, titleTopMargin: 40, useMaxWidth: false, wrappingWidth: 75, minNodeWidth: 180, padding: 18}}}%%\n' + graph,
  yaml: '---\ntitle: Processing\nconfig:\n  flowchart:\n    nodeSpacing: 85\n    rankSpacing: 95\n    diagramPadding: 32\n    titleTopMargin: 40\n    useMaxWidth: false\n    wrappingWidth: 75\n    minNodeWidth: 180\n    padding: 18\n---\n' + graph,
  inline: '---\nconfig: {flowchart: {nodeSpacing: 85, rankSpacing: 95, diagramPadding: 32, useMaxWidth: false}}\n---\n' + graph,
  precedence: '---\nconfig:\n  flowchart:\n    nodeSpacing: 10\n    rankSpacing: 20\n    diagramPadding: 12\n---\n%%{init: {flowchart: {nodeSpacing: 70, useMaxWidth: false}}}%%\n%%{init: {flowchart: {nodeSpacing: 85, rankSpacing: 95}}}%%\n' + graph,
  nullOmitted: '---\nconfig:\n  flowchart: {nodeSpacing: 85, rankSpacing: 95, useMaxWidth: false}\n---\n%%{init: {flowchart: {nodeSpacing: null, rankSpacing: null, useMaxWidth: null}}}%%\n' + graph,
  scopedTheme: '%%{init: {theme: forest, flowchart: {theme: dark}}}%%\n' + graph,
  mergedTheme: '---\nconfig: {flowchart: {theme: dark}}\n---\n%%{init: {theme: forest}}%%\n' + graph,
  unknownSection: '%%{init: {sequence: {nodeSpacing: 999}, flowchart: {nodeSpacing: 85}}}%%\n' + graph,
  zero: '%%{init: {flowchart: {nodeSpacing: 0, rankSpacing: 0, diagramPadding: 0, titleTopMargin: 0, padding: 0}}}%%\n' + graph,
  responsive: '%%{init: {flowchart: {useMaxWidth: true}}}%%\n' + graph,
  lanes: '%%{init: {flowchart: {nodeSpacing: 85, rankSpacing: 95, diagramPadding: 32, useMaxWidth: false}}}%%\nswimlane-beta LR\nsubgraph Client\nA[Request]\nend\nsubgraph Server\nB[Process]\nend\nA --> B',
};
mermaid.initialize({ startOnLoad: false });
const entries = [];
for (const [id, authored] of Object.entries(cases)) {
  const source = authored.replace(/%%\{init: (.*?)\}%%/g, (_, config) =>
    '%%{init: ' + config.replace(/([{,]\s*)(\w+)\s*:/g, '$1"$2":').replace(/:\s*(forest|dark)\b/g, ': "$1"') + '}%%');
  const prepared = await mermaid.prepare(source);
  const config = prepared.config.flowchart;
  entries.push({ id, source, theme: prepared.config.theme, flowchart: Object.fromEntries(
    ['nodeSpacing', 'rankSpacing', 'diagramPadding', 'titleTopMargin', 'useMaxWidth', 'wrappingWidth', 'minNodeWidth', 'padding'].map(key => [key, config[key]])) });
}
const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/configuration.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Configuration corpus drift.');
console.log(`${entries.length} pinned configuration cases verified.`);
