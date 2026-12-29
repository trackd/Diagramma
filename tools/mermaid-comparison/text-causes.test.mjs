import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { causeOf } from './text-causes.mjs';
import { compareText } from './text-meaning.mjs';

const cause = (module, mermaid, diagramma, source = '') => causeOf({ module, mermaid, diagramma, source, differences: compareText(module, mermaid, diagramma) });

test('a treemap differs only by its written zeros and the numbers of a name used twice', () => {
  const box = '┌──────┐┌──┐\n│b  2  ││1 │\n└──────┘└──┘\n1  r / a  1';
  assert.equal(cause('treemap', box.replace('b  2 ', 'b@2 2'), box), 'treemap text');
  assert.equal(cause('treemap', box, box.replace('a  1', 'a  3')), undefined); // another value
  assert.equal(cause('treemap', box, box.replace('\n1  r / a  1', '')), undefined); // an item lost
  const empty = '┌──────┐\n│b  2  │\n└──────┘\n1  z';
  assert.equal(cause('treemap', empty, `${empty}  0`, 'treemap\n"b": 2\n"z": 0'), 'treemap text');
  assert.equal(cause('treemap', empty, `${empty}  0`, 'treemap\n"b": 2\n"z"'), undefined); // no value was written
  assert.equal(cause('treemap', box.replace('r / a  1', 'r / a  100.0%'), box), undefined); // the format ignored
});

test('a kanban card differs only by its keys', () => {
  const card = '│ ┃ b        │ │\n│ ┃ MC-1  me │ │';
  assert.equal(cause('kanban', card, '│ │ b │ │\n│ │ ticket: MC-1 │ │\n│ │ assigned: me │ │\n│ │ priority: High │ │'), 'kanban `key: value`');
  assert.equal(cause('kanban', card, '│ │ b │ │\n│ │ ticket: MC-1 │ │\n│ │ assigned: you │ │'), undefined);
  assert.equal(cause('kanban', '│ │ b │ │', '│ │ b │ │\n│ │ priority: Medium │ │'), 'kanban `key: value`');
  assert.equal(cause('kanban', '│ │ b │ │', '│ │ b │ │\n│ │ icon: star │ │'), undefined);
  const source = '---\ntitle: Board\n---\nkanban\n  b';
  assert.equal(cause('kanban', '│ │ b │ │', 'Board\n│ │ b │ │', source), 'front-matter title in text');
  assert.equal(cause('kanban', '│ │ b │ │', 'Board\nBoard\n│ │ b │ │', source), undefined); // twice
});

test('a packet field differs only by where its label and bits stand', () => {
  const row = ' 0 1\n┌─┬─┐\n│a│…│\n└─┴─┘';
  assert.equal(cause('packet', row, '┌─┬─┐\n│0│ │\n│a│B│\n└─┴─┘\n\nB: 1-1 long'), 'narrow packet field');
  assert.equal(cause('packet', row, '┌─┬─┐\n│0│ │\n│x│B│\n└─┴─┘\n\nB: 1-1 long'), undefined);
  assert.equal(cause('packet', row, '┌─┬─┐\n│0│ │\n│a│B│\n└─┴─┘\n\nB: 2-2 long'), undefined); // another bit
  assert.equal(cause('packet', ' 0\n┌─┐\n│a│\n└─┘\nIn text', 'Front\n\nIn text\n┌─┐\n│0│\n│a│\n└─┘'), undefined); // both titles
});

test('the version, a cut C4 label and a guard of two lines are the only differences their rulings explain', () => {
  assert.equal(cause('info', 'v13.0.0', 'v1.0.0'), 'info text');
  assert.equal(cause('info', 'v13.0.0', 'v1.0.0 x'), undefined);
  assert.equal(cause('c4', '│A│◄─ Reads fro… ─►│B│', '│A│ Reads from and writes to │B│'), 'labels Mermaid 13\'s text cuts');
  assert.equal(cause('c4', '│A│ Uses │B│', '│A│ Uses it │B│'), undefined);
  const guarded = '└───┘\n  [a\n┌alt─ b]─┐\n│ 1. load() │';
  assert.equal(cause('zenuml', guarded, '└───┘\n│alt [a │\n│b] │\n│1. load() │'), 'ZenUML text guards of more than one line');
  assert.equal(cause('zenuml', `${guarded}\n2. read()`, '└───┘\n│alt [a │\n│b] │\n│2. read() │\n1. load()'), undefined); // the messages in another order
  assert.equal(cause('class', 'Duck', 'Duck T'), undefined);
});

test('every known text difference names a ruling of the support matrix, or is the same in Mermaid 13', async () => {
  const known = JSON.parse(await readFile(new URL('../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-text-meaning.json', import.meta.url), 'utf8'));
  const rulings = new Set(JSON.stringify(JSON.parse(await readFile(new URL('./deliberate-differences.json', import.meta.url), 'utf8')))
    .match(/"output":"(?:[^"\\]|\\.)*"/g).map(row => JSON.parse(`{${row}}`).output));
  const named = entry => entry.cause?.split(', ') ?? [/^Deliberate \(((?:[^()]|\([^()]*\))*)\)/.exec(entry.reason)?.[1]];
  const open = [...known.cases, ...known.marks.cases, ...known.places.cases]
    .filter(entry => !(entry.reason ?? '').startsWith('As in Mermaid 13:') && !named(entry).every(name => rulings.has(name)));
  assert.deepEqual(open.map(entry => entry.id), []);
});
