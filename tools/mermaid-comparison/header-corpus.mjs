// Checks the header-acceptance corpus against the pinned Mermaid 13:
//   node header-corpus.mjs          fails when any recorded `accepted` value differs
//   node header-corpus.mjs --write  records the current values (review the diff)
// Each case is one valid source with its header keyword varied. Exception markers are kept as written.
import {readFile, writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {createRequire} from 'node:module';

const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/mermaid13-headers.json', import.meta.url);
const version = createRequire(import.meta.url)('mermaid13/package.json').version;
const corpus = JSON.parse(await readFile(file, 'utf8'));
mermaid.initialize({startOnLoad: false});
console.warn = () => {};
console.error = () => {};

async function accepts(source) {
  try {
    return Boolean(await mermaid.parse(source));
  }
  catch {
    return false;
  }
}

const changed = [];
for (const entry of corpus.cases) {
  const accepted = await accepts(entry.source);
  if (accepted !== entry.accepted) changed.push(`${entry.id}: ${entry.accepted} -> ${accepted}`);
  entry.accepted = accepted;
  if (entry.exception && !accepted) changed.push(`${entry.id}: exception on a rejected header`);
}
const reference = 'mermaid@' + version;
if (corpus.reference !== reference) changed.push(`reference: ${corpus.reference} -> ${reference}`);
corpus.reference = reference;

if (process.argv.includes('--write')) {
  await writeFile(file, JSON.stringify(corpus, null, 1) + '\n');
  console.log(`${corpus.cases.length} header cases recorded against ${reference}; ${changed.length} changed.`);
  for (const line of changed) console.log('  ' + line);
}
else if (changed.length) {
  console.log(changed.join('\n'));
  throw new Error(`${changed.length} header expectations differ from ${reference}; rerun with --write and review.`);
}
else console.log(`${corpus.cases.length} header cases match ${reference}.`);
