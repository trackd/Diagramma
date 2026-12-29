import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const flow = 'flowchart TD\nA[Start] --> B[Finish]';
const sankey = 'sankey-beta\nSource,Target,12';
const entries = [
  ['json-theme', String.raw`%%{init: {"theme":"da\u0072k"}}%%`, flow, ['theme']],
  ['json-theme-key', String.raw`%%{init: {"\u0074heme":"dark"}}%%`, flow, ['theme']],
  ['json-scoped-theme', String.raw`%%{init: {"flowchart":{"\u0074heme":"dark"}}}%%`, flow, ['theme']],
  ['json-spacing-key', String.raw`%%{init: {"flowchart":{"node\u0053pacing":90}}}%%`, flow, ['flowchart', 'nodeSpacing']],
  ['json-scope-key', String.raw`%%{init: {"flow\u0063hart":{"nodeSpacing":90}}}%%`, flow, ['flowchart', 'nodeSpacing']],
  ['json-duplicate-key', String.raw`%%{init: {"flowchart":{"nodeSpacing":40,"node\u0053pacing":90}}}%%`, flow, ['flowchart', 'nodeSpacing']],
  ['json-color', String.raw`%%{init: {"theme":"base","themeVariables":{"mainBkg":"\u0023123456"}}}%%`, flow, ['themeVariables', 'mainBkg']],
  ['json-color-key', String.raw`%%{init: {"theme":"base","themeVariables":{"main\u0042kg":"#123456"}}}%%`, flow, ['themeVariables', 'mainBkg']],
  ['json-prefix-quote', String.raw`%%{init: {"sankey":{"prefix":"USD \"net\" "}}}%%`, sankey, ['sankey', 'prefix']],
  ['json-prefix-slash', String.raw`%%{init: {"sankey":{"prefix":"USD\/"}}}%%`, sankey, ['sankey', 'prefix']],
  ['json-prefix-backslash', String.raw`%%{init: {"sankey":{"prefix":"C:\\orders\\ "}}}%%`, sankey, ['sankey', 'prefix']],
  ['json-prefix-astral', String.raw`%%{init: {"sankey":{"prefix":"\ud83d\ude80 "}}}%%`, sankey, ['sankey', 'prefix']],
  ['json-prefix-newline', String.raw`%%{init: {"sankey":{"prefix":"USD\nnet "}}}%%`, sankey, ['sankey', 'prefix']],
  ['json-svg-key', String.raw`%%{init: {"pie":{"useMax\u0057idth":false}}}%%`, 'pie\n"A": 1', ['pie', 'useMaxWidth']],
  ['json-numeric-string', String.raw`%%{init: {"xyChart":{"width":"5\u00320","height":360}}}%%`, 'xychart\nbar [1,2]', ['xyChart', 'width']],
  ['yaml-theme-key', String.raw`---
config:
  "\u0074heme": dark
---`, flow, ['theme']],
  ['yaml-spacing-key', String.raw`---
config:
  flowchart:
    "node\u0053pacing": 90
---`, flow, ['flowchart', 'nodeSpacing']],
  ['yaml-prefix-quote', String.raw`---
config:
  sankey:
    prefix: "USD \"net\" "
---`, sankey, ['sankey', 'prefix']],
  ['yaml-prefix-apostrophe', String.raw`---
config:
  sankey:
    prefix: 'it''s '
---`, sankey, ['sankey', 'prefix']],
  ['yaml-prefix-backslash', String.raw`---
config:
  sankey:
    prefix: 'C:\orders\ '
---`, sankey, ['sankey', 'prefix']],
  ['yaml-inline-apostrophe', String.raw`---
config: {sankey: {prefix: 'it''s '}}
---`, sankey, ['sankey', 'prefix']],
  ['yaml-prefix-hash', String.raw`---
config:
  sankey:
    prefix: "cost #net " # outside
---`, sankey, ['sankey', 'prefix']],
];
mermaid.initialize({ startOnLoad: false });
const cases = [];
for (const [id, prefix, body, path] of entries) {
  const source = prefix + '\n' + body;
  const prepared = await mermaid.prepare(source);
  let expected = prepared.config;
  for (const key of path) expected = expected[key];
  cases.push({ id, source, path, expected });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/configuration-escaping.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Configuration escaping corpus drift.');
console.log(`${cases.length} pinned escaped-configuration cases verified.`);
