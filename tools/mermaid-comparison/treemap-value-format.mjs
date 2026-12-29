// Treemap value formats: every specifier of upstream's `packages/conformance/corpus/treemap-value-format.json` applied
// to every value there, with Mermaid 13's own `treemap.valueFormat` formatter (the bundled d3-format plus `$0,0` and
// `$<rest>`, falling back to `,` where d3 rejects the specifier).
//   node treemap-value-format.mjs                          checks the recorded outputs against mermaid13
//   node treemap-value-format.mjs --record --source-root DIR
//        re-reads the table from a mermaid checkout at the inventory tag and records Mermaid's output for each pair in
//        tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-treemap-value-formats.json.
// Diagramma's side is TreemapValueFormatConformanceTests; its known differences are
// mermaid13-treemap-value-format-mismatches.json (rewrite with DIAGRAMMA_UPDATE_BASELINES=1 and review the diff).
import { readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { reference } from './coverage.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const fixturePath = path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-treemap-value-formats.json');
const source = 'packages/conformance/corpus/treemap-value-format.json';

/** Mermaid 13's specifier-to-formatter function, found in the bundle by behaviour rather than by its minified name. */
export async function mermaidFormatter() {
  const chunks = path.join(here, 'node_modules/mermaid13/dist/chunks');
  for (const file of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) {
    if (!(await readFile(path.join(chunks, file), 'utf8')).includes('==="$0,0")return')) continue;
    const exports = await import(pathToFileURL(path.join(chunks, file)).href);
    for (const candidate of Object.values(exports)) {
      if (typeof candidate !== 'function') continue;
      try {
        const money = candidate('$0,0'), fixed = candidate('$.2f'), plain = candidate('');
        if (typeof money === 'function' && money(1234) === '$1,234' && fixed(-1.5) === '$\u22121.50' && plain(1234567) === '1,234,567')
          return candidate;
      } catch { /* not the formatter */ }
    }
  }
  throw new Error('Mermaid 13 treemap value formatter not found in node_modules/mermaid13');
}

/** One row per specifier: Mermaid's output for every value, in the table's value order. */
export function record(table, format) {
  const numbers = table.values.map(Number);
  return table.specifiers.map(specifier => {
    const formatter = format(specifier);
    return { specifier, outputs: numbers.map(value => formatter(value)) };
  });
}

const option = name => { const index = process.argv.indexOf(name); return index < 0 ? undefined : process.argv[index + 1]; };

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const format = await mermaidFormatter();
  if (process.argv.includes('--record')) {
    const checkout = option('--source-root');
    if (!checkout) throw new Error('--record needs --source-root <mermaid checkout at ' + reference.tag + '>');
    const table = JSON.parse(await readFile(path.join(checkout, source), 'utf8'));
    const rows = record(table, format);
    const lines = [
      '{"reference":' + JSON.stringify(reference.tag) + ',"source":' + JSON.stringify(source) + ',',
      ' "license":"MIT License, Copyright (c) 2014 - 2026 Knut Sveidqvist. See THIRD_PARTY_NOTICES.md in this folder.",',
      ' "description":' + JSON.stringify(table.description) + ',',
      ' "values":' + JSON.stringify(table.values) + ',',
      ' "rows":[',
      rows.map(row => '  ' + JSON.stringify(row)).join(',\n'),
      ']}',
      ''];
    await writeFile(fixturePath, lines.join('\n'));
    console.log(`${rows.length} specifiers x ${table.values.length} values recorded`);
  } else {
    const fixture = JSON.parse(await readFile(fixturePath, 'utf8'));
    const rows = record({ specifiers: fixture.rows.map(row => row.specifier), values: fixture.values }, format);
    const changed = rows.filter((row, i) => JSON.stringify(row.outputs) !== JSON.stringify(fixture.rows[i].outputs));
    console.log(`${rows.length} specifiers checked; ${changed.length} differ from the recording`);
    for (const row of changed.slice(0, 20)) console.log('  ' + JSON.stringify(row.specifier));
    if (changed.length) process.exitCode = 1;
  }
}
