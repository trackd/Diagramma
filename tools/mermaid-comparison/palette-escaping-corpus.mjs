import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';

const agent = 'agentflow-beta LR\nA@{shape: tool, label: Start}\nB@{shape: task, label: Finish}\nA --> B';
const xy = 'xychart\nx-axis [A,B]\ny-axis 0 --> 10\nbar [2,8]\nbar [4,6]\nbar [3,7]';
const hex = String.raw`["\u0023123456","\u0023abcdef"]`;
const rgb = String.raw`["rgb(18\u002c52\u002c86)","rgb(171\u002c205\u002c239)"]`;
const entries = [];
const add = (id, type, variables) => entries.push({ id, type, source: '%%{init: {'
  + (type === 'agentflow' ? '"agentflow":{"theme":"redux-color"},' : '"theme":"base",')
  + '"themeVariables":{' + variables + '}}}%%\n' + (type === 'agentflow' ? agent : xy) });
add('agent-border-hex','agentflow','"borderColorArray":' + hex);
add('agent-fill-hex','agentflow','"bkgColorArray":' + hex);
add('agent-border-rgb','agentflow','"borderColorArray":' + rgb);
add('agent-both','agentflow','"borderColorArray":' + hex + ',"bkgColorArray":' + rgb);
add('xy-flat-hex','xychart','"xyChartPlotColorPalette":' + hex);
add('xy-nested-hex','xychart','"xyChart":{"plotColorPalette":' + hex + '}');
add('xy-shared-hex','xychart','"plotColorArray":' + hex);
add('xy-flat-rgb','xychart','"xyChartPlotColorPalette":' + rgb);
add('xy-precedence','xychart','"xyChartPlotColorPalette":' + hex + ',"xyChart":{"plotColorPalette":["#111111"]},"plotColorArray":["#222222"]');
add('xy-whitespace','xychart',String.raw`"xyChartPlotColorPalette":["\t#123456\u0020","#abcdef"]`);
add('xy-scalar-csv','xychart',String.raw`"xyChartPlotColorPalette":"\u0023123456,\u0023abcdef"`);
entries.push({ id: 'yaml-agent', type: 'agentflow', source: '---\nconfig:\n  agentflow: {theme: redux-color}\n  themeVariables:\n    borderColorArray: ' + hex + '\n---\n' + agent });
entries.push({ id: 'yaml-xy', type: 'xychart', source: '---\nconfig:\n  theme: base\n  themeVariables:\n    xyChart:\n      plotColorPalette: ' + hex + '\n---\n' + xy });
if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for independently computed palette colors.');
const browser = await openBrowser();
try {
  const page = await browser.newPage();
  for (const entry of entries) {
    mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
    const prepared = await mermaid.prepare(entry.source);
    entry.variables = prepared.config.themeVariables;
    const { svg } = await mermaid.render('palette-escaping', entry.source);
    await page.setContent(svg);
    entry.expected = await page.evaluate(type => {
      const hexColor = color => {
        if (color === 'none') return null;
        const values = color.match(/^rgb\((\d+), (\d+), (\d+)\)$/)?.slice(1).map(Number)
          ?? color.match(/^color\(srgb ([\d.]+) ([\d.]+) ([\d.]+)\)$/)?.slice(1).map(value => Math.round(Number(value) * 255));
        if (!values) throw new Error('Unresolved palette color ' + color);
        return '#' + values.map(value => value.toString(16).padStart(2, '0')).join('');
      };
      if (type === 'xychart')
        return [...document.querySelectorAll('g[class^="bar-plot-"]')].map(group => ({ fill: hexColor(getComputedStyle(group.querySelector('rect')).fill) }));
      return [...document.querySelectorAll('g[data-ast]')].filter(group => group.getAttribute('data-ast').startsWith('n:')).map(group => {
        const shape = group.querySelector('rect,polygon,path,circle,ellipse');
        return { id: group.getAttribute('data-id'), fill: hexColor(getComputedStyle(shape).fill), stroke: hexColor(getComputedStyle(shape).stroke) };
      });
    }, entry.type);
  }
} finally {
  await browser.close();
}
const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/palette-escaping.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Escaped palette configuration corpus drift.');
console.log(`${entries.length} pinned native-rendered escaped palette cases verified.`);
