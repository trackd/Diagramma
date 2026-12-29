import { test } from 'node:test';
import assert from 'node:assert/strict';
import { closed, measure, noteLinks, quarterTurns, sameDrawing } from './layered-routes.mjs';

const counts = drawing => { const { found, ...rest } = measure(drawing); return rest; };

test('a line through another box is told from one behind its own', () => {
  const nodes = [[0, 0, 40, 20], [100, 0, 140, 20], [200, 0, 240, 20]];
  const none = counts({ nodes, edges: [[[40, 10, 100, 10]]] });
  assert.deepEqual([none.through, none.behind], [0, 0]);
  const through = counts({ nodes, edges: [[[40, 10, 200, 10]]] });
  assert.deepEqual([through.through, through.behind], [1, 0]);
  // Out at the left of its own box, back behind it.
  const behind = counts({ nodes, edges: [[[0, 10, -20, 10, -20, 15, 100, 15]]] });
  assert.deepEqual([behind.through, behind.behind], [0, 1]);
});

test('a trunk is told from a track two edges have in common by chance', () => {
  const fork = [[[0, 0, 0, 20, 100, 20, 100, 40]], [[0, 0, 0, 20, 60, 20, 60, 40]]];
  const trunk = counts({ edges: fork, ends: [['A', 'B'], ['A', 'C']] });
  assert.deepEqual([trunk.tracks, trunk.trunks, trunk.twins], [0, 1, 0]);
  // From one point, but one of them starts at the frame there and the other at its member.
  const apart = counts({ edges: fork, ends: [['Frame', 'B'], ['A', 'C']] });
  assert.deepEqual([apart.tracks, apart.trunks], [1, 0]);
  const twins = counts({ edges: [fork[0], fork[0]] });
  assert.deepEqual([twins.trunks, twins.twins], [1, 1]);
  const along = counts({ edges: [fork[0], [[30, 40, 30, 20, 130, 20, 130, 0]]] });
  assert.deepEqual([along.tracks, along.trunks], [1, 0]);
});

test('an edge parted by its label is one line, and one without a line is unread', () => {
  assert.deepEqual(closed([[0, 0, 40, 0], [60, 0, 100, 0]]), [[0, 0, 100, 0]]);
  assert.equal(counts({ edges: [[]] }).unread, 1);
});

test("a note's link is the dashed line that ends at its box", () => {
  const notes = [[100, 0, 140, 20]];
  assert.equal(noteLinks([[40, 10, 100, 10], [0, 50, 200, 50], [120, 10, 300, 10]], notes).length, 1);
});

test('lines side by side less than 8 px apart are cramped, on one track or at a trunk they are not', () => {
  const beside = (gap, length = 100) => counts({ edges: [[[0, 0, length, 0]], [[0, gap, length, gap]]] }).cramped;
  assert.deepEqual([beside(4), beside(7), beside(8), beside(10), beside(4, 9), beside(4, 12)], [1, 1, 0, 0, 0, 1]);
  const track = counts({ edges: [[[0, 0, 100, 0]], [[50, 0, 150, 0]]] });
  assert.deepEqual([track.tracks, track.cramped], [1, 0]);
  // Two that slowly part from the one point they start at.
  assert.equal(counts({ edges: [[[0, 0, 100, 0]], [[0, 0, 100, 10]]] }).cramped, 0);
});

test('a corner right before an end, and two in a row, count as turns', () => {
  assert.equal(quarterTurns([[0, 0, 40, 0, 40, 30]]), 1);
  assert.equal(quarterTurns([[0, 0, 40, 0, 40, 2]]), 1);
  // Across a jog lower than its corners, and past a label that parts the line.
  assert.equal(quarterTurns([[0, 0, 40, 0, 40, 2, 80, 2]]), 2);
  assert.equal(quarterTurns([[0, 0, 40, 0], [60, 0, 90, 0, 90, 40]]), 1);
});

test('drawings are the same wherever they stand, and with a line cut at its head', () => {
  const nodes = [[0, 0, 40, 20], [100, 60, 140, 80]], edges = [[[20, 20, 20, 40, 120, 40, 120, 60]]];
  const moved = { nodes: nodes.map(node => node.map(value => value + 7)), edges: [[[27, 27, 27, 47, 127, 47, 127, 61]]] };
  assert.equal(sameDrawing({ nodes, edges }, moved), true);
  assert.equal(sameDrawing({ nodes, edges }, { ...moved, edges: [[[27, 27, 27, 52, 127, 52, 127, 61]]] }), false);
  assert.equal(sameDrawing({ nodes: [nodes[0], [103, 60, 143, 80]], edges }, moved), false);
});
