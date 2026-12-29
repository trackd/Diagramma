// Sources for the meaning comparison beside upstream's conformance corpus. Every source is read from committed files,
// so no Mermaid checkout is needed to compare; only re-recording the docs examples reads one.
//   docs      examples Mermaid's own documentation renders (mermaid13-docs-corpus.json)
//   fixtures  this repository's own test fixtures and stock examples, read where they are
import { readFile, readdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const conformance = path.join(root, 'tests/Diagramma.Tests/Fixtures/Conformance');
export const docsCorpusPath = path.join(conformance, 'mermaid13-docs-corpus.json');

/** The text two cases must share to count as the same source: line ends, trailing blanks and outer blank lines do not matter. */
export const normalize = source => source.replace(/\r\n?/g, '\n').replace(/[ \t]+$/gm, '').replace(/^\n+|\n+$/g, '');

// Containers the docs site renders as Markdown again, so a fence inside them is drawn too (docs/.vitepress/mermaid-markdown-all.ts).
const containers = new Set(['note', 'warning', 'info', 'tip', 'danger']);

/**
 * Contents of the fences the docs site draws: any whose info string starts with `mermaid` (`mermaid-example`, `mermaid`,
 * `mermaid-nocode`, `mermaid-collapsed`). A fence quoted inside another code block or an HTML comment is not drawn.
 */
export function renderedFences(markdown) {
  const found = [], lines = markdown.replace(/\r\n?/g, '\n').split('\n');
  for (let index = 0; index < lines.length; index++) {
    if (/^ {0,3}<!--/.test(lines[index])) {
      while (index < lines.length && !lines[index].includes('-->')) index++;
      continue;
    }
    const open = /^([ \t]*)(`{3,}|~{3,})([^\n]*)$/.exec(lines[index]);
    if (!open || open[2][0] === '`' && open[3].includes('`')) continue;
    const [, indent, fence, info] = open, close = new RegExp(`^[ \\t]*\\${fence[0]}{${fence.length},}[ \\t]*$`), body = [];
    for (index++; index < lines.length && !close.test(lines[index]); index++)
      body.push(lines[index].startsWith(indent) ? lines[index].slice(indent.length) : lines[index].trimStart());
    const language = info.trim(), content = body.map(line => line + '\n').join('');
    if (language.startsWith('mermaid')) found.push(content);
    else if (containers.has(language)) found.push(...renderedFences(content));
  }
  return found;
}

/** Splits cases into those whose source is new and those that repeat an earlier one (`of` names the first). */
export function dedupe(cases, existing) {
  const seen = new Map(existing.map(entry => [normalize(entry.source), entry.id])), added = [], duplicates = [];
  for (const entry of cases) {
    const key = normalize(entry.source), of = seen.get(key);
    if (of !== undefined) duplicates.push({ id: entry.id, of });
    else { seen.set(key, entry.id); added.push(entry); }
  }
  return { added, duplicates };
}

/** Every example in a Mermaid checkout's `packages/docs`, as `docs/<page>#<n>` with n counting the page's examples from 1. */
export async function readDocs(checkout) {
  const directory = path.join(checkout, 'packages/docs');
  const pages = (await readdir(directory, { recursive: true })).map(name => name.replaceAll('\\', '/'))
    .filter(name => name.endsWith('.md') && !name.split('/').some(part => part === 'node_modules' || part.startsWith('.'))).sort();
  const cases = [];
  for (const page of pages)
    renderedFences(await readFile(path.join(directory, page), 'utf8')).forEach((source, index) => cases.push({ id: `docs/${page}#${index + 1}`, source }));
  return cases;
}

const readCases = async file => JSON.parse(await readFile(file, 'utf8')).cases;

const fixtures = path.join(root, 'tests/Diagramma.Tests/Fixtures');
const files = async (directory, pattern) => (await readdir(directory, { recursive: true })).map(name => name.replaceAll('\\', '/'))
  .filter(name => pattern.test(name)).sort();

/** Sources in one JSON fixture: the `source` of each entry of its lists (`cases` and others), and a source it shares as `body`. */
export function fixtureSources(name, fixture) {
  const found = typeof fixture.body === 'string' ? [{ id: `${name}#body`, source: fixture.body }] : [];
  for (const [list, entries] of Object.entries(fixture)) {
    if (!Array.isArray(entries)) continue;
    for (const entry of entries)
      if (typeof entry?.source === 'string') found.push({ id: `${name}#${list === 'cases' ? '' : list + '/'}${entry.id}`, source: entry.source });
  }
  return found;
}

/**
 * Every Mermaid source in the test fixtures and the stock examples: `.mmd` files, the fences of `mermaid.md` and the
 * JSON fixtures. `Conformance` holds the corpora themselves.
 */
export async function readFixtures() {
  const cases = [];
  for (const [prefix, directory] of [['fixtures', fixtures], ['samples', path.join(root, 'samples')], ['width-fixtures', path.join(root, 'tools/mermaid-comparison/width-fixtures')]])
    for (const name of await files(directory, /\.mmd$/)) cases.push({ id: `${prefix}/${name}`, source: await readFile(path.join(directory, name), 'utf8') });
  renderedFences(await readFile(path.join(fixtures, 'mermaid.md'), 'utf8')).forEach((source, index) => cases.push({ id: `fixtures/mermaid.md#${index + 1}`, source }));
  for (const name of await files(fixtures, /^(?!Conformance\/).*\.json$/))
    cases.push(...fixtureSources(`fixtures/${name}`, JSON.parse(await readFile(path.join(fixtures, name), 'utf8'))));
  return cases;
}

/** The sources by name, each with its `cases` and the `duplicates` it left out: those an earlier source or the conformance corpus holds. */
export async function sources() {
  const docs = await readCases(docsCorpusPath), existing = await readCases(path.join(conformance, 'mermaid13-corpus.json'));
  const { added, duplicates } = dedupe(await readFixtures(), existing.concat(docs));
  return { docs: { cases: docs, duplicates: [] }, fixtures: { cases: added, duplicates } };
}

// Corpus module names (upstream package names) for the diagram types Mermaid detects under another name.
const modules = { classDiagram: 'class', 'flowchart-v2': 'flowchart', 'flowchart-elk': 'flowchart', swimlane: 'flowchart', c4beta: 'c4',
  quadrantChart: 'quadrant', stateDiagram: 'state', yaml: 'json', railroadEbnf: 'railroad', railroadAbnf: 'railroad', railroadPeg: 'railroad' };

/** The corpus module of a source by Mermaid's detection, or `unknown` when it names no diagram type. */
export function moduleOf(mermaid, source) {
  try {
    const type = mermaid.detectType(source);
    return modules[type] ?? type.toLowerCase();
  } catch { return 'unknown'; }
}
