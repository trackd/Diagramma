import { test } from 'node:test';
import assert from 'node:assert/strict';
import { asciiMarks, cellsOf, compareAscii, compareMarks, markOf } from './text-marks.mjs';

/** Styled rows from a drawing and a map of who owns each cell, as Mermaid 13 gives them: `c` connector, `b` border, `L` label. */
const styled = (text, owners) => text.split('\n').map((row, y) => cellsOf(row)[0].map((cell, x) =>
  ({ text: cell, role: { c: 'connector', b: 'border', L: 'label' }[owners.split('\n')[y]?.[x]] })).filter(run => run.text !== ''));
const drawing = (text, owners) => ({ text, styledRows: styled(text, owners) });

const boxes = head => `┌───┐    ┌───┐\n│ A ├───${head}│ B │\n└───┘    └───┘`;
const boxOwners = 'bbbbb    bbbbb\nb L ccccc b L b\nbbbbb    bbbbb'.replace('ccccc b', 'ccccc' + 'b');
const flow = (line, head, extra = '') => ({ text: `┌───┐    ┌───┐\n│ A │${line}${head}│ B │\n└───┘    └───┘${extra}`,
  marks: { shapes: [[0, 0, 5, 3], [9, 0, 5, 3]], links: [{ from: 0, to: 1, points: [5, 1, 8, 1] }] } });

test('an edge with the same head and line is the same', () => {
  assert.deepEqual(compareMarks('flowchart', drawing(boxes('►'), boxOwners), flow('───', '▶')), { compared: 1, unread: 0, differences: {} });
});

test('a wrong head, a missing head and a wrong line are found', () => {
  const mermaid = drawing(boxes('►'), boxOwners);
  assert.deepEqual(compareMarks('flowchart', mermaid, flow('───', '▷')).differences, { heads: ['A -> B -> A -T B'] });
  assert.deepEqual(compareMarks('flowchart', mermaid, flow('───', '─')).differences, { heads: ['A -> B -> A - B'] });
  assert.deepEqual(compareMarks('flowchart', mermaid, flow('┄┄┄', '▶')).differences, { lines: ['A -> B -> A .> B'] });
});

test('an edge read on one side only is counted, and its marks compared', () => {
  const none = { text: '┌───┐    ┌───┐\n│ A │    │ B │\n└───┘    └───┘', marks: { shapes: [[0, 0, 5, 3], [9, 0, 5, 3]], links: [] } };
  assert.deepEqual(compareMarks('flowchart', drawing(boxes('►'), boxOwners), none), { compared: 0, unread: 1, differences: { glyphs: '>1 - ->  ' } });
});

test('the open head `A->B` had before it was corrected is found', () => {
  // Mermaid 13 draws `->` as a plain line (solid_open); Diagramma drew ▷.
  const text = '┌───┐   ┌───┐\n│ A │   │ B │\n└───┘   └───┘\n  ┆       ┆\n  ├───────┆\n  ┆       ┆';
  const owners = 'bbbbb   bbbbb\nb L b   b L b\nbbbbb   bbbbb\n  c       c\n  ccccccccc\n  c       c';
  const ours = row => ({ text: text.replace('├───────┆', row), marks: { shapes: [[0, 0, 5, 3], [8, 0, 5, 3]], links: [{ from: 0, to: 1, points: [2, 4, 10, 4] }] } });
  assert.deepEqual(compareMarks('sequence', drawing(text, owners), ours('├───────┆')).differences, {});
  assert.deepEqual(compareMarks('sequence', drawing(text, owners), ours('├──────▷┆')).differences, { heads: ['A - B -> A -T B'] });
});

test('the ASCII charset is read cell for cell, a mark of two cells whole', () => {
  const read = (text, ascii) => { const into = {}; assert.equal(asciiMarks(into, text, ascii, () => true), true); return into; };
  const mermaid = read('──▷', '-|>'), ours = read('──▷', '-->');
  assert.deepEqual(mermaid['T right'], { '|>': 1 });
  assert.deepEqual(compareAscii(mermaid, ours), { 'T right': '|> -> >' });
  assert.deepEqual(compareAscii(mermaid, mermaid), {});
  assert.equal(asciiMarks({}, '─▷', '-|>', () => true), false);
});

test('a glyph names its mark, whichever way it points', () => {
  assert.deepEqual([...'►▲▷△◆◇●✕⊕(⇀Λ╪'].map(glyph => markOf(glyph)), ['>', '>', 'T', 'T', 'D', 'd', 'O', 'x', '+', ')', 'barb-up ', 'm', '1']);
  assert.equal(markOf('o', true), '0');
  assert.equal(markOf('─'), undefined);
});

test('a crossing with a thick line does not make a thin one thick, nor the other way round', () => {
  // The glyph of a crossing shows both weights, so a line is read from the cells it has to itself.
  assert.deepEqual(compareMarks('flowchart', drawing(boxes('►'), boxOwners), flow('─╂─', '▶')).differences, {});
  assert.deepEqual(compareMarks('flowchart', drawing(boxes('►'), boxOwners), flow('━┿━', '▶')).differences, { lines: ['A -> B -> A => B'] });
  assert.deepEqual(compareMarks('flowchart', drawing(boxes('►'), boxOwners), flow('─╋─', '▶')).differences, {});
});
