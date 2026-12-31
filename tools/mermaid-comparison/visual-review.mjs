// Visual review: renders a corpus with Mermaid 13 in Chromium and with Diagramma (SVG rasterised in the same Chromium,
// so both use the same fonts), scores each pair (visual-metrics.mjs) and writes worst-first contact sheets per type.
//   CHROME_PATH=... node visual-review.mjs [--output DIR] [--upstream MERMAID_CHECKOUT] [--sources LIST]
//                                         [--type T1,T2] [--limit N] [--jobs N] [--width PX] [--theme NAME]
// Sources (comma list, default docs,grammar,fixtures,e2e-specs):
//   docs       every docs example (read from --upstream packages/docs, else the committed docs corpus)
//   grammar    the grammar .sample/.agree sources of the conformance corpus Mermaid 13 accepts
//   fixtures   the diagrams of tests/Diagramma.Tests/Fixtures/mermaid.md
//   e2e-specs  static diagram sources inline in --upstream e2e/rendering/**/*.spec.{ts,js}
//   e2e-mmd    the .mmd fixtures under --upstream e2e/diagrams (large; not in the default)
//   review     the committed review-only .mmd cases under review-fixtures/ (not in the default)
//   dir=PATH   every .mmd file under PATH
//   e2e-rendering  the graph argument of every imgSnapshotTest/renderGraph/renderForDom call in --upstream
//              e2e/rendering/**/*.spec.{ts,js} (literals, dedent, arrays, const names; see e2e-rendering.mjs)
// --theme draws both sides in one host theme: default, forest, neutral, dark or base (Diagramma's classic host themes,
// against Mermaid 13's classic, forest, neutral, classic-dark and base), or mermaid13 / mermaid13-dark (Mermaid's
// default and dark). Unset, Diagramma draws with DiagramTheme.Default and Mermaid with its default.
// Output: index.html, sheets/<type>.html, img/*.png, ranking.json, summary.json. Images never go into the repository.
// Flagged pairs (visual-metrics.mjs `flagged`) listed in visual-reviewed.json are marked reviewed with their verdict; the
// summary counts the flagged pairs not yet reviewed. Under --theme a verdict keyed "<theme>:<id>" wins over the plain one.
// --image-labels turns on the integrator-only image labels on both sides (Mermaid's imageLabels, Diagramma's ImageLabels).
// Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build.
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { PNG } from 'pngjs';
import { openBrowser } from './browser.mjs';
import mermaidNode from 'mermaid13';
import { renderingSources } from './e2e-rendering.mjs';
import { moduleOf, normalize, readDocs, renderedFences, docsCorpusPath } from './meaning-sources.mjs';
import { aspectDelta, badness, countDelta, edgeRoutes, flagged, foldLegend, hostText, mermaidCounts, perceptualDistance, rank, sceneCounts, templateLiterals, textPresence, withoutHalos } from './visual-metrics.mjs';

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.resolve(here, '../..');
const option = (name, fallback) => {
  const index = process.argv.indexOf(name);
  if (index < 0) return fallback;
  const value = process.argv[index + 1];
  if (!value || value.startsWith('--')) throw new Error(`${name} requires a value.`);
  return value;
};
const stamp = new Date().toISOString().replace(/[:.]/g, '-');
const output = path.resolve(option('--output', process.env.DIAGRAMMA_VISUAL_OUT ?? path.join(os.tmpdir(), 'diagramma-visual-review', 'run-' + stamp)));
const upstream = option('--upstream', process.env.MERMAID_SOURCE_ROOT ?? null);
const sourceNames = option('--sources', 'docs,grammar,fixtures,e2e-specs').split(',');
const types = option('--type', null)?.split(',');
const limit = Number(option('--limit', 'Infinity'));
const jobs = Math.max(1, Number(option('--jobs', '2')));
const availableWidth = Number(option('--width', '800'));
const themeName = option('--theme', null);
const imageLabels = process.argv.includes('--image-labels');
const mermaidThemes = { default: 'classic', forest: 'forest', neutral: 'neutral', dark: 'classic-dark', base: 'base', mermaid13: 'default', 'mermaid13-dark': 'dark' };
if (themeName && !(themeName in mermaidThemes)) throw new Error(`--theme takes one of ${Object.keys(mermaidThemes).join(', ')}.`);
const mermaidTheme = themeName ? mermaidThemes[themeName] : null;
const maxSide = 960;
const browserPath = option('--chrome', process.env.CHROME_PATH);
if (!browserPath) throw new Error('Set CHROME_PATH (or --chrome) to a Chromium executable.');
if (output.startsWith(root + path.sep)) throw new Error('Write the review outside the repository; images are never committed.');

console.warn = () => {};
mermaidNode.initialize({ startOnLoad: false });
const log = (...parts) => process.stdout.write(parts.join(' ') + '\n');

async function walk(directory, pattern) {
  return (await readdir(directory, { recursive: true })).map(name => name.replaceAll('\\', '/')).filter(name => pattern.test(name)).sort();
}

/** The corpus: every source of the chosen sources, first occurrence wins, typed by Mermaid's detection. */
async function collect() {
  const cases = [], skipped = {};
  const needUpstream = name => { if (!upstream) { skipped[name] = 'needs --upstream'; return false; } return true; };
  for (const name of sourceNames) {
    if (name === 'docs') {
      if (upstream) cases.push(...await readDocs(upstream));
      else cases.push(...JSON.parse(await readFile(docsCorpusPath, 'utf8')).cases);
    } else if (name === 'grammar') {
      const corpus = JSON.parse(await readFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json'), 'utf8'));
      cases.push(...corpus.cases.filter(entry => entry.id.startsWith('grammar/') && entry.accepted && entry.rendered !== false));
    } else if (name === 'fixtures') {
      renderedFences(await readFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/mermaid.md'), 'utf8'))
        .forEach((source, index) => cases.push({ id: `fixtures/mermaid.md#${index + 1}`, source }));
    } else if (name === 'e2e-specs' && needUpstream(name)) {
      const directory = path.join(upstream, 'e2e/rendering');
      let dynamic = 0;
      for (const file of await walk(directory, /\.spec\.[cm]?[jt]s$/)) {
        const found = templateLiterals(await readFile(path.join(directory, file), 'utf8'));
        dynamic += found.dynamic;
        let n = 0;
        for (const literal of found.literals) if (moduleOf(mermaidNode, literal) !== 'unknown') cases.push({ id: `e2e/${file}#${++n}`, source: hostText(literal) });
      }
      skipped['e2e-specs (literals with substitutions)'] = dynamic;
    } else if (name.startsWith('dir=')) {
      const directory = path.resolve(name.slice(4));
      for (const file of await walk(directory, /\.mmd$/)) cases.push({ id: `dir/${file}`, source: hostText(await readFile(path.join(directory, file), 'utf8')) });
    } else if (name === 'review') {
      const directory = path.join(here, 'review-fixtures');
      for (const file of await walk(directory, /\.mmd$/)) cases.push({ id: `review/${file}`, source: hostText(await readFile(path.join(directory, file), 'utf8')) });
    } else if (name === 'e2e-mmd' && needUpstream(name)) {
      const directory = path.join(upstream, 'e2e/diagrams');
      for (const file of await walk(directory, /\.mmd$/)) cases.push({ id: `e2e-mmd/${file}`, source: hostText(await readFile(path.join(directory, file), 'utf8')) });
    } else if (name === 'e2e-rendering' && needUpstream(name)) {
      const directory = path.join(upstream, 'e2e/rendering');
      let dynamic = 0;
      for (const file of await walk(directory, /\.spec\.[cm]?[jt]s$/)) {
        const found = renderingSources(await readFile(path.join(directory, file), 'utf8'));
        dynamic += found.dynamic;
        found.sources.forEach((entry, index) => cases.push({ id: `e2e-rendering/${file}#${index + 1}:${entry.line}`, source: hostText(entry.source) }));
      }
      skipped['e2e-rendering (graph arguments built at run time)'] = dynamic;
    }
  }
  const seen = new Set(), unique = [];
  let duplicates = 0;
  for (const entry of cases) {
    const key = normalize(entry.source);
    if (seen.has(key)) { duplicates++; continue; }
    seen.add(key);
    unique.push({ id: entry.id, source: entry.source, type: moduleOf(mermaidNode, entry.source) });
  }
  const typed = unique.filter(entry => entry.type !== 'unknown' && (!types || types.includes(entry.type)));
  const perType = {}, chosen = [];
  for (const entry of typed) if ((perType[entry.type] = (perType[entry.type] ?? 0) + 1) <= limit) chosen.push(entry);
  return { chosen, counts: { read: cases.length, duplicates, untyped: unique.filter(entry => entry.type === 'unknown').length, chosen: chosen.length }, skipped };
}

/**
 * Runs the Exporter over the cases. It stops at a crashing source, so a crash is recorded against the first source it
 * neither exported nor refused and the run resumes after it.
 */
async function exportDiagramma(cases, work) {
  let exporter = process.env.DIAGRAMMA_EXPORTER;
  if (!exporter) {
    execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-m:1', '--verbosity', 'quiet'], { stdio: 'inherit' });
    exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
  }
  const outDir = path.join(work, 'diagramma'), crashes = new Map();
  let pending = cases.map(entry => entry.key), round = 0;
  while (pending.length) {
    const inDir = path.join(work, `in-${round++}`);
    await mkdir(inDir, { recursive: true });
    const byKey = new Map(cases.map(entry => [entry.key, entry]));
    for (const key of pending) await writeFile(path.join(inDir, key + '.mmd'), byKey.get(key).source);
    const run = spawnSync('dotnet', [exporter, inDir, outDir, '--available-width', String(availableWidth), '--parts', ...(themeName ? ['--theme', themeName] : [])], { encoding: 'utf8', maxBuffer: 1 << 28, env: imageLabels ? { ...process.env, DIAGRAMMA_IMAGE_LABELS: '1' } : process.env });
    const done = new Set([...(run.stdout ?? '').matchAll(/^(c\d+): exported/gm), ...(run.stderr ?? '').matchAll(/^(c\d+): failed to arrange/gm)].map(match => match[1]));
    const left = pending.filter(key => !done.has(key));
    if (run.status === 0 || run.status === 1 || !left.length) break;
    crashes.set(left[0], (run.stderr ?? '').split('\n').filter(line => /Exception|at /.test(line)).slice(0, 6).join('\n') || `exit ${run.status}`);
    pending = left.slice(1);
  }
  return { outDir, crashes };
}

const stagePage = pathToFileURL(path.join(here, 'node_modules/mermaid13/dist/mermaid.min.js')).href;

async function openPage(browser) {
  const page = await browser.newPage();
  await page.setViewport({ width: maxSide + 40, height: maxSide + 40, deviceScaleFactor: 1 });
  await page.goto('about:blank');
  await page.setContent('<!doctype html><meta charset="utf-8"><style>html,body{margin:0;background:white}#stage{position:absolute;left:0;top:0;line-height:0}</style><div id="stage"></div>');
  await page.addScriptTag({ url: stagePage }).catch(async () => page.addScriptTag({ path: fileURLToPath(stagePage) }));
  await page.evaluate((theme, images) => globalThis.mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial', ...(theme ? { theme } : {}), ...(images ? { imageLabels: true } : {}) }), mermaidTheme, imageLabels);
  return page;
}

let renderId = 0;
async function renderMermaid(page, source) {
  return page.evaluate(async (source, id, width) => {
    const cleanup = () => { for (const element of [...document.body.children]) if (element.id !== 'stage' && element.localName !== 'script' && element.localName !== 'style') element.remove(); };
    try { await mermaid.parse(source); } catch (error) { cleanup(); return { rejected: String(error?.message ?? error).slice(0, 400) }; }
    try {
      const timeout = new Promise((_, reject) => setTimeout(() => reject(new Error('render timed out after 20 s')), 20000));
      const result = await Promise.race([mermaid.render(id, source, { availableWidth: width }), timeout]);
      return { svg: result.svg };
    } catch (error) { return { renderError: String(error?.message ?? error).slice(0, 400) }; }
    finally { cleanup(); }
  }, source, 'vr' + renderId++, availableWidth);
}

/** Draws one SVG in the stage at its own size (scaled down to fit maxSide) and reads its texts and counts. */
async function rasterize(page, svg, engine) {
  const measured = await page.evaluate((svg, maxSide, engine) => {
    const stage = document.getElementById('stage');
    stage.innerHTML = svg;
    const root = stage.querySelector('svg');
    if (!root) return { error: 'no <svg> element' };
    const box = root.viewBox.baseVal;
    let width = box?.width || root.width.baseVal.value, height = box?.height || root.height.baseVal.value;
    if (!(width > 0 && height > 0)) { const bbox = root.getBBox(); width = bbox.width; height = bbox.height; }
    if (!(width > 0 && height > 0)) return { error: 'empty drawing' };
    const scale = Math.min(1, maxSide / width, maxSide / height), shown = [Math.max(1, Math.round(width * scale)), Math.max(1, Math.round(height * scale))];
    root.setAttribute('width', shown[0]);
    root.setAttribute('height', shown[1]);
    root.style.maxWidth = 'none';
    root.style.width = shown[0] + 'px';
    root.style.height = shown[1] + 'px';
    root.style.display = 'block';
    // Mermaid leaves the page to its host and composites translucent fills over it: draw it on its theme's `background`
    // (the `--_bg` its root declares), as Diagramma draws its own, so a dark theme is not judged on a white page.
    const page = engine === 'mermaid' ? /--_bg:var\(--mermaid-background,([^;)"]+)\)/.exec(svg) : null;
    if (page) root.style.background = page[1];
    const texts = [];
    const visit = element => {
      const tag = element.localName;
      if (['style', 'script', 'title', 'desc', 'marker'].includes(tag)) return;
      const style = getComputedStyle(element);
      if (style.display === 'none' || style.visibility === 'hidden') return;
      if (tag === 'text' || tag === 'foreignObject') {
        // Lines and spans are separate words: <br> and <tspan> boundaries are not concatenated.
        const parts = [], walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
        while (walker.nextNode()) if (!walker.currentNode.parentElement.closest('style,title,desc')) parts.push(walker.currentNode.data);
        const joined = parts.join(' ');
        // A stroked copy is the halo of an outlined label; withoutHalos drops it where the label is drawn too.
        const stroked = style.stroke !== 'none' && parseFloat(style.strokeWidth) > 0;
        if (joined.trim()) texts.push({ text: joined, stroked });
        return;
      }
      for (const child of element.children) visit(child);
    };
    visit(root);
    // Mermaid 13 marks drawn model elements with data-ast; older renderers' classes are the fallback (mermaidCounts).
    const counts = engine !== 'mermaid' ? null : {
      marks: [...root.querySelectorAll('[data-ast]')].map(element => element.getAttribute('data-ast')),
      nodeElements: root.querySelectorAll('g.node').length,
      edgeElements: root.querySelectorAll('g.edge, [data-edge="true"]').length,
    };
    // Each edge's line in the SVG's own units, sampled every 2 units, for the crossing count (edgeRoutes).
    // An edge is a group (flowchart, class, ER; state's transitions, usecase's relationships) or, where the drawing has
    // none, its own path (agentflow, requirement). A group's line is its first unfilled path; where none says so (class, ER,
    // state, usecase), its first path that is not a marker and has no fill of its own.
    const edgeNodes = [...root.querySelectorAll('g.edge[data-id], g.transition[data-id], g.relationship[data-id], path.flowchart-link[data-id], path.relationshipLine[data-id]')]
      .filter(element => element.tagName.toLowerCase() === 'g' || !element.closest('g.edge'));
    const lineOf = group => {
      const paths = [...group.querySelectorAll('path')].filter(element => element.getAttribute('d'));
      return paths.find(element => element.getAttribute('fill') === 'none')
        ?? paths.find(element => !element.classList.contains('marker') && !element.getAttribute('fill'));
    };
    const lines = engine !== 'mermaid' ? null : edgeNodes.map(group => {
      const path = group.tagName.toLowerCase() === 'path' ? group : lineOf(group);
      if (!path || !path.getTotalLength) return [];
      const toRoot = root.getScreenCTM()?.inverse().multiply(path.getScreenCTM() ?? root.getScreenCTM());
      const length = path.getTotalLength(), line = [];
      for (let at = 0, n = Math.max(1, Math.ceil(length / 2)); at <= n; at++) {
        const point = path.getPointAtLength(length * at / n), placed = toRoot ? new DOMPoint(point.x, point.y).matrixTransform(toRoot) : point;
        line.push(Math.round(placed.x * 100) / 100, Math.round(placed.y * 100) / 100);
      }
      return [line];
    });
    return { natural: { width, height }, shown, texts, counts, lines };
  }, svg, maxSide, engine);
  if (measured.error) return measured;
  measured.texts = withoutHalos(measured.texts);
  Object.assign(measured, measured.counts ? mermaidCounts(measured.counts) : { nodes: null, edges: null });
  delete measured.counts;
  // Two frames let the drawing settle; a page the browser holds in the background gets no frames at all (rAF is paused
  // there), so a short timer ends the wait instead of the protocol timeout.
  await page.evaluate(() => document.fonts.ready.then(() => new Promise(resolve => {
    requestAnimationFrame(() => requestAnimationFrame(resolve));
    setTimeout(resolve, 250);
  })));
  const png = await page.screenshot({ type: 'png', clip: { x: 0, y: 0, width: measured.shown[0], height: measured.shown[1] } });
  return { ...measured, png: Buffer.from(png) };
}

async function review(entry, page, diagramma, crashes, imageDir) {
  const result = { id: entry.id, key: entry.key, type: entry.type, source: entry.source };
  const mermaid = await renderMermaid(page, entry.source);
  if (mermaid.rejected) return { ...result, status: 'mermaid-rejected', mermaidError: mermaid.rejected };
  if (mermaid.renderError) return { ...result, status: 'mermaid-render-failed', mermaidError: mermaid.renderError };
  const diagnostics = await readFile(path.join(diagramma.outDir, entry.key + '.diagnostics.txt'), 'utf8').catch(() => '');
  if (diagnostics.trim()) result.diagnostics = diagnostics.trim();
  const m = await rasterize(page, mermaid.svg, 'mermaid');
  if (m.error) return { ...result, status: 'mermaid-render-failed', mermaidError: m.error };
  await writeFile(path.join(imageDir, entry.key + '.mermaid.png'), m.png);
  await writeFile(path.join(imageDir, entry.key + '.mermaid.svg'), mermaid.svg);
  result.mermaid = { natural: m.natural, shown: m.shown, nodes: m.nodes, edges: m.edges };
  const mermaidRoutes = m.lines?.length ? edgeRoutes(m.lines) : null;
  if (crashes.has(entry.key)) result.status = 'diagramma-crashed', result.crash = crashes.get(entry.key);
  const svg = await readFile(path.join(diagramma.outDir, entry.key + '.svg'), 'utf8').catch(() => null);
  if (!result.status && svg == null) result.status = 'diagramma-failed';
  if (result.status) return { ...result, mermaidTexts: m.texts, badness: badness(result) };
  const d = await rasterize(page, svg, 'diagramma');
  if (d.error) return { ...result, status: 'raster-failed', diagrammaError: d.error, badness: badness({ status: 'raster-failed' }) };
  await writeFile(path.join(imageDir, entry.key + '.diagramma.png'), d.png);
  await writeFile(path.join(imageDir, entry.key + '.diagramma.svg'), svg);
  const parts = JSON.parse(await readFile(path.join(diagramma.outDir, entry.key + '.parts.json'), 'utf8').catch(() => '[]'));
  const sceneTexts = parts.map(part => part.Text).filter(Boolean);
  result.diagramma = { natural: d.natural, shown: d.shown, ...sceneCounts(parts, entry.type) };
  // The SVG holds every drawn word; the scene adds texts drawn as paths. Words count once per engine either way.
  const text = textPresence(m.texts, foldLegend(d.texts.length ? d.texts : sceneTexts));
  const metrics = {
    status: 'ok',
    text: { ...text, missing: text.missing.slice(0, 40), extra: text.extra.slice(0, 40) },
    aspect: aspectDelta(m.natural, d.natural),
    nodes: countDelta(m.nodes, parts.length ? result.diagramma.nodes : null),
    edges: countDelta(m.edges, parts.length ? result.diagramma.edges : null),
    distance: perceptualDistance(PNG.sync.read(m.png), PNG.sync.read(d.png)),
  };
  // How both drew their edges: crossings and straight edges, where Mermaid marks its edges' lines.
  const routes = mermaidRoutes ? { mermaid: mermaidRoutes, diagramma: edgeRoutes(parts.filter(part => part.Kind === 'Edge').map(part => part.Lines ?? [])) } : null;
  return { ...result, ...metrics, routes, badness: badness(metrics) };
}

const escape = value => String(value).replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
const percent = value => value == null ? '–' : (value * 100).toFixed(0) + '%';

/** The reviewed pairs, by corpus id (visual-reviewed.json). */
const allReviewed = JSON.parse(await readFile(new URL('./visual-reviewed.json', import.meta.url), 'utf8')).reviewed;
const reviewed = new Proxy(allReviewed, { get: (all, id) => (themeName && all[themeName + ':' + id]) || all[id] });

function card(pair, index) {
  const facts = pair.status === 'ok'
    ? `badness ${pair.badness.toFixed(3)} · text recall ${percent(pair.text.recall)} · precision ${percent(pair.text.precision)} · aspect Δ ${pair.aspect == null ? '–' : pair.aspect.toFixed(2)} · nodes ${pair.mermaid.nodes ?? '–'}/${pair.diagramma.nodes} · edges ${pair.mermaid.edges ?? '–'}/${pair.diagramma.edges} · pixel distance ${percent(pair.distance)}${pair.routes ? ` · crossings ${pair.routes.mermaid.crossings}/${pair.routes.diagramma.crossings} · straight edges ${pair.routes.mermaid.straight}/${pair.routes.diagramma.straight}` : ''}`
    : `<b>${escape(pair.status)}</b> · badness ${pair.badness.toFixed(2)}`;
  const missing = pair.text?.missing.length ? `<p class="warn">Missing words: ${escape(pair.text.missing.join(' '))}</p>` : '';
  const extra = pair.text?.extra.length ? `<p>Extra words: ${escape(pair.text.extra.join(' '))}</p>` : '';
  const right = pair.status === 'ok' ? `<img loading="lazy" src="../img/${pair.key}.diagramma.png" alt="Diagramma">`
    : `<pre class="error">${escape(pair.crash ?? pair.diagnostics ?? pair.diagrammaError ?? pair.status)}</pre>`;
  const verdict = reviewed[pair.id];
  const review = verdict ? `<p>Reviewed: <b>${escape(verdict.verdict)}</b> · ${escape(verdict.note)}${verdict.fixedBy ? ` (${escape(verdict.fixedBy)})` : ''}</p>`
    : flagged(pair) ? '<p class="warn"><b>Flagged, not reviewed</b></p>' : '';
  return `<article id="${escape(pair.key)}"><h2>#${index + 1} ${escape(pair.id)} <small>${pair.key}</small></h2><p>${facts}</p>${review}${missing}${extra}`
    + `<div class="pair"><figure><figcaption>Mermaid 13</figcaption><img loading="lazy" src="../img/${pair.key}.mermaid.png" alt="Mermaid 13"></figure>`
    + `<figure><figcaption>Diagramma</figcaption>${right}</figure></div>`
    + (pair.diagnostics && pair.status === 'ok' ? `<details><summary>Diagramma diagnostics</summary><pre>${escape(pair.diagnostics)}</pre></details>` : '')
    + `<details><summary>Source</summary><pre>${escape(pair.source)}</pre></details></article>`;
}

const style = 'body{margin:0;padding:16px;font:14px/1.4 system-ui;background:#f3f5f8;color:#1d2330}article{background:#fff;border:1px solid #d6dce4;border-radius:6px;padding:12px;margin:0 0 16px}h2{font-size:15px;margin:0 0 4px}h2 small{color:#778}.pair{display:grid;grid-template-columns:1fr 1fr;gap:12px}figure{margin:0;min-width:0}figcaption{font-weight:600}img{max-width:100%;border:1px solid #e4e8ee}.warn{color:#a3361b}pre{white-space:pre-wrap;font-size:12px;background:#f7f7f7;padding:6px}.error{background:#fff1d0}table{border-collapse:collapse}td,th{border:1px solid #ccd;padding:3px 8px;text-align:left}';

async function main() {
  const started = Date.now();
  await mkdir(output, { recursive: true });
  if ((await readdir(output)).length) throw new Error(`Output ${output} must be empty or new.`);
  const imageDir = path.join(output, 'img'), work = path.join(output, 'work');
  await mkdir(imageDir, { recursive: true });
  await mkdir(path.join(output, 'sheets'), { recursive: true });
  const { chosen, counts, skipped } = await collect();
  chosen.forEach((entry, index) => { entry.key = 'c' + String(index + 1).padStart(5, '0'); });
  log(`corpus: ${counts.read} read, ${counts.duplicates} duplicates, ${counts.untyped} untyped, ${chosen.length} chosen`, JSON.stringify(skipped));
  const exportStart = Date.now(), diagramma = await exportDiagramma(chosen, work);
  log(`diagramma: exported in ${((Date.now() - exportStart) / 1000).toFixed(0)} s, ${diagramma.crashes.size} crashes`);
  const browser = await openBrowser({ executablePath: browserPath, args: ['--no-sandbox', '--allow-file-access-from-files'] });
  const results = [];
  try {
    let next = 0, done = 0;
    const worker = async () => {
      let page = await openPage(browser);
      while (next < chosen.length) {
        const entry = chosen[next++];
        try { results.push(await review(entry, page, diagramma, diagramma.crashes, imageDir)); }
        catch (error) {
          results.push({ id: entry.id, key: entry.key, type: entry.type, source: entry.source, status: 'raster-failed', diagrammaError: String(error?.message ?? error), badness: badness({ status: 'raster-failed' }) });
          await page.close().catch(() => {});
          page = await openPage(browser);
        }
        if (++done % 50 === 0) log(`${done}/${chosen.length} in ${((Date.now() - started) / 1000).toFixed(0)} s`);
      }
      await page.close();
    };
    await Promise.all(Array.from({ length: jobs }, worker));
  } finally { await browser.close(); }
  await rm(path.join(work), { recursive: true, force: true }).catch(() => {});

  const compared = results.filter(pair => pair.badness != null), ranking = rank(compared);
  const byStatus = {};
  for (const pair of results) byStatus[pair.status] = (byStatus[pair.status] ?? 0) + 1;
  const strip = ({ mermaidTexts, ...rest }) => rest;
  const rows = [];
  for (const [type, list] of Object.entries(ranking)) {
    const sheet = `<!doctype html><meta charset="utf-8"><title>${escape(type)} · visual review</title><style>${style}</style>`
      + `<h1>${escape(type)}: ${list.length} pairs, worst first</h1><p><a href="../index.html">All types</a> · Mermaid 13 left, Diagramma right; both rasterised in the same Chromium.</p>`
      + list.map(card).join('\n');
    await writeFile(path.join(output, 'sheets', type + '.html'), sheet);
    const ok = list.filter(pair => pair.status === 'ok');
    const median = ok.length ? ok.map(pair => pair.badness).sort((a, b) => a - b)[ok.length >> 1] : null;
    rows.push({ type, pairs: list.length, failed: list.length - ok.length, median, worst: list[0] });
  }
  const seconds = (Date.now() - started) / 1000;
  const flaggedPairs = results.filter(flagged), unreviewed = flaggedPairs.filter(pair => !reviewed[pair.id]);
  const reviewCounts = { flagged: flaggedPairs.length, reviewed: flaggedPairs.length - unreviewed.length, unreviewed: unreviewed.map(({ id, type }) => ({ id, type })) };
  // Edge crossings and straight edges per type, Mermaid's and Diagramma's, over the pairs where both are counted.
  const routeTotals = {};
  for (const pair of results) {
    if (!pair.routes) continue;
    const total = routeTotals[pair.type] ??= { pairs: 0, mermaid: { edges: 0, crossings: 0, straight: 0 }, diagramma: { edges: 0, crossings: 0, straight: 0 }, more: 0, fewer: 0 };
    total.pairs++;
    for (const engine of ['mermaid', 'diagramma']) for (const key of ['edges', 'crossings', 'straight']) total[engine][key] += pair.routes[engine][key];
    if (pair.routes.diagramma.crossings > pair.routes.mermaid.crossings) total.more++;
    if (pair.routes.diagramma.crossings < pair.routes.mermaid.crossings) total.fewer++;
  }
  const summary = { output, generatedAt: new Date().toISOString(), seconds, theme: themeName, sources: sourceNames, counts, skipped, byStatus, jobs, availableWidth, review: reviewCounts, routes: routeTotals,
    types: Object.fromEntries(rows.map(row => [row.type, { pairs: row.pairs, failed: row.failed, median: row.median }])) };
  await writeFile(path.join(output, 'summary.json'), JSON.stringify(summary, null, 1));
  await writeFile(path.join(output, 'ranking.json'), JSON.stringify({ ...summary, ranking: Object.fromEntries(Object.entries(ranking).map(([type, list]) => [type, list.map(strip)])),
    notCompared: results.filter(pair => pair.badness == null).map(({ id, type, status, mermaidError }) => ({ id, type, status, mermaidError })) }, null, 1));
  await writeFile(path.join(output, 'index.html'), `<!doctype html><meta charset="utf-8"><title>Visual review</title><style>${style}</style><h1>Mermaid 13 · Diagramma visual review</h1>`
    + `<p>${results.length} cases, ${compared.length} pairs in ${seconds.toFixed(0)} s. Status: ${escape(JSON.stringify(byStatus))}. Flagged: ${reviewCounts.flagged}, ${reviewCounts.unreviewed.length} not reviewed.</p><table><tr><th>Type</th><th>Pairs</th><th>Failed</th><th>Median badness</th><th>Worst</th></tr>`
    + rows.map(row => `<tr><td><a href="sheets/${escape(row.type)}.html">${escape(row.type)}</a></td><td>${row.pairs}</td><td>${row.failed}</td><td>${row.median?.toFixed(3) ?? '–'}</td><td>${escape(row.worst.id)} (${row.worst.badness.toFixed(3)})</td></tr>`).join('')
    + '</table>');
  log(`done: ${results.length} cases, ${compared.length} pairs, ${seconds.toFixed(0)} s; ${JSON.stringify(byStatus)}; flagged ${reviewCounts.flagged}, ${reviewCounts.unreviewed.length} not reviewed`);
  log(`index: ${path.join(output, 'index.html')}`);
}

await main();
