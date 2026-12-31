// Upstream conformance corpus: every source Mermaid 13 ships as a conformance case, v12 spec, recovery case or
// grammar sample, with Mermaid's accept/reject result, Diagramma's result and the token rows each case uses.
//   node conformance-corpus.mjs                         checks the recorded Mermaid results against mermaid13
//   node conformance-corpus.mjs --record --source-root DIR
//        re-reads the corpus from a mermaid checkout at the inventory tag, records Mermaid's results, runs
//        Diagramma (tools/mermaid-comparison/Exporter --acceptance), writes the mismatch baseline and updates the
//        parser status and acceptance counts of the coverage rows. Review the diff. `--reviewed FILE` names an inventory
//        whose statuses are the reviewed starting point for rows annotated for the first time (default: the current file).
//        It also writes mermaid13-error-positions.json: per type, how often Diagramma's first error is on Mermaid's
//        error line and column (ErrorPositionTests ratchets it), and mermaid13-source-error-positions.json: the same for
//        the meaning sources Mermaid rejects (docs examples and this repository's fixtures, beside the corpus), with
//        each case's source and Mermaid's error.
// Acceptance agreement is not meaning agreement: rows reach `partial` at most here; phase 3 projections decide more.
import { readFile, readdir, writeFile, mkdtemp, rm } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import mermaid from 'mermaid13';
import { reference, validateCoverage } from './coverage.mjs';
import { applyAgreement } from './agreement.mjs';
import { moduleOf as detect, sources } from './meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const fixtures = path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance');
const corpusPath = path.join(fixtures, 'mermaid13-corpus.json');
const mismatchPath = path.join(fixtures, 'mermaid13-mismatches.json');
const positionPath = path.join(fixtures, 'mermaid13-error-positions.json');
const sourcePositionPath = path.join(fixtures, 'mermaid13-source-error-positions.json');
const matrixPath = path.join(root, 'docs/internal/mermaid-coverage.json');
const corpusAnchor = 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json';
const stages = ['parser', 'model', 'pixels', 'svg', 'raster'];
const fixed = new Set(['exception', 'not-applicable']);
const license = 'Sources from mermaid-js/mermaid (packages/conformance/corpus and packages/diagram-*/grammar) at the reference tag. '
  + 'MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. See THIRD_PARTY_NOTICES.md in this folder.';

mermaid.initialize({ startOnLoad: false });
console.warn = () => {};
console.error = () => {};

let renders = 0;

/**
 * Mermaid's verdict: accepted when parsing succeeds; otherwise the first error code, and as `errorAt` the first
 * diagnostic's code with Mermaid's 1-based line and column (the upstream corpus `errors` format, [code, line], plus the
 * column). An accepted case that Mermaid's
 * own render refuses (a gantt task with no start, an SVG over the size limit) is marked `rendered: false`, so that
 * drawing nothing for it is agreement, not a no-scene gap.
 */
export async function judge(source) {
  try {
    await mermaid.parse(source);
  } catch (error) {
    return rejection(error);
  }
  try {
    await mermaid.render(`conformance-${renders++}`, source);
    return { accepted: true };
  } catch (error) {
    return { accepted: true, rendered: false, renderError: error?.code ?? error?.name ?? 'ERROR' };
  }
}

const moduleOf = name => name.toLowerCase();
const option = name => { const index = process.argv.indexOf(name); return index < 0 ? undefined : process.argv[index + 1]; };

async function readCorpus(checkout) {
  const cases = [], seen = new Set();
  const push = (module, id, source) => {
    const key = module + '\0' + source;
    if (seen.has(key)) return;
    seen.add(key);
    cases.push({ id, module, source });
  };
  const corpus = path.join(checkout, 'packages/conformance/corpus');
  for (const file of (await readdir(corpus)).filter(name => /-(?:cases|v12-specs|recovery)\.json$/.test(name)).sort()) {
    const module = moduleOf(file.replace(/-(?:cases|v12-specs|recovery)\.json$/, ''));
    for (const entry of JSON.parse(await readFile(path.join(corpus, file), 'utf8')))
      push(module, `${file.replace(/\.json$/, '')}/${entry.id}`, entry.source);
  }
  for (const name of (await readdir(path.join(checkout, 'packages'))).filter(name => name.startsWith('diagram-')).sort()) {
    const grammar = path.join(checkout, 'packages', name, 'grammar');
    let files;
    try { files = await readdir(grammar); } catch { continue; }
    for (const file of files.filter(file => /\.(?:sample|agree)\.mmd$/.test(file)).sort())
      push(name.slice(8), `grammar/${name.slice(8)}/${file}`, await readFile(path.join(grammar, file), 'utf8'));
  }
  return cases;
}

/** Token kind names each case uses, from the module's language tokenizer when Mermaid exports one. */
export async function tokenizers() {
  const chunks = path.join(here, 'node_modules/mermaid13/dist/chunks');
  const result = new Map();
  for (const file of (await readdir(chunks)).filter(name => /^diagram-.*-language\.mjs$/.test(name))) {
    const module = file.slice(8, -13);
    const exports = await import(pathToFileURL(path.join(chunks, file)).href);
    const lexers = Object.entries(exports).filter(([name, value]) => /Tokens$/.test(name) && typeof value === 'function');
    const kinds = Object.entries(exports).filter(([name, value]) => /Kind$/.test(name) && value && typeof value === 'object');
    if (!lexers.length) continue;
    const names = new Map(kinds.flatMap(([, kind]) => Object.entries(kind).map(([name, value]) => [value, name])));
    result.set(module, source => {
      const tokens = [];
      for (const [, lex] of lexers) {
        try {
          for (const token of lex(source) ?? []) {
            const name = names.get(token.kind);
            if (name && token.range && /\S/.test(token.text ?? 'x')) tokens.push({ name, start: token.range.start, end: token.range.end });
          }
        } catch { }
      }
      return tokens;
    });
  }
  return result;
}

export function runDiagramma(cases) {
  return (async () => {
    const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-conformance-'));
    try {
      const input = path.join(directory, 'in.json'), output = path.join(directory, 'out.json');
      await writeFile(input, JSON.stringify(cases.map(({ id, source }) => ({ id, source }))));
      let exporter = process.env.DIAGRAMMA_EXPORTER;
      if (!exporter) {
        execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
        exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
      }
      execFileSync('dotnet', [exporter, '--acceptance', input, output], { stdio: 'inherit' });
      return new Map(JSON.parse(await readFile(output, 'utf8')).map(entry => [entry.id, entry]));
    } finally { await rm(directory, { recursive: true, force: true }); }
  })();
}

/** The Mermaid token at Diagramma's first error: the one covering the offset, else the last one starting before it. */
export function blame(tokens, offset) {
  if (!tokens?.length || offset === undefined) return undefined;
  let before;
  for (const token of tokens) {
    if (token.start <= offset && offset < token.end) return token.name;
    if (token.start <= offset && (!before || token.start >= before.start)) before = token;
  }
  return before?.name;
}

/**
 * 1-based line and column of a UTF-16 offset, counted as Mermaid counts them: `\n`, `\r\n` and a lone `\r` end a line.
 * Offsets past the end clamp to it.
 */
export function position(source, offset) {
  let line = 1, start = 0;
  const end = Math.min(offset, source.length);
  for (let index = 0; index < end; index++) {
    const code = source.charCodeAt(index);
    if (code === 10 || (code === 13 && source.charCodeAt(index + 1) !== 10)) { line++; start = index + 1; }
  }
  return [line, offset - start + 1];
}

/**
 * Per type, Mermaid-rejected cases where Diagramma also reports an error: how many put the first error on Mermaid's
 * line, on its line and column, or elsewhere, with the ids of the last two kinds so a ratchet can name regressions.
 */
export function errorPositions(cases, results) {
  const types = {};
  for (const entry of cases) {
    const offset = results.get(entry.id)?.firstError;
    if (!entry.errorAt || offset === undefined) continue;
    const type = types[entry.module] ??= { cases: 0, line: 0, column: 0, lines: [], columns: [] };
    const [line, column] = position(entry.source, offset);
    type.cases++;
    if (line !== entry.errorAt[1]) { type.lines.push(entry.id); continue; }
    type.line++;
    if (column === entry.errorAt[2]) type.column++;
    else type.columns.push(entry.id);
  }
  return Object.fromEntries(Object.entries(types).sort(([a], [b]) => a < b ? -1 : a > b ? 1 : 0));
}

/** Mermaid's rejection verdict for a parse error. */
function rejection(error) {
  const verdict = { accepted: false, error: error?.code ?? error?.name ?? 'ERROR' };
  if (error?.line !== undefined)
    verdict.errorAt = [error.diagnostics?.[0]?.code ?? verdict.error, error.line, error.column];
  return verdict;
}

/** Mermaid's error position for a source it rejects, or undefined when it accepts it or states none (a parse, no render). */
async function errorAt(source) {
  try {
    await mermaid.parse(source);
    return undefined;
  } catch (error) {
    return rejection(error).errorAt;
  }
}

/**
 * The meaning sources (meaning-sources.mjs: docs examples and this repository's fixtures, deduplicated against the corpus)
 * that Mermaid rejects with an error position, as cases of their detected type.
 */
async function rejectedSources() {
  const found = [];
  for (const { cases } of Object.values(await sources()))
    for (const entry of cases) {
      const at = await errorAt(entry.source);
      if (at) found.push({ id: entry.id, module: entry.module ?? detect(mermaid, entry.source), source: entry.source, errorAt: at });
    }
  return found;
}

/**
 * Writes mermaid13-source-error-positions.json: the rejected meaning sources with Mermaid's error, and per type how
 * Diagramma's first error lies against it; returns the per-type counts.
 */
async function writeSourceErrorPositions() {
  const cases = await rejectedSources();
  const positions = errorPositions(cases, await runDiagramma(cases));
  await writeFile(sourcePositionPath, `{"reference":${JSON.stringify(reference.tag)},"policy":${JSON.stringify(
    'The meaning sources beside the corpus (docs examples and this repository\'s fixtures) that Mermaid rejects, with its error '
    + '[code, line, column], and per type how many that Diagramma also rejects put its first error on Mermaid\'s line (line) and on '
    + 'its line and column (column); `lines` and `columns` name the cases that miss. ErrorPositionTests fails when a case not '
    + 'named here misses; re-record after fixes.')},"types":{\n`
    + Object.entries(positions).map(([type, entry]) => ' ' + JSON.stringify(type) + ':' + JSON.stringify(entry)).join(',\n') + '\n},"cases":[\n'
    + cases.map(entry => ' ' + JSON.stringify(entry)).join(',\n') + '\n]}\n');
  return positions;
}

/** Writes mermaid13-error-positions.json from recorded cases and Diagramma's results; returns the per-type counts. */
export async function writeErrorPositions(cases, results) {
  const positions = errorPositions(cases, results);
  await writeFile(positionPath, `{"reference":${JSON.stringify(reference.tag)},"policy":${JSON.stringify(
    'Per type, Mermaid-rejected cases that Diagramma also rejects: how many put Diagramma\'s first error on Mermaid\'s error line '
    + '(line) and on its line and column (column); `lines` and `columns` name the cases that miss. ErrorPositionTests fails when a '
    + 'case not named here misses; re-record after fixes.')},"types":{\n`
    + Object.entries(positions).map(([type, entry]) => ' ' + JSON.stringify(type) + ':' + JSON.stringify(entry)).join(',\n') + '\n}}\n');
  return positions;
}

/** How Diagramma's acceptance result differs from Mermaid's verdict, or null when they agree. */
export const kind = (accepted, result, rendered = true) => result.crash ? 'crash'
  : accepted && result.errors.length ? 'rejects-valid' : !accepted && !result.errors.length ? 'accepts-invalid'
  : accepted && rendered && result.arranged === false ? 'no-scene' : null;

/**
 * Parser status from acceptance, starting from the reviewed status: never upgrades past `partial`, never demotes a
 * reviewed `implemented` row (those are flagged instead), and is `missing` only when every Mermaid-valid case using the
 * token is rejected at that token.
 */
export function acceptanceStatus(reviewed, cases, rejected) {
  if (fixed.has(reviewed) || reviewed === 'implemented' || cases === 0) return reviewed;
  if (rejected === cases) return 'missing';
  return 'partial';
}

/**
 * Sets acceptance counts and parser status on syntax rows. `acceptance.reviewed` keeps each row's statuses from before
 * the first annotation, so re-recording after a fix starts from the reviewed state rather than from an earlier result.
 * `verdicts` maps case id to { kind, blamed } where `blamed` is the token name at Diagramma's first error.
 */
export function annotate(matrix, corpus, verdicts, reviewedMatrix) {
  const changes = [];
  const reviewedRows = new Map(reviewedMatrix?.features.map(row => [row.id, row]) ?? []);
  const byModule = Map.groupBy(corpus.cases.filter(entry => entry.accepted), entry => entry.module);
  for (const row of matrix.features) {
    row.check = row.category === 'syntax' ? 'projection' : ['config', 'theme'].includes(row.category) ? 'render' : 'review';
    if (row.category !== 'syntax') continue;
    const name = row.id.split('/').at(-1).split('.').at(-1);
    const module = row.module === 'flowchart-lanes' ? 'flowchart' : row.module;
    const reviewed = row.acceptance?.reviewed ?? Object.fromEntries(stages.map(stage => [stage, (reviewedRows.get(row.id) ?? row)[stage]]));
    const using = (byModule.get(module) ?? []).filter(entry => entry.tokens?.some(token => token.name === name));
    const before = row.parser;
    if (!using.length) {
      if (row.acceptance) { Object.assign(row, reviewed); delete row.acceptance; applyAgreement(row); }
      if (row.parser !== before) changes.push(`${row.id}: parser ${before} -> ${row.parser}`);
      continue;
    }
    const rejected = using.filter(entry => verdicts.get(entry.id)?.kind === 'rejects-valid' && verdicts.get(entry.id).blamed === name);
    const smallest = list => list.reduce((best, entry) => !best || entry.source.length < best.source.length ? entry : best, null);
    Object.assign(row, reviewed);
    row.parser = acceptanceStatus(reviewed.parser, using.length, rejected.length);
    if (row.parser === 'missing')
      for (const stage of stages.slice(1)) if (row[stage] === 'unverified') row[stage] = 'missing';
    if (reviewed.parser === 'missing' && row.parser !== 'missing')
      for (const stage of stages.slice(1)) if (row[stage] === 'missing') row[stage] = 'unverified';
    row.acceptance = { reference: matrix.reference.primary, cases: using.length, rejected: rejected.length,
      ...(rejected.length ? { firstRejected: smallest(rejected).id } : {}),
      ...(rejected.length && reviewed.parser === 'implemented' ? { review: 'Reviewed as implemented, but Diagramma rejects corpus cases at this token.' } : {}),
      reviewed };
    if (!row.probes?.valid) row.probes = { ...row.probes, valid: `${corpusAnchor}#${smallest(using).id}` };
    applyAgreement(row);
    if (row.parser !== before) changes.push(`${row.id}: parser ${before} -> ${row.parser}`);
  }
  return changes;
}

async function record(checkout) {
  if (!checkout) throw new Error('--record needs --source-root pointing at a mermaid checkout');
  const head = execFileSync('git', ['-C', checkout, 'rev-parse', 'HEAD'], { encoding: 'utf8' }).trim();
  if (head !== reference.commit) throw new Error(`Checkout is ${head}; the inventory reference is ${reference.commit}`);
  const cases = await readCorpus(checkout);
  const lex = await tokenizers();
  for (const entry of cases) {
    Object.assign(entry, await judge(entry.source));
    const tokens = lex.get(entry.module)?.(entry.source);
    if (tokens) entry.tokens = tokens;
  }
  const corpus = { reference: reference.tag, commit: reference.commit, license, cases };
  const results = await runDiagramma(cases);
  const verdicts = new Map(cases.map(entry => [entry.id, { kind: kind(entry.accepted, results.get(entry.id), entry.rendered !== false),
    blamed: blame(entry.tokens, results.get(entry.id).firstError) }]));
  const mismatches = cases.filter(entry => verdicts.get(entry.id).kind).map(entry => ({ id: entry.id, module: entry.module,
    kind: verdicts.get(entry.id).kind, ...(results.get(entry.id).crash ? { crash: results.get(entry.id).crash }
      : { diagramma: results.get(entry.id).errors, ...(entry.error ? { mermaid: entry.error } : {}),
        ...(verdicts.get(entry.id).blamed ? { at: verdicts.get(entry.id).blamed } : {}) }) }));
  const lines = cases.map(({ tokens, ...entry }) => ' ' + JSON.stringify(entry));
  await writeFile(corpusPath, `{"reference":${JSON.stringify(corpus.reference)},"commit":${JSON.stringify(corpus.commit)},`
    + `"license":${JSON.stringify(license)},"cases":[\n${lines.join(',\n')}\n]}\n`);
  await writeFile(mismatchPath, `{"reference":${JSON.stringify(reference.tag)},"policy":${JSON.stringify(
    'Known differences from Mermaid 13: rejects-valid, accepts-invalid, no-scene (accepted without errors but nothing drawn, where Mermaid renders it) and crash. '
    + 'ConformanceAcceptanceTests fails when this list and Diagramma disagree; fixes remove entries.')},"mismatches":[\n`
    + mismatches.map(entry => ' ' + JSON.stringify(entry)).join(',\n') + '\n]}\n');
  const positions = await writeErrorPositions(cases, results);
  const matrix = JSON.parse(await readFile(matrixPath, 'utf8'));
  const reviewedPath = option('--reviewed');
  const changes = annotate(matrix, corpus, verdicts, reviewedPath && JSON.parse(await readFile(path.resolve(reviewedPath), 'utf8')));
  validateCoverage(matrix);
  await writeFile(matrixPath, JSON.stringify(matrix, null, 2) + '\n');
  const counts = Object.groupBy(mismatches, entry => entry.kind);
  console.log(`${cases.length} cases (${cases.filter(entry => entry.accepted).length} accepted by ${reference.tag}); mismatches: `
    + Object.entries(counts).map(([name, list]) => `${name}=${list.length}`).join(', '));
  console.log(`${changes.length} parser statuses changed.`);
  const total = totals(positions);
  console.log(`Error positions: ${total.cases} cases, ${total.line} on Mermaid's line, ${total.column} on its line and column.`);
  const other = totals(await writeSourceErrorPositions());
  console.log(`Source error positions: ${other.cases} cases, ${other.line} on Mermaid's line, ${other.column} on its line and column.`);
}

const totals = positions => Object.values(positions).reduce((sum, type) => ({ cases: sum.cases + type.cases, line: sum.line + type.line,
  column: sum.column + type.column }), { cases: 0, line: 0, column: 0 });

async function check() {
  const corpus = JSON.parse(await readFile(corpusPath, 'utf8'));
  const changed = [];
  for (const entry of corpus.cases) {
    const { accepted, rendered = true, errorAt } = await judge(entry.source);
    if (accepted !== entry.accepted || rendered !== (entry.rendered !== false))
      changed.push(`${entry.id}: ${entry.accepted}/${entry.rendered !== false} -> ${accepted}/${rendered}`);
    else if (String(errorAt) !== String(entry.errorAt))
      changed.push(`${entry.id}: error at ${entry.errorAt} -> ${errorAt}`);
  }
  for (const entry of JSON.parse(await readFile(sourcePositionPath, 'utf8')).cases) {
    const at = await errorAt(entry.source);
    if (String(at) !== String(entry.errorAt)) changed.push(`${entry.id}: error at ${entry.errorAt} -> ${at}`);
  }
  if (changed.length) {
    console.log(changed.slice(0, 50).join('\n'));
    throw new Error(`${changed.length} recorded Mermaid results differ from the installed mermaid13; re-record and review.`);
  }
  console.log(`${corpus.cases.length} conformance cases match ${corpus.reference}.`);
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const root = option('--source-root');
  if (process.argv.includes('--record')) await record(root && path.resolve(root));
  else await check();
}
