import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'sequenceDiagram\nparticipant A as Request client\nparticipant B as Processing service\nA->>+B: Request record\nactivate B\nloop Retry request\nNote right of B: Waiting for response\nB->>B: Validate record\nalt Found record\nB-->>A: Return record\nelse No record\nB-->>A: Report missing\nend\nend\ndeactivate B\ndeactivate B';
const configured = sequence => '%%{init: ' + JSON.stringify({ sequence }) + '}%%\n' + body;
const sources = {
  defaults: body,
  activation: configured({ activationWidth: 30 }),
  note: configured({ noteMargin: 24 }),
  frames: configured({ boxMargin: 28, boxTextMargin: 16 }),
  tabs: configured({ labelBoxWidth: 120, labelBoxHeight: 55 }),
  square: configured({ rightAngles: true }),
  curved: configured({ rightAngles: false }),
  combined: configured({ activationWidth: 26, noteMargin: 18, boxMargin: 22, boxTextMargin: 12, labelBoxWidth: 100, labelBoxHeight: 40, rightAngles: true }),
  zero: configured({ activationWidth: 0, noteMargin: 0, boxMargin: 0, boxTextMargin: 0, labelBoxWidth: 0, labelBoxHeight: 0, rightAngles: false }),
  yaml: '---\nconfig:\n  sequence:\n    activationWidth: 26\n    noteMargin: 18\n    boxMargin: 22\n    boxTextMargin: 12\n    labelBoxWidth: 100\n    labelBoxHeight: 40\n    rightAngles: true\n---\n' + body,
  precedence: '---\nconfig: {sequence: {activationWidth: 26, noteMargin: 18, rightAngles: true}}\n---\n%%{init: {"sequence":{"noteMargin":24,"rightAngles":false}}}%%\n' + body,
  nullOmitted: '---\nconfig: {sequence: {activationWidth: 26, noteMargin: 18, boxMargin: 22, boxTextMargin: 12, labelBoxWidth: 100, labelBoxHeight: 40, rightAngles: true}}\n---\n%%{init: {"sequence":{"activationWidth":null,"noteMargin":null,"boxMargin":null,"boxTextMargin":null,"labelBoxWidth":null,"labelBoxHeight":null,"rightAngles":null}}}%%\n' + body,
};
mermaid.initialize({ startOnLoad: false });
const cases = [];
for (const [id, source] of Object.entries(sources)) {
  const prepared = await mermaid.prepare(source);
  cases.push({ id, source, sequence: prepared.config.sequence ?? {} });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/sequence-details.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Sequence detail configuration corpus drift.');
console.log(`${cases.length} pinned sequence detail configuration cases verified.`);
