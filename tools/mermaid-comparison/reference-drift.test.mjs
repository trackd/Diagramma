import {test} from 'node:test';
import {strict as assert} from 'node:assert';
import {compareInventories,main} from './reference-drift.mjs';
import {buildInventory} from './coverage.mjs';
import {mkdtemp,mkdir,readFile,writeFile,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';

async function fakeCheckout(directory,version,packages){
 await mkdir(path.join(directory,'packages/mermaid'),{recursive:true});
 await writeFile(path.join(directory,'packages/mermaid/package.json'),JSON.stringify({version}));
 for(const [name,files] of Object.entries(packages)){
  await mkdir(path.join(directory,'packages',name,'src/generated'),{recursive:true});
  await writeFile(path.join(directory,'packages',name,'package.json'),JSON.stringify({exports:{'.':'./src/index.ts','./language':'./src/language.ts'}}));
  for(const [file,content] of Object.entries(files))await writeFile(path.join(directory,'packages',name,'src',file),content);
 }
}

test('inventory discovery needs a mermaid source checkout',async()=>{
 await assert.rejects(buildInventory(),/source checkout is required/);
});

const source=(name,sha256)=>({source:`node_modules/@mermaid-js/diagram-flowchart/${name}`,sha256,map:'chunk.mjs.map'});
const row=(id,description='Old docs',state='implemented',origin=source('grammar.ts','a'))=>({id,module:'flowchart',category:'syntax',description,upstream:origin,parser:state,model:state,pixels:state,svg:state,raster:state});
const inventory=(features,sources=[source('grammar.ts','a')])=>({reference:{primary:'old'},features,modules:[{id:'flowchart',upstreamSources:sources}]});

test('reference drift separates added removed and changed vocabulary without transferring support claims',()=>{
 const baseline=inventory([row('same'),row('changed'),row('removed')]);
 const current=inventory([row('same','Old docs','unverified'),row('changed','New docs','unverified'),row('added','Added','unverified')]);
 const saved=structuredClone(baseline),savedCurrent=structuredClone(current);
 const result=compareInventories(baseline,current);
 assert.deepEqual(result.added.map(item=>item.id),['added']);
 assert.deepEqual(result.removed.map(item=>item.id),['removed']);
 assert.deepEqual(result.changed,[{id:'changed',before:'Old docs',after:'New docs'}]);
 assert.deepEqual(result.modules[0].baselinePixelStates,{implemented:3});
 assert.deepEqual(baseline,saved);
 assert.deepEqual(current,savedCurrent);
 assert.ok(!('pixels' in result.added[0]));
});

test('reference drift detects runtime source changes even when vocabulary is identical',()=>{
 const baseline=inventory([row('same')],[source('grammar.ts','a'),source('render.ts','b'),source('removed.ts','c')]);
 const current=inventory([row('same')],[source('grammar.ts','d'),source('render.ts','e'),source('added.ts','f')]);
 const result=compareInventories(baseline,current);
 assert.equal(result.changed.length,0);
 assert.deepEqual(result.modules[0].changedSources,[source('grammar.ts').source,source('render.ts').source]);
 assert.deepEqual(result.modules[0].addedSources,[source('added.ts').source]);
 assert.deepEqual(result.modules[0].removedSources,[source('removed.ts').source]);
 assert.deepEqual(result.modules[0].previouslyClaimedRowsNeedingSourceReview,['same']);
});

test('reference drift normalizes map directory prefixes and ignores chunk names',()=>{
 const baseline=inventory([row('same')]);
 const current=inventory([row('same')],[{...source('grammar.ts','a'),source:'../../node_modules/@mermaid-js/diagram-flowchart/grammar.ts',map:'newchunk.mjs.map'}]);
 assert.deepEqual(compareInventories(baseline,current).modules[0].changedSources,[]);
 assert.deepEqual(compareInventories(baseline,current).modules[0].addedSources,[]);
});

test('reference drift reports removed source claims and module membership changes',()=>{
 const baseline=inventory([row('same'),row('unknown','Unknown','unverified')]);
 baseline.modules.push({id:'removed',upstreamSources:[]});
 const current=inventory([],[]);
 current.modules.push({id:'new',upstreamSources:[source('new.ts','a')]});
 const result=compareInventories(baseline,current);
 assert.deepEqual(result.removedModules,['removed']);
 assert.equal(result.modules[1].newModule,true);
 assert.deepEqual(result.modules[0].previouslyClaimedRowsNeedingSourceReview,['same']);
 assert.deepEqual(result.modules[0].removedSources,[source('grammar.ts').source]);
});

test('reference drift leaves identical inventories with no review candidates',()=>{
 const baseline=inventory([row('same')]);
 const result=compareInventories(baseline,structuredClone(baseline));
 assert.equal(result.added.length+result.removed.length+result.changed.length,0);
 assert.deepEqual(result.modules[0].previouslyClaimedRowsNeedingSourceReview,[]);
});

test('reference drift retains manual reconciliation rows instead of reporting upstream removal',()=>{
 const historical=inventory([row('same','Reviewed docs'),row('manual','Manually audited behavior')]);
 const generated=inventory([row('same','Generated docs')]);
 const current=inventory([row('same','Generated docs')]);
 const result=compareInventories(historical,current,generated);
 assert.deepEqual(result.removed,[]);
 assert.deepEqual(result.changed,[]);
 assert.deepEqual(result.historicalSupplementalRows,[{id:'manual',description:'Manually audited behavior'}]);
 assert.deepEqual(result.modules[0].baselinePixelStates,{implemented:2});
});

test('reference drift discovers unknown modules only with explicit version and discovery opt-in',async()=>{
 const directory=await mkdtemp(path.join(tmpdir(),'diagramma-drift-'));
 try{
  await fakeCheckout(directory,'13.1.0',{'diagram-newtype':{'plugin.ts':'export const plugin = {};',
   'generated/docs.ts':'const docs = {[T.Header]: "New header"};','plugin.spec.ts':'const docs = {[T.Ignored]: "Spec"};'}});
  await assert.rejects(buildInventory(directory,{expectedCommit:null}),/expected 13.0.0, got 13.1.0/);
  await assert.rejects(buildInventory(directory,{expectedVersion:'13.1.0',expectedCommit:null}),/New upstream module newtype/);
  const discovered=await buildInventory(directory,{expectedVersion:'13.1.0',expectedCommit:null,allowUnknownModules:true});
  assert.deepEqual(discovered.modules.map(module=>module.id),['newtype']);
  assert.deepEqual(discovered.modules[0].implementation,[]);
  assert.deepEqual(discovered.features.filter(feature=>feature.category==='syntax').map(feature=>feature.id),['newtype/syntax/T.Header']);
  assert.equal(discovered.features[0].upstream.source,'packages/diagram-newtype/src/generated/docs.ts');
  assert.ok(discovered.features.every(feature=>['parser','model','pixels','svg','raster'].every(stage=>feature[stage]==='missing')));
  assert.equal(discovered.reference.primary,'13.1.0');
 }finally{await rm(directory,{recursive:true,force:true});}
});

test('reference drift checks the pinned checkout commit',async()=>{
 const directory=await mkdtemp(path.join(tmpdir(),'diagramma-drift-commit-'));
 try{
  await fakeCheckout(directory,'13.0.0',{});
  await assert.rejects(buildInventory(directory),/commit|git/i);
 }finally{await rm(directory,{recursive:true,force:true});}
});

test('drift command writes the drift report for another checkout',async()=>{
 const directory=await mkdtemp(path.join(tmpdir(),'diagramma-drift-main-'));
 try{
  await fakeCheckout(path.join(directory,'src'),'13.1.0',{'diagram-flowchart':{'plugin.ts':''}});
  await main(['--source-root',path.join(directory,'src'),'--output',path.join(directory,'out')],{
   inventory:async(root,options)=>{assert.equal(options.expectedVersion,'13.1.0');assert.equal(options.allowUnknownModules,true);
    return {...inventory([row('added','Added','unverified')]),reference:{primary:options.expectedVersion}};}});
  const report=JSON.parse(await readFile(path.join(directory,'out/drift.json'),'utf8'));
  assert.equal(report.current.primary,'13.1.0');
  assert.ok(report.added.some(item=>item.id==='added'));
 }finally{await rm(directory,{recursive:true,force:true});}
});
