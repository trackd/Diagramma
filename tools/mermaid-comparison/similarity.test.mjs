import { strict as assert } from 'node:assert';
import { test } from 'node:test';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { PNG } from 'pngjs';
import { comparePixels } from './similarity.mjs';

function image(x, color = [0, 0, 0]) {
  const data = new Uint8Array(9 * 4 * 4).fill(255);
  for (let y = 1; y < 3; y++)
    for (let dx = 0; dx < 2; dx++)
      data.set([...color, 255], ((y * 9) + x + dx) * 4);
  return data;
}

test('matches identical and slightly shifted foreground', () => {
  assert.equal(comparePixels(image(1), image(1), 9, 4).score, 1);
  assert.equal(comparePixels(image(1), image(3), 9, 4).score, 1);
  assert.ok(comparePixels(image(1), image(6), 9, 4).score < 1);
});

test('penalizes missing and recolored content independently of white space', () => {
  const blank = new Uint8Array(9 * 4 * 4).fill(255);
  assert.equal(comparePixels(image(1), blank, 9, 4).score, 0);
  assert.equal(comparePixels(image(1), image(1, [255, 0, 0]), 9, 4).score, 0);
  assert.equal(comparePixels(blank, blank, 9, 4).score, 1);
});

test('assessment embeds comparisons and reports missing previews', async () => {
  const directory = await mkdtemp(path.join(os.tmpdir(), 'diagramma-assessment-'));
  try {
    const fixture = name => ({ name, engines: { v13: {}, diagramma: {} }, diagnostics: '', error: null,
      triage: { possiblyMissingLabels: [], blockArrowException: false, noisyPixelDiff: { v13: 0 } } });
    await writeFile(path.join(directory, 'metadata.json'), JSON.stringify({ fixtures: [fixture('ok'), fixture('missing')] }));
    const png = PNG.sync.write({ width: 1, height: 1, data: Buffer.from([0, 0, 0, 255]) });
    await Promise.all(['.mermaid.png', '.diagramma.png', '.diff.png'].map(suffix => writeFile(path.join(directory, `ok${suffix}`), png)));
    await writeFile(path.join(directory, 'ok.mmd'), 'flowchart TD\nA-->B');
    await writeFile(path.join(directory, 'ok.mermaid.svg'), '<svg/>');
    await writeFile(path.join(directory, 'ok.svg'), '<svg/>');
    execFileSync(process.execPath, [fileURLToPath(new URL('./assess.mjs', import.meta.url)), directory]);
    const html = await readFile(path.join(directory, 'assessment.html'), 'utf8');
    assert.match(html, /href="#ok"/);
    assert.match(html, /src="data:image\/png;base64,/);
    assert.match(html, /href="data:text\/plain;base64,/);
    assert.match(html, /href="data:image\/svg\+xml;base64,/);
    assert.match(html, /Missing preview: missing\.mermaid\.png/);
    assert.doesNotMatch(html, /(?:src|href)="(?:ok|missing)\./);
    assert.match(html, /High scores do not prove correct labels, connections or overlap-free output/);
  } finally {
    await rm(directory, { recursive: true });
  }
});
