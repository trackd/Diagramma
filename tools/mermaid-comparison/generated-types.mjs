/**
 * Sources that no corpus holds, for the types the layered engine does not lay out: statements by chance from what each type's grammar
 * (upstream `packages/diagram-<type>/grammar/<type>.ebnf`) allows, from a fixed seed, compared with Mermaid 13 in acceptance, meaning
 * (meaning-corpus.mjs), drawn size, texts outside the canvas or over each other, and the marks one side draws and the other does not where
 * both have one size (size-corpus.mjs). `ruled` counts the sizes that a ruling alone changes.
 * The graph types (generated-graph-sources.mjs, named by `--type` only) are compared by the look of their boxes, lines and words (look.mjs), not by size.
 * `--text` compares the terminal text instead: refusals, the letters and digits of the labels (text-meaning.mjs), cut labels and size.
 *   node generated-types.mjs [--type a,b] [--count <per type>] [--seed <n>] [--list <failures per type>] [--shrink] [--text] [--json <file>]
 *   node generated-types.mjs --print <type> <index> [--seed <n>]
 * `--shrink` drops lines of each failing source while it still fails the same way. Needs CHROME_PATH; DIAGRAMMA_EXPORTER names a built
 * Diagramma.Exporter.dll, else it is built.
 */
import path from 'node:path';
import { writeFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';
import { random } from './generated-graphs.mjs';
import { graphs } from './generated-graph-sources.mjs';

const words = ['Orders', 'Users', 'Cache', 'Billing', 'API gateway', 'SQL', 'Queue', 'Mail', 'Search index', 'Audit', 'Report', 'Login', 'Stock', 'Web', 'Payment provider'];
const odd = ['x', 'A label long enough that it has to wrap somewhere, or run past the box it was written for', 'two<br/>lines', 'three<br>short<br />lines',
  '**bold** and _soft_', '`code` ~~gone~~', 'a &amp; b &lt;c&gt;', '#35;1 #9829; #quot;q#quot;', '宽字符標籤', 'e\u0301te\u0301 Z\u0351\u036B', '👩‍👩‍👧 family', 'שלום עולם', '  spaced   out  ',
  '100% (all)', "it's", 'a: b', 'semi; colon', 'a, b', '[x] {y}', 'Averyveryverylongwordwithoutanyplacetobreakitanywhere', '<b>html</b>', '-', '0', 'end', 'title', '\\n back\\slash', '$x$', 'a -> b', 'https://a.example/b?c=d&e=f'];
const colours = ['red', '#f96', 'rgb(200, 220, 255)', 'lightblue', '#12345680', 'transparent'];
const edges = ['0', '1', '0.5', '1000000', '0.0001', '3.14159', '12', '42', '7', '99.99', '250', '1e3', '-5'];

/** What the generators draw from: whole numbers, chances, labels without the characters a place does not allow. */
function chance(seed) {
  const next = random(seed), below = n => Math.floor(next() * n), pick = list => list[below(list.length)], p = share => next() < share;
  const label = (without = /$^/g, share = 0.3) => (p(share) ? pick(odd) : pick(words)).replace(without, '').trim() || 'x';
  return {
    below, pick, p, label, times: (from, to, make) => Array.from({ length: from + below(to - from + 1) }, (_, i) => make(i)),
    /** A label for quotes; empty now and then. */
    quoted: (empty = 0.05) => p(empty) ? '' : label(/"|^`/g), maybe: (share, make) => (share === true || share !== false && p(share)) ? make() : '',
    number: () => p(0.25) ? pick(edges) : String(1 + below(90)), positive: () => p(0.2) ? pick(edges.filter(value => !/[-e]/.test(value))) : String(1 + below(90)),
  };
}

const indent = lines => lines.map(line => '  ' + line);
/** A tree as [depth, index] rows: 1 to `most` below the root. */
const tree = (r, most, deepest = 4) => { let depth = 0; return r.times(1, most, i => [depth = i ? Math.max(0, Math.min(deepest, depth + 1 - r.below(3))) : 0, i]); };

function sequence(r) {
  const ids = r.times(2, 6, i => r.p(0.1) ? `Long name ${i}` : 'ABCDEF'[i]), id = () => r.pick(ids), text = () => r.label(/[;#]|<br ?\/?>$/g);
  const arrows = ['->>', '-->>', '->', '-->', '-x', '--x', '-)', '--)', '<<->>', '<<-->>', '-|\\', '-|/', '--|\\', '--|/', '-\\\\', '-//', '--\\\\', '--//', '/|-', '\\|-', '//-', '\\\\-', '/|--', '\\\\--'];
  const message = () => `${id()}${r.p(0.08) ? '()' : ''}${r.pick(r.p(0.7) ? arrows.slice(0, 8) : arrows)}${r.p(0.08) ? '()' : ''}${id()}:${r.p(0.05) ? '' : ' ' + text()}`;
  const participant = i => `${r.p(0.3) ? 'actor' : 'participant'} ${ids[i]}${r.maybe(0.2, () => `@{ "type": "${r.pick(['boundary', 'control', 'entity', 'database', 'collections', 'queue'])}" }`)}${r.maybe(0.4, () => ` as ${text()}`)}`;
  const statement = depth => {
    const kind = r.below(depth < 3 ? 20 : 14);
    if (kind < 8) return [message()];
    if (kind < 10) return [`Note ${r.pick([`left of ${id()}`, `right of ${id()}`, `over ${id()}`, `over ${id()},${id()}`])}: ${text()}`];
    if (kind === 10) { const a = id(), b = id(); return [`${a}->>+${b}: ${text()}`, ...r.times(0, 2, message), `${b}-->>-${a}: ${text()}`]; }
    if (kind === 11) { const a = id(); return [`activate ${a}`, message(), `deactivate ${a}`]; }
    if (kind === 12) return [r.pick(['autonumber', 'autonumber 10 5', 'autonumber off', 'autonumber 1.5 0.5', 'autonumber 0'])];
    if (kind === 13) return [r.pick([`link ${id()}: Docs @ https://a.example/x`, `links ${id()}: {"Home": "https://a.example"}`, `properties ${id()}: {"class": "x"}`])];
    if (kind === 14) { const a = `New${r.below(1000)}`; return [`create ${r.pick(['participant', 'actor'])} ${a}${r.maybe(0.4, () => ` as ${text()}`)}`, `${id()}->>${a}: ${text()}`, ...r.times(0, 2, message), ...r.p(0.6) ? [`destroy ${a}`, `${a}-x${id()}: ${text()}`] : []]; }
    const body = () => indent(r.times(r.p(0.1) ? 0 : 1, 3, () => statement(depth + 1)).flat()), head = () => r.p(0.1) ? '' : ' ' + text();
    const [open, part] = r.pick([['loop'], ['opt'], ['break'], ['alt', 'else'], ['par', 'and'], ['par_over'], ['critical', 'option'], ['rect']]);
    if (open === 'rect') return [`rect ${r.pick(colours)}`, ...body(), 'end'];
    return [open + head(), ...body(), ...part ? r.times(0, 2, () => [part + head(), ...body()]).flat() : [], 'end'];
  };
  const declared = ids.map((_, i) => i).filter(() => r.p(0.6)), boxed = r.p(0.3) ? declared.splice(0, 1 + r.below(2)) : [];
  const lead = [...boxed.length ? [`box ${r.pick(['', 'Aqua ', 'rgb(33,66,99) ', 'transparent '])}${r.label(/[;#]/g)}`, ...indent(boxed.map(participant)), 'end'] : [], ...declared.map(participant)];
  const rest = r.times(1, 9, () => statement(0)).flat();
  return ['sequenceDiagram', ...r.maybe(0.25, () => [`title: ${text()}`]), ...r.p(0.15) ? [...rest, ...lead] : [...lead, ...rest]];
}

function zenuml(r) {
  const ids = r.times(2, 5, i => ['A', 'B', 'Client', 'Service', 'OrderDB'][i]), id = () => r.pick(ids), name = () => r.pick(['get', 'save', 'find', 'process', 'x', 'aVeryLongMethodNameThatWraps']);
  const args = () => r.pick(['', 'id', 'a, b', '"text"', '1, 2.5', 'id: 5']), text = () => r.label(/[{}();"]|<[^>]*>/g);
  const statement = depth => {
    const kind = r.below(depth < 3 ? 15 : 7);
    if (kind < 2) return [`${id()}->${id()}: ${text()}`];
    if (kind < 5) return [`${r.maybe(0.3, () => r.pick(['r = ', 'Result r = ']))}${r.maybe(0.3, () => `${id()}->`)}${id()}.${name()}(${args()})`];
    if (kind === 5) return [r.pick([`return ${name()}`, `@return ${id()}->${id()}: ${text()}`, `new ${r.pick(['Thing', 'Order'])}(${args()})`])];
    if (kind === 6) return [`// ${text()}`, `${id()}.${name()}()`];
    const body = () => indent(r.times(r.p(0.08) ? 0 : 1, 3, () => statement(depth + 1)).flat());
    if (kind < 11) return [`${r.maybe(0.2, () => 'r = ')}${id()}.${name()}(${args()}) {`, ...body(), '}'];
    const [open, ...parts] = r.pick([['if(ok) {', '} else if(maybe) {', '} else {'], ['while(more) {'], ['for(each) {'], ['loop(3) {'], ['par {'], ['opt {'], ['try {', '} catch(e) {', '} finally {'], ['critical(lock) {'], ['if("a long condition") {']]);
    return [open, ...body(), ...parts.filter(() => r.p(0.6)).flatMap(part => [part, ...body()]), '}'];
  };
  const kinds = ['Actor', 'Boundary', 'Control', 'Entity', 'Database', 'Collections', 'Queue'];
  const lead = ids.filter(() => r.p(0.6)).map(value => `${r.maybe(0.4, () => `@${r.pick(kinds)} `)}${r.maybe(0.15, () => '<<stereo>> ')}${value}${r.maybe(0.3, () => ` as ${r.pick(['Alias', '"A long alias"'])}${ids.indexOf(value)}`)}${r.maybe(0.15, () => ' #0099ff')}`);
  return ['zenuml', ...r.p(0.9) ? [`title ${text()}`] : [], ...r.p(0.2) && lead.length ? ['group Backend {', ...indent(lead), '}'] : lead, ...r.times(1, 7, () => statement(0)).flat()];
}

function gantt(r) {
  let count = 0; const day = () => `2024-0${1 + r.below(3)}-${String(1 + r.below(28)).padStart(2, '0')}`, ids = [];
  const length = () => r.pick(['3d', '1w', '12h', '2.5d', '1M', '0d', '90m', '10d', '36h']);
  const task = () => {
    const known = r.p(0.7) ? [`t${count++}`] : [], start = !ids.length || r.p(0.4) ? day() : known.length || r.p(0.5) ? `after ${r.p(0.2) && ids.length > 1 ? `${ids[0]} ${ids.at(-1)}` : r.pick(ids)}` : null;
    const end = r.p(0.12) && start?.startsWith('2024-01') ? '2024-04-02' : r.p(0.06) && ids.length ? `until ${r.pick(ids)}` : length();
    ids.push(...known);
    return `${r.label(/[:#;,]/g)} :${[...['active', 'done', 'crit', 'milestone', 'vert'].filter(tag => r.p(tag === 'vert' ? 0.05 : 0.15)), ...known, ...start ? [start] : [], end].join(', ')}`;
  };
  const settings = [`axisFormat ${r.pick(['%m/%d', '%Y-%m-%d', '%b %e', 'W%W', '%H:%M'])}`, `tickInterval ${r.pick(['1week', '2day', '1month', '12hour'])}`, 'excludes weekends', 'excludes 2024-01-10, sunday', 'includes 2024-01-13',
    `todayMarker ${r.pick(['off', 'stroke-width:5px,stroke:#0f0'])}`, 'inclusiveEndDates', 'topAxis', `weekday ${r.pick(['monday', 'sunday', 'friday'])}`, 'weekend friday', `title ${r.label(/[#;]/g)}`];
  return ['gantt', 'dateFormat YYYY-MM-DD', 'todayMarker off', ...settings.filter(() => r.p(0.2)), ...r.p(0.3) ? r.times(1, 2, task) : [],
    ...r.times(1, 4, () => [`section ${r.label(/[:#;]/g)}`, ...r.times(r.p(0.1) ? 0 : 1, 5, task)]).flat(), ...ids.length && r.p(0.2) ? [`click ${r.pick(ids)} href "https://a.example/x"`] : []];
}

function timeline(r) {
  const text = () => r.label(/[:#;]/g), period = () => [`${text()}${r.times(0, 3, () => ` : ${text()}`).join('')}`, ...r.times(0, 2, () => `   : ${text()}`)];
  return [`timeline${r.pick(['', '', ' LR', ' TD'])}`, ...r.p(0.5) ? [`title ${text()}`] : [], ...r.p(0.5) ? r.times(1, 4, period).flat() : [], ...r.times(0, 4, () => [`section ${text()}`, ...indent(r.times(r.p(0.1) ? 0 : 1, 3, period).flat())]).flat(), 'Last : one'];
}

function journey(r) {
  const people = r.times(1, 6, () => r.label(/[:#;,]/g)), task = () => `${r.label(/[:#;]/g)}: ${r.p(0.1) ? r.pick(['0', '6', '-1', '2.5', '10']) : 1 + r.below(5)}${r.p(0.08) ? '' : `: ${people.filter(() => r.p(0.5)).join(', ') || people[0]}`}`;
  return ['journey', ...r.p(0.6) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.p(0.3) ? r.times(1, 2, task) : [], ...r.times(1, 5, () => [`section ${r.label(/[:#;]/g)}`, ...indent(r.times(r.p(0.1) ? 0 : 1, 4, task))]).flat()];
}

function gitgraph(r) {
  const branches = ['main'], commits = [], own = new Map([['main', 0]]); let at = 'main', n = 0;
  const type = () => r.maybe(0.25, () => ` type: ${r.pick(['NORMAL', 'REVERSE', 'HIGHLIGHT'])}`), tag = () => r.maybe(0.2, () => ` tag: "${r.quoted(0)}"`) + r.maybe(0.04, () => ' tag: "second"');
  const commit = () => { const id = r.p(0.6) ? r.p(0.2) ? `${r.quoted(0)} ${n++}` : `c${n++}` : null; own.set(at, own.get(at) + 1); if (id) commits.push([id, at]); return `commit${r.maybe(0.15, () => ` msg: "${r.quoted()}"`)}${id ? ` id: "${id}"` : ''}${type()}${tag()}`; };
  const lines = [commit()];
  for (const _ of r.times(3, 14, i => i)) {
    const kind = r.below(10), others = branches.filter(name => name !== at && own.get(name));
    if (kind < 5) lines.push(commit());
    else if (kind < 7 && branches.length < 7) { const name = r.pick(['dev', 'feature/a-long-branch-name', 'fix', 'release-1.0', 'hot', 'b_2']) + branches.length; lines.push(`branch ${r.p(0.2) ? `"${name}"` : name}${r.maybe(0.2, () => ` order: ${r.below(5)}`)}`); branches.push(name); at = name; own.set(at, 0); lines.push(commit()); }
    else if (kind < 8) { at = r.pick(branches); lines.push(`${r.pick(['checkout', 'switch'])} ${at}`); }
    else if (kind < 9 && others.length) { lines.push(`merge ${r.pick(others)}${r.maybe(0.3, () => ` id: "m${n++}"`)}${type()}${tag()}`); lines.push(commit()); }
    else { const far = commits.filter(([, branch]) => branch !== at); if (far.length) lines.push(`cherry-pick id: "${r.pick(far)[0]}"${r.maybe(0.3, () => ` tag: "${r.quoted()}"`)}`); }
  }
  return [`gitGraph${r.pick(['', '', ' LR:', ' TB:', ' BT:', ':'])}`, ...lines];
}

function kanban(r) {
  let n = 0; const text = () => r.label(/[\][(){}"]/g), box = () => r.p(0.3) ? `["${r.quoted(0)}"]` : `[${text()}]`;
  const data = () => r.maybe(0.35, () => `@{ ${[`ticket: MC-${n}`, `assigned: '${r.label(/['"]/g, 0.1)}'`, `priority: '${r.pick(['Very High', 'High', 'Low', 'Very Low', 'Other'])}'`, `label: "${r.quoted(0)}"`].filter(() => r.p(0.5)).join(', ') || 'ticket: x'} }`);
  return ['kanban', ...r.times(1, 5, () => [`  ${r.maybe(0.8, () => `col${n++}`)}${box()}`, ...r.times(0, 5, () => `    ${r.p(0.15) ? r.pick(['plain', 'Some words here']) + n++ : `${r.maybe(0.8, () => `id${n++}`)}${box()}`}${data()}`)]).flat()];
}

const pie = r => [`pie${r.maybe(0.4, () => ' showData')}`, ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.times(1, 9, i => `"${r.quoted(0.02)}${r.p(0.9) ? ' ' + i : ''}" : ${r.positive()}`)];

function xychart(r) {
  const n = 1 + r.below(12), text = () => r.p(0.6) ? `"${r.quoted(0.03)}"` : r.pick(['Sales', 'Revenue in dollars', 'x-1', 'A_b']), low = r.pick([0, 0, -50, 10]);
  const plot = () => `${r.pick(['bar', 'line'])}${r.maybe(0.35, () => ` ${text()}`)} [${r.times(n, n, () => (r.p(0.1) ? r.pick(['0', '+5', '-3.5', '.5', '1200']) : low + r.below(100)) + r.maybe(0.05, () => ' "note"')).join(', ')}]`;
  return [`xychart${r.pick(['-beta', '', ' horizontal', ' vertical'])}`, ...r.p(0.6) ? [`title ${text()}`] : [],
    ...r.p(0.8) ? [`x-axis ${r.maybe(0.4, () => text() + ' ')}${r.p(0.7) ? `[${r.times(n, n, i => r.p(0.4) ? `"${r.quoted(0)}"` : `c${i}`).join(', ')}]` : `${low} --> ${low + 100}`}`] : [],
    ...r.p(0.6) ? [`y-axis ${r.p(0.5) ? text() : ''}${r.p(0.5) ? ` ${low} --> ${low + 120}` : ''}`].filter(line => line.trim() !== 'y-axis') : [], ...r.times(1, 4, plot)];
}

function quadrant(r) {
  const text = () => r.p(0.5) ? `"${r.quoted(0)}"` : r.label(/[^\w ]/g, 0.1).replace(/^end$/, 'x'), place = () => r.p(0.15) ? r.pick(['0', '1']) : (r.below(99) / 100 + 0.01).toFixed(2);
  const styles = () => r.maybe(0.25, () => ` ${['radius: 12', 'color: #ff3300', 'stroke-color: #00ff0f', 'stroke-width: 5px'].filter(() => r.p(0.5)).join(', ') || 'radius: 3'}`);
  return ['quadrantChart', ...r.p(0.6) ? [`title ${r.label(/[#;]/g)}`] : [], ...['x-axis', 'y-axis'].filter(() => r.p(0.7)).map(axis => `${axis} ${text()}${r.maybe(0.7, () => ` --> ${r.maybe(0.9, text)}`)}`),
    ...[1, 2, 3, 4].filter(() => r.p(0.6)).map(i => `quadrant-${i} ${text()}`), ...r.times(0, 9, i => `${text()}${r.maybe(0.15, () => ':::hot')}: [${place()}, ${place()}]${styles()}`), ...r.p(0.3) ? ['classDef hot color: #109060, radius: 10'] : []];
}

function radar(r) {
  const n = r.pick([3, 4, 5, 6, 8, 1, 2]), axes = r.times(n, n, i => `a${i}`), title = () => r.maybe(0.6, () => `["${r.quoted()}"]`), values = r.times(1, 4, i => i);
  const curve = i => `c${i}${title()}{${r.p(0.5) ? axes.map(() => r.number()).join(', ') : axes.map(axis => `${axis}: ${r.positive()}`).reverse().join(', ')}}`;
  return [`radar-beta${r.maybe(0.2, () => ':')}`, ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.p(0.5) ? [`axis ${axes.map(axis => axis + title()).join(', ')}`] : axes.map(axis => `axis ${axis}${title()}`),
    ...r.p(0.3) ? [`curve ${values.map(curve).join(', ')}`] : values.map(i => `curve ${curve(i)}`), ...['showLegend false', 'showLegend true', 'ticks 3', 'max 100', 'min 1', 'graticule polygon', 'graticule circle'].filter(() => r.p(0.2))];
}

function sankey(r) {
  const cell = value => /[",]/.test(value) || r.p(0.2) ? `"${value.replaceAll('"', '""')}"` : value, names = r.times(3, 9, i => `${r.label(/[;#]/g, 0.2)}${r.p(0.3) ? '' : ' ' + i}`);
  return [r.pick(['sankey-beta', 'sankey']), ...r.times(1, 12, () => { const a = r.below(names.length - 1), b = a + 1 + r.below(names.length - a - 1); return `${cell(names[a])},${cell(names[b])},${r.positive()}`; }).flatMap(line => r.p(0.1) ? [line, ''] : [line])];
}

function treemap(r) {
  const rows = tree(r, 14, 3), css = () => r.maybe(0.15, () => ':::hot');
  return [r.pick(['treemap-beta', 'treemap']), ...r.p(0.4) ? [`title ${r.label(/[#;]/g)}`] : [], ...rows.map(([depth, i]) => { const parent = rows[i + 1]?.[0] > depth; return `${'  '.repeat(depth)}"${r.quoted(0.02)}"${parent || r.p(0.04) ? '' : `${r.pick([': ', ', ', ' : '])}${r.positive()}`}${css()}`; }), ...r.p(0.4) ? ['classDef hot fill:red,color:blue,stroke:#333'] : []];
}

const treeview = r => [r.pick(['treeView-beta', 'treeView']), ...tree(r, 14, 5).map(([depth]) => '  '.repeat(depth + 1) + (r.p(0.4) ? `"${r.quoted(0.02)}"` : r.pick(['src/', 'index.ts', 'README.md', 'a-b_c.json', 'package.json', '.gitignore', 'lib', 'Dockerfile']))
  + r.maybe(0.15, () => ` :::${r.pick(['highlight', 'hot'])}`) + r.maybe(0.1, () => ` icon(${r.pick(['folder', 'none', 'react'])})`) + r.maybe(0.2, () => ` ## ${r.label(/#/g)}`))];

function packet(r) {
  let at = 0; const field = () => { const width = r.p(0.1) ? 33 + r.below(60) : 1 + r.below(16), from = at; at += width; return `${r.p(0.4) ? `+${width}` : width === 1 && r.p(0.5) ? from : `${from}-${at - 1}`}: "${r.quoted()}"`; };
  return [r.pick(['packet-beta', 'packet']), ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.times(1, 14, field)];
}

function block(r) {
  let n = 0; const shapes = [['[', ']'], ['(', ')'], ['([', '])'], ['[[', ']]'], ['[(', ')]'], ['((', '))'], ['{', '}'], ['{{', '}}'], ['>', ']'], ['[/', '/]'], ['[\\', '\\]'], ['[/', '\\]'], ['[\\', '/]'], ['(((', ')))']], ids = [];
  const node = () => { const id = r.p(0.08) && ids.length ? r.pick(ids) : `n${n++}`; ids.push(id); if (r.p(0.1)) return `${id}<["${r.quoted(0)}"]>(${r.pick(['right', 'left', 'up', 'down', 'x', 'y', 'x, down'])})`; const [open, close] = r.pick(shapes); return id + r.maybe(0.7, () => `${open}"${r.quoted(0)}"${close}`); };
  const sized = () => node() + r.maybe(0.25, () => `:${1 + r.below(3)}`), row = () => r.times(1, 4, () => r.p(0.12) ? r.pick(['space', 'space:2']) : sized()).join(' ');
  const statement = depth => {
    const kind = r.below(10);
    if (kind < 6 || depth > 2) return [row()];
    if (kind < 8) return [`block${r.maybe(0.7, () => `:g${n++}${r.maybe(0.3, () => `["${r.quoted(0)}"]`)}${r.maybe(0.4, () => `:${1 + r.below(3)}`)}`)}`, ...r.p(0.6) ? [`  columns ${1 + r.below(4)}`] : [], ...indent(r.times(1, 3, () => statement(depth + 1)).flat()), 'end'];
    return [`${node()} ${r.pick(['-->', '---', '-.->', '==>', `-- "${r.quoted(0)}" -->`, '--x', '--o', '<-->'])} ${node()}`];
  };
  const lines = r.times(1, 6, () => statement(0)).flat(), late = r.times(0, 3, () => `${r.pick(ids.length ? ids : ['n0'])} ${r.pick(['-->', '---', `-- "${r.quoted(0)}" -->`])} ${r.pick(ids.length ? ids : ['n0'])}`);
  return [r.pick(['block-beta', 'block']), ...r.p(0.6) ? [`  columns ${r.pick([1, 2, 3, 4, 5, 'auto'])}`] : [], ...lines, ...late, ...ids.length && r.p(0.3) ? [`style ${r.pick(ids)} fill:#f96,stroke:#333,stroke-width:4px`] : [], ...ids.length && r.p(0.3) ? ['classDef hot fill:#faa,color:#00f', `class ${r.pick(ids)} hot`] : []];
}

function c4(r) {
  const kind = r.pick(['Context', 'Container', 'Component', 'Dynamic', 'Deployment']), ids = []; let n = 0; const text = (empty = 0.05) => `"${r.quoted(empty)}"`;
  const element = () => {
    const id = `e${n++}`, name = r.pick(['Person', 'Person_Ext', 'System', 'SystemDb', 'SystemQueue', 'System_Ext', 'SystemDb_Ext', 'SystemQueue_Ext', 'Container', 'ContainerDb', 'ContainerQueue', 'Container_Ext', 'ContainerDb_Ext', 'Component', 'ComponentDb', 'ComponentQueue_Ext']);
    ids.push(id);
    return `${name}(${id}, ${text(0)}${/^C/.test(name) ? r.maybe(0.7, () => `, ${text()}`) : ''}${r.maybe(0.6, () => `, ${text()}`)}${r.maybe(0.1, () => ', $tags="v1"')}${r.maybe(0.1, () => ', $link="https://a.example"')})`;
  };
  const group = depth => [`${r.pick(kind === 'Deployment' ? ['Deployment_Node', 'Node', 'Node_L', 'Node_R'] : ['Boundary', 'Enterprise_Boundary', 'System_Boundary', 'Container_Boundary'])}(g${n++}, ${text(0)}${r.maybe(0.3, () => `, ${text(0)}`)}) {`,
    ...r.p(0.15) ? ['  direction LR'] : [], `  ${element()}`, ...indent(r.times(0, 3, () => depth < 2 && r.p(0.3) ? group(depth + 1) : [element()]).flat()), '}'];
  const body = r.times(1, 6, () => r.p(0.35) ? group(0) : [element()]).flat(), id = () => r.pick(ids);
  const relation = i => r.p(0.1) ? `RelIndex(${i + 1}, ${id()}, ${id()}, ${text(0)})` : `${r.pick(['Rel', 'Rel', 'BiRel', 'Rel_U', 'Rel_Down', 'Rel_L', 'Rel_R', 'Rel_Back'])}(${id()}, ${id()}, ${text(0)}${r.maybe(0.5, () => `, ${text()}`)}${r.maybe(0.1, () => `, ${text()}`)})`;
  return [`C4${kind}`, ...r.p(0.6) ? [`title ${r.label(/[#;]/g)}`] : [], ...body, ...r.times(0, 6, relation), ...r.p(0.2) ? [`UpdateElementStyle(${id()}, $fontColor="red", $bgColor="grey", $borderColor="red")`] : [],
    ...r.p(0.2) ? [`UpdateRelStyle(${id()}, ${id()}, $textColor="blue", $lineColor="blue", $offsetX="5", $offsetY="-10")`] : [], ...r.p(0.2) ? [`UpdateLayoutConfig($c4ShapeInRow="${1 + r.below(4)}", $c4BoundaryInRow="${1 + r.below(3)}")`] : []];
}

function c4beta(r) {
  const ids = []; let n = 0; const text = () => `"${r.quoted(0)}"`;
  const element = depth => {
    const id = `e${n++}`, kind = r.pick(['person', 'softwareSystem', 'container', 'component', 'group', 'deploymentNode', 'infrastructureNode']), inner = kind !== 'person' && depth < 3 && r.p(kind === 'group' ? 0.9 : 0.3); ids.push(id);
    const head = `${kind} ${id} ${text()}${r.maybe(0.6, () => ' ' + text() + r.maybe(0.5, () => ' ' + text()))}${r.maybe(0.15, () => ' :::tag')}`;
    return inner ? [`${head} {`, ...indent(r.times(1, 3, () => element(depth + 1)).flat()), '}'] : [head];
  };
  const body = r.times(1, 5, () => element(0)).flat(), id = () => r.pick(ids);
  return [`c4-beta${r.pick(['', ' context', ' container', ' component', ' dynamic', ' deployment'])}`, ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.p(0.2) ? [`direction ${r.pick(['TB', 'BT', 'LR', 'RL'])}`] : [], ...r.p(0.2) ? ['legend on'] : [], ...body,
    ...r.times(0, 6, i => `${r.maybe(0.1, () => `${i + 1}: `)}${id()} ${r.pick(['-->', '-->', '<--', '<-->', '---'])} ${id()}${r.maybe(0.8, () => ` : ${text()}${r.maybe(0.3, () => ' ' + text())}`)}`), ...r.p(0.2) ? [`style ${id()} fill: #fee, stroke: red`] : []];
}

function mindmap(r) {
  const shapes = [['[', ']'], ['(', ')'], ['((', '))'], ['))', '(('], [')', '('], ['{{', '}}']], text = () => r.label(/[\][(){}"]/g);
  const node = i => r.p(0.4) ? text() : `n${i}${(([open, close]) => open + (r.p(0.4) ? `"${r.quoted(0)}"` : text()) + close)(r.pick(shapes))}`;
  return ['mindmap', ...[[0, 0], ...tree(r, 16, 4).map(([depth, i]) => [depth + 1, i + 1])].flatMap(([depth, i]) => ['  '.repeat(depth + 1) + node(i), ...r.p(0.08) ? ['  '.repeat(depth + 2) + '::icon(fa fa-book)'] : [], ...r.p(0.08) ? ['  '.repeat(depth + 2) + ':::urgent large'] : []])];
}

const ishikawa = r => [r.pick(['ishikawa-beta', 'ishikawa']), '  ' + r.label(), ...tree(r, 14, 3).map(([depth]) => '  '.repeat(depth + 1) + r.label())];

function venn(r) {
  const sets = r.times(1, 4, i => 'ABCD'[i]), pairs = sets.flatMap((a, i) => sets.slice(i + 1).map(b => [a, b])), name = () => r.maybe(0.6, () => `["${r.quoted(0)}"]`);
  const lines = [...sets.map(id => `set ${id}${name()}${r.maybe(0.4, () => `: ${10 + r.below(30)}`)}`), ...pairs.filter(() => r.p(0.7)).map(([a, b]) => `union ${a},${b}${name()}${r.maybe(0.4, () => `: ${1 + r.below(9)}`)}`), ...sets.length > 2 && r.p(0.4) ? [`union ${sets.slice(0, 3).join(',')}${name()}`] : []];
  return ['venn-beta', ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...lines.flatMap(line => r.p(0.2) ? [line, `  text t${r.below(99)}${name()}`] : [line]), ...r.p(0.2) ? [`text ${r.pick(sets)} own["${r.quoted(0)}"]`] : [], ...r.p(0.25) ? [`style ${r.pick(sets)} fill:#ff6b6b, stroke:#333, color:blue`] : []];
}

function wardley(r) {
  const at = () => `[${(r.below(99) / 100 + 0.01).toFixed(2)}, ${r.p(0.1) ? r.pick(['0.0', '1.0']) : (r.below(99) / 100 + 0.01).toFixed(2)}]`, name = i => r.p(0.4) ? `"${r.quoted(0)} ${i}"` : `${r.pick(words)} ${'abcdefgh'[i]}`, names = r.times(2, 8, name), id = () => r.pick(names);
  const offset = () => r.maybe(0.2, () => ` label [${r.below(40) - 20}, ${r.below(40) - 20}]`);
  return ['wardley-beta', ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...r.p(0.15) ? ['size [900, 500]'] : [], ...r.p(0.25) ? [`evolution ${r.pick(['Novel -> Emerging -> Good -> Best', 'Genesis / Concept -> Custom -> Product -> Commodity', 'A@0.2 -> B@0.5 -> C@1.0'])}`] : [],
    ...names.map((value, i) => i === 0 && r.p(0.6) ? `anchor ${value} ${at()}` : `component ${value} ${at()}${offset()}${r.maybe(0.2, () => ` (${r.pick(['build', 'buy', 'outsource', 'market'])})`)}${r.maybe(0.15, () => r.pick([' inertia', ' (inertia)']))}`),
    ...r.times(0, 8, () => `${id()} ${r.pick(['->', '->', '-->', '-.->', '+>', '+<', '+<>'])} ${id()}${r.maybe(0.2, () => `; ${r.label(/[;"#]/g)}`)}`), ...r.p(0.3) ? [`evolve ${id()} 0.${1 + r.below(9)}`] : [],
    ...r.p(0.25) ? [`pipeline ${id()} {`, ...r.times(1, 3, i => `  component "Part ${i}" [0.${1 + r.below(9)}]${offset()}`), '}'] : [], ...r.p(0.25) ? [`note "${r.quoted(0)}" ${at()}`] : [], ...r.p(0.25) ? [`annotations ${at()}`, ...r.times(1, 3, i => `annotation ${i + 1},${at()} "${r.quoted(0)}"`)] : [],
    ...r.p(0.15) ? [`accelerator "${r.quoted(0)}" ${at()}`] : [], ...r.p(0.15) ? [`deaccelerator "${r.quoted(0)}" ${at()}`] : []];
}

function cynefin(r) {
  const domains = ['complex', 'complicated', 'clear', 'chaotic', 'confusion'];
  return [`cynefin-beta${r.maybe(0.2, () => ':')}`, ...r.p(0.5) ? [`title ${r.label(/[#;]/g)}`] : [], ...domains.filter(() => r.p(0.8)).flatMap(name => [name, ...r.times(0, 5, () => `  "${r.quoted()}"`)]), ...r.times(0, 5, () => `${r.pick(domains)} --> ${r.pick(domains)}${r.maybe(0.6, () => ` : "${r.quoted()}"`)}`)];
}

function railroad(r) {
  const names = ['expr', 'term', 'digit', 'a_long_rule_name'].slice(0, 1 + r.below(4)), kind = r.below(4), join = (list, by) => list.join(by), quote = () => `"${r.label(/["\\]/g)}"`;
  const make = depth => {
    const leaf = depth > 3 || r.p(0.4), inner = () => make(depth + 1), some = () => r.times(1, 4, inner), one = r.pick(names);
    if (kind === 0) return leaf ? `${r.pick(['terminal', 'nonterminal', 'special'])}(${quote()})` : r.pick([() => `sequence(${join(some(), ', ')})`, () => `choice(${join(some(), ', ')})`, () => `optional(${inner()})`, () => `oneOrMore(${inner()})`, () => `zeroOrMore(${inner()})`])();
    if (kind === 1) return leaf ? r.p(0.15) ? `? ${r.label(/\?/g)} ?` : r.p(0.5) ? quote() : one : r.pick([() => `(${join(some(), ' | ')})`, () => `[ ${inner()} ]`, () => `{ ${inner()} }`, () => join(some(), ', '), () => `(${join(some(), ' | ')})${r.pick(['*', '+', '?'])}`, () => `${one} - ${quote()}`])();
    if (kind === 2) return leaf ? r.p(0.25) ? r.pick(['%x41', '%x30-39', '%d13.10']) : r.p(0.5) ? quote() : one.replaceAll('_', '-') : r.pick([() => `(${join(some(), ' / ')})`, () => `[ ${inner()} ]`, () => `${r.pick(['*', '1*', '2*4', '3', '*5'])}(${inner()})`, () => join(some(), ' ')])();
    return leaf ? r.p(0.1) ? '.' : r.p(0.5) ? quote() : one : r.pick([() => `(${join(some(), ' / ')})`, () => `${r.pick(['&', '!'])}(${inner()})`, () => `(${inner()})${r.pick(['*', '+', '?'])}`, () => join(some(), ' ')])();
  };
  return [['railroad-beta', 'railroad-ebnf-beta', 'railroad-abnf-beta', 'railroad-peg-beta'][kind], ...r.p(0.4) ? [`title "${r.quoted(0)}"`] : [], ...names.map(name => `${kind === 2 ? name.replaceAll('_', '-') : name} ${['=', r.p(0.5) ? '=' : '::=', '=', '<-'][kind]} ${make(0)} ;`)];
}

function eventmodeling(r) {
  const kinds = ['ui', 'pcr', 'processor', 'cmd', 'command', 'rmo', 'readmodel', 'evt', 'event'], name = () => r.maybe(0.2, () => `${r.pick(['Shop', 'Stock'])}.`) + r.pick(['Cart', 'AddItem', 'ItemAdded', 'CheckoutTheWholeOrder', 'X']), frames = [];
  const frame = i => { const id = String(i + 1).padStart(2, '0'), line = `${r.p(0.1) ? 'rf' : r.pick(['tf', 'timeframe'])} ${id} ${r.pick(kinds)} ${name()}${frames.length ? r.times(0, r.p(0.3) ? 2 : 0, () => ` ->> ${r.pick(frames)}`).join('') : ''}${r.maybe(0.1, () => ' [[Info]]')}${r.maybe(0.2, () => ` ${r.maybe(0.4, () => '`json`')}{ id: ${i}, name: "${r.label(/[{}"]/g)}" }`)}`; frames.push(id); return line; };
  return [`eventmodeling${r.maybe(0.4, () => ` title ${r.label(/[#;]/g)}`)}`, ...r.times(1, 9, frame), ...r.p(0.3) ? ['data Info {', '  a: 1', '  b: two', '}'] : [], ...r.p(0.25) ? [`note ${r.pick(frames)} {`, `  ${r.label(/[{}]/g)}`, '}'] : [], ...r.p(0.2) ? [`entity ${name()}`] : [],
    ...r.p(0.2) ? [`gwt ${r.pick(frames)}`, '  given', '    evt CartOpened', ...r.p(0.5) ? ['  when', '    cmd AddItem'] : [], '  then', '    evt ItemAdded'] : []];
}

const value = (r, depth) => depth < 3 && r.p(0.55 - depth * 0.1) ? r.p(0.6) ? Object.fromEntries(r.times(0, 5, i => [r.p(0.15) ? r.label() : `key${i}`, value(r, depth + 1)])) : r.times(0, 4, () => value(r, depth + 1))
  : r.pick([() => r.label(), () => r.below(1000), () => -1.5e10, () => true, () => null, () => '', () => 0.1 + r.below(9)])();
const json = r => ['json', ...JSON.stringify(r.p(0.8) ? { root: value(r, 0), second: value(r, 1) } : value(r, 0), null, r.pick([0, 2, 4])).split('\n')];

function yaml(r) {
  const plain = () => r.pick([() => r.label(/[:#&*!|>%@`"'{}[\],\\-]/g).replace(/^\s*$/, 'x'), () => JSON.stringify(r.label()), () => `'${r.label(/'/g)}'`, () => r.below(100), () => 'true', () => '~', () => '[a, b, 3]', () => '{ x: 1, y: [2] }'])();
  const map = depth => r.times(1, 4, i => { const kind = depth < 3 ? r.below(8) : 7; return kind < 2 ? [`k${i}:`, ...indent(map(depth + 1))] : kind === 2 ? [`k${i}:`, ...r.times(1, 3, () => `  - ${plain()}`)] : kind === 3 ? [`k${i}:`, ...r.times(1, 2, j => [`  - name: n${j}`, `    size: ${plain()}`]).flat()] : kind === 4 ? [`k${i}: ${r.pick(['|', '>', '|-'])}`, '  first line', '  second line'] : [`k${i}: ${plain()}${r.maybe(0.1, () => ' # why')}`]; }).flat();
  return ['yaml', ...map(0)];
}

/** Each type's generator, the corpus module its source belongs to, and where accessibility lines may stand (`any`, right after the `head`er, or nowhere). */
const written = {
  sequence: [sequence, 'sequence', 'any'], zenuml: [zenuml, 'zenuml'], gantt: [gantt, 'gantt', 'any'], timeline: [timeline, 'timeline', 'any'], journey: [journey, 'journey', 'any'], gitgraph: [gitgraph, 'gitgraph', 'any'],
  kanban: [kanban, 'kanban', 'head'], pie: [pie, 'pie', 'any'], xychart: [xychart, 'xychart', 'any'], quadrant: [quadrant, 'quadrant', 'any'], radar: [radar, 'radar', 'any'], sankey: [sankey, 'sankey'], treemap: [treemap, 'treemap', 'any'],
  treeview: [treeview, 'treeview', 'head'], packet: [packet, 'packet', 'any'], block: [block, 'block'], c4: [c4, 'c4', 'head'], 'c4-beta': [c4beta, 'c4', 'any'], mindmap: [mindmap, 'mindmap'], ishikawa: [ishikawa, 'ishikawa'], venn: [venn, 'venn'],
  wardley: [wardley, 'wardley', 'head'], cynefin: [cynefin, 'cynefin', 'head'], railroad: [railroad, 'railroad', 'head'], eventmodeling: [eventmodeling, 'eventmodeling'], json: [json, 'json'], yaml: [yaml, 'json'],
};
export const generatedTypeNames = Object.keys(written), generatedGraphNames = Object.keys(graphs);
Object.assign(written, graphs);
const typeIndex = type => generatedTypeNames.includes(type) ? generatedTypeNames.indexOf(type) : 100 + generatedGraphNames.indexOf(type);

function source(type, seed) {
  const r = chance(seed), [make, module, access] = written[type], lines = make(r), depth = new Map([[0, 1]]), data = module === 'json';
  // Accessibility lines, comments, blank lines and directives between the statements: never inside a brace's own lines.
  const open = []; let braces = 0;
  lines.forEach((line, i) => { if (i && !braces) open.push(i); braces += (line.match(/[{]\s*$/g) ?? []).length - (/^\s*\}/.test(line) ? 1 : 0); });
  const put = (share, text, head = false) => { if (r.p(share)) depth.set(head ? 1 : open.length ? r.pick(open) : 1, text); };
  if (access) { put(0.12, [`accTitle: ${r.label(/[#;]/g)}`], access === 'head'); put(0.1, r.p(0.5) ? ['accDescr {', '  First line', '  second line', '}'] : [`accDescr: ${r.label(/[#;]/g)}`], access === 'head'); }
  if (!data) { put(0.15, ['%% a comment: with [odd] "text"']); put(0.12, ['']); put(0.06, [r.pick(['%%{init: {"theme": "forest"}}%%', "%%{init: {'theme': 'dark'}}%%"])]); }
  const body = lines.flatMap((line, i) => Array.isArray(depth.get(i)) ? [...depth.get(i), line] : [line]);
  return [...!data && r.p(0.1) ? ['---', `title: ${r.pick(words)}`, ...r.p(0.4) ? ['config:', `  theme: ${r.pick(['neutral', 'base', 'dark'])}`] : [], '---'] : [], ...body].join('\n').replaceAll('$x$', graphs[type] ? 'x$' : '$x$') + '\n';
}

/** The first `count` sources of each type, `{ type, module, id, source }` as a case of the conformance corpus. */
export const generatedTypeCases = (count = 40, seed = 13, only = generatedTypeNames) => only.flatMap(type => Array.from({ length: count }, (_, i) =>
  ({ type, module: written[type][1], id: `generated/${type} ${i}`, source: source(type, (seed * 1009 + typeIndex(type)) * 100_003 + i) })));

/** The kinds of the conformance corpus in one word each. */
const verdicts = { crash: 'crash', 'rejects-valid': 'refused', 'no-scene': 'refused', 'accepts-invalid': 'extra' };

// What the rulings of docs/internal/support-matrix.md (deliberate-differences.json) change in a drawing's size: the ruling, and the source without
// what it is about. A size that differs is a ruling's when it no longer does so in the source without it.
const untitled = source => source.replace(/^(---\n(?:(?!---)[^\n]*\n)*?)title:[^\n]*\n/, '$1').replace(/^---\n---\n/, '');
const shorter = source => source.replaceAll('Averyveryverylongwordwithoutanyplacetobreakitanywhere', 'Long').replaceAll('https://a.example/b?c=d&e=f', 'Link')
  .replaceAll('A label long enough that it has to wrap somewhere, or run past the box it was written for', 'Long label');
// A block diagram's links, with the blocks at their ends left where they stand.
const link = /\s+(?:(?:<|x|o)?(?:--|==|-\.)\s+"[^"]*"\s+(?:[-=.]*[-=.](?:>|x|o)?)|(?:<|x|o)?(?:--+|==+|-\.+-|~~~+)[->xo]?)\s+/g;
// Slanted blocks, hexagons and flags, whose sides cross in a tall row, as plain ones.
const upright = source => source.replace(/\[[\/\\]("[^"]*")[\/\\]\]|\{\{("[^"]*")\}\}|>("[^"]*")\]/g, (_, ...labels) => '[' + (labels[0] ?? labels[1] ?? labels[2]) + ']');
const edgeless = source => source.replace(/^(?!\s*(?:style|class|%%)).*$/gm, line => line.replace(link, ' '));
// Block arrows to sides across a corner, or to three, as the four-way arrow whose outline they have; and composites whose title is no wider than what they hold.
const pointed = source => source.replace(/\]>\(([^)]*)\)/g, (arrow, sides) => {
  const across = /x|left|right/.test(sides), along = /y|up|down/.test(sides);
  return across && along ? ']>(x, y)' : arrow;
});
const narrow = source => source.replace(/^(\s*block:\w+)\["[^"]*"\]/gm, '$1["x"]');
// Commits with short names, which reach no other lane.
const renamed = source => { const names = new Map(); return source.replace(/\bid: "([^"]*)"/g, (_, id) => `id: "${names.get(id) ?? names.set(id, 'k' + names.size).get(id)}"`); };
const lengthy = source => source.replace(/^.*(?:, 0d|until t\d+)$/gm, '');
// A section of markers alone, its markers as tasks, without the sections that have neither.
const rowed = source => source.split(/^(?=section )/m).flatMap((part, i) => !i || part.split('\n').some(line => /^(?!section |%%|click ).+ :/.test(line) && !/:.*\bvert\b/.test(line)) ? [part]
  : /:.*\bvert\b/.test(part) ? [part.replace(/(:.*)\bvert, ?/g, '$1')] : []).join('')
  .replace(/^(?:section .*|.*)<br.*$/gm, line => line.replace(/<br ?\/?>/g, ' '));
// A tree view's descriptions without tags and line breaks.
const described = source => source.replace(/ ## .*$/gm, about => about.replace(/<br ?\/?>|\\n ?/g, ' ').replace(/<[^>]*>/g, '').replace(/ {2,}/g, ' '));
// A row that no tile shows: a leaf without a value, or with next to none beside the others.
const tiled = (share = 60) => source => {
  const deep = line => /^\s*/.exec(line)[0].length, row = line => /^\s*"/.test(line), value = line => Number(/"\s*[:,]\s*(-?[\d.]+(?:e\d+)?)/.exec(line)?.[1] ?? 0);
  let lines = source.split('\n').filter(line => line.trim() && !/^\s*%%/.test(line));
  const least = Math.max(...lines.filter(row).map(value)) / share;
  for (let before = -1; before !== lines.length;) {
    before = lines.length;
    lines = lines.filter((line, i, all) => !row(line) || value(line) > least || (i + 1 < all.length && row(all[i + 1]) && deep(all[i + 1]) > deep(line)));
  }
  return lines.join('\n') + '\n';
};
const oneLineTitle = source => source.replace(/^\s*title:? .*$/gm, line => line.replace(/<br ?\/?>|\\n/g, ' '));
const rulings = {
  treeview: [['breaks in a description', source => source.replace(/<br ?\/?>/g, ' ')]], journey: [['whole names in the legend', shorter]],
  cynefin: [['long items wrap', shorter]],
  c4: [['room for each line of the title', oneLineTitle], ['a loop inside its boundary', source => source.replace(/^\s*(?:Bi)?Rel\w*\((?:\d+, *)?(\w+), \1,.*\n/gm, '')]],
  sequence: [['room for the label of a destroying message', source => source.replace(/^\s*destroy .*\n/gm, '')], ['title inside its box', source => source.replace(/^(\s*box ).*$/gm, '$1Aqua')], ['box around a participant that already stood', source => source.replace(/^\s*box .*\n([\s\S]*?)^\s*end\s*\n/gm, '$1')], ['circle that starts no activation', source => source.replaceAll('()', '')]],
  railroad: [['repetition counts', source => /^railroad-abnf/m.test(source) ? source.replace(/(?<=[\s(/[])(\d*\*\d+|\d+)(?=[("%a-z[])/g, (_, count) => /^0?\*/.test(count) ? '*' : '1*') : source]],
  gantt: [['tasks without a length', lengthy], ['sections with markers alone, tall section names', rowed], ['marker names on rows of their own', source => source.replace(/^.*:.*\bvert\b.*$/gm, '')]], treemap: [['rows without a tile', tiled()], ['rows with a tile too small to draw', tiled(12)], ['nothing to draw', source => /"[^"]*"\s*[:,]\s*[\d.]*[1-9]/.test(source) ? source : source.replace(/^treemap.*$/m, all => all + '\n"x": 1')]],
  wardley: [['a text at the edge of the canvas', shorter]], json: [['empty documents and texts', source => source.replace(/""/g, '"x"').replace(/^json\n(?:\[\]|\{\})\s*$/, 'json\n"x"\n')]],
  zenuml: [['a participant made twice', source => { const made = new Set(); return source.replace(/\bnew (\w+)/g, (all, name) => { const again = made.has(name); made.add(name); return again ? `${name}.again` : all; }); }], ['no title', source => /^title /m.test(source) ? source : source.replace(/^zenuml\n/m, 'zenuml\ntitle T\n')], ['blanks behind commas', source => source.replace(/, +/g, ',')], ['entities measured as drawn', source => source.replace(/&#?\w+;?|#\w+;/g, 'x')], ['room for the stereotype', source => source.replace(/<<[^>\n]*>> ?/g, '')], ['comment inside its frame', source => source.replace(/^(\s*\/\/ ).*$/gm, '$1c')], ['room for each line of a message or title', source => source.replace(/<br ?\/?>|\\n/g, ' ')]],
  kanban: [['front-matter title', untitled], ['whole words in a column', shorter]], block: [['front-matter title', untitled], ['arrows across a corner', pointed], ['titles beside their padding', narrow], ['edges around the blocks', edgeless], ['slanted blocks in tall rows', upright], ['composites that hold their wide blocks', source => source.replace(/(?<=\S):\d+(?=\s|$)/gm, '')]],
  mindmap: [['front-matter title', untitled]], 'c4-beta': [['front-matter title', untitled], ['room for each line of the title', oneLineTitle]], sankey: [['front-matter title', untitled]],
  gitgraph: [['ids clear of the lanes', renamed], ['tags along their lane', source => source.replace(/ tag: "[^"]*"/g, '').replace(/^\s*cherry-pick .*$/gm, line => line + ' tag: ""')]], packet: [['legend of cut labels', source => shorter(source).replace(/"[^"]*"/g, '"x"')]],
  treeview: [['tags and line breaks in a description', described]],
  xychart: [['long labels wrap', source => shorter(source).replace(/"[^"]{8,}"/g, '"x"')], ['labels of points inside the canvas', source => source.replace(/^(\s*(?:line|bar) .*\[)(.*)\]/gm, (_, head, values) => head + values.replace(/ "[^"]*"/g, '') + ']')]],
};

// What only Diagramma reads of the graph types, by a ruling: its name, and the source as Mermaid 13 reads it, with the same meaning.
const headless = source => source.split('\n').flatMap(line => {
  if (!/^\s*(?:classDef|style) .*-/.test(line)) return [line];
  const [, head, styles] = /^(\s*(?:classDef|style) \S+ )(.*)$/.exec(line), kept = styles.split(',').filter(style => !/^\s*\w+-/.test(style));
  return kept.length ? [head + kept.join()] : [];
}).join('\n');
const accessLast = source => {
  const lines = [], access = /^\s*(?:accTitle|accDescr)\s*(?::.*|\{[^}]*\})\n/gm;
  return source.replace(access, line => (lines.push(line), '')) + lines.join('');
};
const inMarkdown = ['code in a Markdown string', source => source.replace(/"`(?:[^"]*?)`"/g, text => '"`' + text.slice(2, -2).replaceAll('`', '') + '`"')];
const oneLiner = ['a `;` for a line break', source => source.replace(/;([ \t]*direction \w\w)(?:;|(?=\n))/g, '\n$1\n').replace(/^((?:flowchart|graph|swimlane)(?:-\w+)?);/m, '$1\n')];
const coloured = ['a `;` behind a colour in a style', source => source.replace(/^(.*(?:style|classDef).*:\S*#.*);/gmi,
  line => line.replace(/"[^"]*"|\[[^\]]*\]|\|[^|]*\||(?<!#(?:\d{1,5}|quot)|&\w+);/g, part => part === ';' ? '\n' : part))];
const circled = ['a circle that holds `-`', source => source.replaceAll('((-))', '(("-"))')];
const read = {
  flowchart: [inMarkdown, oneLiner, coloured, circled], swimlane: [inMarkdown, oneLiner, coloured, circled],
  class: [['a property with a `-`', headless]], usecase: [['accessibility lines in a boundary', accessLast]],
};
// What Diagramma draws of a graph type and Mermaid 13 leaves out, by a ruling: its name, and the source in which Mermaid draws it too.
const seen = {
  state: [['every `:::class` counts', source => {
    const lines = [], bare = source.replace(/([\p{L}\w-]+):::([\w-]+)/gu, (_, id, name) => (lines.push(`class ${id} ${name}\n`), id));
    return bare + lines.join('');
  }]],
};

/** Marks each case only Diagramma reads as `ruled` when Mermaid reads the source without what its rulings are about, and it means there what ours means. */
async function readRuled(entries, judge, compareMeaning) {
  const plain = [];
  for (const entry of entries) {
    let source = entry.source;
    for (const [name, without] of read[entry.type] ?? []) {
      const next = without(source);
      if (next === source) continue;
      source = next;
      const verdict = await judge(source);
      if (!verdict.accepted || verdict.rendered === false) continue;
      plain.push({ entry, name, source });
      break;
    }
  }
  const means = new Map((await compareMeaning(plain.map(({ entry, source }) => ({ id: entry.id, module: entry.module, source, written: entry.source })))).map(result => [result.id, result.differences]));
  for (const { entry, name } of plain) if (!Object.keys(means.get(entry.id) ?? { none: 1 }).length) [entry.accept, entry.ruled] = ['ruled', name];
}

/** Names the ruling (`ruled`) of each case whose size differs by rulings alone, tried one after the other and kept together. */
async function nameRulings(entries, compareDrawn) {
  let open = entries.map(entry => ({ entry, source: entry.source, names: [] }));
  for (let step = 0; open.length; step++) {
    open = open.filter(({ entry }) => rulings[entry.type]?.[step]).map(item => {
      const [name, without] = rulings[item.entry.type][step], source = without(item.source);
      return source === item.source ? { ...item, tried: false } : { ...item, source, names: [...item.names, name], tried: true };
    });
    const drawn = new Map((await compareDrawn(open.filter(item => item.tried).map(({ entry, source }) => ({ id: entry.id, module: entry.module, source })))).map(result => [result.id, result]));
    open = open.filter(item => {
      if (drawn.get(item.entry.id)?.grade !== 'same') return true;
      item.entry.ruled = item.names.at(-1);
      return false;
    });
  }
}

/**
 * What each case comes to: `accept` (`same`, `refused` or `crash` by ours alone, `extra` when only ours accepts), `differences` in meaning,
 * the `grade` of the size, and the texts of ours that lie `outside` the canvas or `over` another where Mermaid's do not.
 */
export async function compareTypes(cases) {
  const { judge, kind, runDiagramma } = await import('./conformance-corpus.mjs'), { compareMeaning } = await import('./meaning-corpus.mjs'), { compareDrawn } = await import('./size-corpus.mjs');
  const drawn = await runDiagramma(cases), results = [];
  for (const entry of cases) {
    const verdict = await judge(entry.source), ours = drawn.get(entry.id), theirs = verdict.accepted && verdict.rendered !== false;
    results.push({ ...entry, theirs, verdict, accept: verdicts[kind(verdict.accepted, ours, verdict.rendered !== false)] ?? 'same', errors: ours.crash ? [ours.crash] : ours.errors });
  }
  await readRuled(results.filter(entry => entry.accept === 'extra'), judge, compareMeaning);
  const both = results.filter(entry => entry.accept === 'same' && entry.theirs), at = list => new Map(list.map(entry => [entry.id, entry]));
  const meaning = at(await compareMeaning(both)), sizes = at(await compareDrawn(both.filter(entry => !graphs[entry.type]), { marks: true }));
  await addLooks(both.filter(entry => graphs[entry.type]));
  for (const entry of both) {
    entry.differences = meaning.get(entry.id)?.differences;
    // A subgraph in a lane frames boxes of the lane that lie between its own, in Mermaid's drawing too: a member is what the frame holds.
    if (entry.type === 'swimlane' && entry.look && !entry.look.held) delete entry.differences.members;
    const size = sizes.get(entry.id);
    if (size) Object.assign(entry, { grade: size.grade, size: [size.theirs, size.ours], outside: size.outside, over: size.over, outsideTheirs: size.outsideTheirs, overTheirs: size.overTheirs, lost: size.lost, added: size.added, colours: size.colours });
  }
  await nameRulings(both.filter(entry => entry.grade && entry.grade !== 'same'), compareDrawn);
  return results;
}

/** What boxes, lines and words look like on each side (look.mjs), for the types whose places and sizes are not compared: `look` holds the differences. */
async function addLooks(entries) {
  if (!entries.length) return;
  const { default: mermaid } = await import('mermaid13'), { diagramma } = await import('./meaning-corpus.mjs'), { compareLooks, drawPlaces, readLooks } = await import('./look.mjs');
  const parts = await diagramma(entries), ours = drawPlaces(entries), pairs = [];
  for (const { id, source } of entries) pairs.push({ svg: (await mermaid.render('look', source)).svg, parts: null }, { svg: ours.get(id), parts: (parts.get(id).parts ?? []).map(({ kind, text }) => ({ kind, text })) });
  const looks = await readLooks(pairs);
  entries.forEach((entry, i) => { entry.look = compareLooks(looks[2 * i], looks[2 * i + 1], entry.type === 'swimlane'); });
  const ruled = [];
  for (const [i, entry] of entries.entries()) for (const [name, without] of Object.keys(entry.look).length ? seen[entry.type] ?? [] : []) {
    const source = without(entry.source);
    if (source !== entry.source) ruled.push({ entry, name, ours: looks[2 * i + 1], svg: (await mermaid.render('look', source)).svg, parts: null });
  }
  const theirs = ruled.length ? await readLooks(ruled.map(({ svg, parts }) => ({ svg, parts }))) : [];
  ruled.forEach(({ entry, name, ours }, i) => {
    const look = compareLooks(theirs[i], ours, entry.type === 'swimlane');
    if (Object.keys(look).length < Object.keys(entry.look).length || JSON.stringify(look).length < JSON.stringify(entry.look).length) entry.look = look;
    if (!Object.keys(entry.look).length) entry.ruled = name;
  });
}

/** The failures of one case, worst first, as short words. */
export function reasons(entry) {
  if (entry.accept === 'ruled') return [];
  if (entry.accept !== 'same') return [`${entry.accept}${entry.errors?.length ? ' ' + JSON.stringify(entry.errors).slice(0, 120) : ''}`];
  return [...Object.keys(entry.differences ?? {}).length ? [`meaning ${JSON.stringify(entry.differences).slice(0, 300)}`] : [], ...Object.entries(entry.look ?? {}).map(([name, value]) => `${name} ${JSON.stringify(value).slice(0, 220)}`), ...entry.outside?.length ? [`outside ${JSON.stringify(entry.outside).slice(0, 100)}`] : [],
    ...entry.over?.length ? [`over ${JSON.stringify(entry.over).slice(0, 100)}`] : [], ...['lost', 'added'].flatMap(kind => entry[kind]?.length ? [`${kind} ${entry[kind].length}: ${entry[kind].slice(0, 3).map(box => box.join()).join(' ')}`] : []),
    ...entry.grade && entry.grade !== 'same' && !entry.ruled ? [`size ${entry.size.map(size => size.map(value => Math.round(value * 10) / 10).join('x')).join(' drawn ')}`] : []];
}

/** Drops lines while the case keeps its worst failure; every round tries all the single lines and halves at once. */
async function shrink(entries, compare, why) {
  // A drawing with nothing left in it proves nothing.
  const word = entry => why(entry)[0]?.split(' ')[0]; let open = entries.map(entry => ({ ...entry, want: word(entry) }));
  for (let round = 0; round < 12; round++) {
    const tries = open.flatMap((entry, at) => {
      const lines = entry.source.replace(/\n$/, '').split('\n'), cuts = [];
      if (!entry.done) for (let size = lines.length >> 1; size >= 1; size = size > 4 ? size >> 1 : size - 1) for (let i = 0; i + size <= lines.length; i += Math.max(1, size >> 1)) cuts.push(lines.toSpliced(i, size));
      return cuts.filter(cut => cut.length).map((cut, i) => ({ ...entry, at, id: `${at}/${i}`, source: cut.join('\n') + '\n', accept: undefined, differences: undefined, grade: undefined, outside: undefined, over: undefined }));
    });
    if (!tries.length) break;
    const best = new Map();
    for (const entry of await compare(tries)) if (word(entry) === entry.want && !(entry.size?.some(([width, height]) => width < 80 && height < 60) || entry.size?.[0][1] < 20) && !(best.get(entry.at)?.source.length <= entry.source.length)) best.set(entry.at, entry);
    open = open.map((entry, at) => best.has(at) ? { ...best.get(at), id: entry.id } : { ...entry, done: true });
  }
  return open;
}

const cells = text => { const rows = text.replace(/\n+$/, '').split('\n'); return [Math.max(...rows.map(row => [...row.trimEnd()].length)), rows.length]; };

/** Mermaid 13 against Diagramma as terminal text: who draws the source, letters one of them lacks (text-meaning.mjs), labels cut, and the size in cells. */
export async function compareTypesText(cases) {
  const { compareText, diagrammaText, mermaidText } = await import('./text-meaning.mjs'), { causeOf } = await import('./text-causes.mjs');
  const drawn = await diagrammaText(cases.map(({ id, source }) => ({ id, source }))), results = [];
  for (const entry of cases) {
    const { text: diagramma, errors, crash } = drawn.get(entry.id), mermaid = await mermaidText(entry.source), result = { ...entry, theirs: mermaid !== null, mermaid, diagramma, errors: crash ? [crash] : errors };
    result.accept = crash ? 'crash' : diagramma === undefined ? mermaid === null ? 'neither' : 'refused' : mermaid === null ? 'extra' : 'same';
    if (diagramma !== undefined) result.cut = diagramma.includes('…') && !entry.source.includes('…');
    if (result.accept === 'same') {
      result.differences = compareText(entry.module, mermaid, diagramma);
      result.cause = Object.keys(result.differences).length ? causeOf(result) : undefined;
      result.size = [cells(mermaid), cells(diagramma)];
    }
    results.push(result);
  }
  return results;
}

export function textReasons(entry) {
  if (!['same', 'neither'].includes(entry.accept)) return [`${entry.accept} ${JSON.stringify(entry.errors ?? '').slice(0, 120)}`];
  return [...entry.cut ? ['cut'] : [], ...Object.keys(entry.differences ?? {}).length && !entry.cause ? [`text ${JSON.stringify(entry.differences).slice(0, 160)}`] : [],
    ...entry.size && String(entry.size[0]) !== String(entry.size[1]) ? [`size ${entry.size.map(size => size.join('x')).join(' drawn ')}`] : []];
}

export const textTable = results => [...Map.groupBy(results, entry => entry.type)].map(([type, list]) => {
  const both = list.filter(entry => entry.accept === 'same'), count = test => list.filter(test).length, differs = entry => Object.keys(entry.differences ?? {}).length;
  return { type, sources: list.length, theirs: count(entry => entry.theirs), both: both.length, crash: count(entry => entry.accept === 'crash'), refused: count(entry => entry.accept === 'refused'), extra: count(entry => entry.accept === 'extra'),
    text: both.filter(entry => !differs(entry)).length, ruled: both.filter(entry => entry.cause).length, missing: both.filter(entry => !entry.cause && entry.differences.text?.missing).length, order: both.filter(entry => !entry.cause && entry.differences.order).length,
    cut: count(entry => entry.cut), size: both.filter(entry => String(entry.size[0]) === String(entry.size[1])).length };
});

/** Per type: how many sources, how many both draw, and how many of those are equal. */
export const table = results => [...Map.groupBy(results, entry => entry.type)].map(([type, list]) => {
  const both = list.filter(entry => entry.accept === 'same' && entry.theirs), count = test => list.filter(test).length;
  return { type, sources: list.length, theirs: count(entry => entry.theirs), both: both.length, crash: count(entry => entry.accept === 'crash'), refused: count(entry => entry.accept === 'refused'), extra: count(entry => entry.accept === 'extra'),
    projected: both.filter(entry => entry.differences).length, meaning: both.filter(entry => entry.differences && !Object.keys(entry.differences).length).length, look: both.filter(entry => entry.look && !entry.ruled && !Object.keys(entry.look).length).length, size: both.filter(entry => entry.grade === 'same').length, ruled: count(entry => entry.ruled),
    outside: both.filter(entry => entry.outside?.length).length, over: both.filter(entry => entry.over?.length).length,
    lost: both.filter(entry => entry.lost?.length).length, added: both.filter(entry => entry.added?.length).length };
});

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  const option = (name, other) => process.argv.includes(name) ? process.argv[process.argv.indexOf(name) + 1] : other, seed = Number(option('--seed', 13));
  if (option('--print')) { const at = process.argv.indexOf('--print'); console.log(generatedTypeCases(Number(process.argv[at + 2]) + 1, seed, [process.argv[at + 1]]).at(-1).source); process.exit(); }
  const text = process.argv.includes('--text'), why = text ? textReasons : reasons;
  const results = await (text ? compareTypesText : compareTypes)(generatedTypeCases(Number(option('--count', 40)), seed, option('--type')?.split(','))), rows = (text ? textTable : table)(results), keys = Object.keys(rows[0]);
  console.log(`| ${keys.join(' | ')} |\n|${'---|'.repeat(keys.length)}`);
  const all = Object.fromEntries(keys.map(key => [key, key === 'type' ? 'all' : rows.reduce((sum, row) => sum + row[key], 0)]));
  for (const row of [...rows, all]) console.log(`| ${Object.values(row).join(' | ')} |`);
  let failing = results.filter(entry => why(entry).length); const most = Number(option('--list', 5));
  failing = Object.values(Object.groupBy(failing, entry => entry.type)).flatMap(list => list.slice(0, most));
  if (process.argv.includes('--shrink')) failing = await shrink(failing, text ? compareTypesText : compareTypes, why);
  for (const entry of failing) console.log(`${entry.id}: ${why(entry).join('; ')}${process.argv.includes('--shrink') ? '\n' + entry.source : ''}`);
  if (option('--json')) await writeFile(option('--json'), JSON.stringify(results));
  process.exit();
}
