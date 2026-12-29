import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
  key: 'A@{la}@{bel: Changed}',
  shapeKey: 'A@{sha}@{pe: tool}',
  typeKey: 'A@{label: Changed, labelTy}@{pe: string}',
  plain: 'A@{label: fir}@{st}',
  whitespace: 'A@{label: first}@{ second}',
  empty: 'A@{label: fir}@{}@{st}',
  many: 'A@{la}@{bel: f}@{ir}@{st, sha}@{pe: to}@{ol}',
  type: 'A@{label: Changed, labelType: str}@{ing}',
  shape: 'A@{label: Changed, shape: to}@{ol}',
  number: 'A@{label: 1}@{2}',
  boolean: 'A@{label: fa}@{lse}',
  null: 'A@{label: nu}@{ll}',
  list: 'A@{label: [one,}@{two]}',
  listWord: 'A@{label: [one}@{two, three]}',
  nestedList: 'A@{label: [one, [tw}@{o, three]]}',
  quotedLiteral: 'A@{label: "fir}@{st"}',
  singleQuotedJoin: "A@{label: 'fir}@{st'}",
  singleKey: "A@{'la}@{bel': Changed}",
  doubleKeyLiteral: 'A@{"la}@{bel": ignored}',
  singleApostrophe: "A@{label: 'it''s re}@{ady'}",
  unicode: 'A@{label: Café 👩🏽‍💻 re}@{ady}',
  replacement: 'A@{label: Previous}\nA@{la}@{bel: Changed}',
  chained: 'A@{label: fir}@{st} --> C[Next]',
  followingClass: 'A@{label: fir}@{st}\nclass A hot\nclassDef hot fill:#abcdef',
  unknownShape: 'A@{shape: un}@{known}',
  quotedList: 'A@{label: ["one}@{two", th}@{ree]}',
  invalidQuoted: 'A@{label: "first"}@{"second"}',
  encoded: 'A@{label: first &am}@{p; second}',
  comma: 'A@{label: first}@{,shape: tool}',
  blockLiteral: 'A@{\n label: |-\n   literal}@{text\n}',
  blockPlain: 'A@{\n label: first\n  sec}@{ond\n}',
  retry: 'A@{\n label: fir}@{st,\n payload: [one],\n}',
  convertedRetry: 'A@{\n label: [one, tw}@{o],\n shape: tool,\n}',
  duplicate: 'A@{la}@{bel: first, label: second}',
  duplicateJoined: 'A@{label: first,}@{la}@{bel: second}',
  alias: 'A@{label: Changed, payload: *mis}@{sing}',
  flow: 'flow work[Work]@{vi}@{ew: colla}@{psed}\nInner[Hidden]\nend',
};
const cases = Object.entries(bodies).map(([id, body]) => {
  const source = `agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
  const result = parseAgentflow(source);
  return { id, source, error: result.diagnostics.some(item => item.severity === 'error'),
    nodes: [...result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType, shape: node.shape })),
      ...result.model.flows.map(node => ({ id: node.id, label: node.title, type: node.labelType, collapsed: node.collapsed }))],
    warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) };
});
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/metadata-fragments.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow metadata-fragment corpus drift.');
console.log(`Agentflow metadata-fragment corpus: ${cases.length} cases.`);
