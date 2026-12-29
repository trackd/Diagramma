import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';

const cases = [];
const definitions = '\nclassDef clickable fill:#123456,stroke:#654321,color:#ffffff\nclassDef before fill:#abcdef\nclassDef after fill:#fedcba';
const add = (id, body, styles = definitions) => cases.push({ id, source: `agentflow-beta\n${body}${styles}` });
add('link', 'A\nclick A href "/orders"');
add('callback', 'A\nclick A callback');
add('forward-link', 'click A href "/orders"\nA');
add('forward-callback', 'click A callback\nA');
add('missing-link', 'A\nclick missing href "/orders"');
add('refused-link', 'A\nclick A href "javascript:launch()"');
add('repeated', 'A:::clickable\nclick A callback\nclick A other');
add('inline-order', 'A:::before\nclick A callback\nA:::after');
add('assignment-order', 'A\nclass A before\nclick A callback\nclass A after');
add('assignment-before-inline', 'A\nclass A after\nA:::before');
add('forward-assignment', 'class A after\nA\nclick A callback');
add('direct-style', 'A\nclick A callback\nstyle A fill:#abcdef');
add('connector-drops-clickable', 'A\nclick A callback\nconnector A[Service]');
add('connector-keeps-later', 'A\nclick A callback\nconnector A[Service]\nclick A callback');
add('connector-repeated', 'connector A\nclick A callback\nconnector A[Service]');
add('flow', 'flow work[Work]\nA\nend\nclick work href "/work"');
add('flow-retains-prior', 'work:::before\nclick work callback\nflow work[Work]\nA\nend');
add('flow-reopened', 'flow work[Work]\nA\nend\nclick work callback\nflow work[Again]\nB\nend');
add('card', 'flow work[Work]@{ view: collapsed }\nA\nend\nclick work href "/work"');
add('hidden-member', 'flow work[Work]@{ view: collapsed }\nA\nend\nclick A href "/member"');
add('anonymous-flow', 'flow\nA\nend\nclick subGraph0 href "/work"');
add('multiple-classes', 'A\nclass A before,after\nclick A callback');
add('literal-class-name', 'A\nclass A before,after');
add('multi-link', 'A\nB\nclick A,B href "/orders"');
add('multi-callback', 'A\nB\nclick A,B callback');
add('multi-forward', 'A\nclick A,B href "/orders"\nB');
add('default-unclassified', 'A\nclassDef default fill:#aabbcc,stroke:#ddeeff');
add('default-clickable', 'A\nclick A callback\nclassDef default fill:#aabbcc,stroke:#ddeeff', '\nclassDef clickable fill:#123456');

if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH for computed reference colors.');
const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (reference !== '13.0.0') throw new Error(`Reference version drift: ${reference}`);
const browser = await openBrowser();
try {
  const page = await browser.newPage();
  for (const entry of cases) {
    const parsed = parseAgentflow(entry.source);
    entry.expected = { classes: [...parsed.model.vertices, ...parsed.model.flows].map(node => ({ id: node.id, names: node.classes })) };
    mermaid.initialize({ startOnLoad: false });
    const { svg } = await mermaid.render('clickable-reference', entry.source);
    await page.setContent(svg);
    entry.expected.colors = await page.evaluate(() => {
      const hex = color => {
        if (color === 'none') return null;
        const rgb = color.match(/^rgb\((\d+), (\d+), (\d+)\)$/);
        const srgb = color.match(/^color\(srgb ([\d.]+) ([\d.]+) ([\d.]+)\)$/);
        if (!rgb && !srgb) throw new Error(`Unresolved color ${color}`);
        const values = rgb ? rgb.slice(1).map(Number) : srgb.slice(1).map(value => Math.round(Number(value) * 255));
        return '#' + values.map(value => value.toString(16).padStart(2, '0')).join('');
      };
      return [...document.querySelectorAll('g[data-ast]')].filter(group => /^(n|s):/.test(group.getAttribute('data-ast'))).map(group => {
        const shape = group.querySelector('rect,polygon,path,circle,ellipse');
        return { id: group.getAttribute('data-id'), fill: hex(getComputedStyle(shape).fill), stroke: hex(getComputedStyle(shape).stroke) };
      });
    });
  }
  const chunks = new URL('node_modules/mermaid13/dist/chunks/', import.meta.url);
  const sources = createHash('sha256');
  for (const name of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) // 13.0.0 ships no source maps: hash the shipped chunks.
    sources.update(name).update(await readFile(new URL(name, chunks)));
  const content = JSON.stringify({ schemaVersion: 1, reference, sourcesSha256: sources.digest('hex'), cases }, null, 2) + '\n';
  const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/clickable.json', import.meta.url);
  if (process.argv.includes('--write')) await writeFile(output, content);
  else if (await readFile(output, 'utf8') !== content) throw new Error('Agentflow clickable corpus drift; review before --write.');
  console.log(`Agentflow clickable corpus: ${cases.length} cases.`);
} finally {
  await browser.close();
}
