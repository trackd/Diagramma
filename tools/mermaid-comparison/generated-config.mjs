/**
 * Small sources of every Mermaid 13 type, each with one to four settings by chance from a fixed seed: keys of the type's own config section,
 * the shared keys and `themeVariables`, with usual, border and wrong values. The keys, their kinds and defaults are Mermaid's
 * (config-keys.json, from its schema and theme vocabularies). Mermaid 13 and Diagramma draw each source and the same diagram without the
 * settings, and what a setting changes is compared: acceptance, drawn size, the look of each word (colour, size, weight, style, family), fill
 * and stroke colours, line widths, the root's width, and the warnings. Sizes and word looks that differ without any setting are not counted.
 * For the types of the layered engine the size is not compared, only whether a setting has an effect.
 *   node generated-config.mjs [--type a,b] [--count <per type>] [--seed <n>] [--key <regex>] [--each] [--themes] [--list <n>] [--causes] [--places] [--form <front|flow|directive>] [--json <file>]
 *   node generated-config.mjs --print <type> <index> [--seed <n>] [--places]
 *   node --experimental-transform-types generated-config.mjs --record --source-root <mermaid checkout>
 * `--themes` draws each colour variable of the type alone under each named theme, against the same diagram in that theme. `--each` draws every key of the type alone, with each of its values, written in `--form`, instead of chance. `--places` writes the settings in front matter and an init directive together, or in two
 * directives, some of them in both with two values: which one wins, and how sections merge. A failing source is tried again without each
 * of its settings, so that a finding names the ones it needs; a setting that a ruling explains is taken out and the rest judged again. Needs CHROME_PATH; DIAGRAMMA_EXPORTER names a built Diagramma.Exporter.dll, else it is built.
 */
import path from 'node:path';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { readdir, writeFile } from 'node:fs/promises';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { random } from './generated-graphs.mjs';

const here = path.dirname(fileURLToPath(import.meta.url)), keysPath = path.join(here, 'config-keys.json');
const flow = 'subgraph G [Group one]\n  A[Orders] --> B{Paid?}\nend\nB -->|yes| C([Ship it])\nB -.->|no| D[(Store)]\nC ==> E((End))\nA e1@--x D\n';

/** Per type: its section, the module name of the corpora, whether the layered engine places it, and its diagrams. */
const types = {
  flowchart: ['flowchart', 'flowchart', true, [`flowchart LR\n${flow}`, `flowchart TB\n${flow}classDef hot fill:#fcc,stroke:#c00\nclass B hot\nF[A label long enough that it has to wrap somewhere in the box] --- A\n`]],
  swimlane: ['swimlane', 'flowchart', true, ['swimlane-beta LR\nsubgraph L1 [Sales]\n  A[Order]\nend\nsubgraph L2 [Stock]\n  B[Pick] --> C{Ok?}\nend\nA -->|sends| B\nC -->|no| A\n']],
  agentflow: ['agentflow', 'agentflow', true, ['agentflow-beta LR\nA[Plan] --> B[Search]\nB -->|found| C[Answer]\nB --> A\n']],
  class: ['class', 'class', true, ['classDiagram\nnamespace Shop {\n  class Order {\n    +int id\n    +total() money\n  }\n}\nclass Item\nOrder "1" *-- "many" Item : holds\nOrder <|-- Rush\nnote for Order "A note"\n']],
  state: ['state', 'state', true, ['stateDiagram-v2\n[*] --> Idle\nIdle --> Work : start\nstate Work {\n  [*] --> Run\n  Run --> [*]\n}\nstate F <<fork>>\nWork --> F\nF --> Done\nnote right of Idle : A note\nDone --> [*]\n']],
  er: ['er', 'er', true, ['erDiagram\nORDER ||--o{ LINE : has\nORDER {\n  int id PK "the key"\n  string name\n}\nLINE }|..|| ITEM : of\n']],
  requirement: ['requirement', 'requirement', true, ['requirementDiagram\nrequirement speed {\n  id: 1\n  text: Be fast\n  risk: high\n  verifymethod: test\n}\nelement engine {\n  type: part\n}\nengine - satisfies -> speed\n']],
  usecase: ['usecase', 'usecase', true, ['usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase\n']],
  sequence: ['sequence', 'sequence', false, ['sequenceDiagram\ntitle: The title\nautonumber\nbox Aqua Shop\n  participant A as Alice\n  actor B as Bob\nend\nparticipant C\nA->>+B: Hello there\nNote over A,B: A note\nloop Every day\n  B-->>-A: Reply\n  alt good\n    A->>A: Think\n  else bad\n    A-xC: Lost\n  end\nend\nNote right of C: Beside\n',
    'sequenceDiagram\nparticipant A\nparticipant Unused\nparticipant B\nA->>B: A message long enough that it has to wrap somewhere between the two\nactivate B\nB-)A: Later\ndeactivate B\nrect rgb(230, 240, 255)\n  Note left of A: Left\nend\n']],
  zenuml: ['zenuml', 'zenuml', false, ['zenuml\ntitle Order\n@Actor Client\n@Database DB\nClient->Service.get(id) {\n  if(ok) {\n    DB.find(id)\n  } else {\n    return none\n  }\n}\n']],
  gantt: ['gantt', 'gantt', false, ['gantt\ntitle Plan\ndateFormat YYYY-MM-DD\nexcludes weekends\nsection Build\nDesign :done, a, 2024-01-01, 5d\nCode :active, b, after a, 10d\nCheck :crit, c, after b, 3d\nsection Ship\nRelease :milestone, m, 2024-01-25, 0d\nSupport :after c, 14d\nLate :crit, done, 2024-01-20, 4d\n', 'gantt\ndateFormat YYYY-MM-DD\nA :a, 2024-01-01, 2d\nB :b, 2024-01-02, 2d\nC with a longer name :c, 2024-01-05, 1d\n']],
  timeline: ['timeline', 'timeline', false, ['timeline\ntitle History\nsection First\n  2001 : Start : Grow\n  2002 : Move\nsection Second\n  2003 : Something longer that wraps in its box\n', 'timeline\n2001 : Start\n2002 : Move : Grow\n2003 : End\n']],
  journey: ['journey', 'journey', false, ['journey\ntitle My day\nsection Work\n  Make tea: 5: Me\n  Write code: 3: Me, Cat\nsection Home\n  Sit down: 1: Cat, Dog\n']],
  gitgraph: ['gitGraph', 'gitgraph', false, ['gitGraph\ncommit id: "one"\ncommit id: "two" tag: "v1"\nbranch dev\ncommit id: "three" type: HIGHLIGHT\ncheckout main\ncommit id: "four" type: REVERSE\nmerge dev\nbranch fix\ncommit id: "five"\ncherry-pick id: "three"\n', 'gitGraph TB:\ncommit\nbranch dev\ncommit id: "a longer name"\ncheckout main\ncommit\n']],
  kanban: ['kanban', 'kanban', false, ['kanban\ntodo[To do]\n  a[Write it]@{ ticket: ABC-1, assigned: "Ann", priority: "High" }\n  b[A task whose text is long enough to wrap]\ndone[Done]\n  c[Old]@{ priority: "Very Low" }\n']],
  pie: ['pie', 'pie', false, ['pie showData\ntitle Pets\n"Dogs" : 386\n"Cats" : 85\n"Rats" : 15\n', 'pie\n"One" : 1\n"Two" : 2\n"Three" : 3\n"Four" : 4\n']],
  xychart: ['xyChart', 'xychart', false, ['xychart\ntitle "Sales"\nx-axis "Month" [jan, feb, mar, apr]\ny-axis "Money" 0 --> 100\nbar "Bars" [50, 60, 75, 82]\nline "Line" [20, 40, 30, 90]\n', 'xychart horizontal\nx-axis [a, b, c]\nbar [1, 2, 3]\n']],
  quadrant: ['quadrantChart', 'quadrant', false, ['quadrantChart\ntitle Reach\nx-axis Low --> High\ny-axis Few --> Many\nquadrant-1 Expand\nquadrant-2 Promote\nquadrant-3 Rethink\nquadrant-4 Improve\nA: [0.3, 0.6]\nB: [0.45, 0.23]\n', 'quadrantChart\nx-axis Low\nA: [0.8, 0.9]\n']],
  radar: ['radar', 'radar', false, ['radar-beta\ntitle Skills\naxis a["Speed"], b["Power"], c["Range"], d["Cost"]\ncurve x["One"]{3, 4, 2, 5}\ncurve y["Two"]{1, 2, 5, 4}\n', 'radar-beta\naxis a, b, c\ncurve x{1, 2, 3}\ngraticule polygon\n']],
  sankey: ['sankey', 'sankey', false, ['sankey\nCoal,Power,10\nGas,Power,5\nPower,Homes,9\nPower,Loss,6\n']],
  treemap: ['treemap', 'treemap', false, ['treemap-beta\n"Food"\n  "Fruit": 1200\n  "Bread": 800\n"Tools"\n  "Saw": 500\n"Other": 300\n']],
  treeview: ['treeView', 'treeview', false, ['treeView-beta\n"root"\n  "src"\n    "a.ts"\n    "b.js"\n  "readme.md"\n']],
  packet: ['packet', 'packet', false, ['packet\ntitle Header\n0-15: "Source"\n16-31: "Target"\n32-63: "Sequence"\n64: "F"\n65-79: "Rest"\n']],
  block: ['block', 'block', false, ['block\ncolumns 3\na["One"] b("Two") c{"Three"}\nblock:g:2\n  d e\nend\nspace\na --> b\n']],
  c4: ['c4', 'c4', false, ['C4Context\ntitle System\nPerson(p, "Person", "A user")\nPerson_Ext(pe, "Outside")\nEnterprise_Boundary(b, "Bank") {\n  System(s, "System", "Does it")\n  SystemDb(db, "Store")\n  SystemQueue(q, "Queue")\n}\nSystem_Ext(x, "Mail")\nRel(p, s, "uses", "HTTPS")\nRel(s, x, "sends")\n', 'C4Component\nContainer(c, "App", "web")\nContainerDb(cd, "Data", "sql")\nContainer_Ext(ce, "Other", "web")\nComponent(k, "Part", "code")\nComponent_Ext(ke, "Lib", "code")\nComponentDb(kd, "Cache", "ram")\nRel(c, k, "has")\n']],
  'c4-beta': ['c4beta', 'c4', false, ['c4-beta\nperson p "Reader"\nsoftwareSystem s "Library"\np --> s : "Reads"\n']],
  mindmap: ['mindmap', 'mindmap', false, ['mindmap\nroot((Centre))\n  One\n    Leaf\n    Another leaf with a long label\n  [Two]\n  (Three)\n    )Cloud(\n']],
  ishikawa: ['ishikawa', 'ishikawa', false, ['ishikawa\nProblem\n  People\n    Training\n    Mood\n  Tools\n    Old\n  Place\n']],
  venn: ['venn', 'venn', false, ['venn-beta\ntitle Sets\nset A["Alpha"]\nset B["Beta"]\nunion A,B["Both"]\n']],
  wardley: ['wardley-beta', 'wardley', false, ['wardley-beta\ntitle Tea\nanchor User [0.95, 0.6]\ncomponent Cup [0.7, 0.6]\ncomponent Tea [0.5, 0.8]\nUser -> Cup\nCup -> Tea\nevolve Cup 0.8\n']],
  cynefin: ['cynefin', 'cynefin', false, ['cynefin-beta\ntitle Sense\nclear "Routine"\ncomplicated "Analysis"\ncomplex "Explore"\nchaotic "Act"\n']],
  railroad: ['railroad', 'railroad', false, ['railroad-beta\nlist = sequence(terminal("["), optional(nonterminal("item")), zeroOrMore(choice(terminal(","), special("gap"))), oneOrMore(terminal("]")));\nitem = terminal("x");\n']],
  eventmodeling: ['eventmodeling', 'eventmodeling', false, ['eventmodeling\ntf 01 ui Screen\ntf 02 cmd Start\ntf 03 evt Started ->> 02\ntf 04 rmo View ->> 03\n']],
  architecture: ['architecture', 'architecture', false, ['architecture-beta\ngroup g(cloud)[Cloud]\nservice a(server)[Server] in g\nservice b(database)[Data] in g\nservice c(internet)[Net]\na:R --> L:b\nc:R -- L:a\n']],
  json: ['json', 'json', false, ['json\n{ "name": "Shop", "open": true, "items": [1, 2, { "deep": { "deeper": null } }], "text": "A value long enough that it might be cut or wrapped at some width" }\n']],
  yaml: ['json', 'json', false, ['yaml\nname: Shop\nopen: true\nitems:\n  - 1\n  - deep:\n      deeper: null\n']],
  info: [null, 'info', false, ['info\n']],
};
export const configTypeNames = Object.keys(types);
export const isLayered = type => types[type][2];

const colours = ['#f96', '#336699', 'rgb(200, 220, 255)', 'hsl(120, 60%, 70%)', 'gold', '#ff996680', 'rgba(10, 120, 30, 0.5)', '#f968', 'rgb(200 220 255 / 50%)', 'hsla(300, 50%, 50%, 0.4)', 'hsl(200deg 50% 50%)', 'hwb(194 10% 20%)', 'RebeccaPurple',
  'transparent', 'GOLD', '#F96', ' #f96 ', 'lab(50% 40 59)', 'oklch(60% 0.15 50)', 'color-mix(in srgb, red, blue)', 'light-dark(red, blue)', 'currentColor', 'inherit', 'none', 'notacolour', 'ff0000', '#ggg', '#12345', '', 123, 'rgb(300, -5, 0)', null, 'var(--x)', 'url(#g)', 'red; stroke: blue'];
const lengths = [20, 8, 32, '24px', '18', '1.5em', '2rem', '150%', '12pt', 0, -5, 'abc', '', 12.5, '10 px', null, '4ex'];
const fonts = ['Georgia', '"Courier New", monospace', 'serif', 'monospace', 'Verdana, sans-serif', '', 14, 'a;b', null], weights = ['bold', 'normal', 700, '700', 300, 'bolder', 'heavy', 0, 1000, '', null];
const wrong = { boolean: ['true', 'false', 0, 1, 'yes', null], number: ['abc', '', true, null, [5]] };
const written = {
  axisFormat: ['%d/%m', '%b %e', '%Y', '', '%Q', 5], tickInterval: ['1week', '2day', '1month', 'day', '0day', '12hour', 5], mainBranchName: ['trunk', '', 'a b', 5], ticketBaseUrl: ['https://a.example/#TICKET#', 'https://a.example/', 'javascript:x'],
  valueFormat: ['$0,0', ',.2f', '.0%', '$,.1f', '', 'zzz', '~s'], highlightSlice: ['Dogs', 'One', 'hover', 'None such', ''], prefix: ['$', '€ ', '', 5], suffix: [' kWh', '%', '', 5], defaultIconPack: ['mdi', ''], chartOrientation: ['horizontal', 'vertical', 'sideways'],
  linkColor: ['source', 'target', 'gradient', '#a1a1a1', 'gold', 'bogus', ''], nodeColors: [{ Coal: '#333', Power: 'gold' }, { Coal: 'nope' }, 'red'], hideStereotypes: [['person'], ['softwareSystem', 'x'], [], 'person'], subGraphTitleMargin: [{ top: 10, bottom: 20 }, { top: -5 }, 7],
  nodeLabel: [{ width: 50, height: 40, x: 0, y: 5 }], filenameIcons: [{ 'readme.md': 'mdi:book' }], extensionIcons: [{ ts: 'mdi:code' }], lineHops: ['arc', 'gap', true, false, 'x'], actorColours: [['#f00', 'gold'], [], 'red', ['nope']], sectionColours: [['#f00', 'gold'], ['#00f'], [], 'red'],
  layout: ['layered', 'dagre', 'bogus', ''], look: ['classic', 'neo', 'bogus'], theme: ['default', 'dark', 'redux-color', 'redux', 'redux-dark', 'redux-dark-color', 'classic', 'classic-dark', 'forest', 'neutral', 'base', 'neo', 'neo-dark', 'auto', 'null', 'Dark', 'bogus', '', 5],
  curve: ['basis', 'linear', 'step', 'stepBefore', 'stepAfter', 'monotoneX', 'monotoneY', 'cardinal', 'catmullRom', 'natural', 'bumpX', 'bumpY', 'rounded', 'bogus', 5], groupTitlePosition: null, fontSize: [20, 8, 32, 12.5, '24px', '18', '1.5em', 0, -5, 'abc', '', null], taskFontSize: lengths, titleFontSize: lengths,
  securityLevel: ['loose', 'strict'], maxEdges: [1], htmlLabels: [true, false], secure: [[]], themeCSS: ['.a { fill: red }'],
};
const kinds = {
  color: colours, length: lengths, font: fonts, weight: weights, opacity: [0.5, 0.2, '50%', 0, 1, 2, -1, '0.3', 'x', '', null], flag: [true, false, 'true', 'false', 0, 1, 'x'],
  palette: [['#f96', '#69f', 'gold'], '#f96, #69f, gold', ['red'], [], '', 'nope', ['nope', '#0a0']], padding: [10, 30, '2 * padding', 'padding', '20px', 0, -4, 'x'], filter: ['none', 'drop-shadow(1px 2px 3px rgba(0, 0, 0, 0.4))', 'blur(3px)', 'x', ''],
};
const shared = { theme: 6, fontFamily: 3, fontSize: 4, themeVariables: 0, wrap: 1, curve: 1, markdownAutoWrap: 1, markdownAlwaysOn: 1, look: 1, lineHops: 1, groupTitlePosition: 1, darkMode: 1, htmlLabels: 1, layout: 1, securityLevel: 0.3, secure: 0.3, maxEdges: 0.3, themeCSS: 0.3 };

/** The values to try for a key of config-keys.json, the usual ones first. */
function values(key, spec) {
  if (written[key]) return written[key];
  if (/(?:Colou?r|_color|[Ff]ill|[Ss]troke)$/.test(key) && String(spec.type).includes('string')) return colours;
  if (/FontFamily$|^fontFamily$/.test(key)) return fonts;
  if (/FontWeight$/.test(key)) return weights;
  if (/FontSize$/.test(key)) return lengths;
  if (spec.enum) return [...spec.enum, 'bogus', String(spec.enum[0]).toUpperCase(), '', 5];
  if (spec.type === 'boolean') return [true, false, ...wrong.boolean];
  if (/number|integer/.test(spec.type)) {
    const usual = typeof spec.default === 'number' ? spec.default : 20, whole = value => spec.type === 'integer' || Number.isInteger(usual) && usual > 4 ? Math.round(value) : Math.round(value * 100) / 100;
    return [whole(usual * 1.5) || 10, whole(usual / 2) || 5, usual * 3 || 40, 0, 1, whole(-usual) || -10, `${usual * 2 || 12}`, `${usual * 2 || 12}px`, 2.7, ...wrong.number];
  }
  return ['x', '', 5, null];
}

let table;
export const configKeys = () => table ??= JSON.parse(readFileSync(keysPath, 'utf8'));
const variablesOf = type => Object.entries(configKeys().variables).filter(([, entry]) => entry.by.includes(type === 'wardley' ? 'wardley' : type === 'swimlane' ? 'flowchart' : type === 'yaml' ? 'json' : type === 'c4-beta' ? 'c4beta' : type)).map(([name]) => name);

/** A diagram with settings, as front matter (block or flow style), as an init directive, or as both and as two directives, where each setting names its place. */
function write(body, settings, form) {
  if (form === 'both' || form === 'two') {
    const [first, second] = [0, 1].map(place => settings.filter(([, , at]) => at === place)), rest = second.length ? write(body, second, 'directive') : body;
    return first.length ? write(rest, first, form === 'both' ? 'front' : 'directive') : rest;
  }
  const config = {};
  for (const [at, value] of settings) { let to = config; const keys = at.split('/'); for (const key of keys.slice(0, -1)) to = to[key] ??= {}; to[keys.at(-1)] = value; }
  if (form === 'directive') return `%%{init: ${JSON.stringify(config)}}%%\n${body}`;
  if (form === 'flow') return `---\nconfig: ${JSON.stringify(config)}\n---\n${body}`;
  const block = (object, indent) => Object.entries(object).map(([key, value]) => value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).length ? `${indent}${key}:\n${block(value, indent + '  ')}`
    : `${indent}${key}: ${form === 'bare' && typeof value === 'string' && /^\w[\w .%-]*$/.test(value) ? value : JSON.stringify(value)}\n`).join('');
  return `---\nconfig:\n${block(config, '  ')}---\n${body}`;
}

/** `under` is the theme that the diagram compared with has too. */
const cased = (type, i, base, settings, form, under) => ({ type, module: types[type][1], id: `config/${type} ${i}`, base: `base/${type} ${base}${under ? ` ${under}` : ''}`, settings, form, at: base, under, source: write(types[type][3][base], under ? [['theme', under], ...settings] : settings, form) });

/** One source of a type with the settings given, for tests and by hand. */
export const configCase = (type, settings, base = 0, form = 'front', i = 0) => cased(type, i, base, settings, form);

/** The first `count` sources of each type, by chance from `seed`. With `places` the settings stand in front matter and a directive, or in two directives, and one in three is written in both places with two values. */
export const generatedConfigCases = (count = 40, seed = 13, only = configTypeNames, places = false) => only.flatMap(type => Array.from({ length: count }, (_, i) => {
  const next = random(((seed * 1009 + configTypeNames.indexOf(type)) * 100_003 + i) >>> 0), below = n => Math.floor(next() * n), pick = list => list[below(list.length)];
  // The usual values stand first: half of the picks are from the first third.
  const value = list => next() < 0.5 ? list[below(Math.ceil(list.length / 3))] : pick(list);
  const { sections, top, variables } = configKeys(), section = types[type][0], own = section ? Object.entries(sections[section]) : [], honoured = own.filter(([, spec]) => spec.status === 'honoured'), known = variablesOf(type), all = Object.keys(variables);
  const weighted = Object.entries(shared).filter(([, weight]) => weight), sum = weighted.reduce((total, [, weight]) => total + weight, 0);
  const setting = () => {
    const at = next();
    if (own.length && at < 0.45) { const [key, spec] = pick(next() < 0.9 && honoured.length ? honoured : own); return [`${section}/${key}`, value(values(key, spec))]; }
    if (at < 0.8) { const name = pick(next() < 0.8 && known.length ? known : all); return [`themeVariables/${name}`, value(kinds[variables[name].kind])]; }
    let left = next() * sum; const [key] = weighted.find(([, weight]) => (left -= weight) < 0) ?? weighted[0];
    return [key, value(values(key, top[key] ?? { type: 'boolean' }))];
  };
  const settings = new Map(Array.from({ length: (places ? 2 : 1) + below(4) }, setting));
  if (places) {
    const { sections: ofTypes, top: ofAll, variables: ofThemes } = configKeys(), another = at => { const [group, ...key] = at.split('/'); return value(!key.length ? values(at, ofAll[at] ?? { type: 'boolean' }) : group === 'themeVariables' ? kinds[ofThemes[key[0]].kind] : values(key.join('/'), ofTypes[group][key.join('/')])); };
    const placed = [...settings].flatMap(([at, held]) => next() < 1 / 3 ? [[at, held, 0], [at, another(at), 1]] : [[at, held, below(2)]]);
    return cased(type, i, below(types[type][3].length), placed, next() < 0.8 ? 'both' : 'two');
  }
  return cased(type, i, below(types[type][3].length), [...settings], pick(['front', 'front', 'bare', 'flow', 'directive']));
}));

/** Two usual values and a wrong one: how a kind's values are read is the same for each of its variables. */
const few = list => list.length < 9 ? list : [list[0], list[5], list.find(value => /^(notacolour|abc|heavy|x)$/.test(value)) ?? null];

/** Every key of each type alone with each of the values above, and the theme variables it reads with a few. */
export const eachConfigCase = (only = configTypeNames, form = 'front') => only.flatMap(type => {
  const { sections, top, variables } = configKeys(), section = types[type][0], rows = [
    ...Object.entries(section ? sections[section] : {}).map(([key, spec]) => [`${section}/${key}`, values(key, spec)]), ...Object.keys(shared).filter(key => shared[key]).map(key => [key, values(key, top[key] ?? { type: 'boolean' })]),
    ...variablesOf(type).map(name => [`themeVariables/${name}`, few(kinds[variables[name].kind])])];
  let count = 0;
  return rows.flatMap(([at, list]) => list.flatMap(value => types[type][3].map((_, base) => cased(type, count++, base, [[at, value]], form))));
});

const themes = ['default', 'base', 'dark', 'forest', 'neutral', 'classic', 'classic-dark', 'neo', 'neo-dark', 'redux', 'redux-dark', 'redux-color', 'redux-dark-color'];
/** The colours a theme works its others out from (core/src/theme/spec.ts), which reach every type through them. */
const sources = ['primaryColor', 'secondaryColor', 'tertiaryColor', 'primaryTextColor', 'textColor', 'lineColor', 'primaryBorderColor', 'nodeBorder', 'mainBkg'];
/** Each colour variable a type reads alone, `colour`, under each named theme; for a type outside the layered engine also those a theme works others out from. */
export const themedConfigCases = (only = configTypeNames, colour = '#336699') => only.flatMap(type => {
  let count = 0;
  return [...new Set(variablesOf(type).filter(name => configKeys().variables[name].kind === 'color').concat(isLayered(type) ? [] : sources))].flatMap(name => themes.flatMap(theme => types[type][3].map((_, base) => cased(type, count++, base, [[`themeVariables/${name}`, colour]], 'front', theme))));
});

/** Runs in the page: per word the looks it is drawn in, the widths of the lines, the root's own width, and `seen`, a sum over all that is drawn, as it is drawn: a variable that nothing uses is not in it. */
function looks(list) {
  return list.map(svg => {
    document.body.innerHTML = svg;
    // A line whose points all share an x or a y is the same line however its pieces are cut.
    const straight = d => { const at = d.match(/-?[\d.]+(?:e-?\d+)?/g) ?? [], flat = odd => at.every((value, i) => i % 2 !== odd || Math.abs(value - at[odd]) < 0.02); return /[^MLC\d\s.,e-]/.test(d) || at.length < 4 || !flat(0) && !flat(1) ? d : [...at.slice(0, 2), ...at.slice(-2)].map(value => Math.round(value * 10)).join(); };
    const root = document.querySelector('svg'), words = {}, widths = new Set(), used = new Set([...svg.matchAll(/url\((?:&quot;|["'])?#([^)"'&]+)/g)].map(match => match[1])); let seen = root.getAttribute('viewBox');
    const scaleOf = element => { const at = element.getScreenCTM(), frame = root.getScreenCTM(); return at && frame ? Math.hypot(at.a, at.b) / Math.hypot(frame.a, frame.b) : 1; };
    const walk = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    for (let node; node = walk.nextNode();) {
      const holder = node.parentElement, style = getComputedStyle(holder);
      if (!/\S/.test(node.data) || holder.closest('title,desc,style,defs') || style.display === 'none') continue;
      const look = [Math.round(parseFloat(style.fontSize) * scaleOf(holder) * 10) / 10, style.fontWeight, style.fontStyle, style.fontFamily.split(',').map(name => name.replace(/["']/g, '').trim().toLowerCase()).join()].join(' ');
      for (const word of node.data.trim().split(/\s+/)) (words[word] ??= new Set()).add(look);
    }
    for (const element of root.querySelectorAll('path,rect,circle,ellipse,polygon,polyline,line')) {
      const style = getComputedStyle(element);
      if (element.closest('defs,marker,clipPath,mask') || style.stroke === 'none' || style.display === 'none' || !element.getTotalLength()) continue;
      const width = Math.round(parseFloat(style.strokeWidth) * scaleOf(element) * 100) / 100; if (width) widths.add(width);
    }
    for (const element of root.querySelectorAll('path,rect,circle,ellipse,polygon,polyline,line,text,tspan,stop,image')) {
      const style = getComputedStyle(element), kept = element.closest('marker,linearGradient,radialGradient,pattern,clipPath,mask');
      if (style.display === 'none' || kept && !used.has(kept.id)) continue;
      // The page paints the canvas in Mermaid and the drawing does here.
      if (element.localName === 'rect' && element.getAttribute('width') === '100%') continue;
      const decoration = element.closest('[text-decoration]')?.getAttribute('text-decoration') ?? '', paint = [decoration, style.fill, style.stroke, style.strokeWidth, style.opacity, style.fillOpacity, style.strokeOpacity, style.strokeDasharray, style.filter, style.stopColor, style.transform, style.markerEnd !== 'none'], text = element.localName === 'text' || element.localName === 'tspan';
      seen += '\n' + element.localName + [...element.attributes].filter(({ name }) => /^(?:d|x|y|x1|y1|x2|y2|dx|dy|cx|cy|r|rx|ry|width|height|points|transform)$/.test(name)).map(({ name, value }) => name === 'd' ? straight(value) : value).join() + paint.join() + (text ? [style.fontSize, style.fontWeight, style.fontStyle, style.fontFamily, element.textContent].join() : '');
      for (let at = element.parentElement; at && at !== root; at = at.parentElement) if (at.getAttribute('transform')) seen += at.getAttribute('transform');
    }
    return { seen, words: Object.fromEntries(Object.entries(words).map(([word, set]) => [word, [...set].sort()])), widths: [...widths].sort((a, b) => a - b), gradient: !!root.querySelector('linearGradient'), root: root.style.width === '100%' || /%$/.test(root.getAttribute('width') ?? '100%') ? 'fluid' : 'fixed' };
  });
}

/** What is drawn as a hash: one side's is compared with its own alone. */
const slim = ({ seen, ...side }) => ({ ...side, svg: side.svg && createHash('sha1').update(seen).digest('hex') });
const warningName = text => text.replace(/([a-z0-9])([A-Z])/g, '$1_$2').toUpperCase().replace('C4_BETA', 'C4BETA');
/** Both drawings of each case: `{ ours, theirs, oursWarnings, theirsWarnings, errors }` by id. */
async function draw(cases) {
  const { measureEach } = await import('./size-corpus.mjs'), { default: mermaid } = await import('mermaid13'), fonts = new URL('fonts/', import.meta.resolve('mermaid13'));
  // The tables Diagramma ships (the ruling on redux text widths and authored font families), so that both sides measure text alike.
  mermaid.initialize({ fontTables: ['recursive', 'trebuchet-ms', 'verdana'].map(name => JSON.parse(readFileSync(new URL(`${name}.json`, fonts), 'utf8'))) });
  const drawn = []; for (let at = 0; at < cases.length; at += 2000) drawn.push(...(await measureEach(cases.slice(at, at + 2000), looks)).map(({ theirs, ours, ...entry }) => ({ ...entry, theirs: slim(theirs), ours: slim(ours) })));
  return new Map(drawn.map(entry => [entry.id, { ...entry, diagnostics: entry.diagnostics.split('\n').filter(Boolean).map(line => /^(\w+): (\w+)/.exec(line)).map(([, severity, code]) => ({ severity, code: warningName(code) })) }]));
}

/** A family of Mermaid's is followed in Diagramma's list by the ones it is measured with, or stands behind another name of the same face. */
const sameFamily = (their, our, written) => their[0] === our[0] || our.includes(their[0]) && !written.includes(our[0]);

/** What the settings of one case changed on one side and not on the other, as `{ kind: detail }`. */
function differences(entry, drawn, base, layered, lacking) {
  const found = {}, { theirs, ours } = drawn;
  if (!theirs.svg !== !ours.svg) return { accept: theirs.svg ? `refused ${drawn.diagnostics.filter(item => item.severity === 'Error').map(item => item.code)}` : `extra ${theirs.error}` };
  if (!theirs.svg) return found;
  const off = (a, b) => Math.max(Math.abs(a[0] - b[0]), Math.abs(a[1] - b[1])), show = size => size.map(value => Math.round(value * 10) / 10).join('x');
  const moved = [base.theirs, base.ours].map((side, i) => side.svg !== [theirs, ours][i].svg);
  if (!layered && off(theirs.size, ours.size) > 1 && off(base.theirs.size, base.ours.size) <= 1) found.size = `${show(theirs.size)} drawn ${show(ours.size)}`;
  if (layered) {
    const [their, our] = [base.theirs, base.ours].map((side, i) => off(side.size, [theirs, ours][i].size) > 1);
    if (their !== our) found.sizeEffect = their ? `theirs only: ${show(base.theirs.size)} to ${show(theirs.size)}` : `ours only: ${show(base.ours.size)} to ${show(ours.size)}`;
  }
  for (const set of ['text', 'fill', 'stroke']) {
    const missing = lacking(lacking(theirs[set], ours[set]), lacking(base.theirs[set], base.ours[set])), extra = lacking(lacking(ours[set], theirs[set]), lacking(base.ours[set], base.theirs[set]));
    if (missing.length || extra.length) found[set] = `${missing.map(colour => `(${colour})`).join('') || '-'} drawn ${extra.map(colour => `(${colour})`).join('') || '-'}`;
  }
  // A sankey band is a line as wide as its value in Mermaid and a filled shape here: one colour, whichever it paints.
  const bands = found.stroke?.split(' drawn ')[0];
  if (entry.type === 'sankey' && bands && found.fill === `- drawn ${bands}` && found.stroke.endsWith(' drawn -')) { delete found.fill; delete found.stroke; }
  const names = ['size', 'weight', 'style', 'family'], written = JSON.stringify(entry.settings).toLowerCase();
  for (const [word, their] of Object.entries(theirs.words)) {
    const our = ours.words[word], split = looks => looks.map(look => { const [size, weight, style, ...rest] = look.split(' '); return [size, weight, style, rest.join(' ')]; });
    if (!our || !base.theirs.words[word] || !base.ours.words[word]) continue;
    const a = split(their), b = split(our), c = split(base.theirs.words[word]), d = split(base.ours.words[word]);
    names.forEach((name, i) => {
      const set = rows => [...new Set(rows.map(row => row[i]))].sort(), same = (x, y) => x.length === y.length && x.every((value, at) => value === y[at] || i === 0 && Math.abs(value - y[at]) <= 0.6 || i === 3 && sameFamily(value.split(','), y[at].split(','), written));
      if (!same(set(a), set(b)) && same(set(c), set(d))) found[`font-${name}`] ??= `${word}: ${set(a)} drawn ${set(b)}`;
    });
  }
  // The neo themes outline an entity and its column rules in one path with the theme's gradient; Diagramma draws each rule as a line in the gradient's colour there.
  if (entry.type === 'er' && found.stroke?.startsWith('- ') && ours.gradient && theirs.gradient) delete found.stroke;
  if (String(theirs.widths) !== String(ours.widths) && String(base.theirs.widths) === String(base.ours.widths)) found.lines = `${theirs.widths} drawn ${ours.widths}`;
  if (theirs.root !== ours.root && entry.settings.some(([at]) => at.endsWith('useMaxWidth'))) found.root = `${theirs.root} drawn ${ours.root}`;
  // `markdownAlwaysOn` sends a label without markdown another way through Mermaid's renderer: the same words and looks, placed by the baseline.
  if (entry.settings.some(([at]) => at.endsWith('markdownAlwaysOn')) && !Object.keys(found).length) moved[0] = moved[1];
  if (moved[0] !== moved[1]) found.effect = moved[0] ? 'theirs only' : 'ours only';
  // An architecture arrowhead keeps its size here, so none is reported as shrunk.
  // Diagramma says of a value it cannot use NotRendered, or that the theme or a style dropped it, where Mermaid has a code per type or none; what counts is that a value
  // Mermaid speaks up about is not passed over in silence.
  const codes = [theirs.warnings.map(warning => warning.code), drawn.diagnostics.filter(item => item.severity !== 'Error').map(item => item.code)].map(codes => [...new Set(codes.map(code => /_(CONFIG|COLOR)_(INVALID|IGNORED)$|^(THEME|ICON)_UNAVAILABLE$|^(LAYOUT|CURVE)_UNKNOWN$|^JOURNEY_CONFIG$|^(THEME_VARIABLE|STYLE_VALUE)_DROPPED$|^PIE_HOVER_IGNORED$|^ICON_NOT_RENDERED$/.test(code) ? 'NOT_RENDERED' : code).filter(code => !/_NOT_INSTALLED$|^ARCHITECTURE_ARROW_SHRUNK$/.test(code)))].sort());
  const [silent, own] = [codes[0].filter(code => !codes[1].includes(code)), codes[1].filter(code => !codes[0].includes(code) && code !== 'NOT_RENDERED')];
  if (codes[1].includes('NOT_RENDERED') && !theirs.warnings.length) entry.alone = drawn.diagnostics.find(item => item.severity !== 'Error').code;
  if (silent.length || own.length) found.warnings = `${silent.join('+') || '-'} given ${own.join('+') || '-'}`;
  return found;
}

// What a ruling of deliberate-differences.json explains, by its `output`: the setting that is left when a source is reduced, and its value.
/** Whether a found size, "802x404 drawn 805x404", is within `most` px each way. */
const nearby = (size, most) => { const [a, b] = size.split(' drawn ').map(part => part.split('x').map(Number)); return a.every((value, at) => Math.abs(value - b[at]) <= most); };
/** Whether each text colour found, "(0,0,0) drawn (255,255,255)", reaches 4.5:1 on the fill `value` as drawn here, and 13.0.0's, where it is another, does not. */
const readable = (text, value) => {
  const shine = rgb => rgb.map(part => (part /= 255) <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4).reduce((sum, part, at) => sum + part * [0.2126, 0.7152, 0.0722][at], 0), hex = /^#([0-9a-f]{6})$/i.exec(value)?.[1]; if (!text || !hex) return false;
  const ground = shine([0, 2, 4].map(at => parseInt(hex.slice(at, at + 2), 16))), ratio = colour => { const own = shine(colour.match(/\d+/g).map(Number)); return (Math.max(own, ground) + 0.05) / (Math.min(own, ground) + 0.05); };
  const [theirs, ours] = text.split(' drawn ').map(side => side.match(/\([^)]*\)/g) ?? []); return ours.length > 0 && ours.every(colour => ratio(colour) >= 4.5) && theirs.every(colour => ratio(colour) < 4.5);
};
/** Whether only texts differ, and all that is drawn otherwise here is black or white: a theme's ink that does not read on what the author's colour made of a fill. */
const plainInk = found => only(found, 'text', 'effect') && /drawn (?:\((?:0,0,0|255,255,255)\))+$/.test(found.text ?? '');
const only = (found, ...kinds) => Object.keys(found).every(kind => kinds.includes(kind));
const rulings = [
  ["text on an author's fill", (at, value, { found }) => /\/(?:mainBkg|clusterBkg|primaryColor|fillType\d|stateBkg|compositeTitleBackground|canvasNodeBkg|(?:activeTask|doneTask|crit)BkgColor)$/.test(at) && only(found, 'text', 'effect') && readable(found.text, value)],
  ["text on an author's fill", (at, value, { type, found }) => (/^(?:journey|gitgraph|treemap)$/.test(type) && /\/(?:primaryColor|secondaryColor|tertiaryColor|mainBkg|fillType\d|primaryTextColor|cScaleLeafLabel0|treemapLeafLabelColor)$/.test(at) || type === 'gantt' && at.endsWith('/mainBkg')) && plainInk(found)],
  // White is no new colour there: the neutral theme's note has it.
  ["text on an author's fill", (at, value, { type, found }) => type === 'state' && at.endsWith('/mainBkg') && only(found, 'text') && found.text === '(17,17,17) drawn -'],
  ['gantt, the name on a critical bar', (at, value, { type, found }) => type === 'gantt' && /\/(?:textColor|taskTextColor)$/.test(at) && found.text === '(0,0,0) drawn -' && only(found, 'text', 'fill')],
  ['a row, a message or a branch in the colour that names it', (at, value, { type, found }) => (type === 'er' && /\/row(?:Alt)?Bkg$/.test(at) || type === 'sequence' && at.endsWith('/linkInkColor') || type === 'mindmap' && /\/mindmapSection(?:Fill|Border)\d+$/.test(at)) && only(found, 'text', 'fill', 'stroke', 'effect')],
  ['a style colour only a browser resolves', (at, value) => /^\s*(?:currentColor|inherit)\s*$|^\s*(?:light-dark|var)\(/i.test(value)],
  ['a text colour that paints nothing', (at, value) => /^\s*(?:none|transparent)\s*$/i.test(value) && /[tT]ext|Label|[tT]itle|sequenceNumber|ruleName|RuleName|Description|zenumlComment|json(?:Key|String|Number|Boolean|Null|Summary|Collapsed)Color/.test(at) && !/Bkg|Background|Border/.test(at)],
  ['JSON and YAML authored text colours', (at, value, { type }) => /^(?:json|yaml)$/.test(type) && /json(?:HeaderText|Key|String|Number|Boolean|Null|Summary|BoxBkg)/.test(at)],
  ['JSON and YAML theme text on an authored fill', (at, value, { type, found }) => /^(?:json|yaml)$/.test(type) && /\/(?:jsonHeaderBkg\d+|mainBkg|primaryColor|tertiaryColor|textColor)$/.test(at) && (only(found, 'text') && at.includes('jsonHeader') || plainInk(found))],
  ['C4 element text in the classic themes', (at, value, { type, found }) => type === 'c4' && (at.endsWith('theme') && only(found, 'text') || /\/(?:textColor|c4EdgeLabel(?:Background|Color))$/.test(at) && found.text === '- drawn (0,0,0)' && only(found, 'text'))],
  ['top-level treemap leaf', (at, value, { type, found }) => type === 'treemap' && (at.endsWith('theme') || /\/(?:primary(?:Color|BorderColor)|nodeBorder|mainBkg)$/.test(at)) && only(found, 'text', 'stroke', 'effect')],
  ['gantt, days left out in the dark theme', (at, value, { type, under, found }) => type === 'gantt' && (at.endsWith('theme') && /dark/.test(value) || at.endsWith('/textColor') && /dark/.test(under)) && only(found, 'fill')],
  ['venn circles in the dark redux and neo themes', (at, value, { type, under }) => type === 'venn' && /^(?:redux-dark|neo-dark)$/.test(under) && /\/(?:venn\d|primaryColor|background)$/.test(at) || type === 'venn' && at.endsWith('theme') && /^(?:redux-dark|neo-dark)/.test(value)],
  ['an ink worked out from a colour function', (at, value, { found }) => (at.startsWith('themeVariables/') || at.endsWith('_bg_color')) && /^\s*(?:(?:lab|lch|oklab|oklch|color|color-mix|hwb)\(|(?:rgb|hsl)a?\([^,]*\))/.test(value) && only(found, 'text', 'effect')],
  ['a label on an edge label background that paints nothing', (at, value, { found }) => /(?:EdgeLabel|relationLabel|edgeLabel)Background$/.test(at) && /^\s*(?:none|transparent)\s*$/i.test(value) && only(found, 'text', 'fill', 'effect')],
  ['a page, a set or a box whose colour is `none` or `transparent`', (at, value, { type, found }) => /\/(?:background|venn\d|clusterBkg|canvasItemBkg|c4ContainerBgColor)$/.test(at) && /^\s*(?:none|transparent)\s*$/i.test(value)],
  ["ER text on an author's `mainBkg`", (at, value, { type, found }) => type === 'er' && at.endsWith('/mainBkg') && only(found, 'text')],
  ['a `themeVariables.fontFamily` that cannot be used, beside a `fontFamily`', (at, value) => at === 'themeVariables/fontFamily' && (typeof value === 'number' || value === '' || /;/.test(value))],
  ["an author's colour under `usecase.colorScheme: rotate`", (at, value, { type, found }) => type === 'usecase' && /\/usecase(?:Actor)?(?:Bkg|Border)$/.test(at) && only(found, 'fill', 'stroke')],
  ["an author's `jsonBorder` or `jsonHeaderBkg` slot in a theme without a palette", (at, value, { type, found }) => /^(?:json|yaml)$/.test(type) && /\/json(?:Border|HeaderBkg)\d+$/.test(at) && only(found, 'stroke', 'fill', 'text', 'effect')],
  ['timeline `fontSize`', (at, value, { type }) => type === 'timeline' && at === 'fontSize'],
  ['a setting of the wrong kind', (at, value) => /(?:ignoreCrossLaneEdges|showIcons|showGrid|showSequenceNumbers|mirrorActors)$/.test(at) && typeof value !== 'boolean' || /json\/(?:maxValueWidth|collapseDepth)$/.test(at) && !(typeof value === 'number' && value >= 0)],
  ["branch names the classic themes' ink cannot be read in", (at, value, { type, found }) => type === 'gitgraph' && at.endsWith('theme') && /^(?:classic-dark|forest)$/.test(value) && only(found, 'text')],
  ['treemap section labels', (at, value, { type, under, found }) => type === 'treemap' && (at.endsWith('/primaryTextColor') && /^(?:neo|redux)-dark$/.test(under) || at.endsWith('/textColor') && under === 'classic') && only(found, 'text', 'effect')],
  ["an author's `requirementBorderColor` in the neo themes", (at, value, { type, under }) => type === 'requirement' && at.endsWith('requirementBorderColor') && /^neo/.test(under)],
  ['sequence numbers on a mid grey line', (at, value, { type, found }) => type === 'sequence' && /\/(?:signalColor|textColor|primaryTextColor|lineColor|lineTextColor)$/.test(at) && only(found, 'text', 'effect')],
  ['journey labels in the classic-dark theme', (at, value, { type, found }) => type === 'journey' && at.endsWith('theme') && value === 'classic-dark' && only(found, 'text')],
  ["event model lane label on an author's lane band", (at, value, { type, found }) => type === 'eventmodeling' && at.endsWith('emSwimlaneBackgroundOdd') && only(found, 'text')],
  ["event model text on an author's box", (at, value, { type, found }) => type === 'eventmodeling' && /\/em(?:Event|Command|Ui|Processor|ReadModel)Fill$/.test(at) && only(found, 'text')],
  ['a pale xychart line', (at, value, { type, found }) => type === 'xychart' && at.endsWith('theme') && /^(?:redux|redux-color|neo)$/.test(value) && only(found, 'stroke')],
  ['the room of a participant hidden by `sequence.hideUnusedParticipants`', (at, value, { type }) => type === 'sequence' && at.endsWith('hideUnusedParticipants') && value === true],
  ['lane spacing', (at, value, { type, found }) => type === 'gitgraph' && /(?:rotateCommitLabel|commitLabelFontSize|gitLaneShift)$/.test(at) && only(found, 'size', 'effect')],
  ['commit labels and tags round a larger `gitCommitRadius`', (at, value, { type, found }) => type === 'gitgraph' && at.endsWith('gitCommitRadius') && only(found, 'size')],
  ['text at weight 600', (at, value, { type, found }) => /^(?:gitgraph|timeline|eventmodeling|mindmap)$/.test(type) && /[fF]ontWeight$/.test(at) && /^(?:bold|700)$/.test(value) && only(found, 'effect')],
  ['lane label wider than its column', (at, value, { type, found }) => type === 'eventmodeling' && /emSwimlaneLabel(?:FontSize|LetterSpacing)$/.test(at) && only(found, 'size', 'effect')],
  ['top-level treemap leaf', (at, value, { type, found }) => type === 'treemap' && at.endsWith('treemapLeafStrokeWidth') && only(found, 'size')],
  ['a venn canvas under 320 px wide', (at, value, { type }) => type === 'venn' && /^venn\/(?:width|height)$/.test(at) && value < 320],
  ['`displayMode: compact` beside a label', (at, value, { type, found }) => type === 'gantt' && at.endsWith('displayMode') && value === 'compact' && only(found, 'size')],
  ['Journey cards with many people, or set very narrow', (at, value, { type }) => type === 'journey' && /^journey\/(?:width|maxLabelWidth)$/.test(at) && value < 30],
  ['the faces of a journey with tall cards', (at, value, { type, found }) => type === 'journey' && at === 'journey/height' && value > 100 && only(found, 'size')],
  ['narrow packet field', (at, value, { type }) => type === 'packet' && /^packet\/(?:bitWidth|rowHeight|bitsPerRow)$/.test(at) && value <= 16],
  ['small quadrant chart', (at, value, { type, found }) => type === 'quadrant' && /\/chart(?:Width|Height)$/.test(at) && value < 200 && only(found, 'size')],
  ['small cynefin canvas', (at, value, { type, found }) => type === 'cynefin' && (/\/(?:width|height|padding)$/.test(at) && value < 25 || at.endsWith('cynefinDomainFontSize')) && only(found, 'size')],
  ['configuration numbers', (at, value, { type }) => type === 'xychart' && at.endsWith('plotReservedSpacePercent') && !(value >= 0 && value <= 100)],
  ['the canvas of an xychart, wardley map or gantt chart', (at, value, { type, found }) => only(found, 'size') && (type === 'xychart' && /\/(?:showLabel|axisLineWidth)$/.test(at)
    || type === 'wardley' && /\/(?:padding|axisFontSize)$/.test(at) || type === 'gantt' && /\/(?:left|right|gridLineStart)Padding$/.test(at))],
  ['radar labels over the wheel', (at, value, { type, found }) => type === 'radar' && /\/axis(?:Scale|Label)Factor$/.test(at) && found.fill === '- drawn (255,255,255)' && only(found, 'fill')],
  ['a `themeVariables.fontFamily` that ends in `sans-serif`', (at, value) => at === 'themeVariables/fontFamily' && /\bsans-serif\b/.test(value)],
  ['a half transparent theme colour', (at, value, { found }) => at.startsWith('themeVariables/') && /^\s*(?:#[0-9a-f]{6}(?!ff)[0-9a-f]{2}|#[0-9a-f]{3}(?!f)[0-9a-f]|(?:rgb|hsl)a?\(.*[,/]\s*0?\.\d+\s*\))\s*$/i.test(value) && only(found, 'text', 'fill', 'stroke', 'effect')],
  ['`treeViewLabelFontSize` in `em`', (at, value, { type }) => type === 'treeview' && at.endsWith('treeViewLabelFontSize') && /(?:em|ex|%)$/.test(value)],
  ['a use case diagram at font weight 1000', (at, value, { type, found }) => type === 'usecase' && at.endsWith('FontWeight') && +value === 1000 && only(found, 'font-weight', 'effect')],
  ['the label of a message whose receiver becomes active', (at, value, { type, found }) => type === 'sequence' && (at.endsWith('messageAlign') && value === 'center' && only(found, 'effect')
    || /(?:^|\/)(?:width|actorMargin|messageFontSize|messageFontFamily|fontFamily|fontSize)$/.test(at) && only(found, 'size') && nearby(found.size, 4))],
  ['the title over a frame round participants', (at, value, { type, found }) => type === 'sequence' && /\/(?:boxMargin|diagramMarginY)$/.test(at) && only(found, 'size') && nearby(found.size, 10)],
  ['ZenUML participants repeated at the foot', (at, value, { type, found }) => type === 'zenuml' && at.endsWith('mirrorActors') && value === true && only(found, 'size')],
  ['sizes with no room for their own parts', (at, value) => /(?:width|height|margin|margin[XY]|padding|padding[XY]|size|length|spacing)$/i.test(at) && (value === '' || /^(?:number|string)$/.test(typeof value) && +value < 3 || at === 'gantt/useWidth' && value <= 60)],
  ['the root size without `useMaxWidth`', (at, value) => at.endsWith('useMaxWidth') && value === null],
];

/** Compares the cases; each gets `found`, and `ruled` when a ruling explains it, which the counts leave out. A failing one with several settings is tried without each, and keeps the least that fails the same way. */
export async function compareConfig(cases) {
  const { lacking } = await import('./size-corpus.mjs'), bases = [...new Map(cases.map(entry => [entry.base, { id: entry.base, source: entry.under ? write(types[entry.type][3][entry.at], [['theme', entry.under]], 'front') : types[entry.type][3][entry.at] }])).values()];
  const drawnBases = await draw(bases), judge = async entries => {
    const drawn = await draw(entries);
    return entries.map(entry => { const found = differences(entry, drawn.get(entry.id), drawnBases.get(entry.base), isLayered(entry.type), lacking); return { ...entry, theirs: !!drawn.get(entry.id).theirs.svg, found }; });
  };
  const results = await judge(cases);
  // The least settings that still fail in the first way they fail. What a ruling explains of them is taken out, and the rest judged again.
  for (let left = results.filter(entry => Object.keys(entry.found).length).map(entry => ({ entry, settings: entry.settings, found: entry.found })); left.length;) {
    let open = left;
    for (const item of open) item.least = item.settings, item.leastFound = item.found;
    open = open.filter(item => item.settings.length > 1).map(item => ({ item, settings: item.settings, found: item.found }));
    while (open.length) {
      const tries = open.flatMap((at, index) => at.settings.map((_, drop) => ({ ...cased(at.item.entry.type, 0, at.item.entry.at, at.settings.toSpliced(drop, 1), at.item.entry.form, at.item.entry.under), id: `${index}/${drop}`, item: index }))), next = [];
      for (const [index, tried] of Map.groupBy(await judge(tries), entry => entry.item)) {
        const { item, found } = open[index], want = Object.keys(found)[0], hit = tried.find(entry => want in entry.found);
        if (!hit) continue;
        Object.assign(item, { least: hit.settings, leastFound: hit.found });
        if (hit.settings.length > 1) next.push({ item, settings: hit.settings, found: { [want]: hit.found[want] } });
      }
      open = next;
    }
    const again = [];
    for (const { entry, settings, least, leastFound } of left) {
      const by = least.find(([at, value]) => rulings.some(([, test]) => test(at, value, { ...entry, settings: least, found: leastFound })));
      if (!by) { Object.assign(entry, { least, leastFound }); continue; }
      entry.ruled ??= rulings.find(([, test]) => test(by[0], by[1], { ...entry, settings: least, found: leastFound }))[0];
      const rest = settings.filter(setting => setting !== by);
      if (rest.length) again.push({ ...cased(entry.type, 0, entry.at, rest, entry.form, entry.under), id: `again/${again.length}`, of: entry }); else entry.found = {};
    }
    left = (await judge(again)).map(({ of, settings, found }) => { if (!Object.keys(found).length) of.found = {}; return { entry: of, settings, found }; }).filter(item => Object.keys(item.found).length);
  }
  for (const entry of results) if (entry.ruled && Object.keys(entry.found).length) entry.ruled = undefined;
  return results;
}

/** Per type: the sources, those both draw, and how many differ in each kind. */
export const configTable = results => [...Map.groupBy(results, entry => entry.type)].map(([type, all]) => {
  const count = (...names) => all.filter(entry => names.some(name => name in entry.found)).length;
  return { type, sources: all.length, theirs: all.filter(entry => entry.theirs).length, accept: count('accept'), size: count('size'), effect: count('effect', 'sizeEffect'), colours: count('text', 'fill', 'stroke'), fonts: count('font-size', 'font-weight', 'font-style', 'font-family'),
    lines: count('lines'), root: count('root'), warnings: count('warnings'), ruled: all.filter(entry => entry.ruled).length, same: all.filter(entry => !Object.keys(entry.found).length && !entry.ruled).length };
});

async function record(checkout) {
  const load = file => import(pathToFileURL(path.join(path.resolve(checkout), 'packages', file)).href), { configSchema: schema } = await load('language-service/src/generated/config-schema.gen.ts');
  const at = ref => ref.slice(2).split('/').reduce((node, part) => node[part], schema), resolved = node => node.$ref ? { ...resolved(at(node.$ref)), ...node, $ref: undefined } : node;
  const properties = node => ({ ...node.$ref ? properties(at(node.$ref)) : {}, ...Object.assign({}, ...(node.allOf ?? []).map(properties)), ...node.properties });
  const spec = node => { const { type, enum: names, anyOf, oneOf, default: usual, minimum, maximum, 'x-mermaid': note } = resolved(node); return { type: type ?? (anyOf ?? oneOf ? 'any' : 'any'), ...names ? { enum: names } : {}, ...usual !== undefined ? { default: usual } : {}, ...minimum !== undefined ? { minimum } : {}, ...maximum !== undefined ? { maximum } : {}, status: note?.status ?? 'none' }; };
  const sections = {}, top = {}, variables = {};
  for (const [name, node] of Object.entries(properties(schema))) {
    if (name === 'themeVariables') continue;
    const own = Object.entries(properties(node.$ref || node.allOf ? node : {})).flatMap(([key, child]) => /AxisConfig/.test(JSON.stringify([child.$ref, child.allOf])) ? Object.entries(properties(child)).filter(([inner]) => inner !== '$ref').map(([inner, leaf]) => [`${key}/${inner}`, spec(leaf)]) : [[key, spec(child)]]);
    if (own.length) sections[name] = Object.fromEntries(own); else top[name] = spec(node);
  }
  const add = found => { for (const [name, { kind, usedBy }] of Object.entries(found ?? {})) variables[name] = { kind, by: [...new Set([...variables[name]?.by ?? [], ...usedBy])] }; };
  add((await load('core/src/theme/vocabulary.ts')).THEME_VARIABLES);
  for (const name of (await readdir(path.join(checkout, 'packages'))).filter(name => name.startsWith('diagram-')).sort()) add((await load(`${name}/src/theme/vocabulary.ts`).catch(() => ({}))).THEME_VARIABLES);
  const lines = object => `{\n${Object.entries(object).map(([name, value]) => `  ${JSON.stringify(name)}: ${JSON.stringify(value)}`).join(',\n')}\n }`;
  await writeFile(keysPath, `{\n "sections": {\n${Object.entries(sections).map(([name, keys]) => `  ${JSON.stringify(name)}: ${lines(keys).replaceAll('\n', '\n ')}`).join(',\n')}\n },\n "top": ${lines(top)},\n "variables": ${lines(variables)}\n}\n`);
  console.log(`${Object.keys(sections).length} sections, ${Object.keys(top).length} shared keys, ${Object.keys(variables).length} theme variables`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  const has = name => process.argv.includes(name), option = (name, other) => has(name) ? process.argv[process.argv.indexOf(name) + 1] : other, seed = Number(option('--seed', 13));
  if (has('--record')) { await record(option('--source-root')); process.exit(); }
  if (has('--print')) { const at = process.argv.indexOf('--print'); console.log(generatedConfigCases(Number(process.argv[at + 2]) + 1, seed, [process.argv[at + 1]], has('--places')).at(-1).source); process.exit(); }
  const only = option('--type')?.split(','); let cases = has('--themes') ? themedConfigCases(only) : has('--each') ? eachConfigCase(only, option('--form', 'front')) : generatedConfigCases(Number(option('--count', 40)), seed, only, has('--places'));
  if (has('--key')) { const wanted = new RegExp(option('--key')); cases = cases.filter(entry => entry.settings.some(([at]) => wanted.test(at))); }
  const results = await compareConfig(cases), rows = configTable(results), keys = Object.keys(rows[0]);
  console.log(`| ${keys.join(' | ')} |\n|${'---|'.repeat(keys.length)}`);
  for (const row of [...rows, Object.fromEntries(keys.map(key => [key, key === 'type' ? 'all' : rows.reduce((sum, row) => sum + row[key], 0)]))]) console.log(`| ${Object.values(row).join(' | ')} |`);
  const say = entry => `${entry.id} [${entry.at}] ${entry.under ? `${entry.under} ` : ''}${entry.form === 'both' || entry.form === 'two' ? `${entry.form} ${JSON.stringify(entry.least ?? entry.settings)}` : JSON.stringify(Object.fromEntries(entry.least ?? entry.settings))}: ${Object.entries(entry.leastFound ?? entry.found).map(([kind, detail]) => `${kind} ${detail}`).join('; ').slice(0, 300)}`;
  const failing = results.filter(entry => Object.keys(entry.found).length);
  if (has('--causes')) {
    const causes = Map.groupBy(failing, entry => `${Object.keys(entry.leastFound ?? entry.found).join('+')} ${(entry.least ?? entry.settings).map(([at]) => at).sort().join(' & ')}`);
    for (const [cause, entries] of [...causes].sort((a, b) => b[1].length - a[1].length).slice(0, Number(option('--list', 60)))) console.log(`${entries.length} ${cause} | ${say(entries[0])}`);
  } else for (const entries of Object.values(Object.groupBy(failing, entry => entry.type))) for (const entry of entries.slice(0, Number(option('--list', 5)))) console.log(say(entry));
  if (option('--json')) await writeFile(option('--json'), JSON.stringify(results));
  process.exit();
}
