import { readFile, readdir, writeFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';

const cases = [];
const add = (id, config, body = 'A[Task]') => cases.push({ id,
  source: `%%{init: ${JSON.stringify(config)}}%%\nagentflow-beta LR\n${body}` });
for (const theme of ['redux-color', 'redux', 'redux-dark-color', 'redux-dark', 'default', 'dark', 'forest', 'neutral', 'base', 'neo', 'neo-dark'])
  add(`theme-${theme}`, { agentflow: { theme } });
for (const theme of ['neo', 'neo-dark']) {
  for (const role of ['tool', 'task', 'decision', 'input', 'refdoc', 'action'])
    add(`${theme}-${role}`, { agentflow: { theme } }, `A@{ shape: ${role}, label: Example }`);
  add(`${theme}-connector`, { agentflow: { theme } }, 'connector A[Service]');
  add(`${theme}-flow`, { agentflow: { theme } }, 'flow work[Work]\nA\nend');
  add(`${theme}-card`, { agentflow: { theme } }, 'flow work[Work]@{ view: collapsed }\nA\nend');
  add(`${theme}-author-stroke`, { agentflow: { theme } }, 'A\nstyle A stroke:#123456');
  add(`${theme}-palette`, { agentflow: { theme }, themeVariables: { borderColorArray: ['#123456'] } });
  add(`${theme}-no-gradient`, { agentflow: { theme }, themeVariables: { useGradient: false } });
  add(`${theme}-gradient-stops`, { theme, themeVariables: { gradientStart: '#123456', gradientStop: '#abcdef' } });
}
for (const theme of ['redux', 'redux-dark', 'redux-color', 'neo', 'neo-dark', 'default', 'dark']) {
  add(`${theme}-font-size`, { theme, themeVariables: { fontSize: '22px' } });
}
add('font-size-fraction', { themeVariables: { fontSize: 9.5 } });
add('font-size-minimum', { themeVariables: { fontSize: '1px' } });
add('font-size-maximum', { themeVariables: { fontSize: '256px' } });
add('font-family-monospace', { fontFamily: 'monospace', themeVariables: { fontSize: '20px' } });
for (const theme of ['neo', 'redux-color', 'default']) {
  add(`${theme}-stroke-radius`, { theme, themeVariables: { strokeWidth: '5px', radius: 18 } }, 'A --> B');
  add(`${theme}-zero-stroke-radius`, { theme, themeVariables: { strokeWidth: 0, radius: 0 } });
  add(`${theme}-fraction-stroke-radius`, { theme, themeVariables: { strokeWidth: '2.5px', radius: 7.5 } });
  add(`${theme}-style-stroke`, { theme, themeVariables: { strokeWidth: '5px', radius: 18 } }, 'A --> B\nstyle A stroke-width:2px\nlinkStyle default stroke-width:7px');
}
for (const role of ['tool', 'task', 'decision', 'input', 'refdoc', 'action'])
  add(`role-${role}`, {}, `A@{ shape: ${role}, label: Example }`);
add('role-connector', {}, 'connector A[Service]');
add('role-order', {}, 'B@{ shape: action }\nA@{ shape: tool }\nC@{ shape: input }');
const flows = 'flow outer[Outer]\n flow inner[Inner]\n A\n end\nend\nflow last[Last]\nB\nend';
add('flow-preorder', {}, flows);
add('flow-hidden-order', {}, flows.replace('outer[Outer]', 'outer[Outer]@{ view: collapsed }'));
add('flow-card', {}, 'flow work[Work]@{ view: collapsed }\nA\nend');
add('dark-flow', { agentflow: { theme: 'redux-dark-color' } }, 'flow work[Work]\nA\nend');
add('empty-fill-flow', { themeVariables: { bkgColorArray: [] } }, 'flow work[Work]\nA\nend');
add('flow-explicit-stroke', { themeVariables: { flowContainerStroke: '#123456' } }, 'flow work[Work]\nA\nend');
add('author-style', {}, 'A@{ shape: tool }\nstyle A fill:#123456,stroke:#654321,color:#abcdef');
add('author-fill-only', {}, 'A@{ shape: tool }\nstyle A fill:#123456');
add('custom-palette', { themeVariables: { borderColorArray: ['#123456', '#654321'], bkgColorArray: ['#abcdef', '#fedcba', '#112233'] } }, 'A@{ shape: input }');
add('custom-flow-palette', { themeVariables: { borderColorArray: ['#123456', '#654321'], bkgColorArray: ['#abcdef', '#fedcba', '#112233'] } }, 'flow work[Work]\nA\nend');
add('empty-border', { themeVariables: { borderColorArray: [] } });
add('empty-fill', { themeVariables: { bkgColorArray: [] } });
add('classic-custom-palette', { agentflow: { theme: 'dark' }, themeVariables: { borderColorArray: ['#123456'], bkgColorArray: ['#abcdef'] } });
add('section-over-root', { theme: 'dark', agentflow: { theme: 'redux-color' } });
add('root-theme', { theme: 'redux-dark-color' });
cases.push({ id: 'frontmatter-theme', source: '---\nconfig:\n  agentflow:\n    theme: redux-dark-color\n---\nagentflow-beta\nA' });
add('base-primary', { agentflow: { theme: 'base' }, themeVariables: { primaryColor: '#123456' } });
add('base-dark-mode', { agentflow: { theme: 'base' }, themeVariables: { darkMode: true } });
cases.push({ id: 'directive-over-frontmatter', source: '---\nconfig:\n  agentflow:\n    theme: redux-dark-color\n---\n%%{init: {"agentflow": {"theme": "redux-color"}}}%%\nagentflow-beta\nA' });

if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for computed reference colors.');
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const chunks = new URL('node_modules/mermaid13/dist/chunks/', import.meta.url);
const sources = createHash('sha256');
for (const name of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) // 13.0.0 ships no source maps: hash the shipped chunks.
  sources.update(name).update(await readFile(new URL(name, chunks)));
const browser = await openBrowser();
try {
  const page = await browser.newPage();
  for (const entry of cases) {
    mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
    const { svg } = await mermaid.render('agentflow-theme-probe', entry.source);
    await page.setContent(svg);
    entry.expected = await page.evaluate(() => {
      const hex = color => {
        if (color === 'none') return null;
        const parts = color.match(/^rgb\((\d+), (\d+), (\d+)\)$/);
        const srgb = color.match(/^color\(srgb ([\d.]+) ([\d.]+) ([\d.]+)\)$/);
        if (!parts && !srgb) throw new Error(`Unresolved color ${color}`);
        const values = parts ? parts.slice(1).map(Number) : srgb.slice(1).map(value => Math.round(Number(value) * 255));
        return '#' + values.map(value => value.toString(16).padStart(2, '0')).join('');
      };
      return [...document.querySelectorAll('g[data-ast]')]
        .filter(group => /^(n|s):/.test(group.getAttribute('data-ast')))
        .map(group => {
          const shape = group.querySelector('rect,polygon,path,circle,ellipse');
          const text = group.querySelector('text');
          const stroke = getComputedStyle(shape).stroke;
          const gradient = stroke.startsWith('url(') ? document.querySelector('linearGradient') : null;
          return { id: group.getAttribute('data-id'), fill: hex(getComputedStyle(shape).fill),
            ...(!group.getAttribute('data-ast').startsWith('s:') ? { strokeWidth: parseFloat(getComputedStyle(shape).strokeWidth) } : {}),
            stroke: gradient ? null : hex(stroke),
            ...(gradient ? { gradient: [...gradient.querySelectorAll('stop')].map(stop => hex(getComputedStyle(stop).stopColor)) } : {}),
            ...(text ? { text: hex(getComputedStyle(text).fill), fontSize: parseFloat(getComputedStyle(text).fontSize) } : {}) };
        });
    });
  }
  const lock = await readFile(new URL('package-lock.json', import.meta.url));
  const result = JSON.stringify({ schemaVersion: 1, reference, browser: await browser.version(),
    lockSha256: createHash('sha256').update(lock).digest('hex'), sourcesSha256: sources.digest('hex'), cases }, null, 2) + '\n';
  const path = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/themes.json', import.meta.url);
  if (process.argv.includes('--write')) await writeFile(path, result);
  else if (await readFile(path, 'utf8') !== result) throw new Error('Agentflow theme corpus drift; review before --write.');
  console.log(`Agentflow theme corpus: ${cases.length} computed-color cases.`);
} finally {
  await browser.close();
}
