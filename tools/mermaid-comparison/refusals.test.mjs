import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { growingGraph, growingShapes, growingTypes, hasShape } from './growing-graphs.mjs';
import { drawnByMermaid, losses, sizes } from './refusals.mjs';

test('the growing graphs are the same on every machine, and grow', () => {
  const all = growingTypes.flatMap(type => Object.keys(growingShapes).filter(shape => hasShape(type, shape)).map(shape => [type, shape]));
  const text = all.map(([type, shape]) => growingGraph(type, 'grid', shape, 40).source).join('');
  assert.equal(createHash('sha256').update(text).digest('hex').slice(0, 16), '0fc637848021391e');
  for (const [type, shape] of all) {
    const small = growingGraph(type, 'default', shape, 20), large = growingGraph(type, 'default', shape, 60);
    assert.ok(large.links > small.links && large.source.length > small.source.length, `${type} ${shape}`);
    assert.ok(!small.source.includes('layout:') && growingGraph(type, 'grid', shape, 20).source.includes('layout: grid'));
  }
  assert.ok(sizes.every((n, i) => i === 0 || n > sizes[i - 1]));
});

test('a graph refused earlier than recorded, or drawn when recorded, is lost', () => {
  const row = (shape, nodes) => ({ target: 'text/default', type: 'class', shape, nodes });
  assert.deepEqual(losses([row('chain', 40)], [row('chain', 40), row('star', 20)]), []);
  assert.deepEqual(losses([row('chain', 41)], [row('chain', 40)]), []);
  assert.deepEqual(losses([row('chain', 39), row('back', 90)], [row('chain', 40)]).map(({ shape }) => shape), ['chain', 'back']);
});

test('Mermaid 13 is asked in a process of its own, which ends when it takes too long', () => {
  assert.equal(drawnByMermaid('flowchart LR\na --> b', true), 'draws it');
  assert.equal(drawnByMermaid('flowchart LR\na -->', false), 'refuses it too');
  // A star of 2,074 boxes in lanes takes it minutes.
  const { source } = growingGraph('swimlane', 'default', 'star', 2074);
  assert.equal(drawnByMermaid(source, false, 3), 'has not drawn it after 3 s');
});
