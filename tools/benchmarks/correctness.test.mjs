// The rules of correctness.mjs on drawings made to break them. Needs the browser of js/ (or BENCH_CHROME).
//   node --test tools/benchmarks/correctness.test.mjs
import {test, before, after} from 'node:test';
import assert from 'node:assert/strict';
import {compareDrawing, openReader} from './correctness.mjs';
import {closeBrowser} from './js/engines.mjs';

let reader;
before(async () => { reader = await openReader(); });
after(async () => { await reader.close(); await closeBrowser(); });

const svg = (body, size = 'width="400" height="200" viewBox="0 0 400 200"') => `<svg xmlns="http://www.w3.org/2000/svg" ${size} font-family="Arial" font-size="16">${body}</svg>`;
const text = (x, y, words, more = '') => `<text x="${x}" y="${y}" ${more}>${words}</text>`;
const against = async (mine, theirs, source = '') => compareDrawing(await reader.read(svg(mine)), await reader.read(svg(theirs)), source);

test('a label wrapped, split over elements or broken inside a word is whole', async () => {
  const mermaid = text(20, 40, 'Check the order');
  for (const other of [mermaid, text(20, 40, 'Check the') + text(20, 60, 'order'), text(20, 40, 'Check') + text(66, 40, 'the') + text(94, 40, 'order'),
    `<text x="20" y="40"><tspan x="20">Check the or</tspan><tspan x="20" dy="18">der</tspan></text>`,
    '<foreignObject x="20" y="20" width="80" height="60"><div xmlns="http://www.w3.org/1999/xhtml">Check the order</div></foreignObject>']) {
    const r = await against(mermaid, other);
    assert.deepEqual([r.labels, r.whole, r.words, r.found, r.added.length], [1, 1, 3, 3, 0], other);
  }
});

test('words out of order or apart count as words, not as a whole label', async () => {
  const r = await against(text(20, 40, 'Check the order'), text(20, 40, 'order') + text(200, 40, 'the') + text(20, 150, 'Check'));
  assert.deepEqual([r.whole, r.found, r.added.length], [0, 3, 0]);
});

test('a missing label, and one drawn once where Mermaid draws it twice', async () => {
  const r = await against(text(20, 40, 'yes') + text(20, 100, 'yes') + text(20, 160, 'Stop'), text(20, 40, 'yes'));
  assert.deepEqual([r.labels, r.whole, r.words, r.found], [3, 1, 3, 1]);
});

test('added words and raw syntax', async () => {
  const r = await against(text(20, 40, 'A &amp; B'), text(20, 40, 'A &amp;amp; B') + text(20, 100, '**bold** extra'));
  assert.deepEqual([...r.added].sort(), ['amp', 'bold', 'extra']);
  assert.equal(r.raw.length, 2);
});

test('numbers that are not in the source are left out on both sides', async () => {
  const r = await against(text(20, 40, 'Sales') + text(20, 100, '20') + text(20, 140, '35%'), text(20, 40, 'Sales') + text(20, 100, '25'), 'Sales 35');
  assert.deepEqual([r.labels, r.whole, r.words, r.added.length], [1, 1, 1, 0]);
});

test('labels outside the canvas and over each other', async () => {
  const fine = text(20, 40, 'Alpha') + text(20, 60, 'Beta');
  assert.deepEqual([(await against(fine, fine)).outside.length, (await against(fine, fine)).overlap], [0, 0]);
  assert.deepEqual((await against(fine, text(385, 40, 'Alpha') + text(20, 60, 'Beta'))).outside, ['Alpha']);
  assert.equal((await against(fine, text(20, 40, 'Alpha') + text(30, 44, 'Beta'))).overlap, 2);
  assert.equal((await against(fine, text(20, 40, 'Alpha', 'stroke="white" stroke-width="4"') + fine)).overlap, 0, 'a halo is not an overlap');
});

test('turned text keeps its own box', async () => {
  const turned = text(0, 0, 'Turnover', 'transform="translate(100 150) rotate(-45)"');
  const r = await against(turned, turned + text(100, 60, 'near'));
  assert.deepEqual([r.whole, r.overlap], [1, 0]);
  assert.equal((await against(turned, turned + text(105, 135, 'on'))).overlap, 2);
});

test('hidden text, titles and markers are not read', async () => {
  const r = await against(text(20, 40, 'A1'), `<title>T</title><g opacity="0">${text(20, 80, 'ghost')}</g>${text(20, 40, 'A1')}${text(20, 90, 'none', 'display="none"')}${text(20, 120, 'clear', 'fill="transparent"')}`);
  assert.deepEqual([r.whole, r.added.length], [1, 0]);
});
