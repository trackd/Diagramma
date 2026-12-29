import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const values = {
  before: '[# comment\n one, two]',
  between: '[one, # comment\n two]',
  after: '[one # comment\n, two]',
  last: '[one, two # comment\n]',
  nested: '[one, # comment\n [two, three]]',
  inner: '[one, [two, # comment\n three]]',
  onlyComment: '[# comment\n]',
  finalComma: '[one, # comment\n]',
  commentComma: '[one # ignored comma,\n, two]',
  hashText: '[a#b, c]',
  quotedHash: '["a # b", c]',
  quotedComma: '[one, "two, three"]',
  doubledQuote: "[one, 'it''s']",
  escapedQuote: '[one, "two\\\"three"]',
  multiline: '[first\n second]',
  multilineBlank: '[first\n\n second]',
  multilineNested: '[one, [first\n second, third]]',
  colon: '[a:b, c: d]',
  colonPrefix: '[one, : two]',
  questionPrefix: '[one, ? two]',
  emptyColon: '[one, :]',
  emptyQuestion: '[one, ?]',
  dashWord: '[one, -two]',
  dashItem: '[one, - two]',
  repeatedComma: '[one,,two]',
  leadingComma: '[,one]',
  missingComma: '[one # comment\n two]',
  quoteJunk: '[one, "first" junk]',
  doubleQuoted: '["first" "second"]',
  singleQuoted: "['first' 'second']",
  nestedQuoteJunk: '[["first" "second"]]',
  topQuoted: '"first" "second"',
  plainQuoted: "'first' 'second'",
  quoteInPlain: "[one, it's ready]",
};
const cases = [];
for (const [id, value] of Object.entries(values)) {
  for (const key of ['label', 'payload']) {
    const source = `agentflow-beta\nA[Original]\nA@{${key}: ${value}}\nB[Recovered]`;
    const result = parseAgentflow(source);
    cases.push({ id: `${key}-${id}`, source, error: result.diagnostics.some(item => item.severity === 'error'),
      nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType })),
      warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
  }
}
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/flow-lists.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow flow-list corpus drift.');
console.log(`Agentflow flow-list corpus: ${cases.length} cases.`);
