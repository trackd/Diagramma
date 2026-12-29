import assert from 'node:assert/strict';
import test from 'node:test';

// The corpus sources that name no theme, drawn in the dark one: how many have Mermaid's size and colours. The differences are in
// docs/internal/history/release-plan-2026-12.md. A fix raises `same` or `colours`: raise it here too.
// `block-cases/edge-glued` is 26 px wider by a ruling (block edges): both heads of its `a<-->b` have room.
// Nine more would have the same colours but for a ruling: a clickable gantt task can be read in the dark themes.
const known = { compared: 3217, same: 3036, close: 34, worse: 147, colours: 3012 };

test('the dark theme has the sizes and colours it has in Mermaid 13', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  process.env.DIAGRAMMA_EXPORTER ??= process.env.DIAGRAMMA_SVG_EXPORTER;
  const { run } = await import('./size-corpus.mjs'), results = await run(undefined, 'dark');
  const graded = grade => results.filter(entry => entry.grade === grade).length;
  assert.deepEqual({
    compared: results.length, same: graded('same'), close: graded('close'), worse: graded('worse'),
    colours: results.filter(entry => Object.keys(entry.colours).length === 0).length,
  }, known);
});
