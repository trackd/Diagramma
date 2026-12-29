// The PNG axis, beside the SVG one: the same engines' rows and the same perf inputs, measured from source to PNG file
// bytes. Results go to tools/benchmarks/.cache/results (outside git).
//   node tools/benchmarks/png.mjs perf [--quick] [--parts=probe,js,native] [--engines=a,b] [--inputs=a,b]
//        probe   .NET cold start per engine with a PNG path (probe-<engine> --png): first PNG, warm PNG, allocation,
//                peak working set, PNG bytes and pixel size
//        js      Mermaid 13 in headless Chrome (render, then a screenshot of the <svg>) and mermaid-cli's PNG
//                (renderMermaid(..., 'png'), which renders Mermaid 12): time per PNG and the browser's memory
//        native  mmdr, merman and go-mermaid PNG output: wall time and peak working set per process
//   node tools/benchmarks/png.mjs guard   "draws the diagram": every PNG under results/outputs must have drawn pixels,
//                                         every SVG there must contain the input's labels (guard.json)
// The .NET warm numbers are BenchmarkDotNet's (`Compare bench-png`), and `Compare outputs` writes the .NET engines'
// files for the guard. report.mjs adds the tables of pngTables() to tables.md.
// Every row states its pixel size: engines choose their own canvas, so PNG rows are not like for like unless the
// sizes are close. All engines run at scale 1 (one pixel per SVG unit) where they have a scale.
import {readFile, writeFile, mkdir, readdir, rm} from 'node:fs/promises';
import {readFileSync, readdirSync} from 'node:fs';
import {execFileSync, spawn} from 'node:child_process';
import {inflateSync} from 'node:zlib';
import path from 'node:path';
import os from 'node:os';
import {pathToFileURL} from 'node:url';
import {createRequire} from 'node:module';
import {cache, getBrowser, closeBrowser} from './js/engines.mjs';
import {versions} from './versions.mjs';

const repo = path.resolve(import.meta.dirname, '../..');
const corpus = path.join(cache, 'corpus');
const results = path.join(cache, 'results');
const outputs = path.join(results, 'outputs');
const windows = process.platform === 'win32', exeSuffix = windows ? '.exe' : '';
const median = a => [...a].sort((x, y) => x - y)[Math.floor(a.length / 2)];

// ---- PNG reading and the guards (pure) ------------------------------------------------------------------------------

/** Decodes a non-interlaced PNG (grey, RGB, palette, with or without alpha; 8 or 16 bits) to {width, height, rgba}. */
export function decodePng(buffer) {
  if (buffer.length < 33 || buffer.readUInt32BE(0) !== 0x89504e47) throw new Error('not a PNG file');
  let offset = 8, width = 0, height = 0, depth = 0, type = 0, palette = null, transparency = null;
  const data = [];
  while (offset + 8 <= buffer.length) {
    const length = buffer.readUInt32BE(offset), name = buffer.toString('latin1', offset + 4, offset + 8), body = buffer.subarray(offset + 8, offset + 8 + length);
    if (name === 'IHDR') {
      [width, height, depth, type] = [body.readUInt32BE(0), body.readUInt32BE(4), body[8], body[9]];
      if (body[12] !== 0) throw new Error('interlaced PNG is not read');
    } else if (name === 'PLTE') palette = body;
    else if (name === 'tRNS') transparency = body;
    else if (name === 'IDAT') data.push(body);
    else if (name === 'IEND') break;
    offset += 12 + length;
  }
  const channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[type];
  if (!channels || (depth !== 8 && depth !== 16) && !(type === 3 || type === 0)) throw new Error(`PNG colour type ${type} at ${depth} bits is not read`);
  const bitsPerPixel = channels * depth, bytesPerPixel = Math.max(1, bitsPerPixel >> 3), stride = Math.ceil(width * bitsPerPixel / 8);
  const raw = inflateSync(Buffer.concat(data)), rgba = new Uint8Array(width * height * 4);
  let previous = new Uint8Array(stride);
  for (let y = 0; y < height; y++) {
    const filter = raw[y * (stride + 1)], row = Uint8Array.from(raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
    for (let i = 0; i < stride; i++) {
      const a = i >= bytesPerPixel ? row[i - bytesPerPixel] : 0, b = previous[i], c = i >= bytesPerPixel ? previous[i - bytesPerPixel] : 0;
      if (filter === 1) row[i] += a;
      else if (filter === 2) row[i] += b;
      else if (filter === 3) row[i] += (a + b) >> 1;
      else if (filter === 4) { const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c); row[i] += pa <= pb && pa <= pc ? a : pb <= pc ? b : c; }
    }
    const sample = (x, channel) => depth === 16 ? row[(x * channels + channel) * 2] : depth === 8 ? row[x * channels + channel]
      : (row[(x * depth) >> 3] >> (8 - depth - ((x * depth) & 7))) & ((1 << depth) - 1);
    for (let x = 0; x < width; x++) {
      const o = (y * width + x) * 4, v = sample(x, 0);
      if (type === 3) [rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]] = [palette[v * 3], palette[v * 3 + 1], palette[v * 3 + 2], transparency && v < transparency.length ? transparency[v] : 255];
      else if (type === 0 || type === 4) { const grey = depth < 8 ? v * 255 / ((1 << depth) - 1) : v; [rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]] = [grey, grey, grey, type === 4 ? sample(x, 1) : 255]; }
      else [rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]] = [v, sample(x, 1), sample(x, 2), type === 6 ? sample(x, 3) : 255];
    }
    previous = row;
  }
  return {width, height, rgba};
}

/**
 * Size and the share of drawn pixels of a PNG: those that are neither transparent nor the background, which is the
 * most common colour (to 5 bits a channel). A blank or near-blank image has almost none.
 */
export function pngStats(buffer) {
  const {width, height, rgba} = decodePng(buffer), counts = new Map(), keys = new Int32Array(width * height);
  for (let p = 0, o = 0; p < keys.length; p++, o += 4) {
    const key = rgba[o + 3] < 16 ? -1 : (rgba[o] >> 3) << 10 | (rgba[o + 1] >> 3) << 5 | rgba[o + 2] >> 3;
    keys[p] = key;
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }
  let background = -1, most = 0;
  for (const [key, n] of counts) if (n > most) [background, most] = [key, n];
  let drawn = 0;
  for (const key of keys) if (key !== -1 && key !== background) drawn++;
  return {width, height, bytes: buffer.length, drawn: drawn / keys.length};
}

/** A PNG draws the diagram when at least this share of its pixels is drawn. */
export const minimumDrawn = 0.002;
/** An SVG draws the diagram when it contains at least this share of the input's label words. */
export const minimumLabels = 0.5;

const keywords = new Set(('graph flowchart subgraph end direction participant actor class classdef style linkstyle click state note over left right of as and loop alt else opt par '
  + 'title section dateformat axisformat accdescr acctitle activate deactivate rect critical break option autonumber link links namespace callback href call '
  + 'default fill stroke color width font size weight true false null columns space commit branch merge checkout service junction group block').split(' '));
const wordsOf = text => new Set([...text.matchAll(/[\p{L}\p{N}]+/gu)].map(([word]) => word.toLowerCase()));

/**
 * The words of a Mermaid source that should show in a drawing. Where the source writes labels ("quoted", [bracketed],
 * (round), {braced} or after a colon) only those count, since ids such as N12 are then not drawn; otherwise every word
 * outside the header, comments, front matter and keywords.
 */
export function labelsOf(source) {
  const lines = source.replace(/\r\n?/g, '\n').replace(/^---\n[\s\S]*?\n---\n/, '').replace(/%%.*$/gm, '').split('\n');
  const body = lines.slice(lines.findIndex(line => line.trim()) + 1).join('\n');
  const written = [...body.matchAll(/"([^"\n]*)"|\[([^\]\n]*)\]|\(([^)\n]*)\)|\{([^}\n]*)\}|:[ \t]*([^\n]*)/g)].map(match => match.slice(1).find(group => group !== undefined)).join(' ');
  const words = wordsOf(written);
  // Numbers alone are data (coordinates, values), which a chart draws as positions, not as text.
  return [...(words.size ? words : wordsOf(body))].filter(word => !keywords.has(word) && !/^\p{N}+$/u.test(word));
}

/** The share of `labelsOf(source)` among the words of the SVG's text (markup and styles taken out), or null when the source has none. */
export function labelCoverage(source, svg) {
  const words = labelsOf(source);
  if (!words.length) return null;
  const drawn = wordsOf(svg.replace(/<style[\s\S]*?<\/style>/gi, ' ').replace(/<[^>]*>/g, ' ').replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&#(\d+);/g, (_, n) => String.fromCodePoint(+n)));
  return words.filter(word => drawn.has(word)).length / words.length;
}

// ---- guard ----------------------------------------------------------------------------------------------------------

async function guard() {
  const rows = [];
  for (const engine of (await readdir(outputs, {withFileTypes: true})).filter(entry => entry.isDirectory()).map(entry => entry.name).sort()) {
    for (const file of (await readdir(path.join(outputs, engine))).sort()) {
      const input = file.replace(/\.(svg|png)$/, ''), kind = path.extname(file).slice(1);
      if (kind !== 'svg' && kind !== 'png') continue;
      const row = {engine, input, kind};
      try {
        if (kind === 'png') {
          Object.assign(row, pngStats(await readFile(path.join(outputs, engine, file))));
          row.draws = row.drawn >= minimumDrawn;
        } else {
          const source = await readFile(path.join(corpus, 'perf', input + '.mmd'), 'utf8');
          row.labels = labelCoverage(source, await readFile(path.join(outputs, engine, file), 'utf8'));
          row.draws = row.labels === null || row.labels >= minimumLabels;
        }
      } catch (error) { Object.assign(row, {draws: false, error: String(error.message).slice(0, 200)}); }
      rows.push(row);
    }
    const mine = rows.filter(row => row.engine === engine);
    console.log(`${engine}: ${mine.filter(row => row.draws).length}/${mine.length} outputs draw the diagram`);
  }
  await writeFile(path.join(results, 'guard.json'), JSON.stringify(rows, null, 1));
}

// ---- perf -----------------------------------------------------------------------------------------------------------

// Wall time and peak working set of a process, N runs after one discarded. On Windows this is Compare's `exec`
// (GetProcessMemoryInfo), as for the SVG rows; elsewhere the peak is VmHWM of /proc/<pid>/status, polled until exit.
async function exec(args, runs, timeout = 300) {
  if (windows) {
    const dll = path.join(repo, 'tools/benchmarks/dotnet/Compare/bin/Release/net10.0/Diagramma.Bench.Compare.dll');
    return JSON.parse(execFileSync('dotnet', [dll, 'exec', '--runs', String(runs), '--discard', '1', '--timeout', String(timeout), '--', ...args], {encoding: 'utf8', maxBuffer: 1 << 26}).trim().split('\n').at(-1));
  }
  const wallMs = [], peakWorkingSet = [], exitCodes = [];
  let stdout = '', stderr = '';
  for (let run = 0; run <= runs; run++) {
    const started = performance.now(), child = spawn(args[0], args.slice(1));
    let peak = 0;
    stdout = ''; stderr = '';
    child.stdout.on('data', chunk => { stdout += chunk; });
    child.stderr.on('data', chunk => { stderr += chunk; });
    const read = () => { try { const m = /VmHWM:\s+(\d+)/.exec(readFileSync(`/proc/${child.pid}/status`, 'utf8')); if (m) peak = Math.max(peak, m[1] * 1024); } catch { /* gone */ } };
    const poll = setInterval(read, 1);
    const code = await new Promise(resolve => {
      const timer = setTimeout(() => child.kill('SIGKILL'), timeout * 1000);
      child.on('error', () => { clearTimeout(timer); resolve(-1); });
      child.on('close', value => { clearTimeout(timer); resolve(value ?? -1); });
    });
    clearInterval(poll);
    if (run === 0) continue;
    wallMs.push(performance.now() - started); peakWorkingSet.push(peak); exitCodes.push(code);
  }
  return {ok: exitCodes.every(code => code === 0), wallMs, peakWorkingSet, exitCodes, stdoutLength: stdout.length, stdoutTail: stdout.slice(-400), stderr: stderr.slice(0, 400)};
}

// Resident memory of a process and its descendants, now (not a peak): the browser's renderer and GPU processes hold
// the pixels, not the page's JS heap. Linux reads /proc; Windows asks CIM once.
function treeResidentBytes(pid) {
  try {
    if (windows) {
      const script = `$all = Get-CimInstance Win32_Process; $ids = @(${pid}); do { $n = $ids.Count; $ids += @($all | Where-Object { $ids -contains $_.ParentProcessId -and $ids -notcontains $_.ProcessId } | ForEach-Object ProcessId) } while ($ids.Count -ne $n); ($all | Where-Object { $ids -contains $_.ProcessId } | Measure-Object WorkingSetSize -Sum).Sum`;
      return Number(execFileSync('powershell', ['-NoProfile', '-Command', script], {encoding: 'utf8'}).trim()) || null;
    }
    const parents = new Map();
    for (const entry of readdirSyncNumbers('/proc')) {
      try { parents.set(entry, Number(/PPid:\s+(\d+)/.exec(readFileSync(`/proc/${entry}/status`, 'utf8'))[1])); } catch { /* gone */ }
    }
    const tree = new Set([pid]);
    for (let grew = true; grew;) { grew = false; for (const [child, parent] of parents) if (tree.has(parent) && !tree.has(child)) { tree.add(child); grew = true; } }
    let sum = 0;
    for (const id of tree) { try { sum += Number(/VmRSS:\s+(\d+)/.exec(readFileSync(`/proc/${id}/status`, 'utf8'))?.[1] ?? 0) * 1024; } catch { /* gone */ } }
    return sum || null;
  } catch { return null; }
}
const readdirSyncNumbers = directory => readdirSync(directory).filter(name => /^\d+$/.test(name)).map(Number);

async function keep(engine, input, png) {
  await mkdir(path.join(outputs, engine), {recursive: true});
  await writeFile(path.join(outputs, engine, input + '.png'), png);
  const {width, height, bytes, drawn} = pngStats(png);
  return {width, height, pngBytes: bytes, drawn, draws: drawn >= minimumDrawn};
}

// .NET cold start to the first PNG: a fresh probe process per run, then 20 warm PNGs in one process.
async function probePerf(inputs, only, quick) {
  const out = [];
  for (const mode of ['jit', 'aot']) for (const engine of ['diagramma', 'chartforgex', 'canvasnet']) {
    if (only && !only.includes(engine)) continue;
    const exe = path.join(cache, 'publish', `${mode}-${engine}`, `probe-${engine}${exeSuffix}`);
    try { await readFile(exe); } catch { console.log(`${mode} ${engine}: not published, skipped`); continue; }
    for (const input of inputs) {
      const file = path.join(corpus, 'perf', input.name + '.mmd'), r = {input: input.name, type: input.type, size: input.size, engine, mode};
      try {
        const cold = await exec([exe, file, '--warm', '0', '--png'], quick ? 2 : 7, 300);
        const warm = await exec([exe, file, '--warm', quick ? '5' : '20', '--png'], 1, 600);
        const probe = JSON.parse(warm.stdoutTail.trim().split('\n').at(-1)), first = JSON.parse(cold.stdoutTail.trim().split('\n').at(-1));
        Object.assign(r, {ok: probe.ok, error: probe.error ?? undefined, processMedianMs: median(cold.wallMs), firstPngMs: first.firstMs, peakWorkingSetCold: Math.max(...cold.peakWorkingSet),
          warmMedianUs: probe.warmMedianUs, warmMinUs: probe.warmMinUs, allocPerOp: probe.allocPerOp, peakWorkingSetWarm: warm.peakWorkingSet[0], pngBytes: probe.pngBytes, width: probe.width, height: probe.height});
      } catch (error) { Object.assign(r, {ok: false, error: String(error?.message ?? error).slice(0, 300)}); }
      out.push(r);
      console.log(mode, engine, input.name, r.ok ? `${r.processMedianMs.toFixed(1)} ms to first PNG, ${(r.warmMedianUs / 1000).toFixed(2)} ms warm, ${r.width}x${r.height}` : r.error);
    }
  }
  return out;
}

// The two browser routes to a PNG. Times are taken in Node around the call, so the DevTools round trip and the
// screenshot's own PNG encode are in them: that is the work a caller pays for.
const jsEngines = {
  'mermaid13-chrome': async () => {
    const require = createRequire(path.join(import.meta.dirname, 'js/package.json'));
    const page = await (await getBrowser()).newPage();
    await page.setViewport({width: 800, height: 600, deviceScaleFactor: 1});
    await page.setContent('<!doctype html><html><body style="margin:0;background:white"><div id="host" style="width:800px"></div></body></html>');
    await page.addScriptTag({path: path.join(path.dirname(require.resolve('mermaid/package.json')), 'dist/mermaid.min.js')});
    await page.evaluate(() => {
      mermaid.initialize({startOnLoad: false, securityLevel: 'strict'});
      let n = 0;
      window.__show = async source => { const host = document.getElementById('host'); host.innerHTML = (await mermaid.render('d' + (n++), source, host)).svg; };
    });
    return {
      version: JSON.parse(readFileSync(require.resolve('mermaid/package.json'), 'utf8')).version + ', element screenshot',
      async png(source) { await page.evaluate(s => window.__show(s), source); return Buffer.from(await (await page.$('#host > svg')).screenshot({type: 'png'})); },
      close: () => page.close(),
    };
  },
  'mermaid-cli': async () => {
    const here = path.join(import.meta.dirname, 'js');
    const {renderMermaid} = await import(pathToFileURL(path.join(here, 'node_modules/@mermaid-js/mermaid-cli/src/index.js')));
    const browser = await getBrowser();
    const read = file => JSON.parse(readFileSync(path.join(here, 'node_modules', file), 'utf8')).version;
    return {
      version: `${read('@mermaid-js/mermaid-cli/package.json')} (mermaid ${read('@mermaid-js/mermaid-cli/node_modules/mermaid/package.json')})`,
      async png(source) { return Buffer.from((await renderMermaid(browser, source, 'png', {mermaidConfig: {securityLevel: 'strict'}, viewport: {width: 800, height: 600, deviceScaleFactor: 1}, backgroundColor: 'white'})).data); },
      close: async () => {},
    };
  },
};

async function jsPerf(inputs, only, quick) {
  const out = [];
  for (const name of Object.keys(jsEngines)) {
    if (only && !only.includes(name)) continue;
    let engine;
    try { engine = await jsEngines[name](); } catch (error) { console.log(`${name}: ${String(error.message).split('\n')[0]}; skipped`); continue; }
    for (const input of inputs) {
      const source = await readFile(path.join(corpus, 'perf', input.name + '.mmd'), 'utf8'), r = {input: input.name, type: input.type, size: input.size, engine: name, version: engine.version};
      try {
        const t0 = performance.now(), first = await engine.png(source), firstMs = performance.now() - t0;
        const n = Math.max(3, Math.min(30, Math.round(2000 / Math.max(firstMs, 1)))), batches = quick ? 2 : 5, perBatch = [];
        for (let b = 0; b < batches; b++) {
          const t = performance.now();
          for (let i = 0; i < n; i++) await engine.png(source);
          perBatch.push((performance.now() - t) * 1000 / n);
        }
        const pid = (await getBrowser()).process()?.pid;
        Object.assign(r, {ok: true, firstMs, rendersPerBatch: n, medianUs: median(perBatch), minUs: Math.min(...perBatch), browserResidentBytes: pid ? treeResidentBytes(pid) : null}, await keep(name, input.name, first));
      } catch (error) { Object.assign(r, {ok: false, error: String(error?.message ?? error).split('\n')[0].slice(0, 300)}); }
      out.push(r);
      console.log(name, input.name, r.ok ? `${(r.medianUs / 1000).toFixed(1)} ms, ${r.width}x${r.height}, ${r.pngBytes} bytes` : r.error);
    }
    await engine.close();
  }
  await closeBrowser();
  return out;
}

// Native CLIs with a PNG output, one process per PNG. mmdr rasterises its SVG with resvg (-e png); merman has
// --format png; go-mermaid has -png (its -scale is set to 1).
const bin = path.join(cache, 'bin');
const native = {
  mmdr: {version: versions.mmdr, exe: path.join(bin, 'mmdr/mmdr' + exeSuffix), png: (file, out) => ['-i', file, '-o', out, '-e', 'png']},
  merman: {version: versions.merman, exe: path.join(bin, 'merman/merman-cli' + exeSuffix), png: (file, out) => ['render', file, '--format', 'png', '-o', out]},
  'go-mermaid': {version: versions['go-mermaid'], exe: path.join(bin, 'go-mermaid/mermaid' + exeSuffix), png: (file, out) => ['-png', '-scale', '1', '-o', out, file]},
};

async function nativePerf(inputs, only, quick) {
  const out = [], tmp = path.join(cache, 'tmp');
  await mkdir(tmp, {recursive: true});
  for (const [name, cli] of Object.entries(native)) {
    if (only && !only.includes(name)) continue;
    try { await readFile(cli.exe); } catch { console.log(`${name}: ${cli.exe} is not there, skipped`); continue; }
    for (const input of inputs) {
      const file = path.join(corpus, 'perf', input.name + '.mmd'), target = path.join(tmp, `${name}.png`), r = {input: input.name, type: input.type, size: input.size, engine: name, version: cli.version};
      await rm(target, {force: true});
      try {
        const one = await exec([cli.exe, ...cli.png(file, target)], quick ? 2 : 7, 120);
        if (!one.ok) throw new Error(one.error ?? one.stderr ?? 'failed');
        Object.assign(r, {ok: true, processMedianMs: median(one.wallMs), peakWorkingSet: Math.max(...one.peakWorkingSet)}, await keep(name, input.name, await readFile(target)));
      } catch (error) { Object.assign(r, {ok: false, error: String(error?.message ?? error).split('\n')[0].slice(0, 300)}); }
      out.push(r);
      console.log(name, input.name, r.ok ? `${r.processMedianMs.toFixed(1)} ms/process, ${r.width}x${r.height}` : r.error);
    }
  }
  return out;
}

function environment() {
  const cpu = os.cpus();
  return {date: new Date().toISOString(), cpu: cpu[0]?.model, cores: cpu.length, memoryGiB: +(os.totalmem() / 2 ** 30).toFixed(1), os: os.version() + ' ' + os.release(), node: process.version,
    dotnet: execFileSync('dotnet', ['--version'], {cwd: repo, encoding: 'utf8'}).trim(), commit: execFileSync('git', ['rev-parse', 'HEAD'], {cwd: repo, encoding: 'utf8'}).trim(), loadAverage: os.loadavg(),
    freeMemoryGiB: +(os.freemem() / 2 ** 30).toFixed(1), cpuLoadPercent: cpuLoad()};
}

// Windows has no load average (os.loadavg() is all zeros there): the processors' load now, from CIM, so a run on a busy
// machine says so. Elsewhere the load average above is the record.
function cpuLoad() {
  if (!windows) return null;
  try { return Number(execFileSync('powershell', ['-NoProfile', '-Command', '(Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average'], {encoding: 'utf8'}).trim()); } catch { return null; }
}

// ---- tables ---------------------------------------------------------------------------------------------------------

/** Markdown lines for report.mjs: the PNG tables, from whatever of bdn-png, png-perf.json, outputs.json and guard.json exists. */
export async function pngTables(quick = '') {
  const load = async file => { try { return JSON.parse(await readFile(path.join(results, file), 'utf8')); } catch { return null; } };
  const lines = [], table = (head, rows) => { lines.push('| ' + head.join(' | ') + ' |', '|' + head.map((_, i) => i ? ' ---: |' : ' --- |').join(''), ...rows.map(r => '| ' + r.join(' | ') + ' |'), ''); };
  const time = ns => ns == null ? '' : ns >= 1e6 ? (ns / 1e6).toFixed(ns >= 1e8 ? 0 : 2) + ' ms' : (ns / 1e3).toFixed(1) + ' µs';
  const size = bytes => bytes == null ? '' : bytes >= 1 << 20 ? (bytes / 2 ** 20).toFixed(2) + ' MiB' : (bytes / 1024).toFixed(1) + ' KiB';
  const bdn = [];
  try {
    const directory = path.join(results, 'bdn-png/results');
    for (const file of (await readdir(directory)).filter(name => name.endsWith('-report-full-compressed.json') || name.endsWith('-report-full.json') || name.endsWith('-report.json'))) {
      for (const b of JSON.parse(await readFile(path.join(directory, file), 'utf8')).Benchmarks ?? []) {
        const parameters = Object.fromEntries((b.Parameters ?? '').split('&').map(part => part.split('=')));
        bdn.push({type: b.Type, method: b.Method, input: parameters.Input, engine: parameters.EngineName, mean: b.Statistics?.Mean, allocated: b.Memory?.BytesAllocatedPerOperation});
      }
    }
  } catch { /* not run */ }
  const outputsIndex = await load('outputs/outputs.json') ?? [], guardRows = await load('guard.json') ?? [], perf = await load(`png-perf${quick}.json`);
  const stat = (engine, input) => guardRows.find(row => row.engine === engine && row.input === input && row.kind === 'png') ?? outputsIndex.find(row => row.engine === engine && row.input === input && row.kind === 'png' && row.ok);
  const dims = row => row?.width ? `${row.width}×${row.height}` : '';
  const whole = bdn.filter(b => b.type === 'PngBenchmark'), split = bdn.filter(b => b.type === 'PngSplitBenchmark');
  if (whole.length) {
    lines.push('### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)', '', 'Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.', '');
    table(['Input', 'Engine', 'Mean', 'Allocated', 'Pixels', 'PNG size', 'Drawn pixels'], whole.map(b => { const s = stat(b.engine, b.input); return [b.input, b.engine, time(b.mean), size(b.allocated), dims(s), size(s?.bytes), s?.drawn != null ? (s.drawn * 100).toFixed(1) + '%' : '']; }));
  }
  if (split.length) {
    lines.push('### Diagramma PNG cost split', '', 'Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.', '');
    const inputs = [...new Set(split.map(b => b.input))];
    table(['Input', 'Arrange', 'Rasterize', 'Scene to PNG', 'Encode (difference)', 'Encode share of source to PNG', 'Allocated arrange / scene to PNG', 'Pixels', 'PNG size'], inputs.map(input => {
      const of = method => split.find(b => b.input === input && b.method === method), a = of('Arrange'), r = of('Rasterize'), p = of('ScenePng'), s = stat('diagramma', input);
      const encode = p && r ? p.mean - r.mean : null;
      return [input, time(a?.mean), time(r?.mean), time(p?.mean), time(encode), a && p ? (encode / (a.mean + p.mean) * 100).toFixed(0) + '%' : '', `${size(a?.allocated)} / ${size(p?.allocated)}`, dims(s), size(s?.bytes)];
    }));
  }
  if (perf?.probe?.length) {
    lines.push('### PNG cold start (.NET probes, fresh process per run)', '');
    table(['Engine', 'Mode', 'Input', 'Process to first PNG ms', 'First PNG ms', 'Warm PNG ms', 'Allocated per PNG', 'Peak working set cold / warm', 'Pixels', 'PNG size'], perf.probe.map(r => r.ok
      ? [r.engine, r.mode, r.input, r.processMedianMs.toFixed(1), r.firstPngMs.toFixed(1), (r.warmMedianUs / 1000).toFixed(2), size(r.allocPerOp), `${size(r.peakWorkingSetCold)} / ${size(r.peakWorkingSetWarm)}`, dims(r), size(r.pngBytes)]
      : [r.engine, r.mode, r.input, 'E: ' + (r.error ?? '').slice(0, 60), '', '', '', '', '', '']));
  }
  if (perf?.js?.length) {
    lines.push('### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)', '', 'Memory is the resident size of the browser and its child processes after the renders, not a peak.', '');
    table(['Engine', 'Input', 'First PNG ms', 'Warm PNG ms', 'Browser memory', 'Pixels', 'PNG size', 'Drawn pixels'], perf.js.map(r => r.ok
      ? [`${r.engine} ${r.version}`, r.input, r.firstMs.toFixed(0), (r.medianUs / 1000).toFixed(1), size(r.browserResidentBytes), dims(r), size(r.pngBytes), (r.drawn * 100).toFixed(1) + '%']
      : [r.engine, r.input, 'E: ' + (r.error ?? '').slice(0, 60), '', '', '', '', '']));
  }
  if (perf?.native?.length) {
    lines.push('### PNG from native CLIs (one process per PNG)', '');
    table(['Engine', 'Input', 'Process ms', 'Peak working set', 'Pixels', 'PNG size', 'Drawn pixels'], perf.native.map(r => r.ok
      ? [`${r.engine} ${r.version}`, r.input, r.processMedianMs.toFixed(1), size(r.peakWorkingSet), dims(r), size(r.pngBytes), (r.drawn * 100).toFixed(1) + '%']
      : [r.engine, r.input, 'E: ' + (r.error ?? '').slice(0, 60), '', '', '', '']));
  }
  if (guardRows.length) {
    lines.push('### Draws the diagram', '', `A PNG counts when at least ${minimumDrawn * 100}% of its pixels are drawn (neither transparent nor the most common colour); an SVG when it contains at least ${minimumLabels * 100}% of the input's label words. A row that fails is not a render, however fast.`, '');
    const engines = [...new Set(guardRows.map(row => row.engine))];
    table(['Engine', 'PNG outputs that draw', 'SVG outputs with the labels', 'Failing'], engines.map(engine => {
      const of = kind => guardRows.filter(row => row.engine === engine && row.kind === kind), png = of('png'), svg = of('svg');
      const failing = guardRows.filter(row => row.engine === engine && !row.draws).map(row => `${row.input}.${row.kind}${row.kind === 'png' && row.drawn != null ? ` (${(row.drawn * 100).toFixed(2)}% drawn)` : row.labels != null ? ` (${Math.round(row.labels * 100)}% of labels)` : ''}`);
      return [engine, png.length ? `${png.filter(row => row.draws).length}/${png.length}` : '–', svg.length ? `${svg.filter(row => row.draws).length}/${svg.length}` : '–', failing.slice(0, 12).join(', ') + (failing.length > 12 ? `, … ${failing.length - 12} more` : '')];
    }));
  }
  return lines;
}

// ---- command line ---------------------------------------------------------------------------------------------------

if (process.argv[1] && path.resolve(process.argv[1]) === import.meta.filename) {
  const option = name => process.argv.find(a => a.startsWith(`--${name}=`))?.slice(name.length + 3).split(',');
  const command = process.argv[2], quick = process.argv.includes('--quick');
  await mkdir(results, {recursive: true});
  if (command === 'guard') await guard();
  else if (command === 'perf') {
    let inputs = JSON.parse(await readFile(path.join(corpus, 'perf.json'), 'utf8'));
    const names = option('inputs') ?? ['bench-flow-10', 'bench-flow-50', 'bench-flow-200', 'bench-sequence-20', 'bench-class-20', 'bench-pie-10'];
    inputs = inputs.filter(input => names.includes(input.name));
    const data = {environment: environment()}, only = option('engines');
    for (const part of option('parts') ?? ['probe', 'js', 'native']) {
      data[part] = part === 'probe' ? await probePerf(inputs, only, quick) : part === 'js' ? await jsPerf(inputs, only, quick) : await nativePerf(inputs, only, quick);
      await writeFile(path.join(results, `png-perf${quick ? '-quick' : ''}.json`), JSON.stringify(data, null, 2));
    }
    process.exit(0);
  } else console.error('usage: node tools/benchmarks/png.mjs perf [--quick] [--parts=probe,js,native] [--engines=a,b] [--inputs=a,b] | guard');
}
