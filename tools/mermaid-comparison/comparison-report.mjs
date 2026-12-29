const escape=value=>String(value).replace(/[&<>"']/g,char=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[char]);
// Renders Mermaid 13 and Diagramma side by side; one engine failing never hides the other.
export async function renderEngines(renderers){
 const outcomes=await Promise.all(Object.entries(renderers).map(async([engine,render])=>{
  try{
   const result=await render();
   if(typeof result.svg!=='string'||!result.svg.includes('<svg'))throw new Error('Renderer did not return an SVG.');
   return [engine,result];
  }catch(error){return [engine,{error:String(error)}];}
 }));
 return Object.fromEntries(outcomes);
}
export function comparisonReport(results,versions,{portable=false,checkedAt}={}){
 const titles={v13:'Mermaid '+versions.v13,diagramma:'Diagramma'};
 const cards=results.map(result=>`<article id="${escape(result.name)}" data-search="${escape(result.name.toLowerCase())}"><h2>${escape(result.name)}</h2><div class="images">${Object.entries(titles).map(([engine,title])=>{
  const rendered=result.engines[engine];
  const image=portable?rendered.previewData:rendered.preview;
  const svg=portable?'data:image/svg+xml;base64,'+Buffer.from(rendered.svg??'').toString('base64'):rendered.file;
  return `<figure data-engine="${engine}"><figcaption>${escape(title)}</figcaption>${rendered.error?`<pre class="error">Rendering failed or unsupported:\n${escape(rendered.error)}</pre>`:`<img src="${escape(image)}" alt="${escape(title+' '+result.name)}"><a download="${escape(result.name+'.'+engine+'.svg')}" href="${escape(svg)}">Original SVG</a>${rendered.warnings?.length?'<details open class="warnings"><summary>Renderer warnings ('+rendered.warnings.length+')</summary><pre>'+escape(JSON.stringify(rendered.warnings,null,2))+'</pre></details>':''}`}</figure>`;
 }).join('')}</div><details><summary>Exact source</summary><pre>${escape(result.source)}</pre></details>${result.diagnostics?`<details><summary>Diagramma diagnostics</summary><pre>${escape(result.diagnostics)}</pre></details>`:''}</article>`).join('\n');
 return `<!doctype html><meta charset="utf-8"><title>Mermaid 13 comparison</title><style>body{margin:0;padding:20px;background:#f4f6f9;color:#20242c;font:16px/1.5 system-ui}header,article{background:white;border:1px solid #d5dce5;border-radius:8px;padding:20px;margin-bottom:20px}h1{font-size:25px;margin:0}h2{font-size:20px;margin-top:0}.images{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:20px}figure{margin:0;min-width:0}figcaption{font-weight:bold;margin-bottom:8px}img{width:100%;height:auto;border:1px solid #e0e5ec}.error{white-space:pre-wrap;overflow-wrap:anywhere;background:#fff2cf;padding:12px;min-height:180px}pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:13px}.warnings{background:#fff2cf;padding:8px}.warnings pre{max-height:14em;overflow:auto}details{margin-top:12px}summary{cursor:pointer;color:#285ca5}input{font:inherit;padding:8px;width:500px;max-width:90%}[hidden]{display:none}@media(max-width:900px){.images{grid-template-columns:1fr}}</style><header><h1>Mermaid ${escape(versions.v13)} · Diagramma</h1><p>Version checked ${escape(checkedAt??'for this run')}: Mermaid ${escape(versions.v13)}, the latest stable v13. Every comparison checks npm again; the exact resolved version is recorded for reproducibility.</p><p>Each image is fitted into the same browser frame and preserves its proportions. Compare meaning, grouping, order, placement and readable connections. Modern styling may differ; pixel equality is not a goal. A failure is shown explicitly and does not hide the other renderer.</p><input id="filter" type="search" placeholder="Filter by example name" aria-label="Filter examples"></header>${cards}<script>const rows=[...document.querySelectorAll('article')];document.querySelector('#filter').addEventListener('input',event=>{for(const row of rows)row.hidden=!row.dataset.search.includes(event.target.value.toLowerCase());});if(location.hash){const selected=decodeURIComponent(location.hash.slice(1));document.querySelector('#filter').value=selected;for(const row of rows)row.hidden=row.id!==selected;}</script>`;
}
