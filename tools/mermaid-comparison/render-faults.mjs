// Looks for text a reader cannot read in the SVG of every upstream corpus and docs source both sides accept, at the
// available widths 300, 600, 1,200 and none, in the light and the dark theme: text outside the canvas or cut by a clip,
// over other text, over a line, wider than its box, covered, too small, and text or lines too faint (render-rules.mjs
// has the rules). A fault Mermaid 13.0.0 has too, drawn without a width by the same rules, is told apart.
// Known faults are pinned with a reason in render-faults-baseline.json; a new one exits with 1.
//   node render-faults.mjs [--type a,b] [--kind outside,over-text] [--list 20] [--json faults.json] [--cases cases.json] [--write]
// Needs CHROME_PATH (or google-chrome), which measures the text; DIAGRAMMA_EXPORTER names a built Diagramma.Exporter.dll, else it is built.
import { execFileSync } from 'node:child_process';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';
import { docsCorpusPath } from './meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
export const widths = [0, 300, 600, 1200];
export const themes = { light: 'default', dark: 'dark' };

/** Runs in the page: an SVG as the drawing render-rules.mjs reads. */
function readDrawing(svg, pageColour) {
  const host = document.getElementById('host');
  host.innerHTML = svg;
  const root = host.querySelector('svg'), view = root.viewBox.baseVal;
  root.style.cssText += `;display:block;max-width:none;width:${view.width}px;height:${view.height}px`;
  const frame = root.getBoundingClientRect(), items = [];
  const colour = value => {
    if (!value || value === 'none') return null;
    const gradient = value.match(/^url\("?#([^")]+)/);
    if (gradient) {
      const stops = [...document.getElementById(gradient[1])?.querySelectorAll('stop') ?? []].map(stop => { const style = getComputedStyle(stop), seen = colour(style.stopColor); return seen && [...seen.slice(0, 3), seen[3] * style.stopOpacity]; }).filter(Boolean);
      return stops.length ? [0, 1, 2, 3].map(i => stops.reduce((sum, stop) => sum + stop[i], 0) / stops.length) : null;
    }
    const numbers = value.match(/-?[\d.]+(?:e-?\d+)?/g)?.map(Number);
    if (!numbers || numbers.length < 3) return null;
    const unit = value.startsWith('color(') ? 255 : 1;
    return [...numbers.slice(0, 3).map(part => Math.min(255, Math.max(0, part * unit))), numbers[3] ?? 1];
  };
  const matrix = element => { const m = element.getScreenCTM(); return m && [m.a, m.b, m.c, m.d, m.e - frame.left, m.f - frame.top]; };
  const map = ([a, b, c, d, e, f], x, y) => [a * x + c * y + e, b * x + d * y + f];
  const number = (element, name) => element[name].baseVal.value;
  const lines = element => {
    switch (element.tagName) {
      case 'path': return flatten(element.getAttribute('d') ?? '');
      case 'line': return [{ points: ['x1', 'y1', 'x2', 'y2'].map(name => number(element, name)), closed: false }];
      case 'polyline': case 'polygon': return [{ points: [...element.points].flatMap(point => [point.x, point.y]), closed: element.tagName === 'polygon' }];
      case 'circle': case 'ellipse': {
        const cx = number(element, 'cx'), cy = number(element, 'cy'), circle = element.tagName === 'circle';
        const rx = number(element, circle ? 'r' : 'rx'), ry = number(element, circle ? 'r' : 'ry');
        return [{ points: Array.from({ length: 48 }, (_, i) => [cx + rx * Math.cos(i * Math.PI / 24), cy + ry * Math.sin(i * Math.PI / 24)]).flat(), closed: true }];
      }
      case 'rect': case 'image': {
        const x = number(element, 'x'), y = number(element, 'y'), w = number(element, 'width'), h = number(element, 'height');
        const r = element.tagName === 'rect' ? Math.min(w / 2, h / 2, Math.max(number(element, 'rx'), number(element, 'ry'))) : 0;
        return r < 0.5 ? [{ points: [x, y, x + w, y, x + w, y + h, x, y + h], closed: true }]
          : flatten(`M${x + r},${y}H${x + w - r}A${r},${r} 0 0 1 ${x + w},${y + r}V${y + h - r}A${r},${r} 0 0 1 ${x + w - r},${y + h}H${x + r}A${r},${r} 0 0 1 ${x},${y + h - r}V${y + r}A${r},${r} 0 0 1 ${x + r},${y}Z`);
      }
      default: return [];
    }
  };
  let owner = 0;
  const clusters = new Intl.Segmenter('en');
  // The ink of letters above and below the baseline, in ems, of the sans face both sides draw with.
  const ink = text => /[^\x20-\x7e\xa0-\u024f\u0370-\u052f\u2010-\u2027]/.test(text) ? [0.84, 0.12]
    : [/[^acegm-su-z .,:;_~\-+=<>·…]/.test(text) ? 0.72 : /[^ .,_\-…]/.test(text) ? 0.53 : 0.35, /[gjpqyQ,;()[\]{}|$@_/\\]/.test(text) ? 0.21 : 0.01];
  // How much wider than 13.0.0's and our tables this machine draws the emoji (1 em there), box characters and symbols (0.489 em) of a text, whose
  // glyphs come from a font of the system: 22 px on Windows for an emoji of 16. No other character counts.
  const loose = (part, content, em) => {
    let sum = 0;
    if (/[\u2300-\u259f\u2600-\u27bf\u2b00-\u2bff]|[\ud83c-\ud83e]/.test(content)) for (const { segment, index } of clusters.segment(content)) {
      const wide = /\p{Emoji_Presentation}|\p{Extended_Pictographic}\ufe0f/u.test(segment);
      if (wide || /^[\u2300-\u259f\u2600-\u27bf\u2b00-\u2bff]/.test(segment)) sum += Math.max(0, part.getSubStringLength(index, segment.length) - em * (wide ? 1 : 0.489));
    }
    return sum;
  };
  const runs = (element, alpha, clip) => {
    const mine = ++owner;
    const leaf = part => {
      const own = [...part.childNodes].some(node => node.nodeType === 3 && node.data.trim());
      if (own) {
        const style = getComputedStyle(part), fill = colour(style.fill), content = part.textContent, count = part.getNumberOfChars();
        const stroke = parseFloat(style.strokeWidth) > 1 ? colour(style.stroke) : null;
        if (!count || style.visibility === 'hidden') return;
        let last = count - 1, first = 0;
        // Blanks at the ends paint nothing.
        while (last > first && part.getSubStringLength(last, 1) < 0.01) last--;
        const m = matrix(part), start = part.getStartPositionOfChar(first), end = part.getEndPositionOfChar(last);
        // Chromium gives a character's place without the shift of dominant-baseline, but its box with it; the ascent is 0.81 of the box.
        const box = style.dominantBaseline === 'auto' ? null : part.getExtentOfChar(first), shift = box ? box.y + 0.81 * box.height - start.y : 0;
        const [x, y] = map(m, start.x, start.y + shift), [x1, y1] = map(m, end.x, end.y + shift), length = Math.hypot(x1 - x, y1 - y);
        if (length < 0.01) return;
        const size = parseFloat(style.fontSize) * Math.hypot(m[2], m[3]), [up, down] = ink(content.trim());
        items.push({ kind: 'text', text: content.trim().replace(/\s+/g, ' '), owner: mine, x, y, ux: (x1 - x) / length, uy: (y1 - y) / length, length,
          up: up * size, down: down * size, size, loose: loose(part, content, parseFloat(style.fontSize)) * Math.hypot(m[0], m[1]), fill: fill ? fill.slice(0, 3) : [0, 0, 0], alpha: fill ? alpha * style.fillOpacity * fill[3] : 0,
          halo: stroke && stroke[3] > 0.5 ? stroke.slice(0, 3) : undefined, clip });
      } else for (const child of part.children) if (/^(tspan|a|textPath)$/.test(child.tagName)) leaf(child);
    };
    leaf(element);
  };
  const walk = (element, opacity, clip) => {
    if (/^(defs|filter|clipPath|mask|pattern|marker|symbol|title|desc|style|metadata|linearGradient|radialGradient)$/.test(element.tagName)) return;
    const style = getComputedStyle(element), alpha = opacity * style.opacity;
    if (style.display === 'none' || !(alpha > 0.001)) return;
    const cut = style.clipPath.match(/^url\("?#([^")]+)/);
    if (cut) {
      const box = document.getElementById(cut[1])?.getBBox?.(), m = matrix(element);
      if (box && m) {
        const [x0, y0] = map(m, box.x, box.y), [x1, y1] = map(m, box.x + box.width, box.y + box.height);
        const own = [Math.min(x0, x1), Math.min(y0, y1), Math.max(x0, x1), Math.max(y0, y1)];
        clip = clip ? [Math.max(clip[0], own[0]), Math.max(clip[1], own[1]), Math.min(clip[2], own[2]), Math.min(clip[3], own[3])] : own;
      }
    }
    if (element.tagName === 'text') { runs(element, alpha, clip); return; }
    if (/^(path|line|polyline|polygon|circle|ellipse|rect|image)$/.test(element.tagName) && style.visibility !== 'hidden') {
      const m = matrix(element), fill = element.tagName === 'line' ? null : colour(style.fill), stroke = colour(style.stroke), image = element.tagName === 'image';
      const shape = { kind: 'shape', evenodd: style.fillRule === 'evenodd', multiply: style.mixBlendMode === 'multiply', image, fill: fill?.slice(0, 3), fillAlpha: image ? 1 : fill ? alpha * style.fillOpacity * fill[3] : 0,
        stroke: stroke?.slice(0, 3), strokeAlpha: stroke && !image ? alpha * style.strokeOpacity * stroke[3] : 0, strokeWidth: parseFloat(style.strokeWidth) * Math.sqrt(Math.abs(m[0] * m[3] - m[1] * m[2])) };
      if (shape.fillAlpha > 0.02 || shape.strokeAlpha > 0.02 && shape.strokeWidth > 0) {
        shape.lines = lines(element).filter(line => line.points.length > 2);
        for (const line of shape.lines)
          for (let i = 0; i < line.points.length; i += 2) [line.points[i], line.points[i + 1]] = map(m, line.points[i], line.points[i + 1]);
        if (shape.lines.length) items.push(shape);
      }
    }
    for (const child of element.children) walk(child, alpha, clip);
  };
  walk(root, 1, null);
  // Diagramma paints the page as its first rectangle; Mermaid leaves it to the host.
  const first = items[0]?.kind === 'shape' && items[0].fillAlpha > 0.99 && items[0].lines[0].points;
  if (first && first[0] <= 0 && first[1] <= 0 && first[4] >= view.width && first[5] >= view.height) pageColour = items.shift().fill;
  return { width: view.width, height: view.height, page: pageColour, items };
}

/** A path's outline as straight pieces. Runs in the page too. */
export function flatten(d) {
  const result = [], tokens = d.match(/[a-z]|[-+]?(?:\d+\.?\d*|\.\d+)(?:e[-+]?\d+)?/gi) ?? [];
  let line = null, x = 0, y = 0, sx = 0, sy = 0, cx = 0, cy = 0, command = '', previous = '', i = 0;
  const next = () => Number(tokens[i++]);
  const to = (nx, ny) => { if (!line) result.push(line = { points: [x, y], closed: false }); line.points.push(nx, ny); x = nx; y = ny; };
  const cubic = (x1, y1, x2, y2, x3, y3) => {
    const x0 = x, y0 = y, steps = Math.min(24, Math.max(2, Math.ceil((Math.hypot(x1 - x0, y1 - y0) + Math.hypot(x2 - x1, y2 - y1) + Math.hypot(x3 - x2, y3 - y2)) / 6)));
    for (let n = 1; n <= steps; n++) {
      const t = n / steps, u = 1 - t;
      to(u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3, u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3);
    }
  };
  const arc = (rx, ry, turn, large, sweep, nx, ny) => {
    const x0 = x, y0 = y, cos = Math.cos(turn * Math.PI / 180), sin = Math.sin(turn * Math.PI / 180);
    const px = (cos * (x0 - nx) + sin * (y0 - ny)) / 2, py = (cos * (y0 - ny) - sin * (x0 - nx)) / 2;
    if (!rx || !ry || !px && !py) return to(nx, ny);
    const grow = Math.max(1, Math.sqrt(px * px / rx / rx + py * py / ry / ry));
    rx *= grow; ry *= grow;
    const rest = Math.max(0, (rx * rx * ry * ry - rx * rx * py * py - ry * ry * px * px) / (rx * rx * py * py + ry * ry * px * px));
    const k = (large === sweep ? -1 : 1) * Math.sqrt(rest), qx = k * rx * py / ry, qy = -k * ry * px / rx;
    const mx = cos * qx - sin * qy + (x0 + nx) / 2, my = sin * qx + cos * qy + (y0 + ny) / 2;
    const from = Math.atan2((py - qy) / ry, (px - qx) / rx);
    let by = Math.atan2((-py - qy) / ry, (-px - qx) / rx) - from;
    if (sweep && by < 0) by += 2 * Math.PI; else if (!sweep && by > 0) by -= 2 * Math.PI;
    const steps = Math.max(2, Math.ceil(Math.abs(by) / 0.2));
    for (let n = 1; n < steps; n++) {
      const angle = from + by * n / steps, ex = rx * Math.cos(angle), ey = ry * Math.sin(angle);
      to(mx + cos * ex - sin * ey, my + sin * ex + cos * ey);
    }
    to(nx, ny);
  };
  while (i < tokens.length) {
    if (/[a-z]/i.test(tokens[i])) command = tokens[i++];
    const upper = command.toUpperCase(), dx = command === upper ? 0 : x, dy = command === upper ? 0 : y;
    if (upper === 'M') { x = next() + dx; y = next() + dy; sx = x; sy = y; line = null; command = command === 'M' ? 'L' : 'l'; }
    else if (upper === 'L') to(next() + dx, next() + dy);
    else if (upper === 'H') to(next() + dx, y);
    else if (upper === 'V') to(x, next() + dy);
    else if (upper === 'C' || upper === 'S') {
      const [x1, y1] = upper === 'C' ? [next() + dx, next() + dy] : /[CS]/.test(previous) ? [2 * x - cx, 2 * y - cy] : [x, y];
      const x2 = next() + dx, y2 = next() + dy;
      cubic(x1, y1, x2, y2, next() + dx, next() + dy);
      cx = x2; cy = y2;
    } else if (upper === 'Q' || upper === 'T') {
      const [x1, y1] = upper === 'Q' ? [next() + dx, next() + dy] : /[QT]/.test(previous) ? [2 * x - cx, 2 * y - cy] : [x, y];
      const nx = next() + dx, ny = next() + dy;
      cubic(x + (x1 - x) * 2 / 3, y + (y1 - y) * 2 / 3, nx + (x1 - nx) * 2 / 3, ny + (y1 - ny) * 2 / 3, nx, ny);
      cx = x1; cy = y1;
    } else if (upper === 'A') arc(Math.abs(next()), Math.abs(next()), next(), next() !== 0, next() !== 0, next() + dx, next() + dy);
    else if (upper === 'Z') { if (line) line.closed = true; line = null; x = sx; y = sy; }
    else break;
    previous = upper;
  }
  return result;
}

const PAGES = { light: [255, 255, 255], dark: [0x13, 0x14, 0x1f] };

/** Pages that measure SVGs: `check([{ svg, theme }])` gives each one's faults. */
export async function openCheckers(count = 3) {
  const rules = (await readFile(path.join(here, 'render-rules.mjs'), 'utf8')).replace(/^export /gm, '');
  const browser = await openBrowser({ args: ['--no-sandbox', '--disable-features=IsolateOrigins'] });
  const pages = [];
  for (let i = 0; i < count; i++) {
    const page = await browser.newPage();
    // With `theme: auto` 13.0.0 asks the browser, and a machine may answer dark.
    await page.emulateMediaFeatures([{ name: 'prefers-color-scheme', value: 'light' }]);
    await page.setContent('<!DOCTYPE html><body style="margin:0"><div id="host"></div></body>');
    await page.addScriptTag({ content: `${rules}\n${flatten}\n${readDrawing}\nwindow.checkAll = list => list.map(({ svg, page, near }) => { try { const drawing = readDrawing(svg, page); return { size: [drawing.width, drawing.height], page: drawing.page, found: faults(drawing, near) }; } catch (error) { return { error: String(error.stack) }; } });` });
    pages.push(page);
  }
  const check = async drawings => {
    const result = new Array(drawings.length);
    let next = 0;
    await Promise.all(pages.map(async page => {
      while (next < drawings.length) {
        const from = next, part = drawings.slice(from, next += 60);
        (await page.evaluate(list => window.checkAll(list), part.map(({ svg, theme, page, near }) => ({ svg, near, page: page ?? PAGES[theme] })))).forEach((entry, i) => {
          if (entry.error) throw new Error(entry.error);
          result[from + i] = entry;
        });
      }
    }));
    return result;
  };
  return { check, close: () => browser.close() };
}

export async function corpusCases() {
  const cases = [];
  for (const file of [path.join(path.dirname(docsCorpusPath), 'mermaid13-corpus.json'), docsCorpusPath])
    cases.push(...JSON.parse(await readFile(file, 'utf8')).cases.filter(entry => entry.accepted !== false && entry.rendered !== false));
  return cases;
}

/** Our drawings of the cases: [{ n, theme, widths, svg }]. */
export async function draw(cases, at = widths) {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-faults-'));
  try {
    const input = path.join(directory, 'cases.json'), output = path.join(directory, 'drawings.jsonl');
    await writeFile(input, JSON.stringify(cases));
    let exporter = process.env.DIAGRAMMA_EXPORTER ?? process.env.DIAGRAMMA_SVG_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '--verbosity', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
    }
    execFileSync('dotnet', [exporter, '--width-cases', input, output, at.join(), '3'], { stdio: 'inherit' });
    return (await readFile(output, 'utf8')).split('\n').filter(Boolean).map(line => JSON.parse(line));
  } finally { await rm(directory, { recursive: true, force: true }); }
}

const near = (first, second) => [1, 3, 5].every(at => Math.abs(parseInt(first.slice(at, at + 2), 16) - parseInt(second.slice(at, at + 2), 16)) <= 4);

const bare = text => text.replace(/\s+/g, '');

/** The fault under another text of the same meaning: Mermaid 13.0.0 writes `save(a,b)`, has the guillemets of `«create»` as texts of their own, and counts on where Diagramma starts at `autonumber 0`. */
const alike = fault => `${fault.kind} ${bare(fault.text || '').replace(/[«»]/g, '').replace(/^\d+$/, '#') || fault.colours?.join()}`;

/** One fault whatever its size: what a baseline and the comparison with 13.0.0 know it by. */
export const keyOf = fault => `${fault.kind}: ${fault.text || fault.colours?.join(' on ') || ''}`;

/**
 * The faults of the cases, each with the themes and widths it shows at and `shared` when Mermaid 13.0.0 has it too:
 * [{ id, module, source, faults: [{ kind, text, ..., at: ['light 0', ...], shared }] }], only cases with a fault.
 */
export async function run(cases, { at = widths, compare = true } = {}) {
  const drawings = await draw(cases, at), checkers = await openCheckers();
  try {
    const crashed = drawings.filter(drawing => drawing.crash);
    if (crashed.length) throw new Error(`${crashed.length} crashed: ${cases[crashed[0].n].id}: ${crashed[0].crash}`);
    const checked = await checkers.check(drawings), found = new Map(), papers = new Map();
    drawings.forEach((drawing, i) => {
      papers.set(`${drawing.n} ${drawing.theme}`, checked[i].page);
      for (const fault of checked[i].found.filter(fault => !fault.border)) {
        const entry = found.get(drawing.n) ?? found.set(drawing.n, new Map()).get(drawing.n), key = keyOf(fault);
        const known = entry.get(key) ?? entry.set(key, { ...fault, where: [] }).get(key);
        known.where.push(...drawing.widths.map(width => `${drawing.theme} ${width}`));
      }
    });
    if (compare) {
      const theirs = [];
      for (const [theme, name] of Object.entries(themes)) {
        mermaid.initialize({ theme: name });
        for (const n of found.keys()) {
          const svg = await mermaid.render('p', cases[n].source).then(result => result.svg, () => null);
          if (svg) theirs.push({ n, theme, svg, near: true, page: papers.get(`${n} ${theme}`) });
        }
      }
      mermaid.initialize({ theme: 'default' });
      (await checkers.check(theirs)).forEach((result, i) => {
        for (const fault of result.found) {
          const ours = found.get(theirs[i].n), same = ours.get(keyOf(fault));
          if (same) same.shared = true;
          if (fault.text) for (const other of ours.values()) if (alike(other) === alike(fault)) other.shared = true;
          // A label Diagramma wraps for a width is several texts: a line of it on a line, as the tail of a letter on its own arrow, is the same fault.
          if (fault.kind === 'over-line') for (const other of ours.values()) if (other.kind === fault.kind && other.shape === fault.shape && other.text.length > 3 && bare(fault.text).includes(bare(other.text))) other.shared = true;
          // A label Diagramma wraps for a width is another text in the same colours.
          if (fault.colours) for (const other of ours.values()) if (other.kind === fault.kind && other.colours.every((colour, at) => near(colour, fault.colours[at]))) other.shared = true;
          (ours.theirs ??= new Set()).add(fault.kind);
        }
      });
    }
    const results = [...found].toSorted((a, b) => a[0] - b[0]).map(([n, entry]) => ({ id: cases[n].id, module: cases[n].module, source: cases[n].source,
      faults: [...entry.values()].map(fault => ({ ...fault, shared: fault.shared ?? false, kindShared: entry.theirs?.has(fault.kind) ?? false })) }));
    return { drawn: new Set(drawings.map(drawing => drawing.n)).size, drawings: drawings.length, results };
  } finally { await checkers.close(); }
}

export const baselinePath = path.join(here, 'render-faults-baseline.json');

/** The width a fault first shows at, narrowest last: 0 is none. */
const widest = where => [0, 1200, 600, 300].find(width => where.some(at => at.endsWith(` ${width}`)));

/** The faults of `results` as the baseline records them: { id: { key: 'none' | '1200' | '600' | '300' } }. */
export function recorded(results) {
  const cases = {};
  for (const { id, faults } of results)
    cases[id] = Object.fromEntries(faults.map(fault => [keyOf(fault), widest(fault.where) || 'none']).sort(([a], [b]) => a < b ? -1 : 1));
  return cases;
}

/** What the baseline does not hold: a fault it lacks, or one that shows at a wider page than it says. */
export function news(results, baseline) {
  const order = ['300', '600', '1200', 'none'], found = [];
  for (const [id, faults] of Object.entries(recorded(results)))
    for (const [key, at] of Object.entries(faults)) {
      const known = baseline.cases[id]?.faults[key];
      if (known === undefined || order.indexOf(String(at)) > order.indexOf(String(known))) found.push(`${id}: ${key} (${at === 'none' ? 'no width' : `at ${at} px`})`);
    }
  return found;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const option = name => process.argv.includes(name) ? process.argv[process.argv.indexOf(name) + 1] : undefined;
  const only = option('--type')?.split(','), kinds = option('--kind')?.split(',');
  const cases = option('--cases') ? JSON.parse(await readFile(option('--cases'), 'utf8')) : (await corpusCases()).filter(entry => !only || only.includes(entry.module));
  const { drawn, drawings, results } = await run(cases), rows = new Map();
  for (const entry of results)
    for (const fault of entry.faults) {
      if (kinds && !kinds.includes(fault.kind)) continue;
      const key = `${entry.module} | ${fault.kind}`, row = rows.get(key) ?? rows.set(key, { own: new Set(), shared: new Set() }).get(key);
      row[fault.shared ? 'shared' : 'own'].add(entry.id);
    }
  console.log(`${drawn} of ${cases.length} sources, ${drawings} different drawings, ${results.length} sources with a fault.`);
  console.log('| type | fault | sources, ours alone | with a fault 13.0.0 has too |\n|---|---|---|---|');
  for (const [key, { own, shared }] of [...rows].toSorted(([a], [b]) => a.localeCompare(b))) console.log(`| ${key} | ${own.size} | ${shared.size} |`);
  let left = Number(option('--list') ?? 0);
  for (const entry of results)
    for (const { where, ...fault } of entry.faults)
      if (!fault.shared && (!kinds || kinds.includes(fault.kind)) && left-- > 0) console.log(`${entry.id}: ${JSON.stringify(fault)} at ${where.join(', ')}`);
  const baseline = JSON.parse(await readFile(baselinePath, 'utf8').catch(() => '{"reasons":{},"cases":{}}'));
  if (process.argv.includes('--write')) {
    // A reason is per type and kind of fault, `shared` where 13.0.0 has the fault too; write one for each new row.
    const checked = new Set(cases.map(entry => entry.id));
    for (const id of checked) delete baseline.cases[id];
    const all = recorded(results);
    for (const { id, module, faults } of results) {
      const reasons = [...new Set(faults.map(fault => `${module} ${fault.kind}${fault.shared ? ' shared' : ''}`))].sort();
      baseline.cases[id] = { reasons, faults: all[id] };
      for (const reason of reasons) baseline.reasons[reason] ??= reason.endsWith(' shared') ? '13.0.0 has the same fault' : '';
    }
    const used = new Set(Object.values(baseline.cases).flatMap(entry => entry.reasons));
    baseline.reasons = Object.fromEntries(Object.entries(baseline.reasons).filter(([key]) => used.has(key)).sort(([a], [b]) => a < b ? -1 : 1));
    baseline.cases = Object.fromEntries(Object.entries(baseline.cases).sort(([a], [b]) => a < b ? -1 : 1));
    await writeFile(baselinePath, JSON.stringify(baseline, null, 1) + '\n');
  } else if (!option('--cases')) {
    const fresh = news(results, baseline);
    if (fresh.length) { console.error(`${fresh.length} faults the baseline does not hold:\n${fresh.slice(0, 40).join('\n')}`); process.exitCode = 1; }
    else console.log('No fault the baseline does not hold.');
  }
  if (option('--json')) await writeFile(option('--json'), JSON.stringify(results));
}
