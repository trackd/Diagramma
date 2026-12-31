import {execFileSync} from 'node:child_process';
import {mkdir,mkdtemp,readFile,readdir,writeFile} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import { openBrowser } from './browser.mjs';
import {prepareLatestReferences} from './latest-references.mjs';
import {renderEngines,comparisonReport} from './comparison-report.mjs';
import {recordBrowserVersion,writeRunManifest} from './run-manifest.mjs';
import {writeMetadata} from './metadata.mjs';

const here=path.dirname(fileURLToPath(import.meta.url)),root=path.resolve(here,'../..');
const argument=(name,fallback)=>{const index=process.argv.indexOf(name);if(index<0)return fallback;if(!process.argv[index+1]||process.argv[index+1].startsWith('--'))throw new Error(name+' requires a value.');return process.argv[index+1];};
const fixtures=path.resolve(argument('--fixtures',path.join(root,'tests/Diagramma.Tests/Fixtures/Comparison')));
const selected=argument('--fixture',null),browserPath=process.env.CHROME_PATH;
if(!browserPath)throw new Error('Set CHROME_PATH to a chrome-headless-shell, Chromium or Chrome executable.');
const availableWidth=Number(argument('--available-width','800'));
const classic=process.argv.includes('--classic');
if(!Number.isFinite(availableWidth)||availableWidth<1||availableWidth>16384)throw new Error('Available width must be between 1 and 16384 pixels.');
const outputRoot=path.join(here,'output');
await mkdir(outputRoot,{recursive:true});
const outputArgument=argument('--output',null);
const output=outputArgument?path.resolve(outputArgument):await mkdtemp(path.join(outputRoot,'run-'));
await mkdir(output,{recursive:true});
if((await readdir(output)).length)throw new Error('Comparison output must be empty; use a new directory so stale renders cannot be mistaken for current output.');
const sources=path.join(output,'sources');
await mkdir(sources,{recursive:true});
const files=(await readdir(fixtures)).filter(file=>file.endsWith('.mmd')&&(!selected||file===selected+'.mmd')).sort();
if(!files.length)throw new Error('No matching Mermaid fixtures.');
for(const file of files){const source=await readFile(path.join(fixtures,file));await writeFile(path.join(sources,file),source);await writeFile(path.join(output,file),source);}

const references=await prepareLatestReferences(output);
let mermaid13,v13SetupError;
try{({default:mermaid13}=await import(pathToFileURL(references.mermaid13Entry)));mermaid13.initialize({startOnLoad:false,fontFamily:'Arial'});}
catch(error){v13SetupError=String(error);}
await writeRunManifest(output,sources,{command:'compare',referenceVersions:references.versions,referenceCheckedAt:references.checkedAt,selectedFixture:selected,browserPath,availableWidth,appearance:classic?'classic':'modern'});
let exporter=process.env.DIAGRAMMA_SVG_EXPORTER;
if(!exporter){execFileSync('dotnet',['build',path.join(here,'Exporter/Exporter.csproj'),'-m:4','--verbosity','quiet'],{stdio:'inherit'});exporter=path.join(here,'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');}
try{execFileSync('dotnet',[exporter,sources,output,'--available-width',String(availableWidth),'--parts',...(classic?['--classic']:[])],{stdio:'inherit'});}catch(error){if(error.status!==1)throw error;}
const browser=await openBrowser({ executablePath: browserPath });
const results=[];
try{
 await recordBrowserVersion(output,browser);
 const capture=await browser.newPage();
 await capture.setViewport({width:960,height:640,deviceScaleFactor:1});
 for(const file of files){
  const name=file.slice(0,-4),source=await readFile(path.join(sources,file),'utf8');
  let diagnostics='';
  try{diagnostics=await readFile(path.join(output,name+'.diagnostics.txt'),'utf8');}catch(error){if(error.code!=='ENOENT')throw error;}
  const engines=await renderEngines({
   v13:()=>{if(v13SetupError)throw new Error(v13SetupError);return mermaid13.render('diagram-'+name,source,{availableWidth});},
   diagramma:async()=>({svg:await readFile(path.join(output,name+'.svg'),'utf8')}),
  });
  const background=engines.diagramma.svg?.match(/<rect\b[^>]*width="100%"[^>]*height="100%"[^>]*fill="(#[\da-f]+)"/i)?.[1]??null;
  for(const [engine,suffix]of [['v13','mermaid'],['diagramma','diagramma']]){
   const rendered=engines[engine];
   if(rendered.error){await writeFile(path.join(output,name+'.'+engine+'-error.txt'),rendered.error);continue;}
   try {
   rendered.file=name+'.'+(engine==='diagramma'?'':suffix+'.')+'svg';
   await writeFile(path.join(output,rendered.file),rendered.svg);
   await capture.setContent('<!doctype html><style>html,body{margin:0;background:white;width:960px;height:640px}body{display:flex;align-items:center;justify-content:center;overflow:hidden}body>svg{width:928px!important;height:608px!important;max-width:none!important;max-height:none!important}</style><body>');
   await capture.evaluate(({svg,background})=>{
    document.body.innerHTML=svg;
    if(background){const root=document.querySelector('svg'),box=root.viewBox.baseVal,rectangle=document.createElementNS('http://www.w3.org/2000/svg','rect');for(const [key,value]of Object.entries({x:box.x,y:box.y,width:box.width,height:box.height,fill:background}))rectangle.setAttribute(key,String(value));root.insertBefore(rectangle,root.firstChild);}
   },{svg:rendered.svg,background:engine==='diagramma'?null:background});
   await capture.evaluate(async()=>{
    await document.fonts.ready;
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
   });
   const png=await capture.screenshot({type:'png'});
   rendered.preview=name+'.'+suffix+'.png';
   rendered.previewData='data:image/png;base64,'+Buffer.from(png).toString('base64');
   await writeFile(path.join(output,rendered.preview),png);
   } catch(error) {
    rendered.error=String(error);
    await writeFile(path.join(output,name+'.'+engine+'-error.txt'),rendered.error);
   }
  }
  results.push({name,source,diagnostics,engines,error:engines.v13.error,diagrammaError:engines.diagramma.error,warnings:engines.v13.warnings??[],compositingBackground:background});
  console.log(name+': '+Object.entries(engines).map(([engine,result])=>engine+' '+(result.error?'failed/unsupported':result.warnings?.length?'rendered with '+result.warnings.length+' warning(s)':'rendered')).join(', '));
 }
 const payload={referenceVersion:references.versions.v13,referenceCheckedAt:references.checkedAt,results};
 await writeFile(path.join(output,'results.json'),JSON.stringify(payload,(key,value)=>key==='previewData'?undefined:value,2));
 await writeFile(path.join(output,'comparison.html'),comparisonReport(results,references.versions,{checkedAt:references.checkedAt}));
 await writeFile(path.join(output,'comparison-portable.html'),comparisonReport(results,references.versions,{portable:true,checkedAt:references.checkedAt}));
 const portable=await browser.newPage();
 await portable.goto(pathToFileURL(path.join(output,'comparison-portable.html')).href);
 const loaded=await portable.evaluate(async()=>{await Promise.all([...document.images].map(image=>image.decode()));return {panels:document.querySelectorAll('figure[data-engine]').length,images:document.images.length};});
 const expectedImages=results.reduce((count,result)=>count+Object.values(result.engines).filter(engine=>!engine.error).length,0);
 if(loaded.panels!==results.length*2||loaded.images!==expectedImages)throw new Error('Comparison report lost a renderer panel or preview.');
 await writeMetadata(output,browser,results);
 console.log('Comparison: '+path.join(output,'comparison.html'));
 if(results.some(result=>result.diagrammaError||result.error))process.exitCode=1;
}finally{
 await browser.close();
}
