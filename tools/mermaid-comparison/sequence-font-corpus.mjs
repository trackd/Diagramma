import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'sequenceDiagram\ntitle Font review\nparticipant A as Request client\nparticipant B as Processing service\nA->>B: Request record\nNote over A,B: Waiting for response\nloop Retry request\nB-->>A: Return record\nend';
const configured = config => '%%{init: ' + JSON.stringify(config) + '}%%\n' + body;
const cases = [
  ['role-sizes', configured({ sequence: { actorFontSize: 24, messageFontSize: 18, noteFontSize: 22 } }), ['actor','message','note']],
  ['root-size', configured({ fontSize: 20 }), ['actor','message','note']],
  ['theme-size', configured({ themeVariables: { fontSize: '24px' } }), ['actor','message','note','title']],
  ['precedence', configured({ fontSize: 20, themeVariables: { fontSize: '24px' }, sequence: { actorFontSize: 30, messageFontSize: '2em' } }), ['actor','message','note','title']],
  ['families', configured({ sequence: { actorFontFamily: 'monospace', messageFontFamily: 'Arial', noteFontFamily: 'monospace' } }), [], ['actor','message','note']],
  ['root-family', configured({ fontFamily: 'monospace' }), [], ['actor','message','note','title']],
  ['theme-family', configured({ fontFamily: 'monospace', themeVariables: { fontFamily: 'Arial' }, sequence: { noteFontFamily: 'monospace' } }), [], ['actor','message','note','title']],
  ['weights', configured({ sequence: { actorFontWeight: 700, messageFontWeight: 'bold', noteFontWeight: '400' } }), [], [], ['actor','message','note']],
  ['normal-weights', configured({ sequence: { actorFontWeight: 'normal', messageFontWeight: 400, noteFontWeight: 'bolder' } }), [], [], ['actor','message','note']],
  ['relative-sizes', configured({ themeVariables: { fontSize: '16px' }, sequence: { actorFontSize: '1.5em', messageFontSize: '150%', noteFontSize: '2rem' } }), ['actor','message','note','title']],
  ['keyword-sizes', configured({ themeVariables: { fontSize: '16px' }, sequence: { actorFontSize: 'large', messageFontSize: 'smaller', noteFontSize: 'x-large' } }), ['actor','message','note','title']],
  ['numeric-string', configured({ sequence: { actorFontSize: '24', messageFontSize: '18.5px', noteFontSize: 22 } }), ['actor','message','note']],
  ['yaml', '---\nconfig:\n  fontSize: 20\n  sequence:\n    actorFontSize: 28\n    messageFontFamily: monospace\n    noteFontSize: 24px\n    noteFontWeight: bold\n---\n' + body, ['actor','message','note'], ['message'], ['note']],
  ['null-omitted', '---\nconfig: {fontSize: 20, fontFamily: monospace, sequence: {actorFontSize: 28, messageFontSize: 18, noteFontSize: 22, actorFontFamily: Arial, messageFontWeight: bold}}\n---\n%%{init: {"fontSize":null,"fontFamily":null,"sequence":{"actorFontSize":null,"messageFontSize":null,"noteFontSize":null,"actorFontFamily":null,"messageFontWeight":null}}}%%\n' + body, ['actor','message','note'], ['actor','message','note','title'], ['message']],
  ['theme-null-omitted', '---\nconfig: {themeVariables: {fontSize: 24px, fontFamily: monospace}}\n---\n%%{init: {"themeVariables":{"fontSize":null,"fontFamily":null}}}%%\n' + body, ['actor','message','note','title'], ['actor','message','note','title']],
  ['escaped-fonts', String.raw`%%{init: {"sequence":{"actorFont\u0053ize":"2\u0034px","messageFontSize":18,"noteFontSize":22,"noteFontFamily":"mono\u0073pace"}}}%%` + '\n' + body, ['actor','message','note'], ['note']],
];
for (const unit of ['18pt','2pc','1in','1cm','10mm','2ex','2ch'])
  cases.push(['unit-' + unit, configured({ themeVariables: { fontSize: '16px' }, sequence: { actorFontSize: unit } }), ['actor','message','note','title']]);
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const entries = [];
for (const [id, source, sizes = [], families = [], weights = []] of cases) {
  const prepared = await mermaid.prepare(source);
  const { svg } = await mermaid.render('fonts-' + id, source);
  const rootSize = Number(svg.match(/--_fs:var\(--mermaid-fontSize,([\d.]+)px\)/)?.[1]);
  if (!(rootSize > 0)) throw new Error('Cannot read native root font size for ' + id);
  const native = {};
  for (const [role, group] of Object.entries({ actor: 'participants', message: 'messages', note: 'notes' })) {
    const tag = svg.match(new RegExp(`<g class="${group}"[^>]*>`))?.[0];
    if (!tag) throw new Error('Cannot read native font group ' + group);
    native[role] = {
      size: Number(tag.match(/font-size="([^"]+)"/)?.[1] ?? rootSize),
      family: tag.match(/font-family="([^"]+)"/)?.[1] ?? prepared.config.themeVariables?.fontFamily ?? prepared.config.fontFamily ?? 'Arial',
      weight: Number(tag.match(/font-weight="([^"]+)"/)?.[1] ?? 400),
    };
  }
  native.title = { size: rootSize, family: prepared.config.themeVariables?.fontFamily ?? prepared.config.fontFamily ?? 'Arial' };
  entries.push({ id, source, sizes, families, weights, native });
}
const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/sequence-fonts.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Sequence font configuration corpus drift.');
console.log(`${entries.length} pinned native-rendered sequence font cases verified.`);
