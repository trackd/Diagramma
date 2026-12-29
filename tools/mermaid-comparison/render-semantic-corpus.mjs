import {readFile,writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {parseClass} from './node_modules/mermaid13/dist/chunks/diagram-class-language.mjs';
import {parseKanban} from './node_modules/mermaid13/dist/chunks/diagram-kanban-language.mjs';
import {parseIshikawa} from './node_modules/mermaid13/dist/chunks/diagram-ishikawa-language.mjs';
import {parseC4} from './node_modules/mermaid13/dist/chunks/diagram-c4-language.mjs';

const venn='venn-beta\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B: 3\ntext A,B "AB"';
const radar='radar-beta\naxis a["Speed"], b["Quality"], c["Cost"], d["Safety"], e["Reach"]';
const cynefin=count=>'cynefin-beta\nclear "Routine"\ncomplicated "Analyze"\ncomplex "Experiment"\nchaotic "Act"\nconfusion '+Array.from({length:count},(_,i)=>'"Item '+(i+1)+'"').join(' ')+'\ncomplex --> complicated: "Learn"';
const sequence='sequenceDiagram\nparticipant C as Client\nparticipant S as Service\nC->>+S: Request\nloop Retry\nNote right of S: Waiting\nS->>S: Check\nalt Found\nS-->>C: Reply\nelse Missing\nS-->>C: Failure\nend\nend\ndeactivate S';
const packet='%%{init: {"packet":{"bitsPerRow":16,"bitWidth":24,"rowHeight":40,"paddingX":16,"paddingY":24}}}%%\npacket-beta\n0-3: "Header"\n4-7: "Flags"\n8-15: "Length"\n16-31: "Payload"';
const boundary=(macro,args)=>'C4Context\n'+macro+'(g, "Group"'+args+') {\nSystem(app, "Application")\n}';
const deployment=args=>'C4Deployment\nDeployment_Node(host, "Host"'+args+') {\nContainer(app, "Application", "C#")\n}';
const git=direction=>'gitGraph '+direction+':\ncommit id: "root" tag: "v1"\nbranch feature\ncommit id: "change" type: HIGHLIGHT\ncheckout main\ncommit id: "main-work" type: REVERSE\nmerge feature id: "release" tag: "v2"';
const entries=[
 ['git-merge-lr','gitgraph',git('LR')],
 ['git-merge-tb','gitgraph',git('TB')],
 ['git-merge-bt','gitgraph',git('BT')],
 ['block-cycle','block','block-beta\ncolumns 3\nA-- "Next" -->B\nB -.-> C\nC ==> A'],
 ['block-reverse','block','block-beta\ncolumns 3\nA B C\nC --> A'],
 ['block-horizontal','block','block-beta\ncolumns 2\nA-- "Next" -->B'],
 ['block-vertical','block','block-beta\ncolumns 1\nA-- "Next" -->B'],
 ['block-nested','block','block-beta\ncolumns 2\nblock:G\ncolumns 2\nA["First"] B["Second"]\nend\nC["Outside"]\nA-- "Next" -->B'],
 ['block-span','block','block-beta\ncolumns 2\nH["Header"]:2\nA-- "Next" -->B'],
 ['block-parallel','block','block-beta\ncolumns 2\nA-- "Go" -->B\nB-- "Return" -->A'],
 ['block-self','block','block-beta\nA-- "Next" -->A'],
 ['venn-two','venn',venn],
 ['venn-three','venn',venn.replace('union A,B: 3','set C[Gamma]: 10\nunion A,B: 3\nunion A,C: 3\nunion B,C: 3\nunion A,B,C: 1')+'\ntext A,C "AC"\ntext B,C "BC"\ntext A,B,C "ABC"'],
 ['radar-axes','radar',radar],
 ['radar-configured-axes','radar','%%{init: {"radar":{"width":400,"height":200}}}%%\n'+radar],
 ['cynefin-four','cynefin',cynefin(4)],
 ['cynefin-eight-hidden-descriptions','cynefin','%%{init: {"cynefin":{"showDomainDescriptions":false}}}%%\n'+cynefin(8)],
 ['sequence-frames','sequence',sequence],
 ['packet-fields','packet',packet],
 ['packet-split-field','packet',packet.slice(0,packet.indexOf('0-3:'))+'0-3: "Header"\n4-31: "Payload"'],
 ['flowchart-branches','flowchart','flowchart LR\nsubgraph Processing\nA[Receive] --> B{Valid}\nB -->|Yes| C[Save]\nB -->|No| D[Reject]\nend\nC --> E[Done]\nD --> E'],
 ['flowchart-cycle','flowchart','flowchart TD\nA[Start] --> B{Ready}\nB -->|Yes| C[Done]\nB -->|No| A'],
 ['state-transitions','state','stateDiagram-v2\nReady --> Working: Start\nWorking --> Finished: Complete\nWorking --> Ready: Retry'],
 ['class-markers','class','classDiagram\ndirection LR\nA <|-- B\nC *-- D\nE o-- F\nG --> H\nI ..> J\nK <|.. L'],
 ['entity-cardinality','er','erDiagram\nCUSTOMER ||--o{ ORDER : places\nCUSTOMER {\nint id PK\nstring name\n}'],
 ['kanban-columns','kanban','kanban\n  todo[Todo]\n    a[Design]\n    b[Build]\n  done[Done]\n    c[Ship]'],
 ['kanban-metadata','kanban',"kanban\n  todo[Todo]\n    a[Design]@{assigned: 'Alice', ticket: DOC-42, priority: 'High'}\n  done[Done]\n    c[Ship]@{assigned: 'Bob', ticket: REL-3}"],
 ['ishikawa-causes','ishikawa','ishikawa-beta\nSlow build\n  Process\n    Reviews\n    Dependencies\n  Tools\n    Hardware'],
 ['sankey-zero','sankey','sankey-beta\nA,B,0'],
 ['sankey-zero-branches','sankey','sankey-beta\nA,B,0\nA,C,0\nB,D,0\nC,D,0'],
 ['sankey-mixed-zero','sankey','sankey-beta\nA,B,4\nA,C,0\nB,D,4\nC,D,0'],
 ['sankey-zero-formatted','sankey','%%{init: {"sankey":{"width":420,"height":240,"prefix":"$","suffix":" units"}}}%%\nsankey-beta\nA,B,0'],
 ['venn-zero-set','venn','venn-beta\nset A: 0\nset B: 10'],
 ['venn-all-zero','venn','venn-beta\nset A: 0\nset B: 0'],
 ['venn-zero-intersection','venn','venn-beta\nset A[Alpha]: 10\nset B[Beta]: 10\nunion A,B: 0\ntext A,B "Shared"'],
 ['c4-deployment-nested','c4','C4Deployment\nDeployment_Node(cloud, "Cloud", "Provider") {\nDeployment_Node(host, "Host", "Linux") {\nContainer(app, "Application", "C#")\n}\n}'],
 ['c4-deployment-description','c4',deployment(', "Linux", "Region EU"')],
 ['c4-deployment-empty-type','c4',deployment(', "", "Region EU"')],
 ['c4-deployment-default-type','c4',deployment('')],
 ['c4-deployment-named','c4',deployment(', $type="Linux", $descr="Region EU"')],
 ['c4-deployment-named-description','c4',deployment(', $descr="Region EU"')],
 ['c4-generic-boundary','c4',boundary('Boundary',', "Team", "tag", "https://example.test", "Region EU"')],
 ['c4-generic-named-description','c4',boundary('Boundary',', $descr="Region EU"')],
 ['c4-system-boundary-tags','c4',boundary('System_Boundary',', "tag"')],
 ['c4-system-boundary-named','c4',boundary('System_Boundary',', $descr="Region EU"')],
 ['c4-system-boundary-description','c4',boundary('System_Boundary',', "tag", "https://example.test", "Region EU"')],
 ['c4-generic-default-type','c4',boundary('Boundary','')],
 ['c4-generic-empty-type','c4',boundary('Boundary',', "", $descr="Region EU"')],
 ['c4-generic-named-type','c4',boundary('Boundary',', $type="Team", $descr="Region EU"')],
 ['c4-deployment-sprite-tags','c4',deployment(', "Linux", "Region EU", "sprite", "tag", "https://example.test"')],
 ['c4-deployment-quoted-type','c4',deployment(', "$type=literal"')],
 ['c4-deployment-duplicate-type','c4',deployment(', $type="Linux", $type="Windows"')],
 ['c4-deployment-alias','c4',deployment(', "Linux", "Region EU"').replace('Deployment_Node(', 'Node_L(')],
];
const decode=text=>text.replace(/&#x([0-9a-f]+);|&#(\d+);|&(amp|lt|gt|quot|apos);/gi,(_,hex,number,name)=>hex?String.fromCodePoint(parseInt(hex,16)):number?String.fromCodePoint(Number(number)):({amp:'&',lt:'<',gt:'>',quot:'"',apos:"'"})[name.toLowerCase()]);
const attribute=(tag,name)=>decode(tag.match(new RegExp(`(?:^|\\s)${name}="([^"]*)"`))?.[1]??'');
mermaid.initialize({startOnLoad:false,fontFamily:'Arial'});
const cases=[];
for(const [id,type,source] of entries){
 const {svg}=await mermaid.render('semantic-'+id,source);
 const groups=[...svg.matchAll(/<g\b[^>]*>/g)].map(([tag])=>({classes:attribute(tag,'class').split(' '),id:attribute(tag,'data-id')}));
 const texts=[...svg.matchAll(/<text\b[^>]*>([\s\S]*?)<\/text>/g)].map(([,text])=>decode(text.replace(/<[^>]*>/g,'')).replace(/\s+/g,' ').trim()).filter(Boolean);
 const expected={visibleText:texts.sort()};
 if(type==='gitgraph'){
  expected.branches=groups.filter(group=>group.classes.includes('branch-lane')).map(group=>group.id).sort();
  expected.commits=[...svg.matchAll(/<g\b([^>]*)class="commit-bullet\s[^"]*"([^>]*)>([\s\S]*?)<\/g>/g)].map(([,before,after,body])=>{
   const shape=body.match(/<(?:circle|rect)\b[^>]*>/)?.[0];
   if(!shape)throw new Error('Missing native commit shape.');
   const center=shape.startsWith('<circle')?{x:Number(attribute(shape,'cx')),y:Number(attribute(shape,'cy'))}
    :{x:Number(attribute(shape,'x'))+Number(attribute(shape,'width'))/2,y:Number(attribute(shape,'y'))+Number(attribute(shape,'height'))/2};
   return {id:attribute(before+' '+after,'data-id'),...center};
  });
  expected.edges=[...svg.matchAll(/<path\b[^>]*>/g)].filter(([tag])=>attribute(tag,'class').split(' ').includes('arrow')).map(([tag])=>{const [from,to]=attribute(tag,'data-id').split('>');return {from,to};});
 }
 if(type==='block'){
  const tags=[...svg.matchAll(/<(?:g|path)\b[^>]*>/g)].map(([tag])=>({classes:attribute(tag,'class').split(' '),ast:attribute(tag,'data-ast')}));
  expected.blocks=tags.filter(tag=>tag.ast.startsWith('block:')).map(tag=>tag.ast.slice(6)).sort();
  expected.edges=tags.filter(tag=>tag.ast.startsWith('edge:')&&tag.classes.includes('flowchart-link')).map(tag=>{const [from,to]=tag.ast.slice(5).split('->');return {from,to};});
 }
 if(['flowchart','state','class','er'].includes(type)){
  const tags=[...svg.matchAll(/<(?:g|path)\b[^>]*>/g)].map(([tag])=>({classes:attribute(tag,'class').split(' '),ast:attribute(tag,'data-ast')}));
  expected.nodes=[...new Set(tags.filter(tag=>tag.ast.startsWith('n:')).map(tag=>tag.ast.slice(2)))].sort();
  expected.edges=tags.filter(tag=>tag.ast.startsWith('e:')&&(tag.classes.includes('edge')||tag.classes.includes('transition'))).map(tag=>{const [from,to]=tag.ast.slice(2).split('>');return {from,to};});
  if(type==='class'){
   // SVG data-ast records declaration order. Arrow targets and ownership markers
   // define the semantic orientation independently of which side was written first.
   expected.declaredEdges=expected.edges;
   expected.edges=parseClass(source).model.relations.map(relation=>{
    const ends=[relation.start,relation.end];
    const target=ends.findIndex(end=>['extension','dependency'].includes(end.type));
    const owner=ends.findIndex(end=>['composition','aggregation'].includes(end.type));
    const from=target>=0?1-target:owner>=0?owner:0;
    return {from:ends[from].id,to:ends[1-from].id};
   });
  }
 }
 if(type==='kanban'){
  const model=parseKanban(source).model;
  expected.columns=model.columns.map(column=>({id:model.items[column.item].id,cards:column.cards.map(index=>model.items[index].id)}));
 }
 if(type==='ishikawa'){
  const model=parseIshikawa(source).model;
  expected.causes=[{text:model.effect.text,parent:null}];
  const visit=(causes,parent)=>{for(const cause of causes){expected.causes.push({text:cause.text,parent});visit(cause.causes,cause.text);}};
  visit(model.causes,model.effect.text);
 }
 if(type==='c4'){
  const model=parseC4(source).model;
  expected.members=[...model.boundaries.map(item=>({id:item.alias,group:true,parent:item.parent<0?null:model.boundaries[item.parent].alias})),...model.elements.map(item=>({id:item.alias,group:false,parent:item.parent<0?null:model.boundaries[item.parent].alias}))];
 }
 if(type==='sequence'){
  expected.participants=groups.filter(g=>g.classes.includes('participant')).map(g=>g.id);
  expected.messages=groups.filter(g=>g.classes.includes('message')).map(g=>{const [from,to]=g.id.replace(/^m:/,'').replace(/#\d+$/,'').split('>');return {from,to};});
  expected.fragments=groups.filter(g=>g.classes.includes('fragment')).map(g=>g.classes.find(c=>c.startsWith('fragment-')).slice(9)).sort();
 }
 if(type==='packet')expected.fieldPieces=[...svg.matchAll(/<rect\b[^>]*>/g)].filter(([tag])=>attribute(tag,'class')==='packetBlock').map(([tag])=>attribute(tag,'data-id'));
 cases.push({id,type,source,expected});
}
const content=JSON.stringify({reference:'13.0.0',purpose:'Rendered text, data and topology contracts; parser agreement alone is insufficient.',cases},null,2)+'\n';
const file=new URL('../../tests/Diagramma.Tests/Fixtures/Completion/render-semantics.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(file,content);
else if(await readFile(file,'utf8')!==content)throw new Error('Rendered semantic corpus drift.');
console.log(`${cases.length} independent native rendered semantic cases verified.`);
