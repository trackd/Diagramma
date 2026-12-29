/**
 * How the edges of the layered types run, in Mermaid 13 and in one or more builds of the Exporter, over every accepted source of
 * the conformance corpus:
 *   CHROME_PATH=… node layered-routes.mjs --out <folder> [--type a,b] [--json <file>] now=<Exporter.dll> [before=<Exporter.dll>]
 * or over graphs made by chance, the same on every machine (generated-graphs.mjs), with the sources Mermaid 13 draws better named:
 *   CHROME_PATH=… node layered-routes.mjs --out <folder> --generated 400 [--type a,b] [--json <file>] now=<Exporter.dll>
 * or over small flowcharts under `layout: compass`, 100 in the figures of docs/internal/history/release-plan-2026-12.md:
 *   CHROME_PATH=… node layered-routes.mjs --out <folder> --compass 100 [--json <file>] now=<Exporter.dll>
 * A crossing count alone favours lines that lie on each other or run behind a box, so those are counted beside it:
 *   crossings   places where one edge gets from one side of another to the other side, at a point or along a shared stretch;
 *   bends       the edges' changes from one straight run to the next, a rounded corner being one; a run under 3 px is not seen;
 *   turns       how far the edges turn, in quarter turns, so a corner right before an end or another corner counts too;
 *   through     edges through the box of a node they do not belong to;
 *   behind      edges that run on behind a box they start or end at;
 *   tracks      pairs of edges on one track for more than 10 px that are no trunk;
 *   cramped     pairs of edges side by side for more than 10 px, less than 8 px apart and on no common track, other than where
 *               they part from a trunk or come to one;
 *   trunks      pairs that share a trunk: the stretch from the one point both start at, or to the one point both end at;
 *   twins       those of the trunks with less than 10 px of either edge to itself;
 *   same        drawings that stand as Mermaid 13's: each box within 1 px and each line within 1.5 px of one of its.
 * Fails when a drawing's edges are not all read, or are not as many on every side: counts of different edges say nothing.
 */
import { spawnSync } from 'node:child_process';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { compassCases, generatedCases, generatedTypes } from './generated-graphs.mjs';
import { bends, corners, crossingPoints, nodeHits, readPage, sharedRuns, toBoxes } from './lane-routes.mjs';
import { openBrowser } from './browser.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const corpusFile = path.join(here, '..', '..', 'tests', 'Diagramma.Tests', 'Fixtures', 'Conformance', 'mermaid13-corpus.json');
const types = ['agentflow', 'c4', 'class', 'er', 'flowchart', 'json', 'requirement', 'state', 'usecase'];
/** Drawings that rightly have other edges than Mermaid's, with the reason. */
const otherEdges = {
  'er-cases/er-cases/preprocessing 21': 'Mermaid takes the words `direction TB` in a label for a statement and draws nothing',
  'state-cases/state-cases/edge/direction anywhere': 'Mermaid takes the words `direction TB` in a label for a statement and draws nothing',
};

/** An edge's lines as one: what a label or a hop parted is joined by a straight line. */
export const closed = lines => lines.length ? [corners(lines.flat())] : lines;

const lengthOf = line => { let sum = 0; for (let i = 2; i < line.length; i += 2) sum += Math.hypot(line[i] - line[i - 2], line[i + 1] - line[i - 1]); return sum; };

/** How far an edge turns, in whole quarter turns. */
export function quarterTurns(lines) {
  let sum = 0, last = null;
  for (const line of lines.map(line => corners(line, 0.3))) {
    for (let i = 2; i < line.length; i += 2) {
      const x = line[i] - line[i - 2], y = line[i + 1] - line[i - 1];
      if (Math.hypot(x, y) < 0.05) continue;
      const angle = Math.atan2(y, x), turn = last === null ? 0 : Math.abs(angle - last);
      sum += Math.min(turn, 2 * Math.PI - turn);
      last = angle;
    }
  }
  return Math.round(sum / (Math.PI / 2));
}

/** Whether two drawings ({ edges, nodes }) are the same, wherever on the page: heads and marks cut a line shorter, so of two lines one lies on the other. */
export function sameDrawing(a, b) {
  if (a.nodes.length !== b.nodes.length || a.edges.length !== b.edges.length || !a.nodes.length) return false;
  const placed = ({ nodes, edges }) => {
    const x = Math.min(...nodes.map(node => node[0])), y = Math.min(...nodes.map(node => node[1])), move = points => points.map((value, i) => value - (i % 2 ? y : x));
    return { nodes: nodes.map(move), edges: edges.map(lines => lines.map(line => move(corners(line, 0.3)))) };
  };
  const one = placed(a), two = placed(b);
  if (!one.nodes.every(node => two.nodes.some(other => node.every((value, i) => Math.abs(value - other[i]) <= 1)))) return false;
  const distance = (x, y, lines) => {
    let least = Infinity;
    for (const line of lines) {
      for (let i = 0; i + 3 < line.length; i += 2) {
        const dx = line[i + 2] - line[i], dy = line[i + 3] - line[i + 1], along = Math.max(0, Math.min(1, ((x - line[i]) * dx + (y - line[i + 1]) * dy) / (dx * dx + dy * dy || 1)));
        least = Math.min(least, Math.hypot(x - line[i] - along * dx, y - line[i + 1] - along * dy));
      }
    }
    return least;
  };
  const on = (edge, other) => edge.every(line => { for (let i = 0; i < line.length; i += 2) if (distance(line[i], line[i + 1], other) > 1.5) return false; return true; });
  return one.edges.every(edge => two.edges.some(other => on(edge, other) || on(other, edge)));
}

/**
 * One drawing's counts, and the pairs behind them. `ends` holds each edge's [from, to] where the drawing names them: two edges
 * from one point are no trunk when they are known to start at different things, a frame and its member say.
 */
export function measure({ edges, nodes = [], ends = [] }) {
  const whole = edges.map(closed), lengths = whole.map(lines => lines.reduce((sum, line) => sum + lengthOf(line), 0));
  const same = (a, b, end) => ends[a]?.length !== 2 || ends[b]?.length !== 2 || ends[a][end] === ends[b][end];
  const own = ({ edge, node }) => {
    const [x0, y0, x1, y1] = nodes[node], line = whole[edge][0];
    return [[line[0], line[1]], [line.at(-2), line.at(-1)]].some(([x, y]) => x > x0 - 8 && x < x1 + 8 && y > y0 - 8 && y < y1 + 8);
  };
  const hits = nodeHits(whole, nodes), through = hits.filter(hit => !own(hit)), behind = hits.filter(own);
  const meant = run => run.start && same(run.a, run.b, 0) || run.end && same(run.a, run.b, 1);
  // The points read lie half a pixel apart, and tracks as much as 8 px apart stand off by a little less.
  const cramped = [...new Map(sharedRuns(whole, 10, 7.75, 1).filter(run => !meant(run)).map(run => [`${run.a},${run.b}`, run])).values()];
  const pairs = new Map();
  for (const run of sharedRuns(whole, 10)) {
    const trunk = meant(run), key = `${run.a},${run.b}`;
    const pair = pairs.get(key) ?? { a: run.a, b: run.b, track: 0, trunk: 0 };
    pair[trunk ? 'trunk' : 'track'] += run.length;
    pairs.set(key, pair);
  }
  const tracks = [...pairs.values()].filter(pair => pair.track), trunks = [...pairs.values()].filter(pair => pair.trunk);
  const twins = trunks.filter(pair => pair.trunk > Math.min(lengths[pair.a], lengths[pair.b]) - 10);
  const crossed = crossingPoints(toBoxes(whole, nodes));
  return {
    nodes: nodes.length, edges: edges.length, unread: edges.filter(lines => !lines.length).length, crossings: crossed.length, bends: edges.reduce((sum, lines) => sum + bends(lines), 0),
    turns: edges.reduce((sum, lines) => sum + quarterTurns(lines), 0),
    through: new Set(through.map(hit => hit.edge)).size, behind: new Set(behind.map(hit => hit.edge)).size,
    tracks: tracks.length, cramped: cramped.length, trunks: trunks.length, twins: twins.length,
    found: { crossed, through, behind, tracks, cramped, trunks, twins },
  };
}

/** Ours has a note's link as a line alone, no part: the dashed line with an end at a note's box. */
export const noteLinks = (dashed, notes) => dashed.filter(line => [[line[0], line[1]], [line.at(-2), line.at(-1)]].some(([x, y]) =>
  notes.some(([x0, y0, x1, y1]) => Math.max(x0 - x, x - x1, y0 - y, y - y1) > -4 && Math.max(x0 - x, x - x1, y0 - y, y - y1) < 4)));

// Runs in the page: the dashed open lines of ours, as polylines.
function readDashed() {
  return [...document.querySelectorAll('svg path')].filter(line => {
    const style = getComputedStyle(line);
    return style.fill === 'none' && style.strokeDasharray !== 'none' && !/z\s*$/i.test(line.getAttribute('d'));
  }).map(line => {
    const length = line.getTotalLength(), points = [];
    for (let i = 0, n = Math.max(1, Math.ceil(length * 2)); i <= n; i++) { const point = line.getPointAtLength(length * i / n); points.push(point.x, point.y); }
    return points;
  });
}

async function main() {
  const args = process.argv.slice(2), option = name => { const i = args.indexOf(name); return i < 0 ? null : args.splice(i, 2)[1]; };
  const out = option('--out'), json = option('--json'), compass = Number(option('--compass') ?? 0), generated = compass || Number(option('--generated') ?? 0);
  const wanted = option('--type')?.split(',') ?? (compass ? ['flowchart'] : generated ? generatedTypes : types);
  const builds = args.map(arg => { const at = arg.indexOf('='); return { name: arg.slice(0, at), exporter: arg.slice(at + 1) }; });
  if (!out || !process.env.CHROME_PATH || !builds.length || builds.some(build => !build.name || !existsSync(build.exporter)))
    throw new Error('Usage: CHROME_PATH=… node layered-routes.mjs --out <folder> [--generated <count> | --compass <count>] [--type a,b] [--json <file>] <name>=<Exporter.dll>…');
  // Hand drawn lines are sketched twice, off their route.
  const cases = (compass ? compassCases(compass) : generated ? generatedCases(generated) : JSON.parse(await readFile(corpusFile, 'utf8')).cases.filter(entry => entry.accepted)).filter(entry => wanted.includes(entry.module) && !/\blook["']?\s*:\s*["']?handDrawn/.test(entry.source));
  const sources = path.join(out, 'cases'), drawn = [];
  await mkdir(sources, { recursive: true });
  const { default: mermaid } = await import('mermaid13');
  mermaid.initialize({ startOnLoad: false });
  for (const [i, entry] of cases.entries()) {
    entry.name = String(i).padStart(4, '0');
    try { entry.svg = (await mermaid.render(`layered-${i}`, entry.source)).svg; } catch { continue; }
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
  const failures = [], rows = new Map(), left = drawn.values();
  // Reading a drawing is waiting for the browser: a few pages, a process each, take the drawings in turn.
  const read = async () => {
    const page = await (await browser.createBrowserContext()).newPage();
    for (const entry of left) {
      await page.setContent(`<body style="margin:0">${entry.svg}`);
      const mermaids = await page.evaluate(readPage, null);
      const row = { type: entry.module, id: entry.id, name: entry.name, sides: { 13: { ...measure(mermaids), same: 1 } } };
      for (const build of builds) {
        const file = path.join(build.folder, `${entry.name}.parts.json`);
        if (!existsSync(file)) { failures.push(`${entry.id}: not drawn by ${build.name}`); continue; }
        const parts = JSON.parse(await readFile(file, 'utf8')), edges = parts.filter(part => part.Kind === 'Edge');
        // A JSON or YAML table is one box: its rows are parts of their own, inside it.
        const boxes = kind => parts.filter(part => part.Kind === kind && (entry.module !== 'json' || part.From < 0)).map(({ Bounds: [x, y, width, height] }) => [x, y, x + width, y + height]);
        const notes = boxes('Note');
        let links = [];
        if (notes.length) {
          await page.setContent(`<body style="margin:0">${await readFile(path.join(build.folder, `${entry.name}.svg`), 'utf8')}`);
          links = noteLinks(await page.evaluate(readDashed), notes);
        }
        const ours = {
          nodes: [...boxes('Node'), ...notes], edges: [...edges.map(part => (part.Lines ?? []).filter(line => line.length >= 4)), ...links.map(line => [line])],
          ends: edges.map(part => [part.From, part.To]),
        };
        row.sides[build.name] = { ...measure(ours), same: sameDrawing(ours, mermaids) ? 1 : 0 };
      }
      const sides = Object.entries(row.sides);
      if (!otherEdges[entry.id] && (new Set(sides.map(([, side]) => side.edges)).size > 1 || sides.some(([, side]) => side.unread)))
        failures.push(`${entry.id}: ${sides.map(([key, side]) => `${key} ${side.edges} edges${side.unread ? `, ${side.unread} without a line` : ''}`).join('; ')}`);
      rows.set(entry, row);
    }
  };
  try { await Promise.all(Array.from({ length: 8 }, read)); } finally { await browser.close(); }
  const table = drawn.map(entry => rows.get(entry));
  failures.sort();
  if (json) await writeFile(json, JSON.stringify(table));
  const counts = ['nodes', 'edges', 'crossings', 'bends', 'turns', 'through', 'behind', 'tracks', 'cramped', 'trunks', 'twins', 'same'], names = ['13', ...builds.map(build => build.name)];
  const total = (rows, side, count) => rows.reduce((sum, row) => sum + (row.sides[side]?.[count] ?? 0), 0);
  console.log(`${'type'.padEnd(12)}${'drawings'.padStart(9)}  ${counts.map(count => count.padStart(16)).join('')}   (each: ${names.join(' / ')})`);
  for (const type of [...wanted, 'all']) {
    const rows = type === 'all' ? table : table.filter(row => row.type === type);
    console.log(`${type.padEnd(12)}${String(rows.length).padStart(9)}  ${counts.map(count => names.map(name => total(rows, name, count)).join(' / ').padStart(16)).join('')}`);
    if (type !== 'all' && !total(rows, '13', 'edges')) failures.push(`${type}: no edge read`);
  }
  // The corpus has its own names and differences; of these graphs every one that Mermaid draws better is worth a look.
  if (generated) {
    for (const count of ['crossings', 'through', 'behind', 'tracks', 'cramped', 'turns']) {
      const worse = table.filter(row => row.sides[names[1]]?.[count] > row.sides[13][count]), better = table.filter(row => row.sides[names[1]]?.[count] < row.sides[13][count]);
      console.log(`${count}: ${worse.length} worse than 13, ${better.length} better${worse.length ? `: ${worse.map(row => `${row.id.slice(10)} ${row.sides[names[1]][count]}/${row.sides[13][count]}`).join(', ')}` : ''}`);
    }
  }
  if (failures.length) {
    console.error(`${failures.join('\n')}\n${failures.length} drawings do not have the same edges read on every side.`);
    process.exitCode = 1;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) await main();
