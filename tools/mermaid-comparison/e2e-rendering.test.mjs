import { strict as assert } from 'node:assert';
import { test } from 'node:test';
import { dedent, renderingSources } from './e2e-rendering.mjs';

const sources = code => renderingSources(code).sources.map(entry => entry.source);

test('dedent removes the shared indentation and the blank edges', () => {
  assert.equal(dedent('\n      flowchart LR\n        A --> B\n\n      B --> C\n    '), 'flowchart LR\n  A --> B\n\nB --> C');
  assert.equal(dedent('sequenceDiagram\n    Alice->>Bob: hi\n      Bob->>Alice: yo'), 'sequenceDiagram\nAlice->>Bob: hi\n  Bob->>Alice: yo');
  assert.equal(dedent('pie\n"a": 1'), 'pie\n"a": 1');
  assert.equal(dedent('\r\n  a\r\n  b\r\n'), 'a\nb');
  assert.equal(dedent('   \n  '), '');
});

test('template literal, quoted and dedent arguments of the rendering calls', () => {
  const code = [
    "import { imgSnapshotTest, renderGraph } from '../../helpers/util.ts';",
    "// imgSnapshotTest(page, testInfo, `not a call`);",
    'test("a", async ({ page }, testInfo) => {',
    '  await imgSnapshotTest(',
    '    page,',
    '    testInfo,',
    '    `',
    '      flowchart LR',
    '        A["say \\`hi\\`"] --> B',
    '    `,',
    "    { theme: 'dark', fn: (x) => x(1, 2) }",
    '  );',
    "  await renderGraph(page, testInfo, 'pie\\n  \"a\": 1', { screenshot: false });",
    '  await renderGraph(page, testInfo, dedent`',
    '      erDiagram',
    '        A ||--o{ B : has',
    '  `);',
    "  const s = 'imgSnapshotTest(page, testInfo, `quoted`)';",
    '});',
  ].join('\n');
  const found = renderingSources(code);
  assert.deepEqual(found.sources.map(entry => entry.source), ['flowchart LR\n  A["say `hi`"] --> B', 'pie\n"a": 1', 'erDiagram\n  A ||--o{ B : has']);
  assert.deepEqual(found.sources.map(entry => entry.line), [4, 13, 14]);
  assert.equal(found.dynamic, 0);
});

test('const names, arrays, concatenation and substitutions resolve; run-time values are counted', () => {
  const code = [
    'const header = `flowchart TB`;',
    'const listed = `erDiagram',
    '  A ||--o{ B : has',
    '`;',
    'const unlisted = "block-beta\\n  A";',
    'test("t", async () => {',
    '  await renderGraph(page, testInfo, [listed, unlisted], { name: "x" });',
    '  await imgSnapshotTest(page, testInfo, `${header}\\n  A --> B`);',
    '  await imgSnapshotTest(page, testInfo, header + "\\n  C --> D");',
    '  await renderForDom(page, testInfo, later, "id", {});',
    '  for (const shape of shapes) await imgSnapshotTest(page, testInfo, `flowchart\\n  A@{ shape: ${shape} }`);',
    '  let built = `flowchart TB\\n`;',
    '  built += `  A --> B`;',
    '  await imgSnapshotTest(page, testInfo, built);',
    '  await imgSnapshotTest(page, testInfo, makeDiagram(3));',
    '  await imgSnapshotTest(page, testInfo, diagramData.flowchart);',
    '});',
    'const later = `usecase-beta',
    '  actor User`;',
  ].join('\n');
  const found = renderingSources(code);
  assert.deepEqual(found.sources.map(entry => entry.source), [
    'erDiagram\nA ||--o{ B : has', 'block-beta\nA', 'flowchart TB\nA --> B', 'flowchart TB\nC --> D', 'usecase-beta\nactor User',
  ]);
  assert.equal(found.dynamic, 4);
});

test('the nearest earlier const of a name wins', () => {
  const code = [
    'test("one", async () => { const diagram = `pie\\n"a": 1`; await imgSnapshotTest(page, testInfo, diagram); });',
    'test("two", async () => { const diagram = `pie\\n"b": 2`; await imgSnapshotTest(page, testInfo, diagram); });',
  ].join('\n');
  assert.deepEqual(sources(code), ['pie\n"a": 1', 'pie\n"b": 2']);
});
