import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';

const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
for (const header of ['|', '|-', '|+', '>', '>-', '>+', '|2', '>2-', '|-2']) {
  for (const [name, body] of Object.entries({ lines: '    First\n    Second', paragraph: '    First\n\n    Second', indented: '    First\n      Detail\n    Last', trailing: '    First\n\n' })) {
    const source = `agentflow-beta\nA@{\n label: ${header}\n${body}\n shape: task\n}\nA --> B`;
    const result = parseAgentflow(source);
    if (result.diagnostics.some(item => item.severity === 'error')) throw new Error(JSON.stringify(result.diagnostics));
    cases.push({ id: `${header}-${name}`, source, expected: result.model.vertices.find(node => node.id === 'A').text });
  }
}
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/labels.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow label corpus drift.');
console.log(`Agentflow label corpus: ${cases.length} cases.`);
