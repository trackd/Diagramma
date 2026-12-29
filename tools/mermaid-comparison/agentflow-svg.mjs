import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';

const cases = [];
const add = (id, url, target = '_blank', config = {}) => cases.push({ id,
  source: `%%{init: ${JSON.stringify(config)}}%%\nagentflow-beta\nA[Order]\nclick A href "${url}" "Order <b>details</b> & notes" ${target}` });
for (const [id, url] of [
  ['relative', '/orders?q=one&next=two'], ['parent', '../orders'], ['fragment', '#details'],
  ['https', 'https://example.test/orders'], ['http', 'http://example.test/orders'],
  ['mailto', 'mailto:orders@example.test'], ['mixed-scheme', 'HTTPS://example.test'],
  ['javascript', 'javascript:launch()'], ['data', 'data:text/html,test'], ['file', 'file:///orders'],
  ['vbscript', 'vbscript:launch()'], ['network', '//example.test/orders'], ['backslash-network', '\\\\example.test/orders'],
  ['numeric-entity', 'java&#x73;cript:launch()'], ['named-entity', 'javascript&colon;launch()'],
  ['percent-scheme', 'java%73cript%3alaunch()'], ['percent-network', '%2f%2fexample.test'],
  ['escaped-newline', String.raw`java\nscript:launch()`], ['zero-width', 'java\u200bscript:launch()'],
  ['nested-entity', 'java&amp;#x73;cript:launch()'], ['markup', '/<svg>'],
  ['entity-query', 'https://example.test/?one=1&amp;two=2'],
]) add(`url-${id}`, url);
add('strict-web', 'https://example.test/orders', '_self', { securityLevel: 'strict' });
add('strict-relative', '/orders', '_self', { securityLevel: 'strict' });
add('host-strict-web', 'https://example.test/orders', '_self');
cases.at(-1).hostStrict = true;
add('host-strict-relative', '/orders', '_self');
cases.at(-1).hostStrict = true;
for (const target of ['_self', '_parent', '_top', 'popup']) add(`target-${target.replace('_', '')}`, '/orders', target);
cases.push({ id: 'group-tooltip', source: 'agentflow-beta\nflow work[Work]\nA\nend\nclick work href "/work" "Group information"' });
cases.push({ id: 'multi-link', source: 'agentflow-beta\nA\nB\nclick A,B href "/orders" "Orders" _blank' });
cases.push({ id: 'hidden-tooltip', source: 'agentflow-beta\nflow work[Work]@{ view: collapsed }\nA\nend\nclick A href "/hidden" "Hidden"\nclick work href "/work" "Card information"' });

if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for reference SVG inspection.');
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const browser = await openBrowser();
try {
  const page = await browser.newPage();
  for (const entry of cases) {
    mermaid.initialize({ startOnLoad: false, securityLevel: entry.hostStrict ? 'strict' : 'default' });
    let result;
    try {
      result = await mermaid.render('svg-interactions', entry.source);
    } catch (error) {
      if (error.code !== 'SYNTAX') throw error;
      entry.expected = { error: true };
      continue;
    }
    await page.setContent(result.svg);
    entry.expected = await page.evaluate(() => ({
      links: [...document.querySelectorAll('a')].map(anchor => ({
        id: anchor.closest('[data-id]')?.getAttribute('data-id'), href: anchor.getAttribute('href'),
        target: anchor.getAttribute('target'), rel: anchor.getAttribute('rel'),
      })),
      tooltips: [...document.querySelectorAll('g[data-id] > title')].map(title => ({
        id: title.parentElement.getAttribute('data-id'), text: title.textContent,
      })),
    }));
    entry.warnings = (result.warnings ?? []).map(warning => warning.code);
  }
  const chunks = new URL('node_modules/mermaid13/dist/chunks/', import.meta.url);
  const sources = createHash('sha256');
  for (const name of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) // 13.0.0 ships no source maps: hash the shipped chunks.
    sources.update(name).update(await readFile(new URL(name, chunks)));
  const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/svg.json', import.meta.url);
  const content = JSON.stringify({ schemaVersion: 1, reference, sourcesSha256: sources.digest('hex'), cases }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(output, content);
  else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow SVG corpus drift; review before --write.');
  console.log(`Agentflow SVG corpus: ${cases.length} cases.`);
} finally {
  await browser.close();
}
