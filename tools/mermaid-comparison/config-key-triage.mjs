// Re-runs the render-diff half of config-key-gaps.txt's triage: each key of the table rendered by Mermaid 13.0.0 with
// and without it, on a diagram of its type, and the SVGs compared byte for byte.
//
//   node config-key-triage.mjs        prints `section.key SAME|DIFF values` per key
import mermaid from 'mermaid13';
import { readFileSync } from 'node:fs';
const table = readFileSync(new URL('config-key-gaps.txt', import.meta.url), 'utf8')
  .split('\n').filter(l => l && !l.startsWith('#')).map(l => l.split(/\s+/)[0]);
const bySection = new Map();
for (const full of table) {
  const sec = full.startsWith('(top).') ? '(top)' : full.slice(0, full.indexOf('.'));
  const key = full.slice(sec.length + 1);
  if (!bySection.has(sec)) bySection.set(sec, []);
  bySection.get(sec).push(key);
}
const TYPES = { '(top)': { darkMode: 'boolean', deterministicIds: 'boolean', arrowMarkerAbsolute: 'boolean', legacyMathML: 'boolean',
  forceLegacyMathML: 'boolean', markdownAutoWrap: 'boolean' } };
const typeOf = (sec, key) => TYPES[sec]?.[key] ?? (/^(show|use(Debug)?Layout$|compact|randomize|rightAngles|forceMenus|disable|ignore|optimize|automatic)/.test(key)
  && key !== 'useWidth' ? 'boolean' : /Font$/.test(key) ? 'obj-or-str' : /Colours$/.test(key) ? 'array'
  : /(Color|Fill|Stroke|_color|_fill|_border_color|theme|layout|curve|Family|Placement|Align|Direction|Factor|Seed|Pack|Algorithm|logLevel)$/.test(key) || key === 'stroke' || key === 'fill' ? 'string' : 'number');
const S = {
  '(top)': 'flowchart LR\nA["**bold** long label text that might wrap if auto wrap is on and it is long enough"] --> B\nB --> C',
  ascii: 'flowchart LR\nA --> B',
  flowchart: 'flowchart LR\nA --> B\nB --> C\nC --> A',
  swimlane: 'swimlane-beta LR\nsubgraph L1\nA\nend\nsubgraph L2\nB\nC\nend\nA --> C\nB --> A',
  agentflow: 'agentflow-beta LR\nA --> B\nB --> C',
  sequence: 'sequenceDiagram\nparticipant A\nparticipant B\nA->>B: hello there\nNote over A,B: a note\nB-->>A: reply\nactivate A\nA->>A: self\ndeactivate A',
  gantt: 'gantt\ndateFormat YYYY-MM-DD\nsection S\nA :a1, 2024-01-01, 3d\nB :after a1, 2d',
  journey: 'journey\ntitle T\nsection S\nA: 5: Me, You\nB: 3: Me\nsection R\nC: 1: You',
  timeline: 'timeline\ntitle T\nsection S1\n2020 : a : b\n2021 : c\nsection S2\n2022 : d',
  class: 'classDiagram\nclass A {\n+int x\n+go() void\n}\nclass B\nA <|-- B\nA --> C : uses\nnote for A "n"',
  state: 'stateDiagram-v2\n[*] --> A\nA --> B : go\nstate B {\n[*] --> C\nC --> [*]\n}\nB --> F\nstate F <<fork>>\nF --> D\nnote right of A : n\nD --> [*]',
  er: 'erDiagram\nA ||--o{ B : has\nA {\nint id\nstring name\n}',
  pie: 'pie\n"a":1\n"b":2',
  quadrantChart: 'quadrantChart\nx-axis L --> H\ny-axis L --> H\nP: [0.3, 0.6]',
  xyChart: 'xychart\nx-axis [a, b]\nbar [1, 2]',
  requirement: 'requirementDiagram\nrequirement r {\nid: 1\ntext: t\nrisk: high\nverifymethod: test\n}\nelement e {\ntype: simulation\n}\ne - satisfies -> r',
  architecture: 'architecture-beta\ngroup g(cloud)[G]\nservice a(server)[A] in g\nservice b(database)[B] in g\na:R --> L:b',
  mindmap: 'mindmap\nroot\n  a\n  b\n    c',
  ishikawa: 'ishikawa\nProblem\n  Cause A\n    Sub\n  Cause B',
  treemap: 'treemap-beta\n"A"\n  "a1": 10\n  "a2": 20\n"B": 5',
  kanban: 'kanban\ncol\n  a[Task]\ncol2\n  b[Other]',
  gitGraph: 'gitGraph\ncommit\nbranch dev\ncommit\ncheckout main\ncommit\nmerge dev',
  c4: 'C4Context\nPerson(p, "P", "d")\nPerson_Ext(pe, "PE")\nSystem(s, "S", "d")\nSystem_Ext(se, "SE")\nSystemDb(db, "DB")\nSystemQueue(q, "Q")\nBoundary(b, "B") {\nSystem(s2, "S2")\n}\nRel(p, s, "uses")',
  c4beta: 'c4-beta\nperson p "Read"\nsoftwareSystem s "Save"\np --> s : "Use"',
  sankey: 'sankey\nA,B,10\nB,C,5',
  packet: 'packet\n0-7: "a"\n8-15: "b"',
  block: 'block\ncolumns 2\na b\nc',
  eventmodeling: 'eventmodeling\ntf 01 ui Screen\ntf 02 cmd Start\ntf 03 evt Started ->> 02',
  treeView: 'treeView-beta\n"root"\n  "a.ts"\n  "b"\n    "c.md"',
  radar: 'radar-beta\naxis a, b, c\ncurve x{1, 2, 3}',
  usecase: 'usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase',
  venn: 'venn-beta\nset A\nset B\nunion A,B',
  'wardley-beta': 'wardley-beta\ntitle T\ncomponent A [0.5, 0.5]\ncomponent B [0.3, 0.7]\nA -> B',
  cynefin: 'cynefin-beta\nclear "Routine"\ncomplex "Explore"',
  railroad: 'railroad-beta\nlist = sequence(terminal("["), optional(nonterminal("item")), zeroOrMore(choice(terminal(","), special("gap"))), oneOrMore(terminal("]")));',
};
const pick = (sec, key, type) => {
  const specials = {
    theme: 'dark', layout: 'elk', curve: 'step', textPlacement: 'tspan', messageAlign: 'left', layoutDirection: 'LR',
    edgeLengthFactor: '50', logLevel: 'debug', deterministicIDSeed: 'xyzzy', altFontFamily: 'Courier New', padding: type.includes('string') ? '40' : 40,
    defaultIconPack: 'mdi', layoutAlgorithm: 'tidy-tree', taskFontFamily: 'Courier New', actorFontFamily: 'Courier New',
    usecaseFontFamily: 'Courier New', fontFamily: 'Courier New', stroke: '#ff0000', fill: '#ff0000', taskFontSize: 30,
    rect_border_size: '7px',
  };
  if (key in specials) return specials[key];
  if (type === 'boolean') return 'FLIP';
  if (type === 'array') return ['#ff0000', '#00ff00', '#0000ff'];
  if (type === 'obj-or-str') return { fontSize: 31, fontFamily: 'Courier New', fontWeight: 'bold' };
  if (type === 'string' && /(Color|Fill|Stroke|_color|_fill|_border_color)$/i.test(key)) return '#ff0000';
  if (type === 'string') return 'x';
  return 57; // numbers / integers
};
const render = async (src) => {
  mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
  try { return (await mermaid.render('p', src)).svg; } catch (e) { return 'ERR ' + e.message; }
};
for (const [sec, keys] of bySection) {
  const sample = S[sec];
  const base = await render(sample);
  if (base.startsWith('ERR') || base.includes('error-icon')) console.log('BASEERR', sec, base.slice(0,100));
  for (const key of keys) {
    const type = typeOf(sec, key);
    let values = [pick(sec, key, type)];
    if (values[0] === 'FLIP') values = [true, false];
    const results = [];
    for (const v of values) {
      const path = key.split('.');
      const obj = {}; let o = obj;
      if (sec !== '(top)') { o = obj[sec] = {}; }
      for (let j = 0; j < path.length - 1; j++) o = o[path[j]] = {};
      o[path.at(-1)] = v;
      const out = await render(`%%{init: ${JSON.stringify(obj)}}%%\n${sample}`);
      results.push({ v, same: out === base, err: out.startsWith('ERR') ? out.slice(0, 80) : undefined, dl: out.length - base.length });
    }
    const same = results.every(r => r.same);
    console.log(`${sec}.${key}\t${same ? 'SAME' : 'DIFF'}\t${results.map(r => JSON.stringify(r.v) + (r.same ? '=' : `Δ${r.dl}`) + (r.err ?? '')).join(' ')}`);
  }
}
