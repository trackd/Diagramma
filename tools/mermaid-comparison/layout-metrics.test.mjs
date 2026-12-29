import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { compareLabels, compareParts } from './layout-metrics.mjs';

test('compares only unique shared labels and reports missing and repeated labels', () => {
  const reference = [{ text: 'A', bounds: [0.2, 0.3, 0.1, 0.1] }, { text: 'B', bounds: [0, 0, 1, 1] },
    { text: 'B', bounds: [0, 0, 1, 1] }, { text: 'missing', bounds: [0, 0, 1, 1] }];
  const actual = [{ text: 'A', bounds: [0.3, 0.3, 0.1, 0.1] }, { text: 'B', bounds: [0, 0, 1, 1] },
    { text: 'extra', bounds: [0, 0, 1, 1] }];
  const result = compareLabels(reference, actual);
  assert.equal(result.matches.length, 1);
  assert.ok(Math.abs(result.score - 0.975) < 1e-10);
  assert.deepEqual(result.unmatched.map(item => item.text), ['missing', 'extra']);
  assert.equal(result.ambiguous[0].text, 'B');
  assert.equal(compareLabels([], []).score, null);
});

test('matches identified parts in normalized viewBox coordinates', () => {
  const reference = [{ text: 'Node:A', bounds: [0.2, 0.3, 0.1, 0.2] }];
  const actual = [{ Kind: 'Node', Id: 'A', Bounds: [30, 80, 10, 40] },
    { Kind: 'Node', Id: '', Bounds: [0, 0, 1, 1] }, { Kind: 'Edge', Id: 'edge', Bounds: [0, 0, 1, 1] }];
  const result = compareParts(reference, actual, [10, 20, 100, 200]);
  assert.equal(result.score, 1);
  assert.equal(result.matches.length, 1);
  assert.equal(result.unmatched.length, 0);
});
