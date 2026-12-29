import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
  label: 'A@{"\\u006cabel": Changed}',
  labelHex: 'A@{"\\x6cabel": Changed}',
  labelLong: 'A@{"\\U0000006cabel": Changed}',
  type: 'A@{label: Changed, "label\\u0054ype": string}',
  shape: 'A@{"\\u0073hape": tool}',
  flow: 'flow work[Work]@{"\\u0076iew": collapsed}\nInner[Hidden]\nend',
  flowJoined: 'flow work[Work]@{payload: one,}@{"\\u0076iew": collapsed}\nInner[Hidden]\nend',
  vertexView: 'A@{"\\u0076iew": collapsed}',
  duplicate: 'A@{"\\u006cabel": Changed, label: Other}',
  duplicateReverse: 'A@{label: Changed, "\\u006cabel": Other}',
  duplicateJoined: 'A@{label: Changed,}@{"\\u006cabel": Other}',
  singleQuote: "A@{'label': Changed}",
  colonKey: 'A@{"a:b": ignored, label: Changed}',
  singleColon: "A@{'a:b': ignored, label: Changed}",
  quoteKey: "A@{'it''s': ignored, label: Changed}",
  escapedQuoteKey: 'A@{"say\\\"hi": ignored, label: Changed}',
  invalidEscape: 'A@{"bad\\q": ignored, label: Changed}',
  invalidUnicode: 'A@{"bad\\uXYZ0": ignored, label: Changed}',
  extraQuoted: 'A@{"label" "other": Changed}',
  unknown: 'A@{"\\u006eame": ignored, label: Changed}',
};
const cases = Object.entries(bodies).map(([id, body]) => {
  const source = `agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
  const result = parseAgentflow(source);
  return { id, source, error: result.diagnostics.some(item => item.severity === 'error'),
    nodes: [...result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType, shape: node.shape })),
      ...result.model.flows.map(node => ({ id: node.id, label: node.title, type: node.labelType, collapsed: node.collapsed }))],
    warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) };
});
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/metadata-keys.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow metadata-key corpus drift.');
console.log(`Agentflow metadata-key corpus: ${cases.length} cases.`);
