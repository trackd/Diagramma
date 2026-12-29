import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const bodies = { xychart: 'xychart\nx-axis [Jan,Feb,Mar]\ny-axis "Orders" 0 --> 100\nbar [20,60,80]\nline [30,50,90]',
  sankey: 'sankey-beta\nSource,First,8\nSource,Second,4\nFirst,Finish,8\nSecond,Finish,4' };
mermaid.initialize({ startOnLoad: false });
for (const [type, body] of Object.entries(bodies)) {
  const section = type === 'xychart' ? 'xyChart' : type;
  const configured = settings => '%%{init: ' + JSON.stringify({ [section]: settings }) + '}%%\n' + body;
  const cases = { defaults: body, dimensions: configured({ width: 520, height: 360 }),
    yaml: `---\nconfig:\n  ${section}:\n    width: 520\n    height: 360\n---\n` + body,
    precedence: `---\nconfig:\n  ${section}: {width: 420, height: 360}\n---\n` + configured({ width: 520 }),
    nullOmitted: `---\nconfig:\n  ${section}: {width: 520, height: 360}\n---\n` + configured({ width: null, height: null }),
    scopedTheme: '%%{init: ' + JSON.stringify({ theme: 'forest', [section]: { theme: 'dark' } }) + '}%%\n' + body,
  };
  if (type === 'xychart') {
    cases.horizontal = configured({ chartOrientation: 'horizontal', width: 520, height: 360 });
    cases.vertical = configured({ chartOrientation: 'vertical' });
    cases.headerWins = configured({ chartOrientation: 'horizontal' }).replace('\nxychart\n', '\nxychart vertical\n');
  } else {
    cases.metrics = configured({ width: 520, height: 360, nodeWidth: 24, nodePadding: 30 });
    cases.values = configured({ showValues: true, prefix: '$', suffix: ' units' });
    cases.noValues = configured({ showValues: false, prefix: '$', suffix: ' units' });
    cases.left = configured({ nodeAlignment: 'left' });
    cases.right = configured({ nodeAlignment: 'right' });
    cases.center = configured({ nodeAlignment: 'center' });
    cases.justify = configured({ nodeAlignment: 'justify' });
  }
  const entries = [];
  for (const [id, source] of Object.entries(cases)) {
    const prepared = await mermaid.prepare(source);
    entries.push({ id, source, theme: prepared.config.theme, config: prepared.config[section] ?? {} });
  }
  const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
  const file = new URL(`../../tests/Diagramma.Tests/Fixtures/Completion/${type}-configuration.json`, import.meta.url);
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} configuration corpus drift.`);
  console.log(`${type}: ${entries.length} pinned configuration cases verified.`);
}
