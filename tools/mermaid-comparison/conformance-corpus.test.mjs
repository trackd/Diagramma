import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { acceptanceStatus, annotate, blame, errorPositions, position } from './conformance-corpus.mjs';

test('a rejection is charged to the token at, or else just before, the first error', () => {
  const tokens = [{ name: 'Pie', start: 0, end: 3 }, { name: 'ShowData', start: 4, end: 12 }, { name: 'String', start: 13, end: 16 }];
  assert.equal(blame(tokens, 5), 'ShowData');
  assert.equal(blame(tokens, 12), 'ShowData');
  assert.equal(blame(tokens, 40), 'String');
  assert.equal(blame(tokens, undefined), undefined);
  assert.equal(blame([], 3), undefined);
});

test('acceptance never upgrades to implemented or demotes a reviewed row', () => {
  assert.equal(acceptanceStatus('unverified', 4, 0), 'partial');
  assert.equal(acceptanceStatus('missing', 4, 1), 'partial');
  assert.equal(acceptanceStatus('unverified', 4, 4), 'missing');
  assert.equal(acceptanceStatus('implemented', 4, 4), 'implemented');
  assert.equal(acceptanceStatus('exception', 4, 4), 'exception');
  assert.equal(acceptanceStatus('unverified', 0, 0), 'unverified');
});

test('annotation starts from the reviewed statuses each time', () => {
  const row = (id, parser) => ({ id, module: 'pie', category: 'syntax', parser, model: 'unverified', pixels: 'unverified', svg: 'unverified', raster: 'unverified', probes: {} });
  const matrix = { reference: { primary: '13.0.0' }, features: [row('pie/syntax/T.ShowData', 'unverified'), row('pie/syntax/T.Title', 'implemented')] };
  const corpus = { cases: [
    { id: 'a', module: 'pie', accepted: true, source: 'pie showData', tokens: [{ name: 'ShowData', start: 4, end: 12 }, { name: 'Title', start: 13, end: 18 }] },
    { id: 'b', module: 'pie', accepted: true, source: 'pie showData title x', tokens: [{ name: 'ShowData', start: 4, end: 12 }, { name: 'Title', start: 13, end: 18 }] },
  ] };
  const rejectAll = new Map([['a', { kind: 'rejects-valid', blamed: 'ShowData' }], ['b', { kind: 'rejects-valid', blamed: 'ShowData' }]]);
  annotate(matrix, corpus, rejectAll);
  const [showData, title] = matrix.features;
  assert.equal(showData.parser, 'missing');
  assert.equal(showData.pixels, 'missing');
  assert.equal(title.parser, 'implemented');
  assert.equal(title.acceptance.rejected, 0);
  annotate(matrix, corpus, new Map([['b', { kind: 'rejects-valid', blamed: 'Title' }]]));
  assert.equal(showData.parser, 'partial');
  assert.equal(showData.pixels, 'unverified');
  assert.equal(title.parser, 'implemented');
  assert.match(title.acceptance.review, /Reviewed as implemented/);
  assert.equal(showData.check, 'projection');
});

test('positions count lines as Mermaid does: LF, CRLF and a lone CR each end one', () => {
  assert.deepEqual(position('pie\n  "a": x', 11), [2, 8]);
  assert.deepEqual(position('a\r\nb\rc', 6), [3, 2]);
  assert.deepEqual(position('a\r', 2), [2, 1]);
  assert.deepEqual(position('ab', 9), [1, 10]);
});

test('error positions count line and column agreement per type and name the misses', () => {
  const cases = [
    { id: 'a', module: 'pie', source: 'pie\nx', errorAt: ['UNEXPECTED', 2, 1] },
    { id: 'b', module: 'pie', source: 'pie\nxy', errorAt: ['UNEXPECTED', 2, 1] },
    { id: 'c', module: 'pie', source: 'pie\nx', errorAt: ['UNEXPECTED', 1, 1] },
    { id: 'd', module: 'pie', source: 'pie', accepted: true },
    { id: 'e', module: 'er', source: 'er', errorAt: ['UNEXPECTED', 1, 1] },
  ];
  const results = new Map([['a', { firstError: 4 }], ['b', { firstError: 5 }], ['c', { firstError: 4 }], ['e', {}]]);
  assert.deepEqual(errorPositions(cases, results), { pie: { cases: 3, line: 2, column: 1, lines: ['c'], columns: ['b'] } });
});
