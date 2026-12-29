import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const axes = 'radar-beta\naxis a["Speed"], b["Quality"], c["Cost"], d["Safety"], e["Reach"]';
const body = axes + '\ncurve x["Current"]{4,10,2,8,6}\nmin 0, max 10, ticks 5';
const init = (radar, content = body) => '%%{init: ' + JSON.stringify({radar}) + '}%%\n' + content;
const dimensions = {width:360,height:300};
const entries = [
  ['defaults',body,[]],
  ['square',init({width:320,height:320}),['width','height']],
  ['wide',init({width:800,height:240}),['width','height']],
  ['tall',init({width:240,height:800}),['width','height']],
  ['width-only',init({width:400}),['width']],
  ['height-only',init({height:280}),['height']],
  ...['marginTop','marginRight','marginBottom','marginLeft'].map(key=>[key,init({[key]:120}),[key]]),
  ['asymmetric',init({...dimensions,marginTop:80,marginRight:120,marginBottom:70,marginLeft:90}),['width','height','marginTop','marginRight','marginBottom','marginLeft']],
  ['zero-margins',init({width:320,height:320,marginTop:0,marginRight:0,marginBottom:0,marginLeft:0}),['width','height','marginTop','marginRight','marginBottom','marginLeft']],
  ['tiny',init({width:1,height:1}),['width','height']],
  ['axes-only',init({width:400,height:200},axes),['width','height']],
  ['factors',init({...dimensions,axisScaleFactor:1.8,axisLabelFactor:1.4,curveTension:0.7}),['width','height']],
  ['strings',init({width:'0x200',height:'2e2',marginLeft:'32'}),['width','height','marginLeft']],
  ['yaml','---\nconfig:\n  radar:\n    width: 360\n    height: 300\n    marginLeft: 90\n---\n'+body,['width','height','marginLeft']],
  ['null-omitted','---\nconfig: {radar: {width: 360, height: 300}}\n---\n'+init({width:null,height:null}),['width','height']],
  ['precedence','---\nconfig: {radar: {width: 360, height: 300}}\n---\n'+init({width:480}),['width','height']],
  ['title',init(dimensions,body.replace('radar-beta','radar-beta\ntitle Comparison of delivery capabilities')),['width','height']],
];
const defaults={width:600,height:600,marginTop:50,marginRight:50,marginBottom:50,marginLeft:50};
mermaid.initialize({startOnLoad:false,fontFamily:'Arial'});
const cases=[];
for(const [id,source,keys] of entries){
  const prepared=await mermaid.prepare(source);
  const expected=keys.length?Object.fromEntries(Object.keys(defaults).map(key=>[key,Number(prepared.config.radar[key])])):null;
  const values=expected??defaults;
  const {svg}=await mermaid.render('radar-canvas-'+id,source);
  const lines=[...svg.matchAll(/<line class="radarAxisLine"[^>]*>/g)].map(([tag])=>{
    const n=key=>Number(tag.match(new RegExp(` ${key}="([^"]+)"`))?.[1]);
    return {center:[n('x1'),n('y1')],length:Math.hypot(n('x2')-n('x1'),n('y2')-n('y1'))};
  });
  const factor=id==='factors'?1.8:1;
  if(lines.length!==5||lines.some(line=>Math.abs(line.length-Math.min(values.width,values.height)/2*factor)>0.02||Math.abs(line.center[0]-values.marginLeft-values.width/2)>0.02||Math.abs(line.center[1]-values.marginTop-values.height/2)>0.02))throw new Error('Native radar canvas mismatch: '+id);
  cases.push({id,source,expected,axes:lines,viewBox:svg.match(/viewBox="([^"]+)"/)?.[1].split(' ').map(Number)});
}
const content=JSON.stringify({reference:'13.0.0',cases},null,2)+'\n';
const file=new URL('../../tests/Diagramma.Tests/Fixtures/Completion/radar-canvas.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(file,content);
else if(await readFile(file,'utf8')!==content)throw new Error('Radar canvas configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered Radar canvas cases verified.`);
