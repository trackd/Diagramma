import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const sections = { architecture: 'architecture', block: 'block', c4: 'c4', class: 'class', cynefin: 'cynefin', er: 'er', gantt: 'gantt',
  gitgraph: 'gitGraph', ishikawa: 'ishikawa', journey: 'journey', kanban: 'kanban', mindmap: 'mindmap', packet: 'packet', pie: 'pie',
  quadrant: 'quadrantChart', radar: 'radar', railroad: 'railroad', requirement: 'requirement', sankey: 'sankey', state: 'state',
  timeline: 'timeline', treemap: 'treemap', treeview: 'treeView', usecase: 'usecase', venn: 'venn', wardley: 'wardley-beta', xychart: 'xyChart' };
mermaid.initialize({ startOnLoad: false });
const entries = [];
for (const [type, section] of Object.entries(sections)) {
  const core = JSON.parse(await readFile(new URL(`../../tests/Diagramma.Tests/Fixtures/Completion/${type}.json`, import.meta.url), 'utf8'));
  const body = core.cases.find(entry => entry.id === 'basic').source;
  for (const responsive of [false, true]) {
    for (const syntax of ['json', 'yaml']) {
      const source = (syntax === 'json' ? '%%{init: ' + JSON.stringify({ [section]: { useMaxWidth: responsive } }) + '}%%\n'
        : `---\nconfig:\n  ${section}:\n    useMaxWidth: ${responsive}\n---\n`) + body;
      const prepared = await mermaid.prepare(source);
      const rendered = await mermaid.render(`svg-config-${type}-${syntax}-${responsive}`, source);
      const width = rendered.svg.match(/<svg\b[^>]*?\swidth="([^"]+)"/)?.[1];
      if ((width === '100%') !== responsive) throw new Error(`${type} does not honor ${section}.useMaxWidth (${width})`);
      entries.push({ id: `${type}-${syntax}-${responsive}`, type, section, source, responsive,
        effective: prepared.config[section]?.useMaxWidth, referenceWidth: width });
    }
  }
}
const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
const file = new URL('../../tests/Diagramma.Tests/Fixtures/Completion/svg-configuration.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(file, content);
else if (await readFile(file, 'utf8') !== content) throw new Error('Responsive SVG configuration corpus drift.');
console.log(`${entries.length} pinned responsive SVG cases across ${Object.keys(sections).length} families verified.`);
