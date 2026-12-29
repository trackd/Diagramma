import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
  labelType: 'A@{label: Changed,}@{labelType: text}',
  typeLabel: 'A@{labelType: string,}@{label: Changed}',
  shape: 'A@{label: Changed,}@{shape: tool}',
  three: 'A@{label: Changed,}@{labelType: string,}@{shape: tool}',
  leadingComma: 'A@{label: Changed}@{, shape: tool}',
  emptyBefore: 'A@{}@{label: Changed}',
  emptyAfter: 'A@{label: Changed}@{}',
  emptyMiddle: 'A@{label: Changed,}@{}@{shape: tool}',
  emptyMany: 'A@{}@{}@{}@{label: Changed}',
  coercion: 'A@{label: [one, two],}@{shape: task}',
  coercionType: 'A@{label: [one, two],}@{labelType: text}',
  invalidType: 'A@{label: Changed,}@{labelType: unknown}',
  badAlias: 'A@{label: Changed,}@{payload: *missing}',
  badTag: 'A@{shape: tool,}@{label: Changed,}@{payload: !tag value}',
  badList: 'A@{label: [one, two],}@{payload: [*missing]}',
  duplicate: 'A@{label: Changed,}@{label: Other}',
  duplicateIgnored: 'A@{label: Changed, payload: first,}@{payload: other}',
  noSeparator: 'A@{label: Changed}@{labelType: text}',
  noSeparatorShape: 'A@{label: Changed}@{shape: tool}',
  multiline: 'A@{\n label: Changed\n}@{\n labelType: text\n}',
  multilineThree: 'A@{\n labelType: string\n}@{\n label: Changed\n}@{\n shape: tool\n}',
  multilineBad: 'A@{\n label: Changed\n}@{\n payload: *missing\n}',
  multilineDuplicate: 'A@{\n label: Changed\n}@{\n label: Other\n}',
  bracketBefore: 'A[Bracket]@{label: Changed,}@{payload: *missing}',
  previousStatement: 'A@{label: Previous}\nA@{label: Changed,}@{payload: *missing}',
  falsy: 'A@{label: false,}@{labelType: text}',
  quoted: 'A@{label: "Quoted: text",}@{labelType: string}',
  emptyOnly: 'A@{}@{}@{}',
};
const cases = Object.entries(bodies).map(([id, body]) => {
  const source = `agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
  const result = parseAgentflow(source);
  return { id, source, error: result.diagnostics.some(item => item.severity === 'error'),
    nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType, shape: node.shape })),
    warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) };
});
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/joined-metadata.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow joined metadata corpus drift.');
console.log(`Agentflow joined metadata corpus: ${cases.length} cases.`);
