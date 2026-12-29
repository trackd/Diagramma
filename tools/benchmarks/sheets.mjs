// Contact sheets for the eye: for each diagram type the source of median length that Mermaid 13 draws, every chosen
// engine's drawing of it beside Mermaid's, with correctness.mjs's numbers above each.
//   node tools/benchmarks/sheets.mjs [--engines=a,b] [--types=a,b] [--names=a,b]     writes results/sheets/<type>.png
import {readFile, writeFile, mkdir} from 'node:fs/promises';
import path from 'node:path';
import {getBrowser, closeBrowser, cache} from './js/engines.mjs';

const results = path.join(cache, 'results'), option = name => process.argv.find(a => a.startsWith(`--${name}=`))?.slice(name.length + 3).split(',');
const engines = option('engines') ?? ['mermaid13-chrome', 'diagramma', 'mermaider', 'chartforgex', 'meziantou', 'canvasnet-svg'];
const rows = JSON.parse(await readFile(path.join(results, 'correctness.json'), 'utf8')), corpus = JSON.parse(await readFile(path.join(cache, 'corpus/support.json'), 'utf8'));
await mkdir(path.join(results, 'sheets'), {recursive: true});
const drawn = corpus.filter(c => rows.some(r => r.name === c.name && r.engine === 'mermaid13-chrome'));
export const medians = Object.fromEntries(Object.entries(Object.groupBy(drawn, c => c.type)).sort().map(([type, list]) => [type, list.sort((a, b) => a.length - b.length || a.name.localeCompare(b.name))[Math.floor((list.length - 1) / 2)].name]));
const names = option('names') ?? Object.entries(medians).filter(([type]) => !option('types') || option('types').includes(type)).map(([, name]) => name);
const page = await (await getBrowser()).newPage();
await page.setViewport({width: 1500, height: 100});
await page.setOfflineMode(true);
for (const name of names) {
  const cells = [];
  for (const engine of engines) {
    const r = rows.find(x => x.name === name && x.engine === engine);
    const svg = r?.drawn ? await readFile(path.join(results, 'drawings', engine, name + '.svg')) : null;
    const c = r?.counts?.actual, note = svg ? `whole ${r.whole}/${r.labels} words ${r.found}/${r.words} +${r.added.length} raw ${r.raw.length} out ${r.outside.length} over ${r.overlap}${c ? ` n${c.nodes ?? '-'}/${r.counts.expected.nodes} e${c.links ?? '-'}/${r.counts.expected.links}` : ''}` : 'not drawn';
    cells.push(`<div class="c"><b>${engine}</b> ${note}${svg ? `<br><img src="data:image/svg+xml;base64,${svg.toString('base64')}">` : ''}</div>`);
  }
  await page.setContent(`<!doctype html><style>body{margin:0;font:13px Arial;background:#ccc}h3{margin:4px}.g{display:grid;grid-template-columns:repeat(3,1fr);gap:4px}.c{background:white;padding:4px}img{max-width:485px;max-height:400px}</style><h3>${name}</h3><div class="g">${cells.join('')}</div>`, {waitUntil: 'load'});
  await page.screenshot({path: path.join(results, 'sheets', name + '.png'), fullPage: true});
}
console.log(Object.entries(medians).map(([type, name]) => `${type}: ${name}`).join('\n'));
await page.close(); await closeBrowser();
