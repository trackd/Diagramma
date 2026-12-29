import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const body = 'packet-beta\n0-3: "Header"\n4-15: "Payload"';
const configured = packet => '%%{init: ' + JSON.stringify({ packet }) + '}%%\n' + body;
const entries = [
  ['defaults', body, []],
  ['geometry', configured({ bitsPerRow: 8, bitWidth: 40, rowHeight: 48, paddingX: 6, paddingY: 12 }), ['bitsPerRow','bitWidth','rowHeight','paddingX','paddingY']],
  ['descending', configured({ bitsPerRow: 8, bitWidth: 40, rowHeight: 48, paddingX: 6, paddingY: 12, bitOrder: 'descending' }), ['bitsPerRow','bitWidth','rowHeight','paddingX','paddingY','bitOrder']],
  ['sixteen', configured({ bitsPerRow: 16 }), ['bitsPerRow']],
  ['five', configured({ bitsPerRow: 5 }), ['bitsPerRow']],
  ['singleton', configured({ bitsPerRow: 1, bitWidth: 30, rowHeight: 36, showBits: false }), ['bitsPerRow','bitWidth','rowHeight','showBits']],
  ['numeric-strings', configured({ bitsPerRow: '8', bitWidth: '40', rowHeight: '48.5', paddingX: '0x6', paddingY: '1.2e1' }), ['bitsPerRow','bitWidth','rowHeight','paddingX','paddingY']],
  ['zero-padding', configured({ bitsPerRow: 8, paddingX: 0, paddingY: 0 }), ['bitsPerRow','paddingX','paddingY']],
  ['unknown-order', configured({ bitOrder: 'DESCENDING' }), ['bitOrder']],
  ['yaml', '---\nconfig:\n  packet:\n    bitsPerRow: 8\n    bitWidth: 40\n    rowHeight: 48\n    paddingX: 6\n    paddingY: 12\n    showBits: false\n    bitOrder: descending\n---\n' + body, ['bitsPerRow','bitWidth','rowHeight','paddingX','paddingY','showBits','bitOrder']],
  ['precedence', '---\nconfig: {packet: {bitsPerRow: 16, bitWidth: 40, showBits: true, bitOrder: descending}}\n---\n%%{init: {"packet":{"bitsPerRow":8,"showBits":false}}}%%\n' + body, ['bitsPerRow','bitWidth','showBits','bitOrder']],
  ['null-omitted', '---\nconfig: {packet: {bitsPerRow: 8, paddingX: 6, showBits: false, bitOrder: descending}}\n---\n%%{init: {"packet":{"bitsPerRow":null,"paddingX":null,"showBits":null,"bitOrder":null}}}%%\n' + body, ['bitsPerRow','paddingX','showBits','bitOrder']],
  ['escaped', String.raw`%%{init: {"packet":{"bitsPer\u0052ow":8,"bitOrder":"desc\u0065nding"}}}%%` + '\n' + body, ['bitsPerRow','bitOrder']],
];
for (const [id, value] of Object.entries({ false: false, true: true, zero: 0, one: 1, empty: '', falseString: 'false', zeroString: '0', array: [], object: {} }))
  entries.push(['show-' + id, configured({ showBits: value }), ['showBits']]);
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const cases = [];
for (const [id, source, keys] of entries) {
  const prepared = await mermaid.prepare(source);
  const raw = prepared.config.packet ?? {};
  const expected = {};
  for (const key of keys)
    expected[key] = key === 'showBits' ? Boolean(raw[key]) : key === 'bitOrder' ? raw[key] === 'descending' : Number(raw[key]);
  const { svg } = await mermaid.render('packet-config-' + id, source);
  const pieces = [...svg.matchAll(/<rect class="packetBlock"[^>]*>/g)].map(([tag]) => {
    const result = {};
    for (const name of ['x','y','width','height']) result[name] = Number(tag.match(new RegExp(` ${name}="([^"]+)"`))?.[1]);
    return { field: tag.match(/data-id="([^"]+)"/)?.[1], ...result };
  });
  const bitLabels = [...svg.matchAll(/<text class="packetByte[^>]*>([^<]*)<\/text>/g)].map(match => match[1]);
  if (expected.showBits === false && bitLabels.length !== 0) throw new Error('Native showBits mismatch for ' + id);
  cases.push({ id, source, expected, pieces, bitLabels });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/packet-configuration.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Packet configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered packet configuration cases verified.`);
