/**
 * How the lines of the architecture drawings run, in Mermaid 13 and in one or more builds of the Exporter, over every architecture
 * source of the conformance corpus and the fixtures, and 150 sources made from a fixed seed (3 to 15 services, 0 to 4 groups, some
 * nested, sides chosen freely, labels on some):
 *   CHROME_PATH=… node architecture-routes.mjs --out <folder> [--json <file>] now=<Diagramma.Exporter.dll> [before=<Diagramma.Exporter.dll>]
 *   crossings   places where one line gets from one side of another to the other side;
 *   bends       corners;
 *   through     lines through the box of a service or a junction's point, their own ends' included;
 *   shared      pairs of lines on one track for more than 10 px other than from an end the two share;
 *   titles      lines through a group's title.
 * Then one line for every drawing where the last build named is worse than Mermaid in any of them.
 */
import { spawnSync } from 'node:child_process';
import { mkdir, readFile, readdir, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { bends, corners, crossingPoints, nodeHits, overBoxes, readPage, sharedRuns, toBoxes } from './lane-routes.mjs';
import { openBrowser } from './browser.mjs';

const here = path.dirname(fileURLToPath(import.meta.url)), fixtures = path.join(here, '..', '..', 'tests', 'Diagramma.Tests', 'Fixtures');
export const counts = ['crossings', 'bends', 'through', 'shared', 'titles'];

/** Architecture sources from a seed, the same on every machine. */
export function generated(count = 150, seed = 13) {
  const next = n => { seed = (Math.imul(seed, 1103515245) + 12345) >>> 0; return (seed >>> 16) % n; };
  return Array.from({ length: count }, (_, i) => {
    const services = 3 + next(13), groups = next(5), lines = ['architecture-beta'];
    for (let g = 0; g < groups; g++) lines.push(`  group g${g}(cloud)[Zone ${g}]${g && next(3) === 0 ? ` in g${next(g)}` : ''}`);
    for (let s = 0; s < services; s++) {
      const inside = groups && next(3) ? ` in g${next(groups)}` : '';
      lines.push(next(10) === 0 ? `  junction s${s}${inside}` : `  service s${s}(server)[Unit ${s}]${inside}`);
    }
    for (let e = 0, n = services - 1 + next(Math.ceil(services / 2)); e < n; e++) {
      const to = e + 1 < services ? e + 1 : next(services), other = e + 1 < services ? next(to) : next(services - 1), from = other === to ? services - 1 : other;
      // Mostly facing sides, as people write them; the rest any two.
      const side = next(4), across = next(4) ? 'RLBT'['LRTB'.indexOf('LRTB'[side])] : 'LRTB'[next(4)];
      lines.push(`  s${from}:${'LRTB'[side]} ${next(4) ? '--' : `-[note ${e}]-`}${next(2) ? '>' : ''} ${across}:s${to}`);
    }
    return { name: `made-${String(i).padStart(3, '0')}`, source: `${lines.join('\n')}\n` };
  });
}

/** Every distinct architecture source of the conformance corpus, the comparison fixtures and the fixture document, then the made ones. */
export async function sources() {
  const found = [], isOne = source => /^\s*architecture(-beta)?\b/m.test(source) && !/\blook["']?\s*:\s*["']?handDrawn/.test(source);
  for (const entry of JSON.parse(await readFile(path.join(fixtures, 'Conformance', 'mermaid13-corpus.json'), 'utf8')).cases)
    if (entry.accepted && entry.module === 'architecture' && isOne(entry.source)) found.push({ name: entry.id, source: entry.source });
  for (const file of (await readdir(path.join(fixtures, 'Comparison'))).sort())
    if (/^architecture.*\.mmd$/.test(file)) found.push({ name: file, source: await readFile(path.join(fixtures, 'Comparison', file), 'utf8') });
  const blocks = [...(await readFile(path.join(fixtures, 'mermaid.md'), 'utf8')).matchAll(/^```mermaid\r?\n([\s\S]*?)^```/gm)].map(match => match[1]);
  blocks.forEach((source, i) => { if (isOne(source)) found.push({ name: `mermaid.md block ${i + 1}`, source }); });
  const seen = new Set();
  return [...found, ...generated()].filter(({ source }) => !seen.has(source) && seen.add(source));
}

/** The pairs of lines on one track for more than 10 px other than from an end they share, whichever way each is written. */
export function apartTracks(edges) {
  const n = edges.length, back = edges.map(lines => lines.map(line => Array.from({ length: line.length }, (_, i) => line[line.length - 2 - (i & ~1) + (i & 1)])).reverse());
  const pairs = new Map();
  for (const run of sharedRuns([...edges, ...back], 10)) {
    if (run.a >= n || run.b % n <= run.a) continue;
    const key = `${run.a},${run.b % n}`, meets = run.start || run.end;
    pairs.set(key, (pairs.get(key) ?? 0) + (run.b < n ? run.length : 0) - (meets ? run.length : 0));
  }
  return [...pairs].filter(([, length]) => length > 10).map(([key]) => key);
}

/** One drawing's counts. */
export function measure({ edges, nodes, titles }) {
  const whole = edges.map(lines => lines.length ? [corners(lines.flat())] : lines);
  return {
    edges: edges.length, unread: whole.filter(lines => !lines.length).length,
    crossings: crossingPoints(toBoxes(whole, nodes)).length,
    bends: whole.reduce((sum, lines) => sum + bends(lines), 0),
    through: new Set(nodeHits(whole, nodes).map(hit => hit.edge)).size,
    shared: apartTracks(whole).length,
    titles: overBoxes(whole, titles),
  };
}

/** Mermaid's lines and boxes: a service's box is its picture's place with the size ours has, a junction's is about the end of a line on it. */
export function readMermaid(svg, parts) {
  const id = text => text.replaceAll('&gt;', '>').replaceAll('&amp;', '&');
  const edges = [...svg.matchAll(/<path class="edge" data-id="([^"]*)"[^>]*? d="([^"]*)"/g)].map(([, name, d]) => ({ name: id(name), line: (d.match(/-?[\d.]+(?:e-?\d+)?/g) ?? []).map(Number) }));
  const places = new Map([...svg.matchAll(/<g class="architecture-service" data-id="service:([^"]*)"[^>]*? transform="translate\(([-\d.]+),([-\d.]+)\)"/g)].map(([, name, x, y]) => [id(name), [+x, +y]]));
  const icon = +(/<rect width="([\d.]+)"/.exec(svg)?.[1] ?? 80);
  const nodes = parts.filter(part => part.Kind === 'Node').flatMap(({ Id, Bounds: [, , width, height] }) => {
    const place = places.get(Id);
    if (place) return [[place[0] + (icon - width) / 2, place[1], place[0] + (icon + width) / 2, place[1] + height]];
    for (const { name, line } of edges) {
      const [from, to] = name.replace(/^edge:|@\d+$/g, '').split('->');
      const at = from === Id ? [line[0], line[1]] : to === Id ? line.slice(-2) : null;
      if (at) return [[at[0] - 4, at[1] - 4, at[0] + 4, at[1] + 4]];
    }
    return [];
  });
  return { edges: edges.map(({ line }) => line.length >= 4 ? [line] : []), nodes };
}

async function main() {
  const args = process.argv.slice(2), option = name => { const i = args.indexOf(name); return i < 0 ? null : args.splice(i, 2)[1]; };
  const out = option('--out'), json = option('--json');
  const builds = args.map(arg => { const at = arg.indexOf('='); return { name: arg.slice(0, at), exporter: arg.slice(at + 1) }; });
  if (!out || !process.env.CHROME_PATH || !builds.length || builds.some(build => !build.name || !existsSync(build.exporter)))
    throw new Error('Usage: CHROME_PATH=… node architecture-routes.mjs --out <folder> [--json <file>] <name>=<Diagramma.Exporter.dll>…');
  const { default: mermaid } = await import('mermaid13');
  mermaid.initialize({ startOnLoad: false });
  const cases = path.join(out, 'cases'), drawn = [];
  await mkdir(cases, { recursive: true });
  for (const [i, entry] of (await sources()).entries()) {
    entry.file = String(i).padStart(4, '0');
    try { entry.svg = (await mermaid.render(`routes-${i}`, entry.source)).svg; } catch { continue; } // Refused by Mermaid 13.
    await writeFile(path.join(cases, `${entry.file}.mmd`), entry.source);
    await writeFile(path.join(cases, `${entry.file}.mermaid.svg`), entry.svg);
    drawn.push(entry);
  }
  for (const build of builds) {
    build.folder = path.join(out, build.name);
    const run = spawnSync('dotnet', [build.exporter, cases, build.folder, '--available-width', '1000000', '--parts'], { encoding: 'utf8', maxBuffer: 1 << 28 });
    if (run.status > 1 || run.error) throw new Error(run.error?.message ?? run.stderr);
  }
  const browser = await openBrowser();
  const failures = [], table = [];
  try {
    const page = await browser.newPage();
    const read = async (svg, names) => { if (!names.length) return []; await page.setContent(`<body style="margin:0">${svg}`); return (await page.evaluate(readPage, names)).titles; };
    for (const entry of drawn) {
      const row = { name: entry.name, file: entry.file, sides: {} };
      for (const build of builds) {
        const file = path.join(build.folder, entry.file);
        if (!existsSync(`${file}.parts.json`)) { failures.push(`${entry.name}: not drawn by ${build.name}`); continue; }
        const parts = JSON.parse(await readFile(`${file}.parts.json`, 'utf8')), names = parts.filter(part => part.Kind === 'Group' && part.Text).map(part => part.Text);
        row.sides[13] ??= measure({ ...readMermaid(entry.svg, parts), titles: await read(entry.svg, names) });
        row.sides[build.name] = measure({
          edges: parts.filter(part => part.Kind === 'Edge').map(part => (part.Lines ?? []).filter(line => line.length >= 4)),
          nodes: parts.filter(part => part.Kind === 'Node').map(({ Bounds: [x, y, width, height] }) => [x, y, x + width, y + height]),
          titles: await read(await readFile(`${file}.svg`, 'utf8'), names),
        });
      }
      const sides = Object.entries(row.sides);
      if (new Set(sides.map(([, side]) => side.edges)).size > 1 || sides.some(([, side]) => side.unread))
        failures.push(`${entry.name}: ${sides.map(([key, side]) => `${key} ${side.edges} edges${side.unread ? `, ${side.unread} without a line` : ''}`).join('; ')}`);
      table.push(row);
    }
  } finally { await browser.close(); }
  if (json) await writeFile(json, JSON.stringify(table));
  const names = ['13', ...builds.map(build => build.name)], last = names.at(-1);
  for (const [title, rows] of [['corpus and fixtures', table.filter(row => !row.name.startsWith('made-'))], ['made', table.filter(row => row.name.startsWith('made-'))]])
    for (const name of names)
      console.log(`${title}, ${name}: ${rows.length} drawings, ${['edges', ...counts].map(count => `${count} ${rows.reduce((sum, row) => sum + (row.sides[name]?.[count] ?? 0), 0)}`).join(', ')}`);
  const worse = table.map(row => [row, counts.filter(count => row.sides[last]?.[count] > row.sides[13][count])]).filter(([, found]) => found.length);
  for (const [row, found] of worse)
    console.log(`${row.file} ${row.name}: ${counts.map(count => `${count} ${row.sides[13][count]}/${row.sides[last][count]}${found.includes(count) ? '*' : ''}`).join(', ')}`);
  console.log(`${worse.length} of ${table.length} drawings are worse than Mermaid 13's in a count: ${counts.map(count => `${count} ${worse.filter(([, found]) => found.includes(count)).length}`).join(', ')}`);
  if (failures.length) {
    console.error(`${failures.join('\n')}\n${failures.length} drawings do not have the same edges read on every side.`);
    process.exitCode = 1;
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) await main();
