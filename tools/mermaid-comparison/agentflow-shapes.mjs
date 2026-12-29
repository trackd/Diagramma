import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
const add = (id, body) => {
 const source = `agentflow-beta\n${body}`;
 const result = parseAgentflow(source);
 cases.push({ id, source, error: result.diagnostics.some(item => item.severity === 'error'),
   nodes: result.model.vertices.map(node => ({ id: node.id, label: node.text, shape: node.shape })),
   warnings: result.diagnostics.filter(item => ['SHAPE_REMOVED', 'SHAPE_UNSUPPORTED'].includes(item.code))
     .map(item => ({ code: item.code, message: item.message, text: source.slice(item.range.start, item.range.end) })) });
};
for (const name of ['task','tool','input','decision','action','refdoc','lin-doc','lined-document','round','rect','rounded','event','fr-rect',
 'subroutine','subprocess','subproc','framed-rectangle','diamond','diam','hexagon','hex','lean-right','lean-r','doc','document','circle',
 'stadium','terminal','cylinder','tag-rect','delay','lin-rect','win-pane','curv-trap','cloud','not-a-shape','Task','lean_right'])
 add(`metadata-${name}`, `A@{ shape: ${name}, label: Work }\nB[Recovered]`);
for (const [name, shape] of Object.entries({ square: '[Work]', round: '(Work)', tool: '[[Work]]', input: '[/Work/]',
 decision: '{Work}', action: '{{Work}}', circle: '((Work))', doublecircle: '(((Work)))', stadium: '([Work])',
 cylinder: '[(Work)]', left: '[\\Work\\]', trapezoid: '[/Work\\]', inverse: '[\\Work/]', odd: '>Work]' })) add(`bracket-${name}`, `A${shape}`);
add('replacement-supported', 'A((Old))\nA@{ shape: tool }');
add('replacement-removed', 'A[Old]\nA@{ shape: circle }');
add('label-keeps-shape', 'A((Old))\nA@{ label: New }');
add('hidden', 'flow work[Work]@{ view: collapsed }\nA((Hidden))\nend');
add('connector', 'A((Old))\nconnector A[Service]');
add('flow', 'A((Old))\nflow A[Work]\nB\nend');
add('two-warnings', 'A((First))\nB([Second])');
add('repeated-supported', 'A@{ shape: circle }@{ shape: tool }\nB[Recovered]');
add('repeated-removed', 'A@{ shape: tool }@{ shape: circle }\nB[Recovered]');
add('bracket-replacement', 'A((Old))\nA[New]');
add('multiline-metadata', 'A@{\n shape: circle\n label: Work\n}');
add('escaped-shape', String.raw`A@{ shape: "\u0074ool", label: Work }`);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/shapes.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow shape corpus drift.');
console.log(`Agentflow shape corpus: ${cases.length} cases.`);
