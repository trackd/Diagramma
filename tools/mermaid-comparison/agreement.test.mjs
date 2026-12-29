import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { agreementOf, applyAgreement, offsetOf, projectedName, record, unruled } from './agreement.mjs';

const token = (name, start = 0) => ({ name, start, end: start + 1 });
const compared = (id, names, differs = false, ruled = false) => ({ id, source: id, tokens: names.map(name => token(name)), differs, ruled });
const rejected = (id, names, blamed) => ({ id, anchor: `corpus.json#${id}`, source: id, tokens: names.map(name => token(name)), blamed });
const row = (status = 'partial', extra = {}) => ({ id: 'xychart/syntax/T.Bar', module: 'xychart', category: 'syntax', parser: status,
  model: 'unverified', pixels: 'unverified', probes: { valid: 'corpus.json#first', malformed: null, recovery: null, expected: null }, evidence: {}, ...extra });

test('only syntax rows whose token the adapter projects take part', () => {
  assert.equal(projectedName({ id: 'xychart/syntax/T.Bar', module: 'xychart', category: 'syntax' }), 'Bar');
  assert.equal(projectedName({ id: 'xychart/syntax/T.AccTitle', module: 'xychart', category: 'syntax' }), null);
  assert.equal(projectedName({ id: 'c4/syntax/BETA.Container', module: 'c4', category: 'syntax' }), null);
  assert.equal(projectedName({ id: 'flowchart-lanes/syntax/T.Subgraph', module: 'flowchart-lanes', category: 'syntax' }), null);
  assert.equal(projectedName({ id: 'xychart/config/width', module: 'xychart', category: 'config' }), null);
});

test('offsets count lines as Mermaid does', () => {
  assert.equal(offsetOf('ab\ncd', 2, 2), 4);
  assert.equal(offsetOf('ab\r\ncd', 2, 1), 4);
  assert.equal(offsetOf('ab\rcd', 2, 1), 3);
});

test('a row qualifies only when every case using its token agrees and a rejected case probes it', () => {
  const facts = { compared: [compared('a', ['Bar']), compared('b', ['Bar', 'Line']), compared('c', ['Line'], true)],
    disagreeing: [], rejected: [rejected('r', ['Bar'], 'Bar')] };
  assert.deepEqual(agreementOf('Bar', facts), { cases: 2, same: 2, ruled: 0, valid: 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json#a',
    malformed: 'corpus.json#r', malformedAt: 'token', qualifies: true });
  assert.deepEqual(agreementOf('Line', facts).reasons, ['1 differing (c)', 'no rejected case using the token']);
  assert.equal(agreementOf('Line', { ...facts, compared: [compared('b', ['Line']), compared('c', ['Line'], true, true)],
    rejected: [rejected('s', ['Line', 'Bar'], 'Bar')] }).qualifies, true, 'a ruled difference and a case using the token qualify');
  assert.equal(agreementOf('Bar', { ...facts, disagreeing: [{ id: 'm', tokens: [token('Bar')] }] }).qualifies, false);
  assert.equal(agreementOf('Bar', { ...facts, disagreeing: [{ id: 'p', tokens: [token('Bar')], blamed: 'Line' }] }).qualifies, true,
    'a position miss counts against the token Mermaid\'s error is at');
  assert.equal(agreementOf('Bar', { ...facts, compared: [compared('fixtures/x.mmd', ['Bar'])] }).qualifies, false, 'an agreeing case needs an anchor');
});

test('agreement promotes parser and model, and a later record takes it back', () => {
  const matrix = { reference: { primary: '13.0.0' }, features: [row()] };
  const facts = { xychart: { compared: [compared('a', ['Bar'])], disagreeing: [], rejected: [rejected('r', ['Bar'], 'Bar')] } };
  assert.deepEqual(record(matrix, facts), ['xychart/syntax/T.Bar']);
  const [promoted] = matrix.features;
  assert.equal(promoted.parser, 'implemented');
  assert.equal(promoted.model, 'implemented');
  assert.equal(promoted.pixels, 'unverified');
  assert.equal(promoted.probes.valid, 'corpus.json#first', 'a probe already set is kept');
  assert.equal(promoted.probes.malformed, 'corpus.json#r');
  assert.deepEqual(record(matrix, facts), [], 'recording again changes nothing');
  facts.xychart.compared.push(compared('b', ['Bar'], true));
  assert.deepEqual(record(matrix, facts), ['xychart/syntax/T.Bar']);
  assert.deepEqual([promoted.parser, promoted.model, promoted.probes.malformed, promoted.evidence], ['partial', 'unverified', null, {}]);
});

test('a conformance rejection at the token keeps the row where acceptance put it', () => {
  const promoted = row('partial', { acceptance: { cases: 3, rejected: 1 }, agreement: { qualifies: true, valid: 'v', malformed: 'm' } });
  assert.equal(applyAgreement(promoted), false);
  assert.equal(promoted.parser, 'partial');
});

test('a deliberately ruled accept/reject difference does not count against agreement', () => {
  const acceptance = [{ id: 'kept', module: 'gantt' }, { id: 'open', module: 'gantt' }];
  assert.deepEqual(unruled(acceptance, new Set(['kept'])).map(entry => entry.id), ['open']);
});
