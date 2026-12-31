// Runs every comparison with Mermaid 13 and prints one summary: `node check.mjs [--source-root CHECKOUT] [--only NAME,…]`.
// A step's whole output is in output/check/NAME.log; the exit code is 1 when a step fails.
import { spawn } from 'node:child_process';
import { createWriteStream, existsSync, mkdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const here = dirname(fileURLToPath(import.meta.url));
const { values } = parseArgs({ options: { 'source-root': { type: 'string' }, only: { type: 'string' } } });
const root = values['source-root'] ?? process.env.MERMAID_SOURCE_ROOT;
const logs = join(here, 'output', 'check');
const exporter = join(here, 'Exporter', 'bin', 'Release', 'net10.0', 'Diagramma.Exporter.dll');
const env = { ...process.env, DIAGRAMMA_EXPORTER: exporter, DIAGRAMMA_SVG_EXPORTER: exporter, ...(root ? { MERMAID_SOURCE_ROOT: root } : {}) };

// The line of a step's output that says how it went; the last one that matches, or its last line.
const steps = [
  { name: 'conformance', what: 'parser accepts and refuses as Mermaid', needs: 'source-root', run: ['conformance-corpus.mjs', '--record', '--source-root', root], line: /statuses changed/, good: /^0 parser statuses changed/m },
  { name: 'meaning', what: 'SVG: nodes, links, labels and order', run: ['meaning-corpus.mjs'], line: /cases compared/ },
  { name: 'text', what: 'terminal text against `ascii`', run: ['text-meaning.mjs'], line: /drawings compared/ },
  { name: 'png', what: 'PNG against its own SVG in Chromium', run: ['png-check.mjs'], line: /PNGs compared/ },
  { name: 'matrix', what: 'support matrix is current', run: ['support-matrix.mjs'] },
  { name: 'tests', what: 'the tools, and what they check in passing', run: ['--test', '*.test.mjs'], line: /^# (?:pass|fail) / },
];

const only = values.only?.split(',');
const unknown = only?.filter((name) => !steps.some((step) => step.name === name)) ?? [];
if (unknown.length > 0) {
  console.error(`No step ${unknown.join(', ')}; there are ${steps.map((step) => step.name).join(', ')}.`);
  process.exit(2);
}
mkdirSync(logs, { recursive: true });

/** Runs a command with its output in a log; its exit code and seconds. */
function run(name, command, args, cwd = here) {
  const started = Date.now();
  const log = createWriteStream(join(logs, `${name}.log`));
  return new Promise((resolve) => {
    const child = spawn(command, args, { cwd, env, stdio: ['ignore', 'pipe', 'pipe'] });
    const done = (code, error) => log.end(error ? `${error}\n` : '', () => resolve({ code, seconds: Math.round((Date.now() - started) / 1000) }));
    child.stdout.pipe(log, { end: false });
    child.stderr.pipe(log, { end: false });
    child.on('error', (error) => done(1, error));
    child.on('close', (code) => done(code ?? 1));
  });
}

function said({ name, line }) {
  const lines = readFileSync(join(logs, `${name}.log`), 'utf8').trimEnd().split('\n');
  const found = line ? lines.filter((text) => line.test(text)) : [];
  return found.length > 0 ? found.slice(-2).map((text) => text.replace(/^# /, '')).join(', ') : lines.at(-1);
}

const build = await run('build', 'dotnet', ['build', 'Exporter/Exporter.csproj', '-c', 'Release', '-v', 'q', '--nologo']);
if (build.code !== 0 || !existsSync(exporter)) {
  console.error(`The exporter does not build; see ${join(logs, 'build.log')}.`);
  process.exit(1);
}

let failed = 0;
async function take(step) {
  if (step.needs && !root) {
    console.log(`skipped  ${step.name.padEnd(12)} ${step.what}: give --source-root, a checkout of mermaid at 13.0.0`);
    return;
  }
  let { code, seconds } = await run(step.name, process.execPath, step.run);
  // The conformance corpus records what changed and ends well.
  if (step.good && !step.good.test(readFileSync(join(logs, `${step.name}.log`), 'utf8'))) code ||= 1;
  if (code !== 0) failed++;
  console.log(`${code === 0 ? 'ok     ' : 'FAILED '}  ${step.name.padEnd(12)} ${String(seconds).padStart(4)} s  ${said(step)}`);
}

// The conformance corpus writes what the others read. The rest run two at a time: each keeps several processes busy itself.
const queue = steps.filter((step) => !only || only.includes(step.name));
if (queue[0]?.name === 'conformance') await take(queue.shift());
await Promise.all([0, 1].map(async () => {
  for (let step; (step = queue.shift()); ) await take(step);
}));
console.log(failed === 0 ? 'Every comparison is as recorded.' : `${failed} failed; their output is in ${logs}.`);
process.exitCode = failed === 0 ? 0 : 1;
