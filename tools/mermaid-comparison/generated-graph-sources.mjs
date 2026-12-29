/**
 * The generators of generated-types.mjs for the types the layered engine lays out: every shape, line, end, group, class, style, note and
 * member their grammars know. Each takes the chances `r` of a seed and returns the lines of one source.
 */
const colours = ['red', '#f96', 'rgb(200, 220, 255)', 'lightblue', '#123456', 'transparent'], plain = colours.filter(colour => !colour.includes(','));
const indent = lines => lines.map(line => '  ' + line);
const styles = (r, words = true) => r.times(1, 3, () => r.pick([() => `fill:${r.pick(plain)}`, () => `stroke:${r.pick(plain)}`, () => `color:${r.pick(plain)}`, () => `stroke-width:${1 + r.below(5)}px`,
  () => 'stroke-dasharray:5 5', () => 'font-weight:bold', () => 'font-style:italic', () => 'rx:8', () => words && !r.p(0.05) ? 'rx:4' : 'opacity:0.5', () => 'font-size:18px'])()).join(',');
/** A label for a place in quotes or without: Markdown now and then. */
const written = (r, bare) => r.p(0.35) ? `"${r.quoted(0)}"` : r.p(0.1) ? `"\`${r.pick(['**bold** _it_ text', 'one\ntwo', '# not a head', '- a\n- b', '1. a', '~~gone~~ `x`'])}\`"` : r.label(bare);
const inBrackets = /["`[\](){}<>|]|<br ?\/?>|\\/g, names = ['A', 'B', 'c1', 'd_2', 'E3', 'F', 'G.h', 'i-j'];
const shapes = ['rect', 'rounded', 'stadium', 'fr-rect', 'cyl', 'circle', 'odd', 'diam', 'hex', 'lean-r', 'lean-l', 'trap-b', 'trap-t', 'dbl-circ', 'text', 'notch-rect', 'lin-rect', 'sm-circ', 'fr-circ', 'fork', 'hourglass', 'brace', 'brace-r', 'braces', 'bolt', 'doc',
  'delay', 'h-cyl', 'lin-cyl', 'curv-trap', 'div-rect', 'tri', 'win-pane', 'f-circ', 'lin-doc', 'notch-pent', 'flip-tri', 'sl-rect', 'docs', 'st-rect', 'flag', 'bow-rect', 'cross-circ', 'tag-doc', 'tag-rect', 'datastore', 'database', 'decision', 'event', 'junction', 'manual-input', 'bang', 'cloud'];
const brackets = [['[', ']'], ['(', ')'], ['([', '])'], ['[[', ']]'], ['[(', ')]'], ['((', '))'], ['(((', ')))'], ['{', '}'], ['{{', '}}'], ['>', ']'], ['[/', '/]'], ['[\\', '\\]'], ['[/', '\\]'], ['[\\', '/]'], ['(-', '-)']];

/** Groups with members, each in another now and then; `open`, `member` and `close` write one, `own` more lines for its body. */
function groups(r, count, members, open, close, own = () => [], nested = 0.35) {
  const parents = Array.from({ length: count }, (_, g) => g && r.p(nested) ? r.below(g) : -1), homes = members.map(() => count && r.p(0.6) ? r.below(count) : -1);
  const body = g => [...own(g), ...members.filter((_, i) => homes[i] === g), ...parents.flatMap((parent, other) => parent === g && other !== g ? [open(other), ...indent(body(other)), close] : [])];
  return parents.flatMap((parent, g) => parent < 0 ? [open(g), ...indent(body(g)), close] : []).concat(members.filter((_, i) => homes[i] < 0));
}
const classes = r => r.maybe(0.6, () => [`classDef ${r.pick(['hot', 'hot', 'hot,cold', 'default'])} ${styles(r)}`, ...r.maybe(0.4, () => [`classDef cold ${styles(r)}`])]);

function flowchart(r, header = r.pick(['flowchart', 'flowchart', 'graph'])) {
  const ids = names.slice(0, 2 + r.below(7)), id = () => r.pick(ids), lanes = header.startsWith('swimlane'), text = () => written(r, inBrackets);
  const node = value => r.p(0.2) ? `${value}@{ shape: ${r.pick(shapes)}${r.maybe(0.7, () => `, label: "${r.quoted(0)}"`)} }` : r.p(0.12) ? value
    : ((pair, label) => `${value}${pair[0]}${label}${pair[1]}`)(r.pick(r.p(0.4) ? brackets.slice(0, 1) : brackets), text()) + r.maybe(0.15, () => ':::' + r.pick(['hot', 'cold', 'none']));
  const link = () => {
    const long = '-'.repeat(r.p(0.8) ? 0 : 1 + r.below(3)), head = r.pick(['>', '>', '>', 'x', 'o']), name = r.maybe(0.08, () => `e${r.below(20)}@`), label = r.maybe(0.35, () => `|${text()}|`);
    if (r.p(0.12)) return `${name}${r.pick(['-- L -->', '== L ==>', '-. L .->', '-- L ---', '<-- L -->', 'x-- L --x', '-. L .-', '== L ==='].map(line => line.replace('L', r.label(/["[\](){}<>|\\=.-]|\bend\b/g))))}`;
    return name + r.pick([`--${long}${head}`, `--${long}${head}`, `--${long}-`, `-.${long.replaceAll('-', '.')}-${head}`, `-.${long.replaceAll('-', '.')}-`, `==${long.replaceAll('-', '=')}${head}`, `==${long.replaceAll('-', '=')}=`, `<--${long}>`, `x--${long}x`, `o--${long}o`, `<-.->`, `<==>`, '~~~']) + label;
  };
  const chain = () => { const ends = () => r.times(1, r.p(0.15) ? 2 : 1, id).join(' & '); return ends() + r.times(1, r.p(0.2) ? 2 : 1, () => ` ${link()} ${ends()}`).join(''); };
  const count = lanes ? 1 + r.below(3) : r.p(0.5) ? 1 + r.below(3) : 0, links = r.times(1, 7, chain);
  const lines = [`${header}${r.maybe(0.85, () => ' ' + r.pick(['TD', 'TB', 'LR', 'RL', 'BT']))}`,
    ...groups(r, count, ids.filter(() => r.p(0.85)).map(node), g => r.p(0.1) ? 'subgraph' : `subgraph ${r.p(0.2) ? `Group ${g}` : `g${g}${r.maybe(0.7, () => ` [${text()}]`)}`}`, 'end', () => r.maybe(0.3, () => [`direction ${r.pick(['LR', 'RL', 'TB', 'BT', 'TD'])}`])), ...links,
    ...classes(r), ...r.maybe(0.25, () => [`class ${id()},${id()} ${r.pick(['hot', 'cold'])}`]), ...r.maybe(0.25, () => [`style ${count && r.p(0.4) ? 'g0' : id()} ${styles(r)}`]),
    ...r.maybe(0.3, () => [`linkStyle ${r.pick(['0', '0', 'default'])} ${r.maybe(0.2, () => 'interpolate linear ')}${styles(r)}`]),
    ...r.maybe(0.2, () => [`click ${id()} ${r.pick(['"https://a.example" "A tip"', 'href "https://a.example" _blank', 'callback "tip"', 'call go("x")'])}`])];
  return r.p(0.05) ? [lines.join(';')] : lines;
}
const swimlane = r => flowchart(r, r.pick(['swimlane-beta', 'swimlane-beta', 'swimlane']));

function agentflow(r) {
  const ids = names.slice(0, 2 + r.below(6)), id = () => r.pick(ids), text = () => written(r, /["`[\](){}<>|%]|<br ?\/?>|\\/g), roles = [['[', ']'], ['[[', ']]'], ['[/', '/]'], ['{', '}'], ['{{', '}}']];
  const node = value => r.p(0.25) ? `${value}@{ shape: ${r.pick(['task', 'tool', 'input', 'decision', 'action', 'refdoc', 'lin-doc'])}, label: "${r.quoted(0)}"${r.maybe(0.2, () => ', model: gpt')} }`
    : ((pair, label) => `${value}${pair[0]}${label}${pair[1]}`)(r.pick(roles), text()) + r.maybe(0.15, () => ':::' + r.pick(['hot', 'cold']));
  const count = r.p(0.7) ? 1 + r.below(3) : 0, service = r.p(0.3), end = () => r.p(0.1) && service ? 'api' : id();
  const link = () => r.p(0.12) ? `-- ${r.label(/["[\](){}<>|\\%=.-]|\bend\b/g)} -->` : r.maybe(0.08, () => `e${r.below(20)}@`) + r.pick(['-->', '-->', '--->', '--x', '-.-', '-..-']) + r.maybe(0.35, () => `|${text()}|`);
  return [`agentflow${r.maybe(0.6, () => '-beta')}${r.maybe(0.8, () => ' ' + r.pick(['TB', 'LR', 'RL', 'BT', 'TD']))}`, ...r.maybe(service, () => [`connector api${r.maybe(0.7, () => `[${text()}]`)}${r.maybe(0.3, () => '@{ system: billing }')}`]),
    ...groups(r, count, ids.map(node), g => `flow f${g}${r.maybe(0.7, () => `[${text()}]`)}${r.maybe(0.15, () => '@{ view: collapsed }')}`, 'end', () => r.maybe(0.25, () => [`direction ${r.pick(['LR', 'TB'])}`])),
    ...r.maybe(0.15, () => ['global', `  ${id()}`, 'end']), ...r.times(1, 6, () => `${end()}${r.maybe(0.1, () => ` & ${id()}`)} ${link()} ${end()}`),
    ...classes(r), ...r.maybe(0.2, () => [`class ${id()} hot`]), ...r.maybe(0.2, () => [`style ${count && r.p(0.4) ? 'f0' : id()} ${styles(r)}`]), ...r.maybe(0.2, () => [`linkStyle ${r.pick(['0', 'default'])} ${styles(r)}`]), ...r.maybe(0.15, () => [`click ${id()} "https://a.example" "tip"`])];
}

function classDiagram(r) {
  const ids = ['Animal', 'Duck', 'Box~T~', '`A::B c`', 'Shop.Order', 'Größe', 'My-Class', 'Zoo'].slice(0, 2 + r.below(7)), id = () => r.pick(ids), bare = value => value.replace(/~.*~/, ''), simple = ids.filter(value => /^\w+$/.test(value));
  const text = () => r.label(/[:;"]|<br ?\/?>/g), type = () => r.pick(['int', 'String', 'List~int~', 'Map~K, List~V~~', 'int[]', 'void', 'T']);
  const member = () => r.pick(['', '+', '-', '#', '~']) + r.pick([() => `${type()} ${r.pick(['age', 'name', 'x_1'])}`, () => `${r.pick(['age', 'name'])}: ${type()}`, () => `${r.pick(['run', 'get'])}(${r.pick(['', 'int a', 'a: List~T~, b', type()])})${r.maybe(0.6, () => ' ' + type())}`, () => r.pick(['odd <b>x</b>', 'a &lt; b', '宽字符', '**x**', 'x = "1"', 'a_b_c'])])() + r.maybe(0.15, () => r.pick(['$', '*']));
  const declare = value => {
    const body = r.p(0.5) ? [' {', ...indent([...r.maybe(0.2, () => [`<<${r.pick(['interface', 'service'])}>>`]), ...r.times(0, 4, member)]), '}'] : [''];
    const lines = [`class ${value}${r.maybe(0.3, () => `["${r.quoted(0)}"]`)}${body.length === 1 ? r.maybe(0.2, () => ':::' + r.pick(['hot', 'cold'])) : ''}${body[0]}`, ...body.slice(1)];
    return lines.join('\n');
  };
  const relation = () => `${id()} ${r.maybe(0.25, () => `"${r.pick(['1', '0..*', 'many', '1..n', '*'])}" `)}${r.pick(['<|--', '--|>', '*--', '--*', 'o--', '--o', '-->', '<--', '..>', '<..', '..|>', '--', '..', '<|..', '<|--|>', '*--o', '()--', '--()', 'o..', '<-->'])}${r.maybe(0.25, () => ` "${r.pick(['1', '0..1', '*'])}"`)} ${id()}${r.maybe(0.4, () => ` : ${text()}`)}`;
  const count = r.p(0.4) ? 1 + r.below(3) : 0;
  return [r.pick(['classDiagram', 'classDiagram', 'classDiagram-v2']), ...r.maybe(0.4, () => [`direction ${r.pick(['LR', 'RL', 'TB', 'BT'])}`]),
    ...groups(r, count, ids.filter(() => r.p(0.8)).map(declare), g => `namespace ${r.pick(['Shapes', 'Core.Sub', 'Net'])}${g}${r.maybe(0.2, () => `["${r.quoted(0)}"]`)} {`, '}', g => [`class In${g}`], 0.3).flatMap(line => line.split('\n')),
    ...r.times(1, 6, relation), ...r.times(0, 2, () => `${bare(id())} : ${member().replace(/[:;]/g, '')}`), ...r.maybe(0.2, () => [`<<${r.pick(['abstract', 'enumeration'])}>> ${bare(id())}`]),
    ...r.maybe(0.3, () => [r.p(0.7) ? `note for ${bare(id())} "${r.quoted(0)}"` : `note "${r.quoted(0)}"`]), ...r.maybe(0.5, () => [`classDef ${r.pick(['hot', 'default'])} ${styles(r)}`]),
    ...simple.length ? [...r.maybe(0.2, () => [`cssClass "${simple.join(',')}" hot`]), ...r.maybe(0.2, () => [`style ${r.pick(simple)} ${styles(r)}`]), ...r.maybe(0.2, () => [r.pick([`click ${simple[0]} href "https://a.example" "tip"`, `link ${simple[0]} "https://a.example"`, `callback ${simple[0]} "go"`])])] : []];
}

function state(r) {
  const ids = ['Idle', 'Run', 's3', 'Wait_4', 'Größe', 'Done'].slice(0, 2 + r.below(5)), text = () => r.label(/[:;]|<br ?\/?>$/g), dir = () => r.maybe(0.25, () => [`direction ${r.pick(['LR', 'TB', 'RL', 'BT'])}`]);
  let made = 0;
  const document = depth => {
    const own = depth ? ids.map(value => `${value}${depth}${made}`) : ids, id = () => r.pick(own); made++;
    const end = () => r.p(0.2) ? '[*]' : id(), move = () => `${end()}${r.maybe(0.05, () => ':::hot')} --> ${end()}${r.maybe(0.4, () => ` : ${text()}`)}`;
    const statement = () => {
      const kind = r.below(depth < 2 ? 13 : 9);
      if (kind < 4) return [move()];
      if (kind === 4) return [`state "${r.quoted(0)}" as ${id()}`];
      if (kind === 5) return [`${id()} : ${text()}`];
      if (kind === 6) { const name = `p${made++}`; return [`state ${name} ${r.pick(['<<fork>>', '<<join>>', '<<choice>>', '[[fork]]'])}`, `${id()} --> ${name}`, `${name} --> ${id()}`, `${name} --> ${id()}${r.maybe(0.3, () => ` : ${text()}`)}`]; }
      if (kind === 7) return r.p(0.5) ? [`note ${r.pick(['left', 'right'])} of ${id()} : ${text()}`] : [`note ${r.pick(['left', 'right'])} of ${id()}`, `  ${text()}`, `  ${text()}`, 'end note'];
      if (kind === 8) return [id() + r.maybe(0.3, () => ':::' + r.pick(['hot', 'cold']))];
      const name = r.p(0.3) ? id() : `Comp${made}`;
      return [r.p(0.3) ? `state "${r.quoted(0)}" as ${name} {` : `state ${name} {`, ...indent([...document(depth + 1), ...r.maybe(0.25, () => ['--', ...document(depth + 1)])]), '}', ...r.maybe(0.6, () => [`${id()} --> ${name}`])];
    };
    return [...dir(), ...r.times(depth ? 1 : 2, depth ? 3 : 7, statement).flat()];
  };
  return [r.pick(['stateDiagram-v2', 'stateDiagram-v2', 'stateDiagram']), ...document(0), ...r.maybe(0.4, () => [`classDef hot ${styles(r)}`]), ...r.maybe(0.03, () => [`classDef default ${styles(r)}`]), ...r.maybe(0.2, () => [`class ${ids.slice(0, 2).join(', ')} hot`]),
    ...r.maybe(0.2, () => [`style ${ids[0]} ${styles(r)}`]), ...r.maybe(0.1, () => [`click ${ids[0]} "https://a.example" "tip"`]), ...r.maybe(0.05, () => ['hide empty description']), ...r.maybe(0.05, () => ['scale 200 width'])];
}

function er(r) {
  const ids = ['CUSTOMER', 'ORDER', 'line-item', '"Big name"', 'Größe', 'p.q', '宽'].slice(0, 2 + r.below(6)), id = () => r.pick(ids), simple = ids.filter(value => /^[\w-]+$/.test(value));
  const attribute = () => `${r.pick(['string', 'int', 'List~string~', 'varchar(20)', 'string[]', 'decimal'])}${r.maybe(0.08, () => '?')} ${r.pick(['id', 'name', 'total', '*key', 'a-b', '`odd name`'])}${r.maybe(0.3, () => ' ' + r.pick(['PK', 'FK', 'UK', 'PK, FK']))}${r.maybe(0.25, () => ` "${r.quoted(0)}"`)}`;
  const entity = value => { const head = `${value}${r.maybe(0.25, () => `[${r.p(0.5) ? 'Alias' : `"${r.quoted(0).replace(/[%\\]/g, '') || 'x'}"`}]`)}${r.maybe(0.15, () => ':::' + r.pick(['hot', 'hot,cold']))}`, list = r.times(0, 4, attribute); return r.p(0.75) ? [`${head} {`, ...indent(list), '}'].join('\n') : head; };
  const left = ['|o', '||', '}o', '}|', 'one or zero', 'zero or many', '1+', 'only one', 'many(0)', 'one'], right = ['o|', '||', 'o{', '|{', 'zero or one', 'one or more', '0+', 'only one', 'many(1)', 'many'];
  const relation = () => { const words = r.p(0.25); return `${id()} ${r.pick(words ? left.slice(4) : left.slice(0, 4))}${words ? ` ${r.pick(['to', 'optionally to'])} ` : r.pick(['--', '--', '..', '.-', '-.'])}${r.pick(words ? right.slice(4) : right.slice(0, 4))} ${id()} : ${r.pick(['has', '""', `"${r.quoted(0)}"`, `"${r.quoted(0)}"`])}`; };
  return ['erDiagram', ...r.maybe(0.35, () => [`direction ${r.pick(['LR', 'RL', 'TB', 'BT'])}`]), ...groups(r, r.p(0.3) ? 1 + r.below(3) : 0, ids.filter(() => r.p(0.75)).map(entity), g => `subgraph g${g}${r.maybe(0.6, () => ` ["${r.quoted(0).replace(/[%\\]/g, '') || 'x'}"]`)}`, 'end').flatMap(line => line.split('\n')), ...r.times(1, 6, relation),
    ...r.maybe(0.5, () => [`classDef ${r.pick(['hot', 'default'])} ${styles(r)}`]), ...simple.length ? [...r.maybe(0.2, () => [`class ${simple.join(',')} hot`]), ...r.maybe(0.2, () => [`style ${r.pick(simple)} ${styles(r)}`])] : []];
}

function requirement(r) {
  const ids = ['test_req', 'Req two', '"Quoted, name"', 'r4'].slice(0, 2 + r.below(3)), parts = ['app', '"An element"', 'e3'].slice(0, 1 + r.below(3)), every = [...ids, ...parts], id = () => r.pick(every), simple = every.filter(value => /^\w+$/.test(value));
  const text = () => r.p(0.5) ? `"${r.quoted(0)}"` : r.label(/[^\w .']|\b(?:end|title)\b/g).replace(/^\W+/, '') || 'x', suffix = () => r.maybe(0.15, () => ':::' + r.pick(['hot', 'hot,cold']));
  const fields = lines => indent(lines.filter(() => r.p(0.75)));
  return ['requirementDiagram', ...r.maybe(0.35, () => [`direction ${r.pick(['LR', 'RL', 'TB', 'BT'])}`]),
    ...ids.flatMap(value => [`${r.pick(['requirement', 'functionalRequirement', 'interfaceRequirement', 'performanceRequirement', 'physicalRequirement', 'designConstraint'])} ${value}${suffix()} {`, ...fields([`id: ${r.pick(['1', '1.2', '"R-4"'])}`, `text: ${text()}`, `risk: ${r.pick(['low', 'Medium', 'high'])}`, `verifymethod: ${r.pick(['analysis', 'demonstration', 'inspection', 'Test'])}`]), '}']),
    ...parts.flatMap(value => [`element ${value}${suffix()} {`, ...fields([`type: ${text()}`, `docref: ${text()}`]), '}']),
    ...r.times(1, 5, () => { const kind = r.pick(['contains', 'copies', 'derives', 'satisfies', 'verifies', 'refines', 'traces']); return r.p(0.75) ? `${id()} - ${kind} -> ${id()}` : `${id()} <- ${kind} - ${id()}`; }),
    ...r.maybe(0.5, () => [`classDef ${r.pick(['hot', 'default'])} ${styles(r)}`]), ...simple.length ? [...r.maybe(0.2, () => [`class ${simple.join(',')} hot`]), ...r.maybe(0.2, () => [`style ${r.pick(simple)} ${styles(r)}`])] : []];
}

function usecase(r) {
  const people = ['User', 'Admin', 'Bot'].slice(0, 1 + r.below(3)), cases = ['Login', 'Pay', 'Search_it', 'Report'].slice(0, 1 + r.below(4)), every = [...people, ...cases], id = () => r.pick(every);
  const text = bare => r.p(0.3) ? `"${r.quoted(0)}"` : r.p(0.08) ? '"`**bold** _it_`"' : r.label(bare).replace(/--+/g, '-'), tail = () => r.maybe(0.15, () => ` <<${r.pick(['Human', 'system'])}>>`) + r.maybe(0.15, () => ':::' + r.pick(['hot', 'hot,cold']));
  const actor = value => `actor ${value}${r.maybe(0.4, () => `(${text(/[()"'\\]/g)})`)}${r.maybe(0.2, () => `@{ type: ${r.pick(['hollow', 'normal'])} }`)}${tail()}`;
  const item = value => `${value}${r.maybe(0.6, () => ((pair, label) => pair[0] + label + pair[1])(r.pick([['(', ')'], ['(', ')'], ['[', ']']]), text(/[()[\]"'\\]/g)))}${tail()}`;
  const line = value => people.includes(value) ? actor(value) : item(value);
  const arrow = () => r.pick(['-->', '-->', '--->', '<--', '--', '---', '--o', 'o--', '--x', 'x--', '--|>', '..> : include', '..> : extend', `-- ${r.label(/[^\w ]/g)} -->`, `-- ${r.label(/[^\w ]/g)} --`, `<-- ${r.label(/[^\w ]/g)} --`, `x-- ${r.label(/[^\w ]/g)} --`]);
  const relation = () => { const line = arrow(); let from = id(), to = id(); if (/\|>|\.\.>/.test(line)) [from, to] = [r.pick(cases), r.pick(cases)]; return `${from} ${r.maybe(0.1, () => `e${r.below(9)}@`)}${line} ${to}`; };
  const inside = every.filter(() => r.p(0.5)), outside = every.filter(value => !inside.includes(value)), boxed = inside.length && r.p(0.6);
  return [r.pick(['usecase', 'usecase-beta']), ...r.maybe(0.4, () => [`direction ${r.pick(['LR', 'RL', 'TB', 'BT', 'TD'])}`]), ...outside.map(line),
    ...boxed ? [`systemBoundary ${r.pick(['Shop', 'Shop', '"The shop"', `Shop(${text(/[()"'\\]/g)})`])}${r.maybe(0.3, () => '@{ type: package }')}${r.maybe(0.15, () => ':::hot')}`, ...indent(inside.map(line)), 'end'] : inside.map(line),
    ...r.times(1, 5, relation), ...r.maybe(0.25, () => [`note for ${id()} "${r.quoted(0)}"`]), ...r.maybe(0.12, () => ['json Data@{ "a": 1, "b": ["x", true], "c": { "d": null } }', `${r.pick(cases)} --> Data`]),
    ...r.maybe(0.5, () => [`classDef ${r.pick(['hot', 'hot, cold', 'default'])} ${styles(r)}`]), ...r.maybe(0.2, () => [`class ${id()} hot`]), ...r.maybe(0.2, () => [`style ${id()} ${styles(r)}`])];
}

/** As `written` in generated-types.mjs: the generator, the corpus module, and where accessibility lines may stand. */
export const graphs = { flowchart: [flowchart, 'flowchart', 'any'], swimlane: [swimlane, 'flowchart', 'any'], agentflow: [agentflow, 'agentflow', 'any'], class: [classDiagram, 'class', 'any'], state: [state, 'state', 'any'], er: [er, 'er', 'any'], requirement: [requirement, 'requirement', 'any'], usecase: [usecase, 'usecase', 'any'] };
