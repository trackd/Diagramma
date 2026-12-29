import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const axes = 'radar-beta\naxis a["Speed"], b["Quality"], c["Cost"], d["Safety"], e["Reach"]';
const body = axes + '\ncurve x["Current"]{4,10,2,8,6}\nmin 0, max 10, ticks 5';
const configured = (radar, content = body) => '%%{init: ' + JSON.stringify({ radar }) + '}%%\n' + content;
const entries = [
  ['defaults', body, []],
  ['short-axes', configured({ axisScaleFactor: 0.5 }), ['axisScaleFactor']],
  ['long-axes', configured({ axisScaleFactor: 1.8 }), ['axisScaleFactor']],
  ['near-labels', configured({ axisLabelFactor: 0.8 }), ['axisLabelFactor']],
  ['far-labels', configured({ axisLabelFactor: 1.4 }), ['axisLabelFactor']],
  ['straight', configured({ curveTension: 0 }), ['curveTension']],
  ['rounded', configured({ curveTension: 1 }), ['curveTension']],
  ['combined', configured({ axisScaleFactor: 1.4, axisLabelFactor: 1.3, curveTension: 0.5 }), ['axisScaleFactor','axisLabelFactor','curveTension']],
  ['strings', configured({ axisScaleFactor: '1.5', axisLabelFactor: '1.2', curveTension: '0.35' }), ['axisScaleFactor','axisLabelFactor','curveTension']],
  ['zero', configured({ axisScaleFactor: 0, axisLabelFactor: 0, curveTension: 0 }), ['axisScaleFactor','axisLabelFactor','curveTension']],
  ['polygon', configured({ curveTension: 1 }, body + '\ngraticule polygon'), ['curveTension']],
  ['axes-only', configured({ axisScaleFactor: 1.8, axisLabelFactor: 1.4 }, axes), ['axisScaleFactor','axisLabelFactor']],
  ['yaml', '---\nconfig:\n  radar:\n    axisScaleFactor: 1.4\n    axisLabelFactor: 1.3\n    curveTension: 0.5\n---\n' + body, ['axisScaleFactor','axisLabelFactor','curveTension']],
  ['null-omitted', '---\nconfig: {radar: {axisScaleFactor: 1.4, axisLabelFactor: 1.3, curveTension: 0.5}}\n---\n%%{init: {"radar":{"axisScaleFactor":null,"axisLabelFactor":null,"curveTension":null}}}%%\n' + body, ['axisScaleFactor','axisLabelFactor','curveTension']],
  ['precedence', '---\nconfig: {radar: {axisScaleFactor: 1.4, axisLabelFactor: 1.3, curveTension: 0.5}}\n---\n%%{init: {"radar":{"axisScaleFactor":0.5,"curveTension":0}}}%%\n' + body, ['axisScaleFactor','axisLabelFactor','curveTension']],
];
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const cases = [];
for (const [id, source, keys] of entries) {
  const prepared = await mermaid.prepare(source);
  const expected = Object.fromEntries(keys.map(key => [key, Number(prepared.config.radar[key])]));
  const { svg } = await mermaid.render('radar-config-' + id, source);
  const lengths = [...svg.matchAll(/<line class="radarAxisLine"[^>]*>/g)].map(([tag]) => {
    const n = key => Number(tag.match(new RegExp(` ${key}="([^"]+)"`))?.[1]);
    return Math.hypot(n('x2') - n('x1'), n('y2') - n('y1'));
  });
  if (lengths.some(length => Math.abs(length - 300 * (expected.axisScaleFactor ?? 1)) > 0.02))
    throw new Error('Native radar axis-factor mismatch: ' + id);
  const curve = svg.match(/<path class="radarCurve-0"[^>]* d="([^"]+)"/)?.[1];
  cases.push({ id, source, expected, axisLengths: lengths, ...(curve ? { nativeCurve: curve } : {}) });
}
const content = JSON.stringify({ reference: '13.0.0', cases }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/radar-factors.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Radar factor configuration corpus drift.');
console.log(`${cases.length} pinned native-rendered radar factor cases verified.`);
