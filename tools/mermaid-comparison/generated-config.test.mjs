import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { configTypeNames, generatedConfigCases, themedConfigCases } from './generated-config.mjs';

test('the generated settings are the same on every machine and run', () => {
  const cases = generatedConfigCases(20);
  assert.equal(cases.length, 20 * configTypeNames.length);
  assert.equal(createHash('sha256').update(cases.map(entry => entry.source).join('')).digest('hex').slice(0, 16), '56031e763cc68be0');
  // A shorter run holds the first of a longer one.
  assert.deepEqual(generatedConfigCases(3, 13, ['pie']), cases.filter(entry => entry.type === 'pie').slice(0, 3));
});

// Of 8 sources a type, how many differ in each way; the causes are in docs/internal/history/release-plan-2026-12.md. A fix lowers a number: lower it here too.
const known = { size: 0, effect: 0, colours: 0, fonts: 0, lines: 0, root: 0, warnings: 0 };

test('settings are accepted as Mermaid 13 accepts them and change what they change there', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareConfig, configTable } = await import('./generated-config.mjs'), rows = configTable(await compareConfig(generatedConfigCases(8)));
  for (const { type, sources, theirs, accept } of rows) assert.deepEqual({ type, theirs, accept }, { type, theirs: sources, accept: 0 });
  const sums = Object.fromEntries(['size', 'effect', 'colours', 'fonts', 'lines', 'root', 'warnings'].map(key => [key, rows.reduce((sum, row) => sum + row[key], 0)]));
  assert.deepEqual(sums, known);
});

test('a colour variable under a named theme draws what it draws there', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { compareConfig } = await import('./generated-config.mjs'), results = await compareConfig(themedConfigCases(['usecase', 'c4-beta', 'mindmap', 'pie', 'quadrant', 'kanban', 'gantt', 'timeline', 'c4', 'treemap']));
  assert.ok(results.length > 1000 && results.every(entry => entry.theirs));
  assert.deepEqual(results.filter(entry => Object.keys(entry.found).length).map(entry => `${entry.id} ${entry.under} ${JSON.stringify(entry.settings)}`), []);
});
