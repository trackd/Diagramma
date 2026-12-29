import {readFile,writeFile} from 'node:fs/promises';
import {parseAgentflow} from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
const reference=JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json',import.meta.url))).version;
if(reference!=='13.0.0')throw new Error(`Reference version drift: ${reference}`);
const bodies={};
for(const [id,value] of Object.entries({anchor:'&title Ready',alias:'*missing',tag:'!!str 42',customTag:'!custom Ready',colon:'first: second',endColon:'first:',at:'@value',percent:'%value',backtick:'`value',dash:'-',question:'?',bareColon:':',bracket:'a[b]',bangSuffix:'Ready!',ampersandMiddle:'A & B',asteriskMiddle:'a*b',hyphenWord:'-item',plainHash:'C#',url:'https://example.test',questionPrefix:'?value'})){
 bodies[id]=`A@{label: ${value}}`;
 bodies[`quoted-${id}`]=`A@{label: ${JSON.stringify(value)}}`;
}
Object.assign(bodies,{
 'ignored-alias':'A@{payload: *missing}',
 'ignored-tag':'A@{payload: !!str 42}',
 'ignored-list':'A@{payload: [one, *missing]}',
 'label-list':'A@{label: [one, *missing]}',
 'nested-list':'A@{payload: [one, [two, !tag value]]}',
 'quoted-list':'A@{label: ["&title Ready", "*missing", "!!str 42"]}',
 'list-colon':'A@{label: [one, two: three]}',
 'list-punctuation':'A@{label: [a:b, A & B, a*b, Ready!]}',
 'block-alias':'A@{\n payload:\n   nested: *missing\n}',
 'block-tag':'A@{\n payload:\n   nested: !!str 42\n}',
 'block-sequence':'A@{\n payload:\n   - one\n   - *missing\n}',
 'block-list-map':'A@{\n payload:\n   - name: one\n     value: !tag value\n}',
 'block-quoted':'A@{\n payload:\n   nested: "*missing"\n label: Good\n}',
 'literal-block':'A@{\n label: |-\n   &title Ready\n   *missing\n   !!str 42\n}',
 'label-before-bad':'A@{label: Changed, payload: *missing}',
 'shape-before-bad':'A@{shape: tool, label: Changed, payload: *missing}',
 'bracket-before-bad':'A[Changed]@{payload: *missing}',
 'comment-literal':'A@{label: Good # !tag &anchor *alias\n}',
});
const cases=Object.entries(bodies).map(([id,body])=>{
 const source=`agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
 const parsed=parseAgentflow(source);
 return{id,source,error:parsed.diagnostics.some(item=>item.severity==='error'),nodes:parsed.model.vertices.map(node=>({id:node.id,label:node.text})),warnings:parsed.diagnostics.filter(item=>item.severity==='warning').map(item=>item.code)};
});
const content=JSON.stringify({reference,cases},null,2)+'\n';
const output=new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/scalars.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(output,content);
else if(await readFile(output,'utf8')!==content)throw new Error('Agentflow scalar corpus drift.');
console.log(`Agentflow scalar corpus: ${cases.length} cases.`);
