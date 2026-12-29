import { strict as assert } from 'node:assert';
import { test } from 'node:test';
import { aspectDelta, badness, countDelta, flagged, foldLegend, hostText, mermaidCounts, pageColour, perceptualDistance, rank, resample, sceneCounts, templateLiterals, textPresence, withoutHalos, words } from './visual-metrics.mjs';

const image = (width, height, paint) => {
  const data = new Uint8Array(width * height * 4).fill(255);
  for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) if (paint(x, y)) data.set([0, 0, 0, 255], (y * width + x) * 4);
  return { data, width, height };
};

test('static template literals are read, substituted ones only counted', () => {
  const code = "// `not this`\nconst a = `flowchart LR\\n  A --> B`;\nconst b = 'it`s';\n/* `nor this` */\nconst c = `x ${a} y`;\nconst d = `say \\`hi\\``;";
  assert.deepEqual(templateLiterals(code), { literals: ['flowchart LR\n  A --> B', 'say `hi`'], dynamic: 1 });
});

test('e2e fixtures are entity-decoded like the upstream runner does', () => {
  assert.equal(hostText('  &lt;&lt;interface&gt;&gt; A'), '  <<interface>> A');
  assert.equal(hostText('a &amp;&quot;&#65;&#x42; &unknown;'), 'a &"AB &unknown;');
});

test('text presence counts words as multisets, ignoring wrapping and punctuation', () => {
  assert.deepEqual(words(['Hello, World!', 'a-b']), ['hello', 'world', 'a', 'b']);
  const same = textPresence(['Start here', 'Done'], ['Start', 'here Done']);
  assert.equal(same.recall, 1);
  assert.equal(same.precision, 1);
  const partial = textPresence(['A A B'], ['A C']);
  assert.deepEqual(partial.missing, ['a', 'b']);
  assert.deepEqual(partial.extra, ['c']);
  assert.ok(Math.abs(partial.recall - 1 / 3) < 1e-12);
  assert.equal(partial.precision, 1 / 2);
  assert.equal(textPresence([], []).recall, 1);
});

test('aspect and count deltas are symmetric and null without a reference', () => {
  assert.equal(aspectDelta({ width: 200, height: 100 }, { width: 100, height: 50 }), 0);
  assert.ok(Math.abs(aspectDelta({ width: 200, height: 100 }, { width: 100, height: 100 }) - Math.log(2)) < 1e-12);
  assert.equal(aspectDelta({ width: 200, height: 100 }, { width: 100, height: 100 }), aspectDelta({ width: 100, height: 100 }, { width: 200, height: 100 }));
  assert.equal(aspectDelta({ width: 0, height: 10 }, { width: 1, height: 1 }), null);
  assert.equal(countDelta(4, 4), 0);
  assert.equal(countDelta(4, 2), 0.5);
  assert.equal(countDelta(0, 3), null);
  assert.equal(countDelta(3, null), null);
});

test('counts take in what Mermaid 13 counts for the family, on both sides', () => {
  // Class: lollipop interfaces are nodes; the note anchor (a g.edge with no mark) is no edge.
  assert.deepEqual(mermaidCounts({ marks: ['n:Class01', 'n:Class01', 'i:bar', 'i:bar@2', 'm:Class01#1', 'e:foo>Class01', 'note:1'], nodeElements: 4, edgeElements: 2 }), { nodes: 3, edges: 1 });
  assert.deepEqual(mermaidCounts({ marks: ['n:Documentation', 'note:1'], nodeElements: 2, edgeElements: 1 }), { nodes: 1, edges: 0 });
  // Families with marks of their own (block, use case) and unmarked renderers count elements.
  assert.deepEqual(mermaidCounts({ marks: ['block:A', 'edge:A->B'], nodeElements: 2, edgeElements: 1 }), { nodes: 2, edges: 1 });
  assert.deepEqual(mermaidCounts({ nodeElements: 3, edgeElements: 2 }), { nodes: 3, edges: 2 });
  const part = (Kind, From = -1) => ({ Kind, From });
  // A kanban ticket link belongs to its card; columns are counted as Mermaid's `n:` columns are.
  const kanban = [part('Group'), part('Node'), part('Node', 1), part('Group'), part('Node')];
  assert.deepEqual(sceneCounts(kanban, 'kanban'), { nodes: 4, edges: 0 });
  assert.deepEqual(sceneCounts([part('Group'), part('Node'), part('Node'), part('Edge', 1)], 'block'), { nodes: 3, edges: 1 });
  assert.deepEqual(sceneCounts([part('Node'), part('Note'), part('Group')], 'usecase'), { nodes: 2, edges: 0 });
  assert.deepEqual(sceneCounts([part('Node'), part('Note'), part('Group'), part('Edge')], 'class'), { nodes: 1, edges: 1 });
});

test('resampling stretches into the box and averages area', () => {
  const half = image(4, 2, x => x < 2);
  const out = resample(half, 2, 1);
  assert.deepEqual([...out], [0, 0, 0, 255, 255, 255, 255, 255]);
  const gray = resample(image(2, 1, x => x === 0), 1, 1);
  assert.ok(Math.abs(gray[0] - 127.5) <= 0.5);
});

test('perceptual distance ignores scale, sees moved and missing content', () => {
  const square = image(40, 40, (x, y) => x >= 10 && x < 30 && y >= 10 && y < 30);
  const bigger = image(80, 80, (x, y) => x >= 20 && x < 60 && y >= 20 && y < 60);
  const moved = image(40, 40, (x, y) => x < 10 && y < 10);
  const blank = image(40, 40, () => false);
  assert.equal(perceptualDistance(square, bigger, 40), 0);
  assert.ok(perceptualDistance(square, moved, 40) > 0.9);
  assert.equal(perceptualDistance(square, blank, 40), 1);
  assert.equal(perceptualDistance(blank, blank, 40), 0);
});

test('a halo behind an outlined label counts once, a lone stroked text still counts', () => {
  // Mermaid's sankey labelStyle: outlined draws each label twice, a stroked sankey-label-bg copy under the text.
  const mermaid = [{ text: 'Electricity grid', stroked: true }, { text: 'Electricity grid', stroked: false }, { text: 'Solo', stroked: true }];
  assert.deepEqual(withoutHalos(mermaid), ['Electricity grid', 'Solo']);
  assert.equal(textPresence(withoutHalos(mermaid), ['Electricity grid', 'Solo']).recall, 1);
  assert.deepEqual(withoutHalos(['a', 'a']), ['a', 'a']);
});

test("Diagramma's packet legend counts as its labels, its keys as nothing", () => {
  const drawn = ['Window', 'G', 'H', '106', '107', 'G: 106-106 URG', 'H: 107-107 ACK'];
  assert.deepEqual(foldLegend(drawn), ['Window', '106', '107', 'URG', 'ACK']);
  assert.equal(textPresence(['Window', 'URG', '106', 'ACK', '107'], foldLegend(drawn)).precision, 1);
  assert.deepEqual(foldLegend(['G', 'H']), ['G', 'H']);
});

test("the pixel distance lays a transparent picture on the other's page colour", () => {
  const dark = [30, 30, 50];
  const onPage = (width, height, paint, page) => {
    const data = new Uint8Array(width * height * 4);
    for (let i = 0; i < width * height; i++) data.set(page ? [...page, 255] : [0, 0, 0, 0], i * 4);
    for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) if (paint(x, y)) data.set([255, 255, 255, 255], (y * width + x) * 4);
    return { data, width, height };
  };
  const square = (x, y) => x >= 10 && x < 30 && y >= 10 && y < 30;
  const transparent = onPage(40, 40, square, null), painted = onPage(40, 40, square, dark);
  assert.deepEqual(pageColour(painted), dark);
  assert.deepEqual(pageColour(transparent), [255, 255, 255]);
  assert.equal(perceptualDistance(transparent, painted, 40), 0);
  assert.ok(perceptualDistance(onPage(40, 40, () => false, null), painted, 40) > 0.9);
});

test('badness ranks failures above any drawn pair and weighs missing text most', () => {
  const perfect = { text: { recall: 1, precision: 1 }, aspect: 0, nodes: 0, edges: 0, distance: 0 };
  assert.equal(badness(perfect), 0);
  const missingText = badness({ ...perfect, text: { recall: 0.5, precision: 1 } });
  const extraText = badness({ ...perfect, text: { recall: 1, precision: 0.5 } });
  const pixels = badness({ ...perfect, distance: 0.5 });
  assert.ok(missingText > extraText && missingText > pixels);
  const worstDrawn = badness({ text: { recall: 0, precision: 0 }, aspect: 10, nodes: 1, edges: 1, distance: 1 });
  assert.ok(worstDrawn <= 1);
  assert.ok(badness({ status: 'diagramma-failed' }) > worstDrawn);
  assert.ok(badness({ status: 'diagramma-crashed' }) > badness({ status: 'diagramma-failed' }));
  // Unknown metrics leave the weights of the known ones.
  assert.equal(badness({ distance: 0.4 }), 0.4);
});

test('rank groups by type, worst first, ties by id', () => {
  const ranked = rank([
    { id: 'b', type: 'pie', badness: 0.2 }, { id: 'a', type: 'pie', badness: 0.2 },
    { id: 'c', type: 'pie', badness: 0.9 }, { id: 'd', type: 'class', badness: 0 },
  ]);
  assert.deepEqual(Object.keys(ranked), ['class', 'pie']);
  assert.deepEqual(ranked.pie.map(pair => pair.id), ['c', 'a', 'b']);
});

test('a pair is flagged by missing text, differing counts or a failure', () => {
  assert.equal(flagged({ text: { recall: 1 }, nodes: 0, edges: 0 }), false);
  assert.equal(flagged({ text: { recall: 0.9 }, nodes: 0, edges: 0 }), true);
  assert.equal(flagged({ text: { recall: 1 }, nodes: 0.1, edges: 0 }), true);
  assert.equal(flagged({ text: { recall: 1 }, nodes: null, edges: 0.5 }), true);
  assert.equal(flagged({ status: 'raster-failed' }), true);
});

test('every reviewed pair has a verdict, a note and, when fixed, the fix', async () => {
  const { readFile } = await import('node:fs/promises');
  const { reviewed } = JSON.parse(await readFile(new URL('./visual-reviewed.json', import.meta.url), 'utf8'));
  assert.ok(Object.keys(reviewed).length > 0);
  for (const [id, entry] of Object.entries(reviewed)) {
    assert.match(id, /^[a-z0-9-]+\//, id);
    assert.ok(['a', 'a-left', 'b', 'c'].includes(entry.verdict), id);
    assert.ok(entry.note?.length > 0, id);
    assert.equal(entry.verdict === 'a', typeof entry.fixedBy === 'string', id);
  }
});

test('edge routes count crossings between different edges, not touches at ends or merged trunks, and straight edges', async () => {
  const { edgeRoutes } = await import('./visual-metrics.mjs');
  // An X, a fan-out from one point, a trunk two edges share, and a bent edge.
  const x = edgeRoutes([[[0, 0, 10, 10]], [[0, 10, 10, 0]]]);
  assert.equal(x.crossings, 1);
  assert.deepEqual(x.pairs, [[0, 1]]);
  assert.equal(x.straight, 2);
  assert.equal(edgeRoutes([[[0, 0, 10, 10]], [[0, 0, -10, 10]]]).crossings, 0);
  assert.equal(edgeRoutes([[[0, 0, 0, 20, 10, 30]], [[0, 0, 0, 20, -10, 30]]]).crossings, 0);
  const bent = edgeRoutes([[[0, 0, 0, 10, 10, 10]]]);
  assert.equal(bent.straight, 0);
  // A label splits an edge: its two lines are one edge, crossed once by a line through both.
  const split = edgeRoutes([[[0, 0, 0, 8], [0, 12, 0, 40]], [[-5, 30, 5, 30]]]);
  assert.equal(split.crossings, 1);
  assert.equal(split.straight, 2);
  // A polyline crossed at its joint counts once.
  assert.equal(edgeRoutes([[[0, 0, 10, 10, 20, 0]], [[10, 20, 10, -20]]]).crossings, 1);
});
