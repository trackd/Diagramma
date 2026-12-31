// Compares the drawn size and the text, fill and stroke colours of every upstream corpus source (the conformance
// corpus and the docs examples) that Mermaid 13 and Diagramma both draw, for the types the layered engine does not lay
// out, and JSON and YAML. Colours are what Chromium computes, over the page's colour, so opacity and mixed colours compare by what is seen.
// Usage: node size-corpus.mjs [--type a,b] [--theme dark, for the sources that name none] [--worst <count>] [--json <file>]
// Needs CHROME_PATH (or google-chrome); DIAGRAMMA_EXPORTER names a built Diagramma.Exporter.dll, else it is built.
import { execFileSync, spawn } from 'node:child_process';
import { mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';
import { docsCorpusPath } from './meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
export const types = ['sequence', 'zenuml', 'gantt', 'pie', 'quadrant', 'xychart', 'radar', 'sankey', 'treemap', 'venn', 'packet',
  'kanban', 'timeline', 'journey', 'mindmap', 'architecture', 'block', 'treeview', 'ishikawa', 'cynefin', 'wardley', 'railroad',
  'eventmodeling', 'c4', 'info', 'json', 'gitgraph'];

// The Exporter's Clock.Now, on the machine's own clock as it reads it: Mermaid draws a gantt's today marker at this time too,
// else a chart in hours has one only when the comparison happens to run within them.
const RealDate = Date, now = new RealDate(2026, 0, 7).getTime();
class PinnedDate extends RealDate {
  constructor(...args) { if (args.length === 0) super(now); else super(...args); }
  static now() { return now; }
}

/** Mermaid's drawing of a source, with the time pinned while it draws. */
async function drawTheirs(source) {
  globalThis.Date = PinnedDate;
  try { return await mermaid.render('p', source); }
  catch (error) { return { svg: null, warnings: [], error: String(error.message).slice(0, 200) }; }
  finally { globalThis.Date = RealDate; }
}

/** Runs in the page: the size of each SVG and its sets of text, fill and stroke colours. */
function measure([list, pages]) {
  const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true }), known = new Map();
  let page = '#fff';
  const seen = (colour, alpha) => {
    if (colour === 'none' || alpha <= 0.001) return null;
    if (colour.startsWith('url')) return 'gradient';
    const key = `${page}|${colour}|${alpha.toFixed(3)}`;
    if (!known.has(key)) {
      canvas.globalAlpha = 1; canvas.fillStyle = '#fff'; canvas.fillRect(0, 0, 1, 1);
      canvas.globalAlpha = 0; canvas.fillStyle = colour; canvas.globalAlpha = 1; canvas.clearRect(0, 0, 1, 1); canvas.fillRect(0, 0, 1, 1);
      const own = canvas.getImageData(0, 0, 1, 1).data[3];
      canvas.globalAlpha = 1; canvas.fillStyle = page; canvas.fillRect(0, 0, 1, 1);
      canvas.globalAlpha = alpha; canvas.fillStyle = colour; canvas.fillRect(0, 0, 1, 1);
      known.set(key, own ? [...canvas.getImageData(0, 0, 1, 1).data.slice(0, 3)].join() : null);
    }
    return known.get(key);
  };
  return list.map((svg, index) => {
    document.body.innerHTML = svg; page = pages[index];
    const root = document.querySelector('svg'), box = root.viewBox.baseVal;
    const sets = { text: new Set(), fill: new Set(), stroke: new Set() };
    const walk = (element, opacity) => {
      if (/^(filter|clipPath|mask|pattern|title|desc|style|linearGradient|radialGradient)$/.test(element.tagName)) return;
      const style = getComputedStyle(element), alpha = opacity * style.opacity;
      if (style.display === 'none' || !alpha) return;
      // A ribbon in a gradient is a wide stroke on one side and an outline on the other.
      const add = (set, colour, value) => { const result = seen(colour, value); if (result) sets[result === 'gradient' ? 'fill' : set].add(result); };
      // Diagramma draws the page as a rectangle, which Mermaid leaves to the host.
      const ground = element.tagName === 'rect' && element.width.baseVal.value >= box.width * 0.98 && element.height.baseVal.value >= box.height * 0.98;
      // Diagramma draws a drop shadow as a shape; Mermaid's is a filter.
      const shadow = style.filter.match(/drop-shadow\((rgba?\([^)]*\))/)?.[1];
      if (shadow) add('fill', shadow, alpha);
      if (style.visibility !== 'hidden' && !ground) {
        const words = [...element.childNodes].some(node => node.nodeType === 3 && node.data.trim());
        if (/^(text|tspan|textPath)$/.test(element.tagName)) { if (words) add('text', style.fill, alpha * style.fillOpacity); }
        else if (element instanceof HTMLElement) { if (words) add('text', style.color, alpha); }
        else if (/^(path|rect|circle|ellipse|polygon|polyline|line)$/.test(element.tagName)) {
          if (element.tagName !== 'line') add('fill', style.fill, alpha * style.fillOpacity);
          if (parseFloat(style.strokeWidth)) add('stroke', style.stroke, alpha * style.strokeOpacity);
        }
      }
      for (const child of element.children) walk(child, alpha);
    };
    walk(root, 1);
    // Each text's rectangle in the drawing's own pixels, to find texts past the canvas and over each other.
    const frame = root.getBoundingClientRect(), scale = box.width / frame.width || 1;
    const texts = [...root.querySelectorAll('text')].filter(element => element.textContent.trim() && getComputedStyle(element).visibility !== 'hidden' && +getComputedStyle(element).opacity).map(element => {
      const at = element.getBoundingClientRect();
      return { text: element.textContent.trim().slice(0, 40), x0: (at.left - frame.left) * scale, y0: (at.top - frame.top) * scale, x1: (at.right - frame.left) * scale, y1: (at.bottom - frame.top) * scale };
    }).filter(at => at.x1 > at.x0);
    const outside = texts.filter(at => at.x0 < -2 || at.y0 < -3 || at.x1 > box.width + 2 || at.y1 > box.height + 3).map(at => at.text), over = [];
    for (const [i, a] of texts.entries()) for (const b of texts.slice(i + 1)) {
      const wide = Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0), high = Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0);
      if (wide > 4 && high > 0.4 * Math.min(a.y1 - a.y0, b.y1 - b.y0) && a.text !== b.text) over.push(`${a.text} | ${b.text}`);
    }
    return { outside, over, size: [box.width, box.height], ...Object.fromEntries(Object.entries(sets).map(([name, set]) => [name, [...set].sort()])) };
  });
}

/**
 * Runs in the page: marks that one of two drawings of one size has and the other lacks. A mark is where the colour changes; it is lacking
 * when the other has no such place within `reach` px. Returns `[theirs only, ours only]`, each the boxes of connected marks 10 px long or more.
 */
async function lackingMarks(pairs, reach) {
  const draw = async (svg, width, height) => {
    const image = new Image(); image.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg.replace(/<svg /, `<svg data-w="" `).replace(/(<svg [^>]*?)\swidth="[^"]*"/, '$1').replace(/(<svg [^>]*?)\sheight="[^"]*"/, '$1').replace(/<svg /, `<svg width="${width}" height="${height}" `));
    await image.decode();
    const canvas = new OffscreenCanvas(width, height), context = canvas.getContext('2d', { willReadFrequently: true });
    context.fillStyle = '#fff'; context.fillRect(0, 0, width, height); context.drawImage(image, 0, 0, width, height);
    const data = context.getImageData(0, 0, width, height).data, marks = new Uint8Array(width * height);
    for (let y = 1, i = width; y < height; y++) for (let x = 0; x < width; x++, i++) {
      if (!x) continue;
      const at = 4 * i, far = other => Math.abs(data[at] - data[other]) + Math.abs(data[at + 1] - data[other + 1]) + Math.abs(data[at + 2] - data[other + 2]);
      if (far(at - 4) > 40 || far(at - 4 * width) > 40) marks[i] = 1;
    }
    return marks;
  };
  const spread = (marks, width, height) => {
    const across = new Uint8Array(marks.length), out = new Uint8Array(marks.length);
    for (let y = 0; y < height; y++) for (let x = 0, last = -1e9; x < width + reach; x++) { if (x < width && marks[y * width + x]) last = x; if (x >= reach && x - last <= 2 * reach) across[y * width + x - reach] = 1; }
    for (let x = 0; x < width; x++) for (let y = 0, last = -1e9; y < height + reach; y++) { if (y < height && across[y * width + x]) last = y; if (y >= reach && y - last <= 2 * reach) out[(y - reach) * width + x] = 1; }
    return out;
  };
  const boxes = (marks, other, width, height) => {
    const left = marks.map((mark, i) => mark && !other[i] ? 1 : 0), found = [], open = [];
    for (let start = 0; start < left.length; start++) if (left[start]) {
      let x0 = width, x1 = 0, y0 = height, y1 = 0; open.push(start); left[start] = 0;
      while (open.length) {
        const i = open.pop(), x = i % width, y = (i - x) / width; x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y);
        for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) { const near = i + dy * width + dx; if (left[near] && x + dx >= 0 && x + dx < width) { left[near] = 0; open.push(near); } }
      }
      if (x1 - x0 >= 9 || y1 - y0 >= 9) found.push([x0, y0, x1 + 1, y1 + 1]);
    }
    return found.sort((a, b) => b[2] - b[0] + b[3] - b[1] - (a[2] - a[0] + a[3] - a[1]));
  };
  const results = [];
  for (const { theirs, ours, size } of pairs) {
    const width = Math.ceil(size[0]), height = Math.ceil(size[1]);
    if (width * height > 3e7) { results.push([[], []]); continue; }
    const first = await draw(theirs, width, height), second = await draw(ours, width, height);
    results.push([boxes(first, spread(second, width, height), width, height), boxes(second, spread(first, width, height), width, height)]);
  }
  return results;
}

const near = (first, second) => first === second
  || (first !== 'gradient' && second !== 'gradient' && first.split(',').every((part, index) => Math.abs(part - second.split(',')[index]) <= 3));
/** The colours of one set the other lacks, three steps per channel apart at most. */
export const lacking = (first, second) => first.filter(colour => !second.some(other => near(colour, other)));

/** Same within 1 px, within 5 % on both sides, or worse; `off` is the larger side's relative difference. */
export function grade([width, height], [otherWidth, otherHeight]) {
  const x = Math.abs(width - otherWidth), y = Math.abs(height - otherHeight), off = Math.max(x / width, y / height);
  return { off, grade: x <= 1 && y <= 1 ? 'same' : off <= 0.05 ? 'close' : 'worse' };
}

/** Both drawings of each case and Diagramma's diagnostics, whether or not both draw it: `ours` and `theirs` are `{ svg }`, theirs with `warnings` or `error`. */
async function drawEach(cases) {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-size-'));
  try {
    const input = path.join(directory, 'in'), output = path.join(directory, 'out');
    await mkdir(input);
    await Promise.all(cases.map(({ source }, index) => writeFile(path.join(input, `${index}.mmd`), source)));
    let exporter = process.env.DIAGRAMMA_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '--verbosity', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
    }
    // Diagramma draws in its own process while Mermaid draws here.
    const exported = new Promise(done => spawn('dotnet', [exporter, input, output], { stdio: 'ignore' }).on('error', done).on('close', done)), theirs = [];
    for (const [index, entry] of cases.entries()) {
      theirs.push(await drawTheirs(entry.source));
      if (index % 100 === 0) await new Promise(setImmediate);
    }
    await exported;
    const read = name => readFile(path.join(output, name), 'utf8').catch(() => null), drawn = [];
    for (const [index, entry] of cases.entries()) {
      const svg = await read(`${index}.svg`), diagnostics = await read(`${index}.diagnostics.txt`);
      drawn.push({ ...entry, ours: { svg }, theirs: theirs[index], diagnostics: diagnostics ?? 'Error: Crash' });
    }
    return drawn;
  } finally { await rm(directory, { recursive: true, force: true }); }
}

const drawBoth = async cases => (await drawEach(cases)).filter(entry => entry.ours.svg && entry.theirs.svg).map(({ ours, theirs, diagnostics, ...entry }) => ({ ...entry, theirs: theirs.svg, ours: ours.svg }));

/** The page a drawing stands on, for both sides: Diagramma draws it as its first rectangle. */
const pageOf = svg => /<rect width="100%" height="100%" fill="(#[0-9a-f]{6})"/.exec(svg ?? '')?.[1] ?? '#fff';

/** `theme: auto` asks the browser for its colour scheme, which is the machine's: a page is light on every one. */
const lightPage = page => page.emulateMediaFeatures([{ name: 'prefers-color-scheme', value: 'light' }]);

/** `drawEach` with what a page function of the caller finds in each drawing and, unless `sizes` is false, what `measure` does. Equal drawings are looked at once. */
export async function measureEach(cases, more, { sizes: measured = true } = {}) {
  const drawn = await drawEach(cases), sides = drawn.flatMap(entry => [entry.theirs, entry.ours].map(side => Object.assign(side, { page: pageOf(entry.ours.svg) }))).filter(side => side.svg);
  const browser = await openBrowser({ args: ['--no-sandbox'] });
  try {
    const page = await browser.newPage(); await lightPage(page);
    const alike = [...Map.groupBy(sides, side => measured ? `${side.page} ${side.svg}` : side.svg).values()];
    for (let at = 0; at < alike.length; at += 200) {
      const part = alike.slice(at, at + 200), list = part.map(([side]) => side.svg), sizes = measured ? await page.evaluate(measure, [list, part.map(([side]) => side.page)]) : [], others = await page.evaluate(more, list);
      part.forEach((group, index) => { for (const side of group) Object.assign(side, sizes[index], others[index]); });
    }
  } finally { await browser.close(); }
  return drawn;
}

/** The source in a theme, after its front matter; null where it names a theme or a colour of its own. */
const themed = (entry, theme) => /theme|init\s*:/i.test(entry.source) ? null
  : { ...entry, source: entry.source.replace(/^(?:\s*---\r?\n[\s\S]*?\n---[ \t]*\r?\n)?/, head => `${head}%%{init: {"theme":"${theme}"}}%%\n`) };

export async function run(only = types, theme) {
  const read = async file => JSON.parse(await readFile(file, 'utf8')).cases;
  const cases = (await read(path.join(path.dirname(docsCorpusPath), 'mermaid13-corpus.json'))).concat(await read(docsCorpusPath))
    .filter(entry => entry.accepted !== false && entry.rendered !== false && only.includes(entry.module));
  return compareDrawn(theme ? cases.map(entry => themed(entry, theme)).filter(entry => entry) : cases);
}

/** Sizes and colours of the cases both draw; with `marks` also what only one of two drawings of one size shows. */
export async function compareDrawn(cases, { marks = false } = {}) {
  const pairs = await drawBoth(cases);
  const browser = await openBrowser({ args: ['--no-sandbox'] });
  try {
    const page = await browser.newPage(), results = []; await lightPage(page);
    for (let at = 0; at < pairs.length; at += 100) {
      const part = pairs.slice(at, at + 100), sizes = await page.evaluate(measure, [part.flatMap(pair => [pair.theirs, pair.ours]), part.flatMap(pair => [pageOf(pair.ours), pageOf(pair.ours)])]);
      part.forEach(({ id, module, source }, index) => {
        const [theirs, ours] = [sizes[2 * index], sizes[2 * index + 1]], colours = {};
        for (const set of ['text', 'fill', 'stroke']) {
          const missing = lacking(theirs[set], ours[set]), extra = lacking(ours[set], theirs[set]);
          if (missing.length || extra.length) colours[set] = { missing, extra };
        }
        results.push({ id, module, source, theirs: theirs.size, ours: ours.size, ...grade(theirs.size, ours.size), colours,
          outside: theirs.outside.length ? [] : ours.outside, over: theirs.over.length < ours.over.length ? ours.over : [], outsideTheirs: theirs.outside, overTheirs: theirs.over });
      });
      if (marks) {
        const same = results.slice(at).map((result, index) => ({ result, theirs: part[index].theirs, ours: part[index].ours, size: result.theirs })).filter(({ result }) => result.grade === 'same');
        for (let i = 0; i < same.length; i += 20) {
          const group = same.slice(i, i + 20);
          (await page.evaluate(lackingMarks, group.map(({ theirs, ours, size }) => ({ theirs, ours, size })), 4)).forEach(([lost, added], index) => Object.assign(group[index].result, { lost, added }));
        }
      }
    }
    return results;
  } finally { await browser.close(); }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const option = name => process.argv.includes(name) ? process.argv[process.argv.indexOf(name) + 1] : undefined;
  const results = await run(option('--type')?.split(','), option('--theme'));
  const row = (name, list) => {
    const count = grade => list.filter(entry => entry.grade === grade).length;
    return [name, list.length, count('same'), count('close'), count('worse'), list.filter(entry => !Object.keys(entry.colours).length).length];
  };
  const rows = types.map(type => row(type, results.filter(entry => entry.module === type))).filter(entry => entry[1]);
  console.log('| type | compared | same within 1 px | within 5 % | worse | colours equal |\n|---|---|---|---|---|---|');
  for (const entry of [...rows, row('all', results)]) console.log(`| ${entry.join(' | ')} |`);
  const size = entry => entry.map(value => Math.round(value * 10) / 10).join(' x ');
  for (const entry of results.toSorted((first, second) => second.off - first.off).slice(0, Number(option('--worst') ?? 10)))
    console.log(`${entry.id}: ${size(entry.theirs)} drawn ${size(entry.ours)} (${Math.round(entry.off * 100)} %)`);
  if (option('--json')) await writeFile(option('--json'), JSON.stringify(results));
}
