import {readFile,writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
const body='venn-beta\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B: 3';
const init=(venn,content=body,root={})=>'%%{init: '+JSON.stringify({...root,venn})+'}%%\n'+content;
const entries=[
  ['defaults',body,[],false],
  ['square',init({width:400,height:400}),['width','height']],
  ['wide',init({width:800,height:240}),['width','height']],
  ['tall',init({width:300,height:600}),['width','height']],
  ['width-only',init({width:500}),['width']],
  ['height-only',init({height:320}),['height']],
  ...[0,15,40,120,400,12.5].map(padding=>['padding-'+padding,init({width:400,height:300,padding}),['width','height','padding']]),
  ['tiny',init({width:1,height:1}),['width','height']],
  ['strings',init({width:'0x200',height:'3e2',padding:'20'}),['width','height','padding']],
  ['yaml','---\nconfig:\n  venn:\n    width: 400\n    height: 300\n    padding: 20\n---\n'+body,['width','height','padding']],
  ['null-omitted','---\nconfig: {venn: {width: 400, height: 300, padding: 20}}\n---\n'+init({width:null,height:null,padding:null}),['width','height','padding']],
  ['precedence','---\nconfig: {venn: {width: 400, height: 300}}\n---\n'+init({width:500}),['width','height']],
  ['title',init({width:400,height:300},body.replace('venn-beta','venn-beta\ntitle Shared interests')),['width','height']],
  ['long-text',init({width:160,height:120},'venn-beta\ntitle Shared groups\nset A[Alpha team with extensive context]: 10\n  text "Research and learning"\nset B[Beta team with equally long detail]: 8\n  text "Practice and delivery"\nunion A,B: 3\ntext A,B "Common interests of both groups"'),['width','height']],
  ...['default','dark','forest','neutral','base'].map(theme=>['theme-'+theme,init({theme}),[],true]),
  ['scoped-theme-wins',init({theme:'dark'},body,{theme:'forest'}),[],true],
  ['theme-null-omitted','---\nconfig: {venn: {theme: dark}}\n---\n'+init({theme:null}),[],true],
];
mermaid.initialize({startOnLoad:false,fontFamily:'Arial'});
const cases=[];
for(const [id,source,keys,theme] of entries){
  const prepared=await mermaid.prepare(source);
  const expected=keys.length?{width:Number(prepared.config.venn.width),height:Number(prepared.config.venn.height),padding:Number(prepared.config.venn.padding??15)}:null;
  const {svg}=await mermaid.render('venn-canvas-'+id,source);
  const circles=[...svg.matchAll(/<g class="venn-area venn-circle[^>]*>\s*<path[^>]* d="([^"]+)"/g)].map(([,d])=>{
    const numbers=d.match(/^M([\d.e+-]+),([\d.e+-]+)A([\d.e+-]+)/);
    if(!numbers)throw new Error('Unrecognized native circle: '+id);
    return {center:[Number(numbers[1])+Number(numbers[3]),Number(numbers[2])],radius:Number(numbers[3])};
  });
  if(circles.length!==2||circles.some(circle=>!Number.isFinite(circle.radius)||circle.radius<=0))throw new Error('Invalid native Venn circles: '+id);
  const values=expected??{width:800,height:450,padding:15};
  const effectivePadding=values.padding*2<Math.min(values.width,values.height-(id==='title'?24*values.width/800:0))?values.padding:0;
  if(id.startsWith('padding-')){
    const spans=[0,1].map(axis=>Math.max(...circles.map(circle=>circle.center[axis]+circle.radius))-Math.min(...circles.map(circle=>circle.center[axis]-circle.radius)));
    const ratios=[spans[0]/(values.width-effectivePadding*2),spans[1]/(values.height-effectivePadding*2)];
    if(Math.abs(Math.max(...ratios)-1)>0.002)throw new Error('Native padding fit mismatch: '+id);
  }
  cases.push({id,source,expected,...(theme?{theme:prepared.config.theme}:{}),circles,nativeEffectivePadding:effectivePadding,viewBox:svg.match(/viewBox="([^"]+)"/)?.[1].split(' ').map(Number)});
}
const content=JSON.stringify({reference:'13.0.0',cases},null,2)+'\n';
const file=new URL('../../tests/Diagramma.Tests/Fixtures/Completion/venn-canvas.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(file,content);
else if(await readFile(file,'utf8')!==content)throw new Error('Venn canvas corpus drift.');
console.log(`${cases.length} pinned native-rendered Venn canvas/theme cases verified.`);
