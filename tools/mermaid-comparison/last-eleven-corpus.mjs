import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
import { gantt } from './node_modules/mermaid13/dist/chunks/diagram-gantt.mjs';

const civil = timestamp => {
  const date = new Date(timestamp);
  const pad = (value, length = 2) => String(value).padStart(length, '0');
  return `${pad(date.getFullYear(),4)}-${pad(date.getMonth()+1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}.${pad(date.getMilliseconds(),3)}`;
};

const cases = {
  agentflow: {
    basic: 'agentflow-beta LR\nA[Request] --> B{Ready}\nB -->|Yes| C[Deliver]\nB --x D[Failed]',
    group: 'agentflow-beta\nflow work[Work]\n A[Start] --> B[Finish]\nend',
    nested: 'agentflow-beta\nflow outer[Outer]\n flow inner[Inner]\n A[Task]\n end\n B[Finish]\n A --> B\nend',
    repeated: 'agentflow-beta\nA[First]\nA[Last]\nA --> B',
    implicit: 'agentflow-beta\nA --> B --> C',
    notes: 'agentflow-beta\nA[Work]\nN[Note]@{kind: note}\nN -.- A',
    malformed: 'agentflow-beta\nA[Unclosed\nB[Recovered]',
    unclosed: 'agentflow-beta\nflow work[Work]\nA --> B',
  },
  block: {
    basic: 'block-beta\ncolumns 2\nA["Input"] B["Validate"]\nC["Store"]:2\nA --> B\nB --> C',
    composite: 'block-beta\ncolumns 2\nblock:group\n columns 1\n A["First"]\n B["Second"]\nend\nC["Outside"]\nA --> C',
    space: 'block-beta\ncolumns 3\nA space B\nC:2 D',
    repeated: 'block-beta\nA["First"]\nA["Last"]',
    edges: 'block-beta\ncolumns 3\nA-- "Next" -->B\nB -.-> C\nC ==> A',
    auto: 'block-beta\ncolumns auto\nA B C',
    invalidSpan: 'block-beta\ncolumns 2\nA:0\nB[Recovered]',
    unclosed: 'block-beta\nblock:group\nA[Work]',
  },
  class: {
    basic: 'classDiagram\nclass Animal {\n +int age\n +speak() string\n}\nAnimal <|-- Dog\nDog : +run() void',
    alias: 'classDiagram\nclass A["Readable name"]\nA --> B: Uses',
    members: 'classDiagram\nclass Account {\n -string owner\n #int count\n ~bool enabled\n +deposit(amount) bool\n +build()$ Account\n +execute()* void\n}',
    annotation: 'classDiagram\nclass Store {\n <<interface>>\n +save() void\n}\nclass StoreImpl\nStore <|.. StoreImpl',
    cardinality: 'classDiagram\nA "1" --> "0..*" B : Contains',
    namespace: 'classDiagram\nnamespace Domain {\n class User\n class Order\n}\nUser --> Order',
    nestedNamespace: 'classDiagram\nnamespace Outer {\n namespace Inner {\n class User\n }\n}\nUser --> Other',
    generics: 'classDiagram\nclass Store~T~ {\n +List~T~ items\n +get() T\n}\nStore --> Result',
    notes: 'classDiagram\nclass A\nnote for A "Useful note"\nnote "General note"',
    repeated: 'classDiagram\nclass A {\n +first()\n}\nclass A {\n +second()\n}',
    identifierWhitespace: 'classDiagram\nA --wat B\nclass Recovered',
    malformed: 'classDiagram\nclass A["Unclosed\nclass Recovered',
    unclosed: 'classDiagram\nclass A {\n +first()',
  },
  flowchart: {
    basic: 'flowchart TD\nA[Start] --> B{Ready?}\nB -->|Yes| C[Done]\nB -->|No| A',
    graph: 'graph LR\nA --> B --> C',
    expansion: 'flowchart LR\nA & B --> C & D',
    subgraph: 'flowchart TB\nsubgraph Work[Processing]\n direction LR\n A[First] --> B[Second]\nend\nB --> C[Finish]',
    nested: 'flowchart TB\nsubgraph Outer\n subgraph Inner\n A[Work]\n end\n B[Finish]\nend\nA --> B',
    groupEndpoint: 'flowchart LR\nsubgraph Work\nA[Task]\nend\nWork --> B[Finish]',
    repeated: 'flowchart LR\nA[First]\nA[Last]\nA --> B',
    duplicateEdge: 'flowchart LR\nA --> B\nA --> B',
    self: 'flowchart LR\nA -->|Again| A',
    id: 'flowchart LR\nA e1@-->|Next| B',
    quoted: 'flowchart LR\nA["A: B & C"] --> B["Done"]',
    metadata: 'flowchart LR\nA@{shape: rect, label: "Readable"}\nA --> B',
    malformed: 'flowchart TD\nA[Unclosed\nB[Recovered]',
    unclosed: 'flowchart TD\nsubgraph Work\nA --> B',
  },
  'flowchart-lanes': {
    basic: 'swimlane-beta LR\nsubgraph Client\nA[Request]\nend\nsubgraph Server\nB[Process]\nC[Reply]\nend\nA --> B --> C\nC --> A',
    nested: 'swimlane-beta TB\nsubgraph Outer\n subgraph Inner\n A[Work]\n end\n B[Finish]\nend\nA --> B',
    emptyLane: 'swimlane-beta LR\nsubgraph Empty\nend\nsubgraph Work\nA[Task]\nend',
    outside: 'swimlane-beta LR\nsubgraph Work\nA[Task]\nend\nA --> B[Outside]',
    repeated: 'swimlane-beta LR\nsubgraph First\nA[Work]\nend\nsubgraph Second\nA\nB[Finish]\nend\nA --> B',
    groupEndpoint: 'swimlane-beta LR\nsubgraph Work\nA[Task]\nend\nWork --> B[Finish]',
    nodeToGroup: 'swimlane-beta LR\nsubgraph Work\nA[Task]\nend\nB[Request] --> Work',
    groupToGroup: 'swimlane-beta TB\nsubgraph First\nA[Request]\nend\nsubgraph Second\nB[Work]\nend\nFirst --> Second',
    groupSelf: 'swimlane-beta LR\nsubgraph Work\nA[Task]\nend\nWork --> Work',
    unclosed: 'swimlane-beta LR\nsubgraph Work\nA --> B',
  },
  gantt: {
    basic: 'gantt\ntitle Release\ndateFormat YYYY-MM-DD\ntodayMarker off\nsection Build\nCompile: done, compile, 2026-01-05, 2d\nTest: test, after compile, 3d\nShip: milestone, ship, after test, 0d',
    explicitEnd: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nTask: task, 2026-01-05, 2026-01-08',
    tags: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nDone: done, doneid, 2026-01-05, 1d\nActive: active, crit, activeid, after doneid, 2d',
    multipleAfter: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, 2026-01-05, 2d\nB: b, 2026-01-05, 4d\nC: c, after a b, 1d',
    implicit: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, 2026-01-05, 2d\nB: 3d\nC: 1d',
    until: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, 2026-01-05, until b\nB: b, 2026-01-08, 2d',
    weekends: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nexcludes weekends\nA: a, 2026-01-09, 2d',
    includes: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nexcludes weekends\nincludes 2026-01-10\nA: a, 2026-01-09, 2d',
    inclusive: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\ninclusiveEndDates\nA: a, 2026-01-05, 2026-01-07',
    sections: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nsection First\nA: a, 2026-01-05, 1d\nsection Second\nB: b, after a, 1d',
    repeated: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, 2026-01-05, 1d\nB: a, 2026-01-06, 1d',
    duplicateDependency: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, 2026-01-05, 1d\nB: a, 2026-01-06, 1d\nC: c, after a, 1d',
    missing: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, after missing, 1d',
    cycle: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nA: a, after b, 1d\nB: b, after a, 1d',
    malformed: 'gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\nWrong\nRecovered: r, 2026-01-05, 1d',
  },
  info: {
    basic: 'info\nshowInfo',
    inline: 'info showInfo',
    title: 'info\nshowInfo\ntitle Library',
    repeated: 'info\nshowInfo\nshowInfo',
    malformed: 'info\nunknown',
    empty: 'info',
  },
  railroad: {
    basic: 'railroad-ebnf-beta\nexpr = term, { "+", term };\nterm = "number" | "name";',
    optional: 'railroad-ebnf-beta\nrule = "start", [ "optional" ], "end";',
    groups: 'railroad-ebnf-beta\nrule = ( "a" | "b" ), "c";',
    repeat: 'railroad-ebnf-beta\nrule = 3 * "a";',
    emptyAlternative: 'railroad-ebnf-beta\nrule = "a" | ;',
    recursive: 'railroad-ebnf-beta\nrule = "a", [ rule ];',
    bnf: 'railroad-bnf-beta\n<rule> ::= "a" | "b"',
    abnf: 'railroad-abnf-beta\nrule = 1*3"a";',
    peg: 'railroad-peg-beta\nrule <- "a" / "b";',
    functions: 'railroad-beta\nrule = sequence(terminal("a"), optional(nonterminal("next")));',
    repeated: 'railroad-ebnf-beta\nrule = "first";\nrule = "second";',
    malformed: 'railroad-ebnf-beta\nwrong = [ "a";\nrecovered = "b";',
  },
  usecase: {
    basic: 'usecase-beta\nactor Customer\nsystemBoundary Shop\n Browse("Browse")\n Checkout("Checkout")\nend\nCustomer --> Browse\nBrowse ..> : include Checkout',
    alias: 'usecase-beta\nactor Staff("Order staff")\nWork("Do work")\nStaff --> Work',
    nested: 'usecase-beta\nsystemBoundary Outer\n systemBoundary Inner\n A("Work")\n end\nend\nactor User\nUser --> A',
    inheritance: 'usecase-beta\nactor Staff\nactor Manager\nManager --|> Staff',
    extend: 'usecase-beta\nA("Base")\nB("Optional")\nB ..> : extend A',
    notes: 'usecase-beta\nactor User\nA("Work")\nnote for A "Details"\nUser --> A',
    forward: 'usecase-beta\nUser --> A\nactor User\nA("Work")',
    repeated: 'usecase-beta\nA("First")\nA("Last")',
    malformed: 'usecase-beta\nA("Unclosed\nB("Recovered")',
    unclosed: 'usecase-beta\nsystemBoundary Outer\nA("Work")',
  },
  wardley: {
    basic: 'wardley-beta\ntitle Tea\nanchor User [0.95, 0.63]\ncomponent Tea [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nUser -> Tea\nTea -> Kettle',
    bounds: 'wardley-beta\ncomponent A [0.0,0.0]\ncomponent B [1.0,1.0]\nA -> B',
    evolve: 'wardley-beta\ncomponent A [0.5,0.2]\nevolve A 0.8',
    inertia: 'wardley-beta\ncomponent A [0.5,0.2] inertia',
    pipeline: 'wardley-beta\ncomponent A [0.5,0.2]\npipeline A {\ncomponent B [0.4]\n}',
    note: 'wardley-beta\ncomponent A [0.5,0.2]\nnote "Details" [0.7,0.4]',
    repeated: 'wardley-beta\ncomponent A [0.5,0.2]\ncomponent A [0.8,0.6]',
    forward: 'wardley-beta\nA -> B\ncomponent A [0.5,0.2]\ncomponent B [0.8,0.6]',
    unknown: 'wardley-beta\ncomponent A [0.5,0.2]\nA -> Missing',
    malformed: 'wardley-beta\ncomponent Wrong [x,y]\ncomponent Recovered [0.5,0.5]',
  },
  xychart: {
    basic: 'xychart-beta\ntitle Throughput\nx-axis [Jan, Feb, Mar]\ny-axis "Operations" 0 --> 100\nbar [40,65,90]\nline [50,70,95]',
    horizontal: 'xychart-beta horizontal\nx-axis [A,B,C]\ny-axis 0 --> 10\nbar [2,5,8]',
    numeric: 'xychart-beta\nx-axis 0 --> 10\ny-axis -5 --> 5\nline [-2,0,3]',
    fractional: 'xychart-beta\nx-axis [A,B,C]\nline [0.1,0.2,0.3]',
    implied: 'xychart-beta\nbar [1,2,3]',
    repeated: 'xychart-beta\nx-axis [A,B]\nbar [1,2]\nbar [3,4]',
    mismatch: 'xychart-beta\nx-axis [A,B,C]\nbar [1,2]',
    negative: 'xychart-beta\nx-axis [A,B]\nbar [-1,2]',
    malformed: 'xychart-beta\nbar [1,nope,3]\nline [1,2,3]',
  },
};
for (const direction of ['TB','BT','LR','RL']) {
  cases.flowchart['direction'+direction] = `flowchart ${direction}\nA[First] --> B[Second]`;
  cases['flowchart-lanes']['direction'+direction] = `swimlane-beta ${direction}\nsubgraph First\nA[Work]\nend\nsubgraph Second\nB[Finish]\nend\nA --> B`;
  cases.class['direction'+direction] = `classDiagram\ndirection ${direction}\nA --> B`;
}
for (const arrow of ['<|--','*--','o--','-->','--','..>','..|>','<|--|>'])
  cases.class['relation'+arrow] = `classDiagram\nA ${arrow} B: Relation`;
for (const shape of ['[Label]','(Label)','((Label))','{Label}','{{Label}}','[(Label)]','[[Label]]','>Label]','[/Label/]','[\\Label\\]']) {
  cases.flowchart['shape'+shape] = `flowchart LR\nA${shape} --> B[End]`;
  cases.block['shape'+shape] = `block-beta\nA${shape.replace('Label', '"Label"')}`;
}
// 13.0.0 no longer exports gantt's `schedule`. Its public plugin registry still lays a chart out
// with it: a replacement gantt plugin keeps the first-party one and records its bars.
let captured;
await mermaid.registerPlugins([{ ...gantt, layout: (model, context) => (captured = gantt.layout(model, context)) }], { replace: true });
let rendering = Promise.resolve();
const scheduleOf = source => (rendering = rendering.then(async () => {
  captured = undefined;
  await mermaid.render('gantt-schedule-probe', source, { now: Date.UTC(2026,0,1) });
  return [...captured.bars].sort((a, b) => a.task - b.task);
}));
for (const type of ['agentflow','class','flowchart','flowchart-lanes','gantt','info','railroad','usecase','wardley','xychart']) {
  const lines = cases[type].basic.split('\n');
  const at = type === 'info' ? 2 : 1;
  lines.splice(at, 0, 'accTitle: Access', 'accDescr: Description');
  cases[type].access = lines.join('\n');
}
for (const [type, sources] of Object.entries(cases)) {
  if (!('empty' in sources)) sources.empty = sources.basic.split('\n')[0];
  const language = await import(`./node_modules/mermaid13/dist/chunks/diagram-${type === 'flowchart-lanes' ? 'flowchart' : type}-language.mjs`);
  const parse = language[Object.keys(language).find(name => /^parse[A-Z]/.test(name) && !name.endsWith('Service'))];
  const entries = await Promise.all(Object.entries(sources).map(async ([id, source]) => {
    const parsed = parse(source);
    const error = parsed.diagnostics.some(item => item.severity === 'error');
    let scheduled;
    if (type === 'gantt' && !error && !['missing','cycle','empty'].includes(id)) {
      const tasks = parsed.model.tasks;
      scheduled = (await scheduleOf(source)).map(bar => ({
        id: tasks[bar.task].id, label: tasks[bar.task].text, start: civil(bar.start), end: civil(bar.renderEnd ?? bar.end),
      }));
    }
    return { id, source, error, model: parsed.model, ...(scheduled ? { scheduled } : {}) };
  }));
  const file = new URL(`../../tests/Diagramma.Tests/Fixtures/Completion/${type}.json`, import.meta.url);
  const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} corpus drift.`);
  console.log(`${type}: ${entries.length} pinned cases; errors: ${entries.filter(item => item.error).map(item => item.id).join(', ')}`);
}
