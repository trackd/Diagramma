import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import {selectLatestReferences,prepareLatestReferences} from './latest-references.mjs';

test('latest references select the numerically newest stable v13 and ignore other majors',()=>{
 const versions=['12.4.1','13.0.0-beta.10','13.0.0','13.0.9','13.0.10','13.1.0-beta.1','14.0.0'];
 assert.deepEqual(selectLatestReferences({versions:Object.fromEntries(versions.reverse().map(version=>[version,{}]))}),{v13:'13.0.10'});
});
test('latest references never select a v13 prerelease',()=>{
 assert.deepEqual(selectLatestReferences({versions:{'13.0.0':{},'13.1.0-rc.2':{}}}),{v13:'13.0.0'});
});
test('latest references reject an absent stable v13 and malformed version names',()=>{
 assert.throws(()=>selectLatestReferences({versions:{'12.4.1':{},'13.0.0-beta.8':{},'13.0.1/unsafe':{}}}),/stable v13/);
});
test('failed update checks do not silently use cached references',async()=>{
 await assert.rejects(prepareLatestReferences('unused',{cacheRoot:null,fetchImpl:async()=>({ok:false,status:503}),installer:()=>assert.fail('install must not run')}),/No stale reference/);
});
test('each comparison checks updates, verifies installed versions and records exact resolved references',async()=>{
 const directory=await fs.mkdtemp(path.join(os.tmpdir(),'diagramma-latest-'));
 let requestCount=0;
 const fetchImpl=async()=>({ok:true,json:async()=>({versions:{[requestCount++===0?'13.0.0':'13.0.1']:{}}})});
 const installer=async(root,versions)=>{
  const manifest=JSON.parse(await fs.readFile(path.join(root,'package.json'),'utf8'));
  assert.equal(manifest.dependencies.mermaid13,'npm:mermaid@'+versions.v13);
  const folder=path.join(root,'node_modules','mermaid13');
  await fs.mkdir(folder,{recursive:true});
  await fs.writeFile(path.join(folder,'package.json'),JSON.stringify({name:'mermaid',version:versions.v13,main:'index.mjs'}));
  await fs.writeFile(path.join(folder,'index.mjs'),'export default {};');
 };
 try{
  assert.equal((await prepareLatestReferences(directory,{fetchImpl,installer,cacheRoot:null})).versions.v13,'13.0.0');
  const second=await prepareLatestReferences(directory,{fetchImpl,installer,cacheRoot:null});
  assert.equal(second.versions.v13,'13.0.1');
  assert.equal(requestCount,2);
  const recorded=JSON.parse(await fs.readFile(path.join(directory,'reference-versions.json'),'utf8'));
  assert.deepEqual(recorded.versions,{v13:'13.0.1'});
  assert.ok(Number.isFinite(Date.parse(recorded.checkedAt)));
  const staleInstaller=async(root,versions)=>{
   await installer(root,versions);
   const file=path.join(root,'node_modules/mermaid13/package.json');
   const stale=JSON.parse(await fs.readFile(file,'utf8'));
   stale.version='13.0.0-beta.8';
   await fs.writeFile(file,JSON.stringify(stale));
  };
  await assert.rejects(prepareLatestReferences(directory,{fetchImpl,installer:staleInstaller,cacheRoot:null}),/expected 13\.0\.1, got 13\.0\.0-beta\.8/);
 }finally{
  const resolved=await fs.realpath(directory);
  assert.equal(path.dirname(resolved),await fs.realpath(os.tmpdir()));
  assert.ok(path.basename(resolved).startsWith('diagramma-latest-'));
  await fs.rm(resolved,{recursive:true,force:true});
 }
});

test('versioned cache reuses installs but checks the registry on every run',async()=>{
 const directory=await fs.mkdtemp(path.join(os.tmpdir(),'diagramma-cache-'));
 const cacheRoot=path.join(directory,'cache');
 let requests=0,installs=0;
 let version='13.0.0';
 const fetchImpl=async()=>{requests++;return {ok:true,json:async()=>({versions:{[version]:{}}})};};
 const installer=async(root,versions)=>{
  installs++;
  const folder=path.join(root,'node_modules','mermaid13');
  await fs.mkdir(folder,{recursive:true});
  await fs.writeFile(path.join(folder,'package.json'),JSON.stringify({name:'mermaid',version:versions.v13,main:'index.mjs'}));
  await fs.writeFile(path.join(folder,'index.mjs'),'export default {};');
 };
 try{
  const first=await prepareLatestReferences(path.join(directory,'first'),{fetchImpl,installer,cacheRoot});
  const second=await prepareLatestReferences(path.join(directory,'second'),{fetchImpl,installer,cacheRoot});
  assert.equal(first.reusedInstall,false);
  assert.equal(second.reusedInstall,true);
  assert.equal(first.directory,second.directory);
  assert.equal(requests,2);
  assert.equal(installs,1);
  const metadata=JSON.parse(await fs.readFile(path.join(directory,'second/reference-versions.json'),'utf8'));
  assert.equal(metadata.referenceDirectory,first.directory);
  assert.equal(metadata.reusedInstall,true);
  await fs.rename(second.mermaid13Entry,second.mermaid13Entry+'.missing');
  await assert.rejects(prepareLatestReferences(path.join(directory,'broken'),{fetchImpl,installer,cacheRoot}),/ENOENT|Cannot find/);
  assert.equal(installs,1);
  await fs.rename(second.mermaid13Entry+'.missing',second.mermaid13Entry);
  version='13.0.1';
  const third=await prepareLatestReferences(path.join(directory,'third'),{fetchImpl,installer,cacheRoot});
  assert.notEqual(third.directory,first.directory);
  assert.equal(installs,2);
  assert.equal(requests,4);
  await assert.rejects(prepareLatestReferences(path.join(directory,'failed'),{cacheRoot,installer,fetchImpl:async()=>({ok:false,status:503})}),/No stale reference/);
  assert.equal(installs,2);
  await fs.writeFile(path.join(third.directory,'node_modules/mermaid13/package.json'),JSON.stringify({version:'13.0.0-beta.8'}));
  await assert.rejects(prepareLatestReferences(path.join(directory,'drift'),{fetchImpl,installer,cacheRoot}),/Reference install drift/);
  assert.equal(installs,2);
 }finally{await fs.rm(directory,{recursive:true,force:true});}
});

test('failed cache installs release their lock and never publish a verified marker',async()=>{
 const directory=await fs.mkdtemp(path.join(os.tmpdir(),'diagramma-cache-'));
 const cacheRoot=path.join(directory,'cache');
 const fetchImpl=async()=>({ok:true,json:async()=>({versions:{'13.0.0':{}}})});
 let release;
 const pending=new Promise(resolve=>{release=resolve;});
 let started;
 const ready=new Promise(resolve=>{started=resolve;});
 const installer=async()=>{started();await pending;throw new Error('test install failure');};
 try{
  const first=prepareLatestReferences(path.join(directory,'first'),{fetchImpl,installer,cacheRoot});
  await ready;
  await assert.rejects(prepareLatestReferences(path.join(directory,'second'),{fetchImpl,installer:()=>assert.fail('concurrent install'),cacheRoot}),/already in progress/);
  release();
  await assert.rejects(first,/test install failure/);
  const folder=path.join(cacheRoot,'v13-13.0.0');
  await assert.rejects(fs.access(path.join(folder,'verified.json')),/ENOENT/);
  await assert.rejects(fs.access(path.join(folder,'.install-lock')),/ENOENT/);
 }finally{release();await fs.rm(directory,{recursive:true,force:true});}
});
