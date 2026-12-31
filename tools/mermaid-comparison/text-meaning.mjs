// Text output meaning parity over the meaning corpus (the conformance corpus and meaning-sources.mjs): every source both
// Mermaid 13 and Diagramma draw as text is drawn by both in the Unicode charset (Mermaid's `format: 'ascii'`, Diagramma's
// Scene.ToText, both at 160 columns) and read back for its meaning, from the characters alone:
//   - text: the letters and digits the drawing writes, as a multiset. A label, value, number or name drawn by one side
//     and not the other shows as missing or extra characters; where each stands, how it wraps, and the glyphs between
//     are the layout's.
//   - order (sequence, zenuml): the letters and digits in reading order (top to bottom, then left to right), with the
//     participant headers taken off, so the messages, notes and fragments must come in the same order.
//   - marks (the types that join things with lines): each edge's or message's heads and its line, solid, dotted or thick
//     (text-marks.mjs), kept apart from the differences above: `marks` counts them per type and lists the cases that differ,
//     with the reason per case in `marksKnown`. `ascii` lists the heads and lines the two write differently in ASCII.
//   - places (the types whose lines carry labels): where each label stands, by its own line and off everything else, in both
//     drawings (text-places.mjs). `places` counts them per type and lists the cases with a label of ours misplaced, with
//     what Mermaid 13 misplaces there and the reason.
// Flowchart and ER drawings are compared fact by fact (nodes, edges with their ends, groups) by Mermaid13AsciiMeaningTests.
// A case that differs is listed in `cases` until fixed.
//   node text-meaning.mjs            fails when the differences differ from the recorded baseline
//   node text-meaning.mjs --write    records the baseline (review the diff)
//   node text-meaning.mjs --show MODULE [N]   prints N differing cases of one module with both drawings
//   node text-meaning.mjs --marks MODULE [N]  the same for its heads and lines
//   node text-meaning.mjs --places MODULE [N] the same for its labels' places
// Why a case differs is told per case, never per type: `cause` is the ruling text-causes.mjs finds to explain all of it from the two
// drawings, and a case no ruling explains has a `reason` written by hand. One without either, or whose ruling changed, fails.
// Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build.
import { readFile, writeFile, mkdtemp, rm } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createMermaid } from 'mermaid13';
import { moduleOf, sources } from './meaning-sources.mjs';
import { causeOf } from './text-causes.mjs';
import { asciiMarks, compareAscii, compareMarks, connected, linkCells, mermaidGrid } from './text-marks.mjs';
import { comparePlaces, labelled } from './text-places.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const fixtures = path.join(here, '../../tests/Diagramma.Tests/Fixtures/Conformance');
const baselinePath = path.join(fixtures, 'mermaid13-text-meaning.json');
// Mermaid formats gantt axis dates in local time: run it in UTC so every machine records the same baseline.
process.env.TZ = 'UTC';
// Mermaid reads today's date (gantt's today marker and the date parts a dateFormat leaves out): pin it to the Exporter's
// Now, so the baseline does not change from one day to the next.
const pinnedNow = Date.UTC(2026, 0, 7);
const RealDate = Date;
globalThis.Date = class extends RealDate {
  constructor(...args) { if (args.length === 0) super(pinnedNow); else super(...args); }
  static now() { return pinnedNow; }
};
const mermaid = createMermaid();
mermaid.initialize({ deterministic: true });
console.warn = () => {};
console.error = () => {};

/** Types whose drawing is read for its order too: a timeline of messages, top to bottom. */
export const ordered = new Set(['sequence', 'zenuml']);

/**
 * Mermaid 13's Unicode text drawing, or null when it rejects the source or has no text for it. With `styled`, the whole result:
 * `{ text, styledRows, ascii }`, who owns each cell and the ASCII drawing too.
 */
export async function mermaidText(source, styled = false) {
  const call = charset => ({ format: 'ascii', styled, config: { ascii: { charset, maxWidth: 160 } } });
  try {
    await mermaid.prepare(source, call('unicode'));
    const { text = null, styledRows } = mermaid.renderSync(source, call('unicode'));
    return styled && text !== null ? { text, styledRows, ascii: mermaid.renderSync(source, { ...call('ascii'), styled: false }).text } : text;
  } catch {
    return null;
  }
}

const drawnWithMarks = module => connected.has(module) || labelled.has(module);

/**
 * A JSON reviver that leaves out the isolates (FSI, PDI) Diagramma puts round a label with a BiDi control: they take no cell and mean
 * nothing about the diagram, and Mermaid 13 writes none.
 */
export const withoutIsolates = (_, value) => typeof value === 'string' ? value.replace(/[\u2068\u2069]/g, '') : value;

/** Diagramma's text of each case by id: `text`, or `error`. */
export async function diagrammaText(cases) {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-text-'));
  try {
    const input = path.join(directory, 'in.json'), output = path.join(directory, 'out.json');
    await writeFile(input, JSON.stringify(cases.map(({ id, source, module }) => ({ id, source, ...(drawnWithMarks(module) ? { marks: true } : {}) }))));
    let exporter = process.env.DIAGRAMMA_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
    }
    execFileSync('dotnet', [exporter, '--text-cases', input, output], { stdio: 'inherit' });
    return new Map(JSON.parse(await readFile(output, 'utf8'), withoutIsolates).map(entry => [entry.id, entry]));
  } finally { await rm(directory, { recursive: true, force: true }); }
}

const letters = /[\p{L}\p{N}]/gu;
const words = /[\p{L}\p{N}]+/gu;

/** The letters and digits of a drawing, counted. */
export function characters(text) {
  const counts = new Map();
  for (const [c] of text.matchAll(letters)) counts.set(c, (counts.get(c) ?? 0) + 1);
  return counts;
}

/** What one count has more of than the other, as a sorted string. */
function surplus(a, b) {
  let out = '';
  for (const [c, n] of a) out += c.repeat(Math.max(0, n - (b.get(c) ?? 0)));
  return [...out].sort().join('');
}

/** The letters and digits below the participant headers (the first row with a box's bottom), in reading order: a wrapped label keeps its order. */
export function timeline(text) {
  const rows = text.split('\n');
  const start = rows.findIndex(row => /[└╰]/.test(row)) + 1;
  let out = '';
  for (const row of rows.slice(start)) for (const [c] of row.matchAll(letters)) out += c;
  return out;
}

/** The meaning differences between two drawings of one type; empty when they say the same. */
export function compareText(module, expected, actual) {
  // A crow's foot over an entity is a Greek capital, one under it a V alone, and text-marks.mjs reads them.
  if (module === 'er') [expected, actual] = [expected, actual].map(text => text.replaceAll('Λ', ' ').replace(/(?<![\p{L}\p{N}])V(?![\p{L}\p{N}])/gu, ' '));
  // A link the drawing has no room for is listed under it, with its place in cells.
  [expected, actual] = [expected, actual].map(text => text.replace(/^(\s*× )\(\d+,\d+\)/gm, '$1'));
  const a = characters(expected), b = characters(actual), differences = {};
  const missing = surplus(a, b), extra = surplus(b, a);
  if (missing || extra) differences.text = { ...(missing ? { missing } : {}), ...(extra ? { extra } : {}) };
  if (!differences.text && ordered.has(module)) {
    const first = timeline(expected), second = timeline(actual);
    if (!second.includes(first) && !first.includes(second)) differences.order = true;
  }
  return differences;
}

const readConformance = async () => JSON.parse(await readFile(path.join(fixtures, 'mermaid13-corpus.json'), 'utf8'));

export async function run({ modules } = {}) {
  const corpus = await readConformance();
  const known = new Set(JSON.parse(await readFile(path.join(fixtures, 'mermaid13-mismatches.json'), 'utf8')).mismatches.map(entry => entry.id));
  const all = corpus.cases.filter(entry => entry.accepted && entry.rendered !== false && !known.has(entry.id));
  for (const { cases } of Object.values(await sources()))
    for (const entry of cases) all.push({ ...entry, module: entry.module ?? moduleOf(mermaid, entry.source) });
  const listed = all.filter(entry => !modules || modules.includes(entry.module));
  const drawn = [], counts = { cases: listed.length, compared: 0, 'mermaid-no-text': 0, 'diagramma-no-text': 0 };
  for (const entry of listed) {
    const drawing = await mermaidText(entry.source, drawnWithMarks(entry.module));
    if (drawing === null) counts['mermaid-no-text']++;
    else drawn.push({ ...entry, ...(typeof drawing === 'string' ? { mermaid: drawing } : { mermaid: drawing.text, styledRows: drawing.styledRows, ascii: drawing.ascii }) });
  }
  const ours = await diagrammaText(drawn), results = [], ascii = new Map();
  for (const entry of drawn) {
    const result = ours.get(entry.id);
    if (typeof result?.text !== 'string') { counts['diagramma-no-text']++; continue; }
    counts.compared++;
    const grid = entry.styledRows && mermaidGrid(entry.mermaid, entry.styledRows);
    const marks = connected.has(entry.module) ? compareMarks(entry.module, { text: entry.mermaid, styledRows: entry.styledRows }, result) : undefined;
    if (marks) {
      const [first, second] = ascii.get(entry.module) ?? ascii.set(entry.module, [{}, {}]).get(entry.module), er = entry.module === 'er';
      asciiMarks(first, entry.mermaid, entry.ascii, (x, y) => grid.role(x, y) === 'c', er);
      asciiMarks(second, result.text, result.ascii, linkCells(result.marks), er);
    }
    results.push({ id: entry.id, module: entry.module, source: entry.source, mermaid: entry.mermaid, diagramma: result.text,
      differences: compareText(entry.module, entry.mermaid, result.text), marks, places: labelled.has(entry.module) ? comparePlaces(entry.module, grid, result) : null });
  }
  return { results, counts, ascii: Object.fromEntries([...ascii].map(([module, [first, second]]) => [module, compareAscii(first, second)])
    .filter(([, differences]) => Object.keys(differences).length).sort(([a], [b]) => a.localeCompare(b))) };
}

export const summary = results => [...Map.groupBy(results, result => result.module)].sort(([a], [b]) => a.localeCompare(b)).map(([module, list]) => {
  const differing = list.filter(result => Object.keys(result.differences).length);
  return { module, cases: list.length, same: list.length - differing.length,
    text: differing.filter(result => result.differences.text).length, order: differing.filter(result => result.differences.order).length };
});

/** The heads and lines compared per type: edges read on both sides, edges read on one only, and the cases that differ. */
export const marksSummary = results => [...Map.groupBy(results.filter(result => result.marks), result => result.module)].sort(([a], [b]) => a.localeCompare(b)).map(([module, list]) => ({
  module, cases: list.length, edges: list.reduce((sum, result) => sum + result.marks.compared, 0), unread: list.reduce((sum, result) => sum + result.marks.unread, 0),
  heads: list.reduce((sum, result) => sum + (result.marks.differences.heads?.length ?? 0), 0), lines: list.reduce((sum, result) => sum + (result.marks.differences.lines?.length ?? 0), 0),
  differing: list.filter(result => Object.keys(result.marks.differences).length).length }));

const count = (list, fault) => list.filter(text => text.includes(fault)).length;
/** The labels of edges and messages per type: how many each side's were found, and how many stand away from their line, over something or against another label, ours and Mermaid 13's. */
export const placesSummary = results => [...Map.groupBy(results.filter(result => result.places), result => result.module)].sort(([a], [b]) => a.localeCompare(b)).map(([module, list]) => {
  const ours = list.flatMap(result => result.places.faults), theirs = list.flatMap(result => result.places.mermaid), sum = name => list.reduce((total, result) => total + result.places[name], 0);
  const faults = found => ({ away: count(found, 'away '), over: count(found, 'over '), touching: count(found, 'touching') });
  return { module, labels: sum('labels'), read: sum('read'), ...faults(ours), mermaid: { read: sum('mermaidRead'), ...faults(theirs) } };
});

/** The `places` part of the baseline: a case keeps the reason recorded for it. */
function placesText(table, cases, baseline) {
  const reasons = new Map(baseline.cases.map(entry => [entry.id, entry.reason]));
  return `{"policy":${JSON.stringify('Where the label of every edge and message stands (text-places.mjs): labels found, those away from their line, over something '
    + 'else and against another label, ours and Mermaid 13\'s, and the cases with one of ours misplaced, each with its reason.')},\n"summary":${
    JSON.stringify(Object.fromEntries(table.map(({ module, ...row }) => [module, row])))},\n"cases":[\n${
    cases.map(entry => ' ' + JSON.stringify({ ...entry, reason: reasons.get(entry.id) ?? 'unreviewed' })).join(',\n')}\n]}`;
}

/** What changed from the baseline: a case's misplaced labels, or fewer labels found, which would hide a fault. */
export function changedPlaces(table, cases, baseline) {
  const before = new Map(baseline.cases.map(entry => [entry.id, JSON.stringify(entry.faults)])), after = new Map(cases.map(entry => [entry.id, JSON.stringify(entry.faults)]));
  const changed = [...new Set([...before.keys(), ...after.keys()])].filter(id => before.get(id) !== after.get(id))
    .map(id => `${id}: ${before.get(id) ?? 'none'} -> ${after.get(id) ?? 'none'}`);
  for (const { module, read } of table)
    if (read < (baseline.summary[module]?.read ?? 0)) changed.push(`${module}: ${baseline.summary[module].read} labels found -> ${read}`);
  return changed;
}

/** The `marks` part of the baseline: a case keeps the reason recorded for it. */
function marksText(table, cases, ascii, baseline) {
  const reasons = new Map(baseline.cases.map(entry => [entry.id, entry.reason]));
  const lines = cases.map(entry => ' ' + JSON.stringify({ ...entry, reason: reasons.get(entry.id) ?? 'unreviewed' }));
  return `{"policy":${JSON.stringify('The heads and the line of every edge and message (text-marks.mjs): edges read on both sides, edges read on one only, '
    + 'whose cases have their marks counted instead, and the cases that differ, each with its reason.')},\n"summary":${
    JSON.stringify(Object.fromEntries(table.map(({ module, ...row }) => [module, row])))},\n"ascii":${JSON.stringify(ascii)},\n"cases":[\n${lines.join(',\n')}\n]}`;
}

/** What changed from the baseline: a case's heads or lines, how a mark is written in ASCII, or fewer edges read, which would hide a fault. */
export function changedMarks(table, cases, ascii, baseline) {
  const before = new Map(baseline.cases.map(entry => [entry.id, JSON.stringify(entry.differences)]));
  const after = new Map(cases.map(entry => [entry.id, JSON.stringify(entry.differences)]));
  const changed = [...new Set([...before.keys(), ...after.keys()])].filter(id => before.get(id) !== after.get(id))
    .map(id => `${id}: ${before.get(id) ?? 'same'} -> ${after.get(id) ?? 'same'}`);
  for (const module of new Set([...Object.keys(baseline.ascii), ...Object.keys(ascii)])) {
    const [a, b] = [JSON.stringify(baseline.ascii[module] ?? {}), JSON.stringify(ascii[module] ?? {})];
    if (a !== b) changed.push(`${module} in ASCII: ${a} -> ${b}`);
  }
  for (const { module, edges } of table)
    if (edges < (baseline.summary[module]?.edges ?? 0)) changed.push(`${module}: ${baseline.summary[module].edges} edges read -> ${edges}`);
  return changed;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const asked = ['--marks', '--places', '--show'].find(name => process.argv.includes(name)), show = process.argv.indexOf(asked ?? '--show');
  const differencesOf = result => (asked === '--marks' ? result.marks?.differences : asked === '--places' ? result.places?.faults : result.differences) ?? {};
  if (show >= 0) {
    const module = process.argv[show + 1], count = Number(process.argv[show + 2] ?? 3);
    const differing = (await run({ modules: [module] })).results.filter(result => Object.keys(differencesOf(result)).length);
    for (const result of differing.slice(0, count))
      console.log(`===== ${result.id} ${JSON.stringify(differencesOf(result))}\n${result.source.slice(0, 400)}\n--- Mermaid 13\n${result.mermaid}\n--- Diagramma\n${result.diagramma}`);
    console.log(`${differing.length} differing cases`);
  } else {
    const { results, counts, ascii } = await run();
    const table = summary(results);
    for (const row of table)
      console.log(`${row.module.padEnd(14)} ${String(row.same).padStart(5)}/${String(row.cases).padEnd(5)} same  text=${row.text} order=${row.order}`);
    console.log(Object.entries(counts).map(([name, value]) => `${name}=${value}`).join(' '));
    const marksTable = marksSummary(results);
    console.log('Heads and lines of the edges and messages:');
    for (const row of marksTable)
      console.log(`${row.module.padEnd(14)} edges=${row.edges} unread=${row.unread} heads=${row.heads} lines=${row.lines} differing cases=${row.differing}/${row.cases}`);
    const placesTable = placesSummary(results), places = results.filter(result => result.places?.faults.length)
      .map(({ id, module, places }) => ({ id, module, faults: places.faults, ...(places.mermaid.length ? { mermaid: places.mermaid } : {}) }));
    console.log('Labels of the edges and messages, ours and Mermaid 13\'s:');
    for (const { module, labels, read, away, over, touching, mermaid } of placesTable)
      console.log(`${module.padEnd(14)} labels=${labels} found=${read}/${mermaid.read} away=${away}/${mermaid.away} over=${over}/${mermaid.over} touching=${touching}/${mermaid.touching}`);
    const marks = results.filter(result => Object.keys(result.marks?.differences ?? {}).length).map(({ id, module, marks }) => ({ id, module, differences: marks.differences }));
    const differences = results.filter(result => Object.keys(result.differences).length).map(result => ({ id: result.id, module: result.module, differences: result.differences, cause: causeOf(result) }));
    const baseline = JSON.parse(await readFile(baselinePath, 'utf8').catch(() => '{"cases":[]}'));
    const reasons = new Map(baseline.cases.map(entry => [entry.id, entry.reason]));
    const marksBaseline = { summary: {}, cases: [], ascii: {}, ...baseline.marks };
    const placesBaseline = { summary: {}, cases: [], ...baseline.places };
    if (process.argv.includes('--write')) {
      await writeFile(baselinePath, `{"reference":"mermaid@13.0.0","policy":${JSON.stringify(
        'Known meaning differences of text output per corpus case (text-meaning.mjs), each with the ruling that explains it (cause, found by text-causes.mjs) '
        + 'or a reason written by hand. text-meaning.mjs fails when they change; fixes remove entries.')},\n"summary":${JSON.stringify(Object.fromEntries(table.map(({ module, ...row }) => [module, row])))},\n"cases":[\n`
        + differences.map(entry => ' ' + JSON.stringify(entry.cause ? entry : { ...entry, reason: reasons.get(entry.id) ?? 'unreviewed' })).join(',\n') + '\n],\n"marks":' + marksText(marksTable, marks, ascii, marksBaseline)
        + ',\n"places":' + placesText(placesTable, places, placesBaseline) + '}\n');
      console.log(`Recorded ${differences.length} differing cases, ${marks.length} whose heads or lines differ, and ${places.length} with a misplaced label.`);
    } else {
      const shown = entry => JSON.stringify(entry.differences) + (entry.cause ? ` (${entry.cause})` : ' (reason by hand)');
      const before = new Map(baseline.cases.map(entry => [entry.id, shown(entry)]));
      const after = new Map(differences.map(entry => [entry.id, shown(entry)]));
      const changed = [...new Set([...before.keys(), ...after.keys()])].filter(id => before.get(id) !== after.get(id));
      const unreviewed = baseline.cases.filter(entry => !entry.cause && (entry.reason ?? 'unreviewed') === 'unreviewed');
      if (unreviewed.length) throw new Error(`No ruling explains ${unreviewed.map(entry => entry.id).join(', ')}, and none has a reason.`);
      if (changed.length) {
        console.log(changed.slice(0, 30).map(id => `${id}: ${before.get(id) ?? 'same'} -> ${after.get(id) ?? 'same'}`).join('\n'));
        throw new Error(`${changed.length} cases differ from the recorded text meaning baseline; rerun with --write and review.`);
      }
      const marksChanged = changedMarks(marksTable, marks, ascii, marksBaseline);
      if (marksChanged.length) {
        console.log(marksChanged.slice(0, 30).join('\n'));
        throw new Error(`The heads or lines of ${marksChanged.length} cases or types differ from the recorded baseline; rerun with --write and review.`);
      }
      const unexplained = placesBaseline.cases.filter(entry => (entry.reason ?? 'unreviewed') === 'unreviewed');
      if (unexplained.length) throw new Error(`The misplaced labels of ${unexplained.map(entry => entry.id).join(', ')} have no reason.`);
      const placesChanged = changedPlaces(placesTable, places, placesBaseline);
      if (placesChanged.length) {
        console.log(placesChanged.slice(0, 30).join('\n'));
        throw new Error(`The places of the labels of ${placesChanged.length} cases or types differ from the recorded baseline; rerun with --write and review.`);
      }
      console.log(`${placesTable.reduce((sum, row) => sum + row.read, 0)} labels found by their lines; ${places.length} known cases with a misplaced one unchanged.`);
      console.log(`${marksTable.reduce((sum, row) => sum + row.edges, 0)} edges and messages compared by head and line; ${marks.length} known differing cases unchanged.`);
      console.log(`${results.length} text drawings compared; ${differences.length} known differences unchanged, ${differences.filter(entry => entry.cause).length} by a ruling.`);
    }
  }
}
