// Orchestrates the non-BenchmarkDotNet parts. Results go to tools/benchmarks/.cache/results (outside git).
//   node tools/benchmarks/run.mjs support            JS + native engines over corpus/support (accept/render); every SVG is
//                                                    kept in results/drawings/<engine> for correctness.mjs
//   node tools/benchmarks/run.mjs perf [--quick]     JS per-render time and sampled heap; native CLI wall time and
//                                                    peak working set; .NET probe cold start (JIT and Native AOT)
// Run corpus.mjs first, and build the .NET projects (README.md).
import {readFile, writeFile, mkdir, rm} from 'node:fs/promises';
import {execFileSync, spawnSync} from 'node:child_process';
import {Session} from 'node:inspector/promises';
import path from 'node:path';
import os from 'node:os';
import {engines, closeBrowser, cache} from './js/engines.mjs';
import {versions} from './versions.mjs';

const repo = path.resolve(import.meta.dirname, '../..');
const corpus = path.join(cache, 'corpus');
const results = path.join(cache, 'results');
await mkdir(results, {recursive: true});
const quick = process.argv.includes('--quick');
const only = process.argv.find(a => a.startsWith('--engines='))?.slice(10).split(',');
const inputsFilter = process.argv.find(a => a.startsWith('--inputs='))?.slice(9).split(',');
const bin = path.join(cache, 'bin');
const compareDll = path.join(repo, 'tools/benchmarks/dotnet/Compare/bin/Release/net10.0/Diagramma.Bench.Compare.dll');

// Native CLIs: argv for one source file, and for K renders in one process (marginal cost without process start).
export const native = {
  merman: {version: versions.merman, exe: path.join(bin, 'merman/merman-cli.exe'), one: f => ['render', f, '-o', '-']},
  mmdr: {version: versions.mmdr, exe: path.join(bin, 'mmdr/mmdr.exe'), one: f => ['-i', f]},
  'go-mermaid': {version: versions['go-mermaid'], exe: path.join(bin, 'go-mermaid/mermaid.exe'), one: f => [f], many: (f, k) => Array(k).fill(f)},
};

const keepDrawing = async (engine, name, svg) => { const folder = path.join(results, 'drawings', engine); await mkdir(folder, {recursive: true}); await writeFile(path.join(folder, name + '.svg'), svg); };
const svgRoot = s => /^\s*(?:<\?xml[^>]*>\s*)?(?:<!--[\s\S]*?-->\s*)*(?:<!DOCTYPE[^>]*>\s*)?<svg[\s>]/i.test(s);
const unsupportedRe = /unsupported|not supported|unknown diagram|unrecognized diagram|no diagram type|not implemented|UnknownDiagramError|No diagram type detected|is not a supported/i;
const withTimeout = (p, ms) => Promise.race([p, new Promise((_, reject) => setTimeout(() => reject(new Error('timeout after ' + ms / 1000 + ' s')), ms))]);
const median = a => [...a].sort((x, y) => x - y)[Math.floor(a.length / 2)];

async function support() {
  const entries = JSON.parse(await readFile(path.join(corpus, 'support.json'), 'utf8'));
  const out = [];
  const jsNames = (only ?? Object.keys(engines)).filter(n => engines[n]);
  for (const name of jsNames) {
    const engine = engines[name]();
    await engine.setup();
    let ok = 0;
    for (const entry of entries) {
      const source = await readFile(path.join(corpus, 'support', entry.name + '.mmd'), 'utf8');
      const r = {name: entry.name, engine: name, expectedType: entry.type};
      const t = performance.now();
      try {
        const svg = await withTimeout(engine.render(source), 60000);
        if (typeof svg !== 'string' || !svgRoot(svg)) throw new Error('output is not an SVG document');
        // Mermaid's render() resolves with an error SVG instead of throwing for some failures.
        if (/aria-roledescription="error"|class="error-icon"|Syntax error in text/.test(svg)) throw new Error('error diagram rendered');
        r.status = 'renders'; r.svgLength = svg.length; ok++;
        await keepDrawing(name, entry.name, svg);
      } catch (error) {
        const message = String(error?.message ?? error);
        r.status = unsupportedRe.test(message) ? 'unsupported' : 'errors';
        r.error = message.slice(0, 400);
        if (/timeout/.test(message)) { await engine.close?.(); await engine.setup(); }
      }
      r.ms = performance.now() - t;
      out.push(r);
    }
    await engine.close();
    console.log(`${name} ${engine.version}: ${ok}/${entries.length} render`);
  }
  await closeBrowser();
  await writeFile(path.join(results, 'js-support.json'), JSON.stringify(out, null, 2));
  const nat = [];
  for (const [name, cli] of Object.entries(native)) {
    if (only && !only.includes(name)) continue;
    let ok = 0;
    for (const entry of entries) {
      const file = path.join(corpus, 'support', entry.name + '.mmd');
      const run = spawnSync(cli.exe, cli.one(file), {encoding: 'utf8', timeout: 60000, maxBuffer: 1 << 28});
      const r = {name: entry.name, engine: name, expectedType: entry.type};
      if (run.status === 0 && svgRoot(run.stdout ?? '')) { r.status = 'renders'; r.svgLength = run.stdout.length; ok++; await keepDrawing(name, entry.name, run.stdout); }
      else {
        const message = (run.error ? String(run.error) : '') + (run.stderr ?? '') + (run.status === 0 ? ' (exit 0, no SVG on stdout)' : '');
        r.status = unsupportedRe.test(message) ? 'unsupported' : 'errors';
        r.error = message.trim().slice(0, 400);
      }
      nat.push(r);
    }
    console.log(`${name} ${cli.version}: ${ok}/${entries.length} render`);
  }
  await writeFile(path.join(results, 'native-support.json'), JSON.stringify(nat, null, 2));
}

// Per-render time inside the runtime (no IPC for Chrome: the loop runs in the page) and V8 sampled allocation.
async function jsPerf(inputs) {
  const out = [];
  for (const name of (only ?? ['mermaid13-node', 'mermaid13-chrome', 'mermaid-cli', 'pele', 'beautiful-mermaid', 'merman-wasi']).filter(n => engines[n])) {
    const partial = path.join(results, `js-perf-${name}.json`);
    await rm(partial, {force: true});
    const args = ['--no-warnings', import.meta.filename, 'js-engine', '--engines=' + name, '--inputs=' + inputs.map(i => i.name).join(','), ...(quick ? ['--quick'] : [])];
    const child = spawnSync(process.execPath, args, {stdio: ['ignore', 'inherit', 'pipe'], encoding: 'utf8', maxBuffer: 1 << 26});
    let rows = [];
    try { rows = JSON.parse(await readFile(partial, 'utf8')); } catch { /* crashed before the first write */ }
    const error = /heap out of memory/.test(child.stderr ?? '') ? 'Node ran out of heap (V8 heap limit)' : `exit ${child.status}: ${(child.stderr ?? '').trim().split('\n').at(-1)?.slice(0, 200)}`;
    for (const input of inputs) if (!rows.some(r => r.input === input.name)) rows.push({input: input.name, type: input.type, size: input.size, engine: name, ok: false, error: child.status === 0 ? 'not run' : error});
    out.push(...rows);
  }
  return out;
}

async function jsEnginePerf(inputs) {
  const out = [];
  const session = new Session();
  session.connect();
  const sampling = {samplingInterval: 4096, includeObjectsCollectedByMajorGC: true, includeObjectsCollectedByMinorGC: true};
  const total = profile => (profile.samples ?? []).reduce((sum, s) => sum + s.size, 0);
  for (const name of (only ?? ['mermaid13-node', 'mermaid13-chrome', 'mermaid-cli', 'pele', 'beautiful-mermaid', 'merman-wasi']).filter(n => engines[n])) {
    const engine = engines[name]();
    await engine.setup();
    const page = engine.page?.();
    const cdp = page ? await page.createCDPSession() : null;
    const profiler = cdp ? (m, p) => cdp.send(m, p) : (m, p) => session.post(m, p);
    if (page) await page.evaluate(() => {
      window.__bench = async (source, n) => { const times = []; for (let i = 0; i < n; i++) { const t = performance.now(); await window.__render(source); times.push((performance.now() - t) * 1000); } return times; };
    });
    for (const input of inputs) {
      const source = await readFile(path.join(corpus, 'perf', input.name + '.mmd'), 'utf8');
      const r = {input: input.name, type: input.type, size: input.size, engine: name, version: engine.version};
      try {
        const t0 = performance.now();
        await withTimeout(engine.render(source), 120000);
        const first = performance.now() - t0;
        // Adaptive count: about two seconds of renders per batch, 3 to 30 renders, 5 batches (2 in --quick).
        const n = Math.max(3, Math.min(30, Math.round(2000 / Math.max(first, 1))));
        const batches = quick ? 2 : 5;
        const perBatch = [];
        for (let b = 0; b < batches; b++) {
          let times;
          if (page) times = await withTimeout(page.evaluate((s, k) => window.__bench(s, k), source, n), 600000);
          else { times = []; for (let i = 0; i < n; i++) { const t = performance.now(); await engine.render(source); times.push((performance.now() - t) * 1000); } }
          perBatch.push(times.reduce((a, b2) => a + b2, 0) / times.length);
        }
        await profiler('HeapProfiler.startSampling', sampling);
        const k = Math.min(n, 5);
        for (let i = 0; i < k; i++) await engine.render(source);
        const {profile} = await profiler('HeapProfiler.stopSampling');
        Object.assign(r, {ok: true, firstMs: first, rendersPerBatch: n, batchMeanUs: perBatch, medianUs: median(perBatch), minUs: Math.min(...perBatch), sampledAllocBytesPerOp: total(profile) / k});
        if (page) r.usedJsHeap = await page.evaluate(() => performance.memory?.usedJSHeapSize ?? null);
        else r.usedJsHeap = process.memoryUsage().heapUsed;
      } catch (error) { Object.assign(r, {ok: false, error: String(error?.message ?? error).slice(0, 300)}); }
      out.push(r);
      await writeFile(path.join(results, `js-perf-${name}.json`), JSON.stringify(out, null, 2));
      console.log(name, input.name, r.ok ? (r.medianUs / 1000).toFixed(2) + ' ms' : r.error);
    }
    await engine.close();
  }
  session.disconnect();
  await closeBrowser();
  return out;
}

function exec(args, runs, timeout = 300) {
  const raw = execFileSync('dotnet', [compareDll, 'exec', '--runs', String(runs), '--discard', '1', '--timeout', String(timeout), '--', ...args], {encoding: 'utf8', maxBuffer: 1 << 26});
  return JSON.parse(raw.trim().split('\n').at(-1));
}

// Native CLIs: wall time and peak working set per process (process start included), plus the marginal per-render cost
// where the CLI can render several sources in one process (go-mermaid: K inputs; merman: batch Markdown with K charts).
async function nativePerf(inputs) {
  const out = [];
  const tmp = path.join(cache, 'tmp');
  await mkdir(tmp, {recursive: true});
  for (const [name, cli] of Object.entries(native)) {
    if (only && !only.includes(name)) continue;
    for (const input of inputs) {
      const file = path.join(corpus, 'perf', input.name + '.mmd');
      const r = {input: input.name, type: input.type, size: input.size, engine: name, version: cli.version};
      // A program that hangs or fails is a row with its error; it must not end the run and lose every row after it.
      let one;
      try { one = exec([cli.exe, ...cli.one(file)], quick ? 2 : 7, 120); }
      catch (error) { try { one = JSON.parse(error.stdout.trim().split('\n').at(-1)); } catch { one = {ok: false, error: String(error?.message ?? error).slice(0, 300)}; } }
      Object.assign(r, {ok: one.ok && one.stdoutLength > 0 && one.stdoutTail.includes('</svg>'), processWallMs: one.wallMs, processMedianMs: median(one.wallMs ?? [0]), peakWorkingSet: one.peakWorkingSet ? Math.max(...one.peakWorkingSet) : null, error: one.ok ? undefined : (one.error ?? one.stderr)});
      if (one.ok && name === 'mmdr') {
        const timed = spawnSync(cli.exe, ['-i', file, '--timing', '-o', path.join(tmp, 'mmdr.svg')], {encoding: 'utf8'});
        try { r.selfTiming = JSON.parse(timed.stderr.trim().split('\n').at(-1)); } catch { /* not JSON */ }
      }
      if (one.ok && name === 'go-mermaid') {
        const k = 10;
        let args;
        if (name === 'go-mermaid') args = [cli.exe, ...cli.many(file, k)];
        else {
          const md = path.join(tmp, input.name + '.md');
          const src = await readFile(file, 'utf8');
          await writeFile(md, Array(k).fill('```mermaid\n' + src.trimEnd() + '\n```\n').join('\n'));
          await rm(path.join(tmp, 'merman-out'), {recursive: true, force: true});
          args = [cli.exe, 'batch', md, '-o', path.join(tmp, 'merman-out'), '-j', '1'];
        }
        const many = exec(args, quick ? 2 : 5, 600);
        if (many.ok) r.marginalMs = (median(many.wallMs) - r.processMedianMs) / (k - 1);
      }
      out.push(r);
      console.log(name, input.name, r.ok ? r.processMedianMs.toFixed(1) + ' ms/process' + (r.marginalMs != null ? ', ' + r.marginalMs.toFixed(2) + ' ms marginal' : '') : r.error);
    }
  }
  return out;
}

// .NET cold start: a fresh probe process per run (JIT build and Native AOT build), first render plus 20 warm renders.
async function probePerf(inputs) {
  const out = [];
  for (const mode of ['jit', 'aot']) for (const engine of ['diagramma', 'mermaider', 'chartforgex', 'meziantou', 'canvasnet']) {
    if (only && !only.includes(engine)) continue;
    const exe = path.join(cache, 'publish', `${mode}-${engine}`, `probe-${engine}.exe`);
    for (const input of inputs) {
      const file = path.join(corpus, 'perf', input.name + '.mmd');
      const r = {input: input.name, type: input.type, size: input.size, engine, mode};
      try {
        const cold = exec([exe, file, '--warm', '0'], quick ? 2 : 7, 300);
        const warm = exec([exe, file, '--warm', quick ? '5' : '20'], 1, 600);
        const probe = JSON.parse(warm.stdoutTail.trim().split('\n').at(-1));
        const first = JSON.parse(cold.stdoutTail.trim().split('\n').at(-1));
        Object.assign(r, {ok: probe.ok, error: probe.error ?? undefined, processWallMs: cold.wallMs, processMedianMs: median(cold.wallMs), firstRenderMs: first.firstMs,
          peakWorkingSetCold: Math.max(...cold.peakWorkingSet), warmMedianUs: probe.warmMedianUs, warmMinUs: probe.warmMinUs, allocPerOp: probe.allocPerOp, peakWorkingSetWarm: warm.peakWorkingSet[0]});
      } catch (error) { Object.assign(r, {ok: false, error: String(error?.message ?? error).slice(0, 300)}); }
      out.push(r);
      console.log(mode, engine, input.name, r.ok ? r.processMedianMs.toFixed(1) + ' ms to first SVG' : r.error);
    }
  }
  return out;
}

function environment() {
  const cpu = os.cpus();
  return {date: new Date().toISOString(), host: os.hostname(), cpu: cpu[0]?.model, cores: cpu.length, memoryGiB: +(os.totalmem() / 2 ** 30).toFixed(1), os: os.version() + ' ' + os.release(),
    node: process.version, dotnet: execFileSync('dotnet', ['--version'], {cwd: repo, encoding: 'utf8'}).trim(), commit: execFileSync('git', ['rev-parse', 'HEAD'], {cwd: repo, encoding: 'utf8'}).trim(),
    loadAverage: os.loadavg(), freeMemoryGiB: +(os.freemem() / 2 ** 30).toFixed(1)};
}

const command = process.argv[2];
if (command === 'support') await support();
else if (command === 'js-engine') {
  let inputs = JSON.parse(await readFile(path.join(corpus, 'perf.json'), 'utf8'));
  if (inputsFilter) inputs = inputs.filter(i => inputsFilter.includes(i.name));
  await jsEnginePerf(inputs);
  process.exit(0);
}
else if (command === 'perf') {
  let inputs = JSON.parse(await readFile(path.join(corpus, 'perf.json'), 'utf8'));
  if (inputsFilter) inputs = inputs.filter(i => inputsFilter.includes(i.name));
  const env = environment();
  const parts = process.argv.find(a => a.startsWith('--parts='))?.slice(8).split(',') ?? ['js', 'native', 'probe'];
  for (const part of parts) {
    const data = part === 'js' ? await jsPerf(inputs) : part === 'native' ? await nativePerf(inputs) : await probePerf(inputs);
    await writeFile(path.join(results, `${part}-perf${quick ? '-quick' : ''}.json`), JSON.stringify({environment: env, results: data}, null, 2));
  }
} else console.error('usage: node tools/benchmarks/run.mjs support | perf [--quick] [--engines=a,b] [--inputs=a,b] [--parts=js,native,probe]');
