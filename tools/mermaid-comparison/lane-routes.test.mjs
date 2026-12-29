import { test } from 'node:test';
import assert from 'node:assert/strict';
import { bends, corners, crossingPoints, inLanes, measure, overBoxes, overNodes, sharedRuns, sharedTracks, toBoxes } from './lane-routes.mjs';

test('a drawing is in lanes by its type or by the layout it names', () => {
  assert.ok(inLanes('---\nconfig:\n  layout: swimlane\n---\nflowchart TD\nA --> B'));
  assert.ok(inLanes('%%{init: {"layout": "swimlane"}}%%\nflowchart TD\nA --> B'));
  assert.ok(inLanes('  swimlane-beta LR\nA --> B'));
  assert.ok(!inLanes('flowchart TD\nA[swimlane] --> B'));
});

test('a corner is one bend, sharp or rounded, and a jog two', () => {
  assert.equal(bends([[0, 0, 100, 0]]), 0);
  assert.equal(bends([[0, 0, 50, 0, 50, 50]]), 1);
  const corner = Array.from({ length: 9 }, (_, i) => [50 + 6 * Math.sin(i * Math.PI / 16), 6 - 6 * Math.cos(i * Math.PI / 16)]).flat();
  assert.equal(bends([[0, 0, ...corner, 56, 60]]), 1);
  assert.equal(bends([[0, 0, 50, 0, 50, 8, 100, 8]]), 2);
  // The long line after a corner is one run, however far it goes.
  assert.equal(bends([[0, 0, ...corner, 56, 2000]]), 1);
});

test('a line hop and the gap of a label are no bends', () => {
  const hop = Array.from({ length: 9 }, (_, i) => [50 - 5 * Math.cos(i * Math.PI / 8), -5 * Math.sin(i * Math.PI / 8)]).flat();
  assert.equal(bends([[0, 0, ...hop, 100, 0]]), 0);
  assert.equal(bends([[0, 0, 40, 0], [60, 0, 100, 0]]), 0);
  assert.equal(bends([[0, 0, 40, 0], [60, 0, 100, 0, 100, 40]]), 1);
});

test('an edge without a line is counted and reported unread', () => {
  const counts = measure({ edges: [[[0, 0, 100, 0]], [[50, -50, 50, 50]], []], titles: [[20, -5, 40, 5], [70, 10, 90, 20]] });
  assert.deepEqual(counts, { edges: 3, unread: 1, crossings: 1, bends: 0, overTitles: 1, overNodes: 0, sharedTracks: 0, cramped: 0 });
});

test('a line through a node counts, its end inside the box of a diamond does not', () => {
  const box = [[40, -20, 80, 20]];
  assert.equal(overNodes([[[0, 0, 100, 0]]], box), 1);
  assert.equal(overNodes([[[0, 0, 40, 0]], [[0, 0, 50, 0]], [[50, 10, 50, 60]], [[0, 20, 100, 20]]], box), 0);
  // Out on the far side of its own node.
  assert.equal(overNodes([[[42, 0, 100, 0]]], box), 1);
});

test('two lines on one track are a pair, unless both start or both end there', () => {
  const across = [[0, 0, 0, 20, 100, 20, 100, 40]];
  assert.equal(sharedTracks([across, [[30, 40, 30, 20, 130, 20, 130, 0]]]), 1);
  assert.equal(sharedTracks([across, [[30, 40, 30, 25, 130, 25, 130, 0]]]), 0);
  assert.equal(sharedTracks([across, [[50, 0, 50, 40]]]), 0);
  assert.equal(sharedTracks([across, [[0, 0, 0, 20, 60, 20, 60, 40]]]), 0);
  // One arrives where the other leaves.
  assert.equal(sharedTracks([across, [[60, 40, 60, 20, 0, 20, 0, 0]]]), 1);
  assert.equal(sharedTracks([across, [[160, 40, 160, 20, 60, 20, 60, 0]], [[0, 80, 100, 80]]]), 1);
});

test('a line along the edge of a title is not over it', () => {
  assert.equal(overBoxes([[[0, 0, 100, 0]]], [[20, 0, 40, 10]]), 0);
  assert.equal(overBoxes([[[0, 5, 100, 5]]], [[20, 0, 40, 10]]), 1);
});

test('lines cross by the sides they come from and leave to', () => {
  const count = (...edges) => crossingPoints(edges).length;
  assert.equal(count([[0, 50, 100, 50]], [[50, 0, 50, 100]]), 1);
  // Along a stretch of 5 px, leaving it swapped, whichever way each runs.
  const over = [[20, 0, 20, 70, 80, 70, 80, 100]];
  assert.equal(count(over, [[80, 0, 80, 75, 20, 75, 20, 100]]), 1);
  assert.equal(count(over, [[20, 100, 20, 75, 80, 75, 80, 0]]), 1);
  // Side by side on a track, and touching at a corner.
  assert.equal(count(over, [[40, 100, 40, 70, 60, 70, 60, 100]]), 0);
  assert.equal(count([[0, 50, 100, 50]], [[0, 0, 0, 20, 50, 50, 100, 20]]), 0);
  // A trunk that forks, and a line that ends on another.
  assert.equal(count([[50, 0, 50, 50, 0, 50, 0, 100]], [[50, 0, 50, 50, 100, 50, 100, 100]]), 0);
  assert.equal(count([[0, 50, 100, 50]], [[50, 0, 50, 51]]), 0);
  // Three px before an arrowhead, whichever is read first; and two lines into one arrowhead from two sides.
  assert.equal(count([[50, 0, 50, 100]], [[0, 50, 53, 50]]), 1);
  assert.equal(count([[0, 50, 53, 50]], [[50, 0, 50, 100]]), 1);
  assert.equal(count([[0, 50, 53, 50]], [[50, 0, 50, 53]]), 0);
  // Under the gap of a label.
  assert.equal(count([[0, 50, 40, 50], [60, 50, 100, 50]], [[50, 0, 50, 100]]), 1);
  // Back again: two crossings.
  assert.equal(count([[0, 50, 200, 50]], [[50, 0, 50, 100, 150, 100, 150, 0]]), 2);
});

test('a line crossed under its arrowhead is crossed', () => {
  const line = [[0, 50, 80, 50]], across = [[85, 0, 85, 100]], boxes = [[90, 30, 190, 70]];
  assert.equal(crossingPoints([line, across]).length, 0);
  assert.equal(crossingPoints(toBoxes([line, across], boxes)).length, 1);
  assert.equal(crossingPoints(toBoxes([[line[0].toReversed().map((_, i) => [80, 50, 0, 50][i])], across], boxes)).length, 1);
  // Too far from any box to be an arrowhead's.
  assert.deepEqual(toBoxes([line], [[120, 30, 190, 70]]), [line]);
});

test('a line read point by point is its corners again', () => {
  const read = Array.from({ length: 101 }, (_, i) => i <= 50 ? [i, 0] : [50, i - 50]).flat();
  assert.deepEqual(corners(read), [0, 0, 50, 0, 50, 50]);
});

test('a shared stretch says whether it is a trunk', () => {
  const across = [[0, 0, 0, 20, 100, 20, 100, 40]];
  assert.deepEqual(sharedRuns([across, [[0, 0, 0, 20, 60, 20, 60, 40]]]).map(({ start, end }) => [start, end]), [[true, false]]);
  assert.deepEqual(sharedRuns([across, [[30, 40, 30, 20, 130, 20, 130, 0]]]).map(({ start, end }) => [start, end]), [[false, false]]);
});
