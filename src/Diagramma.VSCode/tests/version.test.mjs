// Get-NextVersion.ps1 with answers that are made up here: the Marketplace is not asked.
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('../Get-NextVersion.ps1', import.meta.url));
let folder;
before(() => { folder = mkdtempSync(path.join(tmpdir(), 'diagramma-version-')); });
after(() => rmSync(folder, { recursive: true, force: true }));

const extension = (versions, name = 'diagramma', publisher = 'trackd') =>
  ({ extensionName: name, publisher: { publisherName: publisher }, versions: versions?.map(version => ({ version })) });
const answer = (...extensions) => JSON.stringify({ results: [{ extensions, pagingToken: null }] });

function next(own, text) {
  const packagePath = path.join(folder, 'package.json'), answerPath = path.join(folder, 'answer.json');
  writeFileSync(packagePath, JSON.stringify({ name: 'diagramma', publisher: 'trackd', version: own }));
  writeFileSync(answerPath, text);
  const run = spawnSync('pwsh', ['-NoLogo', '-NoProfile', '-NonInteractive', '-File', script, '-PackagePath', packagePath, '-AnswerPath', answerPath], { encoding: 'utf8' });
  assert.equal(run.error, undefined);
  return { code: run.status, version: run.stdout.trim(), error: run.stderr };
}

for (const [name, own, text, expected] of [
  ['an extension that is not there yet has the version of package.json', '0.1.0', answer(), '0.1.0'],
  ['one that is there gets 1 more', '0.1.0', answer(extension(['0.1.0'])), '0.1.1'],
  ['the highest counts, as numbers and in any order', '0.1.0', answer(extension(['0.1.9', '0.1.10', '0.1.2'])), '0.1.11'],
  ['a higher one in package.json wins', '0.2.0', answer(extension(['0.1.7', '0.1.6'])), '0.2.0'],
  ['a lower one in package.json does not', '0.1.3', answer(extension(['0.2.4', '0.1.2'])), '0.2.5'],
]) {
  test(name, () => {
    const { code, version, error } = next(own, text);
    assert.equal(code, 0, error);
    assert.equal(version, expected);
  });
}

for (const [name, text] of [
  ['no JSON', '<html>Service unavailable</html>'],
  ['an empty answer', ''],
  ['an error in JSON', '{"message":"TF400898: An Internal Error Occurred."}'],
  ['no results', '{"results":[]}'],
  ['results without a list of extensions', '{"results":[{"pagingToken":null}]}'],
  ['an extension without versions', answer(extension([]))],
  ['an extension without a list of versions', answer(extension(undefined))],
  ['another extension', answer(extension(['0.1.0'], 'other'))],
  ['another publisher', answer(extension(['0.1.0'], 'diagramma', 'someone'))],
  ['a version that is none', answer(extension(['0.1.0', '1.x']))],
]) {
  test(`${name}: stops, and names no version`, () => {
    const { code, version, error } = next('0.1.0', text);
    assert.notEqual(code, 0);
    assert.equal(version, '');
    assert.notEqual(error, '');
  });
}
