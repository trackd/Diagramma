import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
const add = (id, attributes) => {
 const source = `agentflow-beta\nA@{${attributes}}\nB[Recovered]`;
 const result = parseAgentflow(source);
 cases.push({ id, source, error: result.diagnostics.some(item => item.severity === 'error'),
  keys: Object.keys(result.model.vertices.find(node => node.id === 'A')?.metadata ?? {}),
  nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType })),
  warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
};
for (const [id, value] of Object.entries({empty:'{}', flat:'{ count: 2, tags: [one, two] }', nested:'{ outer: { inner: value }, flag: true }',
 quoted: '{ "name": "a,b", \'other\': \'it\'\'s ready\' }', list: '[{a: 1}, [null, {b: 2}]]',
 duplicate:'{a: 1, a: 2}', mismatched:'{a: [one, two}', invalidEscape:'{a: "Bad\\q"}', missingColon:'{a, b}',
 trailing:'{a: 1,}', colonText:'{a: "key: value"}', braces:'{a: "{ braces }"}' })) {
 add(`payload-${id}`, ` label: Work, payload: ${value} `);
 add(`label-${id}`, ` label: ${value} `);
}
add('block-payload', '\n label: Work\n payload:\n   count: 2\n   tags: [one, two]\n');
add('block-label', '\n label:\n   name: Work\n   count: 2\n');
add('block-nested', '\n label: Work\n payload:\n   outer:\n     inner: value\n   active: true\n');
add('block-list-label', '\n label:\n   - one\n   - two\n   - 12\n');
add('block-list-maps', '\n label:\n   - name: First\n     count: 1\n   - name: Second\n');
add('block-empty-value', '\n label: Work\n payload:\n shape: tool\n');
add('block-duplicate', '\n label: Work\n payload:\n   count: 1\n   count: 2\n');
add('block-map-list', '\n label: Work\n payload:\n   items:\n     - first\n     - second\n');
add('block-label-number', '\n label:\n   12\n');
add('block-label-quoted', '\n label:\n   "Ready"\n');
add('block-label-plain', '\n label:\n   First line\n   second line\n');
add('block-list-empty', '\n label:\n   - one\n   -\n   - two\n');
add('block-list-comment', '\n label:\n   - one # first\n   # comment\n   - two\n');
add('block-map-comment', '\n label: Work # label comment\n # outer comment\n payload:\n   # nested comment\n   count: 2 # count\n   active: true\n');
add('block-indentless', '\n label:\n - one\n - two\n shape: task\n');
add('block-nested-indentless', '\n label: Work\n payload:\n   items:\n   - one\n   - two\n   next: value\n');
add('block-invalid-indent', '\n label: Work\n payload:\n   first: 1\n    second: 2\n');
add('block-mixed', '\n label:\n   - one\n   wrong: value\n');
add('block-comment-quotes', '\n # ignored " and }\n label: Work\n payload:\n   count: 2\n');
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/collections.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow collection corpus drift.');
console.log(`Agentflow collection corpus: ${cases.length} cases.`);
