import { readFile, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';

const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const bodies = {};
for (const [id, key] of Object.entries({
  empty: '', tilde: '~', null: 'null', nullTitle: 'Null', nullUpper: 'NULL',
  true: 'true', trueTitle: 'True', trueUpper: 'TRUE', false: 'false', falseUpper: 'FALSE',
  decimal: '012', signed: '+12', negative: '-12', zero: '-0', fraction: '1.50', exponent: '1e3',
  hex: '0xFF', octal: '0o17', binary: '0b11', infinity: '.inf', negativeInfinity: '-.inf', nan: '.NaN', overflow: '1e309',
  quotedNull: '"~"', quotedBoolean: '"FALSE"', quotedNumber: '"012"', quotedEmpty: '""',
  question: '?', questionText: '? label', dash: '-', yes: 'yes', on: 'on', underscore: '1_000', date: '2026-01-01',
})) bodies[id] = `A@{${key}: ignored, label: Work}`;
for (const [id, first, second] of [
  ['nullAlias', '~', 'NULL'], ['emptyNull', '', 'null'], ['nullQuoted', '~', '"null"'],
  ['trueAlias', 'TRUE', 'true'], ['falseQuoted', 'False', '"false"'], ['decimalAlias', '012', '12'],
  ['hexAlias', '0x10', '16'], ['binaryAlias', '0b11', '3'], ['exponentAlias', '1e3', '1000'],
  ['zeroAlias', '-0', '0'], ['infinityAlias', '.inf', '"Infinity"'], ['nanAlias', '.nan', '"NaN"'],
  ['sequenceNumber', '012', '[12]'], ['sequenceNullDistinct', '~', '[null]'],
  ['quotedNullDistinct', '~', '"~"'], ['quotedNumberDistinct', '012', '"012"'],
]) bodies[id] = `A@{label: Changed, ${first}: one, ${second}: two}`;
Object.assign(bodies, {
  block: 'A@{\n ~: ignored\n 0x10: ignored\n label: Work\n}',
  joinedDuplicate: 'A@{label: Changed, ~: one,}@{NULL: two}',
  replacement: 'A@{~: one}\nA@{NULL: two, label: Work}',
});
for (const [id, key] of Object.entries({
  aliasKey: '*missing', anchorKey: '&anchor label', standardTagKey: '!!str label', customTagKey: '!custom label',
  atKey: '@label', percentKey: '%label', backtickKey: '`label',
  quotedAliasKey: '"*missing"', quotedAnchorKey: '"&anchor label"', quotedTagKey: '"!!str label"',
  quotedAtKey: '"@label"', quotedPercentKey: '"%label"', quotedBacktickKey: '"`label"',
  internalAliasMark: 'a*b', internalTagMark: 'a!b', internalAnchorMark: 'a&b',
})) bodies[id] = `A@{${key}: ignored, label: Work}`;
const cases = Object.entries(bodies).map(([id, body]) => {
  const source = `agentflow-beta\nA[Original]\n${body}\nB[Recovered]`;
  const parsed = parseAgentflow(source);
  return { id, source, error: parsed.diagnostics.some(item => item.severity === 'error'),
    nodes: parsed.model.vertices.map(node => ({ id: node.id, label: node.text, type: node.labelType, keys: Object.keys(node.metadata ?? {}) })) };
});
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/scalar-keys.json', import.meta.url);
const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
if (process.argv.includes('--write')) await writeFile(output, content);
else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow scalar-key corpus drift.');
console.log(`Agentflow scalar-key corpus: ${cases.length} cases.`);
