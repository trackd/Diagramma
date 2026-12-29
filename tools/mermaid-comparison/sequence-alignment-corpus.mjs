import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'sequenceDiagram\nparticipant A as Request client\nparticipant B as Processing service\nA->>+B: Request record\nB-->>A: Return record\nNote over A,B: Waiting\nB->>B: Validate\ndeactivate B';
const entries = [];
for (const align of ['left', 'center', 'right']) {
  for (const key of ['messageAlign', 'noteAlign'])
    entries.push([key + '-' + align, '%%{init: ' + JSON.stringify({ sequence: { [key]: align } }) + '}%%\n' + body]);
}
entries.push(['yaml', '---\nconfig:\n  sequence:\n    messageAlign: right\n    noteAlign: left\n---\n' + body]);
entries.push(['precedence', '---\nconfig: {sequence: {messageAlign: left, noteAlign: right}}\n---\n%%{init: {"sequence":{"messageAlign":"right"}}}%%\n' + body]);
entries.push(['nullOmitted', '---\nconfig: {sequence: {messageAlign: left, noteAlign: right}}\n---\n%%{init: {"sequence":{"messageAlign":null,"noteAlign":null}}}%%\n' + body]);
entries.push(['escaped', String.raw`%%{init: {"sequence":{"message\u0041lign":"r\u0069ght","noteAlign":"le\u0066t"}}}%%` + '\n' + body]);
mermaid.initialize({ startOnLoad: false });
const cases = [];
for (const [id, source] of entries) {
  const prepared = await mermaid.prepare(source);
  cases.push({ id, source, sequence: prepared.config.sequence ?? {} });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/sequence-alignment.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Sequence alignment configuration corpus drift.');
console.log(`${cases.length} pinned sequence alignment configuration cases verified.`);
