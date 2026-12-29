import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { access, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { buildInventory, mergeInventory, validateCoverage, validateEvidence } from './coverage.mjs';

// Discovery tests read a mermaid checkout at the inventory tag; set MERMAID_SOURCE_ROOT to run them.
const checkout = process.env.MERMAID_SOURCE_ROOT;
const discovery = { skip: checkout ? false : 'set MERMAID_SOURCE_ROOT to a mermaid checkout at the inventory tag' };
let discovered;
const discover = async () => discovered ??= await buildInventory(checkout);

const matrix = JSON.parse(await readFile(new URL('../../docs/internal/mermaid-coverage.json', import.meta.url), 'utf8'));

test('coverage inventories 35 modules with distinct feature rows and explicit unknowns', () => {
  assert.equal(validateCoverage(matrix), matrix.features.length);
  assert.ok(matrix.modules.every(module => module.syntaxDocs === false
    || matrix.features.some(feature => feature.module === module.id && feature.category === 'syntax')));
  assert.deepEqual(matrix.modules.filter(module => module.syntaxDocs === false).map(module => module.id), ['zenuml']);
  // An unknown is a status of its own, never a missing or made-up one.
  for (const [parser, accepted] of [['unverified', true], ['partial', true], [undefined, false], ['', false], ['done', false]]) {
    const changed = structuredClone(matrix), row = changed.features.find(feature => feature.parser === 'implemented');
    row.parser = parser;
    if (accepted) assert.equal(validateCoverage(changed), matrix.features.length);
    else assert.throws(() => validateCoverage(changed), /Invalid parser status/);
  }
});

test('coverage rejects duplicate features, missing modules and unsupported completion claims', () => {
  const duplicate = structuredClone(matrix);
  duplicate.features.push(duplicate.features[0]);
  assert.throws(() => validateCoverage(duplicate), /Duplicate feature/);
  const missing = structuredClone(matrix);
  missing.modules.pop();
  assert.throws(() => validateCoverage(missing), /all 35/);
  const unsupported = structuredClone(matrix);
  unsupported.features[0].pixels = 'implemented';
  unsupported.features[0].evidence = {};
  assert.throws(() => validateCoverage(unsupported), /Unsupported completion claim/);
});

test('coverage requires semantics and readability rather than identical pixels', () => {
  assert.equal(matrix.completionPolicy.exactPixelMatch, false);
  const strict = structuredClone(matrix);
  strict.completionPolicy.exactPixelMatch = true;
  assert.throws(() => validateCoverage(strict), /not identical pixels/);
});

test('coverage discovers optional Journey typography without configuration defaults', discovery, async () => {
  const discovered = await discover();
  for (const key of ['taskFontSize', 'taskFontFamily', 'titleFontFamily']) {
    const row = discovered.features.find(feature => feature.id === `journey/config/${key}`);
    assert.ok(row, `Missing optional Journey option ${key}`);
    assert.ok(row.upstream.source.endsWith('/layout/env.ts'));
    assert.equal(row.pixels, 'unverified');
  }
  assert.equal(discovered.features.filter(feature => feature.id === 'journey/config/titleFontSize').length, 1);
});

test('coverage discovers diagram configuration defaults and source-only options', discovery, async () => {
  const discovered = await discover();
  const defaults = discovered.features.filter(feature => feature.module === 'agentflow' && feature.category === 'config');
  assert.deepEqual(defaults.map(feature => feature.id.split('/').at(-1)).sort(),
    ['diagramPadding', 'minNodeWidth', 'nodeSpacing', 'rankSpacing', 'theme', 'titleTopMargin', 'useMaxWidth', 'wrappingWidth']);
  assert.ok(defaults.every(feature => feature.upstream.source === 'packages/diagram-agentflow/src/generated/config-defaults.ts'));
  assert.ok(discovered.features.some(feature => feature.id === 'flowchart/config/subGraphTitleMargin.top'));
  assert.ok(!discovered.features.some(feature => feature.id === 'flowchart/config/top'));
  const sequence = discovered.features.filter(feature => feature.module === 'sequence' && feature.category === 'config');
  assert.ok(sequence.some(feature => feature.id === 'sequence/config/diagramMarginX' && feature.upstream.source.endsWith('/layout/metrics.ts')));
  assert.ok(sequence.some(feature => feature.id === 'sequence/config/wrapPadding'));
  assert.ok(sequence.some(feature => feature.id === 'sequence/config/showSequenceNumbers'));
  for (const key of ['messageAlign', 'noteAlign'])
    assert.ok(sequence.some(feature => feature.id === `sequence/config/${key}`));
  for (const role of ['actor', 'message', 'note'])
    for (const suffix of ['FontFamily', 'FontSize', 'FontWeight'])
      assert.ok(sequence.some(feature => feature.id === `sequence/config/${role}${suffix}`));
  assert.ok(sequence.some(feature => feature.id === 'sequence/config/fontSize'));
  for (const key of ['borderColorArray', 'bkgColorArray'])
    assert.ok(discovered.features.some(feature => feature.id === `agentflow/theme/${key}`));
  assert.ok(discovered.features.some(feature => feature.id === 'xychart/theme/plotColorArray'));
  assert.ok(sequence.some(feature => feature.id === 'sequence/config/useMaxWidth'));
  for (const id of ['gantt', 'gitgraph', 'timeline'])
    assert.ok(discovered.features.some(feature => feature.id === `${id}/config/useMaxWidth`));
});

test('coverage inventories all optional C4 role font families beyond schema defaults', discovery, async () => {
  const discovered = await discover();
  const roles = ['person', 'external_person', 'system', 'external_system', 'system_db', 'external_system_db',
    'system_queue', 'external_system_queue', 'container', 'external_container', 'container_db', 'external_container_db',
    'container_queue', 'external_container_queue', 'component', 'external_component', 'component_db', 'external_component_db',
    'component_queue', 'external_component_queue', 'boundary', 'message'];
  const families = discovered.features.filter(feature => /^c4\/config\/.+FontFamily$/.test(feature.id));
  assert.deepEqual(families.map(feature => feature.id).sort(), roles.map(role => `c4/config/${role}FontFamily`).sort());
  assert.ok(families.every(feature => feature.upstream.source.endsWith('/config.ts') && feature.upstream.sha256));
  assert.equal(new Set(families.map(feature => feature.id)).size, 22);
  assert.ok(discovered.features.some(feature => feature.id === 'c4/config/root.wrap'));
});

test('coverage requires a stage-specific reason for non-applicable work', () => {
  const copy = structuredClone(matrix);
  const feature = copy.features.find(feature => feature.module === 'eventmodeling' && feature.id.endsWith('/audit/geometry'));
  feature.parser = 'not-applicable';
  feature.notApplicable = { ...feature.notApplicable, parser: 'Geometry is a rendering contract with no additional parser syntax.' };
  assert.equal(validateCoverage(copy), copy.features.length);
  feature.notApplicable.parser = '  ';
  assert.throws(() => validateCoverage(copy), /Missing applicability reason/);
  feature.notApplicable.parser = 'Geometry has no parser syntax.';
  feature.parser = 'implemented';
  assert.throws(() => validateCoverage(copy), /Unexpected applicability reason/);
});

test('coverage resolves evidence files, test symbols and reference cases', async () => {
  assert.ok(await validateEvidence(matrix) > 0);
});

test('coverage lists only implementation files that exist', async () => {
  for (const module of matrix.modules)
    for (const file of module.implementation) await access(new URL(`../../${file}`, import.meta.url));
});

test('coverage rejects stale reconciled corpus snapshots', async () => {
  const stale = structuredClone(matrix);
  stale.modules.find(module => module.id === 'eventmodeling').reconciliation.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for eventmodeling/);
});

test('coverage rejects stale supplementary palette snapshots', async () => {
  const stale = structuredClone(matrix);
  stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora[0].corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*themes.json/);
});

test('coverage rejects stale supplementary interaction snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/interactions.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*interactions.json/);
});

test('coverage rejects stale supplementary SVG snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/svg.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*svg.json/);
});

test('coverage rejects stale supplementary clickable snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/clickable.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*clickable.json/);
});

test('coverage rejects stale supplementary block-label snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/labels.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*labels.json/);
});

test('coverage rejects stale supplementary quoted-label snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/quotes.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*quotes.json/);
});

test('coverage rejects stale supplementary identity snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/identities.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*identities.json/);
});

test('coverage rejects stale supplementary shape snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/shapes.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*shapes.json/);
});

test('coverage rejects stale supplementary label-value snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/label-values.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*label-values.json/);
});

test('coverage rejects stale supplementary label-type snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/label-types.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*label-types.json/);
});

test('coverage rejects stale supplementary collection snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/collections.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*collections.json/);
});

test('coverage rejects stale supplementary edge-class snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/edge-classes.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*edge-classes.json/);
});

test('coverage rejects stale supplementary reserved-id snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/reserved.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*reserved.json/);
});

test('coverage rejects stale supplementary rich-label snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/rich-labels.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*rich-labels.json/);
});

test('coverage rejects stale supplementary bullet snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/bullets.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*bullets.json/);
});

test('coverage rejects stale supplementary label-wrap snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/label-wraps.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*label-wraps.json/);
});

test('coverage rejects stale supplementary scalar snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/scalars.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*scalars.json/);
});

test('coverage rejects stale supplementary joined-metadata snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/joined-metadata.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*joined-metadata.json/);
});

test('coverage rejects stale supplementary plain-label snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/plain-labels.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*plain-labels.json/);
});

test('coverage rejects stale supplementary flow-list snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/flow-lists.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*flow-lists.json/);
});

test('coverage rejects stale supplementary label-diagnostic snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/label-diagnostics.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*label-diagnostics.json/);
});

test('coverage rejects stale supplementary metadata-key snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/metadata-keys.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*metadata-keys.json/);
});

test('coverage rejects stale supplementary metadata-comma snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/metadata-commas.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*metadata-commas.json/);
});

test('coverage rejects stale supplementary metadata-fragment snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/metadata-fragments.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*metadata-fragments.json/);
});

test('coverage rejects stale supplementary nested-collection snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/nested-collections.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*nested-collections.json/);
});

test('coverage rejects stale supplementary shadow snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/shadows.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*shadows.json/);
});

test('coverage rejects stale supplementary sequence-key snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/sequence-keys.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*sequence-keys.json/);
});

test('coverage rejects stale supplementary scalar-key snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'agentflow').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/scalar-keys.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot for agentflow: .*scalar-keys.json/);
});

for (const id of ['pie', 'er', 'architecture', 'timeline', 'requirement', 'sequence', 'journey', 'kanban', 'gitgraph', 'state', 'c4', 'quadrant', 'radar', 'sankey', 'packet', 'treemap', 'mindmap', 'ishikawa', 'cynefin', 'venn', 'treeview']) {
  test(`coverage rejects stale ${id} core audit snapshots`, async () => {
    const stale = structuredClone(matrix);
    stale.modules.find(module => module.id === id).reconciliation.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

test('coverage rejects stale evidence paths, test names and case identifiers', async () => {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-evidence-'));
  try {
    await writeFile(path.join(directory, 'Tests.cs'), 'public void PreservesAliases() {}');
    await writeFile(path.join(directory, 'cases.json'), JSON.stringify({ cases: [{ id: 'alias-ui' }] }));
    const evidence = target => ({ features: [{ evidence: { parser: [target] } }] });
    assert.equal(await validateEvidence(evidence('Tests.cs#PreservesAliases'), directory), 1);
    assert.equal(await validateEvidence(evidence('cases.json#alias-ui'), directory), 1);
    await assert.rejects(validateEvidence(evidence('Missing.cs'), directory), /ENOENT/);
    await assert.rejects(validateEvidence(evidence('Tests.cs#DeletedTest'), directory), /Unknown evidence symbol/);
    await assert.rejects(validateEvidence(evidence('cases.json#deleted-case'), directory), /Unknown evidence case/);
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
});

for (const id of ["agentflow","block","class","flowchart","flowchart-lanes","gantt","info","railroad","usecase","wardley","xychart"]) {
  test(`coverage rejects stale final core snapshots for ${id}`, async () => {
    const stale = structuredClone(matrix);
    const module = stale.modules.find(module => module.id === id);
    const record = id === 'agentflow' ? module.reconciliation.additionalCorpora.find(record => record.corpus.endsWith('/Completion/agentflow.json')) : module.reconciliation;
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

for (const id of ['flowchart', 'flowchart-lanes']) {
  test(`coverage rejects stale ${id} configuration snapshots`, async () => {
    const stale = structuredClone(matrix);
    const record = stale.modules.find(module => module.id === id).reconciliation.additionalCorpora
      .find(record => record.corpus.endsWith('/Completion/configuration.json'));
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

test('coverage rejects stale sequence configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'sequence').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/sequence-configuration.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale sequence detail configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'sequence').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/sequence-details.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale sequence alignment configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'sequence').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/sequence-alignment.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale sequence font configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'sequence').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/sequence-fonts.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale packet configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'packet').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/packet-configuration.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale radar factor configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'radar').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/radar-factors.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale Radar canvas configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'radar').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/radar-canvas.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale Venn canvas configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'venn').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/venn-canvas.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale rendered semantic snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'venn').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/render-semantics.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale Ishikawa padding configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'ishikawa').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/ishikawa-padding.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale Cynefin description configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'cynefin').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/cynefin-descriptions.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

test('coverage rejects stale Kanban geometry configuration snapshots', async () => {
  const stale = structuredClone(matrix);
  const record = stale.modules.find(module => module.id === 'kanban').reconciliation.additionalCorpora
    .find(record => record.corpus.endsWith('/Completion/kanban-geometry.json'));
  record.corpusSha256 = '0'.repeat(64);
  await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
});

for (const id of ['agentflow', 'xychart']) {
  test(`coverage rejects stale ${id} escaped palette snapshots`, async () => {
    const stale = structuredClone(matrix);
    const record = stale.modules.find(module => module.id === id).reconciliation.additionalCorpora
      .find(record => record.corpus.endsWith('/Completion/palette-escaping.json'));
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

for (const id of ['sankey', 'xychart']) {
  test(`coverage rejects stale ${id} chart configuration snapshots`, async () => {
    const stale = structuredClone(matrix);
    const record = stale.modules.find(module => module.id === id).reconciliation.additionalCorpora
      .find(record => record.corpus.endsWith(`/${id}-configuration.json`));
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

for (const id of ['architecture', 'block', 'c4', 'class', 'cynefin', 'er', 'gantt', 'gitgraph', 'ishikawa', 'journey', 'kanban', 'mindmap', 'packet', 'pie', 'quadrant', 'radar', 'railroad', 'requirement', 'sankey', 'state', 'timeline', 'treemap', 'treeview', 'usecase', 'venn', 'wardley', 'xychart']) {
  test(`coverage rejects stale ${id} responsive SVG snapshots`, async () => {
    const stale = structuredClone(matrix);
    const record = stale.modules.find(module => module.id === id).reconciliation.additionalCorpora
      .find(record => record.corpus.endsWith('/Completion/svg-configuration.json'));
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

for (const id of ['flowchart', 'sankey', 'pie', 'xychart']) {
  test(`coverage rejects stale ${id} configuration escape snapshots`, async () => {
    const stale = structuredClone(matrix);
    const record = stale.modules.find(module => module.id === id).reconciliation.additionalCorpora
      .find(record => record.corpus.endsWith('/Completion/configuration-escaping.json'));
    record.corpusSha256 = '0'.repeat(64);
    await assert.rejects(validateEvidence(stale), /Stale reconciliation snapshot/);
  });
}

test('rebuilding keeps reviewed statuses and reports added, removed and changed rows', () => {
  const stages = { parser: 'implemented', model: 'partial', pixels: 'partial', svg: 'partial', raster: 'partial' };
  const row = (id, extra = {}) => ({ id, module: 'pie', category: 'syntax', description: id, upstream: { source: 'a', sha256: '0'.repeat(64) },
    parser: 'unverified', model: 'unverified', pixels: 'unverified', svg: 'unverified', raster: 'unverified', probes: {}, evidence: {}, ...extra });
  const previous = { reference: { primary: 'old' }, exceptions: ['kept'], modules: [{ id: 'pie', reconciliation: { corpus: 'x' }, note: 'reviewed' }],
    features: [row('pie/syntax/T.Kept', { ...stages, notes: 'why' }), row('pie/syntax/T.Gone', stages), row('pie/contract/manual', { category: 'contract' }),
      row('pie/known-gap/text', { category: 'known-gap', description: 'Reviewed wording' })] };
  const current = { reference: { primary: 'new' }, policy: 'p', modules: [{ id: 'pie', upstreamSources: [], note: 'generated' }],
    features: [row('pie/syntax/T.Kept', { description: 'new docs' }), row('pie/syntax/T.New'), row('pie/known-gap/text', { category: 'known-gap', description: 'Builder text' })] };
  const { matrix: merged, report } = mergeInventory(previous, current);
  const kept = merged.features.find(feature => feature.id === 'pie/syntax/T.Kept');
  assert.equal(kept.parser, 'implemented');
  assert.equal(kept.notes, 'why');
  assert.equal(kept.description, 'new docs');
  assert.equal(merged.features.find(feature => feature.id === 'pie/known-gap/text').description, 'Reviewed wording');
  assert.ok(merged.features.some(feature => feature.id === 'pie/contract/manual'));
  assert.deepEqual(report.added, ['pie/syntax/T.New']);
  assert.deepEqual(report.removed.map(entry => entry.id), ['pie/syntax/T.Gone']);
  assert.deepEqual(report.changed.map(entry => entry.id), ['pie/syntax/T.Kept']);
  assert.deepEqual(merged.exceptions, ['kept']);
  assert.equal(merged.reference.primary, 'new');
  assert.deepEqual(merged.modules[0].reconciliation, { corpus: 'x' });
  assert.equal(merged.modules[0].note, 'reviewed');
});
