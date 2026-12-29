import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdir, mkdtemp, readFile, readdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { openBrowser, refuseEdge } from './browser.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const needsBrowser = { skip: !process.env.CHROME_PATH };

/** Runs a script that has openBrowser in a node process whose temp folder is its own, and says what it left there. */
async function runWith(body, { before } = {}) {
  // A short name: Chromium keeps a socket in the temp folder, whose whole path has a limit of about 100 characters.
  const folder = await mkdtemp(path.join(tmpdir(), 'dbt-'));
  try {
    if (before) await mkdir(path.join(folder, before, 'Default'), { recursive: true });
    const source = `import { readdirSync } from 'node:fs'; import { openBrowser } from ${JSON.stringify(pathToFileURL(path.join(here, 'browser.mjs')).href)};
      const profiles = () => readdirSync(${JSON.stringify(folder)}).filter(name => name.startsWith('diagramma-browser-'));\n${body}`;
    const child = spawnSync(process.execPath, ['--input-type=module', '-e', source],
      { encoding: 'utf8', timeout: 240_000, env: { ...process.env, TEMP: folder, TMP: folder, TMPDIR: folder } });
    return { status: child.status, output: child.stdout.trim(), error: child.stderr, left: await readdir(folder) };
  } finally { await rm(folder, { recursive: true, force: true, maxRetries: 20, retryDelay: 100 }); }
}

test('a closed browser leaves no profile, and had one of its own', needsBrowser, async () => {
  const run = await runWith(`const browser = await openBrowser(); await (await browser.newPage()).setContent('<p>x</p>');
    console.log(profiles().length); await browser.close(); console.log(profiles().length);`);
  assert.deepEqual([run.status, run.output.split(/\r?\n/), run.left], [0, ['1', '0'], []], run.error);
});

test('a run that throws, or exits, with the browser open leaves nothing', needsBrowser, async () => {
  const thrown = await runWith(`const browser = await openBrowser(); await browser.newPage(); throw new Error('stopped on purpose');`);
  assert.equal(thrown.status, 1);
  assert.match(thrown.error, /stopped on purpose/);
  assert.deepEqual(thrown.left, []);
  const exited = await runWith(`const browser = await openBrowser(); await browser.newPage(); process.exit(3);`);
  assert.deepEqual([exited.status, exited.left], [3, []], exited.error);
});

test('a run that exits while the browser starts leaves no profile', needsBrowser, async () => {
  // The browser has written to its profile, so it runs; openBrowser has not returned it.
  const run = await runWith(`let opened = false; openBrowser().then(() => { opened = true; });
    setInterval(() => { if (opened || readdirSync(process.env.TMPDIR + '/' + profiles()[0]).length) { console.log(opened); process.exit(3); } }, 1);`);
  assert.deepEqual([run.status, run.left.filter(name => name.startsWith('diagramma-browser-'))], [3, []], run.error);
});

// A test cannot press Ctrl+C on Windows (kill('SIGINT') ends a process there without telling it), so the script raises
// the event that Node raises for it.
test('Ctrl+C leaves nothing', needsBrowser, async () => {
  const run = await runWith(`const browser = await openBrowser(); await browser.newPage(); process.emit('SIGINT', 'SIGINT', 2); setInterval(() => {}, 1000);`);
  assert.deepEqual([run.status, run.left], [130, []], run.error);
});

test('what a killed run left goes with the next, and a running one keeps its own', async () => {
  // No process has an id this high on Windows or Linux.
  const gone = 'diagramma-browser-2000000001-abc';
  const run = await runWith(`await openBrowser({ executablePath: 'nothing-here' }).catch(() => {}); console.log(profiles().length);`, { before: gone });
  assert.deepEqual([run.output, run.left], ['0', []], run.error);
  const kept = `diagramma-browser-${process.pid}-abc`;
  assert.deepEqual((await runWith(`await openBrowser({ executablePath: 'nothing-here' }).catch(() => {});`, { before: kept })).left, [kept]);
});

test('Microsoft Edge is refused, and says why', async () => {
  for (const name of ['C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', '/usr/bin/microsoft-edge-stable', '/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge'])
    await assert.rejects(openBrowser({ executablePath: name }), /copies your browsing data/);
  refuseEdge('C:\\tools\\chrome-headless-shell.exe');
});

test('no other script starts a browser', async () => {
  const found = [];
  for (const folder of [here, path.join(here, '../benchmarks'), path.join(here, '../benchmarks/js')])
    for (const entry of await readdir(folder, { withFileTypes: true })) {
      if (!entry.isFile() || !/\.[cm]?js$/.test(entry.name) || /^browser(\.test)?\.mjs$/.test(entry.name)) continue;
      const source = await readFile(path.join(folder, entry.name), 'utf8');
      if (/\.launch(PersistentContext|Server)?\(|from ['"](puppeteer|playwright)/.test(source)) found.push(entry.name);
    }
  assert.deepEqual(found, [], 'use openBrowser from browser.mjs');
});
