import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import mermaid from 'mermaid13';
import { parseEventModel } from './node_modules/mermaid13/dist/chunks/diagram-eventmodeling-language.mjs';
import { reference as inventoryReference } from './coverage.mjs';

const reference = JSON.parse(await readFile(new URL('./node_modules/mermaid13/package.json', import.meta.url), 'utf8'));
if (reference.version !== '13.0.0') throw new Error('Review reference-version changes explicitly');
// 13.0.0 no longer exports `eventModelStructure` from its bundle, so the lanes, boxes and relations
// come from the pinned upstream checkout (Node strips the TypeScript types on import).
const sourceArgument = process.argv.indexOf('--source-root');
if (sourceArgument < 0 || !process.argv[sourceArgument + 1])
  throw new Error('Pass --source-root <mermaid checkout at the pinned tag> (see README).');
const packageRoot = path.resolve(process.argv[sourceArgument + 1], 'packages', 'diagram-eventmodeling');
const head = (await readFile(path.resolve(process.argv[sourceArgument + 1], '.git', 'HEAD'), 'utf8').catch(() => '')).trim();
if (head && head !== inventoryReference.commit) throw new Error(`The source checkout is at ${head}, not ${inventoryReference.commit}.`);
const { eventModelStructure } = await import(pathToFileURL(path.join(packageRoot, 'src', 'structure.ts')).href);
const cases = [];
mermaid.initialize({ startOnLoad: false });
const add = (id, body, group = 'grammar') => cases.push({ id, group, source: `eventmodeling\n${body}` });
add('empty-model', '');
for (const [id, header] of [['identifier-suffix', 'eventmodelingX'], ['beta-suffix', 'eventmodeling-beta'], ['numeric-suffix', 'eventmodeling1']])
  cases.push({ id: `header-${id}`, group: 'recovery', source: `${header}\ntf 9 evt Recovered` });
cases.push({ id: 'header-bom', group: 'preprocessing', source: '\ufeffeventmodeling tf 9 evt Order' });
cases.push({ id: 'header-bom-frontmatter', group: 'preprocessing', source: '\ufeff---\nconfig:\n  eventmodeling:\n    padding: 20\n---\neventmodeling tf 9 evt Order' });
// Domain-pattern examples derived from the Event Modeling cheat sheet, using
// fictional order data and the pinned Mermaid spelling of each role.
add('pattern-command', 'tf 1 ui Checkout tf 2 cmd PlaceOrder ->> 1 tf 3 evt OrderPlaced ->> 2', 'domain-patterns');
add('pattern-view', 'tf 1 evt OrderPlaced tf 2 evt OrderCancelled tf 3 rmo Orders ->> 1 ->> 2', 'domain-patterns');
add('pattern-automation', 'tf 1 evt OrderPlaced tf 2 rmo PendingOrders ->> 1 tf 3 pcr Dispatch ->> 2 tf 4 cmd ShipOrder ->> 3 tf 5 evt OrderShipped ->> 4', 'domain-patterns');
add('pattern-translation', 'tf 1 evt External.Ordered tf 2 rmo External.Inbox ->> 1 tf 3 pcr Bridge.Translate ->> 2 tf 4 cmd Internal.AcceptOrder ->> 3 tf 5 evt Internal.Accepted ->> 4', 'domain-patterns');
for (const frame of ['tf', 'timeframe', 'rf', 'resetframe'])
  for (const kind of ['ui', 'pcr', 'processor', 'cmd', 'command', 'rmo', 'readmodel', 'evt', 'event'])
    add(`alias-${frame}-${kind}`, `${frame} 01 ${kind} Shop.Order`, 'aliases');
for (const id of ['0', '00', '001', '999']) add(`frame-id-${id}`, `tf ${id} evt Order`);
for (const [id, name] of [['one-part', 'Order'], ['two-parts', 'Shop.Order'], ['three-parts', 'Shop.Orders.Place'],
  ['whitespace', 'Shop /* namespace */ . Order'], ['underscore', '_internal'], ['keyword-prefix', 'evtA']])
  add(`name-${id}`, `tf 1 evt ${name}`);
for (const type of ['json', 'jsobj', 'figma', 'salt', 'uri', 'md', 'html', 'text']) {
  add(`inline-${type}`, `tf 1 evt Order \`${type}\` "payload"`, 'data');
  add(`block-${type}`, `data Payload \`${type}\` {\n  first\n    second\n}\ntf 1 evt Order [[Payload]]`, 'data');
  add(`note-${type}`, `tf 1 evt Order\nnote 1 \`${type}\` {\n  note\n}`, 'data');
}
for (const [id, body] of [
  ['untyped-inline', 'tf 1 evt Order {body}'], ['quoted-inline', "tf 1 evt Order 'body'"],
  ['empty-inline', 'tf 1 evt Order ""'], ['entities-and-tabs', 'data Payload {\n\tvalue: #amp;\n\t\t#check;\n}\ntf 1 evt Order [[Payload]]'],
  ['reference-before-inline', 'data Payload {\n  referenced\n}\ntf 1 evt Order [[Payload]] "inline"'],
  ['duplicate-data-first-wins', 'data Payload {\n  first\n}\ndata Payload {\n  second\n}\ntf 1 evt Order [[Payload]]'],
  ['unknown-data-inline-fallback', 'tf 1 evt Order [[Missing]] "fallback"'],
  ['entity-and-scenario', 'entity Order tf 1 evt Order gwt 1 given evt Order when cmd Change then evt Order'],
  ['scenario-without-when', 'entity Order tf 1 evt Order gwt 1 given evt Order cmd Order then evt Order evt Order'],
  ['unknown-frame-note', 'tf 1 evt Order note 9 {\n  note\n}'],
  ['unknown-frame-scenario', 'entity Order tf 1 evt Order gwt 9 given evt Order then evt Order'],
]) add(id, body, 'model');
for (const [id, body] of [
  ['inferred-chain', 'tf 1 ui Start tf 2 cmd Place tf 3 evt Placed tf 4 rmo Orders'],
  ['nearest-other-lane', 'tf 1 ui Start tf 2 cmd Place tf 3 cmd More tf 4 cmd Last'],
  ['reset-stops-inference', 'tf 1 ui Start rf 2 cmd Place tf 3 evt Done'],
  ['reset-explicit-source', 'tf 1 ui Start resetframe 2 cmd Place ->> 1'],
  ['self-source', 'tf 1 evt Order ->> 1'],
  ['same-lane-adjacent', 'tf 1 cmd Place tf 2 cmd More ->> 1'],
  ['same-lane-skipped', 'tf 1 cmd Place tf 2 cmd More tf 3 cmd Last ->> 1'],
  ['multiple-reordered-sources', 'tf 1 ui A tf 2 evt B tf 3 cmd C ->> 2 ->> 1 ->> 2'],
  ['forward-source', 'tf 1 ui A ->> 2 tf 2 cmd B'],
  ['missing-source', 'tf 1 cmd B ->> 99'],
  ['invalid-source-kind', 'tf 1 processor Start tf 2 event End ->> 1'],
  ['namespaced-lanes', 'tf 1 ui Shop.Start tf 2 cmd Shop.Place tf 3 cmd Other.Place tf 4 evt Shop.Done tf 5 cmd Shop.Next'],
  ['duplicate-frame', 'tf 1 evt First tf 1 cmd Second tf 2 rmo Third ->> 1'],
]) add(id, body, 'semantics');
for (const source of ['ui', 'pcr', 'cmd', 'rmo', 'evt'])
  for (const target of ['ui', 'pcr', 'cmd', 'rmo', 'evt'])
    add(`source-kind-${source}-${target}`, `tf 1 ${source} Start tf 2 ${target} End ->> 1`, 'semantics');
for (const [id, body] of [
  ['title', 'tf 1 evt Order title The #amp; Order'],
  ['accessibility', 'tf 1 evt Order accDescr { A  readable\n description } accTitle: The #amp; Order'],
  ['comments', '/* comment */ tf 1 evt Order // tail\n%% comment\ntf 2 rmo View ->> 1'],
  ['body-yaml', '---\nignored: value\n---\ntf 1 evt Order'],
  ['split-directives', 'tf 0%%{wrap}%%1 ev%%{wrap}%%t Or%%{wrap}%%der'],
]) add(id, body, 'preprocessing');
for (const [id, body] of [
  ['missing-frame-id', 'tf'], ['missing-kind', 'tf 1'], ['missing-name', 'tf 1 evt'],
  ['unknown-kind', 'tf 1 unknown Name'], ['four-digit-id', 'tf 1234 evt Name'],
  ['missing-source-id', 'tf 1 evt Name ->>'], ['unclosed-reference', 'tf 1 evt Name [[Payload'],
  ['unknown-data-type', 'tf 1 evt Name `xml` "data"'], ['missing-data', 'data Payload'],
  ['unclosed-inline', 'tf 1 evt Name "unfinished'], ['unclosed-block', 'data Payload {\n  unfinished'],
  ['incomplete-scenario', 'gwt 1 given evt Order'], ['invalid-scenario-step', 'gwt 1 given unknown Name then evt Order'],
  ['unexpected-character', '$'], ['stray-data', '"unexpected tf 7 evt Hidden"'],
]) add(`recover-${id}`, `${body}\ntf 9 evt Recovered`, 'recovery');

const cleanData = value => value && ({ text: value.text, ...(value.type && { type: value.type }) });
const step = value => ({ kind: value.kind, keyword: value.keyword, name: value.name });
for (const entry of cases) {
  const parsed = parseEventModel(entry.source);
  const model = parsed.model;
  entry.expected = {
    errors: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'error').length,
    warnings: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'warning').map(diagnostic => diagnostic.code).sort(),
    model: {
      frames: model.frames.map(frame => ({ id: frame.id, reset: frame.reset, kind: frame.kind, keyword: frame.keyword,
        name: frame.name, sources: frame.sources, ...(frame.dataRef !== undefined && { dataRef: frame.dataRef }),
        ...(frame.data && { data: cleanData(frame.data) }) })),
      entities: model.entities.map(entity => ({ name: entity.name })),
      dataBlocks: model.dataBlocks.map(block => ({ name: block.name, data: cleanData(block.data) })),
      notes: model.notes.map(note => ({ frame: note.frame, data: cleanData(note.data) })),
      gwts: model.gwts.map(gwt => ({ frame: gwt.frame, given: gwt.given.map(step), when: gwt.when.map(step), then: gwt.then.map(step) })),
      accTitle: model.accTitle, accDescr: model.accDescr, ...(model.title !== undefined && { title: model.title }),
    },
    frameSpans: parsed.ast.children.filter(node => node.type === 'Frame').map(node => ({
      frame: node.range, id: node.frame.range, kind: node.kind.range, name: node.name.range,
      sources: node.children.map(source => ({ node: source.range, id: source.frame.range })),
      ...(node.dataRef && { dataRef: node.dataRef.range }),
    })),
    structure: eventModelStructure(model),
  };
}
const referenceSources = new Map();
for (const entry of await readdir(path.join(packageRoot, 'src'), { recursive: true, withFileTypes: true })) {
  const file = path.join(entry.parentPath, entry.name);
  if (entry.isFile() && file.endsWith('.ts') && !/(?:\.spec|\.test|\.fixtures)\.ts$|[\\/](?:v12-specs|__tests__)[\\/]/.test(file))
    referenceSources.set(path.relative(path.dirname(path.dirname(packageRoot)), file).split(path.sep).join('/'),
      createHash('sha256').update(await readFile(file)).digest('hex'));
}
const corpus = JSON.stringify({ schemaVersion: 1, reference: reference.version,
  domainReferences: ['https://eventmodeling.org/posts/event-modeling-cheatsheet/', 'https://github.com/lgazo/event-modeling-tools'],
  referenceSources: Object.fromEntries([...referenceSources].sort(([a], [b]) => a.localeCompare(b))),
  recoveryExtensions: [
    { id: 'own-line-title', source: 'eventmodeling\ntitle Model\ntf 1 evt Order', names: ['Order'], title: 'Model' },
    { id: 'title-prefix-name', source: 'eventmodeling tf 1 evt titleBar', names: ['titleBar'] },
    { id: 'own-line-description-block', source: 'eventmodeling\naccDescr {\ntf 1 evt Hidden\n}\ntf 2 evt Visible', names: ['Visible'], description: 'tf 1 evt Hidden' },
  ].map(entry => ({ ...entry,
    referenceErrors: parseEventModel(entry.source).diagnostics.filter(diagnostic => diagnostic.severity === 'error').length,
    policy: 'Preserve existing shared metadata syntax and useful title-prefixed identifiers. A closed metadata block owns its contents, including text that resembles frame declarations.',
  })),
  detectorCases: [
    ['plain', 'eventmodeling'], ['identifier-suffix', 'eventmodelingX'], ['beta-suffix', 'eventmodeling-beta'],
    ['uppercase', 'EVENTMODELING'], ['not-at-start', 'unrelated eventmodeling'],
    ['leading-blanks', ' \t\r\neventmodeling'], ['nonbreaking-space', '\u00a0eventmodeling'], ['bom', '\ufeffeventmodeling'],
    ['bom-frontmatter', '\ufeff---\nconfig:\n  eventmodeling:\n    padding: 20\n---\neventmodeling'],
    ['next-line-control', '\u0085eventmodeling'], ['blank-control-line', '\u0085\neventmodeling'],
    ['file-separator', '\u001ceventmodeling'], ['zero-width-space', '\u200beventmodeling'],
    ['comment', '%% ignored\neventmodeling'], ['directive', '%%{init: {}}%%\neventmodeling'],
    ['split-header', 'event%%{wrap}%%modeling tf 1 evt Order'],
    ['metadata-prefix', 'accTitle: Model\neventmodeling'],
  ].map(([id, source]) => {
    let detected = false;
    try { detected = mermaid.detectType(source) === 'eventmodeling'; } catch { /* No matching diagram type. */ }
    return { id, source, detected, ...(id === 'metadata-prefix' && { extension: {
      detected: true, reason: 'Preserve the shared pre-header accessibility extension; pinned Mermaid detects accessibility statements only after the Eventmodeling header.',
    } }) };
  }),
  intentionalDifferences: [{ id: 'own-line-accessibility',
    source: 'eventmodeling\ntf 1 evt Order accTitle: The #amp; Order\n accDescr { A  readable\n description }',
    referenceErrors: parseEventModel('eventmodeling\ntf 1 evt Order accTitle: The #amp; Order\n accDescr { A  readable\n description }').diagnostics.filter(diagnostic => diagnostic.severity === 'error').length,
    policy: 'Retain the existing shared own-line accessibility extension. Diagramma accepts this source and preserves its description; the pinned reference rejects that placement.',
    evidence: 'EventModelingTests.Accessibility_IsIncludedAndEscapedInSvg',
  }], cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/EventModeling/reference.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, corpus);
else if (await readFile(output, 'utf8') !== corpus) throw new Error('Eventmodeling reference corpus drifted; review and regenerate explicitly');
console.log(`Eventmodeling reference corpus: ${cases.length} cases (${process.argv.includes('--write') ? 'written' : 'verified'}) at ${fileURLToPath(output)}`);
