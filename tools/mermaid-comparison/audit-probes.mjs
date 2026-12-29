// Audit probes: small sources written to check one behaviour of a type (an alias, a recovery, a duplicate, a limit)
// against Mermaid 13, kept with Mermaid's verdict in
// tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-audit-probes.json. AuditProbeTests checks Diagramma against it.
//   node audit-probes.mjs                 checks the recorded verdicts against the installed mermaid13
//   node audit-probes.mjs --add FILE      adds the cases of FILE ("---- module/name" lines, each followed by its source)
//                                         and records every verdict again
//   node audit-probes.mjs --record        records every verdict again
import { readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';

const here = path.dirname(fileURLToPath(import.meta.url));
const fixture = path.resolve(here, '../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-audit-probes.json');
mermaid.initialize({ startOnLoad: false });
console.warn = () => {};
console.error = () => {};

/** Mermaid's verdict: accepted, or the first error code with its 1-based line and column. */
export async function verdict(source) {
  try {
    await mermaid.parse(source);
    return { accepted: true };
  } catch (error) {
    const result = { accepted: false };
    if (error?.line !== undefined) result.errorAt = [error.diagnostics?.[0]?.code ?? error?.code ?? 'ERROR', error.line, error.column];
    return result;
  }
}

/** The cases of a probe file: "---- module/name" starts a case, the lines up to the next one are its source. */
export function readProbeFile(text) {
  const cases = [];
  let current = null;
  for (const line of text.split(/\r?\n/)) {
    const head = /^---- ([\w-]+)\/([\w.-]+)\s*$/.exec(line);
    if (head) cases.push(current = { id: `${head[1]}/${head[2]}`, module: head[1], lines: [] });
    else if (current) current.lines.push(line);
  }
  return cases.map(({ id, module, lines }) => ({ id, module, source: lines.join('\n').replace(/\n+$/, '\n') }));
}

const data = JSON.parse(await readFile(fixture, 'utf8'));
const addIndex = process.argv.indexOf('--add');
const record = addIndex >= 0 || process.argv.includes('--record');
if (addIndex >= 0) {
  const ids = new Set(data.cases.map(entry => entry.id));
  for (const entry of readProbeFile(await readFile(path.resolve(process.argv[addIndex + 1]), 'utf8'))) {
    if (ids.has(entry.id)) throw new Error(`${entry.id} is already a probe.`);
    data.cases.push(entry);
  }
}
const drift = [];
for (const entry of data.cases) {
  const { accepted, errorAt } = await verdict(entry.source);
  if (record) {
    entry.accepted = accepted;
    if (errorAt) entry.errorAt = errorAt; else delete entry.errorAt;
  }
  else if (entry.accepted !== accepted || JSON.stringify(entry.errorAt) !== JSON.stringify(errorAt))
    drift.push(entry.id);
}
if (record) {
  data.cases.sort((a, b) => a.id.localeCompare(b.id, 'en'));
  await writeFile(fixture, JSON.stringify(data, null, 1) + '\n');
  console.log(`${data.cases.length} probes recorded`);
}
else if (drift.length) {
  console.error = globalThis.console.log;
  console.log(`${drift.length} recorded verdicts differ from the installed mermaid13: ${drift.join(', ')}`);
  process.exitCode = 1;
}
else console.log(`${data.cases.length} probes agree with the installed mermaid13`);
