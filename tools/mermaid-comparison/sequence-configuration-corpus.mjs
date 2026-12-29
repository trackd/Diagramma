import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'sequenceDiagram\nparticipant A as Request client\nparticipant B as Processing service\nA->>B: Read the requested record from storage\nNote over A,B: Waiting for the response\nB-->>A: Return the requested record';
const configured = sequence => '%%{init: ' + JSON.stringify({ sequence }) + '}%%\n' + body;
const cases = {
  defaults: body,
  dimensions: configured({ width: 220, height: 85, actorMargin: 90, wrapPadding: 20 }),
  presentation: configured({ diagramMarginX: 35, diagramMarginY: 28, bottomMarginAdj: 17, useMaxWidth: false }),
  yaml: '---\ntitle: Processing\nconfig:\n  sequence:\n    width: 220\n    height: 85\n    actorMargin: 90\n    wrapPadding: 20\n    diagramMarginX: 35\n    diagramMarginY: 28\n    bottomMarginAdj: 17\n    useMaxWidth: false\n    wrap: true\n    mirrorActors: false\n    showSequenceNumbers: true\n---\n' + body,
  precedence: '---\nconfig:\n  sequence: {width: 180, height: 85, actorMargin: 30, useMaxWidth: true}\n---\n%%{init: {"sequence":{"width":220,"actorMargin":90,"useMaxWidth":false}}}%%\n' + body,
  nullOmitted: '---\nconfig:\n  sequence: {width: 220, mirrorActors: false, showSequenceNumbers: true, useMaxWidth: false}\n---\n%%{init: {"sequence":{"width":null,"mirrorActors":null,"showSequenceNumbers":null,"useMaxWidth":null}}}%%\n' + body,
  disabled: configured({ wrap: false, mirrorActors: false, showSequenceNumbers: false, useMaxWidth: false }),
  enabled: configured({ wrap: true, mirrorActors: true, showSequenceNumbers: true, useMaxWidth: true }),
  globalFalseScopedTrue: '%%{init: {"wrap":false,"sequence":{"wrap":true}}}%%\n' + body,
  globalTrueScopedFalse: '%%{init: {"wrap":true,"sequence":{"wrap":false}}}%%\n' + body,
  nullRootWrap: '---\nconfig: {wrap: true}\n---\n%%{init: {"wrap":null,"sequence":{"wrap":false}}}%%\n' + body,
  scopedTheme: '%%{init: {"theme":"forest","sequence":{"theme":"dark"}}}%%\n' + body,
  zero: configured({ width: 0, height: 0, actorMargin: 0, wrapPadding: 0, diagramMarginX: 0, diagramMarginY: 0, bottomMarginAdj: 0 }),
};
mermaid.initialize({ startOnLoad: false });
const entries = [];
for (const [id, source] of Object.entries(cases)) {
  const prepared = await mermaid.prepare(source);
  entries.push({ id, source, theme: prepared.config.theme, sequence: prepared.config.sequence ?? {},
    ...(prepared.config.wrap === undefined ? {} : { wrap: prepared.config.wrap }) });
}
const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/sequence-configuration.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Sequence configuration corpus drift.');
console.log(`${entries.length} pinned sequence configuration cases verified.`);
