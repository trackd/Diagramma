import { test } from 'node:test';
import assert from 'node:assert/strict';
import { apartTracks, generated, measure, readMermaid } from './architecture-routes.mjs';

test('the made sources are the same on every run, and of the sizes promised', () => {
  const made = generated();
  assert.equal(made.length, 150);
  assert.deepEqual(made, generated());
  for (const { source } of made) {
    const count = pattern => source.match(pattern)?.length ?? 0;
    assert.ok(count(/^  (service|junction) /gm) >= 3 && count(/^  (service|junction) /gm) <= 15 && count(/^  group /gm) <= 4);
  }
  assert.ok(made.some(({ source }) => /group g\d.* in g/.test(source)) && made.some(({ source }) => /-\[/.test(source)));
});

test('a track shared from an end is a trunk whichever way the lines are written', () => {
  const out = [[0, 0, 100, 0, 100, 50]], other = [[0, 0, 100, 0, 100, -50]], back = [[100, -50, 100, 0, 0, 0]];
  assert.deepEqual(apartTracks([out, other]), []);
  assert.deepEqual(apartTracks([out, back]), []);
  assert.deepEqual(apartTracks([out, [[20, 40, 20, 0, 80, 0, 80, 40]]]), ['0,1']);
});

test('bends, crossings, boxes and titles are counted', () => {
  const { crossings, bends, through, titles } = measure({
    edges: [[[0, 50, 200, 50]], [[60, 0, 60, 80, 120, 80, 120, 120]]], nodes: [[90, 40, 110, 60]], titles: [[40, 10, 80, 20]],
  });
  assert.deepEqual([crossings, bends, through, titles], [1, 2, 1, 1]);
});

test('a line and a service are read from the SVG of Mermaid 13', () => {
  const svg = '<path class="edge" data-id="edge:a-&gt;j" data-ast="x" d="M80,40L120,40L120,90"/>'
    + '<g class="architecture-service" data-id="service:a" data-ast="x" transform="translate(0,0)"><rect width="80" height="80"/></g>';
  const { edges, nodes } = readMermaid(svg, [{ Kind: 'Node', Id: 'a', Bounds: [5, 5, 100, 102] }, { Kind: 'Node', Id: 'j', Bounds: [0, 0, 8, 8] }]);
  assert.deepEqual(edges, [[[80, 40, 120, 40, 120, 90]]]);
  assert.deepEqual(nodes, [[-10, 0, 90, 102], [116, 86, 124, 94]]);
});
