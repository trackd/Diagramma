import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
const add = (id, body) => {
 const source = `agentflow-beta\n${body}`;
 const parsed = parseAgentflow(source);
 cases.push({ id, source, error: parsed.diagnostics.some(item => item.severity === 'error'),
  nodes: [...parsed.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType })),
    ...parsed.model.flows.map(node => ({ id: node.id, label: node.title, type: node.labelType }))],
  warnings: parsed.diagnostics.filter(item => item.code === 'NODE_DATA_COERCED').map(item => ({ text: source.slice(item.range.start, item.range.end) })) });
};
for (const type of ['text', 'string', 'markdown', 'html', 'Markdown', 'null', 'false', '0', 'true', '[]', '[text]']) {
 add(`after-${type}`, `A@{ label: '**Ready**', labelType: ${type} }`);
 add(`before-${type}`, `A@{ labelType: ${type}, label: '**Ready**' }`);
 add(`alone-${type}`, `A[**Original**]\nA@{ labelType: ${type} }`);
}
add('default', "A@{ label: '**Ready**' }");
add('plain-bracket', 'A[**Ready**]');
add('quoted-bracket', 'A["**Ready**"]');
add('markdown-bracket', 'A["`**Ready**`"]');
add('replacement', "A@{ label: '**First**', labelType: text }\nA@{ label: '**Last**' }");
add('falsy-label', 'A[**Original**]\nA@{ label: false, labelType: html }');
add('converted', 'A@{ label: [one, two], labelType: text }');
add('both-converted', 'A@{ label: [one, two], labelType: html }');
add('flow-anonymous', 'flow\nA\nend');
add('flow-no-title', 'flow work\nA\nend');
add('flow-text', 'flow work[**Ready**]\nA\nend');
add('flow-string', 'flow work["**Ready**"]\nA\nend');
add('flow-markdown', 'flow work["`**Ready**`"]\nA\nend');
add('converted-text', "A@{ label: ['**Ready**', next], labelType: text }");
add('converted-markdown', "A@{ label: ['**Ready**', next], labelType: markdown }");
for (const type of ['text', 'string', 'markdown'])
 add(`block-${type}`, `A@{\n label: |-\n    **First**\n    **Second**\n labelType: ${type}\n}`);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/label-types.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow label-type corpus drift.');
console.log(`Agentflow label-type corpus: ${cases.length} cases.`);
