// Builds the benchmark corpora under tools/benchmarks/.cache/corpus (outside git):
//   support/   every source scored for accept/render, with support.json (set, type, feature, valid)
//   perf/      same-source SVG timing inputs, with perf.json (type, size, length)
// Sets: the repository's comparison fixtures, targeted feature probes, the independent documentation corpus (Mermaider
// README and ChartForgeX guide at the commits of the pinned package versions), the old four-way Flow/Sequence/Class/Pie
// inputs, and tools/profiling `gen` sources at our caps.
//   node tools/benchmarks/corpus.mjs            (from the repository root; needs `dotnet` for the generators)
import {mkdir, readdir, readFile, writeFile, rm} from 'node:fs/promises';
import {execFileSync} from 'node:child_process';
import path from 'node:path';

const repo = path.resolve(import.meta.dirname, '../..');
const cache = path.join(repo, 'tools/benchmarks/.cache');
const out = path.join(cache, 'corpus');
await rm(out, {recursive: true, force: true});
await mkdir(out + '/support', {recursive: true});
await mkdir(out + '/perf', {recursive: true});

// Independent documentation examples, pinned to the commits of the package versions benchmarked.
export const independentSources = [
  ['mermaider', '0.20.2', 'https://raw.githubusercontent.com/nullean/mermaider/6c76dded639e8c5509d5dba9454ae19fdf34ea1f/README.md'],
  ['chartforgex', '5.5.0', 'https://raw.githubusercontent.com/EvotecIT/ChartForgeX/a86f3975c1caae7d80cce088aa77d3e970c9f04e/docs/mermaid.md'],
];

const headers = [
  [/^(?:graph|flowchart(?:-elk)?)\b/, 'flowchart'], [/^sequenceDiagram\b/, 'sequence'], [/^classDiagram(?:-v2)?\b/, 'class'],
  [/^stateDiagram(?:-v2)?\b/, 'state'], [/^erDiagram\b/, 'er'], [/^pie\b/, 'pie'], [/^gantt\b/, 'gantt'], [/^mindmap\b/, 'mindmap'],
  [/^timeline\b/, 'timeline'], [/^gitGraph\b/, 'git'], [/^journey\b/, 'journey'], [/^quadrantChart\b/, 'quadrant'],
  [/^sankey(?:-beta)?\b/, 'sankey'], [/^xychart(?:-beta)?\b/, 'xychart'], [/^block(?:-beta)?\b/, 'block'], [/^packet(?:-beta)?\b/, 'packet'],
  [/^architecture(?:-beta)?\b/, 'architecture'], [/^requirementDiagram\b/, 'requirement'], [/^kanban\b/, 'kanban'], [/^radar(?:-beta)?\b/, 'radar'],
  [/^treemap(?:-beta)?\b/, 'treemap'], [/^C4(?:Context|Container|Component|Dynamic|Deployment)\b/, 'c4'], [/^zenuml\b/, 'zenuml'],
  [/^info\b/, 'info'], [/^venn(?:-beta)?\b/, 'venn'], [/^ishikawa(?:-beta)?\b/, 'ishikawa'], [/^wardley(?:-beta)?\b/, 'wardley'],
  [/^cynefin(?:-beta)?\b/, 'cynefin'], [/^railroad(?:-beta)?\b/, 'railroad'], [/^treeView(?:-beta)?\b/i, 'treeview'], [/^usecase(?:Diagram)?(?:-beta)?\b/i, 'usecase'],
  [/^eventmodeling\b/i, 'eventmodeling'], [/^swimlane(?:-beta)?\b/i, 'swimlane'], [/^agentflow(?:-beta)?\b/i, 'agentflow'], [/^json\b/, 'json'], [/^yaml\b/, 'yaml'],
];
export function typeOf(source) {
  const lines = source.replace(/^\uFEFF/, '').split(/\r?\n/);
  let i = 0;
  if (lines[0]?.trim() === '---') { i = 1; while (i < lines.length && lines[i].trim() !== '---') i++; i++; }
  for (; i < lines.length; i++) {
    const line = lines[i].trim();
    if (!line || line.startsWith('%%')) continue;
    for (const [re, type] of headers) if (re.test(line)) return type;
    return 'unknown';
  }
  return 'unknown';
}

const support = [], perf = [];
async function addSupport(name, source, meta) {
  await writeFile(`${out}/support/${name}.mmd`, source);
  support.push({name, type: meta.type ?? typeOf(source), length: source.length, ...meta});
}
async function addPerf(name, source, meta) {
  await writeFile(`${out}/perf/${name}.mmd`, source);
  perf.push({name, type: meta.type ?? typeOf(source), length: source.length, ...meta});
}

// 1. Repository comparison fixtures (our corpus types).
const fixtureDir = path.join(repo, 'tests/Diagramma.Tests/Fixtures/Comparison');
const fixtures = [];
for (const file of (await readdir(fixtureDir)).filter(f => f.endsWith('.mmd')).sort()) {
  const source = (await readFile(path.join(fixtureDir, file), 'utf8')).replace(/\r\n/g, '\n');
  const name = 'fixture-' + file.slice(0, -4);
  fixtures.push({name, source, type: typeOf(source)});
  await addSupport(name, source, {set: 'fixtures', valid: true});
}

// 2. Targeted feature probes (one feature each), carried over from the four-way harness and extended.
const probes = [
  ['flow-basic', 'flowchart LR\nA[ALPHA] -->|TRANSFER| B[BETA]'],
  ['flow-subgraph', 'flowchart TB\nsubgraph GROUP\nA[ALPHA] --> B[BETA]\nend\nB --> C[GAMMA]'],
  ['flow-shapes-v11', 'flowchart LR\nA@{ shape: cylinder, label: "DATABASE" } --> B@{ shape: diamond, label: "DECISION" }'],
  ['flow-markdown', 'flowchart LR\nA["`**BOLD** and _ITALIC_`"] --> B[END]'],
  ['flow-classdef', 'flowchart LR\nA[ALPHA]:::hot --> B[BETA]\nclassDef hot fill:#f96,stroke:#333'],
  ['flow-style-linkstyle', 'flowchart LR\nA[ALPHA] --> B[BETA]\nstyle A fill:#bbf\nlinkStyle 0 stroke:#f00'],
  ['flow-click', 'flowchart LR\nA[ALPHA] --> B[BETA]\nclick A "https://example.com" "TIP"'],
  ['flow-edge-ids', 'flowchart LR\nA[ALPHA] e1@--> B[BETA]\ne1@{ animate: true }'],
  ['flow-elk', '---\nconfig:\n  layout: elk\n---\nflowchart LR\nA[ALPHA] --> B[BETA]'],
  ['sequence-loop', 'sequenceDiagram\nparticipant A as ALPHA\nparticipant B as BETA\nloop RETRY\nA->>B: REQUEST\nB-->>A: RESPONSE\nend'],
  ['sequence-activation-notes', 'sequenceDiagram\nAlice->>+John: HELLO\nNote right of John: THINKS\nJohn-->>-Alice: HI'],
  ['sequence-autonumber-box', 'sequenceDiagram\nautonumber\nbox Aqua GROUP\nparticipant A\nend\nA->>B: ONE\nB->>A: TWO'],
  ['class-members', 'classDiagram\nclass Account {\n+String name\n+save() bool\n}\nAccount <|-- Admin'],
  ['class-generics-annotations', 'classDiagram\nclass Box~T~ {\n<<interface>>\n+get() T\n}\nBox~T~ <|.. IntBox'],
  ['state-composite', 'stateDiagram-v2\n[*] --> Active\nstate Active {\n[*] --> Idle\nIdle --> Busy: START\n}\nActive --> [*]'],
  ['state-fork-choice', 'stateDiagram-v2\nstate F <<fork>>\nstate C <<choice>>\n[*] --> F\nF --> A\nF --> B\nA --> C\nC --> [*]'],
  ['er', 'erDiagram\nCUSTOMER ||--o{ ORDER : places\nCUSTOMER {\nstring name\n}'],
  ['pie', 'pie title SHARES\n"ALPHA": 25\n"BETA": 75'],
  ['gantt', 'gantt\ntitle SCHEDULE\ndateFormat YYYY-MM-DD\nsection BUILD\nTASK :a, 2026-01-01, 3d'],
  ['mindmap', 'mindmap\n  root((CENTRAL))\n    ALPHA\n    BETA'],
  ['timeline', 'timeline\ntitle HISTORY\n2024 : ALPHA\n2025 : BETA'],
  ['xychart', 'xychart-beta\ntitle "SALES"\nx-axis [ALPHA, BETA]\ny-axis "TOTAL" 0 --> 100\nbar [20, 80]'],
  ['block', 'block-beta\ncolumns 2\na["ALPHA"] b["BETA"]\na --> b'],
  ['packet', 'packet-beta\n0-7: "HEADER"\n8-15: "PAYLOAD"'],
  ['accessibility', 'flowchart LR\naccTitle: ACCESSIBLE\naccDescr: DESCRIPTION\nA[ALPHA] --> B[BETA]'],
  ['frontmatter-title', '---\ntitle: DOCUMENTTITLE\n---\nflowchart LR\nA[ALPHA] --> B[BETA]'],
  ['frontmatter-theme', '---\nconfig:\n  theme: forest\n---\nflowchart LR\nA[ALPHA] --> B[BETA]'],
  ['init-directive', '%%{init: {"theme": "dark"}}%%\nflowchart LR\nA[ALPHA] --> B[BETA]'],
  ['comments', 'flowchart LR\n%% a comment\nA[ALPHA] --> B[BETA]'],
  ['unicode-labels', 'flowchart LR\nA[Größe 日本語] --> B[Ελληνικά]'],
  ['entity-codes', 'flowchart LR\nA["A #quot;quoted#quot; #9829;"] --> B[BETA]'],
  ['invalid-unclosed', 'flowchart TD\nA[unclosed --> B', false],
  ['invalid-header', 'notADiagram\nA --> B', false],
  ['invalid-sequence', 'sequenceDiagram\nAlice->>Bob', false],
  ['invalid-pie', 'pie\n"BROKEN": nope', false],
  ['invalid-class', 'classDiagram\nclass Foo {\n+name', false],
];
for (const [feature, source, valid = true] of probes)
  await addSupport('probe-' + feature, source, {set: 'probes', feature, valid});

// 3. Independent documentation corpus, refreshed for the pinned package versions.
const manifest = [];
for (const [origin, version, url] of independentSources) {
  const response = await fetch(url);
  if (!response.ok) throw new Error(url + ': ' + response.status);
  const text = (await response.text()).replace(/\r\n/g, '\n');
  const blocks = [...text.matchAll(/^```mermaid[^\n]*\n([\s\S]*?)^```/gm)].map(m => m[1]);
  if (origin === 'mermaider') for (const match of text.matchAll(/"""([\s\S]*?)"""/g)) {
    const lines = match[1].replace(/^\s*\n/, '').trimEnd().split('\n');
    const indent = Math.min(...lines.filter(s => s.trim()).map(s => s.match(/^\s*/)[0].length));
    const source = lines.map(s => s.slice(indent)).join('\n');
    if (typeOf(source) !== 'unknown') blocks.push(source);
  }
  for (let i = 0; i < blocks.length; i++) {
    const name = `${origin}-doc-${String(i + 1).padStart(2, '0')}`;
    await addSupport(name, blocks[i], {set: 'independent', origin, valid: true});
    manifest.push({name, origin, version, url});
  }
  console.log(origin, version, blocks.length, 'examples');
}

// 4. Performance inputs. The old four-way set first, unchanged.
const bench = {
  'bench-flow-10': 'flowchart TD\n' + Array.from({length: 10}, (_, i) => `N${i}[Node ${i}] --> N${i + 1}[Node ${i + 1}]`).join('\n'),
  'bench-flow-50': 'flowchart TD\n' + Array.from({length: 50}, (_, i) => `N${i}[Node ${i}] --> N${i + 1}[Node ${i + 1}]`).join('\n'),
  'bench-flow-200': 'flowchart TD\n' + Array.from({length: 200}, (_, i) => `N${i}[Node ${i}] --> N${i + 1}[Node ${i + 1}]`).join('\n'),
  'bench-sequence-20': 'sequenceDiagram\nparticipant Alice\nparticipant Bob\n' + Array.from({length: 20}, (_, i) => `Alice->>Bob: Request ${i}\nBob-->>Alice: Response ${i}`).join('\n'),
  'bench-class-20': 'classDiagram\n' + Array.from({length: 20}, (_, i) => `Class${i} --> Class${i + 1}`).join('\n'),
  'bench-pie-10': 'pie title Allocation\n' + Array.from({length: 10}, (_, i) => `"Slice ${i}": ${i + 1}`).join('\n'),
};
for (const [name, source] of Object.entries(bench)) await addPerf(name, source, {size: 'bench'});

// Small and medium per type: the shortest and the median repository fixture of that type (typical documentation-sized
// sources); large: the first tools/profiling generator of that type, at our caps (hostile, ~50,000 characters).
const byType = Object.groupBy(fixtures.filter(f => f.type !== 'unknown'), f => f.type);
for (const [type, list] of Object.entries(byType)) {
  list.sort((a, b) => a.source.length - b.source.length);
  await addPerf(`${type}-small`, list[0].source, {type, size: 'small', from: list[0].name});
  if (list.length >= 3) {
    const median = list[Math.floor(list.length / 2)];
    await addPerf(`${type}-medium`, median.source, {type, size: 'medium', from: median.name});
  }
}
const genDir = path.join(cache, 'gen');
execFileSync('dotnet', ['build', path.join(repo, 'tools/profiling'), '-c', 'Release', '-v', 'q', '-nologo'], {cwd: repo, stdio: 'inherit'});
execFileSync('dotnet', [path.join(repo, 'tools/profiling/bin/Release/net10.0/Diagramma.Profiling.dll'), 'gen', genDir], {cwd: repo, stdio: 'inherit'});
const genIndex = JSON.parse(await readFile(path.join(genDir, 'index.json'), 'utf8'));
const genTypes = {er: 'er', git: 'git'};
const seen = new Set();
for (const g of genIndex) {
  const type = genTypes[g.type] ?? g.type;
  if (seen.has(type) || /over|hostile/.test(g.id)) continue;
  seen.add(type);
  const source = await readFile(path.join(genDir, g.file), 'utf8');
  await addPerf(`${type}-large`, source, {type, size: 'large', from: g.id});
}

await writeFile(out + '/support.json', JSON.stringify(support, null, 2));
await writeFile(out + '/perf.json', JSON.stringify(perf, null, 2));
await writeFile(out + '/independent-manifest.json', JSON.stringify(manifest, null, 2));
console.log(`support ${support.length} sources (${fixtures.length} fixtures, ${probes.length} probes, ${manifest.length} independent); perf ${perf.length} inputs`);
