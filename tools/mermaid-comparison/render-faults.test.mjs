import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import test from 'node:test';
import { clipSegment, contrast, faults, overlap } from './render-rules.mjs';
import { baselinePath, corpusCases, flatten, news, openCheckers, run } from './render-faults.mjs';

const text = (over = {}) => ({ kind: 'text', text: 'label', owner: 1, x: 20, y: 30, ux: 1, uy: 0, length: 40, up: 10, down: 3, size: 14, fill: [0, 0, 0], alpha: 1, ...over });
const shape = (points, over = {}) => ({ kind: 'shape', lines: [{ points, closed: true }], evenodd: false, fillAlpha: 0, strokeAlpha: 0, strokeWidth: 1, ...over });
const line = points => ({ kind: 'shape', lines: [{ points, closed: false }], fillAlpha: 0, stroke: [0, 0, 0], strokeAlpha: 1, strokeWidth: 1 });
const kinds = (...items) => faults({ width: 100, height: 60, page: [255, 255, 255], items }).map(fault => fault.kind);
const white = { fill: [255, 255, 255], fillAlpha: 1 };

test('a readable label has no fault', () => assert.deepEqual(kinds(text()), []));

test('text outside the canvas or its clip', () => {
  assert.deepEqual(kinds(text({ x: 70 })), ['outside']);
  assert.deepEqual(kinds(text({ clip: [0, 0, 50, 60] })), ['cut']);
});

test('text past the canvas by the width of a glyph of the machine alone', () => {
  assert.deepEqual(kinds(text({ x: 62, loose: 3 })), []);
  assert.deepEqual(kinds(text({ x: 62 })), ['outside']);
  assert.deepEqual(kinds(text({ x: 66, loose: 3 })), ['outside']);
  // Below the canvas the width is no excuse.
  assert.deepEqual(kinds(text({ y: 65, loose: 3 })), ['outside']);
  // The box an earlier text had measured for the overlap check is not the narrower one's.
  assert.deepEqual(kinds(text({ y: 15, owner: 2 }), text({ x: 62, loose: 3 })), []);
});

test('text over text, but not over its own halo or its own runs', () => {
  assert.deepEqual(kinds(text(), text({ text: 'other', owner: 2, x: 30 })), ['over-text']);
  assert.deepEqual(kinds(text(), text({ owner: 2 })), []);
  assert.deepEqual(kinds(text(), text({ text: 'bold', x: 50 })), []);
});

test('text over a line, but not over one hidden by its background or its underline', () => {
  assert.deepEqual(kinds(line([0, 25, 100, 25]), text()), ['over-line']);
  assert.deepEqual(kinds(line([0, 25, 100, 25]), shape([15, 15, 65, 15, 65, 40, 15, 40], white), text()), []);
  assert.deepEqual(kinds(text(), line([20, 32, 60, 32])), []);
});

test('text wider than its box, covered, small or faint', () => {
  assert.deepEqual(kinds(shape([25, 10, 55, 10, 55, 40, 25, 40], { fill: [240, 240, 240], fillAlpha: 1 }), text()), ['wide']);
  // A see-through band with a curved outline and no border is no box.
  const band = [...Array(33).keys()].map(i => [25 + i, 10]).concat([...Array(33).keys()].map(i => [57 - i, 40])).flat();
  assert.deepEqual(kinds(shape(band, { fill: [240, 240, 240], fillAlpha: 0.4 }), text()), []);
  assert.deepEqual(kinds(shape(band, { fill: [240, 240, 240], fillAlpha: 1 }), text()), ['wide']);
  // A disc over a narrower bar is the box, not the bar it covers.
  assert.deepEqual(kinds(shape([35, 0, 45, 0, 45, 59, 35, 59], { ...white, strokeAlpha: 0 }), shape([10, 10, 70, 10, 70, 50, 10, 50], white), text()), []);
  assert.deepEqual(kinds(text(), shape([0, 0, 99, 0, 99, 59, 0, 59], white)), ['covered']);
  assert.deepEqual(kinds(text({ size: 7 })), ['small']);
  assert.deepEqual(kinds(text({ fill: [200, 200, 200] })), ['contrast']);
  assert.deepEqual(faults({ width: 100, height: 60, page: [255, 255, 255], items: [{ ...line([0, 50, 100, 50]), stroke: [238, 238, 188] }] }).map(fault => fault.colours), [['#eeeebc', '#ffffff']]);
});

test('geometry', () => {
  assert.equal(Math.round(contrast([0, 0, 0], [255, 255, 255])), 21);
  assert.deepEqual(clipSegment(0, 5, 10, 5, 2, 0, 4, 10), [0.2, 0.4]);
  // Two labels that cross at a right angle.
  assert.ok(overlap(text(), text({ x: 40, y: 50, ux: 0, uy: -1 })) > 1);
  const circle = flatten('M10,0A10,10 0 1 1 -10,0A10,10 0 1 1 10,0Z');
  assert.ok(circle[0].closed && circle[0].points.every((_, i, points) => i % 2 || Math.abs(Math.hypot(points[i], points[i + 1]) - 10) < 0.01));
});

test('a half transparent gradient counts by what is seen of it', async () => {
  const svg = opacity => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 60" width="100" height="60"><defs><linearGradient id="g"><stop offset="0" stop-color="#335577" stop-opacity="${opacity}"/><stop offset="1" stop-color="#335577" stop-opacity="${opacity}"/></linearGradient></defs><rect x="5" y="5" width="90" height="50" fill="url(#g)"/><text x="20" y="35" font-size="14" fill="#1f2240">label</text></svg>`;
  const checkers = await openCheckers(1);
  try {
    const found = await checkers.check([0.5, 1].map(opacity => ({ svg: svg(opacity), theme: 'light' })));
    assert.deepEqual(found.map(entry => entry.found.filter(fault => fault.kind === 'contrast').length), [0, 1]);
  } finally { await checkers.close(); }
});

test('only an emoji, box character or symbol may be wider than the tables say', async () => {
  // Each glyph is given 9 px more than its font has, as another system's font may.
  const svg = (label, room) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 60" width="100" height="60"><text x="${100 - room}" y="30" font-size="16" font-family="Arimo, Arial, sans-serif" letter-spacing="9">${label}</text></svg>`;
  const checkers = await openCheckers(1);
  try {
    // An emoji is 16 px in the tables, a box character 7.8.
    const found = await checkers.check([['\u{1f4dd}', 16], ['\u2503', 7.8], ['\u2699\ufe0f', 16], ['m', 13.3], ['\u6f22', 16], ['\u{1f4dd}', 13], ['\u2503', 5]].map(([label, room]) => ({ svg: svg(label, room), theme: 'light' })));
    assert.deepEqual(found.map(entry => entry.found.filter(fault => fault.kind === 'outside').length), [0, 0, 0, 1, 1, 1, 1]);
  } finally { await checkers.close(); }
});

test('a centred emoji may be wider than its box where the machine draws it wider', async () => {
  const svg = (label, room) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 60" width="100" height="60"><rect x="${50 - room / 2}" y="15" width="${room}" height="24" fill="#eee"/><text x="50" y="32" text-anchor="middle" font-size="16" font-family="Arimo, Arial, sans-serif" letter-spacing="9">${label}</text></svg>`;
  const checkers = await openCheckers(1);
  try {
    const found = await checkers.check([['\u{1f4dd}', 16], ['m', 13.3], ['\u{1f4dd}', 8]].map(([label, room]) => ({ svg: svg(label, room), theme: 'light' })));
    assert.deepEqual(found.map(entry => entry.found.filter(fault => fault.kind === 'wide').length), [0, 1, 1]);
  } finally { await checkers.close(); }
});

// The whole corpus: 5,700 sources at four widths, light and dark, in about 10 s. 13.0.0 is not drawn: the baseline says what it shares.
test('no drawing has a fault the baseline does not hold', async () => {
  const { drawn, results } = await run(await corpusCases(), { compare: false }), baseline = JSON.parse(await readFile(baselinePath, 'utf8'));
  assert.ok(drawn > 5700, `${drawn} drawn`);
  assert.deepEqual(news(results, baseline), []);
  for (const [key, reason] of Object.entries(baseline.reasons)) assert.ok(reason, `${key} has no reason`);
});
