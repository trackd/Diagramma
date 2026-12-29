import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { spawnSync } from 'node:child_process';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { compassCases, generatedCases, generatedTypes } from './generated-graphs.mjs';
import { measure } from './layered-routes.mjs';

test('the generated graphs are the same on every machine and run', () => {
  const cases = generatedCases(400), text = cases.map(entry => entry.source).join('');
  assert.deepEqual(cases.slice(0, 4).map(entry => entry.module), generatedTypes);
  assert.equal(new Set(cases.map(entry => entry.source)).size, 400);
  assert.equal(createHash('sha256').update(text).digest('hex').slice(0, 16), 'f629000f7649f88b');
  // A shorter run holds the first of a longer one.
  assert.deepEqual(generatedCases(8), cases.slice(0, 8));
});

test('the small compass flowcharts are the same on every machine and run', () => {
  const cases = compassCases(100);
  assert.equal(createHash('sha256').update(cases.map(entry => entry.source).join('')).digest('hex').slice(0, 16), '7ca86eb0f2b53dbf');
  assert.deepEqual(compassCases(8), cases.slice(0, 8));
});

// 13.0.0: 1138 bends, 292 crossings, 44 lines through a box, 16 shared tracks, 27 cramped (node layered-routes.mjs --compass 100).
test('lines under compass keep off each other, off boxes and few crossings', { skip: !process.env.DIAGRAMMA_SVG_EXPORTER }, async () => {
  const folder = await mkdtemp(path.join(os.tmpdir(), 'compass-'));
  try {
    const sums = { bends: 0, crossings: 0, through: 0, behind: 0, tracks: 0, cramped: 0 }, cases = compassCases(100);
    for (const [i, { source }] of cases.entries()) await writeFile(path.join(folder, `${i}.mmd`), source);
    const run = spawnSync('dotnet', [process.env.DIAGRAMMA_SVG_EXPORTER, folder, path.join(folder, 'out'), '--available-width', '1000000', '--parts'], { encoding: 'utf8', maxBuffer: 1 << 28 });
    assert.equal(run.status, 0, run.stderr);
    for (const i of cases.keys()) {
      const parts = JSON.parse(await readFile(path.join(folder, 'out', `${i}.parts.json`), 'utf8')), edges = parts.filter(part => part.Kind === 'Edge');
      const counts = measure({
        nodes: parts.filter(part => part.Kind === 'Node').map(({ Bounds: [x, y, width, height] }) => [x, y, x + width, y + height]),
        edges: edges.map(part => part.Lines.filter(line => line.length >= 4)), ends: edges.map(part => [part.From, part.To]),
      });
      for (const key in sums) sums[key] += counts[key];
    }
    assert.deepEqual(sums, { bends: 1236, crossings: 208, through: 0, behind: 0, tracks: 2, cramped: 2 });
  } finally { await rm(folder, { recursive: true, force: true }); }
});
