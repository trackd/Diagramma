import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const values = {
  compact: '   - - one\n     - two\n   - three',
  compactDeep: '   - - - one\n       - two\n   - three',
  compactEmpty: '   - -\n   - last',
  compactFlow: '   - - [one, two]\n     - three',
  compactMap: '   - - name: first\n       tags: [one, two]\n     - last',
  quotedMap: '   - "name": first\n     count: 2\n   - last',
  singleMap: "   - 'name': first\n     count: 2",
  colonKey: '   - "a:b": value',
  escapedKey: '   - "\\u006eame": first\n     name: second',
  quotedColonText: '   - "literal: text"\n   - last',
  dashWord: '   - -item\n   - last',
  flowList: '   - [one,\n      two]\n   - three',
  flowMapValue: '   tags: [one,\n          two]\n   name: Work',
  flowNested: '   - [one,\n      [two,\n       three]]',
  flowComment: '   - [one, # comment\n      two]',
  flowBracketComment: '   - [one, # ignored ]\n      two]',
  flowQuoted: '   - ["one, two",\n      "three # four"]',
  flowSingle: "   - ['it''s ready',\n      'next']",
  flowPlainFold: '   - [first\n      second, third]',
  flowBlank: '   - [first\n\n      second, third]',
  flowEmpty: '   - [\n     ]\n   - last',
  flowClosingSame: '   - [one,\n      two\n   ]\n   - last',
  flowClosingZero: '   - [one,\n      two\n]\n   - last',
  flowDedent: '   - [one,\ntwo]\n   - last',
  flowThenKey: '   - name: Work\n     tags: [one,\n            two]\n     active: true\n   - last',
  badCompact: '   - - one\n    - two',
  badFlow: '   - [one,\n      two',
  badFlowTail: '   - [one,\n      two] junk',
  badFlowAlias: '   - [one,\n      *missing]',
  badMap: '   - [{name: Work}]',
  badQuotedKey: '   - "bad\\q": value',
  flowRetry: '   - [one,\n      two],\n   - last',
  fragmentFlow: '   - [one,\n      tw}@{o]',
  sameLineClose: '   - [one,\n      two]',
};
const cases = [];
for (const [id, value] of Object.entries(values)) {
  for (const key of ['label', 'payload']) {
    const source = `agentflow-beta\nA[Original]\nA@{\n ${key}:\n${value}${id === 'sameLineClose' ? '' : '\n'}}\nB[Recovered]`;
    const result = parseAgentflow(source);
    cases.push({ id: `${key}-${id}`, source, error: result.diagnostics.some(item => item.severity === 'error'),
      nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType })),
      warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
  }
}
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/nested-collections.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow nested-collection corpus drift.');
console.log(`Agentflow nested-collection corpus: ${cases.length} cases.`);
