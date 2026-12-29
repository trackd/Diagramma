import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

test('LabelFontTables.Generated.cs is what font-tables.mjs writes from mermaid/fonts/*.json', () => {
  const script = fileURLToPath(new URL('./font-tables.mjs', import.meta.url));
  const run = spawnSync(process.execPath, [script, '--check'], { encoding: 'utf8', timeout: 10000 });
  assert.equal(run.status, 0, run.stderr);
});
