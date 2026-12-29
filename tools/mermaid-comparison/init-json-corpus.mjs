// Checks which `%%{init: …}%%` arguments the pinned Mermaid 13 applies and which it ignores with INVALID_DIRECTIVE:
//   node init-json-corpus.mjs          fails when any recorded `accepted` value differs
//   node init-json-corpus.mjs --write  records the current values (review the diff)
// The cases are hand-picked edge cases plus seeded random token strings; Diagramma reads the same file.
import {readFile, writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {createRequire} from 'node:module';

const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/mermaid13-init-json.json', import.meta.url);
const version = createRequire(import.meta.url)('mermaid13/package.json').version;
const corpus = JSON.parse(await readFile(file, 'utf8'));
mermaid.initialize({startOnLoad: false});
console.warn = () => {};
console.error = () => {};

async function accepts(argumentsText) {
  const prepared = await mermaid.prepare(`%%{init: ${argumentsText}}%%\nflowchart LR\nA-->B`);
  await prepared.parse;
  return !(prepared.warnings ?? []).some(warning => warning.code === 'INVALID_DIRECTIVE');
}

const changed = [];
for (const entry of corpus.cases) {
  const accepted = await accepts(entry.arguments);
  if (accepted !== entry.accepted) changed.push(`${JSON.stringify(entry.arguments)}: ${entry.accepted} -> ${accepted}`);
  entry.accepted = accepted;
}
const reference = 'mermaid@' + version;
if (corpus.reference !== reference) changed.push(`reference: ${corpus.reference} -> ${reference}`);
corpus.reference = reference;

if (process.argv.includes('--write')) {
  await writeFile(file, JSON.stringify(corpus, null, 1) + '\n');
  console.log(`${corpus.cases.length} init cases recorded against ${reference}; ${changed.length} changed.`);
  for (const line of changed) console.log('  ' + line);
}
else if (changed.length) {
  console.log(changed.join('\n'));
  throw new Error(`${changed.length} init expectations differ from ${reference}; rerun with --write and review.`);
}
else console.log(`${corpus.cases.length} init cases match ${reference}.`);
