import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { readFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
import { dedupe, docsCorpusPath, fixtureSources, moduleOf, normalize, readFixtures, renderedFences, sources } from './meaning-sources.mjs';

const conformance = JSON.parse(await readFile(new URL('../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json', import.meta.url), 'utf8')).cases;

test('only fences the docs site draws are examples', () => {
  const page = ['```mermaid-example', 'pie', '```', '````markdown', '```mermaid', 'quoted', '```', '````', '<!--', '```mermaid', 'hidden', '```', '-->',
    '````note', '```mermaid', 'nested', '```', '````', '```text', 'mermaid', '```', '  ```mermaid', '  flowchart LR', '    A', '  ```', '```inline```', '~~~mermaid', 'info', '~~~'].join('\r\n');
  assert.deepEqual(renderedFences(page), ['pie\n', 'nested\n', 'flowchart LR\n  A\n', 'info\n']);
});

test('sources that differ only in line ends, trailing blanks or outer blank lines are one case', () => {
  assert.equal(normalize('\r\npie  \r\n "a": 1\r\n\r\n'), 'pie\n "a": 1');
  const { added, duplicates } = dedupe([{ id: 'b', source: 'pie\n' }, { id: 'c', source: 'info' }, { id: 'd', source: 'info ' }], [{ id: 'a', source: 'pie' }]);
  assert.deepEqual(added.map(entry => entry.id), ['c']);
  assert.deepEqual(duplicates, [{ id: 'b', of: 'a' }, { id: 'd', of: 'c' }]);
});

test('modules carry the upstream package names', () => {
  const module = source => moduleOf(mermaid, source);
  assert.deepEqual(['classDiagram', 'flowchart LR', 'swimlane', 'stateDiagram-v2', 'gitGraph', 'quadrantChart', 'treeView', 'no such diagram'].map(module),
    ['class', 'flowchart', 'flowchart', 'state', 'gitgraph', 'quadrant', 'treeview', 'unknown']);
});

test('the docs corpus holds each example once, none of them a conformance case', async () => {
  const docs = JSON.parse(await readFile(docsCorpusPath, 'utf8'));
  assert.equal(docs.cases.length, docs.found - docs.duplicates);
  assert.equal(dedupe(docs.cases, conformance).duplicates.length, 0);
  for (const entry of docs.cases) assert.equal(entry.module, moduleOf(mermaid, entry.source), entry.id);
});

test('a JSON fixture gives the sources of its lists and its shared body', () => {
  const fixture = { reference: '13.0.0', body: 'journey', cases: [{ id: 'a', source: 'pie', model: { source: 'not a case' } }, { id: 'b', arguments: '{}' }],
    detectorCases: [{ id: 'a', source: 'info' }], notes: ['text'] };
  assert.deepEqual(fixtureSources('f.json', fixture), [{ id: 'f.json#body', source: 'journey' }, { id: 'f.json#a', source: 'pie' }, { id: 'f.json#detectorCases/a', source: 'info' }]);
});

test('the fixtures source holds every stock example and repeats no other case', async () => {
  const found = await readFixtures(), { docs, fixtures } = await sources();
  assert.equal(fixtures.cases.length + fixtures.duplicates.length, found.length);
  assert.equal(dedupe(fixtures.cases, conformance.concat(docs.cases)).duplicates.length, 0);
  for (const prefix of ['fixtures/Comparison/', 'fixtures/Completion/', 'fixtures/mermaid.md#', 'samples/', 'width-fixtures/'])
    assert.ok(fixtures.cases.some(entry => entry.id.startsWith(prefix)), prefix);
  assert.ok(!found.some(entry => entry.id.includes('Conformance')));
});

test('every source has cases, with unique ids', async () => {
  const all = Object.values(await sources()).map(source => source.cases);
  assert.ok(all.every(cases => cases.length > 0));
  const ids = [...conformance, ...all.flat()].map(entry => entry.id);
  assert.equal(new Set(ids).size, ids.length);
});
