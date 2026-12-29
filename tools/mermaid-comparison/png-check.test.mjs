import { test } from 'node:test';
import assert from 'node:assert/strict';
import { classify, compareImages, isSame, limits, maskOf, sample, still, summarise, typeOfFixture, worse } from './png-check.mjs';

const white = [255, 255, 255];

/** A white RGBA image with rectangles [x, y, w, h, [r, g, b]] painted in order. */
function image(width, height, ...rectangles) {
  const data = new Uint8ClampedArray(width * height * 4).fill(255);
  for (const [x, y, w, h, color] of rectangles)
    for (let row = y; row < y + h; row++)
      for (let column = x; column < x + w; column++) data.set(color, (row * width + column) * 4);
  return data;
}

const compare = (a, b, width, height, boxes = []) => {
  const { flagged, ...scores } = compareImages(a, b, width, height, white, maskOf(width, height, boxes, 2), boxes, limits);
  return { size: true, ...scores };
};

test('an animated edge is compared still, with its dashes', () => {
  assert.equal(still('<path stroke-dasharray="9 5"><animate attributeName="stroke-dashoffset" from="900" to="0"/></path>'), '<path stroke-dasharray="9 5"></path>');
});

test('identical images score nothing and are the same', () => {
  const picture = image(64, 64, [8, 8, 40, 40, [30, 30, 60]]);
  const scores = compare(picture, picture.slice(), 64, 64);
  assert.deepEqual({ ...scores, drawn: undefined }, { size: true, pixels: 0, mean: 0, geometry: 0, fills: 0, blocks: 0, text: 0, drawn: undefined });
  assert.ok(isSame(scores));
});

test('an edge one pixel off is anti-aliasing; a missing line is geometry', () => {
  const line = image(64, 64, [0, 20, 64, 2, [0, 0, 0]]), shifted = image(64, 64, [0, 21, 64, 2, [0, 0, 0]]);
  const soft = compare(line, shifted, 64, 64);
  assert.ok(soft.pixels > 0);
  assert.equal(soft.geometry, 0);
  const missing = compare(line, image(64, 64), 64, 64);
  assert.ok(missing.geometry > limits.geometry, `geometry ${missing.geometry}`);
  assert.ok(!isSame(missing));
});

test('a soft grey edge between two colours the other image has is not geometry', () => {
  const hard = image(64, 64, [0, 0, 32, 64, [0, 0, 0]]);
  const soft = image(64, 64, [0, 0, 31, 64, [0, 0, 0]], [31, 0, 1, 64, [128, 128, 128]]);
  assert.equal(compare(hard, soft, 64, 64).geometry, 0);
});

test('a pale fill a shade off is caught by fills, though no pixel differs by the threshold', () => {
  const pale = image(64, 64, [0, 0, 64, 32, [236, 236, 255]]), paler = image(64, 64, [0, 0, 64, 32, [246, 246, 255]]);
  const scores = compare(pale, paler, 64, 64);
  assert.equal(scores.pixels, 0);
  assert.equal(scores.geometry, 0);
  assert.equal(scores.fills, 0.5);
  assert.ok(!isSame(scores));
  assert.equal(compare(pale, image(64, 64), 64, 64).fills, 0.5);
});

test('different glyphs inside a text box are not geometry; an empty box is missing text', () => {
  const box = [[16, 16, 32, 12]];
  const ours = image(64, 64, [18, 18, 4, 8, [0, 0, 0]], [26, 18, 4, 8, [0, 0, 0]]);
  const theirs = image(64, 64, [20, 18, 4, 8, [0, 0, 0]], [30, 18, 4, 8, [0, 0, 0]]);
  const glyphs = compare(ours, theirs, 64, 64, box);
  assert.equal(glyphs.geometry, 0);
  assert.equal(glyphs.text, 0);
  const empty = compare(ours, image(64, 64), 64, 64, box);
  assert.equal(empty.geometry, 0);
  assert.equal(empty.text, 1);
  assert.ok(!isSame(empty));
});

test('text drawn somewhere else shows in the block means', () => {
  const ours = image(64, 64, [0, 0, 64, 16, [0, 0, 0]]), theirs = image(64, 64, [0, 48, 64, 16, [0, 0, 0]]);
  assert.equal(compare(ours, theirs, 64, 64, [[0, 0, 64, 64]]).blocks, 1);
});

test('the mask grows a box by the pad, and sideways by a share of its width', () => {
  const mask = maskOf(100, 10, [[20, 4, 50, 2]], 1, 0.1);
  assert.deepEqual([mask[4 * 100 + 13], mask[4 * 100 + 14], mask[4 * 100 + 75], mask[4 * 100 + 76]], [0, 1, 1, 0]);
  assert.deepEqual([mask[2 * 100 + 40], mask[3 * 100 + 40], mask[6 * 100 + 40], mask[7 * 100 + 40]], [0, 1, 1, 0]);
});

test('a size mismatch is never the same', () => {
  assert.ok(!isSame({ size: false, geometry: 0, fills: 0, blocks: 0, text: 0 }));
});

test('classification: same, known by the baseline, else different; worse only past the slack', () => {
  const bad = { id: 'a', size: true, geometry: 0.3, fills: 0, blocks: 0, text: 0 };
  assert.equal(classify({ ...bad, geometry: 0 }, new Map()), 'same');
  assert.equal(classify(bad, new Map()), 'different');
  assert.equal(classify(bad, new Map([['a', bad]])), 'known');
  assert.ok(!worse(bad, bad));
  assert.ok(!worse({ ...bad, geometry: 0.304 }, bad));
  assert.ok(worse({ ...bad, geometry: 0.31 }, bad));
  assert.ok(worse({ ...bad, text: 1 }, bad));
  assert.ok(worse({ ...bad, size: false }, bad));
  assert.ok(worse({ ...bad, fills: 0.01 }, bad));
});

test('the summary counts states per type, sorted', () => {
  assert.deepEqual(summarise([{ module: 'pie', state: 'same' }, { module: 'c4', state: 'known' }, { module: 'pie', state: 'different' }]),
    { c4: { cases: 1, same: 0, known: 1, different: 0 }, pie: { cases: 2, same: 1, known: 0, different: 1 } });
  assert.deepEqual(Object.keys(summarise([{ module: 'pie', state: 'same' }, { module: 'c4', state: 'same' }])), ['c4', 'pie']);
});

test('sampling is evenly spaced and keeps short lists whole', () => {
  assert.deepEqual(sample([0, 1, 2, 3, 4, 5, 6, 7, 8, 9], 3), [0, 3, 6]);
  assert.deepEqual(sample([1, 2], 5), [1, 2]);
  assert.deepEqual(sample([1, 2], 0), [1, 2]);
});

test('a fixture is typed by its file-name prefix, under the corpus name', () => {
  assert.equal(typeOfFixture('entity-relationship.mmd'), 'er');
  assert.equal(typeOfFixture('git-branches.mmd'), 'gitgraph');
  assert.equal(typeOfFixture('flowchart.mmd'), 'flowchart');
});
