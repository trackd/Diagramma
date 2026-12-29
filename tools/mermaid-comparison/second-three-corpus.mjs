import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { parseTimeline } from './node_modules/mermaid13/dist/chunks/diagram-timeline-language.mjs';
import { parseRequirement } from './node_modules/mermaid13/dist/chunks/diagram-requirement-language.mjs';
import { parseSequence } from './node_modules/mermaid13/dist/chunks/diagram-sequence-language.mjs';
import mermaid from 'mermaid13';

const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error('Reference version drift.');
const timeline = {
  basic: 'timeline\ntitle Delivery\n2025 : Design\n2026 : Build : Ship',
  down: 'timeline TD\n2025 : Design\n2026 : Ship', lowerDirection: 'timeline td\n2025 : Design',
  keywords: 'timeline\nTITLE Delivery\nSECTION Phase\n2025 : Design', tabs: 'timeline\ntitle\tDelivery\nsection\tPhase\n2025 : Design',
  sections: 'timeline\nsection Early\n2025 : Design\nsection Later\n2026 : Ship',
  continuation: 'timeline\n2025 : Design\n: Review\n: Ship',
  sectionContinuation: 'timeline\nsection Early\n2025 : Design\nsection Later\n: Review\n2026 : Ship',
  url: 'timeline\n2025 : https://example.com/v1:8080', literalColon: 'timeline\n2025 : A:B',
  doubleColon: 'timeline\n2025 : A:: B', hash: 'timeline\n2025 : A # detail',
  entities: 'timeline\n2025 : A #38; B',
  access: 'timeline\naccTitle: Access\naccDescr {\nDescription\n}\n2025 : Design',
  repeatedPeriods: 'timeline\n2025 : First\n2025 : Second', emptySection: 'timeline\nsection Empty\nsection Real\n2025 : First',
  missingSpace: 'timeline\n2025:Wrong\nRecovered : Fine',
  emptyEvent: 'timeline\n2025 :\nRecovered : Fine', trailing: 'timeline\n2025 : First :\nRecovered : Fine',
  noPeriod: 'timeline\n: Wrong\nRecovered : Fine',
};
const requirement = {
  basic: 'requirementDiagram\nrequirement Need {\n id: R1\n text: "Clear behavior"\n risk: low\n verifymethod: test\n}\nelement System {\n type: "Application"\n docref: "design.md"\n}\nSystem - satisfies -> Need',
  repeatedField: 'requirementDiagram\nrequirement Need {\n id: R1\n id: R2\n text: First\n text: Last\n}',
  repeatedDefinition: 'requirementDiagram\nrequirement Need {\n id: R1\n}\nrequirement Need {\n id: R2\n}',
  sharedName: 'requirementDiagram\nelement Shared {\n}\nrequirement Shared {\n}\nrequirement Other {\n}\nShared - traces -> Other',
  unknown: 'requirementDiagram\nrequirement Need {\n}\nNeed - satisfies -> Missing',
  forward: 'requirementDiagram\nSystem - satisfies -> Need\nrequirement Need {\n}\nelement System {\n}',
  quotedNames: 'requirementDiagram\nrequirement "Clear need" {\n text: "Readable result"\n}\nelement "Main system" {\n}\n"Main system" - satisfies -> "Clear need"',
  access: 'requirementDiagram\naccTitle: Access\naccDescr: Description\nrequirement Need {\n}',
  badField: 'requirementDiagram\nrequirement Need {\n wrong: value\n}\nrequirement Recovered {\n}',
  badRisk: 'requirementDiagram\nrequirement Need {\n risk: enormous\n}\nrequirement Recovered {\n}',
  badRelation: 'requirementDiagram\nrequirement Need {\n}\nNeed - wrong -> Need\nrequirement Recovered {\n}',
};
for (const kind of ['requirement', 'functionalRequirement', 'interfaceRequirement', 'performanceRequirement', 'physicalRequirement', 'designConstraint', 'element'])
  requirement[kind] = `requirementDiagram\n${kind} Need {\n}`;
for (const kind of ['contains', 'copies', 'derives', 'satisfies', 'verifies', 'refines', 'traces'])
  for (const reverse of [false, true]) requirement[kind + reverse] = `requirementDiagram\nrequirement A {\n}\nelement B {\n}\n${reverse ? `A <- ${kind} - B` : `B - ${kind} -> A`}`;
for (const direction of ['TB', 'BT', 'LR', 'RL']) requirement['direction' + direction] = `requirementDiagram\ndirection ${direction}\nrequirement A {\n}\nelement B {\n}\nB - traces -> A`;
for (const value of ['low', 'medium', 'high']) requirement['risk' + value] = `requirementDiagram\nrequirement Need {\n risk: ${value}\n}`;
for (const value of ['analysis', 'inspection', 'test', 'demonstration']) requirement['verify' + value] = `requirementDiagram\nrequirement Need {\n verifymethod: ${value}\n}`;
const sequence = {
  title: 'sequenceDiagram\ntitle Delivery\nA->>B: Hello',
  colonTitle: 'sequenceDiagram\ntitle: Delivery\nA->>B: Hello',
  basic: 'sequenceDiagram\nparticipant A as Alice\nparticipant B as Bob\nA->>B: Hello\nB-->>A: Reply',
  implicit: 'sequenceDiagram\nA->>B: Hello\nB->>C: Forward',
  self: 'sequenceDiagram\nA->>A: Work',
  activation: 'sequenceDiagram\nA->>+B: Work\nB-->>-A: Done',
  explicitActivation: 'sequenceDiagram\nparticipant A\nactivate A\nA->>A: Work\ndeactivate A',
  notes: 'sequenceDiagram\nparticipant A\nparticipant B\nnote left of A: Before\nnote over A,B: Shared\nnote right of B: After\nA->>B: Work',
  loop: 'sequenceDiagram\nloop Retry\nA->>B: Work\nend',
  optional: 'sequenceDiagram\nopt Ready\nA->>B: Work\nend',
  break: 'sequenceDiagram\nbreak Stop\nA->>B: Work\nend',
  rectangle: 'sequenceDiagram\nrect rgb(200, 220, 240)\nA->>B: Work\nend',
  alt: 'sequenceDiagram\nalt Ready\nA->>B: Work\nelse Later\nB-->>A: Wait\nend',
  nested: 'sequenceDiagram\nloop Retry\nalt Ready\nA->>B: Work\nelse Later\nB-->>A: Wait\nend\nend',
  parallel: 'sequenceDiagram\npar First\nA->>B: Work\nand Second\nA->>C: More\nend',
  critical: 'sequenceDiagram\ncritical Transaction\nA->>B: Work\noption Fallback\nB-->>A: Retry\nend',
  boxes: 'sequenceDiagram\nbox Group\nparticipant A as Alice\nparticipant B as Bob\nend\nA->>B: Work',
  create: 'sequenceDiagram\nparticipant A\ncreate participant B\nA->>B: Start',
  destroy: 'sequenceDiagram\nparticipant A\nparticipant B\ndestroy B\nA-xB: Stop',
  access: 'sequenceDiagram\naccTitle: Access\naccDescr: Description\nA->>B: Hello',
  numbers: 'sequenceDiagram\nautonumber\nA->>B: First\nB-->>A: Second',
  hiddenNumbers: 'sequenceDiagram\nautonumber 10 2\nA->>B: First\nautonumber off\nA->>B: Hidden\nautonumber\nA->>B: Last',
  beforeNumbers: 'sequenceDiagram\nA->>B: Hidden\nautonumber\nA->>B: Last',
  fractionalNumbers: 'sequenceDiagram\nautonumber 1.5 0.25\nA->>B: First\nB-->>A: Second\nA->>B: Last',
  driftNumbers: 'sequenceDiagram\nautonumber 0.1 0.1\n' + Array.from({ length: 10 }, (_, i) => `A->>B: Item${i}`).join('\n'),
  largeNumbers: 'sequenceDiagram\nautonumber 3000000000 1\nA->>B: First\nA->>B: Last',
  resetNumbers: 'sequenceDiagram\nautonumber 5 2\nA->>B: First\nautonumber 20\nA->>B: Next\nA->>B: Last',
  badNumber: 'sequenceDiagram\nautonumber -1\nA->>B: Recovered',
  badMessage: 'sequenceDiagram\nA->>: Wrong\nA->>B: Recovered',
};
for (const arrow of ['->>', '-->>', '->', '-->', '-x', '--x', '-)', '--)', '<<->>', '<<-->>'])
  sequence['arrow' + arrow] = `sequenceDiagram\nA${arrow}B: Work`;
for (const kind of ['actor', 'boundary', 'control', 'entity', 'database', 'collections', 'queue'])
  sequence['role' + kind] = `sequenceDiagram\nparticipant A@{ "type": "${kind}" }\nA->>B: Work`;
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
for (const [type, parse, sources] of [['timeline', parseTimeline, timeline], ['requirement', parseRequirement, requirement], ['sequence', parseSequence, sequence]]) {
  const cases = [];
  for (const [id, source] of Object.entries(sources)) {
    const parsed = parse(source);
    const error = parsed.diagnostics.some(item => item.severity === 'error');
    let numbers;
    if (type === 'sequence' && !error) {
      const { svg } = await mermaid.render('audit-' + id.replace(/[^a-z0-9]/gi, ''), source);
      numbers = [...svg.matchAll(/<text\b[^>]*class="sequenceNumber"[^>]*>([^<]*)<\/text>/g)].map(match => match[1]);
    }
    cases.push({ id, source, error, model: parsed.model, ...(numbers ? { numbers } : {}) });
  }
  const directory = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/', import.meta.url);
  await mkdir(directory, { recursive: true });
  const file = new URL(type + '.json', directory);
  const content = JSON.stringify({ reference, cases }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} corpus drift.`);
  console.log(`${type}: ${cases.length} pinned cases.`);
}
