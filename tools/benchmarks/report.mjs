// Turns .cache/results/*.json into Markdown tables (.cache/results/tables.md) and a small summary.json, which the dated
// report in docs/ quotes. node tools/benchmarks/report.mjs [--quick]
import {readFile, writeFile, readdir} from 'node:fs/promises';
import path from 'node:path';
import {pngTables} from './png.mjs';
import {textTables} from './wasm-texts.mjs';
import {cache, versions} from './versions.mjs';
import {correctnessTables} from './correctness.mjs';

const results = path.join(cache, 'results');
const quick = process.argv.includes('--quick') ? '-quick' : '';
const load = async f => { try { return JSON.parse(await readFile(path.join(results, f), 'utf8')); } catch { return null; } };
const support = [...(await load('dotnet-support.json') ?? []), ...(await load('js-support.json') ?? []), ...(await load('native-support.json') ?? [])];
const corpus = JSON.parse(await readFile(path.join(cache, 'corpus/support.json'), 'utf8'));
const meta = Object.fromEntries(corpus.map(c => [c.name, c]));
const order = ['mermaid13-node', 'mermaid13-chrome', 'diagramma', 'mermaid-cli', 'mermaider', 'chartforgex', 'meziantou', 'canvasnet', 'canvasnet-svg', 'merman', 'merman-wasi', 'mmdr', 'go-mermaid', 'pele', 'beautiful-mermaid'];
const engines = order.filter(e => support.some(s => s.engine === e));
const lines = [];
const table = (head, rows) => { lines.push('| ' + head.join(' | ') + ' |', '|' + head.map((_, i) => i ? ' ---: |' : ' --- |').join(''), ...rows.map(r => '| ' + r.join(' | ') + ' |'), ''); };

// "wrong type": the engine reports a diagram type that is not the source's.
const alias = {graph: 'flowchart', entityrelationship: 'er', gitgraph: 'git', quadrantchart: 'quadrant', userjourney: 'journey', mindmap: 'mindmap', c4context: 'c4', c4container: 'c4', c4component: 'c4', c4dynamic: 'c4', c4deployment: 'c4', c4: 'c4', usecasediagram: 'usecase', xy: 'xychart'};
const norm = t => { if (!t) return null; let s = t.replace(/^Mermaid|Document$/g, '').toLowerCase().replace(/[^a-z0-9]/g, '').replace(/(beta|v2)$/g, '').replace(/diagram$/, ''); return alias[s] ?? s; };
for (const s of support) {
  const reported = norm(s.reportedType), expected = s.expectedType;
  if (s.status === 'renders' && reported && expected !== 'unknown' && reported !== expected && !reported.startsWith(expected) && !expected.startsWith(reported)) s.status = 'wrong type';
}
const by = (engine, f) => support.filter(s => s.engine === engine && f(meta[s.name] ?? {}, s));
const count = (list, status) => list.filter(s => s.status === status).length;

lines.push('### Support summary', '');
table(['Engine', 'Fixtures (renders)', 'Feature probes (renders)', 'Invalid probes rejected', 'Independent docs (renders)', 'Errors', 'Wrong type', 'Unsupported'], engines.map(e => {
  const all = by(e, () => true);
  const valid = all.filter(s => meta[s.name]?.valid !== false);
  const fx = by(e, m => m.set === 'fixtures'), pr = by(e, m => m.set === 'probes' && m.valid !== false), inv = by(e, m => m.valid === false), ind = by(e, m => m.set === 'independent');
  return [e, `${count(fx, 'renders')}/${fx.length}`, `${count(pr, 'renders')}/${pr.length}`, `${inv.length - count(inv, 'renders') - count(inv, 'wrong type')}/${inv.length}`, `${count(ind, 'renders')}/${ind.length}`, count(valid, 'errors'), count(valid, 'wrong type'), count(valid, 'unsupported')];
}));

const types = [...new Set(corpus.filter(c => c.valid !== false && c.type !== 'unknown').map(c => c.type))].sort();
lines.push('### Support per diagram type (valid sources that render / valid sources of that type)', '');
const short = {'mermaid13-node': 'M13 Node', 'mermaid13-chrome': 'M13 Chrome', 'mermaid-cli': 'mmdc (M12)', 'merman-wasi': 'merman WASI', 'beautiful-mermaid': 'beautiful', 'canvasnet-svg': 'canvasnet SVG'};
table(['Type', 'n', ...engines.map(e => short[e] ?? e)], types.map(t => {
  const n = corpus.filter(c => c.type === t && c.valid !== false).length;
  return [t, n, ...engines.map(e => { const l = by(e, m => m.type === t && m.valid !== false); const k = count(l, 'renders'); return k === l.length ? `**${k}**` : k === 0 ? '–' : String(k); })];
}));

lines.push('### Feature probes', '', 'R renders, E errors, W wrong type, U unsupported. For the invalid probes, R means the engine accepted invalid source.', '');
const letter = {renders: 'R', errors: 'E', 'wrong type': 'W', unsupported: 'U'};
table(['Probe', ...engines.map(e => short[e] ?? e)], corpus.filter(c => c.set === 'probes').map(c => [c.feature + (c.valid === false ? ' (invalid)' : ''), ...engines.map(e => letter[support.find(s => s.engine === e && s.name === c.name)?.status] ?? '')]));

const correctness = await load('correctness.json');
if (correctness) lines.push('### Correctness against Mermaid 13', '', ...correctnessTables(correctness, corpus, order));

// Speed and memory.
const ci = arr => { if (!arr?.length) return ''; const n = arr.length, m = arr.reduce((a, b) => a + b, 0) / n; const sd = Math.sqrt(arr.reduce((a, b) => a + (b - m) ** 2, 0) / Math.max(1, n - 1)); const t = [0, 12.71, 4.30, 3.18, 2.78, 2.57, 2.45, 2.36, 2.31, 2.26][n - 1] ?? 2.0; return '±' + fmt(t * sd / Math.sqrt(n)); };
const fmt = x => x == null || Number.isNaN(x) ? '' : x >= 100 ? x.toFixed(0) : x >= 10 ? x.toFixed(1) : x.toFixed(2);
const kib = b => b == null ? '' : fmt(b / 1024);
const mib = b => b == null ? '' : fmt(b / 2 ** 20);

// Diagramma rows re-timed at a later head live in .cache/results-after; they replace the Diagramma rows and the
// earlier ones stay as "diagramma-before".
const afterDir = path.join(results, '../results-after');
const loadAfter = async f => { try { return JSON.parse(await readFile(path.join(afterDir, f), 'utf8')); } catch { return null; } };
async function loadBdn(root) {
  const rows = [];
  for (const dir of ['bdn/results', 'bdn-types/results']) try {
    for (const f of (await readdir(path.join(root, dir))).filter(f => f.endsWith('-report-full-compressed.json'))) {
      const j = JSON.parse(await readFile(path.join(root, dir, f), 'utf8'));
      for (const b of j.Benchmarks) rows.push({input: b.Parameters.match(/Input=([^&]+)/)?.[1], engine: b.Parameters.match(/EngineName=([^&]+)/)?.[1], meanUs: b.Statistics?.Mean / 1000, errUs: (b.Statistics?.ConfidenceInterval?.Margin ?? NaN) / 1000, alloc: b.Memory?.BytesAllocatedPerOperation, n: b.Statistics?.N});
    }
  } catch { /* none */ }
  return rows;
}
let bdn = await loadBdn(results);
const bdnAfter = await loadBdn(afterDir);
if (bdnAfter.length) bdn = [...bdn.map(b => b.engine === 'diagramma' ? {...b, engine: 'diagramma-before'} : b), ...bdnAfter];
const perfOrder = ['diagramma', 'diagramma-before', 'mermaider', 'meziantou', 'chartforgex', 'canvasnet', 'canvasnet-svg'];
if (bdn.length) {
  lines.push('### .NET warm throughput (BenchmarkDotNet, JIT, MemoryDiagnoser)', '', 'Mean ms per render ± the 99.9% confidence-interval half-width. – means the engine rejects or cannot render that input, or it was not run (the per-type set ran only for the three fastest engines).', '');
  const ins = [...new Set(bdn.map(b => b.input))];
  const es = perfOrder.filter(e => bdn.some(b => b.engine === e));
  table(['Input', ...es], ins.map(i => [i, ...es.map(e => { const b = bdn.find(x => x.input === i && x.engine === e); return b?.meanUs ? `${fmt(b.meanUs / 1000)} ±${fmt(b.errUs / 1000)}` : '–'; })]));
  lines.push('Managed allocation, KiB per render:', '');
  table(['Input', ...es], ins.map(i => [i, ...es.map(e => kib(bdn.find(x => x.input === i && x.engine === e)?.alloc) || '–')]));
}

const js = await load(`js-perf${quick}.json`);
if (js) {
  lines.push('### JavaScript per-render time and heap', '', 'Median of 5 batch means in ms (± 95% CI over batches), measured inside the runtime (inside the page for Chrome). mermaid-cli is timed end to end per call (it opens a page per render). E: error or timeout.', '');
  const ins = [...new Set(js.results.map(r => r.input))];
  const es = [...new Set(js.results.map(r => r.engine))];
  const cell = r => r?.ok ? `${fmt(r.medianUs / 1000)} ${ci(r.batchMeanUs.map(x => x / 1000))}` : 'E';
  table(['Input', ...es], ins.map(i => [i, ...es.map(e => cell(js.results.find(x => x.input === i && x.engine === e)))]));
  lines.push('V8 sampled allocation, KiB per render (4 KiB sampling interval, collected objects included, DOM and native memory excluded; not comparable with .NET managed allocation):', '');
  table(['Input', ...es], ins.map(i => [i, ...es.map(e => { const r = js.results.find(x => x.input === i && x.engine === e); return r?.ok ? kib(r.sampledAllocBytesPerOp) : 'E'; })]));
  const errors = js.results.filter(r => !r.ok);
  if (errors.length) { lines.push('Errors and timeouts:', ''); for (const r of errors) lines.push(`- ${r.engine} ${r.input}: ${String(r.error).slice(0, 160)}`); lines.push(''); }
}

const nat = await load(`native-perf${quick}.json`);
if (nat) {
  lines.push('### Rust and Go CLIs', '', 'Median wall time in ms per process (creation to exit, so process start-up is included) ± 95% CI over 7 runs, then peak working set in MiB. go-mermaid marginal: the extra ms per render when 10 inputs share one process. mmdr self: its own `--timing` total (parse, layout, render).', '');
  const ins = [...new Set(nat.results.map(r => r.input))];
  const g = (i, e) => nat.results.find(r => r.input === i && r.engine === e);
  table(['Input', 'merman ms', 'mmdr ms', 'mmdr self ms', 'go-mermaid ms', 'go-mermaid marginal', 'merman MiB', 'mmdr MiB', 'go-mermaid MiB'], ins.map(i => {
    const m = g(i, 'merman'), d = g(i, 'mmdr'), o = g(i, 'go-mermaid');
    const ms = r => r?.ok ? `${fmt(r.processMedianMs)} ${ci(r.processWallMs)}` : 'E';
    return [i, ms(m), ms(d), d?.selfTiming?.total_us != null ? fmt(d.selfTiming.total_us / 1000) : '', ms(o), o?.marginalMs != null ? fmt(o.marginalMs) : '', m?.ok ? mib(m.peakWorkingSet) : '', d?.ok ? mib(d.peakWorkingSet) : '', o?.ok ? mib(o.peakWorkingSet) : ''];
  }));
}

let probe = (await load(`probe-perf${quick}.json`))?.results;
const probeAfter = (await loadAfter('probe-perf.json'))?.results;
if (probe && probeAfter) probe = [...probe.map(r => r.engine === 'diagramma' ? {...r, engine: 'diagramma-before'} : r), ...probeAfter];
if (probe) {
  for (const mode of ['jit', 'aot']) {
    const rows = probe.filter(r => r.mode === mode);
    const ins = [...new Set(rows.map(r => r.input))];
    const es = perfOrder.filter(e => rows.some(r => r.engine === e));
    const g = (i, e) => rows.find(r => r.input === i && r.engine === e);
    lines.push(`### .NET cold start, ${mode === 'jit' ? 'JIT' : 'Native AOT'}`, '', 'Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.', '');
    table(['Input', ...es], ins.map(i => [i, ...es.map(e => { const r = g(i, e); return r?.ok ? `${fmt(r.processMedianMs)} ${ci(r.processWallMs)} / ${fmt(r.warmMedianUs / 1000)} / ${mib(r.peakWorkingSetCold)}` : 'E'; })]));
  }
}

// Build modes: payload, start-up, per-render time and memory, per engine and mode.
const wasm = await load(`wasm${quick}.json`);
const wasmAfter = await loadAfter('wasm.json');
if (wasm) {
  const payloads = [...wasm.payloads.filter(p => !(wasmAfter && /diagramma/.test(p.build))), ...(wasmAfter?.payloads ?? [])];
  const browser = [...wasm.browser.filter(b => !(wasmAfter && /diagramma/.test(b.build))), ...(wasmAfter?.browser ?? [])];
  const before = wasmAfter ? {payloads: wasm.payloads.filter(p => /diagramma/.test(p.build)), browser: wasm.browser.filter(b => /diagramma/.test(b.build))} : null;
  const pay = (list, name) => list.find(p => p.build === name);
  const brow = (list, name) => list.find(b => b.build === name);
  const render = (b, input) => { const r = b?.renders.find(x => x.input === input); return r?.ok ? fmt(r.medianMs) : b ? 'E' : ''; };
  const probeRow = (e, mode, input) => (probe ?? []).find(r => r.engine === e && r.mode === mode && r.input === input);
  lines.push('### Build modes: payload, start-up, render time, memory', '', 'Payload: brotli (q11) / gzip (-9) KiB of what ships: the published directory for JIT (framework-dependent, so the shared runtime is not counted) and Native AOT; the files the page fetched for the browser builds. Start-up: JIT/AOT, ms from process creation to the first SVG of Flow10; browser, ms from navigation to ready with a cold cache (median of 5). Render: warm ms per render, Flow10 / Flow200. Memory: JIT/AOT, peak working set MiB of the Flow10 cold process; browser, JS heap MiB after the renders (WebAssembly linear memory is not in it).', '');
  const rows = [];
  for (const e of ['diagramma', 'mermaider', 'meziantou', 'chartforgex', 'canvasnet']) {
    for (const [mode, label] of [['jit', 'JIT'], ['aot', 'Native AOT']]) {
      const p = pay(payloads, `${mode}-${e}`), f10 = probeRow(e, mode, 'bench-flow-10'), f200 = probeRow(e, mode, 'bench-flow-200');
      rows.push([e, label, p ? `${kib(p.brotli)} / ${kib(p.gzip)}` : '', f10?.ok ? fmt(f10.processMedianMs) : 'E', `${f10?.ok ? fmt(f10.warmMedianUs / 1000) : 'E'} / ${f200?.ok ? fmt(f200.warmMedianUs / 1000) : 'E'}`, f10?.ok ? mib(f10.peakWorkingSetCold) : '']);
    }
    for (const [prefix, label] of [[`wasm-interp-${e}`, 'browser-wasm, interpreted'], [`NetWasm ${versions.netwasm} ${e}`, 'NetWasm ' + versions.netwasm]]) {
      const p = pay(payloads, prefix), b = brow(browser, prefix);
      const heap = b?.renders.filter(r => r.ok).map(r => r.jsHeapUsed ?? r.usedJsHeap).filter(Boolean);
      rows.push([e, label, p ? `${kib(p.brotli)} / ${kib(p.gzip)}` : '', b?.startupMedianMs != null ? fmt(b.startupMedianMs) : 'E', `${render(b, 'bench-flow-10')} / ${render(b, 'bench-flow-200')}`, heap?.length ? mib(Math.max(...heap)) : '']);
    }
    rows.push([e, 'browser-wasm, AOT', '', 'skipped: wasm-tools workload not installed (needs elevation)', '', '']);
  }
  const m13 = brow(browser, 'mermaid13 (mermaid.min.js)'), mp = pay(payloads, 'mermaid 13.0.0 mermaid.min.js');
  rows.push(['Mermaid 13.0.0', 'mermaid.min.js in Chrome', mp ? `${kib(mp.brotli)} / ${kib(mp.gzip)}` : '', m13 ? fmt(m13.startupMedianMs) : '', `${render(m13, 'bench-flow-10')} / ${render(m13, 'bench-flow-200')}`, '']);
  const mw = payloads.find(p => /merman/.test(p.build));
  if (mw) rows.push(['merman ' + versions.merman, 'WASI module (Node host; no browser build)', `${kib(mw.brotli)} / ${kib(mw.gzip)}`, '', 'see the JS table (merman-wasi)', '']);
  table(['Engine', 'Mode', 'Payload KiB br / gz', 'Start-up ms', 'Render ms Flow10 / Flow200', 'Memory MiB'], rows);
  if (before) {
    lines.push('Diagramma before the 5964be41 merge (hot-paths-3), same harness:', '');
    table(['Build', 'Payload KiB br / gz', 'Start-up ms', 'Render ms Flow10 / Flow200'], before.browser.map(b => { const p = pay(before.payloads, b.build); return [b.build, p ? `${kib(p.brotli)} / ${kib(p.gzip)}` : '', fmt(b.startupMedianMs), `${render(b, 'bench-flow-10')} / ${render(b, 'bench-flow-200')}`]; }));
  }
  lines.push('Browser-build renders per input (warm ms per render, inside the page):', '');
  const ins = [...new Set(browser.flatMap(b => b.renders.map(r => r.input)))];
  table(['Build', ...ins], browser.map(b => [b.build, ...ins.map(i => render(b, i))]));
}

// What a new text costs in the browser (wasm-texts.mjs), Mermaid 13 and Diagramma in one page.
const texts = await load(`wasm-texts${quick}.json`);
if (texts) lines.push(...textTables(texts));

// The PNG axis (png.mjs): present when its results are.
lines.push(...await pngTables(quick));

await writeFile(path.join(results, 'tables.md'), lines.join('\n'));
await writeFile(path.join(results, 'summary.json'), JSON.stringify({support: engines.map(e => ({engine: e, renders: count(by(e, m => m.valid !== false), 'renders'), of: by(e, m => m.valid !== false).length})), bdn}, null, 1));
console.log('wrote', path.join(results, 'tables.md'));
