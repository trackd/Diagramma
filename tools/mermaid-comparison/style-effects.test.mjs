import { test } from 'node:test';
import assert from 'node:assert/strict';
import { effect, styleCases, styledTypeNames } from './style-effects.mjs';

test('every element of every type gets each property', () => {
  const cases = styleCases(styledTypeNames, true);
  assert.equal(cases.length, 2363);
  assert.equal(new Set(cases.map(entry => entry.id)).size, cases.length);
  assert.ok(cases.every(entry => !entry.source.includes('STYLE') && !entry.base.includes('STYLE')));
});

test('an effect is what a style adds, or what goes where it adds nothing', () => {
  assert.deepEqual(effect({ corner: { '12x12': 1 }, fill: { a: 1 } }, { corner: { '0x0': 1 }, fill: { a: 1 } }), { corner: '12x12' });
  assert.deepEqual(effect({ stroke: {} }, { stroke: { b: 1 } }), { stroke: 'without b' });
});

// How many of the short list do another thing than in Mermaid 13; the causes are in docs/internal/history/release-plan-2026-12.md. A fix lowers a number: lower it here too.
const known = { flowchart: 0, swimlane: 0, agentflow: 0, class: 0, state: 0, er: 0, requirement: 0, usecase: 0, block: 0, treemap: 0, json: 0, yaml: 0, venn: 0, c4: 0, 'c4-beta': 0, quadrant: 0 };

test('a style property does what it does in Mermaid 13', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareStyles, styleTable } = await import('./style-effects.mjs'), rows = styleTable(await compareStyles(styleCases(styledTypeNames, true)));
  assert.deepEqual(Object.fromEntries(rows.map(({ type, differ }) => [type, differ])), known);
  assert.equal(rows.reduce((sum, row) => sum + row.drawn, 0), 1620);
});
