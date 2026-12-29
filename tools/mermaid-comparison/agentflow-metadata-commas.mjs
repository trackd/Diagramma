import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
  inline: 'label: Work, shape: tool',
  plainComma: '\n label: first, second\n',
  trailingPlain: '\n label: first,\n payload: value,\n',
  quotedComma: '\n label: "first, second"\n',
  quotedRetry: '\n label: "first, second",\n shape: tool,\n',
  listRetry: '\n label: [one, two],\n shape: tool,\n',
  mixedRetry: '\n label: first,\n payload: [one, two],\n',
  typeRetry: '\n label: Work,\n labelType: string,\n payload: [one],\n',
  noRetryType: '\n label: Work,\n labelType: string,\n',
  shapeError: '\n label: first,\n shape: tool,\n',
  shapeErrorFirst: '\n shape: tool,\n label: first,\n',
  sameLineFields: '\n label: first, shape: tool\n',
  sameLineQuoted: '\n label: "first", shape: tool\n',
  newlineQuoted: 'label: "first\nsecond", shape: tool',
  newlineList: 'label: [one,\n two], shape: tool',
  listInterior: '\n label: [one,\n  two],\n shape: tool,\n',
  nestedList: '\n label: [one, [two, three]],\n shape: tool,\n',
  literal: '\n label: |-\n   literal,\n payload: [one],\n',
  folded: '\n label: >-\n   first,\n   second,\n payload: [one],\n',
  continued: '\n label: first,\n  second,\n payload: [one],\n',
  plainContinued: '\n label: first,\n  second,\n',
  comment: '\n label: Work, # note\n payload: [one], # note\n',
  quotedHash: '\n label: "first, # second",\n payload: [one],\n',
  nestedMap: '\n label:\n   name: Work,\n payload: [one],\n',
  sequence: '\n label:\n   - one,\n   - two,\n payload: [one],\n',
  duplicate: '\n label: first,\n label: second,\n',
  invalid: '\n label: first,\n payload: *missing,\n',
  noRetryInvalid: '\n label: first, second\n payload: *missing\n',
  empty: '\n label: ,\n payload: [one],\n',
  numeric: '\n label: 12,\n payload: [one],\n',
  numericLiteral: '\n label: 12,\n payload: plain,\n',
  nullRetry: '\n label: null,\n payload: [one],\n',
  inlineContinued: ' label: first,\n  continuation,\n payload: [one],\n',
  inlineLiteral: ' label: |-\n   literal,\n payload: [one],\n',
};
const cases = [];
const add = (id, body) => {
  const source = `agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
  const result = parseAgentflow(source);
  cases.push({ id, source, error: result.diagnostics.some(item => item.severity === 'error'),
    shapeError: result.diagnostics.some(item => item.code === 'UNKNOWN_SHAPE'),
    nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType, shape: node.shape })),
    warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
};
for (const [id, body] of Object.entries(bodies)) add(id, `A@{${body}}`);
add('joinedPlain', 'A@{label: first,}@{\n labelType: text\n}');
add('joinedRetry', 'A@{\n label: first,\n}@{\n payload: [one],\n}');
add('previous', 'A@{label: Previous}\nA@{\n label: first,\n payload: *missing,\n}');
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/metadata-commas.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow metadata-comma corpus drift.');
console.log(`Agentflow metadata-comma corpus: ${cases.length} cases.`);
