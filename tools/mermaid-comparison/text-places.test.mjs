import { test } from 'node:test';
import assert from 'node:assert/strict';
import { cellsOf, mermaidGrid } from './text-marks.mjs';
import { comparePlaces, diagrammaFaults, mermaidFaults, movedInAscii, numberFaults } from './text-places.mjs';

/** Styled rows from a drawing and a map of who owns each cell, as Mermaid 13 gives them: `c` connector, `b` border, `L` label. */
const grid = (text, owners) => mermaidGrid(text, text.split('\n').map((row, y) => cellsOf(row)[0].map((cell, x) =>
  ({ text: cell, role: { c: 'connector', b: 'border', L: 'label' }[owners.split('\n')[y]?.[x]] })).filter(run => run.text !== '')));
/** Our drawing with a link from A to B, `rows` its label's `[x, y, text]`. */
const ours = (text, points, label, rows) => [text, { shapes: [[0, 0, 5, 3, 'Rectangle'], [12, 0, 5, 3, 'Rectangle']], labels: rows, links: [{ from: 0, to: 1, label, points }] }];

test('labels stacked away from their lines are found: the two "Aborted" of stateDiagram.spec.js#20 before they were fixed', () => {
  // The foot of that drawing: two transitions into the end state, whose labels stood two rows under it.
  const text = '│   │  │\n▼   ▼  │\n       │\n      ◀┘\n\n Aborted\n Aborted';
  const marks = { shapes: [[2, 3, 3, 1, 'FinalState']], labels: [[1, 5, 'Aborted'], [1, 6, 'Aborted']],
    links: [{ from: 0, to: 0, label: 'Aborted', points: [0, 0, 0, 1] }, { from: 0, to: 0, label: 'Aborted', points: [7, 0, 7, 3, 7, 3, 6, 3] }] };
  assert.deepEqual(diagrammaFaults('state', text, marks).faults, ['Aborted: away 4, touching', 'Aborted: touching']);
});

test('a label over the receiver\'s lifeline is found: `Hello Bob, how are you?` before the columns parted for it', () => {
  const text = '  ┆            ┆\n  ┆Hello Bob, how\n  ┆are you?    ┆\n  ├────────────┆\n  ┆            ┆';
  const marks = { shapes: [], labels: [[3, 1, 'Hello Bob, how'], [3, 2, 'are you?']], links: [{ from: 0, to: 1, label: 'Hello Bob, how are you?', points: [2, 3, 15, 3] }] };
  assert.deepEqual(diagrammaFaults('sequence', text, marks), { read: 1, faults: ['Hello Bob, how are you?: over 1'] });
});

test('a label on its own line, or a cell or two from it, stands well', () => {
  assert.deepEqual(diagrammaFaults('flowchart', ...ours('┌───┐       ┌───┐\n│ A │─ yes ▶│ B │\n└───┘       └───┘', [5, 1, 11, 1], 'yes', [[2, 0, 'A'], [7, 1, 'yes']])).faults, []);
  const beside = rows => ours('  │\n  │\n  │\n', [2, 0, 2, 2], 'yes', rows);
  assert.deepEqual(diagrammaFaults('flowchart', ...beside([[5, 1, 'yes']])).faults, []);
  assert.deepEqual(diagrammaFaults('flowchart', ...beside([[6, 1, 'yes']])).faults, ['yes: away 3']);
});

test('a line, a border or an end under a label is found', () => {
  assert.deepEqual(diagrammaFaults('flowchart', ...ours('  │  │\n  │yes\n  │  │', [2, 0, 2, 2], 'yes', [[3, 1, 'yes']])).faults, ['yes: over 1']);
  assert.deepEqual(diagrammaFaults('flowchart', ...ours('  │  ┌\n  │yes\n  │  ', [2, 0, 2, 2], 'yes', [[3, 1, 'yes']])).faults, ['yes: over 1']);
  assert.deepEqual(diagrammaFaults('flowchart', ...ours('  │    \n──│yes──\n  │  ', [2, 0, 2, 2], 'yes', [[3, 1, 'yes']])).faults, ['yes: over 1']);
});

test('Mermaid 13\'s drawing is read the same way, with one line under a label its own', () => {
  const on = '┌───┐       ┌───┐\n│ A ├─ yes ►│ B │\n└───┘       └───┘', owners = 'bbbbb       bbbbb\nb L ccLLLLccb L b\nbbbbb       bbbbb';
  assert.deepEqual(mermaidFaults('flowchart', grid(on, owners), ['yes']), { read: 1, faults: [] });
  const lifelines = '┆    ┆\nI can\n├────┆', cells = 'c    c\nLLLLL \ncccccc';
  assert.deepEqual(mermaidFaults('sequence', grid(lifelines, cells), ['I can']).faults, ['I can: over 1']);
});

test('a label that stands elsewhere in ASCII, or is covered there, is found', () => {
  const [text, marks] = ours('  │ yes', [2, 0, 2, 0], 'yes', [[4, 0, 'yes']]);
  assert.deepEqual(movedInAscii(text, '  | yes', marks), []);
  assert.deepEqual(movedInAscii(text, '  ||>es', marks), ['yes']);
  assert.equal(comparePlaces('flowchart', grid('', ''), { text, ascii: '', marks: { ...marks, links: [] } }), null);
});

test('a label\'s last row without letters is the label\'s own, not another one touching it', () => {
  const marks = { shapes: [], labels: [[4, 1, 'This is'], [4, 2, '+-!']], links: [{ from: 0, to: 1, label: 'This is +-!', points: [2, 0, 2, 3] }] };
  assert.deepEqual(diagrammaFaults('state', '  │\n  │ This is\n  │ +-!\n  │', marks), { read: 1, faults: [] });
  marks.labels[1][2] = '**';
  assert.deepEqual(diagrammaFaults('state', '  │\n  │ This is\n  │ **\n  │', marks).faults, ['This is +-!: touching']);
});

test('an architecture edge\'s number stands on a line', () => {
  assert.deepEqual(numberFaults('┌─┐     ┌─┐\n│a├──1──┤b│\n└─┘     └─┘\n\n[1] reads'), { read: 1, faults: [] });
  assert.deepEqual(numberFaults('│a├─────┤b│\n     1\n\n[1] reads').faults, ['1: not on a line']);
  assert.deepEqual(numberFaults('│a├─────┤b│'), { read: 0, faults: [] });
});
