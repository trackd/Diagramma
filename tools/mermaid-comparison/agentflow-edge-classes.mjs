import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const cases = [];
const defs = '\nclassDef hot stroke:#123456,stroke-width:3px,color:#654321\nclassDef cold stroke:#abcdef,stroke-width:2px';
const add = (id, body, definitions = defs) => {
 const source = `agentflow-beta\n${body}${definitions}`;
 const result = parseAgentflow(source);
 cases.push({ id, source, error: result.diagnostics.some(item => item.severity === 'error'),
  warnings: result.diagnostics.filter(item => item.severity === 'warning').map(item => ({ code: item.code, text: source.slice(item.range.start, item.range.end) })),
  edges: result.model.edges.map(edge => ({ id: edge.id, ast: edge.ast, from: edge.start, to: edge.end, classes: edge.classes, authored: edge.isUserDefinedId })) });
};
add('class', 'A e@--> B\nclass e hot');
add('forward-class', 'class e hot\nA e@--> B');
add('repeated', 'A e@--> B\nclass e hot\nclass e cold\nclass e hot');
add('literal-class-list', 'A e@--> B\nclass e hot,cold');
add('mixed-targets', 'A e@--> B\nclass A,e hot');
add('direct-style', 'A e@--> B\nclass e hot\nstyle e stroke:#fedcba');
add('link-style', 'A e@--> B\nclass e hot\nlinkStyle 0 stroke:#fedcba');
add('link-default', 'A e@--> B\nclass e hot\nlinkStyle default stroke:#fedcba');
add('class-def-after', 'A e@--> B\nclass e hot');
add('class-def-before', 'classDef hot stroke:#123456\nA e@--> B\nclass e hot', '');
add('default-class', 'A e@--> B\nclassDef default stroke:#123456', '');
add('metadata-class', 'A e@--> B\ne@{ class: hot }');
add('inline-reference', 'A e@--> B\ne:::hot');
add('collapsed', 'flow work[Work]@{ view: collapsed }\nA\nend\nA e@--> B\nclass e hot');
add('same-node-edge-id', 'e[Vertex]\nA e@--> B\nclass e hot');
add('fanout', 'A e@--> B & C\nclass e hot');
add('duplicate-edge-id', 'A e@--> B\nC e@--> D\nclass e hot');
add('inline-shared-id', 'e[Vertex]\nA e@--> B\ne:::hot');
add('label-color', 'A e@-->|Status| B\nclass e hot');
add('cold', 'A e@--> B\nclass e cold');
add('parallel', 'A e@--> B\nA --> B\nclass e hot');
add('generated-reference', 'A --> B\nclass L_A_B_0 hot');
add('bare-reference', 'A e@--> B\ne');
add('explicit-default-class', 'A e@--> B\nclassDef default stroke:#123456\nclass e default', '');
add('fanin', 'A & B e@--> C\nclass e hot');
add('many-to-many', 'A & B e@--> C & D\nclass e hot');
add('named-click', 'A e@--> B\nclick e inspect', '\nclassDef clickable stroke:#7799aa,stroke-width:4px');
add('generated-click', 'A --> B\nclick L_A_B_0 inspect', '\nclassDef clickable stroke:#7799aa,stroke-width:4px');
add('shared-click', 'e[Vertex]\nA e@--> B\nclick e inspect', '\nclassDef clickable stroke:#7799aa,stroke-width:4px');
add('class-dash', 'A e@--> B\nclass e dashed', '\nclassDef dashed stroke-dasharray:6 3');
add('class-solid', 'A e@-.- B\nclass e solid', '\nclassDef solid stroke-dasharray:none');
add('link-solid', 'A e@--> B\nclass e dashed\nlinkStyle 0 stroke-dasharray:none', '\nclassDef dashed stroke-dasharray:6 3');
if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for painted edge style checks.');
const browser = await openBrowser();
try {
 const page = await browser.newPage();
 for (const entry of cases.filter(entry => !entry.error)) {
  mermaid.initialize({ startOnLoad: false });
  const { svg } = await mermaid.render('edge-class-reference', entry.source);
  await page.setContent(svg);
  entry.painted = await page.evaluate(() => [...document.querySelectorAll('[data-ast]')]
   .filter(group => group.getAttribute('data-ast').startsWith('e:'))
   .map(group => {
    const path = group.matches('path') ? group : group.querySelector('path');
    const style = getComputedStyle(path);
    const values = style.stroke.match(/^rgb\((\d+), (\d+), (\d+)\)$/)?.slice(1).map(Number)
     ?? style.stroke.match(/^color\(srgb ([\d.]+) ([\d.]+) ([\d.]+)\)$/)?.slice(1).map(value => Math.round(Number(value) * 255));
    return { ast: group.getAttribute('data-ast'), stroke: values ? '#' + values.map(value => value.toString(16).padStart(2, '0')).join('') : style.stroke,
      width: Number.parseFloat(style.strokeWidth), dash: style.strokeDasharray };
   }));
  if (entry.painted.length !== entry.edges.length) throw new Error(`Missing painted reference edge in ${entry.id}`);
 }
} finally {
 await browser.close();
}
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/edge-classes.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow edge-class corpus drift.');
console.log(`Agentflow edge-class corpus: ${cases.length} cases.`);
