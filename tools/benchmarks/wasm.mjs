// Build-mode comparison in the browser, plus payload sizes for every build.
//   node tools/benchmarks/wasm.mjs [--quick] [--inputs=a,b]
// Two parts. The first draws ONE text again and again, which Mermaid 13 answers partly from the analysis it kept: its figure there is not
// the price of a new text. The second (wasm-texts.mjs, alone with --texts-only) draws the same text, a text with one label changed per call,
// and new texts, all engines in one page, turn about: that is the like-for-like race.
// For each published browser-wasm build under .cache/publish/wasm-{interp,aot}-<engine>/wwwroot: serve it locally,
// open it in the same headless Chrome as Mermaid, and record start-up (navigation to the runtime being ready, cold
// cache, and the runtime's own create/getAssemblyExports time), per-render time measured inside the page, and memory
// (JS heap and WebAssembly memory). Mermaid 13's browser bundle runs through the same steps for the like-for-like row.
// Payload = the sum of brotli (quality 11) and gzip (level 9) sizes of the files the build ships, computed here so
// every row uses the same compressor; the JIT/AOT rows compress the published directory the same way.
import {createServer} from 'node:http';
import {mkdir, readFile, readdir, stat, writeFile} from 'node:fs/promises';
import {brotliCompressSync, gzipSync, constants} from 'node:zlib';
import path from 'node:path';
import {getBrowser, closeBrowser, cache} from './js/engines.mjs';
import {versions} from './versions.mjs';
import {measureTexts} from './wasm-texts.mjs';

const quick = process.argv.includes('--quick');
const inputsFilter = process.argv.find(a => a.startsWith('--inputs='))?.slice(9).split(',');
const corpus = path.join(cache, 'corpus');
const publish = path.join(cache, 'publish');
const median = a => [...a].sort((x, y) => x - y)[Math.floor(a.length / 2)];

async function files(dir) {
  const out = [];
  for (const e of await readdir(dir, {withFileTypes: true})) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) out.push(...await files(p));
    else if (!/\.(br|gz|pdb|xml)$/.test(e.name) && !/staticwebassets|\.runtimeconfig\.json$|\.deps\.json$/.test(e.name)) out.push(p);
  }
  return out;
}
export async function payload(dir) {
  let raw = 0, br = 0, gz = 0;
  for (const f of await files(dir)) {
    const data = await readFile(f);
    raw += data.length;
    br += brotliCompressSync(data, {params: {[constants.BROTLI_PARAM_QUALITY]: 11, [constants.BROTLI_PARAM_SIZE_HINT]: data.length}}).length;
    gz += gzipSync(data, {level: 9}).length;
  }
  return {raw, brotli: br, gzip: gz};
}

const types = {'.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8', '.wasm': 'application/wasm', '.html': 'text/html; charset=utf-8', '.json': 'application/json', '.dat': 'application/octet-stream', '.dll': 'application/octet-stream', '.webcil': 'application/octet-stream'};
function serve(root, extra = {}) {
  const server = createServer(async (req, res) => {
    const url = decodeURIComponent(new URL(req.url, 'http://x').pathname);
    if (extra[url]) { res.writeHead(200, {'content-type': types[path.extname(url)] ?? 'text/html; charset=utf-8', 'cache-control': 'no-store'}); return res.end(extra[url]); }
    const file = path.join(root, url === '/' ? 'index.html' : url);
    if (!file.startsWith(root)) { res.writeHead(403); return res.end(); }
    try { const data = await readFile(file); res.writeHead(200, {'content-type': types[path.extname(file)] ?? 'application/octet-stream', 'cache-control': 'no-store'}); res.end(data); }
    catch { res.writeHead(404); res.end(); }
  });
  return new Promise(resolve => server.listen(0, '127.0.0.1', () => resolve({server, url: `http://127.0.0.1:${server.address().port}/`})));
}

async function measure(label, root, extra, inputs) {
  const {server, url} = await serve(root, extra);
  const browser = await getBrowser();
  const row = {build: label, startups: [], renders: []};
  try {
    for (let i = 0; i < (quick ? 2 : 5); i++) {
      const context = await browser.createBrowserContext();
      const page = await context.newPage();
      await page.setCacheEnabled(false);
      const errors = [];
      page.on('pageerror', e => errors.push(String(e).slice(0, 200)));
      page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
      const t0 = Date.now();
      await page.goto(url);
      try { await page.waitForFunction(() => window.__startup, {timeout: 120000}); } catch (e) { throw new Error(label + ' did not start: ' + errors.join(' / ')); }
      const startup = await page.evaluate(() => window.__startup ?? {error: String(window.__startupError)});
      startup.wallMs = Date.now() - t0;
      row.startups.push(startup);
      if (i === 0) row.fetched = await page.evaluate(() => performance.getEntriesByType('resource').map(e => new URL(e.name).pathname));
      if (i === 0) {
        for (const input of inputs) {
          const source = await readFile(path.join(corpus, 'perf', input.name + '.mmd'), 'utf8');
          const r = await Promise.race([new Promise(res => setTimeout(() => res({ok: false, error: "timeout after 180 s"}), 180000)), page.evaluate(async (s, q) => {
            try {
              if (window.__internal) return await window.__internal(s, q);
              const t = performance.now(); const out = await window.__render(s); const first = performance.now() - t;
              const n = Math.max(3, Math.min(30, Math.round(2000 / Math.max(first, 1))));
              const batches = [];
              for (let b = 0; b < (q ? 2 : 5); b++) { const tb = performance.now(); for (let k = 0; k < n; k++) await window.__render(s); batches.push((performance.now() - tb) / n); }
              return {ok: true, firstMs: first, n, batchMeanMs: batches, outLength: out.length, usedJsHeap: performance.memory?.usedJSHeapSize};
            } catch (e) { return {ok: false, error: String(e).slice(0, 300)}; }
          }, source, quick).catch(e => ({ok: false, error: String(e).slice(0, 300)}))]);
          console.log(label, input.name, r.ok ? (r.batchMeanMs.reduce((a, b) => a + b) / r.batchMeanMs.length).toFixed(2) + " ms" : r.error);
          if (r.ok) r.jsHeapUsed = (await page.metrics()).JSHeapUsedSize;
          r.input = input.name;
          row.renders.push(r);
          if (!r.ok && /timeout/.test(r.error)) break;
        }
      }
      await context.close();
    }
  } finally { server.close(); }
  return row;
}

// The second part. Modules: the published benchmark module and editor, or --modules=label=file,...; a label that starts with "editor" has
// the editor's render(source, options) with its JSON, any other the benchmark module's render(source).
async function texts(chosen) {
  const given = process.argv.find(a => a.startsWith('--modules='))?.slice(10).split(',').map(m => ({label: m.slice(0, m.indexOf('=')), file: m.slice(m.indexOf('=') + 1)}));
  const engines = [{label: 'mermaid13', file: path.join(import.meta.dirname, 'js/node_modules/mermaid/dist/mermaid.min.js')}, ...given ?? [
    {label: 'diagramma', file: path.join(publish, 'netwasm-diagramma/browser/netwasm-diagramma.mjs')},
    {label: 'editor', file: path.join(publish, 'editor/browser/Editor.mjs')},
  ]];
  for (const e of engines) await stat(e.file);
  const sources = await Promise.all(chosen.map(async i => ({...i, source: await readFile(path.join(corpus, 'perf', i.name + '.mmd'), 'utf8')})));
  const measured = {date: new Date().toISOString(), ...await measureTexts(await getBrowser(), engines, sources, quick)};
  await mkdir(path.join(cache, 'results'), {recursive: true});
  await writeFile(path.join(cache, 'results', `wasm-texts${quick ? '-quick' : ''}.json`), JSON.stringify(measured, null, 2));
}

let inputs = JSON.parse(await readFile(path.join(corpus, 'perf.json'), 'utf8'));
await texts(inputs.filter(i => inputsFilter ? inputsFilter.includes(i.name) : i.size === 'bench' || /^(flowchart|sequence|class)-large$/.test(i.name)));
if (process.argv.includes('--texts-only')) { await closeBrowser(); process.exit(); }
inputs = inputs.filter(i => inputsFilter ? inputsFilter.includes(i.name) : i.size === 'bench');
const out = {date: new Date().toISOString(), payloads: [], browser: []};

// Mermaid 13 browser bundle, same page shape (window.__render / window.__startup).
const mermaidDir = path.join(import.meta.dirname, 'js/node_modules/mermaid/dist');
const mermaidPage = `<!doctype html><html><body><script>const t0=performance.now();</script><script src="/mermaid.min.js"></script><script>
mermaid.initialize({startOnLoad:false,securityLevel:'strict'});let n=0;
window.__render=async s=>{const d=document.createElement('div');d.style.width='800px';document.body.append(d);try{return(await mermaid.render('d'+(n++),s,d)).svg}finally{d.remove()}};
window.__startup={runtimeMs:performance.now()-t0,navigationToReadyMs:performance.now(),engine:'mermaid13'};</script></body></html>`;
const m = await readFile(path.join(mermaidDir, 'mermaid.min.js'));
out.payloads.push({build: 'mermaid 13.0.0 mermaid.min.js', fetched: true, raw: m.length, brotli: brotliCompressSync(m, {params: {[constants.BROTLI_PARAM_QUALITY]: 11}}).length, gzip: gzipSync(m, {level: 9}).length});
if (!process.argv.includes('--no-mermaid')) out.browser.push(await measure('mermaid13 (mermaid.min.js)', mermaidDir, {'/': mermaidPage, '/index.html': mermaidPage}, inputs));
console.log('mermaid13 done');

const merman = path.join(cache, 'merman-wasi/merman-sdk-wasi-standard-wasm32-wasip1/lib');
out.payloads.push({build: `merman ${versions.merman} merman_wasi.wasm (WASI, Node host)`, ...await payload(merman)});

// NetWasm (a third-party toolchain): a JavaScript module whose measure() renders n times and times each render inside the
// module, so per-render time leaves out handing the SVG to JavaScript. What a page pays, hand-over included, is in the
// second part (wasm-texts.mjs).
const netwasmPage = name => '<!doctype html><html><body><script type="module">\n'
  + 'const t0 = performance.now();\n'
  + "const module = await (await import('./" + name + ".mjs')).open();\n"
  + '  window.__internal = async (source, quick) => {\n'
  + '  const t = performance.now(), j = JSON.parse(module.measure(source, quick ? 10 : 30));\n'
  + '  return {ok: true, firstMs: j.firstMs, n: j.n, batchMeanMs: [j.warmMedianMs], runWallMs: performance.now() - t, outLength: j.outputLength, usedJsHeap: performance.memory?.usedJSHeapSize};\n'
  + '};\n'
  + "module.render('flowchart TD\\nA --> B');\n"
  + "window.__startup = {runtimeMs: performance.now() - t0, navigationToReadyMs: performance.now(), engine: '" + name + "'};\n"
  + '</script></body></html>';

async function fetchedPayload(root, fetched) {
  let raw = 0, br = 0, gz = 0;
  for (const p of new Set(fetched ?? [])) {
    try {
      const data = await readFile(path.join(root, decodeURIComponent(p)));
      raw += data.length;
      br += brotliCompressSync(data, {params: {[constants.BROTLI_PARAM_QUALITY]: 11}}).length;
      gz += gzipSync(data, {level: 9}).length;
    } catch { /* the generated page itself */ }
  }
  return {raw, brotli: br, gzip: gz};
}

const buildsFilter = process.argv.find(a => a.startsWith('--builds='))?.slice(9).split(',');
for (const dir of (await readdir(publish)).sort().filter(d => !buildsFilter || buildsFilter.some(b => d.includes(b)))) {
  const full = path.join(publish, dir);
  let row;
  if (dir.startsWith('wasm-')) {
    const www = path.join(full, 'wwwroot');
    try { await stat(www); } catch { continue; }
    row = await measure(dir, www, {}, inputs);
    out.payloads.push({build: dir, fetched: true, ...await fetchedPayload(www, row.fetched)});
  } else if (dir.startsWith('netwasm-')) {
    const www = path.join(full, 'browser');
    const page = netwasmPage(dir);
    const label = `NetWasm ${versions.netwasm} ` + dir.slice(8);
    try { row = await measure(label, www, {'/': page, '/index.html': page}, inputs); }
    catch (error) { row = {build: label, startups: [], renders: [], error: String(error).slice(0, 300)}; }
    out.payloads.push({build: label, fetched: true, ...await fetchedPayload(www, row.fetched)});
  } else { out.payloads.push({build: dir, ...await payload(full)}); continue; }
  out.browser.push(row);
  console.log(dir, 'done');
}
await closeBrowser();
for (const b of out.browser) {
  const ok = b.startups.filter(s => !s.error);
  b.startupMedianMs = ok.length ? median(ok.map(s => s.wallMs)) : null;
  b.runtimeMedianMs = ok.length ? median(ok.map(s => s.runtimeMs)) : null;
  for (const r of b.renders) if (r.ok) r.medianMs = median(r.batchMeanMs);
}
await writeFile(path.join(cache, 'results', `wasm${quick ? '-quick' : ''}.json`), JSON.stringify(out, null, 2));
console.table(out.payloads.map(p => ({build: p.build, MiB: +(p.raw / 2 ** 20).toFixed(2), brotliKiB: Math.round(p.brotli / 1024), gzipKiB: Math.round(p.gzip / 1024)})));
console.table(out.browser.map(b => ({build: b.build, startupMs: b.startupMedianMs, runtimeMs: b.runtimeMedianMs?.toFixed(0), ...Object.fromEntries(b.renders.map(r => [r.input, r.ok ? r.medianMs.toFixed(2) : 'err']))})));
