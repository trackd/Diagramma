import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
  one: '\n label: first\n  second\n',
  three: '\n label: first\n  second\n   third\n',
  blank: '\n label: first\n\n  second\n',
  twoBlanks: '\n label: first\n\n\n  second\n',
  spacedBlank: '\n label: first\n   \n  second\n',
  trailingBlank: '\n label: first\n  second\n\n',
  trailingSpaces: '\n label: first   \n  second   \n',
  tabsInside: '\n label: first\n  second\tthird\n',
  deeper: '\n   label: first\n     second\n   labelType: string\n',
  nextKey: '\n label: first\n  second\n labelType: text\n',
  ignored: '\n payload: first\n  second\n label: Good\n',
  number: '\n label: 123\n  ready\n',
  boolean: '\n label: false\n  ready\n',
  null: '\n label: null\n  ready\n',
  hyphen: '\n label: first\n  - second\n',
  question: '\n label: first\n  ? second\n',
  embeddedColon: '\n label: first\n  https://example.test\n',
  entity: '\n label: first\n  &amp; second\n',
  nestedMap: '\n label:\n   name: first\n     second\n',
  nestedList: '\n label:\n   - first\n     second\n   - third\n',
  nestedMapList: '\n label:\n   - name: first\n       second\n     count: 2\n',
  nestedIgnored: '\n payload:\n   name: first\n     second\n label: Good\n',
  nestedBlank: '\n label:\n   - first\n\n     second\n',
  emptyFirst: '\n label:\n   first\n\n   second\n',
  badIndent: '\n label: first\n second\n',
  badColon: '\n label: first\n  second: third\n',
  badNestedColon: '\n payload:\n   name: first\n     second: third\n label: Good\n',
  quotedNoContinuation: '\n label: "first"\n  second\n',
  listNoContinuation: '\n label: [first]\n  second\n',
};
const cases = Object.entries(bodies).map(([id, body]) => {
  const source = `agentflow-beta\nA[Original]\nA@{${body}}\nB[Recovered]`;
  const result = parseAgentflow(source);
  return { id, source, error: result.diagnostics.some(item => item.severity === 'error'),
    nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType })),
    warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) };
});
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/plain-labels.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow plain-label corpus drift.');
console.log(`Agentflow plain-label corpus: ${cases.length} cases.`);
