import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { adapters, compare, graph, labels, text } from './projection.mjs';

const box = (minX, minY, maxX, maxY) => [minX, minY, maxX, maxY];

test('text decodes entities, Mermaid #codes; and drops markup', () => {
  assert.equal(text('a<br/>b &amp; #9829; #lt;x#gt;'), 'a b & ♥ <x>');
  assert.equal(text('  many\n  spaces  '), 'many spaces');
});

test('graph gives each node its innermost enclosing group', () => {
  const parts = graph({ parts: [
    { kind: 'Group', id: 'outer', text: 'Outer', box: box(0, 0, 100, 100) },
    { kind: 'Group', id: 'inner', text: 'Inner', box: box(10, 10, 60, 60) },
    { kind: 'Node', id: 'a', text: 'A', box: box(20, 20, 30, 30) },
    { kind: 'Node', id: '', text: 'B', box: box(70, 70, 80, 80) },
  ] });
  assert.equal(parts[2].parent.key, 'inner');
  assert.equal(parts[3].parent.key, 'outer');
  assert.equal(parts[3].key, 'B');
  assert.equal(parts[1].parent.key, 'outer');
});

test('compare reports multiset differences, and order only for ordered lists', () => {
  assert.deepEqual(compare({ nodes: ['a', 'a', 'b'] }, { nodes: ['a', 'b', 'c'] }), { nodes: { missing: ['a'], extra: ['c'] } });
  assert.deepEqual(compare({ nodes: ['a', 'b'] }, { nodes: ['b', 'a'] }), {});
  assert.deepEqual(compare({ messages: ['a', 'b'] }, { messages: ['b', 'a'] }), { messages: { order: true } });
});

test('flowchart projects nodes, groups and undirected links alike on both sides', () => {
  const model = {
    vertices: [{ id: 'A', text: 'Start', labelType: 'text' }, { id: 'B', text: 'End', labelType: 'text' }],
    edges: [{ start: 'A', end: 'B', type: 'arrow_point', text: 'go', stroke: 'normal' }, { start: 'B', end: 'A', type: 'arrow_open', text: '', stroke: 'normal' }],
    subgraphs: [{ id: 'S', title: 'Group', nodes: ['A'] }],
  };
  const drawn = { parts: [
    { kind: 'Group', id: 'S', text: 'Group', box: box(0, 0, 50, 50) },
    { kind: 'Node', id: 'A', text: 'Start', box: box(10, 10, 20, 20) },
    { kind: 'Node', id: 'B', text: 'End', box: box(60, 60, 70, 70) },
    { kind: 'Edge', id: '', text: 'go', from: 1, to: 2, directed: true, box: box(0, 0, 0, 0) },
    { kind: 'Edge', id: '', text: '', from: 2, to: 1, directed: false, box: box(0, 0, 0, 0) },
  ] };
  const expected = adapters.flowchart.mermaid(model);
  assert.deepEqual(compare(expected, adapters.flowchart.diagramma(drawn)), {});
  assert.ok(expected.edges.includes('A->B:go'));
  assert.ok(expected.edges.includes('A---B:'));
});

test('chart adapters read the chart model', () => {
  const pie = adapters.pie.diagramma({ chart: { title: 'Pets', x: { categories: ['Dogs', 'Cats'] }, series: [{ y: [3, 1.5] }] } });
  assert.deepEqual(pie, { title: ['Pets'], slices: ['Dogs=3', 'Cats=1.5'] });
  assert.deepEqual(compare(adapters.pie.mermaid({ title: 'Pets', sections: [{ label: 'Dogs', value: 3 }, { label: 'Cats', value: 1.5 }] }), pie), {});

  const tree = adapters.treemap.diagramma({ chart: { content: { Items: [{ Name: 'Root', Parent: -1, Value: 0 }, { Name: 'Leaf', Parent: 0, Value: 4 }] } } });
  assert.deepEqual(tree, { items: ['Root', 'Root/Leaf=4'] });
  assert.deepEqual(compare(adapters.treemap.mermaid({ roots: [{ type: 'Section', name: 'Root', children: [{ type: 'Leaf', name: 'Leaf', value: 4, children: [] }] }] }), tree), {});
});

test('gantt projects only the sections that hold tasks, as Mermaid draws them', () => {
  const model = { sections: [{ text: 'Empty' }, { text: 'Work' }, { text: 'Trailing' }], tasks: [{ section: 1, text: 'Write', tags: [] }] };
  const expected = adapters.gantt.mermaid(model);
  assert.deepEqual(expected.sections, ['Work']);
  assert.deepEqual(adapters.gantt.mermaid({ sections: [{ text: 'Documentation' }], tasks: [] }).sections, []);
});

test('each lollipop of a class diagram has an interface of its own', () => {
  const node = id => ({ id, label: id, type: '', annotations: [], attributes: [], methods: [] });
  const model = { classes: [node('A'), { ...node('bar'), parent: 'N' }], interfaces: [{ id: 'interface0', label: 'bar', classId: 'A' }, { id: 'interface1', label: 'bar', classId: 'bar' }],
    relations: [{ start: { id: 'A', type: 'none' }, end: { id: 'interface0', type: 'lollipop' } }, { start: { id: 'interface1', type: 'lollipop' }, end: { id: 'bar', type: 'none' } }],
    namespaces: [{ id: 'N', classes: ['bar'] }], notes: [] };
  const expected = adapters.classDiagram.mermaid(model);
  assert.deepEqual(expected.classes, ['A=A', 'bar=bar', '()bar', '()bar']);
  assert.deepEqual(expected.relations, ['()bar---A:', '()bar---bar:']);
  assert.deepEqual(expected.contained, ['N∋bar', 'N∋()bar']);
  const part = (id, x, y, name = id) => ({ kind: 'Node', id, text: name, box: box(x, y, x + 10, y + 10) });
  const edge = (from, to) => ({ kind: 'Edge', from, to, text: '' }), group = { kind: 'Group', id: 'N', text: 'N', box: box(90, 0, 200, 100) };
  const own = { parts: [part('A', 0, 0), part('bar', 100, 10), part('`interface0', 0, 50, 'bar'), part('`interface1', 100, 50, 'bar'), group, edge(0, 2), edge(3, 1)] };
  assert.deepEqual(compare(expected, adapters.classDiagram.diagramma(own)), {});
  // One node for both names, as a class or as a name, is a difference.
  const shared = { parts: [part('A', 0, 0), part('bar', 100, 10), group, edge(0, 1), edge(1, 1)] };
  assert.notDeepEqual(compare(expected, adapters.classDiagram.diagramma(shared)), {});
});

test('a name on two lines is a name, not a member, and an interface stands in the namespace of a generic class', () => {
  const model = { classes: [{ id: 'A', label: 'two<br/>lines', type: 'T', parent: 'N', annotations: [], attributes: [{ name: 'x' }], methods: [] }], interfaces: [{ id: 'interface0', label: 'I', classId: 'A~T~' }],
    relations: [], namespaces: [{ id: 'N', classes: ['A'] }], notes: [] };
  const drawn = name => ({ parts: [{ kind: 'Node', id: 'A', text: name, box: box(10, 10, 20, 20) }, { kind: 'Node', id: '`interface0', text: 'I', box: box(10, 40, 20, 50) }, { kind: 'Group', id: 'N', text: 'N', box: box(0, 0, 100, 100) }] });
  const expected = adapters.classDiagram.mermaid(model), differences = name => compare(expected, adapters.classDiagram.diagramma(drawn(name), '', expected));
  assert.deepEqual(differences('two\nlines<T>\nx'), {});
  assert.notDeepEqual(differences('two\nx\nlines<T>'), {});
  const entity = adapters.er.mermaid({ entities: [{ name: 'E', alias: 'two<br/>lines', attributes: [{ type: 'int', name: 'x' }] }], relationships: [] });
  assert.deepEqual(compare(entity, adapters.er.diagramma({ parts: [{ kind: 'Node', id: 'E', text: 'two\nlines\nint x', box: box(0, 0, 10, 10) }] }, '', entity)), {});
});

test('a click on a name that no node has is not drawn', () => {
  const model = { vertices: [{ id: 'A', text: 'A' }], edges: [], subgraphs: [], links: [{ id: 'A', url: 'x' }, { id: 'B', url: 'x' }], tooltips: [['B', 'tip']] };
  assert.deepEqual([adapters.flowchart.mermaid(model).links, adapters.flowchart.mermaid(model).tooltips], [['A=x'], []]);
});

test('a leading tilde is the package-visibility marker, not a generic', () => {
  const model = { classes: [{ id: 'C', label: 'C', type: 'T', annotations: [], attributes: [{ visibility: '~', name: 'int value' }, { name: 'List~int~ items' }], methods: [] }],
    relations: [], namespaces: [], notes: [] };
  assert.equal(adapters.classDiagram.mermaid(model).members[0], 'C.~int value');
});

test('a flowchart label keeps its icon references as written on both sides', () => {
  const model = { vertices: [{ id: 'E', text: 'A fa:fa-camera-retro perhaps?', labelType: 'text' }], edges: [], subgraphs: [] };
  const drawn = { parts: [{ kind: 'Node', id: 'E', text: 'A fa:fa-camera-retro perhaps?', box: box(0, 0, 10, 10) }] };
  assert.deepEqual(adapters.flowchart.mermaid(model).nodes, ['E=A fa:fa-camera-retro perhaps?']);
  assert.deepEqual(compare(adapters.flowchart.mermaid(model), adapters.flowchart.diagramma(drawn)), {});
});

test('c4 reads a label broken over lines, and markdown strings without their backticks', () => {
  const model = { boundaries: [], relations: [], elements: [
    { alias: 'a', label: 'A<br>B', descr: 'C<br/>D', parent: -1 },
    { alias: 'b', label: '`**B**`', techn: '`*t*`', descr: '`kept` x', markdown: ['label', 'techn'], parent: -1 },
  ] };
  const drawn = { parts: [
    { kind: 'Node', id: 'a', text: 'A\nB\n[Person]\nC\nD', box: box(0, 0, 10, 10) },
    { kind: 'Node', id: 'b', text: 'B\n[Container: t]\n`kept` x', box: box(20, 0, 30, 10) },
  ] };
  const expected = adapters.c4.mermaid(model);
  assert.deepEqual(expected.elements, ['a=A B', 'b=B']);
  assert.deepEqual(expected.details, ['a:|C D', 'b:t|`kept` x']);
  assert.deepEqual(compare(expected, adapters.c4.diagramma(drawn)), {});
});

test('er compares entity ids with their character references decoded', () => {
  const a = { name: 'A&#35;B', alias: '', attributes: [{ type: 'int', name: 'x' }] }, b = { name: 'B', alias: '', attributes: [] };
  const expected = adapters.er.mermaid({ entities: [a, b], relationships: [{ from: a, to: b, label: 'x' }] });
  assert.deepEqual(expected, { entities: ['A#B=A#B', 'B=B'], attributes: ['A#B.int x'], relationships: ['A#B---B:x'] });
});

test('a sequence box with no participants is not drawn', () => {
  const model = { statements: [], participants: [{ id: 'A', label: 'A' }], boxes: [{ label: 'G', participants: ['A'] }, { label: '', participants: [] }] };
  assert.deepEqual(adapters.sequence.mermaid(model).boxes, ['G']);
});

test('a sequence arrow with its head at the start runs to its sender, solid or dotted', () => {
  const message = arrow => ({ kind: 'message', from: 'A', to: 'B', arrow, text: arrow });
  const arrows = ['solid_arrow_top_reverse', 'stick_arrow_bottom_reverse_dotted', 'solid_top_dotted', 'dotted'];
  assert.deepEqual(adapters.sequence.mermaid({ statements: arrows.map(message), participants: [] }).messages,
    ['B->A:solid_arrow_top_reverse', 'B->A:stick_arrow_bottom_reverse_dotted', 'A->B:solid_top_dotted', 'A->B:dotted']);
});

test('labels are read as Mermaid 13 draws them', () => {
  const plain = labels(), always = labels({ markdownAlwaysOn: true });
  const shown = (read, value, marked) => text(read(value, marked));
  assert.equal(shown(plain, '**a** `b`'), '**a** `b`');
  assert.equal(shown(plain, 'one\\ntwo $$a \\neq b$$'), 'one two $$a \\neq b$$');
  assert.equal(shown(plain, '"`See [**RFC** 9110](https://x.org "T")`"'), 'See RFC 9110');
  assert.equal(shown(plain, '`**a**`', true), 'a');
  assert.equal(shown(always, '**A**, *i*, snake_case_var, 2 * 3, \\*stars\\* `const _x_ = <b>`'), 'A, i, snake_case_var, 2 * 3, *stars* const _x_ = <b>');
  assert.equal(shown(always, 'T\\n- one\\n  - two\n\n* three'), 'T • one ◦ two • three');
  assert.equal(shown(always, "`<a href='u'>x</a>` and <a href='a_b_c'>y</a>"), "<a href='u'>x</a> and y");
});

test('a label Diagramma does not read as Mermaid draws it stays a difference', () => {
  const model = { statements: [{ kind: 'message', from: 'A', to: 'B', text: 'Send **signed**\\nnow' }], participants: [] };
  const drawn = { parts: [{ kind: 'Node', id: 'A', text: 'A' }, { kind: 'Node', id: 'B', text: 'B' },
    { kind: 'Edge', from: 0, to: 1, text: 'Send **signed**\\nnow' }] };
  const actual = adapters.sequence.diagramma(drawn);
  assert.deepEqual(compare(adapters.sequence.mermaid(model, { markdownAlwaysOn: true }), actual).messages,
    { missing: ['A->B:Send signed now'], extra: ['A->B:Send **signed**\\nnow'] });
});

test('flowchart part text is display text: a literal tag in it is kept', () => {
  const model = { vertices: [{ id: 'A', text: '<code>k</code> &lt;b&gt;x&lt;/b&gt;' }], edges: [], subgraphs: [] };
  const drawn = { parts: [{ kind: 'Node', id: 'A', text: '<code>k</code> <b>x</b>', box: box(0, 0, 10, 10) }] };
  assert.deepEqual(compare(adapters.flowchart.mermaid(model), adapters.flowchart.diagramma(drawn)), {});
});

test('architecture counts icon text as drawn, and an id that stands in for a title as written', () => {
  const model = { groups: [], junctions: [], edges: [], services: [{ id: 'a', iconText: 'API', title: 'Service' }, { id: 'b', iconText: 'x y' }, { id: '__c__' }] };
  const drawn = { parts: [['a', 'API\nService'], ['b', 'x y'], ['__c__', '__c__']].map(([id, text], index) => ({ kind: 'Node', id, text, box: box(index, 0, index + 1, 1) })) };
  const expected = adapters.architecture.mermaid(model, { markdownAlwaysOn: true });
  assert.deepEqual(expected.services, ['a=API Service', 'b=x y', '__c__=__c__']);
  assert.deepEqual(compare(expected, adapters.architecture.diagramma(drawn)), {});
});

test('a configured chart orientation counts unless the header names one', () => {
  const horizontal = (model, config) => adapters.xychart.mermaid(model, config).horizontal;
  assert.deepEqual(horizontal({}, { xyChart: { chartOrientation: 'horizontal' } }), ['true']);
  assert.deepEqual(horizontal({ orientation: 'vertical' }, { xyChart: { chartOrientation: 'horizontal' } }), ['false']);
  assert.deepEqual(horizontal({}), ['false']);
});

test('er keys are one cell whatever their case', () => {
  const drawn = { parts: [{ kind: 'Node', id: 'A', text: 'A\nint id pk, fk, uk' }] };
  assert.deepEqual(compare(adapters.er.mermaid({ entities: [{ name: 'A', attributes: [{ type: 'int', name: 'id', keys: ['pk', 'fk', 'uk'] }] }], relationships: [] }),
    adapters.er.diagramma(drawn)), {});
});

test('a commit that repeats an id has no arrow to itself', () => {
  assert.deepEqual(adapters.gitgraph.mermaid({ branches: [], commits: [{ id: 'A', customId: true, seq: 0, parents: ['A'] }, { id: 'B', customId: true, seq: 1, parents: ['A'] }] }).parents, ['0>1']);
});

test('a journey score that is not a finite number is compared as drawn', () => {
  const model = { tasks: [{ section: '', name: 'T', score: NaN, people: ['Al'] }, { section: '', name: 'U', score: Infinity, people: [] }] };
  const drawn = { parts: [{ kind: 'Node', text: 'T: NaN (Al)' }, { kind: 'Node', text: 'U: Infinity' }] };
  assert.deepEqual(compare(adapters.journey.mermaid(model), adapters.journey.diagramma(drawn)), {});
});

// A drawn railroad: its rules' structure, and the texts of its parts (a rule's name, then its stations).
const drawnRail = (names, rules) => ({ rules, parts: names.map(([kind, text]) => ({ kind, text })) });
const el = (kind, min = 1, max = 1, more = {}) => ({ kind, min, ...(max === Infinity ? {} : { max }), ...more });
const rule = (name, definition) => ({ rules: [{ name, definition }] });
const terminal = value => ({ type: 'terminal', value }), nonterminal = name => ({ type: 'nonterminal', name });

test('a railroad rule is compared by its structure, whichever way it nests a sequence or a loop', () => {
  // a - b? , (c | "d")+ ;
  const model = rule('r', { type: 'sequence', elements: [
    { type: 'optional', element: { type: 'sequence', elements: [nonterminal('a'), terminal('-'), nonterminal('b')] } },
    { type: 'repetition', min: 1, max: Infinity, element: { type: 'choice', alternatives: [nonterminal('c'), terminal('d')] } }] });
  const drawn = drawnRail([['Group', 'r'], ['Node', 'a'], ['Node', '-'], ['Node', 'b'], ['Node', 'c'], ['Node', 'd']], [[[
    el('Group', 0, 1, { alternatives: [[el('NonTerminal'), el('NonTerminal', 1, 1, { exception: true })]] }),
    el('Group', 1, Infinity, { alternatives: [[el('NonTerminal')], [el('Terminal')]] })]]]);
  const expected = adapters.railroad.mermaid(model);
  assert.deepEqual(expected, { rules: ['r = ((<a> "-" <b>){0,1} (<c> | "d"){1,})'] });
  assert.deepEqual(compare(expected, adapters.railroad.diagramma(drawn)), {});
  // The same stations with the postfix on b alone mean something else.
  drawn.rules[0][0].splice(0, 1, el('NonTerminal'), el('NonTerminal', 0, 1, { exception: true }));
  assert.deepEqual(compare(expected, adapters.railroad.diagramma(drawn)).rules.extra, ['r = (<a> "-" <b>{0,1} (<c> | "d"){1,})']);
});

test('a railroad repetition of an option is one range only where that says the same', () => {
  const a = nonterminal('a'), loop = (min, max, element) => ({ type: 'repetition', min, max, element }), optional = element => ({ type: 'optional', element });
  const read = definition => adapters.railroad.mermaid(rule('r', definition)).rules[0].slice(4);
  assert.equal(read(optional(loop(1, Infinity, a))), '<a>{0,}');
  assert.equal(read(loop(2, 3, optional(a))), '<a>{0,3}');
  assert.equal(read(loop(1, 1, a)), '<a>');
  assert.equal(read(optional(loop(2, 3, a))), '<a>{2,3}{0,1}');
  assert.equal(read(loop(0, Infinity, loop(2, 2, a))), '<a>{2,2}{0,}');
  // A model copied through JSON holds null for no limit.
  assert.equal(read(loop(0, null, a)), '<a>{0,}');
});

test('railroad texts are compared as drawn, and a terminal is not a rule of the same name', () => {
  const read = (definition, config) => adapters.railroad.mermaid(rule('r', definition), config).rules[0].slice(4);
  assert.equal(read(terminal('a  b\t')), '"a  b "');
  assert.equal(read(terminal('&lt;**x**'), { markdownAlwaysOn: true }), '"&lt;**x**"');
  assert.equal(read({ type: 'special', text: '**x**<br>&lt;b&gt;' }, { markdownAlwaysOn: true }), '? x <b> ?');
  assert.equal(read({ type: 'special', text: '!"**x**"', literal: true }, { markdownAlwaysOn: true }), '? !"**x**" ?');
  const drawn = drawnRail([['Group', 'r'], ['Node', '? !"x" ?'], ['Node', 'x']], [[[el('Group', 1, 1, { lookahead: 'Negative', alternatives: [[el('Terminal')]] }), el('Terminal')]]]);
  assert.deepEqual(adapters.railroad.diagramma(drawn), { rules: ['r = (? !"x" ? "x")'] });
  assert.deepEqual(compare(adapters.railroad.mermaid(rule('r', nonterminal('x'))), adapters.railroad.mermaid(rule('r', terminal('x')))).rules,
    { missing: ['r = <x>'], extra: ['r = "x"'] });
  assert.throws(() => adapters.railroad.diagramma(drawnRail([['Group', 'r'], ['Node', 'x'], ['Node', 'y']], [[[el('Terminal')]]])), /2 stations drawn, 1 in the rules/);
});

test('rules and causes are compared in order', () => {
  assert.deepEqual(compare({ rules: ['a = <b>', 'c = <d>'] }, { rules: ['c = <d>', 'a = <b>'] }), { rules: { order: true } });
  assert.deepEqual(compare({ causes: ['E < a', 'E < b'] }, { causes: ['E < b', 'E < a'] }), { causes: { order: true } });
});

test('an ishikawa cause is compared with all it leads to', () => {
  const model = { effect: { text: '"Late"' }, causes: [{ text: 'People', causes: [{ text: 'A &lt;b&gt;', causes: [] }] }, { text: '"`**Tools**`"', causes: [] }] };
  const drawn = { parts: [['"Late"'], ['People', 0], ['A <b>', 1], ['Tools', 0]].map(([text, from]) => ({ kind: 'Node', text, ...(from === undefined ? {} : { from }) })) };
  const expected = adapters.ishikawa.mermaid(model);
  assert.deepEqual(expected, { effect: ['"Late"'], causes: ['"Late" < People', '"Late" < People < A <b>', '"Late" < Tools'] });
  assert.deepEqual(compare(expected, adapters.ishikawa.diagramma(drawn)), {});
  drawn.parts[2].from = 0;
  assert.deepEqual(compare(expected, adapters.ishikawa.diagramma(drawn)).causes, { missing: ['"Late" < People < A <b>'], extra: ['"Late" < A <b>'] });
  assert.deepEqual(adapters.ishikawa.mermaid({ causes: [] }), { effect: [], causes: [] });
});

test('read as drawn: blank services, empty or encoded c4 aliases, left-out quadrant points and xychart values', () => {
  const service = { kind: 'Node', id: 'd', text: '', box: box(0, 0, 70, 14) }, junction = { kind: 'Node', id: 'j', text: '', box: box(0, 0, 8, 8) };
  assert.deepEqual(adapters.architecture.diagramma({ parts: [service, junction] }), { groups: [], services: ['d='], junctions: ['j'], contained: [], edges: [] });
  const c4 = adapters.c4.diagramma({ parts: [{ kind: 'Node', id: '', text: 'A\n[Person]', box: box(0, 0, 9, 9) }, { kind: 'Node', id: 'a#amp;b', text: 'B', box: box(20, 0, 29, 9) }] });
  assert.deepEqual(c4.elements, ['=A', 'a&b=B']);
  const points = adapters.quadrant.mermaid({ points: [{ label: { text: 'A' }, x: '0', y: '1' }, { label: { text: 'D' }, x: '0x5', y: '0.5' }, { label: { text: 'E' }, x: '0a5', y: '0b1' }] }, {}).points;
  assert.deepEqual(points, ['A=(0,1)']);
  const series = adapters.xychart.mermaid({ plots: [{ kind: 'line', values: [1, 2, 3], data: [{ x: 'a', y: 1 }, { x: 'b', y: 2 }] }] }, {}).series;
  assert.deepEqual(series, ['line:1,2']);
});

test('flat class namespaces are the written ones, titled with their id', () => {
  const model = {
    classes: [{ id: 'Dev', label: 'Dev', parent: 'Co.Eng.Back' }, { id: 'Ceo', label: 'Ceo', parent: 'Co' }],
    relations: [],
    namespaces: [
      { id: 'Co', label: 'Co', explicit: true, classes: ['Ceo'] },
      { id: 'Co.Eng', label: 'Eng', explicit: false, parent: 'Co', classes: [] },
      { id: 'Co.Eng.Back', label: 'Back', explicit: true, parent: 'Co.Eng', classes: ['Dev'] },
    ],
  };
  const flat = adapters.classDiagram.mermaid(model, { class: { hierarchicalNamespaces: false } });
  assert.deepEqual(flat.namespaces, ['Co', 'Co.Eng.Back']);
  assert.deepEqual(flat.contained, ['Co∋Ceo', 'Co.Eng.Back∋Dev']);
  assert.deepEqual(adapters.classDiagram.mermaid(model).namespaces, ['Co', 'Eng', 'Back']);
});

test('a use case relation points as drawn: back for a backward operator, nowhere for `--`, and include as «include»', () => {
  const model = { actors: [{ id: 'A', label: 'A', stereotype: 'Human' }], useCases: [{ id: 'B', label: 'B', parentId: 'S' }], boundaries: [{ id: 'S', label: 'Shop' }],
    relationships: [{ source: 'A', target: 'B', type: 'association', arrowType: 'reversedPoint' }, { source: 'A', target: 'B', type: 'association', arrowType: 'line', label: 'x' },
      { source: 'B', target: 'A', type: 'include', arrowType: 'point' }], notes: [], jsonTables: [{ id: 'J' }] };
  assert.deepEqual(adapters.usecase.mermaid(model), { nodes: ['A=«Human» A', 'B=B', 'J=J'], groups: ['Shop'], members: ['Shop∋B'],
    edges: ['B->A:', 'A---B:x', 'B->A:«include»'], notes: [] });
});

test('a wardley link Mermaid does not draw is left out, and pipeline components are found by id', () => {
  const model = { nodes: [{ id: 'P', drawn: { text: 'P' }, x: 1, y: 1 }, { id: 'P_c', drawn: { text: 'c' }, x: 2, y: 1 }, { id: 'Q', drawn: { text: 'Q' }, x: 1, y: 1 }],
    links: [{ source: 'P_c', target: 'P' }, { source: 'P', target: 'Q' }, { source: 'P', target: 'Missing' }, { source: 'P_c', target: 'Q', drawn: { text: 'l' } }],
    pipelines: [{ nodeId: 'P', componentIds: ['P_c'] }], notes: [], annotations: [{ number: 1, drawn: { text: 'a' } }], accelerators: [], deaccelerators: [] };
  const expected = adapters.wardley.mermaid(model);
  assert.deepEqual(expected, { title: [], nodes: ['P=P', 'P_c=c', 'Q=Q'], pipelines: ['P∋P_c'], edges: ['P_c->Q:l'], notes: ['1. a'] });
  const parts = [{ kind: 'Node', id: 'P', text: 'P' }, { kind: 'Node', id: 'P_c', text: 'c' }, { kind: 'Node', id: 'Q', text: 'Q' }, { kind: 'Group', id: '', text: 'P' },
    { kind: 'Edge', text: 'l', from: 1, to: 2 }, { kind: 'Note', text: '1. a' }];
  assert.deepEqual(compare(expected, adapters.wardley.diagramma({ parts })), {});
});

test('a venn area is compared with all drawn in it; an unlabelled overlap draws nothing', () => {
  const model = { subsets: [{ sets: ['A'], size: 10 }, { sets: ['B'], size: 10, label: 'Bee' }, { sets: ['B', 'A'], size: 2 }, { sets: ['A', 'A'], size: 2 }],
    textNodes: [{ sets: ['A', 'B'], id: 't' }] };
  const expected = adapters.venn.mermaid(model);
  assert.deepEqual(expected, { title: [], areas: ['A=A', 'B=Bee', 'A,B=t'] });
  const parts = [{ kind: 'Group', id: 'A', text: 'A' }, { kind: 'Group', id: 'B', text: 'Bee' }, { kind: 'Group', id: 'A,B', text: 'A ∩ B\nt' }];
  assert.deepEqual(compare(expected, adapters.venn.diagramma({ parts })), {});
});

test('confusion draws three cynefin items and a badge for the rest', () => {
  const items = ['a', 'b', 'c', 'd'].map(label => ({ label }));
  assert.deepEqual(adapters.cynefin.mermaid({ domains: [{ name: 'confusion', items }], transitions: [] }).items,
    ['confusion∋a', 'confusion∋b', 'confusion∋c', 'confusion∋+1 more']);
});

test('info draws the version of whichever renderer draws it', () => {
  assert.deepEqual(compare(adapters.info.mermaid({}), adapters.info.diagramma({ parts: [{ kind: 'Node', text: 'v1.0.0' }] })), {});
});

test('a tree view is compared row by row under its root, a name with its description', () => {
  const model = { roots: [{ name: 'src', directory: true, children: [{ name: 'a\u0085b', directory: false, description: 'entry', children: [] }] }] };
  const expected = adapters.treeview.mermaid(model);
  assert.deepEqual(expected, { title: [], rows: ['/', '/src', '/src/a b entry'] });
  // A row without a name is its description alone.
  const unnamed = { roots: [{ name: '', children: [], description: 'entry' }] };
  assert.deepEqual(compare(adapters.treeview.mermaid(unnamed), adapters.treeview.diagramma({ parts: [{ kind: 'Group', text: '/' }, { kind: 'Node', text: '\nentry', from: 0 }] })), {});
  const parts = [{ kind: 'Group', text: '/' }, { kind: 'Group', text: 'src', from: 0 }, { kind: 'Node', text: 'a b\nentry', from: 1 }];
  assert.deepEqual(compare(expected, adapters.treeview.diagramma({ parts })), {});
  assert.deepEqual(compare(expected, adapters.treeview.diagramma({ parts: [parts[0], parts[2], parts[1]].map(part => ({ ...part, from: part.from && 2 })) })).rows, { order: true });
});

test('a JSON box deeper than collapseDepth is left out and its row shows the collapsed marker; an array of objects fans out', () => {
  let n = 0;
  const value = (type, rest, path) => ({ type, path, ast: path + '#' + n++, ...rest });
  const leaf = value('number', { text: '1' }, 'a[0].b.c');
  const b = value('object', { members: [{ key: 'c', value: leaf }] }, 'a[0].b');
  const item = value('object', { members: [{ key: 'b', value: b }] }, 'a[0]');
  const root = value('object', { members: [{ key: 'a', value: value('array', { items: [item] }, 'a') }] }, '$');
  const model = { root, folded: [], expanded: [] };
  assert.deepEqual(adapters.json.mermaid(model, { json: { collapseDepth: 1 } }), { title: [], boxes: ['$', 'a[0]'],
    rows: ['$|a: [1 item]', 'a[0]|b: {1 key} …'], links: ['$|a>a[0]'] });
  assert.deepEqual(adapters.json.mermaid(model, {}).boxes, ['$', 'a[0]', 'a[0].b']);
});

test('an event model relates frames as Mermaid 13 decides: written sources first, else the nearest box in another lane', () => {
  const frame = (id, kind, name, rest = {}) => ({ id, kind, name, sources: [], reset: false, ...rest });
  const model = { frames: [frame('1', 'ui', 'Form'), frame('2', 'cmd', 'Add'), frame('3', 'cmd', 'shop.Edit'), frame('4', 'cmd', 'Again'),
    frame('5', 'evt', 'Done', { sources: ['2', '9', '2'] }), frame('6', 'evt', 'Later', { reset: true })] };
  assert.deepEqual(adapters.eventmodeling.mermaid(model), { boxes: ['1=Form', '2=Add', '3=Edit', '4=Again', '5=Done', '6=Later'],
    relations: ['1->2', '2->3', '3->4', '2->5'] });
});

test('a ZenUML assigned call returns `name:Type`, a self call shows its assignment, an empty name returns nothing', () => {
  const call = (from, to, rest = {}) => ({ kind: 'sync', from, to, method: 'read', args: '', statements: [], ...rest });
  const model = { participants: [{ id: 'A', label: 'A', emoji: 'rocket' }], statements: [call('_STARTER_', 'A', { assignee: 'v', assigneeType: 'T', comment: '**Note**' }),
    call('A', 'A', { assignee: 'w' }), call('_STARTER_', 'A', { assignee: '' })] };
  assert.deepEqual(adapters.zenuml.mermaid(model), { participants: ['A=[rocket] A'],
    messages: ['_STARTER_->A:read()', 'A->_STARTER_:v:T', 'A->A:w = read()', '_STARTER_->A:read()'], notes: ['Note'] });
});

test('an agent flow draws a collapsed flow as a card, ends edges at it, and links only vertices', () => {
  const vertex = (id, rest = {}) => ({ id, text: id, labelType: 'text', ...rest });
  const model = {
    flows: [{ id: 'work', title: 'Work', labelType: 'string', collapsed: true }, { id: 'team', title: 'Team', labelType: 'string', collapsed: false }],
    vertices: [vertex('A', { parent: 'work', collapsedInto: 'work', link: '/hidden' }), vertex('B', { parent: 'work', collapsedInto: 'work' }),
      vertex('C', { parent: 'team', link: '/c' }), vertex('D', { text: '`a\\nb` <br//>', labelType: 'markdown' })],
    edges: [{ start: 'A', end: 'B', type: 'arrow_point', text: '' }, { start: 'A', end: 'C', type: 'arrow_point', text: '' }, { start: 'connectors', end: 'C', type: 'arrow_point', text: '' }],
    tooltips: [['A', 'hidden'], ['work', 'card'], ['team', 'frame']],
  };
  assert.deepEqual(adapters.agentflow.mermaid(model), { nodes: ['work=Work', 'C=C', 'D=`a b` <br//>'], groups: ['Team'], members: ['Team∋C'],
    edges: ['work->C:'], links: ['C=/c'], tooltips: ['work=card'] });
});
