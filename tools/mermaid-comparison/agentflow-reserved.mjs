import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {
 'bare': 'connectors\nA[Visible]',
 'bracket': 'connectors[Ignored]\nA[Visible]',
 'label': 'connectors@{label: 123}\nA[Visible]',
 'shape': 'connectors@{shape: banana}\nA[Visible]',
 'view': 'connectors@{view: collapsed}\nA[Visible]',
 'collection': 'connectors@{label: [one,two]}\nA[Visible]',
 'label-type': 'connectors@{label: 123, labelType: invalid}\nA[Visible]',
 'multiple': 'connectors[Ignored]\nconnectors@{label: 123}\nA[Visible]',
 'incoming': 'A[Visible] --> connectors',
 'outgoing': 'connectors --> A[Visible]',
 'both': 'A[Visible] --> connectors --> B[Done]',
 'nested': 'flow work[Work]\nconnectors@{shape: banana}\nA[Visible]\nend',
 'promoted': 'connectors@{label: 123}\nconnector connectors\nA[Visible]',
 'promoted-label': 'connectors@{label: 123}\nconnector connectors[Service]\nA[Visible]',
 'promoted-shape': 'connectors@{shape: banana}\nconnector connectors[Service]\nA[Visible]',
 'promoted-collection': 'connectors@{label: [one,two]}\nconnector connectors\nA[Visible]',
 'connector-first': 'connector connectors[Service]\nconnectors@{label: 123}\nA[Visible]',
 'named-flow': 'flow connectors[Work]\nA[Visible]\nend',
 'promoted-flow-metadata': 'connectors@{shape: banana, label: 123}\nflow connectors\nA[Visible]\nend',
 'flow-metadata': 'flow work@{shape: banana, label: 123}\nA[Visible]\nend',
 'connector-metadata': 'connector service@{shape: banana,label: 123}\nA[Visible]',
 'connector-typed-label': 'connector service[Service]@{label: 123,labelType: invalid}\nA[Visible]',
};
const cases = Object.entries(bodies).map(([id, body]) => {
 const source = `agentflow-beta\n${body}`;
 const result = parseAgentflow(source);
 return { id, source, error: result.diagnostics.some(item => item.severity === 'error'),
  nodes: [...result.model.vertices.map(node => ({id:node.id,label:node.text,flow:false,connector:node.connector})),
   ...result.model.flows.map(flow => ({id:flow.id,label:flow.title,flow:true,connector:false}))],
  warnings: result.diagnostics.filter(item => item.severity === 'warning').map(item => ({code:item.code,text:source.slice(item.range.start,item.range.end)})) };
});
const content = JSON.stringify({reference,cases},null,2)+'\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/reserved.json',import.meta.url);
if (process.argv.includes('--write')) await writeFile(output,content);
else if (await readFile(output,'utf8') !== content) throw new Error('Agentflow reserved-id corpus drift.');
console.log(`Agentflow reserved-id corpus: ${cases.length} cases.`);
