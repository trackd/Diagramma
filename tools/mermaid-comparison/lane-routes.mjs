/**
 * How the edges of Mermaid's own swimlane drawings run, in Mermaid 13 and in one or more builds of the Exporter:
 *   CHROME_PATH=… node lane-routes.mjs --source-root <mermaid 13 checkout> --out <folder> [--json <file>] now=<Diagramma.Exporter.dll> [before=<Diagramma.Exporter.dll>]
 * Counts the crossings, the bends, the lines over lane and group titles, the lines through a node, the pairs of lines on one
 * track and the cramped pairs of each drawing, at no width for either side.
 * Fails when a drawing's edges are not all read, or are not as many on every side: counts of different edges say nothing.
 */
import { spawnSync } from 'node:child_process';
import { mkdir, readFile, readdir, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { openBrowser } from './browser.mjs';

/** Whether a source is drawn in lanes: the swimlane type, or the layout by name. */
export const inLanes = source => /^\s*swimlane-beta\b|\blayout["']?\s*:\s*["']?swimlane\b/m.test(source);

/**
 * The bends of an edge given as polylines ([x, y, x, y, …], more than one where a label or a line hop parts it): the
 * changes from one straight run to the next. A rounded corner is one bend; a hop, which ends on the line it began on, none.
 */
export function bends(lines) {
  const runs = [];
  for (const line of lines) {
    const points = walk(line, 0.5);
    for (let i = 0; i + 6 < points.length; i++) {
      const [ax, ay] = points[i], [mx, my] = points[i + 3], [bx, by] = points[i + 6], dx = bx - ax, dy = by - ay, length = Math.hypot(dx, dy);
      if (length < 2.9 || Math.abs((mx - ax) * dy - (my - ay) * dx) / length > 0.02) continue;
      const angle = Math.atan2(dy, dx) * 180 / Math.PI, last = runs.at(-1);
      const turn = last ? Math.abs(angle - last.angle) : 180, offset = last ? Math.abs((ax - last.x) * last.dy - (ay - last.y) * last.dx) : Infinity;
      const here = { angle, x: ax, y: ay, dx: dx / length, dy: dy / length };
      // A run is followed by its latest stretch: its first can lean a little into the corner it comes out of.
      if (Math.min(turn, 360 - turn) < 10 && offset < 1.5) runs[runs.length - 1] = here;
      else runs.push(here);
    }
  }
  return Math.max(0, runs.length - 1);
}

/** A polyline without the points on the straight between their neighbours: the corners of one read point by point off a path. */
export function corners(line, tolerance = 0.05) {
  const kept = [0];
  for (let from = 0, i = 4; i < line.length; i += 2) {
    const dx = line[i] - line[from], dy = line[i + 1] - line[from + 1], length = Math.hypot(dx, dy);
    let straight = true;
    for (let j = from + 2; j < i && straight; j += 2) {
      const x = line[j] - line[from], y = line[j + 1] - line[from + 1], along = length ? (x * dx + y * dy) / length : 0;
      straight = length ? Math.abs(x * dy - y * dx) / length <= tolerance && along >= -tolerance && along <= length + tolerance : Math.hypot(x, y) <= tolerance;
    }
    if (!straight) kept.push(from = i - 2);
  }
  kept.push(line.length - 2);
  return kept.flatMap(i => [line[i], line[i + 1]]);
}

/** The points `step` apart along a polyline. */
function walk(line, step) {
  const points = [[line[0], line[1]]];
  let left = step;
  for (let i = 0; i + 3 < line.length; i += 2) {
    const dx = line[i + 2] - line[i], dy = line[i + 3] - line[i + 1], length = Math.hypot(dx, dy);
    let at = left;
    for (; at <= length; at += step) points.push([line[i] + dx * at / length, line[i + 1] + dy * at / length]);
    left = at - length;
  }
  return points;
}

/** The edges with a line through one of the boxes ([x0, y0, x1, y1]), each shrunk by a pixel. */
export const overBoxes = (edges, boxes) => edges.filter(lines => boxes.some(([x0, y0, x1, y1]) =>
  lines.some(line => walk(line, 0.5).some(([x, y]) => x > x0 + 1 && x < x1 - 1 && y > y0 + 1 && y < y1 - 1)))).length;

/** How many edges run through a node's box: see {@link nodeHits}. */
export const overNodes = (edges, nodes) => new Set(nodeHits(edges, nodes).map(hit => hit.edge)).size;

/**
 * The edges that run through a node's box, each shrunk by a pixel, with the node. An edge ends inside the box of a node that is
 * no rectangle, so a stretch at its end counts only when it is longer than half the box.
 */
export const nodeHits = (edges, nodes) => edges.flatMap((lines, edge) => {
  const points = lines.flatMap(line => walk(line, 0.5));
  return nodes.flatMap(([x0, y0, x1, y1], node) => {
    for (let i = 0, start = -1; i <= points.length; i++) {
      const inside = i < points.length && points[i][0] > x0 + 1 && points[i][0] < x1 - 1 && points[i][1] > y0 + 1 && points[i][1] < y1 - 1;
      if (inside && start < 0) start = i;
      if (inside || start < 0) continue;
      if (start > 0 && i < points.length || i - start > Math.max(x1 - x0, y1 - y0)) return [{ edge, node }];
      start = -1;
    }
    return [];
  });
});

/** The pairs of edges that lie on each other for more than 5 px, other than from where both start or to where both end. */
export const sharedTracks = edges => new Set(sharedRuns(edges).filter(run => !run.start && !run.end).map(run => `${run.a},${run.b}`)).size;

/** The pairs of edges that run side by side for more than 10 px, less than 8 px apart, other than where they part from or join a trunk. */
export const crampedPairs = edges => new Set(sharedRuns(edges, 10, 7.75, 1).filter(run => !run.start && !run.end).map(run => `${run.a},${run.b}`)).size;

/**
 * Every stretch longer than `over` px on which two edges, `a` < `b`, lie on each other: its `length`, and whether it is a trunk,
 * from where both start (`start`) or to where both end (`end`). With `least` and `within`, every stretch they run less than `within` px apart,
 * its length that of the part `least` px apart or more.
 */
export function sharedRuns(edges, over = 5, within = 1, least = 0) {
  const cells = new Map(), found = [], size = Math.max(1, within);
  const paths = edges.map(lines => lines.flatMap(line => {
    const points = walk(line, 0.5);
    return points.map(([x, y], i) => {
      const [ax, ay] = points[Math.max(0, i - 2)], [bx, by] = points[Math.min(points.length - 1, i + 2)], length = Math.hypot(bx - ax, by - ay) || 1;
      return [x, y, (bx - ax) / length, (by - ay) / length];
    });
  }));
  const joined = (a, b) => [[a[0], b[0]], [a.at(-1), b.at(-1)]].map(([p, q]) => Math.hypot(p[0] - q[0], p[1] - q[1]) < 3);
  for (const [e, points] of paths.entries()) {
    const runs = new Map();
    for (let i = 0; i <= points.length; i++) {
      const here = new Map();
      if (i < points.length) {
        const [x, y, dx, dy] = points[i], cx = Math.floor(x / size), cy = Math.floor(y / size);
        for (let u = cx - 1; u <= cx + 1; u++) for (let v = cy - 1; v <= cy + 1; v++)
          for (const [other, q] of cells.get(`${u},${v}`) ?? []) {
            const far = Math.hypot(q[0] - x, q[1] - y);
            if (far < within && far < (here.get(other) ?? Infinity) && Math.abs(q[2] * dx + q[3] * dy) > 0.98) here.set(other, far);
          }
      }
      for (const [other, { start, wide }] of runs) {
        if (here.has(other)) continue;
        runs.delete(other);
        const [first, last] = joined(points, paths[other]);
        if (wide > over * 2)
          found.push({ a: other, b: e, length: wide / 2, start: first && start < 6, end: last && i > points.length - 6 });
      }
      for (const [other, far] of here) {
        if (!runs.has(other)) runs.set(other, { start: i, wide: 0 });
        if (far >= least) runs.get(other).wide++;
      }
    }
    for (const point of points) {
      const key = `${Math.floor(point[0] / size)},${Math.floor(point[1] / size)}`;
      if (!cells.has(key)) cells.set(key, []);
      cells.get(key).push([e, point]);
    }
  }
  return found;
}

/**
 * The edges with their ends drawn on to the boxes they point at, 16 px at most: a line stops short of its arrowhead's tip, and may
 * be crossed under the arrowhead.
 */
export function toBoxes(edges, nodes) {
  const onward = ([x, y], [ax, ay]) => {
    const length = Math.hypot(x - ax, y - ay), dx = (x - ax) / length, dy = (y - ay) / length;
    for (let far = 0; far <= 16; far += 0.5) {
      const px = x + dx * far, py = y + dy * far;
      if (nodes.some(([x0, y0, x1, y1]) => px >= x0 && px <= x1 && py >= y0 && py <= y1)) return far ? [px, py] : [];
    }
    return [];
  };
  return edges.map(lines => {
    const line = lines.flat();
    if (line.length < 4) return lines;
    const count = line.length, back = [...line.keys()].filter(i => i % 2 === 0 && Math.hypot(line[i] - line[count - 2], line[i + 1] - line[count - 1]) > 0.4).at(-1);
    const ahead = [...line.keys()].find(i => i % 2 === 0 && Math.hypot(line[i] - line[0], line[i + 1] - line[1]) > 0.4);
    if (back === undefined) return lines;
    const start = onward([line[0], line[1]], [line[ahead], line[ahead + 1]]), end = onward([line[count - 2], line[count - 1]], [line[back], line[back + 1]]);
    return [...start.length ? [[...start, line[0], line[1]]] : [], ...lines, ...end.length ? [[line[count - 2], line[count - 1], ...end]] : []];
  });
}

/**
 * Where two edges cross, by the sides they are on: wherever `b` meets `a`, at a point or along a stretch, it crosses when it comes
 * from one side of `a` and leaves on the other. So two lines that share a few pixels of a track and leave it swapped cross, and two
 * that touch, or leave a trunk on the sides they came to it, do not. Where one ends on the other, or both start or end, is no crossing;
 * where one goes through the other just before its arrowhead is. Each edge is one polyline or more, taken as one line in order. Returns a point for each, as { a, b, x, y }.
 */
export function crossingPoints(edges) {
  const cells = new Map(), found = [], paths = edges.map(lines => lines.length ? walk(corners(lines.flat()), 0.5) : []);
  const near = (points, x, y, from = 0, to = points.length) => {
    let best = -1, least = Infinity;
    for (let i = Math.max(0, from); i < Math.min(points.length, to); i++) { const far = Math.hypot(points[i][0] - x, points[i][1] - y); if (far < least) [best, least] = [i, far]; }
    return best;
  };
  const side = (points, [x, y], from, to) => {
    const i = near(points, x, y, from, to), [ax, ay] = points[Math.max(0, i - 3)], [bx, by] = points[Math.min(points.length - 1, i + 3)];
    return Math.sign((bx - ax) * (y - points[i][1]) - (by - ay) * (x - points[i][0]));
  };
  for (const [b, points] of paths.entries()) {
    const meetings = new Map(), close = (a, meeting) => {
      const other = paths[a], [first, last] = [Math.min(meeting.u, meeting.v), Math.max(meeting.u, meeting.v)];
      // Within 4 px of an end of both they meet at a node or an arrowhead; within 2 px of an end of one, that one ends on the other.
      // A stretch they share up to there is a trunk.
      const atEnd = (from, to, count, within) => from < within || to > count - within - 1, one = atEnd(meeting.from, meeting.to, points.length, 8), two = atEnd(first, last, other.length, 8);
      if (one && two || (one || two) && meeting.to - meeting.from > 6 || atEnd(meeting.from, meeting.to, points.length, 3) || atEnd(first, last, other.length, 3)) return;
      const before = side(other, points[Math.max(0, meeting.from - 6)], first - 16, last + 17), after = side(other, points[Math.min(points.length - 1, meeting.to + 6)], first - 16, last + 17);
      const middle = points[(meeting.from + meeting.to) >> 1];
      if (before * after < 0) found.push({ a, b, x: middle[0], y: middle[1] });
    };
    for (let i = 0; i < points.length; i++) {
      const [x, y] = points[i], cx = Math.floor(x), cy = Math.floor(y), here = new Map();
      for (let u = cx - 1; u <= cx + 1; u++) for (let v = cy - 1; v <= cy + 1; v++)
        for (const [a, j] of cells.get(`${u},${v}`) ?? []) {
          const far = Math.hypot(paths[a][j][0] - x, paths[a][j][1] - y);
          if (far < 0.75 && far < (here.get(a)?.far ?? Infinity)) here.set(a, { far, j });
        }
      for (const [a, { j }] of here) {
        const meeting = meetings.get(a);
        if (meeting && i - meeting.to < 4 && Math.abs(j - meeting.v) < 8) { meeting.to = i; meeting.v = j; }
        else { if (meeting) close(a, meeting); meetings.set(a, { from: i, to: i, u: j, v: j }); }
      }
    }
    for (const [a, meeting] of meetings) close(a, meeting);
    for (const [j, [x, y]] of points.entries()) {
      const key = `${Math.floor(x)},${Math.floor(y)}`;
      if (!cells.has(key)) cells.set(key, []);
      cells.get(key).push([b, j]);
    }
  }
  return found;
}

/** One drawing's counts. */
export const measure = ({ edges, titles, nodes = [] }) => ({
  edges: edges.length, unread: edges.filter(lines => !lines.length).length, crossings: crossingPoints(toBoxes(edges, nodes)).length,
  bends: edges.reduce((sum, lines) => sum + bends(lines), 0), overTitles: overBoxes(edges, titles),
  overNodes: overNodes(edges, nodes), sharedTracks: sharedTracks(edges), cramped: crampedPairs(edges),
});

/** Every distinct lane source under a Mermaid checkout: .mmd files, the fences of documents and the templates of tests. */
export async function laneSources(root) {
  const found = new Map(), names = new Set();
  const add = (name, text) => {
    // Hand drawn lines are sketched twice, off their route.
    const source = text.replaceAll('\r\n', '\n').replace(/^.*\blook["']?\s*:\s*["']?handDrawn.*\n/mg, '');
    if (!inLanes(source) || found.has(source)) return;
    const file = name.replace(/[^\w-]+/g, '_');
    if (names.has(file)) throw new Error(`Two sources are named ${file}.`);
    names.add(file);
    found.set(source, file);
  };
  const visit = async folder => {
    for (const entry of (await readdir(folder, { withFileTypes: true })).sort((a, b) => a.name < b.name ? -1 : 1)) {
      if (['node_modules', '.git', 'dist'].includes(entry.name)) continue;
      const file = path.join(folder, entry.name), name = path.relative(root, file).replaceAll('\\', '/');
      if (entry.isDirectory()) await visit(file);
      else if (entry.name.endsWith('.mmd')) add(name.slice(0, -4), await readFile(file, 'utf8'));
      else if (/\.mdx?$/.test(entry.name))
        [...(await readFile(file, 'utf8')).matchAll(/```mermaid[^\n]*\n([\s\S]*?)```/g)].forEach((match, i) => add(`${name}#${i}`, match[1]));
      else if (/\.(ts|js|html)$/.test(entry.name))
        [...(await readFile(file, 'utf8')).matchAll(/`([^`$]*)`/g)].forEach((match, i) => { if (/^\s*(---|%%|swimlane-beta|flowchart|graph)/.test(match[1])) add(`${name}#${i}`, match[1]); });
    }
  };
  await visit(root);
  return [...found].map(([source, name]) => ({ name, source }));
}

// Runs in the page: Mermaid's edges as polylines and its titles' boxes, or the boxes of ours, whose text is one of `titles`.
export function readPage(titles) {
  const svg = document.querySelector('svg'), toRoot = svg.getScreenCTM().inverse();
  const box = element => {
    const r = element.getBoundingClientRect(), a = new DOMPoint(r.left, r.top).matrixTransform(toRoot), b = new DOMPoint(r.right, r.bottom).matrixTransform(toRoot);
    return [a.x, a.y, b.x, b.y];
  };
  const plain = text => text.replace(/\s+/g, '');
  if (titles) {
    const wanted = new Set(titles.map(plain));
    return { titles: [...svg.querySelectorAll('text')].filter(text => wanted.has(plain(text.textContent))).map(box) };
  }
  const marked = '[data-ast^="e:"], [data-ast^="rel:"], [data-ast^="relation:"], path.json-edge, g.edge[data-id], g.relationship[data-id], g.transition[data-id], path.flowchart-link[data-id], path.relationshipLine[data-id], path.em-relation[data-id]';
  const groups = [...svg.querySelectorAll(marked)].filter(element => !element.parentElement.closest(marked) && !element.matches('.edgeLabel, .edgeLabel *, .edge-thickness-invisible, text'));
  // A relationship's cardinality marks are paths beside its line, with a fill of their own.
  const mark = svg.getAttribute('aria-roledescription') === 'er' ? line => line.getAttribute('fill') === 'none' : () => false;
  const edges = groups.map(group => (group.matches('path') ? [group] : [...group.querySelectorAll('path')])
    .filter(line => line.getAttribute('d') && !mark(line) && !line.classList.contains('marker') && getComputedStyle(line).fill === 'none').flatMap(line => {
      const matrix = toRoot.multiply(line.getScreenCTM()), length = line.getTotalLength(), lines = [];
      let last = null;
      for (let i = 0, n = Math.max(1, Math.ceil(length * 2)); i <= n; i++) {
        const point = line.getPointAtLength(length * i / n).matrixTransform(matrix);
        if (!last || Math.hypot(point.x - last.x, point.y - last.y) > 1.5) lines.push([]);
        lines.at(-1).push(point.x, point.y);
        last = point;
      }
      return lines.filter(points => points.length >= 4);
    }));
  const nodes = [...svg.querySelectorAll('g[data-ast^="n:"], g[data-ast^="frame:"], g.node, g.json-box')].map(node => {
    // A C4 person is a head and a body.
    const parts = [...node.querySelectorAll('.label-container')], shapes = (parts.length ? parts : [node.querySelector('rect, polygon, circle, ellipse, path')]).filter(Boolean).map(box);
    return shapes.length ? shapes.reduce((a, b) => [Math.min(a[0], b[0]), Math.min(a[1], b[1]), Math.max(a[2], b[2]), Math.max(a[3], b[3])]) : null;
  }).filter(Boolean);
  return { edges, nodes, ends: groups.map(group => group.dataset.ast?.replace(/^\w+:|#\d+$/g, '').split(/-?>/) ?? []), titles: [...svg.querySelectorAll('text.cluster-label, g.em-swimlane > text')].map(box) };
}

async function main() {
  const args = process.argv.slice(2), option = name => { const i = args.indexOf(name); return i < 0 ? null : args.splice(i, 2)[1]; };
  const root = option('--source-root'), out = option('--out'), json = option('--json'), only = option('--only');
  const builds = args.map(arg => { const at = arg.indexOf('='); return { name: arg.slice(0, at), exporter: arg.slice(at + 1) }; });
  if (!root || !out || !process.env.CHROME_PATH || !builds.length || builds.some(build => !build.name || !existsSync(build.exporter)))
    throw new Error('Usage: CHROME_PATH=… node lane-routes.mjs --source-root <mermaid 13 checkout> --out <folder> [--only <text>] [--json <file>] <name>=<Diagramma.Exporter.dll>…');
  const cases = (await laneSources(root)).filter(entry => !only || entry.name.includes(only)), sources = path.join(out, 'cases');
  await mkdir(sources, { recursive: true });
  const { default: mermaid } = await import('mermaid13');
  mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
  const drawn = [];
  for (const [i, entry] of cases.entries()) {
    try { entry.svg = (await mermaid.render(`lanes-${i}`, entry.source)).svg; } catch { continue; } // Refused by Mermaid 13.
    await writeFile(path.join(sources, `${entry.name}.mmd`), entry.source);
    await writeFile(path.join(sources, `${entry.name}.mermaid.svg`), entry.svg);
    drawn.push(entry);
  }
  for (const build of builds) {
    build.folder = path.join(out, build.name);
    const run = spawnSync('dotnet', [build.exporter, sources, build.folder, '--available-width', '1000000', '--parts'], { encoding: 'utf8', maxBuffer: 1 << 28 });
    if (run.status > 1 || run.error) throw new Error(run.error?.message ?? run.stderr);
  }
  const browser = await openBrowser();
  const failures = [], table = [];
  try {
    const page = await browser.newPage();
    const read = async (svg, titles) => { await page.setContent(`<body style="margin:0">${svg}`); return page.evaluate(readPage, titles); };
    for (const entry of drawn) {
      const row = { name: entry.name, 13: measure(await read(entry.svg, null)) };
      for (const build of builds) {
        const file = path.join(build.folder, entry.name);
        if (!existsSync(`${file}.parts.json`)) { failures.push(`${entry.name}: not drawn by ${build.name}`); continue; }
        const parts = JSON.parse(await readFile(`${file}.parts.json`, 'utf8'));
        const { titles } = await read(await readFile(`${file}.svg`, 'utf8'), parts.filter(part => part.Kind === 'Group').map(part => part.Text));
        const nodes = parts.filter(part => part.Kind === 'Node').map(({ Bounds: [x, y, width, height] }) => [x, y, x + width, y + height]);
        row[build.name] = measure({ nodes, edges: parts.filter(part => part.Kind === 'Edge').map(part => (part.Lines ?? []).filter(line => line.length >= 4)), titles });
      }
      const sides = Object.entries(row).filter(([key]) => key !== 'name');
      if (new Set(sides.map(([, side]) => side.edges)).size > 1 || sides.some(([, side]) => side.unread))
        failures.push(`${entry.name}: ${sides.map(([key, side]) => `${key} ${side.edges} edges${side.unread ? `, ${side.unread} without a line` : ''}`).join('; ')}`);
      table.push(row);
    }
  } finally { await browser.close(); }
  if (json) await writeFile(json, JSON.stringify(table));
  const counts = ['edges', 'crossings', 'bends', 'overTitles', 'overNodes', 'sharedTracks', 'cramped'];
  for (const side of ['13', ...builds.map(build => build.name)])
    console.log(`${side}: ${table.length} drawings, ${counts.map(count => `${count} ${table.reduce((sum, row) => sum + (row[side]?.[count] ?? 0), 0)}`).join(', ')}`);
  if (failures.length) {
    console.error(`${failures.join('\n')}\n${failures.length} of ${table.length} drawings do not have the same edges read on every side.`);
    process.exitCode = 1;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) await main();
