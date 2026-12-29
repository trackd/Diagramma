import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile, mkdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';

const cases = [];
const add = (id, body, direction = '') => cases.push({ id, source: `agentflow-beta${direction ? ` ${direction}` : ''}\n${body}` });
for (const direction of ['', 'TB', 'TD', 'BT', 'LR', 'RL'])
  add(`direction-${direction || 'default'}`, 'A[Start] --> B[Finish]', direction);
for (const [shape, role] of [['task', 'task'], ['tool', 'tool'], ['input', 'input'], ['decision', 'decision'], ['action', 'action']])
  add(`role-${role}`, `A@{ shape: ${shape}, label: Work }`);
for (const [id, syntax] of [['task', '[Work]'], ['tool', '[[Work]]'], ['input', '[/Work/]'], ['decision', '{Work}'], ['action', '{{Work}}']])
  add(`bracket-${id}`, `A${syntax}`);
for (const [id, arrow] of [['sequence', '-->'], ['failure', '--x'], ['reference', '-.-']])
  add(`edge-${id}`, `A[Start] ${arrow} B[Finish]`);
add('named-flow', 'flow work[Work]\n A[Start] --> B{Ready}\n B --x C[Failed]\n B -.- D[Reference]\nend', 'LR');
add('nested-flows', 'flow outer[Outer]\n flow inner[Inner]\n A[Task]\n end\n B[Finish]\n A --> B\nend');
add('flow-direction', 'flow work[Work]\n direction LR\n A --> B\nend');
add('fanout', 'A --> B & C\n B --x D\n C -.- D');
add('edge-label', 'A -->|Accepted| B\n B --x|Failed| C');
add('styles', 'A[Start]:::task --> B[End]\nclassDef task fill:#123456,color:#ffffff\nstyle B fill:#654321');
add('metadata', 'accTitle: Workflow\naccDescr: A readable process\nA[Start] --> B[Finish]');
add('invalid-edge', 'A ==> B');
add('unclosed-flow', 'flow work[Work]\nA --> B');
add('missing-node', 'A -->');
add('connector', 'connector service[External service]\nA[Task] --> service');
add('connector-inside-flow', 'flow work[Work]\n connector service[External service]\n A --> service\nend');
add('connector-after-reference', 'A --> service\nconnector service[External service]');
add('connector-metadata', 'connector service[External service]@{ system: billing }\nA --> service');
add('global-before-flow', 'global\n shared[Shared]\nend\nflow work[Work]\n shared --> A[Task]\nend');
add('global-after-flow', 'flow work[Work]\n A[Task] --> shared[Shared]\nend\nglobal\n shared\nend');
add('global-inside-flow', 'flow work[Work]\n A[Task]\n global\n shared[Shared]\n end\n A --> shared\nend');
add('global-connector', 'connector service[External service]\nflow work[Work]\n A --> service\nend\nglobal\n service\nend');
add('collapsed', 'flow work[Work]@{ view: collapsed }\n A[Hidden start] --> B[Hidden end]\nend\nC[Outside] --> A\nB --x D[Failure]');
add('collapsed-after-end', 'flow work[Work]\n A[Hidden start] --> B[Hidden end]\nend\nwork@{ view: collapsed }\nC[Outside] --> A');
add('collapsed-nested', 'flow outer[Outer]@{ view: collapsed }\n flow inner[Inner]@{ view: collapsed }\n A[Hidden]\n end\n B[Also hidden]\nend\nC[Outside] --> A');
add('collapsed-inner', 'flow outer[Outer]\n flow inner[Inner]@{ view: collapsed }\n A[Hidden]\n end\n B[Visible]\n A --> B\nend');
add('collapsed-internal-self', 'flow work[Work]@{ view: collapsed }\n A[Hidden] --> A\nend');
add('collapsed-cross-card', 'flow left[Left]@{ view: collapsed }\n A[Hidden left]\nend\nflow right[Right]@{ view: collapsed }\n B[Hidden right]\nend\nA -.- B');
add('collapsed-global', 'flow work[Work]@{ view: collapsed }\n A[Hidden] --> shared[Shared]\nend\nglobal\n shared\nend');
add('collapsed-source-linkstyle', 'flow work[Work]@{ view: collapsed }\n A[Hidden start] --> B[Hidden end]\nend\nB --> C[Outside]\nlinkStyle 1 stroke:#123456');
add('refdoc', 'A@{ shape: refdoc, label: Reference document } --> B[Task]');
add('refdoc-alias', 'A@{ shape: lin-doc, label: Reference document }');
add('refdoc-long-alias', 'A@{ shape: lined-document, label: Reference document }');
add('unclosed-global', 'global\nA');
add('connector-bare', 'connector service\nA --> service');
add('connector-repeated', 'connector service[First]\nconnector service[Last]\nA --> service');
add('connector-reserved-id', 'connector connectors[Integrations]\nA --> connectors');
add('flow-reserved-id', 'flow connectors[Integrations]\n A --> B\nend');
add('connector-replaces-metadata', 'service@{ shape: tool, label: Old }\nservice:::old\nclassDef old fill:#ff0000\nconnector service[New]\nA --> service');
add('global-fanout', 'flow work[Work]\n A --> B\nend\nglobal\n A --> B & C\nend');
add('global-nested-flow', 'global\n flow work[Work]\n A --> B\n end\nend');
add('collapsed-outer-expanded-inner', 'flow outer[Outer]@{ view: collapsed }\n flow inner[Inner]\n A[Hidden]\n end\nend\nB[Outside] --> A');
add('collapsed-empty', 'flow work[Work]@{ view: collapsed }\nend');
add('collapsed-then-expanded', 'flow work[Work]@{ view: collapsed }\n A --> B\nend\nwork@{ view: expanded }');
add('refdoc-hidden', 'flow work[Work]@{ view: collapsed }\n A@{ shape: refdoc, label: Hidden document }\nend');
add('metadata-before-flow', 'work@{ view: collapsed, shape: tool, label: Old }\nflow work[Work]\n A --> B\nend');
add('flow-reopened', 'flow work[First]\n A[Start]\nend\nflow work[Last]@{ view: collapsed }\n B[Finish]\n A --> B\nend\nC[Outside] --> A');
add('collapsed-forward-reference-inside-parent', 'flow outer[Outer]\n C[Outside] --> A\n flow inner[Inner]@{ view: collapsed }\n A[Hidden] --> B[Also hidden]\n end\n B --> D[Result]\nend');
add('first-closed-flow-keeps-members', 'A[Shared]\nflow first[First]\n A --> B\nend\nflow second[Second]\n A --> C\nend');
add('metadata-single-quotes', "A@{ shape: 'task', label: 'Review, ship' }");
add('metadata-quoted-collapse', "flow work[Work]@{ view: 'collapsed' }\n A[Hidden]\nend\nB[Outside] --> A");
add('metadata-nested-map', 'A@{ label: Task, payload: { count: 2, tags: [one, two] } }');
add('metadata-repeated-blocks', 'A@{ label: First }@{ label: Last, shape: task }');
add('cross-flow-membership', 'flow first[First]\n A[Task]\nend\nflow second[Second]\n first\n B[Result]\nend\nA --> B');
add('containment-cycle', 'flow outer[Outer]\n flow inner[Inner]\n outer\n A[Task]\n end\nend');
add('containment-reopened-cycle', 'flow one[One]\n A\nend\nflow two[Two]\n B\nend\nflow one[One]\n two\nend\nflow two[Two]\n one\nend\nA --> B');
add('containment-collapsed-cycle', 'flow outer[Outer]\n flow inner[Inner]@{ view: collapsed }\n outer\n A[Hidden]\n end\nend\nB[Outside] --> A');
add('metadata-array', 'A@{ label: Task, tags: [one, [two, three]] }');
add('metadata-literal-braces', 'A@{ label: Task, payload: "{ count: 2 }" }');
add('metadata-multiline', "A@{\n shape: task\n label: 'Review, ship'\n tags: [one, two]\n}");
add('metadata-view-ignored', 'A@{ view: collapsed } --> B@{ view: expanded }');
add('connector-warning-group', 'A --> B\nconnector A[Service A]\nconnector B[Service B]');
add('containment-two-cycles', 'flow one[One]\n flow two[Two]\n one\n A\n end\nend\nflow three[Three]\n flow four[Four]\n three\n B\n end\nend\nA --> B');
add('anonymous-flow', 'flow\n A --> B\nend');
add('anonymous-after-named', 'flow named[Named]\n A\nend\nflow\n B\nend');
add('anonymous-nested', 'flow\n flow\n A\n end\nend');
add('anonymous-reference', 'flow\n A\nend\nsubGraph0 --> B');
add('anonymous-collapsed', "flow\n A --> B\nend\nsubGraph0@{ view: 'collapsed' }\nC --> A");
add('anonymous-id-collision', 'subGraph0[Old] --> B\nflow\n A\nend\nC --> subGraph0');
add('anonymous-after-reopen', 'flow named[Named]\n A\nend\nflow named[Named]\n B\nend\nflow\n C\nend');
add('flow-quoted-identifier', 'flow "Named flow"\n A\nend');
add('label-single-escaped', "A@{ label: 'It''s ready' }");
add('label-double-escaped', String.raw`A@{ label: "Say \"hello\"" }`);
add('label-double-hex', String.raw`A@{ label: "Code \x41" }`);
add('label-double-unicode', String.raw`A@{ label: "Letter \u03a9" }`);
add('label-double-unicode-scalar', String.raw`A@{ label: "Launch \U0001f680" }`);

for (const entry of cases) {
  const parsed = parseAgentflow(entry.source);
  entry.expected = {
    errors: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'error').length,
    warnings: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'warning').map(diagnostic => diagnostic.code),
    direction: parsed.model.direction ?? 'TB',
    nodes: parsed.model.vertices.map(vertex => ({ id: vertex.id, label: vertex.text, shape: vertex.shape, parent: vertex.parent ?? null,
      connector: vertex.connector, global: parsed.model.globals.includes(vertex.id), collapsedInto: vertex.collapsedInto ?? null })),
    edges: parsed.model.edges.map(edge => ({ from: edge.start, to: edge.end, label: edge.text, semantic: edge.semantic })),
    flows: parsed.model.flows.map(flow => ({ id: flow.id, title: flow.title, collapsed: flow.collapsed,
      parent: flow.parent ?? null, collapsedInto: flow.collapsedInto ?? null })),
  };
  const { vertices, flows, edges } = parsed.model;
  const drawn = new Set([...vertices.filter(vertex => !vertex.collapsedInto).map(vertex => vertex.id),
    ...flows.filter(flow => !flow.collapsedInto).map(flow => flow.id)]);
  const redirects = new Map([...vertices, ...flows].map(node => [node.id, node.collapsedInto ?? node.id]));
  entry.expected.visibleNodes = [...vertices.filter(vertex => !vertex.collapsedInto).map(vertex => ({ id: vertex.id, label: vertex.text })),
    ...flows.filter(flow => flow.collapsed && !flow.collapsedInto).map(flow => ({ id: flow.id, label: flow.title }))];
  entry.expected.visibleGroups = flows.filter(flow => !flow.collapsed && !flow.collapsedInto).map(flow => ({ id: flow.id, label: flow.title }));
  entry.expected.visibleEdges = edges.map(edge => ({ from: redirects.get(edge.start), to: redirects.get(edge.end),
    originalFrom: edge.start, originalTo: edge.end, label: edge.text, semantic: edge.semantic }))
    .filter(edge => drawn.has(edge.from) && drawn.has(edge.to) && !(edge.from === edge.to && edge.originalFrom !== edge.originalTo));
}
const chunks = new URL('./node_modules/mermaid13/dist/chunks/', import.meta.url);
const sources = new Map();
// 13.0.0 ships no source maps: hash the shipped agentflow chunks instead of their sources.
for (const name of (await readdir(chunks)).filter(name => name.startsWith('diagram-agentflow') && name.endsWith('.mjs')))
  sources.set(name, createHash('sha256').update(await readFile(new URL(name, chunks))).digest('hex'));
const corpus = JSON.stringify({ schemaVersion: 1, reference: '13.0.0', scope: 'Initial flow-family pixel subset; not complete Agentflow support',
  referenceSources: Object.fromEntries([...sources].sort(([a], [b]) => a.localeCompare(b))), cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/reference.json', import.meta.url);
if (process.argv.includes('--write')) {
  await mkdir(new URL('.', output), { recursive: true });
  await writeFile(output, corpus);
} else if (await readFile(output, 'utf8') !== corpus) throw new Error('Agentflow reference corpus drifted; regenerate explicitly');
console.log(`Agentflow reference corpus: ${cases.length} cases at ${fileURLToPath(output)}`);
