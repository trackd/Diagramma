// Meaning comparison over the conformance corpus and the sources of meaning-sources.mjs: every source both Mermaid 13
// and Diagramma accept is projected on both sides (projection.mjs) and compared. Accept/reject differences of the
// conformance corpus are in mermaid13-mismatches.json; those of the other sources are recorded here, as `acceptance`.
// `deliberate` holds the rulings on known differences kept on purpose (a case id list and the reason each); it is written
// by hand, kept by --write, and listed in docs/internal/support-matrix.md.
//   node meaning-corpus.mjs            fails when the differences differ from the recorded baseline
//   node meaning-corpus.mjs --write    records the baseline (review the diff)
//   node meaning-corpus.mjs --show MODULE [N]   prints N differing cases of one module
//   node meaning-corpus.mjs --agreement [--write]  checks (or records) the row status from agreement (agreement.mjs)
//   node meaning-corpus.mjs --record-docs --source-root DIR   re-reads the docs examples from a mermaid checkout at the
//                                      inventory tag; follow it with --write
// Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build.
import { readFile, writeFile, mkdtemp, rm } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';
import { adapters, compare } from './projection.mjs';
import { blame, judge, kind, runDiagramma, tokenizers } from './conformance-corpus.mjs';
import { reference, validateCoverage } from './coverage.mjs';
import { collect, record as recordAgreement } from './agreement.mjs';
import { dedupe, docsCorpusPath, moduleOf, readDocs, sources } from './meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const fixtures = path.join(here, '../../tests/Diagramma.Tests/Fixtures/Conformance');
const baselinePath = path.join(fixtures, 'mermaid13-meaning-differences.json');
mermaid.initialize({ startOnLoad: false });
console.warn = () => {};
console.error = () => {};

export async function diagramma(cases) {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-meaning-'));
  try {
    const input = path.join(directory, 'in.json'), output = path.join(directory, 'out.json');
    await writeFile(input, JSON.stringify(cases.map(({ id, source }) => ({ id, source }))));
    let exporter = process.env.DIAGRAMMA_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
    }
    execFileSync('dotnet', [exporter, '--project', input, output], { stdio: 'inherit' });
    return new Map(JSON.parse(await readFile(output, 'utf8')).map(entry => [entry.id, entry]));
  } finally { await rm(directory, { recursive: true, force: true }); }
}

const readConformance = async () => JSON.parse(await readFile(path.join(fixtures, 'mermaid13-corpus.json'), 'utf8'));

/**
 * Judges every case of the other sources on both sides: the ones to compare, the acceptance differences, and how many
 * cases of each source are left out for which reason.
 */
async function classify(modules) {
  const cases = [], acceptance = [], counts = {};
  for (const [source, { cases: all, duplicates }] of Object.entries(await sources())) {
    const listed = all.map(entry => ({ ...entry, module: entry.module ?? moduleOf(mermaid, entry.source) }))
      .filter(entry => !modules || modules.includes(entry.module));
    const drawn = await runDiagramma(listed), count = counts[source] = { cases: listed.length, duplicates: duplicates.length, compared: 0 };
    for (const entry of listed) {
      const { accepted, rendered } = await judge(entry.source), result = drawn.get(entry.id), difference = kind(accepted, result, rendered !== false);
      if (difference) acceptance.push({ id: entry.id, module: entry.module, kind: difference, ...(result.errors?.length ? { diagramma: result.errors } : {}) });
      const reason = difference ?? (!accepted ? 'both-reject' : rendered === false ? 'not-rendered' : !adapters[entry.module] ? `no-projection(${entry.module})` : null);
      if (reason) count[reason] = (count[reason] ?? 0) + 1;
      else { count.compared++; cases.push(entry); }
    }
  }
  return { cases, acceptance, counts };
}

/** Projects cases both accept on both sides: the differences of each, as a list of facts by name; a type without projection is left out. */
export async function compareMeaning(cases) {
  // `written`: the source ours reads, where it is not the one Mermaid reads.
  const drawn = await diagramma(cases.map(entry => entry.written ? { ...entry, source: entry.written } : entry));
  const results = [];
  for (const entry of cases) {
    const prepared = await mermaid.prepare(entry.source), parsed = await prepared.parse;
    const adapter = adapters[entry.module];
    let differences;
    try {
      const expected = adapter.mermaid(parsed.embeds?.length ? { ...parsed.model, embeds: parsed.embeds } : parsed.model, prepared.config);
      if (!expected) continue;
      differences = compare(expected, adapter.diagramma(drawn.get(entry.id), entry.written ?? entry.source, expected));
    } catch (error) {
      differences = { projection: { error: String(error.message ?? error) } };
    }
    results.push({ id: entry.id, module: entry.module, source: entry.source, differences });
  }
  return results;
}

export async function run({ modules } = {}) {
  const corpus = await readConformance(), other = await classify(modules);
  const known = new Set(JSON.parse(await readFile(path.join(fixtures, 'mermaid13-mismatches.json'), 'utf8')).mismatches.map(entry => entry.id));
  const cases = corpus.cases.filter(entry => entry.accepted && entry.rendered !== false && !known.has(entry.id) && adapters[entry.module] && (!modules || modules.includes(entry.module))).concat(other.cases);
  return { results: await compareMeaning(cases), acceptance: other.acceptance, counts: other.counts };
}

async function recordDocs(checkout) {
  if (!checkout) throw new Error('--record-docs needs --source-root pointing at a mermaid checkout');
  const head = execFileSync('git', ['-C', checkout, 'rev-parse', 'HEAD'], { encoding: 'utf8' }).trim();
  if (head !== reference.commit) throw new Error(`Checkout is ${head}; the inventory reference is ${reference.commit}`);
  const found = await readDocs(checkout), { added, duplicates } = dedupe(found, (await readConformance()).cases);
  const license = 'Sources from mermaid-js/mermaid (packages/docs) at the reference tag. MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. '
    + 'See THIRD_PARTY_NOTICES.md in this folder.';
  await writeFile(docsCorpusPath, `{"reference":${JSON.stringify(reference.tag)},"commit":${JSON.stringify(reference.commit)},"license":${JSON.stringify(license)},`
    + `"found":${found.length},"duplicates":${duplicates.length},"cases":[\n`
    + added.map(({ id, source }) => ' ' + JSON.stringify({ id, module: moduleOf(mermaid, source), source })).join(',\n') + '\n]}\n');
  const repeated = duplicates.filter(entry => entry.of.startsWith('docs/')).length;
  console.log(`${found.length} rendered docs examples; ${duplicates.length} duplicates (${repeated} of another docs example); ${added.length} recorded.`);
}

/** Records (or checks) the agreement of the coverage rows with a fresh comparison. */
async function agreement(write) {
  const matrixPath = path.join(here, '../../docs/internal/mermaid-coverage.json');
  const text = await readFile(matrixPath, 'utf8'), matrix = JSON.parse(text);
  const changes = recordAgreement(matrix, await collect(await run(), { tokenizers, blame }));
  validateCoverage(matrix);
  const rows = matrix.features.filter(row => row.agreement), next = JSON.stringify(matrix, null, 2) + '\n';
  const moved = Object.entries(Object.groupBy(rows.filter(row => row.agreement.previous), row => row.module))
    .map(([module, list]) => `${module}=${list.length}`).join(' ');
  console.log(`${rows.length} projected syntax rows, ${rows.filter(row => row.agreement.qualifies).length} qualify; implemented by agreement: ${moved || 'none'}.`);
  if (write) {
    await writeFile(matrixPath, next);
    console.log(`Wrote docs/internal/mermaid-coverage.json; ${changes.length} rows changed status.`);
  } else if (next !== text) {
    console.log(changes.join('\n'));
    throw new Error('The recorded agreement is out of date; run node meaning-corpus.mjs --agreement --write and review.');
  } else console.log('The recorded agreement is current.');
}

const summary = results => Object.entries(Map.groupBy(results, result => result.module).entries().reduce((all, [module, list]) => {
  const differing = list.filter(result => Object.keys(result.differences).length);
  const facts = {};
  for (const result of differing) for (const name of Object.keys(result.differences)) facts[name] = (facts[name] ?? 0) + 1;
  all[module] = { cases: list.length, same: list.length - differing.length, facts };
  return all;
}, {}));

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const show = process.argv.indexOf('--show'), rootOption = process.argv.indexOf('--source-root');
  if (process.argv.includes('--agreement')) await agreement(process.argv.includes('--write'));
  else if (process.argv.includes('--record-docs')) await recordDocs(rootOption < 0 ? undefined : path.resolve(process.argv[rootOption + 1]));
  else if (show >= 0) {
    const module = process.argv[show + 1], count = Number(process.argv[show + 2] ?? 5);
    const results = (await run({ modules: [module] })).results.filter(result => Object.keys(result.differences).length);
    for (const result of results.slice(0, count))
      console.log(`===== ${result.id}\n${result.source.slice(0, 500)}\n--- ${JSON.stringify(result.differences, null, 1).slice(0, 1500)}`);
    console.log(`${results.length} differing cases`);
  } else {
    const { results, acceptance, counts } = await run();
    const table = summary(results);
    for (const [module, { cases, same, facts }] of table)
      console.log(`${module.padEnd(12)} ${String(same).padStart(4)}/${String(cases).padEnd(4)} same  ${Object.entries(facts).map(([name, count]) => `${name}=${count}`).join(' ')}`);
    for (const [source, count] of Object.entries(counts))
      console.log(`${source}: ${Object.entries(count).map(([name, value]) => `${name}=${value}`).join(' ')}`);
    const differences = results.filter(result => Object.keys(result.differences).length)
      .map(({ id, module, differences }) => ({ id, module, differences }));
    const baseline = JSON.parse(await readFile(baselinePath, 'utf8').catch(() => '{"cases":[]}'));
    if (process.argv.includes('--write')) {
      // The rulings carry over; a case a fix removed leaves its ruling, and a ruling with no case left goes.
      // A ruling may name a meaning difference or an accept/reject difference.
      const known = new Set([...differences, ...acceptance].map(entry => entry.id));
      const deliberate = (baseline.deliberate ?? []).map(ruling => ({ ...ruling, cases: ruling.cases.filter(id => known.has(id)) }))
        .filter(ruling => ruling.cases.length);
      await writeFile(baselinePath, `{"reference":"mermaid@13.0.0","policy":${JSON.stringify(
        'Known meaning differences per corpus case (projection.mjs), and accept/reject differences (acceptance) of the cases outside mermaid13-corpus.json. '
        + 'meaning-corpus.mjs fails when they change; fixes remove entries.')},"cases":[\n`
        + differences.map(entry => ' ' + JSON.stringify(entry)).join(',\n')
        + '\n],"acceptance":[\n' + acceptance.map(entry => ' ' + JSON.stringify(entry)).join(',\n')
        + '\n],"deliberate":[\n' + deliberate.map(entry => ' ' + JSON.stringify(entry)).join(',\n') + '\n]}\n');
      console.log(`Recorded ${differences.length} differing cases and ${acceptance.length} acceptance differences.`);
    } else {
      // A case is in at most one of the two lists.
      const verdicts = lists => new Map([...lists.cases.map(entry => [entry.id, JSON.stringify(entry.differences)]),
        ...(lists.acceptance ?? []).map(({ id, module, ...verdict }) => [id, JSON.stringify(verdict)])]);
      const before = verdicts(baseline), after = verdicts({ cases: differences, acceptance });
      const changed = [...new Set([...before.keys(), ...after.keys()])].filter(id => before.get(id) !== after.get(id));
      const ruled = (baseline.deliberate ?? []).flatMap(ruling => ruling.cases), stale = ruled.filter(id => !after.has(id));
      if (stale.length) throw new Error(`Deliberate differences no longer differ: ${stale.join(', ')}; rerun with --write.`);
      if (changed.length) {
        console.log(changed.slice(0, 30).map(id => `${id}: ${before.get(id) ?? 'same'} -> ${after.get(id) ?? 'same'}`).join('\n'));
        throw new Error(`${changed.length} cases differ from the recorded meaning baseline; rerun with --write and review.`);
      }
      console.log(`${results.length} cases compared; ${differences.length} known differences and ${acceptance.length} acceptance differences unchanged.`);
    }
  }
}
