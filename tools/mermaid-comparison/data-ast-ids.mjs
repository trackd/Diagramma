// The `data-ast` ids Mermaid 13 writes for the comparison fixtures.
//   node data-ast-ids.mjs
//        draws every fixture of tests/Diagramma.Tests/Fixtures/Comparison with Mermaid 13 and writes the distinct ids of each
//        to mermaid13-data-ast.json, which SvgEncoderTests compares with those of PixelLayoutOptions.DataAst.
import { readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';

const fixtures = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../tests/Diagramma.Tests/Fixtures');
const references = { gt: '>', lt: '<', quot: '"', amp: '&', apos: "'" };
const unescape = text => text.replace(/&(?:#(\d+)|(\w+));/g, (all, code, name) => code ? String.fromCodePoint(+code) : references[name] ?? all);

mermaid.initialize({ startOnLoad: false, securityLevel: 'strict' });
const ids = {};
for (const name of (await readdir(path.join(fixtures, 'Comparison'))).filter(name => name.endsWith('.mmd')).sort()) {
  const { svg } = await mermaid.render('ids', await readFile(path.join(fixtures, 'Comparison', name), 'utf8'), { availableWidth: 800 });
  ids[name.slice(0, -4)] = [...new Set([...svg.matchAll(/ data-ast="([^"]*)"/g)].map(match => unescape(match[1])))].sort();
}
await writeFile(path.join(fixtures, 'Conformance/mermaid13-data-ast.json'), JSON.stringify({
  comment: 'The data-ast ids Mermaid 13 writes for each fixture of Fixtures/Comparison, by tools/mermaid-comparison/data-ast-ids.mjs.', ids,
}, null, 1) + '\n');
console.log(`${Object.keys(ids).length} fixtures, ${Object.values(ids).flat().length} ids`);
