// Writes the byte-identity corpus as one directory of .mmd files (c00001.mmd, ...) and index.json ({ file, id }), the
// input of the Exporter (`--parts`) and of `Diagramma.Profiling measure`. Sources, first occurrence wins by normalised text:
//   docs      the committed Mermaid 13 docs corpus
//   grammar   the accepted, rendered grammar sources of the conformance corpus
//   fixtures  the diagrams of tests/Diagramma.Tests/Fixtures/mermaid.md
//   review    tools/mermaid-comparison/review-fixtures/*.mmd
//   e2e-mmd   e2e/diagrams/**/*.mmd of the Mermaid checkout in MERMAID_SOURCE_ROOT (skipped when unset)
// usage: node corpus.mjs <output-directory> [--sources docs,grammar,fixtures,review,e2e-mmd]
import { mkdir, readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { docsCorpusPath, normalize, renderedFences } from '../mermaid-comparison/meaning-sources.mjs';

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.resolve(here, '../..');
const output = process.argv[2];
if (!output) throw new Error('usage: node corpus.mjs <output-directory> [--sources LIST]');
const index = process.argv.indexOf('--sources');
const names = (index > 0 ? process.argv[index + 1] : 'docs,grammar,fixtures,review,e2e-mmd').split(',');
const upstream = process.env.MERMAID_SOURCE_ROOT;
// The same entity decoding as visual-metrics.mjs hostText, without its image dependencies.
const named = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: '\u00a0' };
const hostText = source => source.replace(/&(#x[\da-f]+|#\d+|[a-z]+);/gi, (whole, ref) => {
  if (ref[0] === '#') return String.fromCodePoint(ref[1].toLowerCase() === 'x' ? parseInt(ref.slice(2), 16) : parseInt(ref.slice(1), 10));
  return named[ref.toLowerCase()] ?? whole;
});
const walk = async (directory, pattern) =>
  (await readdir(directory, { recursive: true })).map(name => name.replaceAll('\\', '/')).filter(name => pattern.test(name)).sort();

const cases = [];
for (const name of names) {
  if (name === 'docs') cases.push(...JSON.parse(await readFile(docsCorpusPath, 'utf8')).cases);
  else if (name === 'grammar') {
    const corpus = JSON.parse(await readFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json'), 'utf8'));
    cases.push(...corpus.cases.filter(entry => entry.id.startsWith('grammar/') && entry.accepted && entry.rendered !== false));
  } else if (name === 'fixtures')
    renderedFences(await readFile(path.join(root, 'tests/Diagramma.Tests/Fixtures/mermaid.md'), 'utf8'))
      .forEach((source, n) => cases.push({ id: `fixtures/mermaid.md#${n + 1}`, source }));
  else if (name === 'review') {
    const directory = path.join(root, 'tools/mermaid-comparison/review-fixtures');
    for (const file of await walk(directory, /\.mmd$/)) cases.push({ id: `review/${file}`, source: hostText(await readFile(path.join(directory, file), 'utf8')) });
  } else if (name === 'e2e-mmd') {
    if (!upstream) { console.error('e2e-mmd skipped: set MERMAID_SOURCE_ROOT'); continue; }
    const directory = path.join(upstream, 'e2e/diagrams');
    for (const file of await walk(directory, /\.mmd$/)) cases.push({ id: `e2e-mmd/${file}`, source: hostText(await readFile(path.join(directory, file), 'utf8')) });
  } else throw new Error(`unknown source ${name}`);
}
const seen = new Set(), entries = [];
for (const entry of cases) {
  const key = normalize(entry.source);
  if (seen.has(key)) continue;
  seen.add(key);
  const file = `c${String(entries.length + 1).padStart(5, '0')}.mmd`;
  entries.push({ file, id: entry.id });
  await mkdir(output, { recursive: true });
  await writeFile(path.join(output, file), entry.source);
}
await writeFile(path.join(output, 'index.json'), JSON.stringify(entries, null, 1));
console.log(`${entries.length} sources (${cases.length - entries.length} duplicates) in ${output}`);
