import {execFileSync} from 'node:child_process';
import {access, mkdir, readFile, writeFile, rm} from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';

const registry='https://registry.npmjs.org/mermaid';
function parsed(version){
 const match=/^(\d+)\.(\d+)\.(\d+)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$/.exec(version);
 return match?{version,parts:match.slice(1,4).map(Number),pre:match[4]?.split('.')??[]}:null;
}
function compare(first,second){
 for(let index=0;index<3;index++)if(first.parts[index]!==second.parts[index])return first.parts[index]-second.parts[index];
 if(!first.pre.length||!second.pre.length)return Number(!first.pre.length)-Number(!second.pre.length);
 for(let index=0;index<Math.max(first.pre.length,second.pre.length);index++){
  const a=first.pre[index],b=second.pre[index];
  if(a===b)continue;
  if(a===undefined||b===undefined)return a===undefined?-1:1;
  const numericA=/^\d+$/.test(a),numericB=/^\d+$/.test(b);
  if(numericA&&numericB)return Number(a)-Number(b);
  if(numericA!==numericB)return numericA?-1:1;
  return a<b?-1:1;
 }
 return 0;
}
// Mermaid 13 is the only reference: the latest stable 13.x release.
export function selectLatestReferences(metadata){
 const versions=Object.keys(metadata.versions??{}).map(parsed).filter(Boolean).sort(compare);
 const v13=versions.filter(version=>version.parts[0]===13&&!version.pre.length).at(-1)?.version;
 if(!v13)throw new Error('npm did not provide a stable v13 release.');
 return {v13};
}
async function packageManager(){
 const candidates=[process.env.DIAGRAMMA_PACKAGE_MANAGER_JS,process.env.npm_execpath];
 for(const directory of [path.dirname(process.execPath),path.dirname(path.dirname(process.execPath)),...(process.env.PATH??'').split(path.delimiter)])
  for(const entry of ['npm/bin/npm-cli.js','pnpm/bin/pnpm.mjs','pnpm/bin/pnpm.cjs'])candidates.push(path.join(directory,'node_modules',entry));
 for(const file of candidates.filter(Boolean)){
  try{await access(file);if(/\.[cm]?js$/i.test(file))return file;}catch{}
 }
 throw new Error('Run through npm/pnpm, or set DIAGRAMMA_PACKAGE_MANAGER_JS to its JavaScript CLI.');
}
export async function installReferencePackages(directory){
 const manager=await packageManager();
 const args=path.basename(manager).startsWith('pnpm')?['install','--ignore-scripts','--no-frozen-lockfile']:['install','--ignore-scripts','--no-audit','--no-fund'];
 execFileSync(process.execPath,[manager,...args],{cwd:directory,stdio:'inherit'});
}
async function verify(directory,versions){
 const installed=JSON.parse(await readFile(path.join(directory,'node_modules','mermaid13','package.json'),'utf8')).version;
 if(installed!==versions.v13)throw new Error(`Reference install drift for mermaid13: expected ${versions.v13}, got ${installed}.`);
 const require=createRequire(path.join(directory,'package.json'));
 const mermaid13Entry=require.resolve('mermaid13');
 await access(mermaid13Entry);
 return {mermaid13Entry};
}
export async function prepareLatestReferences(output,{fetchImpl=fetch,installer=installReferencePackages,cacheRoot=process.env.DIAGRAMMA_REFERENCE_CACHE}={}){
 const response=await fetchImpl(registry,{headers:{accept:'application/vnd.npm.install-v1+json','cache-control':'no-cache'},cache:'no-store',signal:AbortSignal.timeout(30000)});
 if(!response.ok)throw new Error(`Latest Mermaid version check failed: HTTP ${response.status}. No stale reference was substituted.`);
 const versions=selectLatestReferences(await response.json());
 const checkedAt=new Date().toISOString();
 const directory=cacheRoot?path.resolve(cacheRoot,`v13-${versions.v13}`):path.resolve(output,'references');
 const marker=path.join(directory,'verified.json');
 let reuse=false;
 if(cacheRoot){
  let cached;
  try{
   cached=JSON.parse(await readFile(marker,'utf8'));
  }catch(error){if(error.code!=='ENOENT')throw error;}
  if(cached){
   if(cached.v13!==versions.v13)throw new Error('Reference cache marker does not match the freshly resolved versions.');
   await verify(directory,versions);
   reuse=true;
  }
 }
 if(!reuse){
  await mkdir(directory,{recursive:true});
  const lock=path.join(directory,'.install-lock');
  try{await mkdir(lock);}catch(error){
   if(error.code==='EEXIST')throw new Error(`Reference installation is already in progress: ${directory}`);
   throw error;
  }
  try{
   await writeFile(path.join(directory,'package.json'),JSON.stringify({private:true,type:'module',dependencies:{mermaid13:'npm:mermaid@'+versions.v13}},null,2)+'\n');
   await installer(directory,versions);
   await verify(directory,versions);
   if(cacheRoot)await writeFile(marker,JSON.stringify(versions)+'\n');
  }finally{await rm(lock,{recursive:true});}
 }
 const policy={policy:'Latest stable Mermaid 13, checked on every comparison run.',registry,checkedAt,versions,...(cacheRoot?{referenceDirectory:directory,reusedInstall:reuse}:{})};
 await mkdir(output,{recursive:true});
 await writeFile(path.join(output,'reference-versions.json'),JSON.stringify(policy,null,2)+'\n');
 return {...policy,directory,...await verify(directory,versions)};
}
