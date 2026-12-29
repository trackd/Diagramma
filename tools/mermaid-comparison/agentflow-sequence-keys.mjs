import {readFile,writeFile} from 'node:fs/promises';
import {parseAgentflow} from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference=JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json',import.meta.url))).version;
if(reference!=='13.0.0')throw new Error(`Reference version drift: ${reference}`);
const bodies={};
for(const [id,key] of Object.entries({plain:'[label]',quoted:'["label"]',single:"['label']",nested:'[[label]]',deep:'[[[label]]]',
  escaped:'["\\u006cabel"]',empty:'[]',null:'[null]',emptyString:'[""]',list:'[one,two]',nestedNull:'[[null], two]',
  number:'[12, true, false]',infinity:'[.inf, -.inf, .nan]',colon:'["a:b"]',plainColon:'[a:b]',comma:'["a,b"]',
  comment:'[label, # ignored\n null]',multiline:'[\n label\n]',internalColon:'["la:bel", next]'}))bodies[id]=`A@{${key}: Work}`;
Object.assign(bodies,{
  shape:'A@{[shape]: tool, [label]: Work}',type:'A@{[labelType]: string, [label]: "**Literal**"}',
  collapsed:'flow work[Work]@{[view]: collapsed}\nInner\nend',
  block:'A@{\n [label]: Work\n [shape]: tool\n}',
  fragment:'A@{[la}@{bel]: Work}',
  duplicate:'A@{label: Changed, [label]: Other}',duplicateReverse:'A@{[label]: Changed, label: Other}',
  duplicateNested:'A@{[label]: Changed, [[label]]: Other}',duplicateEmpty:'A@{[]: one, [null]: two}',
  malformed:'A@{label: Changed, [label: Other}',badQuote:'A@{["Bad\\q"]: ignored, label: Changed}',
  alias:'A@{[*missing]: ignored, label: Changed}',tag:'A@{[!!str label]: Changed}',
  emptyItem:'A@{[label,,]: Changed}',trailing:'A@{[label,]: Work}',
  suffix:'A@{[label] junk: Changed}',nestedPayload:'A@{payload: [one, two], [label]: Work}',
});
const cases=Object.entries(bodies).map(([id,body])=>{
 const source=`agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
 const parsed=parseAgentflow(source);
 return{id,source,error:parsed.diagnostics.some(item=>item.severity==='error'),
  nodes:parsed.model.vertices.map(node=>({id:node.id,label:node.text,shape:node.shape,type:node.labelType,keys:Object.keys(node.metadata??{})})),
  flows:parsed.model.flows.map(flow=>({id:flow.id,collapsed:flow.collapsed}))};
});
const result=JSON.stringify({reference,cases},null,2)+'\n';
const file=new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/sequence-keys.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(file,result);
else if(await readFile(file,'utf8')!==result)throw new Error('Agentflow sequence-key corpus drift.');
console.log(`Agentflow sequence-key corpus: ${cases.length} cases.`);
