// The smallest graph Diagramma refuses and Mermaid 13 draws, per type, shape, engine and output: growing-graphs.mjs grows each graph
// until Diagramma refuses it, and Mermaid 13 is asked to draw that one. Sources stay within Mermaid's 50,000 characters, options are
// the defaults, text is asked for at 160 columns. mermaid13-refusals.json records the rows, so that a later limit cannot take away
// what draws today.
//   node refusals.mjs                       fails when a graph is refused that is smaller than the recorded one, or was drawn
//   node refusals.mjs --write               records the rows (review the diff)
//   node refusals.mjs --only text/default   one output and engine (text or svg; default, grid, tidy-tree)
//   node refusals.mjs --out DIRECTORY       also writes each refused source there
// Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build.
import { mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { growingGraph, growingShapes, growingTypes, hasShape } from './growing-graphs.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const baselinePath = path.join(here, '../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-refusals.json');
const maxSource = 50_000, maxLinks = 5_000;
/** The outputs and engines asked. Text has one layout, whatever engine a source names. */
export const targets = ['text/default', 'svg/default', 'svg/grid', 'svg/tidy-tree'];

/** The sizes tried, each about a tenth over the one before. */
export const sizes = (() => { const all = []; for (let n = 4; n <= 10_000; n = Math.max(n + 1, Math.round(n * 1.1))) all.push(n); return all; })();

/** A row's place in the table. */
export const keyOf = row => `${row.target} ${row.type} ${row.shape}`;

/** What `rows` lost against `recorded`: graphs refused that were drawn, or at a smaller size. */
export function losses(rows, recorded) {
  const before = new Map(recorded.map(row => [keyOf(row), row]));
  return rows.filter(row => !before.has(keyOf(row)) || row.nodes < before.get(keyOf(row)).nodes);
}

/** The exit code of a source Mermaid 13 refuses; any other failure is this tool's own. */
const refusedExit = 3;

/** Whether Mermaid 13 draws `source`, asked in a process of its own, as nothing else ends a render that takes too long. */
export function drawnByMermaid(source, text, seconds = 60) {
  try {
    execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--draw', text ? 'text' : 'svg'], { input: source, stdio: ['pipe', 'ignore', 'inherit'], timeout: seconds * 1000 });
    return 'draws it';
  } catch (error) {
    if (error.code === 'ETIMEDOUT') return `has not drawn it after ${seconds} s`;
    if (error.status === refusedExit) return 'refuses it too';
    throw error;
  }
}

/** The other side of drawnByMermaid: draws standard input. */
async function draw(text) {
  const { createMermaid } = await import('mermaid13');
  const mermaid = createMermaid(), call = text ? { format: 'ascii', config: { ascii: { maxWidth: 160 } } } : {};
  mermaid.initialize({ deterministic: true });
  const source = readFileSync(0, 'utf8');
  try {
    await mermaid.prepare(source, call);
    mermaid.renderSync(source, call);
  } catch { process.exitCode = refusedExit; }
}

async function main() {
  const args = process.argv.slice(2), option = name => { const at = args.indexOf(name); return at < 0 ? null : args[at + 1]; };
  const only = option('--only'), out = option('--out');
  if (only && !targets.includes(only)) throw new Error(`--only takes one of ${targets.join(', ')}`);
  const cases = [];
  for (const target of only ? [only] : targets) for (const type of growingTypes) for (const shape of Object.keys(growingShapes)) {
    const engine = target.split('/')[1], graphs = [];
    // A swimlane has a layout of its own.
    if (!hasShape(type, shape) || (type === 'swimlane' && engine !== 'default')) continue;
    for (const n of sizes) {
      const graph = growingGraph(type, engine, shape, n);
      if (graph.source.length > maxSource || graph.links > maxLinks) break;
      graphs.push({ nodes: n, ...graph });
    }
    cases.push({ id: `${target} ${type} ${shape}`, target, type, shape, text: target.startsWith('text'), graphs });
  }
  const work = await mkdtemp(path.join(tmpdir(), 'diagramma-refusals-'));
  let answers;
  try {
    let exporter = process.env.DIAGRAMMA_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter'), '-c', 'Release', '-v', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Release/net10.0/Diagramma.Exporter.dll');
    }
    await writeFile(path.join(work, 'cases.json'), JSON.stringify(cases.map(({ id, text, graphs }) => ({ id, text, sources: graphs.map(graph => graph.source) }))));
    execFileSync('dotnet', [exporter, '--refusals', path.join(work, 'cases.json'), path.join(work, 'answers.json')], { stdio: 'inherit' });
    answers = JSON.parse(await readFile(path.join(work, 'answers.json'), 'utf8'));
  } finally {
    await rm(work, { recursive: true, force: true });
  }
  if (out) await mkdir(out, { recursive: true });
  const rows = [];
  for (const [i, { id, target, type, shape, text, graphs }] of cases.entries()) {
    const { refused, message, slowest, slowestAt } = answers[i];
    if (refused < 0) {
      console.log(`${id}: draws to ${graphs.at(-1).nodes} nodes, ${graphs.at(-1).links} links (slowest ${slowest} ms, at ${graphs[slowestAt].nodes} nodes)`);
      continue;
    }
    const { nodes, links, source } = graphs[refused];
    if (out) await writeFile(path.join(out, `${id.replace(/[ /]/g, '-')}-${nodes}.mmd`), source);
    const answer = drawnByMermaid(source, text);
    console.log(`${id}: refused at ${nodes} nodes, ${links} links (${message}); Mermaid 13 ${answer}`);
    if (answer === 'draws it') rows.push({ target, type, shape, nodes, links, message });
  }
  const recorded = JSON.parse(await readFile(baselinePath, 'utf8').catch(() => '[]')), kept = only ? recorded.filter(row => row.target !== only) : [];
  if (args.includes('--write')) {
    await writeFile(baselinePath, `[\n${[...kept, ...rows].map(row => `  ${JSON.stringify(row)}`).join(',\n')}\n]\n`);
    console.log(`${rows.length} rows recorded`);
    return;
  }
  const lost = losses(rows, recorded);
  for (const row of lost) console.log(`LOST ${keyOf(row)}: refused at ${row.nodes} nodes, recorded ${recorded.find(before => keyOf(before) === keyOf(row))?.nodes ?? 'as drawn'}`);
  console.log(`${rows.length} rows, ${lost.length} lost against ${path.basename(baselinePath)}`);
  if (lost.length) process.exitCode = 1;
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href)
  await (process.argv[2] === '--draw' ? draw(process.argv[3] === 'text') : main());
