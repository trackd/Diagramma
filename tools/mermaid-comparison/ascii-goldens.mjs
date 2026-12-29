// mermaid-ascii flowchart and ER goldens, as Mermaid 13 ships them in packages/conformance/ascii/{ascii,extended-chars,
// multibyte} and {er,er-ascii,er-v13}, with Mermaid 13's own text drawings of each input and the model they draw.
//   node ascii-goldens.mjs --record --source-root DIR
//        copies each folder's input.mmd, upstream.txt (mermaid-ascii's drawing, where the folder has one), charset, maxWidth
//        and upstream's divergence note into tests/Diagramma.Tests/Fixtures/Conformance/mermaid-ascii-flowchart-goldens.json
//        and mermaid-ascii-er-goldens.json, and adds:
//        - mermaid13: the installed mermaid13 package's text output (format 'ascii') in both charsets, with its warnings.
//          The drawing in the fixture's charset must equal the folder's reviewed expected.txt (and expected.<charset>.txt
//          the other one, where the folder has it), or recording fails;
//        - model: what the drawing says, from Mermaid's cell layout (captured with a postLayout plugin, as
//          packages/conformance/src/ascii/render.ts does): node labels, groups with their parents, and edges with their
//          ends, stroke and label; for ER, each entity's attribute rows in the columns drawn (type, name, keys, comment;
//          keys and comment only where some row fills them) and relationships with both cardinalities, whether they are
//          identifying, and their label.
// Mermaid13AsciiMeaningTests reads each drawing back into facts and compares Diagramma's drawing with Mermaid 13's; any
// difference fails.
//   It also records mermaid-ascii-text-goldens.json: the journey and timeline drawings Mermaid 13 pins as text in both charsets
//   (packages/conformance/src/{journey,timeline}/fixtures), the mindmap outlines its ascii.spec.ts pins inline, and the label
//   fixtures of all three types whose text Diagramma once drew otherwise, which Mermaid13AsciiMeaningTests compares as text.
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { reference } from './coverage.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const fixtures = [
  { file: 'mermaid-ascii-flowchart-goldens.json', groups: ['ascii', 'extended-chars', 'multibyte'],
    license: 'Ported from mermaid-ascii (github.com/AlexanderGrooff/mermaid-ascii) pkg/graph/testdata at commit 5a9df15, MIT License, ' },
  { file: 'mermaid-ascii-er-goldens.json', groups: ['er', 'er-ascii', 'er-v13'],
    license: 'er and er-ascii ported from mermaid-ascii (github.com/AlexanderGrooff/mermaid-ascii) cmd/testdata/er, MIT License, ' },
];

const option = name => { const index = process.argv.indexOf(name); return index < 0 ? undefined : process.argv[index + 1]; };
const checkout = option('--source-root');
if (!process.argv.includes('--record') || !checkout)
  throw new Error('usage: node ascii-goldens.mjs --record --source-root <mermaid checkout at ' + reference.tag + '>');

const { createMermaid } = await import('mermaid13');
const mermaid = createMermaid();
mermaid.initialize({ deterministic: true });
let captured;
await mermaid.registerPlugins([{ id: 'capture', postLayout: layout => (captured = layout) }]);
const textOf = label => label.lines.map(line => line.map(run => run.text).join('')).join('\n');

/** Mermaid 13's drawing in one charset, its warnings and the flow model, or null when Mermaid rejects the source. */
async function draw(source, charset, maxWidth) {
  const call = { format: 'ascii', config: { ascii: { charset, ...(maxWidth ? { maxWidth } : {}) } } };
  captured = undefined;
  try {
    await mermaid.prepare(source, call);
    const result = mermaid.renderSync(source, call);
    return { text: result.text, warnings: (result.warnings ?? []).map(warning => warning.code ?? String(warning)), layout: captured?.layout };
  } catch {
    return null;
  }
}

function model(layout) {
  if (layout.er)
    return entityModel(layout.er);
  const flow = layout.flow;
  const label = new Map([...flow.nodes, ...flow.groups].map(item => [item.id, textOf(item.label)]));
  return {
    nodes: flow.nodes.map(node => ({ label: label.get(node.id), ...(node.parent ? { parent: label.get(node.parent) } : {}) })),
    groups: flow.groups.map(group => ({ label: label.get(group.id), ...(group.parent ? { parent: label.get(group.parent) } : {}) })),
    edges: flow.edges.map(edge => ({
      from: label.get(edge.source), to: label.get(edge.target), start: edge.start, end: edge.end, stroke: edge.edge.stroke,
      label: textOf(edge.label),
    })),
  };
}

/** An ER drawing's model: entities with their rows, groups, and relationships. */
function entityModel(er) {
  const label = new Map([...er.entities, ...er.groups].map(item => [item.id, textOf(item.label)]));
  const parent = new Map(er.graph.nodes.filter(node => node.parent).map(node => [node.id, node.parent]));
  return {
    nodes: er.entities.map(entity => {
      const used = entity.columns.map(column => column.size > 0);
      const rows = entity.rows.map(row => row.cells.filter((_, column) => used[column]).map(textOf));
      return { label: label.get(entity.id), ...(parent.has(entity.id) ? { parent: label.get(parent.get(entity.id)) } : {}), ...(rows.length ? { rows } : {}) };
    }),
    groups: er.groups.map(group => ({ label: label.get(group.id), ...(group.parent ? { parent: label.get(group.parent) } : {}) })),
    edges: [],
    relationships: er.edges.map(edge => ({
      from: label.get(edge.source), to: label.get(edge.target), fromCardinality: edge.relationship.from.cardinality,
      toCardinality: edge.relationship.to.cardinality, identifying: edge.relationship.identifying, label: textOf(edge.label),
    })),
  };
}

const normalize = text => text?.replace(/\r/g, '').replace(/\n+$/, '');
const base = path.join(checkout, 'packages/conformance/ascii');
const divergences = new Map(JSON.parse(await readFile(path.join(base, 'ascii-divergences.json'), 'utf8'))
  .map(entry => [entry.fixture, { kind: entry.kind, reason: entry.reason }]));
for (const fixture of fixtures) {
  const goldens = [];
  for (const group of fixture.groups) {
    for (const name of (await readdir(path.join(base, group))).sort()) {
      const folder = path.join(base, group, name);
      const meta = JSON.parse(await readFile(path.join(folder, 'meta.json'), 'utf8'));
      const id = `${group}/${name}`;
      const input = await readFile(path.join(folder, 'input.mmd'), 'utf8');
      const unicode = await draw(input, 'unicode', meta.maxWidth);
      const ascii = await draw(input, 'ascii', meta.maxWidth);
      const own = meta.charset === 'ascii' ? ascii : unicode;
      const other = meta.charset === 'ascii' ? 'unicode' : 'ascii';
      for (const [file, drawn] of [['expected.txt', own], [`expected.${other}.txt`, meta.charset === 'ascii' ? unicode : ascii]]) {
        const expected = path.join(folder, file);
        if (existsSync(expected) && normalize(await readFile(expected, 'utf8')) !== normalize(drawn?.text))
          throw new Error(`${id}: the installed mermaid13 does not reproduce ${file}`);
      }
      goldens.push({
        id, source: meta.source, charset: meta.charset, ...(meta.maxWidth ? { maxWidth: meta.maxWidth } : {}),
        input,
        ...(existsSync(path.join(folder, 'upstream.txt')) ? { upstream: await readFile(path.join(folder, 'upstream.txt'), 'utf8') } : {}),
        ...(divergences.has(id) ? { divergence: divergences.get(id) } : {}),
        ...(own ? {
          mermaid13: { unicode: unicode.text, ascii: ascii.text, warnings: own.warnings },
          model: model(own.layout),
        } : {}),
      });
    }
  }
  const lines = [
    '{"reference":' + JSON.stringify(reference.tag) + ',"source":"packages/conformance/ascii/{' + fixture.groups.join(',') + '}",',
    ' "license":"' + fixture.license
      + 'Copyright (c) 2023 Alexander Grooff; split and annotated by mermaid-js/mermaid, MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. '
      + 'mermaid13 drawings and models: mermaid@13.0.0 text output (format ascii), MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. '
      + 'See THIRD_PARTY_NOTICES.md in this folder.",',
    ' "goldens":[',
    goldens.map(golden => '  ' + JSON.stringify(golden)).join(',\n'),
    ']}',
    ''];
  await writeFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance', fixture.file), lines.join('\n'));
  console.log(`${fixture.file}: ${goldens.length} goldens recorded, ${goldens.filter(golden => golden.mermaid13).length} drawn by Mermaid 13`);
}

// Mermaid 13 pins the text of more drawings (packages/conformance/src/{journey,timeline,mindmap}/ascii.spec.ts): they are compared
// as text, since Mermaid writes them row by row with no layout to choose. Journey and timeline wrap at 80 columns when
// `ascii.maxWidth` is unset (their ascii.ts: `maxWidth ?? 80`), so Diagramma draws them at 80; Diagramma always draws at a width,
// so a mindmap is drawn with `maxWidth` set to it. Each golden is checked against Mermaid's fixture files (`text`) or the text its
// spec pins inline (`pinned`); the label fixtures (no `text` or `pinned`) are the installed mermaid13's drawing, as reviewed when
// recorded.
const grandChildren = { unicode: 'The root\n└── child1\n    ├── child2\n    └── child3', ascii: 'The root\n`-- child1\n    |-- child2\n    `-- child3' };
const textGoldens = [
  { id: 'journey/legend', input: 'e2e/diagrams/journey/baseline/actors/legend.mmd', text: 'packages/conformance/src/journey/fixtures/legend', width: 80 },
  { id: 'timeline/leading-periods', input: 'e2e/diagrams/timeline/baseline/sections/leading-periods.mmd', text: 'packages/conformance/src/timeline/fixtures/leading-periods', width: 80 },
  { id: 'mindmap/adding-grand-children', input: 'e2e/diagrams/mindmap/nightly-check/adding-grand-children.mmd', pinned: grandChildren, width: 80 },
  { id: 'mindmap/repeated-cost', input: 'packages/conformance/src/mindmap/fixtures/repeated-cost.mmd',
    pinned: { unicode: 'Plan\n├── Build\n│   └── Cost\n└── Run\n    └── Cost' }, width: 80 },
  { id: 'mindmap/title-spaces', input: 'packages/conformance/src/mindmap/fixtures/title-spaces.mmd',
    pinned: { unicode: 'Alpha Beta\nGamma\nAlpha Beta\nGamma\nAlpha Beta\nGamma\nroot' }, width: 10 },
  { id: 'mindmap/title-spaces-wide', input: 'packages/conformance/src/mindmap/fixtures/title-spaces.mmd', width: 80 },
  { id: 'mindmap/list-markers-and-backticks', input: 'e2e/diagrams/mindmap/baseline/text/list-markers-and-backticks.mmd', width: 80 },
  { id: 'mindmap/html-attribute-in-quoted-label', input: 'e2e/diagrams/mindmap/nightly-check/html-attribute-in-quoted-label.mmd', width: 80 },
  { id: 'mindmap/styled-title', input: 'packages/conformance/src/ascii/fixtures/styled-labels/mindmap-title.mmd', width: 80 },
  { id: 'journey/label-syntax', input: 'e2e/diagrams/journey/nightly-check/label-syntax.mmd', width: 80 },
  { id: 'journey/label-syntax-compat', input: 'e2e/diagrams/journey/nightly-check/label-syntax-compat.mmd', width: 80 },
  { id: 'journey/markdown-strings', input: 'e2e/diagrams/journey/nightly-check/markdown-strings.mmd', width: 80 },
  { id: 'timeline/label-markup', input: 'e2e/diagrams/timeline/nightly-check/label-markup.mmd', width: 80 },
  { id: 'timeline/label-syntax', input: 'e2e/diagrams/timeline/nightly-check/label-syntax.mmd', width: 80 },
  { id: 'timeline/label-syntax-compat', input: 'e2e/diagrams/timeline/nightly-check/label-syntax-compat.mmd', width: 80 },
];
const recorded = [];
for (const golden of textGoldens) {
  const input = await readFile(path.join(checkout, golden.input), 'utf8');
  const drawn = {};
  for (const charset of ['unicode', 'ascii']) {
    const result = await draw(input, charset, golden.id.startsWith('mindmap/') ? golden.width : undefined);
    if (!result)
      throw new Error(`${golden.id}: the installed mermaid13 does not draw ${golden.input}`);
    const file = golden.text && `${golden.text}.${charset}.txt`;
    if (file && normalize(await readFile(path.join(checkout, file), 'utf8')) !== normalize(result.text))
      throw new Error(`${golden.id}: the installed mermaid13 does not reproduce ${file}`);
    if (golden.pinned?.[charset] !== undefined && golden.pinned[charset] !== result.text)
      throw new Error(`${golden.id}: the installed mermaid13 does not draw the ${charset} text its spec pins`);
    drawn[charset] = result.text;
  }
  const pinned = golden.text ? `${golden.text}.{unicode,ascii}.txt`
    : golden.pinned ? `packages/conformance/src/mindmap/ascii.spec.ts (${Object.keys(golden.pinned).join(' and ')}, inline)` : undefined;
  recorded.push({ id: golden.id, mode: 'text', source: golden.input, ...(pinned ? { golden: pinned } : {}), width: golden.width, input, mermaid13: drawn });
}
await writeFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid-ascii-text-goldens.json'), [
  '{"reference":' + JSON.stringify(reference.tag) + ',"source":"packages/conformance/src/{journey,timeline,mindmap}, e2e/diagrams/{journey,timeline,mindmap}",',
  ' "license":"Sources from e2e/diagrams and packages/conformance, drawings from packages/conformance or mermaid@13.0.0 text output (format ascii) of mermaid-js/mermaid of mermaid-js/mermaid, MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. '
    + 'See THIRD_PARTY_NOTICES.md in this folder.",',
  ' "goldens":[',
  recorded.map(golden => '  ' + JSON.stringify(golden)).join(',\n'),
  ']}',
  ''].join('\n'));
console.log(`mermaid-ascii-text-goldens.json: ${recorded.length} goldens recorded`);

// Mermaid 13 pins one class drawing as text in both charsets (packages/conformance/src/class/ascii.spec.ts, "pins the %s
// cardinalities and UML endpoints"). Its layout is Mermaid's layered placement, which Diagramma's differs from, so it is compared
// by meaning, as the flowchart and ER goldens are: one entry per charset, each with the model Mermaid drew it from (classes with their
// members, lollipop interfaces, relations with each end's marker and multiplicity, their line and label).
const classGoldens = [
  { id: 'class/cardinality-past-markers', input: 'e2e/diagrams/class-diagram/baseline/relationships/cardinality-past-markers.mmd', text: 'packages/conformance/ascii/class/cardinality-past-markers' },
];

/** A class drawing's model, from diagram-class's prepared view. */
function classModel(view) {
  const label = new Map([
    ...view.boxes.map(box => [box.layoutId, textOf(box.name.label)]),
    ...view.interfaces.map(item => [item.layoutId, textOf(item.label)]),
    ...view.groups.map(group => [group.layoutId, textOf(group.label)]),
  ]);
  return {
    nodes: view.boxes.map(box => {
      const members = box.compartments.flatMap(part => part.rows.map(row => textOf(row.label)));
      const name = box.annotation ? `«${textOf(box.annotation.label).replace(/^«|»$/g, '')}»\n${textOf(box.name.label)}` : textOf(box.name.label);
      return { label: name, ...(box.parent ? { parent: label.get(box.parent) } : {}), ...(members.length ? { members } : {}) };
    }),
    groups: view.groups.map(group => ({ label: label.get(group.layoutId), ...(group.parent ? { parent: label.get(group.parent) } : {}) })),
    edges: [],
    interfaces: view.interfaces.map(item => textOf(item.label)),
    relations: view.edges.filter(edge => edge.kind !== 'note').map(edge => ({
      from: label.get(edge.source), to: label.get(edge.target), start: edge.startMarker, end: edge.endMarker, line: edge.line,
      ...(edge.label ? { label: textOf(edge.label) } : {}),
      ...(edge.startLabel ? { startLabel: textOf(edge.startLabel) } : {}),
      ...(edge.endLabel ? { endLabel: textOf(edge.endLabel) } : {}),
    })),
  };
}

const classRecorded = [];
for (const golden of classGoldens) {
  const input = await readFile(path.join(checkout, golden.input), 'utf8');
  const drawn = {};
  for (const charset of ['unicode', 'ascii']) {
    const result = await draw(input, charset);
    const file = `${golden.text}.${charset}.txt`;
    if (!result || normalize(await readFile(path.join(checkout, file), 'utf8')) !== normalize(result.text))
      throw new Error(`${golden.id}: the installed mermaid13 does not reproduce ${file}`);
    drawn[charset] = result;
  }
  for (const charset of ['unicode', 'ascii'])
    classRecorded.push({
      id: `${golden.id}/${charset}`, mode: 'class', source: golden.input, golden: `${golden.text}.${charset}.txt`, charset, input,
      mermaid13: { unicode: drawn.unicode.text, ascii: drawn.ascii.text, warnings: drawn[charset].warnings },
      model: classModel(drawn[charset].layout.class),
    });
}
await writeFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid-ascii-class-goldens.json'), [
  '{"reference":' + JSON.stringify(reference.tag) + ',"source":"packages/conformance/ascii/class",',
  ' "license":"Sources from e2e/diagrams and drawings from packages/conformance of mermaid-js/mermaid, MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. '
    + 'See THIRD_PARTY_NOTICES.md in this folder.",',
  ' "goldens":[',
  classRecorded.map(golden => '  ' + JSON.stringify(golden)).join(',\n'),
  ']}',
  ''].join('\n'));
console.log(`mermaid-ascii-class-goldens.json: ${classRecorded.length} goldens recorded`);
