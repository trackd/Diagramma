import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
export async function writeRunManifest(output, fixtures, options) {
  const command = (name, args) => execFileSync(name, args, { cwd: root, encoding: 'utf8' }).trim();
  const hash = data => createHash('sha256').update(data).digest('hex');
  const sources = {};
  for (const file of (await readdir(fixtures)).filter(file => file.endsWith('.mmd')).sort())
    sources[file] = hash(await readFile(path.join(fixtures, file)));
  const dependencies = {};
  dependencies.mermaid13 = options.referenceVersions?.v13
    ?? JSON.parse(await readFile(path.join(here, 'node_modules', 'mermaid13', 'package.json'), 'utf8')).version;
  const code = {};
  const files = new Set(command('git', ['ls-files', '--', 'src', 'tools/mermaid-comparison/Exporter', 'Directory.Build.props', 'global.json']).split(/\r?\n/));
  for (const file of (await readdir(here)).filter(file => file.endsWith('.mjs')))
    files.add(`tools/mermaid-comparison/${file}`);
  for (const file of [...files].filter(Boolean).sort())
    code[file] = hash(await readFile(path.join(root, file)));
  const manifest = { schemaVersion: 1, startedAt: new Date().toISOString(),
    commit: command('git', ['rev-parse', 'HEAD']), trackedDiffSha256: hash(command('git', ['diff', 'HEAD'])),
    workingTree: command('git', ['status', '--short']), node: process.version,
    dotnet: command('dotnet', ['--version']), platform: process.platform, architecture: process.arch,
    lockSha256: hash(await readFile(path.join(here, 'package-lock.json'))), dependencies,
    coverageSha256: hash(await readFile(path.join(root, 'docs/internal/mermaid-coverage.json'))),
    fixtures: sources, code, ...options };
  await writeFile(path.join(output, 'manifest.json'), JSON.stringify(manifest, null, 2));
}

export async function recordBrowserVersion(output, browser) {
  const file = path.join(output, 'manifest.json');
  const manifest = JSON.parse(await readFile(file, 'utf8'));
  manifest.browserVersion = await browser.version();
  await writeFile(file, JSON.stringify(manifest, null, 2));
}
