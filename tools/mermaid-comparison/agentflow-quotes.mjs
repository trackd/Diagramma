import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const values = {
 double: '"First line"', single: "'First line'", apostrophe: "'It''s done'",
 'double-lines': '"First\n Second"', 'double-blank': '"First\n\n Second"',
 'double-spaces': '"First  \n  Second"', 'single-lines': "'First\n Second'",
 'single-blank': "'First\n\n Second'", 'single-spaces': "'First  \n  Second'",
 newline: '"First\\nSecond"', hex: '"\\x41\\u03a9\\U0001f600"', slash: '"First\\/Second"',
 backslash: '"First\\\\Second"', quote: '"First\\"Second"', space: '"First\\ Second"',
 'single-literal': "'First\\nSecond'", 'bad-escape': '"Bad\\q escape"',
 'bad-hex': '"Bad\\xZZ"', 'short-hex': '"Bad\\x1"', 'short-unicode': '"Bad\\u123"',
 'large-unicode': '"Bad\\U00110000"', 'negative-unicode': '"Bad\\U-0000001"',
 'escaped-break': '"First\\\n Second"', 'single-trailing': "'First\n'",
 'single-leading': "'\n First'", 'double-leading': '"\n First"', 'double-trailing': '"First\n"',
 'control-escapes': '"\\0\\a\\b\\t\\v\\f\\r\\e"',
 'unicode-escapes': '"\\N\\_\\L\\P"',
};
const cases = Object.entries(values).map(([id, value]) => {
 const source = `agentflow-beta\nA@{\n label: ${value}\n}\nB[Recovered]`;
 const result = parseAgentflow(source);
 return { id, source, raw: value.slice(1, -1), expected: result.model.vertices.find(node => node.id === 'A').text,
   error: result.diagnostics.some(item => item.severity === 'error') };
});
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/quotes.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Quoted-label corpus drift.');
console.log(`Agentflow quoted-label corpus: ${cases.length} cases.`);
