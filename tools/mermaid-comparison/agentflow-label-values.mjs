import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
for (const value of ['null', 'Null', '~', 'false', 'FALSE', 'true', 'True', '0', '-0', '0.0', '12', '-12', '1.50', '1e3', '1e-7', '1e-6', '1e20', '1e21',
 '0x10', '0o17', '0b101', '.inf', '-.inf', '.nan', 'yes', 'on', '123_456', '"0"', "''", '"false"', '[]', '[one, two]', '[1, true, null, false]',
 '[one, [two, three], null]', '["a,b", \'it\'\'s\']', '[one,]', '["Bad\\q"]', "[it's ready, next]", '007', '1e309', '[.inf, .nan]']) {
 for (const prior of [false, true]) {
  const source = `agentflow-beta\n${prior ? 'A[Original]\n' : ''}A@{ label: ${value} }\nB[Recovered]`;
  const result = parseAgentflow(source);
  cases.push({ id: `${cases.length}-${prior ? 'replace' : 'initial'}`, value, prior, source,
   error: result.diagnostics.some(item => item.severity === 'error'),
   expected: result.model.vertices.find(node => node.id === 'A').text,
   warnings: result.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
 }
}
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/label-values.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow label-value corpus drift.');
console.log(`Agentflow label-value corpus: ${cases.length} cases.`);
