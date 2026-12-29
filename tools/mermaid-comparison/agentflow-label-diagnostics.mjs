import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {};
for (const [id, label] of Object.entries({
  bold: '<b>Bold</b> <i>Italic</i>', break: 'First<br>second', html: '<u>Under</u>',
  tags: '<span>Span</span><code>Code</code>', encoded: '&lt;u&gt;Literal&lt;/u&gt;',
  code: '`<u>Code</u>`', script: '<script>hidden</script>After', style: '<style>hidden</style>After',
  math: '$$x+1$$', emptyMath: '$$$$', openMath: '$$x',
  icon: 'fa:fa-user', iconPrefixes: 'fab:fa-user fad:fa-user fak:fa-user fal:fa-user far:fa-user fas:fa-user',
  iconBoundary: 'sofa:fa-user', emptyIcon: 'fa:fa-', unknownIconPrefix: 'fax:fa-user',
  codeFeatures: '`$$x$$ fa:fa-user`', encodedMath: '&#36;&#36;x&#36;&#36;',
  mixed: '<u>Under</u> $$x$$ fa:fa-user',
})) bodies[id] = `A@{label: ${JSON.stringify(label)}}`;
bodies.text = 'A@{label: "<u>Under</u> $$x$$ fa:fa-user", labelType: text}';
bodies.string = 'A@{label: "<u>Under</u> $$x$$ fa:fa-user", labelType: string}';
bodies.edge = 'A -->|"`<u>Edge</u> $$x$$ fa:fa-user`"| B';
bodies.flow = 'flow work["`<u>Work</u> $$x$$ fa:fa-user`"]\nA\nend';
bodies.collapsed = 'flow work["`<u>Work</u> $$x$$ fa:fa-user`"]@{view: collapsed}\nA\nend';
bodies.hidden = 'flow work[Work]@{view: collapsed}\nA@{label: "<u>Hidden</u> $$x$$ fa:fa-user"}\nend';
bodies.hiddenEdge = 'flow work[Work]@{view: collapsed}\nA -->|"`<u>Hidden</u> $$x$$ fa:fa-user`"| B\nend';
bodies.repeated = 'A@{label: "<u>First</u> $$x$$ fa:fa-user"}\nB@{label: "<span>Second</span> $$y$$ fa:fa-house"}';
bodies.tooltip = 'A[Visible]\nclick A "https://example.test" "<u>Tooltip</u> $$x$$ fa:fa-user"';
bodies.ignored = 'A@{label: Visible, payload: "<u>Ignored</u> $$x$$ fa:fa-user"}';
const cases = [];
for (const [id, body] of Object.entries(bodies)) {
  const source = `agentflow-beta\n${body}`;
  mermaid.initialize({ startOnLoad: false });
  const result = await mermaid.render('label-diagnostic-reference', source);
  cases.push({ id, source, warnings: result.warnings.filter(item => ['HTML_DROPPED', 'MATH_NOT_RENDERED', 'ICON_NOT_RENDERED'].includes(item.code)) });
}
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/label-diagnostics.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow label-diagnostic corpus drift.');
console.log(`Agentflow label-diagnostic corpus: ${cases.length} cases.`);
