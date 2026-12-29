// Checks with Mermaid 13 what the C# builders write: every source is accepted, and its drawing shows each label as it was given.
//   DIAGRAMMA_BUILDER_SOURCES=<file> dotnet test ../../tests/Diagramma.Tests --filter GeneratedModelTests
//   node builder-sources.mjs <file>
import { readFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const plain = text => text.replace(/[\s\u200B]+/g, '');
const drawn = svg => plain((svg.match(/<text[\s\S]*?<\/text>/g) ?? []).join('').replace(/<[^>]*>/g, '')
  .replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&'));
const counts = {};
let failed = false;
for (const { type, source, labels } of JSON.parse(await readFile(process.argv[2], 'utf8'))) {
  const row = counts[type] ??= { sources: 0, accepted: 0, same: 0 }, result = await mermaid.render('p', source).catch(error => ({ error }));
  row.sources++;
  const text = result.svg && drawn(result.svg), lost = result.svg ? labels.filter(label => !text.includes(plain(label))) : [];
  if (result.svg) row.accepted++;
  if (result.svg && !lost.length) row.same++;
  else { failed = true; console.log(`${type}: ${result.error?.message ?? `lacks ${JSON.stringify(lost)}`}\n${source}`); }
}
console.table(counts);
process.exit(failed ? 1 : 0);
