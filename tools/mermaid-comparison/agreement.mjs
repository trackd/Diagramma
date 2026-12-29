// Row status from agreement (docs/internal/history/release-plan-2026-12.md, phase 3): a syntax row moves to `implemented` (parser and model)
// when every meaning case using its token means the same in Mermaid 13 and Diagramma, and nothing else disagrees at it.
// A row qualifies when, over all cases its token appears in:
//   - the adapter projects the token's facts (projection.mjs `projectedTokens`);
//   - at least one compared meaning case uses it, and none of them differs, except by a deliberate ruling;
//   - no accept/reject difference uses it: no conformance mismatch and no acceptance difference of the other sources;
//   - no error-position miss is at it: Diagramma's first error is on Mermaid's line and column wherever Mermaid's
//     error is at the token, in the corpus and in the other sources;
//   - a corpus or source case Mermaid rejects, which uses the token and which Diagramma rejects at the same line and
//     column, serves as the malformed and recovery probe; one Mermaid rejects at the token itself is preferred;
//   - the conformance acceptance found no rejection at the token (`acceptance.rejected` is 0).
// The result is kept on each row as `agreement`; conformance-corpus.mjs --record re-applies it after the acceptance
// status, so recording keeps it.
// meaning-corpus.mjs runs it:
//   node meaning-corpus.mjs --agreement            fails when the recorded agreement differs from a fresh comparison
//   node meaning-corpus.mjs --agreement --write    records it in docs/internal/mermaid-coverage.json (review the diff)
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { projectedTokens } from './projection.mjs';
import { sources } from './meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const conformance = 'tests/Diagramma.Tests/Fixtures/Conformance';
const anchors = { corpus: `${conformance}/mermaid13-corpus.json`, docs: `${conformance}/mermaid13-docs-corpus.json`,
  sources: `${conformance}/mermaid13-source-error-positions.json`, meaning: `${conformance}/mermaid13-meaning-differences.json` };
const promoted = ['parser', 'model'];

/** The token name a syntax row stands for, or null when no adapter projects it. */
export function projectedName(row) {
  if (row.category !== 'syntax' || row.module === 'flowchart-lanes') return null;
  const last = row.id.split('/').at(-1);
  if (!last.startsWith('T.')) return null;
  const name = last.slice(2);
  return projectedTokens[row.module]?.includes(name) ? name : null;
}

/** 1-based line and column to a UTF-16 offset, as `position` in conformance-corpus.mjs counts them. */
export function offsetOf(source, line, column) {
  let current = 1, start = 0;
  for (let index = 0; index < source.length && current < line; index++) {
    const code = source.charCodeAt(index);
    if (code === 10 || (code === 13 && source.charCodeAt(index + 1) !== 10)) { current++; start = index + 1; }
  }
  return start + column - 1;
}

const smallest = list => list.reduce((best, entry) => !best || entry.source.length < best.source.length ? entry : best, null);

/** Evidence anchor for a meaning case: the corpus or docs corpus case, or null for a fixture (anchored by its file). */
const meaningAnchor = id => id.startsWith('docs/') ? `${anchors.docs}#${id}` : id.startsWith('fixtures/') || id.startsWith('samples/')
  || id.startsWith('width-fixtures/') ? null : `${anchors.corpus}#${id}`;

/**
 * The agreement record of one row. `facts` holds, for the row's module, the compared meaning cases
 * ({ id, source, tokens, differs, ruled }), the disagreeing cases ({ id, tokens }: accept/reject differences and
 * error-position misses blamed at their token) and the rejected cases whose position agrees ({ id, anchor, source, blamed }).
 */
export function agreementOf(name, facts) {
  const uses = entry => entry.tokens.some(token => token.name === name);
  const using = facts.compared.filter(uses);
  const differing = using.filter(entry => entry.differs && !entry.ruled);
  const agreeing = using.filter(entry => !entry.differs);
  const disagreeing = facts.disagreeing.filter(entry => entry.blamed ? entry.blamed === name : uses(entry));
  const malformed = smallest(facts.rejected.filter(entry => entry.blamed === name)) ?? smallest(facts.rejected.filter(uses));
  const example = smallest(agreeing.filter(entry => meaningAnchor(entry.id)));
  const reasons = [
    ...(!agreeing.length ? ['no agreeing case'] : []),
    ...(differing.length ? [`${differing.length} differing (${smallest(differing).id})`] : []),
    ...(disagreeing.length ? [`${disagreeing.length} accept/reject or position differences (${disagreeing[0].id})`] : []),
    ...(!malformed ? ['no rejected case using the token'] : []),
    ...(agreeing.length && !example ? ['no anchored agreeing case'] : []),
  ];
  return { cases: using.length, same: agreeing.length, ruled: using.filter(entry => entry.differs && entry.ruled).length,
    ...(example ? { valid: meaningAnchor(example.id) } : {}), ...(malformed ? { malformed: malformed.anchor, malformedAt: malformed.blamed === name ? 'token' : 'case' } : {}),
    qualifies: !reasons.length, ...(reasons.length ? { reasons } : {}) };
}

/**
 * Applies a row's agreement to its statuses: a qualifying row (with no conformance rejection at its token) becomes
 * `implemented` at the parser and model with the agreement as evidence; a row this moved earlier that no longer
 * qualifies goes back to the statuses it had before. Returns true when a status changed.
 */
export function applyAgreement(row) {
  const agreement = row.agreement;
  if (!agreement) return false;
  const before = promoted.map(stage => row[stage]).join();
  const evidence = [agreement.valid, anchors.meaning];
  if (agreement.previous) {
    for (const stage of promoted) {
      row[stage] = agreement.previous[stage];
      row.evidence[stage] = (row.evidence[stage] ?? []).filter(target => !agreement.evidence?.includes(target));
      if (!row.evidence[stage].length) delete row.evidence[stage];
    }
    for (const [probe, value] of Object.entries(agreement.probes ?? {})) if (row.probes[probe] === value) row.probes[probe] = null;
    delete agreement.previous; delete agreement.evidence; delete agreement.probes;
  }
  if (agreement.qualifies && !row.acceptance?.rejected && promoted.some(stage => !['implemented', 'exception', 'not-applicable'].includes(row[stage]))) {
    agreement.previous = Object.fromEntries(promoted.map(stage => [stage, row[stage]]));
    agreement.evidence = evidence;
    row.probes ??= {};
    const probes = { valid: agreement.valid, expected: agreement.valid, malformed: agreement.malformed, recovery: agreement.malformed };
    agreement.probes = Object.fromEntries(Object.entries(probes).filter(([probe]) => !row.probes[probe]));
    Object.assign(row.probes, agreement.probes);
    row.evidence ??= {};
    for (const stage of promoted) {
      if (['implemented', 'exception', 'not-applicable'].includes(row[stage])) continue;
      row[stage] = 'implemented';
      row.evidence[stage] = [...new Set([...(row.evidence[stage] ?? []), ...evidence])];
    }
  }
  return promoted.map(stage => row[stage]).join() !== before;
}

/**
 * The facts per module from a meaning run ({ results, acceptance } of meaning-corpus.mjs), the committed baselines and
 * the tokenizers and blame of conformance-corpus.mjs.
 */
/** The accept/reject differences no deliberate ruling keeps: a ruled one is allowed, as a ruled meaning difference is. */
export const unruled = (acceptance, ruled) => acceptance.filter(entry => !ruled.has(entry.id));

export async function collect({ results, acceptance }, { tokenizers, blame }) {
  const read = async file => JSON.parse(await readFile(path.join(root, file), 'utf8'));
  const [corpus, mismatches, baseline, corpusPositions, sourcePositions] = await Promise.all([anchors.corpus, `${conformance}/mermaid13-mismatches.json`,
    anchors.meaning, `${conformance}/mermaid13-error-positions.json`, anchors.sources].map(read));
  const known = new Set(baseline.cases.map(entry => entry.id)), found = new Set(results.filter(entry => Object.keys(entry.differences).length).map(entry => entry.id));
  if (known.size !== found.size || [...known].some(id => !found.has(id)))
    throw new Error('The meaning comparison differs from mermaid13-meaning-differences.json; run node meaning-corpus.mjs first.');
  const ruled = new Set((baseline.deliberate ?? []).flatMap(ruling => ruling.cases));
  const lex = await tokenizers(), tokensOf = (module, source) => lex.get(module)?.(source) ?? [];
  const bySource = new Map(Object.values(await sources()).flatMap(list => list.cases.map(entry => [entry.id, entry.source])));
  const corpusById = new Map(corpus.cases.map(entry => [entry.id, entry]));
  const misses = positions => new Set(Object.values(positions.types).flatMap(type => [...type.lines, ...type.columns]));
  const corpusMisses = misses(corpusPositions), sourceMisses = misses(sourcePositions), mismatched = new Set(mismatches.mismatches.map(entry => entry.id));
  const facts = module => facts[module] ??= { compared: [], disagreeing: [], rejected: [] };
  for (const entry of results)
    facts(entry.module).compared.push({ id: entry.id, source: entry.source, tokens: tokensOf(entry.module, entry.source),
      differs: Object.keys(entry.differences).length > 0, ruled: ruled.has(entry.id) });
  for (const entry of mismatches.mismatches) {
    const source = corpusById.get(entry.id).source;
    facts(entry.module).disagreeing.push({ id: entry.id, tokens: tokensOf(entry.module, source) });
  }
  for (const entry of unruled(acceptance, ruled)) {
    const source = bySource.get(entry.id);
    facts(entry.module).disagreeing.push({ id: entry.id, tokens: tokensOf(entry.module, source) });
  }
  const rejected = [...corpus.cases.filter(entry => !entry.accepted && entry.errorAt && !mismatched.has(entry.id))
    .map(entry => ({ ...entry, anchor: `${anchors.corpus}#${entry.id}`, missed: corpusMisses.has(entry.id) })),
  ...sourcePositions.cases.map(entry => ({ ...entry, anchor: `${anchors.sources}#${entry.id}`, missed: sourceMisses.has(entry.id) }))];
  for (const entry of rejected) {
    const tokens = tokensOf(entry.module, entry.source), blamed = blame(tokens, offsetOf(entry.source, entry.errorAt[1], entry.errorAt[2]));
    if (entry.missed) facts(entry.module).disagreeing.push({ id: entry.id, tokens, blamed: blamed ?? '' });
    else facts(entry.module).rejected.push({ id: entry.id, anchor: entry.anchor, source: entry.source, tokens, blamed });
  }
  return facts;
}

/** Records the agreement of every projected syntax row; returns the rows whose statuses changed. */
export function record(matrix, facts) {
  const changes = [];
  for (const row of matrix.features) {
    const name = projectedName(row);
    if (!name) {
      if (row.agreement) { row.agreement.qualifies = false; if (applyAgreement(row)) changes.push(row.id); delete row.agreement; }
      continue;
    }
    const { previous, evidence, probes } = row.agreement ?? {};
    row.agreement = { reference: matrix.reference.primary, ...agreementOf(name, facts[row.module] ?? { compared: [], disagreeing: [], rejected: [] }),
      ...(previous ? { previous, evidence, probes } : {}) };
    if (applyAgreement(row)) changes.push(row.id);
  }
  return changes;
}
