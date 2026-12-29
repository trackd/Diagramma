import { test } from 'node:test';
import assert from 'node:assert/strict';
import { characters, compareText, timeline, withoutIsolates } from './text-meaning.mjs';

test('characters counts letters and digits, not glyphs', () => {
  assert.deepEqual([...characters('┌─┐\n│A1│ ► a\n')], [['A', 1], ['1', 1], ['a', 1]]);
});

test('a label drawn by one side only is missing or extra text', () => {
  assert.deepEqual(compareText('pie', '│ cats 3 │', '│ cats │'), { text: { missing: '3' } });
  assert.deepEqual(compareText('pie', '│ cats │', '│ cats dogs │'), { text: { extra: 'dgos' } });
  assert.deepEqual(compareText('pie', 'cats\ndogs', 'dogs   cats'), {});
});

test('the order of a timeline is read below the headers, and a wrapped label keeps it', () => {
  const header = '┌───┐ ┌───┐\n│ A │ │ B │\n└───┘ └───┘\n';
  assert.equal(timeline(header + '┆1. go ┆\n┆2. back┆'), '1go2back');
  assert.deepEqual(compareText('zenuml', header + '1. go long\n2. back', header + '1. go\nlong\n2. back'), {});
  assert.deepEqual(compareText('zenuml', header + '1. go\n2. back', header + '2. back\n1. go'), { order: true });
});

test('the isolates round a label with a BiDi control are left out, in the drawing and its labels', () => {
  assert.deepEqual(JSON.parse('{"text":"│ \\u2068x \\u202ey\\u2069 │","labels":[{"text":"\\u2068a\\u2069"}],"n":1}', withoutIsolates),
    { text: '│ x \u202ey │', labels: [{ text: 'a' }], n: 1 });
});
