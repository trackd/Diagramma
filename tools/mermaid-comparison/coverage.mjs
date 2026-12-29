import { readFile, readdir, writeFile, access } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const matrixPath = path.join(root, 'docs/internal/mermaid-coverage.json');
const stages = ['parser', 'model', 'pixels', 'svg', 'raster'];
const statuses = new Set(['implemented', 'partial', 'missing', 'unverified', 'exception', 'not-applicable']);
const names = { agentflow: 'Agentflow', architecture: 'Architecture', block: 'Block', c4: 'C4', class: 'Class', cynefin: 'Cynefin',
  er: 'Entity', eventmodeling: 'EventModeling', 'flowchart-lanes': 'Flowchart', flowchart: 'Flowchart', gantt: 'Gantt',
  gitgraph: 'Git', info: 'Info', ishikawa: 'Ishikawa', journey: 'Journey', json: 'Json', kanban: 'Kanban', mindmap: 'Mindmap',
  packet: 'Packet', pie: 'Pie', quadrant: 'Quadrant', radar: 'Radar', railroad: 'Railroad', requirement: 'Requirement',
  sankey: 'Sankey', sequence: 'Sequence', state: 'State', timeline: 'Timeline', treemap: 'Treemap', treeview: 'TreeView',
  usecase: 'Usecase', venn: 'Venn', wardley: 'Wardley', xychart: 'Cartesian', zenuml: 'ZenUml' };
const moduleCount = Object.keys(names).length;

export function validateCoverage(matrix) {
  if (matrix.schemaVersion !== 1 || matrix.scope !== 'pixels' || matrix.reference.primary !== reference.primary
    || matrix.reference.tag !== reference.tag || matrix.reference.commit !== reference.commit
    || 'secondary' in matrix.reference) throw new Error('Unexpected coverage schema, scope or reference');
  if (matrix.completionPolicy?.exactPixelMatch !== false || matrix.completionPolicy?.semanticParity !== 'required'
    || matrix.completionPolicy?.readability !== 'required') throw new Error('Completion policy must prioritize semantics and readability, not identical pixels');
  if (matrix.modules.length !== moduleCount || new Set(matrix.modules.map(module => module.id)).size !== moduleCount
    || Object.keys(names).some(id => !matrix.modules.some(module => module.id === id)))
    throw new Error(`Coverage must inventory all ${moduleCount} pinned upstream modules`);
  const ids = new Set();
  for (const feature of matrix.features) {
    if (ids.has(feature.id)) throw new Error(`Duplicate feature ${feature.id}`);
    ids.add(feature.id);
    if (!matrix.modules.some(module => module.id === feature.module) || !feature.description
      || !feature.upstream?.source || !/^[a-f0-9]{64}$/.test(feature.upstream?.sha256 ?? ''))
      throw new Error(`Incomplete inventory row ${feature.id}`);
    for (const stage of stages) {
      const state = feature[stage];
      if (!statuses.has(state)) throw new Error(`Invalid ${stage} status for ${feature.id}`);
      if (state === 'not-applicable' && !feature.notApplicable?.[stage]?.trim())
        throw new Error(`Missing applicability reason for ${feature.id}/${stage}`);
      if (state !== 'not-applicable' && feature.notApplicable?.[stage])
        throw new Error(`Unexpected applicability reason for ${feature.id}/${stage}`);
      if (['implemented', 'exception'].includes(state)
        && (!feature.evidence?.[stage]?.length || !feature.probes?.valid || !feature.probes?.expected
          || !feature.probes?.malformed || !feature.probes?.recovery || (state === 'exception' && !feature.reason)))
        throw new Error(`Unsupported completion claim for ${feature.id}/${stage}`);
    }
  }
  for (const module of matrix.modules) {
    if ((module.syntaxDocs !== false && !matrix.features.some(feature => feature.module === module.id && feature.category === 'syntax'))
      || !matrix.features.some(feature => feature.module === module.id && feature.id.endsWith('/audit/semantics')))
      throw new Error(`Missing syntax or semantic inventory for ${module.id}`);
  }
  return matrix.features.length;
}

export async function validateEvidence(matrix, base = root) {
  const targets = new Set(matrix.features.flatMap(feature => [
    ...Object.values(feature.evidence ?? {}).flat(), ...Object.values(feature.probes ?? {}),
  ]).filter(Boolean));
  // Many rows name the same file: each is read, and its cases listed, once a call.
  const files = new Map();
  const read = async resolved => {
    let entry = files.get(resolved);
    if (!entry) files.set(resolved, entry = { content: await readFile(resolved) });
    return entry;
  };
  for (const target of targets) {
    const split = target.indexOf('#'), file = split < 0 ? target : target.slice(0, split), symbol = split < 0 ? '' : target.slice(split + 1);
    const resolved = path.resolve(base, file);
    if (!resolved.startsWith(path.resolve(base) + path.sep)) throw new Error(`Evidence must be within the repository: ${target}`);
    const entry = await read(resolved);
    if (!symbol) continue;
    if (file.endsWith('.json')) {
      entry.data ??= JSON.parse(entry.content);
      entry.ids ??= new Set([...(entry.data.cases ?? []), ...(entry.data.intentionalDifferences ?? [])].map(item => item.id));
      if (!entry.ids.has(symbol))
        throw new Error(`Unknown evidence case ${target}`);
    } else if (file.endsWith('.cs')) {
      const escaped = symbol.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
      entry.text ??= entry.content.toString('utf8');
      if (!new RegExp(`\\b${escaped}\\s*\\(`).test(entry.text)) throw new Error(`Unknown evidence symbol ${target}`);
    } else {
      throw new Error(`Unsupported evidence anchor ${target}`);
    }
  }
  for (const module of matrix.modules ?? []) {
    if (!module.reconciliation) continue;
    for (const record of [module.reconciliation, ...(module.reconciliation.additionalCorpora ?? [])]) {
      const entry = await read(path.resolve(base, record.corpus));
      entry.data ??= JSON.parse(entry.content);
      entry.sha256 ??= createHash('sha256').update(entry.content).digest('hex');
      if (record.reference !== entry.data.reference || record.cases !== entry.data.cases.length || record.corpusSha256 !== entry.sha256)
        throw new Error(`Stale reconciliation snapshot for ${module.id}: ${record.corpus}`);
    }
  }
  return targets.size;
}

/** Reconciled corpora recorded against an earlier reference: their evidence predates the inventory reference. */
export const olderReconciliations = matrix => matrix.modules.flatMap(module => module.reconciliation
  ? [module.reconciliation, ...(module.reconciliation.additionalCorpora ?? [])] : [])
  .filter(record => record.reference !== matrix.reference.primary);

// The inventory is built from an upstream source checkout (the v13 npm packages ship no source maps).
// `reference` pins the tag and commit; the installed `mermaid13` package must be the same release.
export const reference = { primary: '13.0.0', tag: 'mermaid@13.0.0', commit: '4a8460282dc6802e8c818d04d4be116b79d7d48a' };
const inventoryIntegrity = async () => JSON.parse(await readFile(path.join(here, 'package-lock.json'), 'utf8')).packages['node_modules/mermaid13']?.integrity;
const entryPoints = new Set(['.', './ascii', './language', './testing', './package.json']);
const excluded = /(?:\.spec|\.test|\.fixtures)\.ts$|\/(?:v12-specs|__tests__)\/|\/testing\.ts$/;

async function walk(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const files = await Promise.all(entries.map(entry => entry.isDirectory() ? walk(path.join(directory, entry.name))
    : entry.name.endsWith('.ts') ? [path.join(directory, entry.name)] : []));
  return files.flat();
}

/** Reads diagram packages from a mermaid monorepo checkout at the pinned tag. */
export async function readSourceCheckout(checkout, { expectedVersion = reference.primary, expectedCommit = reference.commit } = {}) {
  if (expectedCommit) {
    const head = execFileSync('git', ['-C', checkout, 'rev-parse', 'HEAD'], { encoding: 'utf8' }).trim();
    if (head !== expectedCommit) throw new Error(`Reference commit drift: expected ${expectedCommit}, got ${head}`);
  }
  const version = JSON.parse(await readFile(path.join(checkout, 'packages/mermaid/package.json'), 'utf8')).version;
  if (version !== expectedVersion) throw new Error(`Reference version drift: expected ${expectedVersion}, got ${version}`);
  const packages = (await readdir(path.join(checkout, 'packages'))).filter(name => name.startsWith('diagram-')).sort();
  const modules = [], sources = [];
  for (const name of packages) {
    const id = name.slice(8);
    const manifest = JSON.parse(await readFile(path.join(checkout, 'packages', name, 'package.json'), 'utf8'));
    modules.push(id, ...Object.keys(manifest.exports ?? {}).filter(key => !entryPoints.has(key)).map(key => `${id}-${key.slice(2)}`));
    for (const file of (await walk(path.join(checkout, 'packages', name, 'src'))).sort()) {
      const source = path.relative(checkout, file).replaceAll('\\', '/');
      if (!excluded.test(source)) sources.push({ source, content: await readFile(file, 'utf8') });
    }
  }
  return { version, modules: modules.sort(), sources };
}

export async function buildInventory(checkout, { expectedVersion = reference.primary, expectedCommit = reference.commit, allowUnknownModules = false } = {}) {
  if (!checkout) throw new Error('A mermaid source checkout is required (--source-root)');
  const { version, modules, sources: upstreamFiles } = await readSourceCheckout(checkout, { expectedVersion, expectedCommit });
  const features = [], inventory = [], seen = new Set();
  for (const id of modules) {
    if (!(id in names) && !allowUnknownModules) throw new Error(`New upstream module ${id}; review the inventory`);
    const type = names[id];
    const localDirectory = type ? `src/Diagramma/Mermaid/Diagrams/${type}` : null;
    const implementation = localDirectory ? (await readdir(path.join(root, localDirectory)))
      .filter(name => name.endsWith('.cs')).map(name => `${localDirectory}/${name}`) : [];
    const sources = [];
    const add = (category, key, description, upstream) => {
      const featureId = `${id}/${category}/${key}`;
      if (seen.has(featureId)) return;
      seen.add(featureId);
      features.push({ id: featureId, module: id, category, description, upstream,
        ...Object.fromEntries(stages.map(stage => [stage, type ? 'unverified' : 'missing'])),
        probes: { valid: null, malformed: null, recovery: null, expected: null }, evidence: {} });
    };
    const packageId = id.replace(/-.*$/, '');
    for (const { source, content } of upstreamFiles) {
      if (!source.startsWith(`packages/diagram-${packageId}/`)) continue;
      const upstream = { source, sha256: createHash('sha256').update(content).digest('hex') };
      sources.push(upstream);
      if (/\/generated\/(?:[\w-]+\.)?docs\.ts$/.test(source)) {
        for (const match of content.matchAll(/\[(\w+)\.(\w+)\]:\s*("(?:\\.|[^"\\])*")/g))
          add('syntax', `${match[1]}.${match[2]}`, JSON.parse(match[3]), upstream);
      }
      if (source.endsWith('/generated/config-defaults.ts')) {
        const visit = (value, prefix) => {
          if (value !== null && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).length) {
            for (const [key, nested] of Object.entries(value)) visit(nested, prefix ? `${prefix}.${key}` : key);
          } else add('config', prefix, `Source configuration ${prefix}; pinned default: ${JSON.stringify(value)}`, upstream);
        };
        let found = false;
        for (const declaration of content.matchAll(/export const \w+[^=]*=\s*\{/g)) {
          found = true;
          const start = declaration.index + declaration[0].length - 1;
          let stop = start, depth = 0, quoted = false, escaped = false;
          for (; stop < content.length; stop++) {
            const character = content[stop];
            if (quoted) {
              if (escaped) escaped = false;
              else if (character === '\\') escaped = true;
              else if (character === '"') quoted = false;
            } else if (character === '"') quoted = true;
            else if (character === '{') depth++;
            else if (character === '}' && --depth === 0) { stop++; break; }
          }
          if (depth !== 0) throw new Error(`Unclosed generated defaults in ${source}`);
          for (const [key, value] of Object.entries(JSON.parse(content.slice(start, stop)))) visit(value, key);
        }
        if (!found) throw new Error(`Cannot read generated defaults in ${source}`);
      }
      if (id === 'sequence' && source.endsWith('/layout/metrics.ts')) {
        const defaults = content.match(/const PX: MetricsTable = \{\s*defaults: \{([\s\S]*?)\n  \},/);
        if (!defaults) throw new Error('Cannot read pinned sequence pixel metric defaults');
        for (const match of defaults[1].matchAll(/^    (\w+): (\d+(?:\.\d+)?|xy\((\d+), (\d+)\)),/gm)) {
          const value = match[2].startsWith('xy') ? { x: Number(match[3]), y: Number(match[4]) } : Number(match[2]);
          add('config', match[1], `Source configuration ${match[1]}; pinned pixel metric default: ${JSON.stringify(value)}`, upstream);
        }
      }
      if (id === 'agentflow' && source.endsWith('/render/slots.ts') && content.includes('bkgColorArray')) {
        for (const key of ['borderColorArray', 'bkgColorArray'])
          add('theme', key, `Shared ${key} palette applied through fixed Agentflow kind/flow slots`, upstream);
      }
      if (id === 'xychart' && source.endsWith('/theme/table.ts') && content.includes("'plotColorArray'"))
        add('theme', 'plotColorArray', 'Shared chart-series palette inherited by the XY plot palette', upstream);
      if (id === 'journey' && source.endsWith('/layout/env.ts')) {
        for (const key of ['taskFontSize', 'taskFontFamily', 'titleFontFamily'])
          if (content.includes(`'${key}'`))
            add('config', key, `Optional source configuration ${key}; inherits theme typography`, upstream);
      }
      if (id === 'c4' && source.endsWith('/config.ts') && content.includes('`${prefix}FontFamily`')
        && content.includes('C4_ELEMENT_KINDS.map')) {
        for (const role of ['person', 'external_person', 'system', 'external_system', 'system_db', 'external_system_db',
          'system_queue', 'external_system_queue', 'container', 'external_container', 'container_db', 'external_container_db',
          'container_queue', 'external_container_queue', 'component', 'external_component', 'component_db', 'external_component_db',
          'component_queue', 'external_component_queue', 'boundary', 'message'])
          add('config', role + 'FontFamily', `Optional source configuration ${role}FontFamily; inherits theme typography`, upstream);
        if (content.includes('const root = (config as { wrap?: unknown }).wrap'))
          add('config', 'root.wrap', 'Root wrap boolean overrides c4.wrap; true also wraps boundary and relationship text', upstream);
      }
      if (id === 'sequence' && source.endsWith('/layout/env.ts')) {
        for (const [key, value] of Object.entries({ wrap: false, mirrorActors: true, showSequenceNumbers: false, rightAngles: false }))
          if (content.includes(`seq.${key}`))
            add('config', key, `Source configuration ${key}; pinned default: ${value}`, upstream);
        if (content.includes('`${prefix}FontSize`') && content.includes('`${prefix}FontWeight`')) {
          for (const role of ['actor', 'message', 'note'])
            for (const suffix of ['FontFamily', 'FontSize', 'FontWeight'])
              add('config', role + suffix, `Source configuration ${role}${suffix}; inherited role typography`, upstream);
        }
        if (content.includes('ctx.config.fontSize'))
          add('config', 'fontSize', 'Root fontSize configuration inherited by actor, message and note text; title keeps theme size', upstream);
      }
      if (id === 'sequence' && source.endsWith('/layout/rows.ts')) {
        for (const key of ['messageAlign', 'noteAlign'])
          if (content.includes(`seq.${key}`))
            add('config', key, `Source configuration ${key}; pinned fallback: center`, upstream);
      }
      if (id === 'sequence' && source.endsWith('/render/render.ts') && content.includes('useMaxWidth !== false'))
        add('config', 'useMaxWidth', 'Source configuration useMaxWidth; pinned default: true', upstream);
      if (['gantt', 'gitgraph', 'timeline'].includes(id) && source.includes('/render/') && content.includes('useMaxWidth !== false'))
        add('config', 'useMaxWidth', 'Source configuration useMaxWidth; pinned default: true', upstream);
      if (source.endsWith('/theme/generated/variables.ts')) {
        const table = content.match(/table\('([^']*)'\)/)?.[1]?.split(' ') ?? [];
        for (let offset = 0; offset + 3 < table.length; offset += 4)
          add('theme', table[offset], `Theme ${table[offset]}; alias ${table[offset + 1]}; kind ${table[offset + 2]}; nested ${table[offset + 3]}`, upstream);
      }
    }
    const upstream = sources.find(source => source.source.endsWith('/plugin.ts')) ?? sources[0];
    if (!upstream) throw new Error(`No upstream sources for ${id}`);
    for (const [key, description] of Object.entries({ aliases: 'Audit every header, keyword and shape alias against the grammar and runtime.',
      recovery: 'Malformed input diagnostics, recovery trees and source spans.', semantics: 'Reference resolution, duplicates, ordering and semantic diagnostics.',
      configuration: 'Inventory optional configuration without defaults and verify precedence and invalid values.',
      geometry: 'Layout, topology, shape outlines, text bounds and routing at representative and boundary sizes.',
      outputs: 'Verify retained pixel geometry through SVG and CPU raster output.',
      interaction: 'Links, callbacks and source-mapped hit regions where applicable.',
      limits: 'Resource limits, readability and diagnostic behavior without silent omissions.' }))
      add('audit', key, description, upstream);
    const gaps = {
      flowchart: { curves: 'Curves beyond linear, basis and step; remaining shapes and full CSS dash arrays.' },
      'flowchart-lanes': { routing: 'Nested and empty lanes, lane ordering and cross-lane routing remain approximate.' },
      sequence: { numbering: 'Number badges, decimal increments and hidden-message counter semantics remain incomplete.',
        wrapping: 'Sequence-specific wrapping width and padding remain incomplete.' },
      c4: { assets: 'Sprites, tags, links and some macros or arguments remain incomplete.' },
      kanban: { styling: 'Icons and classes are read but not drawn.' },
      mindmap: { styling: 'Icon packs and class rendering remain incomplete.' },
      packet: { configuration: 'Packet-specific source geometry and font configuration remain unsupported.' },
      venn: { layout: 'Solver, region labels, source sizing and narrow-host adaptation remain approximate or unsupported.' },
    };
    for (const [key, description] of Object.entries(gaps[id] ?? {})) {
      add('known-gap', key, description, upstream);
      Object.assign(features.at(-1), { pixels: 'partial', svg: 'partial', raster: 'partial',
        notes: 'Current roadmap/audit explicitly identifies this gap; split into individual supported and missing behaviors during reconciliation.',
        evidence: { pixels: ['docs/internal/history/todo-2026-12.md', 'docs/internal/ast-audit.md'] } });
    }
    inventory.push({ id, type, implementation, upstreamSources: sources, inventoryStatus: 'partial',
      ...(features.some(feature => feature.module === id && feature.category === 'syntax') ? {} : { syntaxDocs: false }),
      note: 'Generated keyword docs, defaulted configuration and theme vocabulary are inventoried. Grammar alternatives, optional configuration and runtime behavior require manual reconciliation.' });
  }
  return { schemaVersion: 1, scope: 'pixels', reference: { ...reference, primary: version,
    ...(version === reference.primary ? { integrity: await inventoryIntegrity() } : {}) },
  completionPolicy: { semanticParity: 'required', featureCoverage: 'required', readability: 'required',
    appearance: 'close to the reference where useful; clear and readable results take priority', exactPixelMatch: false },
  policy: 'Unverified is not implemented. Match features, semantics and configuration behavior. Visual similarity is a review aid, never a completion threshold. Entry points and representative fixtures are not completion evidence. Cell parity is excluded. Programmatic charts need a separate inventory.',
  exceptions: [
    { id: 'info-version', reason: 'Info reports the rendering package version; Diagramma and Mermaid differ intentionally.', source: 'docs/internal/ast-audit.md' },
    { id: 'block-arrow', reason: 'Pinned v13 comparison fixture has a zero-length edge; do not reproduce the reference defect.', source: 'tools/mermaid-comparison/README.md' },
    { id: 'cynefin-text', reason: 'Pinned reference draws transitions through text; readability takes priority.', source: 'tools/mermaid-comparison/README.md' },
  ], modules: inventory, features };
}

const preserved = ['parser', 'model', 'pixels', 'svg', 'raster', 'probes', 'evidence', 'notes', 'notApplicable', 'reason'];
const reviewedDescriptions = new Set(['known-gap']);

/**
 * Carries reviewed statuses, probes and evidence from the previous inventory onto rows discovered at the new reference.
 * Rows that are no longer discovered are dropped unless they were added by hand (categories the builder never emits).
 */
export function mergeInventory(previous, current) {
  const before = new Map(previous.features.map(feature => [feature.id, feature]));
  const discovered = new Set(current.features.map(feature => feature.category));
  const added = [], removed = [], changed = [];
  const features = current.features.map(feature => {
    const old = before.get(feature.id);
    if (!old) { added.push(feature.id); return feature; }
    const merged = { ...feature };
    if (reviewedDescriptions.has(feature.category)) merged.description = old.description;
    else if (old.description !== feature.description) changed.push({ id: feature.id, before: old.description, after: feature.description });
    for (const key of preserved) if (key in old) merged[key] = old[key];
    for (const [key, value] of Object.entries(old)) if (!(key in merged)) merged[key] = value;
    return merged;
  });
  const ids = new Set(features.map(feature => feature.id));
  for (const old of previous.features) {
    if (ids.has(old.id)) continue;
    if (!discovered.has(old.category) && current.modules.some(module => module.id === old.module)) { features.push(old); continue; }
    removed.push({ id: old.id, states: Object.fromEntries(stages.map(stage => [stage, old[stage]])) });
  }
  const modules = current.modules.map(module => {
    const old = previous.modules.find(entry => entry.id === module.id);
    return old ? { ...old, ...module, inventoryStatus: old.inventoryStatus, note: old.note } : module;
  });
  const { reference: _, modules: __, features: ___, ...kept } = previous;
  return { matrix: { ...kept, reference: current.reference, policy: current.policy, modules, features },
    report: { from: previous.reference, to: current.reference, added, removed, changed,
      addedModules: current.modules.filter(module => !previous.modules.some(old => old.id === module.id)).map(module => module.id),
      removedModules: previous.modules.filter(old => !current.modules.some(module => module.id === old.id)).map(module => module.id) } };
}

const option = name => { const index = process.argv.indexOf(name); return index < 0 ? undefined : process.argv[index + 1]; };

async function main() {
  if (process.argv.includes('--rebuild')) {
    const checkout = option('--source-root');
    const previous = JSON.parse(await readFile(matrixPath, 'utf8'));
    const { matrix, report } = mergeInventory(previous, await buildInventory(checkout && path.resolve(checkout)));
    validateCoverage(matrix);
    await writeFile(matrixPath, JSON.stringify(matrix, null, 2) + '\n');
    const drift = option('--drift');
    if (drift) await writeFile(path.resolve(drift), JSON.stringify(report, null, 2) + '\n');
    console.log(`Rebuilt ${report.from.primary} -> ${report.to.primary}: ${report.added.length} added, ${report.removed.length} removed, ${report.changed.length} changed rows; modules +${report.addedModules.join(',') || 0} -${report.removedModules.join(',') || 0}`);
  }
  const matrix = JSON.parse(await readFile(matrixPath, 'utf8'));
  const count = validateCoverage(matrix);
  if (matrix.reference.integrity !== await inventoryIntegrity())
    throw new Error('Installed mermaid13 differs from the inventory reference; rebuild the coverage inventory');
  for (const module of matrix.modules)
    for (const file of module.implementation) await access(path.join(root, file));
  const targets = await validateEvidence(matrix);
  console.log(`Coverage inventory: ${matrix.modules.length} modules, ${count} feature rows; scope ${matrix.scope}; reference ${matrix.reference.tag} (${matrix.reference.commit.slice(0, 12)})`);
  for (const stage of stages)
    console.log(`${stage}: ${[...statuses].map(status => `${status}=${matrix.features.filter(feature => feature[stage] === status).length}`).join(', ')}`);
  const older = olderReconciliations(matrix);
  if (older.length)
    console.log(`${older.length} reconciled corpora were recorded against ${[...new Set(older.map(record => record.reference))].join(', ')}; move them to ${matrix.reference.primary}.`);
  console.log(`Inventory validation passed; ${targets} evidence targets resolved. This does not run the linked tests or certify conformance. Review each module's remaining audit rows.`);
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url))
  await main();
