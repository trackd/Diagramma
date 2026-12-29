import { readFile, writeFile } from 'node:fs/promises';
import { parseJourney } from './node_modules/mermaid13/dist/chunks/diagram-journey-language.mjs';
import { parseKanban } from './node_modules/mermaid13/dist/chunks/diagram-kanban-language.mjs';
import { parseGitGraph } from './node_modules/mermaid13/dist/chunks/diagram-gitgraph-language.mjs';
import { parseState } from './node_modules/mermaid13/dist/chunks/diagram-state-language.mjs';
import { parseC4 } from './node_modules/mermaid13/dist/chunks/diagram-c4-language.mjs';

const journey = {
  basic: 'journey\ntitle Delivery\nsection Work\nDesign: 5: Alice, Bob\nBuild: 3: Bob\nsection Release\nShip: 1: Alice',
  unsectioned: 'journey\nTask: 3: Alice',
  noActors: 'journey\nTask: 3',
  emptyActors: 'journey\nTask: 3:',
  repeated: 'journey\nsection Work\nTask: 3: Alice\nsection Work\nTask: 4: Alice, Alice',
  keywords: 'journey\nTITLE Delivery\nSECTION Work\nTask: 3: Alice',
  tabs: 'journey\ntitle\tDelivery\nsection\tWork\nTask: 3: Alice',
  hash: 'journey\nTask #1: 3: Alice # team',
  access: 'journey\naccTitle: Access\naccDescr: Description\nTask: 3: Alice',
  badScore: 'journey\nWrong: nope: Alice\nRecovered: 3: Bob',
  missingColon: 'journey\nWrong\nRecovered: 3: Bob',
};
for (const score of ['0','1','5','6','-1','2.5','1e2','+3']) journey['score'+score] = `journey\nTask: ${score}: Alice`;
const kanban = {
  basic: 'kanban\n  todo[To do]\n    a[Design]\n    b[Build]\n  done[Done]\n    c[Ship]',
  bare: 'kanban\nTo do\n  Design work\nDone',
  anonymous: 'kanban\n[To do]\n  [Design]',
  tabs: 'kanban\nTodo\n\tTask',
  metadata: "kanban\nTodo\n  a[Design]@{ assigned: 'Alice', ticket: '42', priority: 'High' }",
  label: "kanban\nTodo\n  a[Old]@{ label: 'New' }",
  multiline: "kanban\nTodo\n  a[Design]@{\n assigned: 'Alice',\n ticket: '42'\n }",
  decorations: 'kanban\nTodo\n  a[Design]\n  :::important\n  ::icon(fa:fa-check)',
  deeper: 'kanban\nTodo\n  a[Design]\n    b[Build]',
  repeated: 'kanban\nTodo\n  a[First]\n  a[Second]',
  sharedId: 'kanban\nA[Column]\n  A[Card]',
  badBracket: 'kanban\nTodo\n  a[Wrong\n  b[Recovered]',
  unclosed: 'kanban\nTodo\n  a[Wrong',
};
const gitgraph = {
  basic: 'gitGraph\ncommit id: "A" tag: "v1"\nbranch develop\ncommit id: "B"\ncheckout main\ncommit id: "C"\nmerge develop id: "M"',
  types: 'gitGraph\ncommit id: "A" type: HIGHLIGHT\ncommit id: "B" type: REVERSE\ncommit id: "C" type: NORMAL',
  switch: 'gitGraph\ncommit id: "A"\nbranch feature order: 2\nswitch main\ncommit id: "B"',
  cherry: 'gitGraph\ncommit id: "A"\nbranch feature\ncommit id: "B"\ncheckout main\ncherry-pick id: "B"',
  emptyBranch: 'gitGraph\nbranch feature\ncommit id: "A"',
  duplicate: 'gitGraph\ncommit id: "A"\ncommit id: "A"',
  missingBranch: 'gitGraph\ncommit id: "A"\ncheckout missing',
  selfMerge: 'gitGraph\ncommit id: "A"\nmerge main',
  badId: 'gitGraph\ncommit id: bare\ncommit id: "Recovered"',
  access: 'gitGraph\naccTitle: Access\naccDescr: Description\ncommit id: "A"',
  message: 'gitGraph\ncommit id: "A" msg: "Readable message" tag: "v1" tag: "stable"',
  mergeParent: 'gitGraph\ncommit id: "A"\nbranch feature\ncommit id: "B"\ncheckout main\nmerge feature id: "M"\nbranch release\ncherry-pick id: "M" parent: "A"',
};
for (const direction of ['LR','TB','BT']) gitgraph['direction'+direction] = `gitGraph ${direction}:\ncommit id: "A"\ncommit id: "B"`;
const state = {
  basic: 'stateDiagram-v2\n[*] --> Idle\nIdle --> Working: Start\nWorking --> [*]: Finish',
  legacy: 'stateDiagram\nA --> B: Next',
  alias: 'stateDiagram-v2\nstate "Ready to work" as Ready\nReady --> Done',
  descriptions: 'stateDiagram-v2\nA: First line\nA: Second line\nA --> B',
  composite: 'stateDiagram-v2\nstate Work {\n[*] --> A\nA --> B\nB --> [*]\n}\nWork --> Done',
  concurrent: 'stateDiagram-v2\nstate Work {\nA --> B\n--\nC --> D\n}',
  notes: 'stateDiagram-v2\nA --> B\nnote left of A: Before\nnote right of B\nAfter\nend note',
  nestedDirection: 'stateDiagram-v2\ndirection LR\nstate Work {\ndirection TB\nA --> B\n}\nWork --> Done',
  access: 'stateDiagram-v2\naccTitle: Access\naccDescr: Description\nA --> B',
  missingTarget: 'stateDiagram-v2\nA -->\nB --> C',
  unclosed: 'stateDiagram-v2\nstate Work {\nA --> B',
};
for(const kind of ['choice','fork','join']) state[kind] = `stateDiagram-v2\nstate Gate <<${kind}>>\nA --> Gate\nGate --> B`;
const c4 = {
  basic: 'C4Context\ntitle Delivery\nPerson(user, "User", "Customer")\nSystem(app, "Application", "Does work")\nRel(user, app, "Uses", "HTTPS")',
  boundary: 'C4Container\nSystem_Boundary(system, "System") {\nContainer(app, "Application", "C#", "Does work")\nContainerDb(db, "Database", "SQL", "Stores data")\nRel(app, db, "Writes")\n}',
  nested: 'C4Deployment\nDeployment_Node(cloud, "Cloud", "Provider") {\nDeployment_Node(host, "Host", "Linux") {\nContainer(app, "Application", "C#")\n}\n}',
  forward: 'C4Context\nRel(user, app, "Uses")\nPerson(user, "User")\nSystem(app, "Application")',
  escaped: 'C4Context\nPerson(user, "A, B", "Says \\"Hello\\"")',
  unknownRelation: 'C4Context\nPerson(user, "User")\nRel(user, missing, "Uses")',
  duplicate: 'C4Context\nPerson(user, "First")\nPerson(user, "Second")',
  missingArgs: 'C4Context\nPerson(user)\nSystem(recovered, "Recovered")',
  unclosed: 'C4Context\nBoundary(b, "Boundary") {\nSystem(app, "Application")',
  access: 'C4Context\naccTitle: Access\naccDescr: Description\nPerson(user, "User")',
  indexed: 'C4Dynamic\nPerson(a, "Alice")\nSystem(b, "System")\nRelIndex(1, a, b, "Uses", "HTTPS")',
};
for (const macro of ['Person','Person_Ext','System','System_Ext','SystemDb','SystemDb_Ext','SystemQueue','SystemQueue_Ext','Container','Container_Ext','ContainerDb','ContainerDb_Ext','ContainerQueue','ContainerQueue_Ext','Component','Component_Ext','ComponentDb','ComponentDb_Ext','ComponentQueue','ComponentQueue_Ext']) c4[macro] = `C4Component\n${macro}(a, "Readable", "Technology", "Description")`;
for (const macro of ['Rel','BiRel','Rel_U','Rel_D','Rel_L','Rel_R','Rel_Back']) c4[macro] = `C4Context\nPerson(a, "Alice")\nSystem(b, "System")\n${macro}(a, b, "Uses", "HTTPS")`;

for (const [type, parse, sources] of [['journey',parseJourney,journey],['kanban',parseKanban,kanban],['gitgraph',parseGitGraph,gitgraph],['state',parseState,state],['c4',parseC4,c4]]) {
  const cases = Object.entries(sources).map(([id, source]) => {
    const parsed = parse(source);
    return { id, source, error: parsed.diagnostics.some(item => item.severity === 'error'), model: parsed.model };
  });
  const file = new URL(`../../tests/Diagramma.Tests/Fixtures/Completion/${type}.json`, import.meta.url);
  const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} corpus drift.`);
  console.log(`${type}: ${cases.length} pinned cases.`);
}
