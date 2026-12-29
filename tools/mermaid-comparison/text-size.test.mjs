import assert from 'node:assert/strict';
import test from 'node:test';
import { extent, large, withoutKey } from './text-size.mjs';

test('a drawing is measured without the blank margin round it', () => {
  assert.deepEqual(extent('\n   ┌──┐  \n   │世│\n  ◀└──┘\n\n'), { columns: 5, rows: 3 });
  assert.deepEqual(extent('  \n'), { columns: 0, rows: 0 });
});

test('the key below a class diagram is no part of its drawing', () => {
  assert.equal(withoutKey('┌─┐\n└─┘\n\n─▷ inheritance\n× (3,4) A to B'), '┌─┐\n└─┘');
  assert.equal(withoutKey('┌─┐\n└─┘\n\n┌─┐'), '┌─┐\n└─┘\n\n┌─┐');
});

test('the large graphs are the same every time', () => assert.deepEqual(large(), large()));
