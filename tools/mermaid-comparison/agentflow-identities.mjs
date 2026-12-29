import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
 'vertex-before': 'subGraph0[Old] --> B\nflow\nA\nend\nC --> subGraph0',
 'vertex-after': 'flow\nA\nend\nsubGraph0[Later] --> B',
 'named-before': 'flow subGraph1[Named]\nA\nend\nflow\nB\nend\nsubGraph1 --> C',
 'named-after': 'flow\nA\nend\nflow subGraph0[Named]\nB\nend\nsubGraph0 --> C',
 'nested-named': 'flow subGraph0[Outer]\nflow\nA\nend\nB\nend\nC --> subGraph0',
 'nested-vertex': 'flow\nsubGraph0[Old] --> A\nend\nB --> subGraph0',
 'connector-before': 'connector subGraph0[Service]\nflow\nA\nend\nsubGraph0 --> B',
 'connector-after': 'flow\nA\nend\nconnector subGraph0[Service]\nsubGraph0 --> B',
 'named-count': 'flow named[First]\nA\nend\nflow named[Again]\nB\nend\nflow\nC\nend\nsubGraph2 --> D',
 'anonymous-reopen': 'flow\nA\nend\nflow subGraph0[Again]\nB\nend\nflow\nC\nend',
 'forward-reopen': 'subGraph0 --> X\nflow\nA\nend\nflow subGraph0[Again]\nB\nend',
 'collapsed-collision': 'subGraph0[Old] --> X\nflow\nA --> B\nend\nsubGraph0@{ view: collapsed }\nC --> A',
 'global-collision': 'global\nsubGraph0[Shared]\nend\nflow\nA --> subGraph0\nend',
 'connectors-name': 'connectors[Old]\nconnector service[Service]\nflow\nA --> service\nend\nconnectors --> B',
 'named-connectors': 'flow connectors[Named]\nA\nend\nconnector service[Service]\nA --> service',
 'closed-nesting': 'flow\nflow named[Named]\nA\nend\nflow\nB\nend\nend\nsubGraph1 --> C',
 'reserved-then-connector': 'connectors[Ignored]\nA --> connectors\nconnector connectors[Service]\nconnectors --> B',
 'reserved-then-flow': 'A --> connectors\nflow connectors[Named]\nB\nend\nconnectors --> C',
 'reserved-unbound': 'connectors[Ignored]\nA --> connectors\nconnectors --> B',
 'named-bracket-reference': 'flow named[Original]\nA\nend\nnamed[Ignored] --> B',
 'named-connector-reference': 'flow named[Original]\nA\nend\nconnector named[Ignored]\nnamed --> B',
 'named-collapsed-merge': 'flow subGraph1[Named]@{ view: collapsed }\nA\nend\nflow\nB\nend\nC --> B',
 'edge-id-collision': 'A subGraph0@--> B\nflow\nC\nend\nsubGraph0 --> D',
};
const cases = Object.entries(bodies).map(([id, body]) => {
 const source = `agentflow-beta\n${body}`;
 const parsed = parseAgentflow(source);
 const nodes = [...parsed.model.vertices.map(node => ({ id: node.id, label: node.text, flow: false, parent: node.parent ?? null, hidden: node.collapsedInto ?? null, connector: node.connector })),
   ...parsed.model.flows.map(node => ({ id: node.id, label: node.title, flow: true, parent: node.parent ?? null, hidden: node.collapsedInto ?? null, collapsed: node.collapsed }))];
 return { id, source, renderingExceptions: [],
   expected: { error: parsed.diagnostics.some(item => item.severity === 'error'), nodes,
   edges: parsed.model.edges.map(edge => ({ from: edge.start, to: edge.end })) },
   // The title a connector gives to an existing flow is not drawn, and we say so.
   ...(id === 'connector-after' || id === 'named-connector-reference' ? { ignoredTitles: 1 } : {}) };
});
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/identities.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow identity corpus drift.');
console.log(`Agentflow identity corpus: ${cases.length} cases.`);
