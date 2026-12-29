import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { generatedGraphNames, generatedTypeCases, generatedTypeNames } from './generated-types.mjs';

test('the generated sources are the same on every machine and run', () => {
  const cases = generatedTypeCases(40), text = cases.map(entry => entry.source).join('');
  assert.equal(cases.length, 40 * generatedTypeNames.length);
  assert.equal(createHash('sha256').update(text).digest('hex').slice(0, 16), '8bcaef849abdb169');
  // A shorter run holds the first of a longer one.
  assert.deepEqual(generatedTypeCases(3, 13, ['pie']), cases.filter(entry => entry.type === 'pie').slice(0, 3));
});

// Of 40 sources a type: those both draw, those equal in meaning, those equal in size, and those whose size only a ruling changes
// (docs/internal/support-matrix.md; generated-types.mjs `rulings`). The rest is in docs/internal/history/release-plan-2026-12.md.
const pinned = {
  sequence: [40, 40, 39, 1], zenuml: [40, 40, 22, 17], gantt: [40, 40, 39, 1], timeline: [40, 40, 40, 0],
  journey: [40, 40, 39, 1], gitgraph: [40, 40, 29, 11], kanban: [37, 37, 25, 12], pie: [40, 40, 40, 0],
  xychart: [35, 35, 34, 0], quadrant: [40, 40, 40, 0], radar: [38, 38, 38, 0], sankey: [38, 38, 38, 0],
  treemap: [40, 40, 27, 13], treeview: [40, 40, 35, 5], packet: [40, 40, 28, 12], block: [40, 40, 8, 32],
  c4: [40, 40, 33, 7], 'c4-beta': [40, 40, 30, 2], mindmap: [40, 40, 37, 3], ishikawa: [38, 38, 38, 0],
  venn: [40, 40, 40, 0], wardley: [40, 38, 40, 0], cynefin: [40, 40, 36, 4], railroad: [40, 40, 37, 2],
  eventmodeling: [40, 40, 40, 0], json: [40, 40, 38, 2], yaml: [40, 40, 40, 0],
};

// Drawn here alone, by a ruling (deliberate-differences.json): sankey names in Hebrew and with an emoji.
const oursAlone = { sankey: 2 };

test('the generated sources are accepted, mean and measure what Mermaid 13 makes of them', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareTypes, table } = await import('./generated-types.mjs'), rows = table(await compareTypes(generatedTypeCases(40)));
  for (const { type, crash, refused, extra } of rows) assert.deepEqual({ type, crash, refused, extra }, { type, crash: 0, refused: 0, extra: oursAlone[type] ?? 0 });
  assert.deepEqual(Object.fromEntries(rows.map(row => [row.type, [row.both, row.meaning, row.size, row.ruled]])), pinned);
});

// Refused as terminal text for its size limit alone (240 columns).
const tooWide = { block: 7, railroad: 1 };

test('the generated sources are drawn as terminal text without cutting a label', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareTypesText, textTable } = await import('./generated-types.mjs'), rows = textTable(await compareTypesText(generatedTypeCases(40)));
  for (const { type, crash, refused, extra, cut } of rows)
    assert.deepEqual({ type, crash, refused, extra, cut }, { type, crash: 0, refused: tooWide[type] ?? 0, extra: oursAlone[type] ?? 0, cut: 0 });
  // What is left is by a ruling, such as the type of a ZenUML result (`r:Record`), which 13's SVG shows and its text leaves out.
  assert.equal(rows.reduce((sum, row) => sum + row.text, 0), 916);
});

test('the generated graph sources are the same on every machine and run', () => {
  const text = generatedTypeCases(40, 13, generatedGraphNames).map(entry => entry.source).join('');
  assert.equal(createHash('sha256').update(text).digest('hex').slice(0, 16), 'b45e8ae524a317b9');
});

// Of 40 sources a graph type: those both draw, those only ours accepts, by a ruling and by none, those equal in meaning, and those whose
// boxes, lines and words look alike (look.mjs; places, sizes and routes are not compared). The rest is in docs/internal/history/release-plan-2026-12.md.
const graphsPinned = {
  // Words in a colour that paints nothing keep their ink, by a ruling: alike in flowchart and swimlane.
  flowchart: [39, 1, 0, 39, 38],
  // Two more look otherwise on purpose: 13 draws a box inside a group it isn't in (6 and 20).
  swimlane: [35, 5, 0, 35, 32],
  agentflow: [38, 0, 0, 38, 34],
  class: [26, 14, 0, 26, 26],
  // Two more differ by a ruling: every `:::class` counts.
  state: [39, 2, 0, 39, 36],
  er: [40, 0, 0, 40, 36],
  requirement: [40, 0, 0, 40, 40],
  usecase: [38, 2, 0, 38, 32],
};

// As terminal text: crashes, refusals, cut labels, and labels with letters Mermaid 13 has and ours lacks.
const graphsText = {
  flowchart: [0, 0, 0, 0],
  swimlane: [0, 0, 0, 0],
  agentflow: [0, 0, 0, 0],
  class: [0, 0, 0, 0],
  state: [0, 0, 0, 0],
  er: [0, 0, 0, 0],
  requirement: [0, 0, 0, 0],
  usecase: [0, 0, 0, 0],
};

test('the generated graph sources are accepted, mean and look like what Mermaid 13 makes of them', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareTypes, table } = await import('./generated-types.mjs'), rows = table(await compareTypes(generatedTypeCases(40, 13, generatedGraphNames)));
  for (const { type, crash, refused } of rows) assert.deepEqual({ type, crash, refused }, { type, crash: 0, refused: 0 });
  assert.deepEqual(Object.fromEntries(rows.map(row => [row.type, [row.both, row.ruled, row.extra, row.meaning, row.look]])), graphsPinned);
});

test('the generated graph sources are drawn as terminal text without cutting a label', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareTypesText, textTable } = await import('./generated-types.mjs'), rows = textTable(await compareTypesText(generatedTypeCases(40, 13, generatedGraphNames)));
  assert.deepEqual(Object.fromEntries(rows.map(row => [row.type, [row.crash, row.refused, row.cut, row.missing]])), graphsText);
});
