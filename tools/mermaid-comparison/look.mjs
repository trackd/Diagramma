// What a drawing of boxes and links looks like without its places, sizes and routes, read from the SVG of Mermaid 13 and of Diagramma: each
// box's outline, paint, link and tip, each group's paint, each line's paint and ends by its label, and each word's colour and font. For the
// types the layered engine lays out, whose drawings differ in size; compare two with `compareLooks`.
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { openBrowser } from './browser.mjs';

/** Diagramma's SVGs of `[{ id, source }]` by id, with the places of their parts (`data-part`). */
export function drawPlaces(cases) {
  const directory = mkdtempSync(path.join(tmpdir(), 'diagramma-look-')), input = path.join(directory, 'in.json'), output = path.join(directory, 'out.jsonl');
  try {
    writeFileSync(input, JSON.stringify(cases.map(({ id, source }) => ({ id, source }))));
    execFileSync('dotnet', [process.env.DIAGRAMMA_EXPORTER, '--width-cases', input, output, '0,places', '1'], { stdio: 'ignore' });
    return new Map(readFileSync(output, 'utf8').split('\n').filter(Boolean).map(line => JSON.parse(line)).filter(entry => entry.theme === 'light').map(entry => [cases[entry.n].id, entry.svg]));
  } finally { rmSync(directory, { recursive: true, force: true }); }
}

/** Runs in the page. `parts` are the kinds of Diagramma's scene parts by index (`Node`, `Group`, `Edge` with `text`), or null for Mermaid's SVG. */
function readLook({ svg, parts }) {
  document.body.innerHTML = svg;
  const root = document.querySelector('svg'), view = root.viewBox.baseVal;
  root.removeAttribute('width'); root.style.cssText += `;display:block;max-width:none;width:${view.width}px;height:${view.height}px`;
  const canvas = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true });
  const seen = (colour, alpha) => {
    if (!colour || colour === 'none' || alpha <= 0.001) return '-';
    if (colour.startsWith('url')) return 'gradient';
    canvas.globalAlpha = 1; canvas.clearRect(0, 0, 1, 1); canvas.fillStyle = colour; canvas.fillRect(0, 0, 1, 1);
    if (!canvas.getImageData(0, 0, 1, 1).data[3]) return '-';
    canvas.fillStyle = '#fff'; canvas.fillRect(0, 0, 1, 1); canvas.globalAlpha = alpha; canvas.fillStyle = colour; canvas.fillRect(0, 0, 1, 1);
    return [...canvas.getImageData(0, 0, 1, 1).data.slice(0, 3)].join();
  };
  const frame = root.getBoundingClientRect(), shapes = [], words = [], texts = [], hits = root.querySelector('[data-interactions]');
  const walk = (element, opacity) => {
    if (element === hits || /^(defs|filter|clipPath|mask|pattern|title|desc|style|marker|linearGradient|radialGradient)$/.test(element.tagName)) return;
    const style = getComputedStyle(element), alpha = opacity * style.opacity;
    if (style.display === 'none' || !alpha) return;
    if (style.visibility !== 'hidden') {
      if (/^(text|tspan|textPath)$/.test(element.tagName)) for (const node of element.childNodes) if (node.nodeType === 3 && node.data.trim()) {
        const look = [seen(style.fill, alpha * style.fillOpacity), style.fontWeight >= 600 ? 'bold' : '', style.fontStyle === 'normal' ? '' : 'italic', style.textDecorationLine.replace('none', ''), Math.round(parseFloat(style.fontSize))].filter(Boolean).join(' ');
        for (const word of node.data.trim().split(/\s+/)) words.push(`${word}|${look}`);
        const at = document.createRange(); at.selectNodeContents(node); const place = at.getBoundingClientRect(); texts.push([(place.left + place.right) / 2 - frame.left, (place.top + place.bottom) / 2 - frame.top]);
      }
      if (/^(path|rect|circle|ellipse|polygon|polyline|line)$/.test(element.tagName)) {
        const length = element.getTotalLength(), matrix = element.getScreenCTM(), at = share => { const p = element.getPointAtLength(length * share).matrixTransform(matrix); return [p.x - frame.left, p.y - frame.top]; };
        const points = Array.from({ length: 65 }, (_, i) => at(i / 64)), xs = points.map(p => p[0]), ys = points.map(p => p[1]), box = [Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)];
        const width = parseFloat(style.strokeWidth), fill = element.tagName === 'line' ? '-' : seen(style.fill, alpha * style.fillOpacity), edge = width ? seen(style.stroke, alpha * style.strokeOpacity) : '-', stroke = edge === fill ? '-' : edge;
        const page = element.tagName === 'rect' && box[2] - box[0] >= view.width * 0.98 && box[3] - box[1] >= view.height * 0.98 && !element.closest('[data-id]');
        if (length && !page && (fill !== '-' || stroke !== '-')) shapes.push({ element, length, points, box, fill, stroke, width: stroke === '-' ? 0 : Math.round(width * 10) / 10, dash: stroke !== '-' && style.strokeDasharray !== 'none' ? 'dashed' : '',
          closed: /^(rect|circle|ellipse|polygon)$/.test(element.tagName) || /z\s*$/i.test(element.getAttribute('d') ?? ''), area: Math.abs(points.reduce((sum, p, i) => { const q = points[(i + 1) % 65]; return sum + p[0] * q[1] - q[0] * p[1]; }, 0)) / 2 });
      }
    }
    for (const child of element.children) walk(child, alpha);
  };
  walk(root, 1);
  const size = box => (box[2] - box[0]) * (box[3] - box[1]), middle = box => [(box[0] + box[2]) / 2, (box[1] + box[3]) / 2], boxes = [], groups = [], edges = [], links = [];
  const paint = shape => shape ? [shape.fill, shape.stroke, shape.width, shape.dash].join(' ').trim() : 'none';
  /** The largest closed shape, else what is drawn at all, and how full its rectangle is. */
  const describe = own => {
    // One outline is drawn as a filled shape and its line on one side, and as one shape on the other.
    const largest = own.toSorted((a, b) => size(b.box) - size(a.box))[0], same = largest && own.filter(shape => size(shape.box) > size(largest.box) * 0.97);
    if (!largest) return { paint: 'none', full: 0 };
    const fill = same.find(shape => shape.fill !== '-') ?? largest, along = shape => [0, 1].some(i => Math.abs(shape.box[i + 2] - shape.box[i] - largest.box[i + 2] + largest.box[i]) < 3);
    // Lines along two sides of a box, as a data store's, are its outline; an outline in the colour of the fill is part of it.
    const line = same.find(shape => shape.stroke !== '-') ?? own.find(shape => shape.stroke !== '-' && !shape.closed && along(shape)) ?? largest, outline = line.stroke === fill.fill ? ['-', 0] : [line.stroke, line.width, line.dash];
    return { at: largest.box, paint: [fill.fill, ...outline].join(' ').trim(), full: Math.max(...same.map(shape => shape.area)) / Math.max(1, size(largest.box)), inner: [...new Set(own.filter(shape => !same.includes(shape)).map(paint))].sort().join(' + ') };
  };
  const link = (id, element, holder) => { const href = element?.getAttribute('href'), tip = holder.querySelector(':scope > title, :scope > a > title')?.textContent; if (href || tip) links.push(`${id} ${href ?? ''} ${element?.getAttribute('target') ?? ''} ${tip ?? ''}`); };
  const ends = (start, end, small) => {
    const near = (p, box) => Math.hypot(p[0] - middle(box)[0], p[1] - middle(box)[1]), sides = [[], []];
    for (const shape of small) sides[near(start, shape.box) <= near(end, shape.box) ? 0 : 1].push(shape);
    return sides.map(side => side.length ? { length: side.filter(shape => shape.stroke !== '-' || side.every(other => other === shape || Math.abs(size(other.box) - size(shape.box)) > 0.1 * size(shape.box) + 1)).reduce((sum, shape) => sum + shape.length, 0),
      look: [...new Set(side.flatMap(shape => [shape.fill !== '-' ? `fill ${shape.fill}` : '', shape.stroke !== '-' ? `line ${shape.stroke}` : '']))].filter(Boolean).sort().join(' + ') } : null);
  };
  if (!parts) {
    const labels = new Map([...root.querySelectorAll('.edgeLabel[data-id]')].map(element => [element.dataset.id, [...element.querySelectorAll('text')].map(text => text.textContent).join('')]));
    const own = element => shapes.filter(shape => element.contains(shape.element));
    for (const element of root.querySelectorAll('g[data-id], path[data-id]:not(.marker)')) {
      const kind = element.classList, id = element.dataset.id, list = own(element);
      // The markers of a line that is no group follow it. A note's line to its box is no line of the source, and the lane of the boxes in no lane has no name.
      for (let next = element.nextElementSibling; element.tagName === 'path' && next?.matches('.marker'); next = next.nextElementSibling) list.push(...own(next));
      if (id === '__swimlane_default__' || kind.contains('note-edge') || kind.contains('relationship-note') || /^edgeNote/.test(id) || kind.contains('usecase-actor-glyph')) continue;
      if (kind.contains('edgeLabel') || kind.contains('edgeTerminals') || element.parentElement.closest('.node, .edge, .relationship')) continue;
      if (kind.contains('node')) { boxes.push({ id, actor: kind.contains('usecase-actor'), ...describe(list) }); link(id, element.closest('a') ?? element.querySelector('a'), element); }
      else if (kind.contains('cluster') || kind.contains('statediagram-cluster')) groups.push({ id, ...describe(list) });
      else if (list.length) {
        const lines = list.filter(shape => !shape.element.closest('.marker') && !shape.closed && shape.fill === '-'), line = lines.toSorted((a, b) => b.length - a.length)[0];
        if (line) edges.push({ label: labels.get(id) ?? '', paint: paint(line), ends: ends(line.points[0], line.points.at(-1), list.filter(shape => shape !== line)) });
      }
    }
  } else {
    const places = [...hits?.querySelectorAll(':scope > [data-part]') ?? []].filter((element, i, all) => all.findIndex(other => other.dataset.part === element.dataset.part) === i || parts[element.dataset.part]?.kind === 'Edge');
    const held = new Set(), routes = new Map();
    const boxOf = element => { const at = [...element.querySelectorAll('polygon, polyline, rect')].map(shape => shape.getBoundingClientRect()); return [Math.min(...at.map(a => a.left)) - frame.left, Math.min(...at.map(a => a.top)) - frame.top, Math.max(...at.map(a => a.right)) - frame.left, Math.max(...at.map(a => a.bottom)) - frame.top]; };
    const list = places.map(element => ({ element, part: parts[element.dataset.part] })).filter(entry => entry.part);
    for (const { element, part } of list) if (part.kind === 'Node' || part.kind === 'Note') {
      const box = boxOf(element), mine = shapes.filter(shape => {
        const [x, y] = middle(shape.box);
        // An arrowhead that reaches into the corner beside a round box is the line's, not the box's.
        const past = shape.box[2] - shape.box[0] < 14 && shape.box[3] - shape.box[1] < 14 ? 2 : 5;
        return !held.has(shape) && x >= box[0] && x <= box[2] && y >= box[1] && y <= box[3] && shape.box[0] > box[0] - past && shape.box[1] > box[1] - past && shape.box[2] < box[2] + past && shape.box[3] < box[3] + past;
      });
      mine.forEach(shape => held.add(shape));
      boxes.push({ id: element.dataset.id, ...describe(mine) }); link(element.dataset.id, element.tagName === 'a' ? element : null, element);
    }
    for (const { element, part } of list) if (part.kind === 'Group') {
      const box = boxOf(element), frames = top => shapes.filter(shape => !held.has(shape) && shape.closed && shape.box.every((side, i) => i === 1 ? side > box[1] - 3 && side < box[1] + top : Math.abs(side - box[i]) < 3));
      // The frame of a use case package starts under its tab.
      let mine = frames(3);
      if (!mine.length) mine = frames(40);
      mine.forEach(shape => held.add(shape));
      groups.push({ id: element.dataset.id, ...describe(mine) });
    }
    for (const { element, part } of list) if (part.kind === 'Edge') {
      const route = routes.get(element.dataset.part) ?? { part, points: [], lines: [], small: [] };
      for (const line of element.querySelectorAll('polyline, polygon')) route.points.push([...line.points].map(point => [point.x, point.y]));
      routes.set(element.dataset.part, route);
    }
    const all = [...routes.values()].map(route => ({ ...route, start: route.points[0]?.[0], end: route.points.at(-1)?.at(-1) })).filter(route => route.start);
    const off = (p, line) => { let best = 1e9; for (let i = 1; i < line.length; i++) { const [a, b] = [line[i - 1], line[i]], dx = b[0] - a[0], dy = b[1] - a[1], t = Math.max(0, Math.min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / (dx * dx + dy * dy || 1))); best = Math.min(best, Math.hypot(a[0] + t * dx - p[0], a[1] + t * dy - p[1])); } return best; };
    for (const shape of shapes) if (!held.has(shape)) {
      const small = shape.box[2] - shape.box[0] < 45 && shape.box[3] - shape.box[1] < 45, along = route => Math.max(...[4, 20, 32, 44, 60].map(i => Math.min(...route.points.map(line => off(shape.points[i], line)))));
      const line = !shape.closed && shape.fill === '-' ? all.map(route => [along(route), route.lines.length, route]).toSorted((a, b) => Math.round(a[0]) - Math.round(b[0]) || a[1] - b[1])[0] : undefined;
      if (line && line[0] < 1.6) { line[2].lines.push(shape); continue; }
      if (!small || shape.closed && texts.some(([x, y]) => x > shape.box[0] && x < shape.box[2] && y > shape.box[1] && y < shape.box[3])) continue;
      const at = middle(shape.box), away = all.map(route => [Math.min(Math.hypot(at[0] - route.start[0], at[1] - route.start[1]), Math.hypot(at[0] - route.end[0], at[1] - route.end[1])), route]), least = Math.min(...away.map(([far]) => far));
      // Where lines end side by side or at one point each has a mark of its own: one like it, there already, leaves this to the next line.
      const like = route => route.small.filter(other => other.box.every((side, i) => Math.abs(side - shape.box[i]) < (shape.fill === '-' ? 1 : 4)) && Math.abs(other.length - shape.length) < 1 && (other.fill === '-') === (shape.fill === '-')).length;
      const near = away.filter(([far]) => far < least + 3).map(([far, route]) => [far, route, like(route)]).toSorted((a, b) => a[2] - b[2] || Math.round(a[0]) - Math.round(b[0]) || a[1].small.length - b[1].small.length)[0];
      if (near && near[0] < 30) near[1].small.push(shape);
    }
    for (const route of all) { const line = route.lines.toSorted((a, b) => b.length - a.length)[0]; if (line) edges.push({ label: route.part.text ?? '', paint: paint(line), ends: ends(route.start, route.end, route.small) }); }
  }
  // What each frame holds, as a reader sees it: the boxes whose smallest frame it is.
  const held = Object.values(Object.groupBy(boxes.filter(box => box.at), box => {
    const [x, y] = middle(box.at);
    return groups.map((group, i) => [group.at && x > group.at[0] && x < group.at[2] && y > group.at[1] && y < group.at[3] ? size(group.at) : Infinity, i]).filter(([area]) => area < Infinity).toSorted((a, b) => a[0] - b[0])[0]?.[1] ?? 'none';
  })).map(list => list.map(box => box.id).sort().join(' + '));
  return { boxes, groups, edges, links, words, held };
}

const colours = value => value.split(/([\s|+]+)/), close = (first, second) => first === second || (([a, b]) => a.length === b.length && a.every((part, i) => part === b[i] || (/^\d+,\d+,\d+$/.test(part) && /^\d+,\d+,\d+$/.test(b[i]) && part.split(',').every((step, k) => Math.abs(step - b[i].split(',')[k]) <= 3))))([colours(first), colours(second)]);
/** What one list has and the other lacks, by `same`. */
function unmatched(first, second, same) {
  const left = [...second], missing = [];
  for (const entry of first) { const at = left.findIndex(other => same(entry, other)); if (at < 0) missing.push(entry); else left.splice(at, 1); }
  return { missing, extra: left };
}

/** The facts two looks differ in: a list a name, what Mermaid's has (`missing`) and what ours has (`extra`); with `frames` also what each group's frame holds. */
export function compareLooks(theirs, ours, frames = false) {
  const differences = {}, put = (name, { missing, extra }, show = value => value) => { if (missing.length || extra.length) differences[name] = { missing: missing.map(show), extra: extra.map(show) }; };
  for (const name of ['boxes', 'groups']) {
    const both = new Set(theirs[name].map(box => box.id).filter(id => ours[name].some(box => box.id === id))), key = box => both.has(box.id) ? box.id : '*';
    put(name, unmatched(theirs[name], ours[name], (a, b) => key(a) === key(b) && close(a.paint, b.paint)), box => `${key(box)}: ${box.paint}`);
    if (name === 'boxes') put('outlines', unmatched(theirs[name], ours[name], (a, b) => key(a) === key(b) && (a.actor || Math.abs(a.full - b.full) < 0.06)), box => `${key(box)}: ${box.full.toFixed(2)}`);
  }
  const plain = value => value.replace(/<[^>]*>|[^\p{L}\p{N}]/gu, ''), end = (a, b) => !a === !b && (!a || close(a.look, b.look) && Math.abs(a.length - b.length) < 0.12 * Math.max(a.length, b.length) + 2);
  const line = edge => `${edge.label}: ${edge.paint} [${edge.ends.map(side => side ? `${side.look} ${Math.round(side.length)}` : '').join(' .. ')}]`;
  put('lines', unmatched(theirs.edges, ours.edges, (a, b) => plain(a.label) === plain(b.label) && close(a.paint, b.paint)), line);
  if (!differences.lines) put('ends', unmatched(theirs.edges, ours.edges, (a, b) => plain(a.label) === plain(b.label) && close(a.paint, b.paint) && (end(a.ends[0], b.ends[0]) && end(a.ends[1], b.ends[1]) || end(a.ends[0], b.ends[1]) && end(a.ends[1], b.ends[0]))), line);
  if (frames) put('held', unmatched(theirs.held, ours.held, (a, b) => a === b));
  put('links', unmatched(theirs.links, ours.links, (a, b) => a === b));
  // Lines may break inside a word on one side: the letters of one colour and font are what counts.
  const letters = words => { const by = new Map(); for (const word of words) { const at = word.lastIndexOf('|'), look = word.slice(at + 1); by.set(look, (by.get(look) ?? '') + word.slice(0, at)); } return [...by].map(([look, all]) => [look, [...all].sort().join('')]); };
  const words = unmatched(theirs.words, ours.words, close);
  // Words that Mermaid paints with nothing keep a colour that can be read, by a ruling.
  words.missing = words.missing.filter(word => {
    const [, name, look] = /^(.*)\|- (.*)$/s.exec(word) ?? [], at = name === undefined ? -1 : words.extra.findIndex(other => other.startsWith(`${name}|`) && other.slice(name.length + 1).replace(/^\S+ /, '') === look);
    if (at >= 0) words.extra.splice(at, 1);
    return at < 0;
  });
  const [a, b] = [letters(words.missing), letters(words.extra)];
  if (a.length !== b.length || a.some(([look, all]) => !b.some(([other, text]) => close(look, other) && all === text))) put('words', words);
  return differences;
}

/** Reads the looks of `[{ svg, parts }]` in order. */
export async function readLooks(list) {
  const browser = await openBrowser({ args: ['--no-sandbox'] });
  try {
    const page = await browser.newPage(), looks = [];
    // With `theme: auto` 13.0.0 asks the browser, and a machine may answer dark.
    await page.emulateMediaFeatures([{ name: 'prefers-color-scheme', value: 'light' }]);
    for (const entry of list) looks.push(await page.evaluate(readLook, entry));
    return looks;
  } finally { await browser.close(); }
}
