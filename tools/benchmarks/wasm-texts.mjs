// What a drawing costs as its text changes: Mermaid 13, Diagramma's benchmark module and the live editor's module, side by side in one page.
//   node tools/benchmarks/wasm.mjs --texts-only [--quick] [--inputs=a,b] [--modules=label=folder/Module.mjs,...]
// Mermaid 13 keeps the analysis of a text it has drawn, so a benchmark that draws one text again and again times that memory. The cases:
//   same     the text of the call before, again
//   typing   one label, or one name where the text has no labels, changed per call
//   new      every label, or every name, changed per call: a text of the same shape that no engine has seen
//   first    a page of its own: from navigation until the module is ready, and then its first drawing
// Every call ends with what the page needs in JavaScript: the SVG as a string, and for the editor its JSON parsed (SVG, parts, diagnostics).
// The engines take turns, and so does who begins; a figure is the median of all calls, with the lowest beside it.
import {createServer} from 'node:http';
import {readFile} from 'node:fs/promises';
import path from 'node:path';

const types = {'.mjs': 'text/javascript; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.wasm': 'application/wasm', '.json': 'application/json'};
const cases = ['same', 'typing', 'new'];

/** Four letters that no call before had, so no engine can know the text; the length stays the same. */
let words = 0;
function word() {
  let n = words++, text = '';
  for (let i = 0; i < 4; i++, n = Math.floor(n / 26)) text = String.fromCharCode((i === 3 ? 65 : 97) + n % 26) + text;
  return text;
}
/** Where the first word of every label stands, or null for a text without labels: such a text changes its names. */
function labels(source, type) {
  const label = type === 'flowchart' ? /(?<=\[["`]*)[A-Za-z]{2,}(?=[^\[\]\n]*\])/g : type === 'pie' ? /(?<=^\s*")[A-Za-z]{2,}/gm : /(?<=^[^:\n]*: *)[A-Za-z]{2,}/gm;
  const found = [...source.matchAll(label)].map(m => ({at: m.index, length: m[0].length}));
  return found.length ? found : null;
}
export function changed(source, type, all) {
  const found = labels(source, type), next = word();
  if (!found) {
    const names = [...new Set(source.match(/\b[A-Za-z]+\d+\b/g))];
    if (!names.length) throw new Error('no label and no numbered name to change');
    if (all) return source.replace(/\b[A-Za-z]+(?=\d+\b)/g, next);
    const one = names[names.length >> 1];
    return source.replace(new RegExp(`\\b${one}\\b`, 'g'), next + one.match(/\d+$/)[0]);
  }
  const places = all ? found : [found[found.length >> 1]];
  let text = '', end = 0;
  for (const {at, length} of places) { text += source.slice(end, at) + next; end = at + length; }
  return text + source.slice(end);
}

const page = `<!doctype html><html><body><script type="module">
const wanted = new URLSearchParams(location.search).getAll('m');
window.__engines = {};
window.__open = async (label, address) => {
  if (label.startsWith('mermaid')) {
    await new Promise((resolve, reject) => { const s = document.createElement('script'); s.src = address; s.onload = resolve; s.onerror = reject; document.head.append(s); });
    // The large inputs are over Mermaid's default limits; the other engines draw them, so Mermaid may too.
    mermaid.initialize({startOnLoad: false, securityLevel: 'strict', maxTextSize: 1e6, maxEdges: 1e5});
    let n = 0;
    window.__engines[label] = async s => { const d = document.createElement('div'); d.style.width = '800px'; document.body.append(d); try { return (await mermaid.render('d' + (n++), s, d)).svg; } finally { d.remove(); } };
  } else {
    const module = await (await import(address)).open(), utf8 = new TextDecoder();
    const read = answer => typeof answer === 'string' ? answer : utf8.decode(answer);
    // The editor's answer: the SVG, and on the last line its JSON.
    const drawing = answer => { const end = answer.lastIndexOf('\\n'); window.__last = JSON.parse(answer.slice(end + 1)); return window.__last.svg ?? answer.slice(0, end); };
    window.__engines[label] = label.startsWith('editor') ? s => drawing(read(module.render(s, ''))) : s => read(module.render(s));
  }
};
// One call at a time, as a page makes them; the text exists before the clock starts.
window.__time = async (label, texts) => {
  const draw = window.__engines[label], times = []; let length = 0;
  for (const text of texts) { const t = performance.now(); const svg = await draw(text); times.push(performance.now() - t); if (!svg.includes('<svg')) throw new Error('no drawing'); length = svg.length; }
  return {times, length};
};
try { for (const m of wanted) { const [label, address] = m.split('='); await window.__open(label, address); } window.__ready = {ms: performance.now()}; } catch (error) { window.__ready = {error: String(error).slice(0, 300)}; }
</script></body></html>`;

/** Serves the page and each engine's folder; a page isolated from other origins gets a clock of 5 us instead of 100. */
function serve(folders) {
  const server = createServer(async (req, res) => {
    const url = decodeURIComponent(new URL(req.url, 'http://x').pathname);
    const head = {'cache-control': 'no-store', 'cross-origin-opener-policy': 'same-origin', 'cross-origin-embedder-policy': 'require-corp'};
    if (url === '/') { res.writeHead(200, {...head, 'content-type': 'text/html; charset=utf-8'}); return res.end(page); }
    const [, key, ...rest] = url.split('/');
    const file = folders[key] && path.join(folders[key], ...rest);
    if (!file?.startsWith(folders[key])) { res.writeHead(404); return res.end(); }
    try { const data = await readFile(file); res.writeHead(200, {...head, 'content-type': types[path.extname(file)] ?? 'application/octet-stream'}); res.end(data); }
    catch { res.writeHead(404); res.end(); }
  });
  return new Promise(resolve => server.listen(0, '127.0.0.1', () => resolve({server, url: `http://127.0.0.1:${server.address().port}/`})));
}

const middle = a => [...a].sort((x, y) => x - y)[a.length >> 1];

/** engines: [{label, file}], file being mermaid.min.js or the module that open() is in; inputs: [{name, type, source}]. */
export async function measureTexts(browser, engines, inputs, quick) {
  const folders = Object.fromEntries(engines.map((e, i) => ['e' + i, path.dirname(path.resolve(e.file))]));
  const {server, url} = await serve(folders);
  const address = chosen => url + '?' + chosen.map(e => 'm=' + encodeURIComponent(`${e.label}=/e${engines.indexOf(e)}/${path.basename(e.file)}`)).join('&');
  const open = async chosen => {
    const context = await browser.createBrowserContext(), tab = await context.newPage();
    await tab.goto(address(chosen));
    await tab.waitForFunction(() => window.__ready, {timeout: 120000});
    const ready = await tab.evaluate(() => window.__ready);
    if (ready.error) throw new Error(ready.error);
    return {context, tab, ready: ready.ms};
  };
  const rows = [];
  try {
    const {context, tab} = await open(engines);
    const rounds = quick ? 2 : 7;
    for (const {name, type, source} of inputs) {
      const samples = Object.fromEntries(engines.map(e => [e.label, {same: [], typing: [], new: []}])), errors = {}, lengths = {}, count = {};
      const run = async (label, texts) => {
        try { const r = await tab.evaluate((l, t) => window.__time(l, t), label, texts); lengths[label] = r.length; return r.times; }
        catch (error) { errors[label] = String(error.message ?? error).split('\n')[0].slice(0, 160); return null; }
      };
      // Warm up on changing texts, and see how many calls fit in a turn.
      for (const {label} of engines) {
        const once = await run(label, [changed(source, type, true)]);
        if (!once) continue;
        if (once[0] < 400) await run(label, Array.from({length: Math.min(quick ? 15 : 60, Math.ceil(1500 / once[0]))}, () => changed(source, type, true)));
        const warm = await run(label, [changed(source, type, true)]);
        count[label] = Math.max(1, Math.min(quick ? 5 : 15, Math.floor(400 / warm[0])));
      }
      for (let round = 0; round < rounds; round++) {
        for (const kind of cases) {
          for (let i = 0; i < engines.length; i++) {
            const {label} = engines[(i + round) % engines.length];
            if (errors[label]) continue;
            // The call before the first timed one has the same text, or another change of it.
            const text = kind === 'same' ? changed(source, type, false) : null;
            const times = await run(label, Array.from({length: count[label] + 1}, () => text ?? changed(source, type, kind === 'new')));
            if (times) samples[label][kind].push(...times.slice(1));
          }
        }
      }
      for (const {label} of engines) {
        const row = {input: name, engine: label, length: lengths[label], error: errors[label]};
        for (const kind of cases) if (samples[label][kind].length) row[kind] = {median: middle(samples[label][kind]), lowest: Math.min(...samples[label][kind]), calls: samples[label][kind].length};
        rows.push(row);
        console.log(name.padEnd(18), label.padEnd(24), errors[label] ?? cases.map(k => `${k} ${row[k].median.toFixed(2)} (${row[k].lowest.toFixed(2)})`).join('  '));
      }
    }
    await context.close();
    const first = [], sample = inputs[0];
    for (const engine of engines) first.push({engine: engine.label, ready: [], draw: []});
    for (let round = 0; round < (quick ? 2 : 7); round++) for (let i = 0; i < engines.length; i++) {
      const at = (i + round) % engines.length, fresh = await open([engines[at]]);
      const {times} = await fresh.tab.evaluate((l, t) => window.__time(l, t), engines[at].label, [sample.source]);
      first[at].ready.push(fresh.ready); first[at].draw.push(times[0]);
      await fresh.context.close();
    }
    for (const f of first) console.log('first'.padEnd(18), f.engine.padEnd(24), `ready ${middle(f.ready).toFixed(0)}  first drawing ${middle(f.draw).toFixed(1)} (${sample.name})`);
    return {rows, first: first.map(f => ({engine: f.engine, input: sample.name, readyMs: middle(f.ready), drawMs: middle(f.draw), readyLowestMs: Math.min(...f.ready), drawLowestMs: Math.min(...f.draw)}))};
  } finally { server.close(); }
}

/** The Markdown tables of report.mjs. */
export function textTables({rows, first}) {
  const f = x => x === undefined ? '' : x < 10 ? x.toFixed(2) : x.toFixed(0), lines = [];
  lines.push('### In the browser, as the text changes', '', 'Median ms per call in one page, the engines taking turns (lowest in brackets). Same: the text of the call before. Typing: one label or name changed per call. New: every label or name changed. Mermaid 13 keeps the analysis of a text it has drawn, so only the last two say what a new text costs. The editor\'s row includes its JSON (parts and diagnostics) and the parsing of it.', '');
  lines.push('| Input | Engine | Same | Typing | New |', '|---|---|---|---|---|');
  const cell = c => c ? `${f(c.median)} (${f(c.lowest)})` : '';
  for (const r of rows) lines.push(`| ${r.input} | ${r.engine} | ${r.error ? 'E: ' + r.error : cell(r.same)} | ${cell(r.typing)} | ${cell(r.new)} |`);
  lines.push('', '| Engine | Ready, ms from navigation | First drawing, ms |', '|---|---|---|');
  for (const r of first) lines.push(`| ${r.engine} | ${f(r.readyMs)} | ${f(r.drawMs)} (${r.input}) |`);
  lines.push('');
  return lines;
}
