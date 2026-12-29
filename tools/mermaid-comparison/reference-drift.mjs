import {readFile, writeFile, mkdir} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {buildInventory} from './coverage.mjs';

const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const stages=['parser','model','pixels','svg','raster'];
const sourceKey=source=>source.replaceAll('\\','/').replace(/^.*?node_modules\//,'node_modules/');

/** Review candidates only: neither an unchanged hash nor an equal description proves conformance. */
export function compareInventories(baseline,current,baselineDiscovery=baseline){
 const before=new Map(baselineDiscovery.features.map(row=>[row.id,row]));
 const after=new Map(current.features.map(row=>[row.id,row]));
 const added=current.features.filter(row=>!before.has(row.id)).map(row=>({id:row.id,module:row.module,category:row.category,description:row.description}));
 const removed=baselineDiscovery.features.filter(row=>!after.has(row.id)).map(row=>({id:row.id,module:row.module,category:row.category,description:row.description}));
 const changed=[];
 for(const row of current.features){
  const old=before.get(row.id);
  if(old&&old.description!==row.description)changed.push({id:row.id,before:old.description,after:row.description});
 }
 const modules=[];
 for(const module of current.modules){
  const old=baselineDiscovery.modules.find(entry=>entry.id===module.id);
  const oldSources=new Map((old?.upstreamSources??[]).map(entry=>[sourceKey(entry.source),entry.sha256]));
  const newSources=new Map(module.upstreamSources.map(entry=>[sourceKey(entry.source),entry.sha256]));
  const changedSources=[...newSources].filter(([key,hash])=>oldSources.has(key)&&oldSources.get(key)!==hash).map(([source])=>source).sort();
  const addedSources=[...newSources.keys()].filter(key=>!oldSources.has(key)).sort();
  const removedSources=[...oldSources.keys()].filter(key=>!newSources.has(key)).sort();
  const rows=baseline.features.filter(row=>row.module===module.id);
  modules.push({id:module.id,newModule:!old,addedRows:added.filter(row=>row.module===module.id).length,
   removedRows:removed.filter(row=>row.module===module.id).length,changedRows:changed.filter(row=>after.get(row.id).module===module.id).length,
   changedSources,addedSources,removedSources,
   baselinePixelStates:Object.fromEntries([...new Set(rows.map(row=>row.pixels))].sort().map(state=>[state,rows.filter(row=>row.pixels===state).length])),
   previouslyClaimedRowsNeedingSourceReview:rows.filter(row=>stages.some(stage=>['implemented','exception'].includes(row[stage]))
    && (changedSources.includes(sourceKey(row.upstream.source))||removedSources.includes(sourceKey(row.upstream.source)))).map(row=>row.id)});
 }
 return {baseline:baseline.reference,current:current.reference,policy:'Read-only drift candidates. Existing claims remain historical; source or vocabulary equality does not establish current conformance.',
  added,removed,changed,historicalSupplementalRows:baseline.features.filter(row=>!before.has(row.id)).map(row=>({id:row.id,description:row.description})),
  removedModules:baselineDiscovery.modules.filter(old=>!current.modules.some(module=>module.id===old.id)).map(module=>module.id),modules};
}

const option=(args,name)=>{const index=args.indexOf(name);return index<0?undefined:args[index+1];};

/** Compares the committed inventory with one discovered from another mermaid checkout (for example, the next 13.x tag). */
export async function main(args=process.argv.slice(2),{inventory=buildInventory}={}){
 const checkout=option(args,'--source-root'),output=option(args,'--output'),baselineRoot=option(args,'--baseline-root');
 if(!checkout||!output)throw new Error('Usage: node reference-drift.mjs --source-root MERMAID_CHECKOUT --output NEW_DIRECTORY [--baseline-root CHECKOUT_AT_INVENTORY_TAG]');
 await mkdir(path.resolve(output),{recursive:true});
 const baseline=JSON.parse(await readFile(path.join(root,'docs/internal/mermaid-coverage.json'),'utf8'));
 const baselineDiscovery=baselineRoot?await inventory(path.resolve(baselineRoot)):baseline;
 const version=JSON.parse(await readFile(path.join(path.resolve(checkout),'packages/mermaid/package.json'),'utf8')).version;
 const current=await inventory(path.resolve(checkout),{expectedVersion:version,expectedCommit:null,allowUnknownModules:true});
 const report={checkedAt:new Date().toISOString(),...compareInventories(baseline,current,baselineDiscovery)};
 await writeFile(path.join(output,'inventory-current.json'),JSON.stringify(current,null,2)+'\n');
 await writeFile(path.join(output,'drift.json'),JSON.stringify(report,null,2)+'\n');
 console.log(`Reference drift ${report.baseline.primary} -> ${report.current.primary}: ${report.added.length} added, ${report.removed.length} removed, ${report.changed.length} changed vocabulary rows.`);
 for(const module of report.modules.filter(module=>module.addedRows||module.removedRows||module.changedRows||module.changedSources.length||module.addedSources.length||module.removedSources.length))
  console.log(`${module.id}: rows +${module.addedRows}/-${module.removedRows}/~${module.changedRows}; sources +${module.addedSources.length}/-${module.removedSources.length}/~${module.changedSources.length}; ${module.previouslyClaimedRowsNeedingSourceReview.length} historical claims to review`);
}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url))await main();
