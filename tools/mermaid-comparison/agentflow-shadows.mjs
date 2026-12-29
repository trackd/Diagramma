import { readFile, readdir, writeFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';

const cases = [];
const add = (id, config, body = 'A[Task]') => cases.push({ id,
  source: `%%{init: ${JSON.stringify(config)}}%%\nagentflow-beta LR\n${body}` });
for (const theme of ['redux-color', 'redux', 'redux-dark-color', 'redux-dark', 'neo', 'neo-dark', 'default', 'dark']) {
  add(`${theme}-default`, { theme });
  add(`${theme}-none`, { theme, themeVariables: { dropShadow: 'none' } });
}
for (const theme of ['neo', 'redux']) {
  for (const role of ['task', 'tool', 'input', 'decision', 'refdoc', 'action'])
    add(`${theme}-${role}-none`, { theme, themeVariables: { dropShadow: 'none' } }, `A@{shape: ${role}, label: Example}`);
  add(`${theme}-connector-none`, { theme, themeVariables: { dropShadow: 'none' } }, 'connector A[Service]');
  add(`${theme}-card-none`, { theme, themeVariables: { dropShadow: 'none' } }, 'flow work[Work]@{view: collapsed}\nA\nend');
}
add('none-case-insensitive', { theme: 'neo', themeVariables: { dropShadow: 'NONE' } });
add('author-fill-none-shadow', { theme: 'redux-color', themeVariables: { dropShadow: 'none' } }, 'A\nstyle A fill:#123456');
add('expanded-and-child-none', { theme: 'neo', themeVariables: { dropShadow: 'none' } }, 'flow work[Work]\nA\nend');
cases.push({ id: 'frontmatter-none', source: '---\nconfig:\n  theme: neo\n  themeVariables:\n    dropShadow: none\n---\nagentflow-beta\nA' });

if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for computed reference filters.');
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const sources = createHash('sha256');
const chunks = new URL('node_modules/mermaid13/dist/chunks/', import.meta.url);
for (const name of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) // 13.0.0 ships no source maps: hash the shipped chunks.
  sources.update(name).update(await readFile(new URL(name, chunks)));
const browser = await openBrowser();
try {
  const page = await browser.newPage();
  for (const entry of cases) {
    mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
    const { svg } = await mermaid.render('agentflow-shadow-probe', entry.source);
    await page.setContent(svg);
    entry.expected = await page.evaluate(() => [...document.querySelectorAll('g[data-ast]')]
      .filter(group => /^(n|s):/.test(group.getAttribute('data-ast')))
      .map(group => ({ id: group.getAttribute('data-id'),
        shadow: getComputedStyle(group.querySelector('rect,polygon,path,circle,ellipse')).filter !== 'none' })));
  }
  const lock = await readFile(new URL('package-lock.json', import.meta.url));
  const result = JSON.stringify({ schemaVersion: 1, reference, browser: await browser.version(),
    lockSha256: createHash('sha256').update(lock).digest('hex'), sourcesSha256: sources.digest('hex'), cases }, null, 2) + '\n';
  const file = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/shadows.json', import.meta.url);
  if (process.argv.includes('--write')) await writeFile(file, result);
  else if (await readFile(file, 'utf8') !== result) throw new Error('Agentflow shadow corpus drift; review before --write.');
  console.log(`Agentflow shadow corpus: ${cases.length} computed-filter cases.`);
} finally {
  await browser.close();
}
