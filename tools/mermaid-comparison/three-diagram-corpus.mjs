import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { parsePie } from './node_modules/mermaid13/dist/chunks/diagram-pie-language.mjs';
import { parseEr } from './node_modules/mermaid13/dist/chunks/diagram-er-language.mjs';
import { parseArchitecture } from './node_modules/mermaid13/dist/chunks/diagram-architecture-language.mjs';

const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error('Reference version drift.');
const pie = {
  basic: 'pie showData title Pets\n"Dogs": 3\n"Cats": 1',
  headerSlice: 'pie "Dogs": 3', headerDataSlice: 'pie showData "Dogs": 3',
  duplicate: 'pie\n"A": 1\n"A": 9\n"B": 3', zeroFirst: 'pie\n"A": 0\n"A": 9\n"B": 3',
  escapedQuote: 'pie\n"Say\\"hi": 1', escapedSlash: 'pie\n"a\\\\b": 1', escapedLine: 'pie\n"a\\nb": 1',
  singleQuote: "pie\n'It\\'s': 1", entities: 'pie\n"A #38; B": 1',
  distinctEntityLabels: 'pie\n"A #38; B": 1\n"A & B": 2',
  titles: 'pie title First\ntitle Last\n"A": 1', access: 'pie\naccTitle: Access\naccDescr {\nDescription\n}\n"A": 1',
  decimal: 'pie\n"A": 01.25', comments: 'pie\n%% comment\n"A": 1 %% inline',
  badExponent: 'pie\n"Bad": 1e2\n"Recovered": 2', badLeading: 'pie\n"Bad": 01\n"Recovered": 2',
  badDot: 'pie\n"Bad": .5\n"Recovered": 2', badPlus: 'pie\n"Bad": +1\n"Recovered": 2',
  negative: 'pie\n"Bad": -1\n"Recovered": 2', unclosed: 'pie\n"Bad: 1\n"Recovered": 2',
  badColon: 'pie\n"Bad" 1\n"Recovered": 2', semicolon: 'pie\n"Bad": 1; "Other": 2\n"Recovered": 2',
};
const er = {
  access: 'erDiagram\naccTitle: Access\naccDescr: Description\nA',
  basic: 'erDiagram\nCUSTOMER ||--o{ ORDER : places', alias: 'erDiagram\nA[First]\nA[Second]\nA ||--|| B : joins',
  fields: 'erDiagram\nA {\n int id PK, FK "identity"\n string? name UK\n}\nA ||--o{ B : owns',
  quoted: 'erDiagram\n"Customer name" ||--o{ "Order name" : "places order"',
  subgraph: 'erDiagram\nsubgraph sales [Sales]\n A\n B\n A ||--o{ B : owns\nend\nC',
  nested: 'erDiagram\nsubgraph outer [Outer]\n subgraph inner [Inner]\n A\n end\n B\nend\nA ||--|| B : joins',
  groupEdge: 'erDiagram\nsubgraph sales [Sales]\n A\nend\nsales ||--o{ B : owns',
  invalid: 'erDiagram\nA ||--bad B : wrong\nRecovered',
  unclosed: 'erDiagram\nsubgraph sales [Sales]\nA',
  inlineEmpty: 'erDiagram\nA {}', inlineField: 'erDiagram\nA { int id PK "identity" }',
  earlierMember: 'erDiagram\nA\nsubgraph g [Sales]\n A\nend',
  firstClosed: 'erDiagram\nsubgraph g [Sales]\n A\nend\nsubgraph h [Other]\n A\n B\nend',
  localDirection: 'erDiagram\nsubgraph g [Sales]\n direction LR\n A ||--|| B : joins\nend\nC',
  relationshipClasses: 'erDiagram\nclassDef warm fill:#123456\nA:::warm ||--o{ B:::warm : owns',
  lowerKeys: 'erDiagram\nA {\n int id pk, fk, uk\n}',
  badComment: 'erDiagram\nA {\n int id "unclosed\n}\nRecovered',
};
for (const direction of ['TB', 'BT', 'LR', 'RL']) er['direction' + direction] = `erDiagram\ndirection ${direction}\nA ||--o{ B : owns`;
for (const [id, from, to] of [['one','||','||'],['optional','|o','o|'],['many','}o','o{'],['required','}|','|{'],['words','one','one or more']])
  for (const [line, join] of [['solid','--'],['dashed','..']]) er[id+line] = `erDiagram\nA ${from}${join}${to} B : relates`;
for (const word of ['one or zero', 'one or more', 'one or many', 'zero or one', 'zero or more', 'zero or many', 'many(0)', 'many(1)', 'only one', 'many', 'one', '1+', '0+', '1'])
  er['word-' + word] = `erDiagram\nA ${word} to one B : relates`;
er.parentEnd = 'erDiagram\nA u--|| B : relates';
er.badParentWord = 'erDiagram\nA u to one B : relates\nRecovered';
const architecture = {
  access: 'architecture-beta\naccTitle: Access\naccDescr: Description\nservice a(server)[API]',
  basic: 'architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\na:R --> L:b',
  groups: 'architecture-beta\ngroup outer(cloud)[Cloud]\ngroup inner(server)[Zone] in outer\nservice a(server)[API] in inner\nservice b(database)[Data] in outer\na:R --> L:b',
  textIcon: 'architecture-beta\nservice a("API")[Service]\nservice recovered(cloud)[Recovered]',
  bareTextIcon: 'architecture-beta\nservice a "API"[Service]',
  junction: 'architecture-beta\nservice a(server)[API]\njunction j\nservice b(database)[Data]\na:R -- L:j\nj:R --> L:b',
  alignRow: 'architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\nalign row a b',
  alignColumn: 'architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\nalign column a b',
  groupEdge: 'architecture-beta\ngroup g(cloud)[Cloud]\nservice a(server)[API] in g\nservice b(database)[Data]\na{group}:R --> L:b',
  titleEdge: 'architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\na:R -[queries]- L:b',
  duplicate: 'architecture-beta\nservice a(server)[First]\nservice a(database)[Second]\nservice recovered(cloud)[Recovered]',
  unknownParent: 'architecture-beta\nservice a(server)[API] in absent\nservice recovered(cloud)[Recovered]',
  unknownEdge: 'architecture-beta\nservice a(server)[API]\na:R --> L:missing\nservice recovered(cloud)[Recovered]',
  badPort: 'architecture-beta\nservice a(server)[API]\na:X -- L:a\nservice recovered(cloud)[Recovered]',
  badAlignment: 'architecture-beta\nservice a(server)[API]\nalign row a a\nservice recovered(cloud)[Recovered]',
  forwardParent: 'architecture-beta\nservice a(server)[API] in g\ngroup g(cloud)[Cloud]',
  sameGroupBoundary: 'architecture-beta\ngroup g(cloud)[Cloud]\nservice a(server)[API] in g\nservice b(database)[Data] in g\na{group}:R -- L:b\nservice recovered(cloud)[Recovered]',
};
for (const left of ['', '<', '>']) for (const right of ['', '<', '>'])
  architecture['arrows' + (left || 'none') + (right || 'none')] = `architecture-beta\nservice a(server)[API]\nservice b(database)[Data]\na:R ${left}--${right} L:b`;
for (const [type, parse, sources] of [['pie', parsePie, pie], ['er', parseEr, er], ['architecture', parseArchitecture, architecture]]) {
  const cases = Object.entries(sources).map(([id, source]) => {
    const parsed = parse(source);
    return { id, source, error: parsed.diagnostics.some(item => item.severity === 'error'), model: parsed.model };
  });
  const directory = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/', import.meta.url);
  await mkdir(directory, { recursive: true });
  const file = new URL(type + '.json', directory);
  const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} corpus drift.`);
  console.log(`${type}: ${cases.length} pinned cases.`);
}
