// Writes src/Diagramma/Mermaid/Parsing/ConfigKeySchema.Generated.cs: Mermaid 13's config key tree, the keys only
// the integrator sets, and the notes of the removed keys, from a Mermaid 13 checkout.
//
//   node config-key-schema.mjs --source-root DIR
//
// DIR is the root of a mermaid-js/mermaid checkout at the reference tag. The tree is core's KEY_TREE
// (packages/core/src/config/generated/keys.ts) with the config fragments of the layout-grid and layout-tidy-tree
// plugins merged over it, as Mermaid's withFragments does: Diagramma builds both engines in, as if registered.
// Node 22 reads the TypeScript sources directly (type stripping).
import { writeFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';
import path from 'node:path';

const at = process.argv.indexOf('--source-root');
if (at < 0 || !process.argv[at + 1]) throw new Error('--source-root DIR is required');
const root = path.resolve(process.argv[at + 1], 'packages');
const load = file => import(pathToFileURL(path.join(root, file)).href);

const { KEY_TREE, KEY_NOTES } = await load('core/src/config/generated/keys.ts');
const { INTEGRATOR_ONLY_KEYS } = await load('core/src/config/secure.ts');
const { CORE_DEFAULTS } = await load('core/src/config/generated/defaults.ts');
const fragments = [
  ['layout-grid', (await load('layout-grid/src/generated/config-fragment.ts')).configFragment],
  ['layout-tidy-tree', (await load('layout-tidy-tree/src/generated/config-fragment.ts')).configFragment],
];

// core/src/config/fragment.ts withFragments.
const merged = (a, b) => {
  if (typeof a !== 'object' || typeof b !== 'object') return b;
  const out = { ...a };
  for (const [k, v] of Object.entries(b)) out[k] = merged(out[k], v);
  return out;
};
const tree = { ...KEY_TREE };
for (const [, f] of fragments) for (const [k, v] of Object.entries(f.keys)) tree[k] = merged(tree[k], v);

// core/src/config/resolve.ts resolveSite: INTEGRATOR_ONLY_KEYS and the default `secure` list.
const secure = [...new Set([...INTEGRATOR_ONLY_KEYS, ...(CORE_DEFAULTS.secure ?? [])])];

// What a value may be, from the JSON schema of the language service; `null` for a key that Mermaid 13 does not read.
const { configSchema } = await load('language-service/src/generated/config-schema.gen.ts');
const pointed = ref => ref.slice(2).split('/').reduce((node, part) => node?.[part], configSchema);
const resolved = node => node?.$ref ? { ...resolved(pointed(node.$ref)), ...node, $ref: undefined } : node;
const property = (node, key) => {
  if (!node) return undefined;
  if (node.properties && Object.hasOwn(node.properties, key)) return node.properties[key];
  for (const part of [...(node.$ref ? [pointed(node.$ref)] : []), ...(node.allOf ?? [])]) {
    const found = property(part, key);
    if (found) return found;
  }
};
const values = [];
const defaults = {};
for (const from of [CORE_DEFAULTS, ...await Promise.all(['grid', 'tidy-tree'].map(async name => (await load(`layout-${name}/src/generated/config-fragment.ts`)).configFragment.defaults ?? {}))])
  for (const [key, value] of Object.entries(from)) defaults[key] = value && typeof value === 'object' && !Array.isArray(value) ? { ...defaults[key], ...value } : value;
const valueOf = at => {
  const node = resolved(at.split('.').reduce((node, key) => property(node, key), configSchema));
  const own = at.split('.').reduce((value, key) => value?.[key], defaults) ?? node?.default;
  const usual = own === undefined || own === null || typeof own === 'object' ? 'null' : JSON.stringify(String(own));
  const types = node ? [node.type ?? []].flat() : [];
  const read = !['ignored', 'removed'].includes(node?.['x-mermaid']?.status);
  const choices = (node?.enum ?? []).filter(value => typeof value === 'string' && value !== '' && value !== 'null');
  const type = !read ? 'None' : types.includes('boolean') ? 'Boolean' : choices.length > 0 ? 'Choice' : types.includes('number') || types.includes('integer') ? types.includes('string') ? 'Any' : 'Number'
    : types.includes('array') || types.includes('object') ? 'List' : types.includes('string') ? 'Text' : typeof own === 'number' ? 'Number' : typeof own === 'boolean' ? 'Boolean' : 'Any';
  const bounds = [['Min', node?.minimum], ['Max', node?.maximum]].filter(([, bound]) => bound !== undefined).map(([name, bound]) => `, ${name}: ${bound}`).join('');
  const row = read ? `new(MermaidSettingType.${type}, [${choices.map(value => JSON.stringify(value)).join(', ')}]${bounds})` : 'new(MermaidSettingType.Any, [], IsRead: false)';
  let index = values.indexOf(row);
  if (index < 0) index = values.push(row) - 1;
  return `${index}, ${usual}`;
};

const branches = [];
const names = [];
const notes = [];
const branchOf = (node, name) => {
  const json = JSON.stringify(node);
  const known = branches.findIndex(b => b.json === json);
  if (known >= 0 && json.includes('"removed"')) throw new Error(`${name} shares a branch with a removed key`);
  if (known >= 0) return known;
  const index = branches.length;
  const entry = { json, rows: [] };
  branches.push(entry);
  names.push(name);
  entry.rows = Object.entries(node).map(([key, child]) => [key, child]);
  return index;
};
const quote = s => JSON.stringify(s);
const render = (prefix, index) => {
  const rows = [];
  for (const [key, child] of branches[index].rows) {
    const at = prefix === '' ? key : `${prefix}.${key}`;
    if (child === 0) rows.push(`new(${quote(key)}, L, ${valueOf(at)})`);
    else if (child === 'open') rows.push(`new(${quote(key)}, O)`);
    else if (child === 'removed') {
      const note = KEY_NOTES[at] ?? {};
      notes.push([at, note]);
      rows.push(`new(${quote(key)}, R, ${notes.length - 1})`);
    }
    else if (child === 'moved') throw new Error(`moved key ${at}: not ported`);
    else rows.push(`new(${quote(key)}, B, ${branchOf(child, at)})`);
  }
  return rows;
};
branchOf(tree, 'root');
const bodies = [];
for (let i = 0; i < branches.length; i++) bodies.push(render(i === 0 ? '' : names[i], i));
if (branches.length > 255 || values.length > 255) throw new Error('too many branches for a byte index');

const lines = [];
lines.push('// <auto-generated>');
lines.push('// Written by tools/mermaid-comparison/config-key-schema.mjs from Mermaid 13.0.0: KEY_TREE and KEY_NOTES of');
lines.push('// packages/core/src/config/generated/keys.ts, INTEGRATOR_ONLY_KEYS of packages/core/src/config/secure.ts and the');
lines.push('// default `secure` list, with the layout-grid and layout-tidy-tree config fragments merged in, and what each value may be of');
lines.push('// packages/language-service/src/generated/config-schema.gen.ts. Do not edit.');
lines.push('// </auto-generated>');
lines.push('namespace Diagramma.Mermaid.Parsing;');
lines.push('');
lines.push('internal static partial class ConfigKeySchema {');
lines.push('    // Of their own, without the look-up tables: ahead-of-time compilation then writes them as data, and not as code that fills them.');
lines.push('    private static class Tables {');
const inner = lines.length;
lines.push('    private const ConfigKeyKind L = ConfigKeyKind.Leaf, O = ConfigKeyKind.Open, R = ConfigKeyKind.Removed, B = ConfigKeyKind.Branch;');
lines.push('');
lines.push('    /// <summary>The top-level keys diagram text can never set (CONFIG_SECURE_KEY).</summary>');
lines.push(`    internal static readonly string[] SecureKeys = [${secure.map(quote).join(', ')}];`);
lines.push('');
lines.push('    /// <summary>The key tree: branch 0 is the top level; a <see cref="ConfigKeyKind.Branch"/> entry names its branch.</summary>');
lines.push('    internal static readonly Entry[][] Branches = [');
for (let i = 0; i < bodies.length; i++) {
  lines.push(`        // ${i}: ${names[i]}`);
  lines.push('        [');
  for (const row of bodies[i]) lines.push(`            ${row},`);
  lines.push('        ],');
}
lines.push('    ];');
lines.push('');
lines.push('    /// <summary>What the value of a key may be, by the index that the entry of a <see cref="ConfigKeyKind.Leaf"/> holds.</summary>');
lines.push('    internal static readonly ValueRule[] Values = [');
for (const row of values) lines.push(`        ${row},`);
lines.push('    ];');
lines.push('');
lines.push('    /// <summary>The note of each removed key, by the index its entry holds: its path, since, reason and replacement.</summary>');
lines.push('    internal static readonly RemovedNote[] Notes = [');
for (const [at, note] of notes)
  lines.push(`        new(${quote(at)}, ${quote(note.since ?? 'v13')}, ${note.reason === undefined ? 'null' : quote(note.reason)}, ${note.replacement === undefined ? 'null' : quote(note.replacement)}),`);
lines.push('    ];');
for (let i = inner; i < lines.length; i++) if (lines[i]) lines[i] = `    ${lines[i]}`;
lines.push('    }');
lines.push('}');
lines.push('');

const output = new URL('../../src/Diagramma/Mermaid/Parsing/ConfigKeySchema.Generated.cs', import.meta.url);
await writeFile(output, lines.join('\n'));
console.log(`${branches.length} branches, ${bodies.reduce((n, b) => n + b.length, 0)} keys, ${secure.length} secure, ${notes.length} removed`);
