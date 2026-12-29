import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { parseAgentflow } from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';

const cases = [];
const version = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
if (version !== '13.0.0') throw new Error(`Reference version drift: ${version}`);
const add = (id, body) => cases.push({ id, source: `agentflow-beta\n${body}` });
add('link-href', 'A\nclick A href "https://example.test/orders" "Open orders" _blank');
add('link-shorthand', 'A\nclick A "/orders" "Orders" _self');
add('link-without-tooltip', 'A\nclick A href "#orders" _top');
add('link-forward', 'click A href "/orders" "Forward tooltip"\nA');
add('link-missing', 'A\nclick missing href "/orders" "Missing tooltip"');
add('link-repeated', 'A\nclick A href "/first" "First" _blank\nclick A href "/last"');
add('multi-link', 'A\nB\nclick A,B href "/orders" "Orders" _blank');
add('multi-forward', 'A\nclick A,B href "/orders" "Orders"\nB');
add('multi-callback', 'A\nB\nclick A,B call onOrder(1) "Orders"');
add('callback-bare', 'A\nclick A onOrder "Order details"');
add('callback-call', 'A\nclick A call onOrder(1, "two") "Order details"');
add('callback-empty-call', 'A\nclick A call onOrder()');
add('callback-forward', 'click A onOrder "Forward tooltip"\nA');
add('callbacks-repeated', 'A\nclick A first "First"\nclick A call second(2) "Last"');
add('callback-and-link', 'A\nclick A href "/orders" "Open orders"\nclick A onOrder "Details"');
add('tooltip-empty', 'A\nclick A href "/orders" ""');
add('tooltip-literal', 'A\nclick A href "/orders" "Order <b>details</b> &amp; notes"');
add('connector-drops-link', 'A\nclick A href "/old" "Tooltip"\nconnector A[Service]');
add('connector-keeps-later-link', 'A\nclick A href "/old"\nconnector A[Service]\nclick A href "/service" "Service"');
add('expanded-flow', 'flow work[Work]\nA\nend\nclick work href "/work" "Work details"');
add('collapsed-flow', 'flow work[Work]@{ view: collapsed }\nA\nend\nclick work href "/work" "Work details"');
add('hidden-member', 'flow work[Work]@{ view: collapsed }\nA\nend\nclick A href "/hidden" "Hidden tooltip"\nclick A hiddenAction');
add('anonymous-flow', 'flow\nA\nend\nclick subGraph0 href "/work" "Anonymous tooltip"');
add('invalid-url-value', 'A\nclick A href');
add('invalid-call', 'A\nclick A call run(');
add('invalid-callback-quote', 'A\nclick A call run("a)b", 3)');

for (const entry of cases) {
  const parsed = parseAgentflow(entry.source);
  const { vertices, flows, links, callbacks, tooltips } = parsed.model;
  const tips = new Map(tooltips);
  entry.expected = {
    errors: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'error').length,
    warnings: parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'warning').map(diagnostic => diagnostic.code),
    links: links.map(link => ({ id: link.id, url: link.url, target: link.target ?? null })),
    callbacks: callbacks.map(callback => ({ id: callback.id, name: callback.name, args: callback.args ?? null })),
    tooltips,
    parts: [...vertices.filter(vertex => !vertex.collapsedInto).map(vertex => ({ id: vertex.id,
      link: vertex.link ?? null, target: vertex.linkTarget ?? null })),
    ...flows.filter(flow => !flow.collapsedInto).map(flow => ({ id: flow.id, link: null, target: null }))]
      .map(part => ({ ...part, tooltip: tips.get(part.id) ?? null,
        callbacks: callbacks.filter(callback => callback.id === part.id).map(callback => ({ name: callback.name, args: callback.args ?? null })) })),
  };
}
const sources = createHash('sha256');
const chunks = new URL('node_modules/mermaid13/dist/chunks/', import.meta.url);
for (const name of (await readdir(chunks)).filter(name => name.endsWith('.mjs')).sort()) // 13.0.0 ships no source maps: hash the shipped chunks.
  sources.update(name).update(await readFile(new URL(name, chunks)));
const corpus = JSON.stringify({ schemaVersion: 1, reference: version, sourcesSha256: sources.digest('hex'), cases }, null, 2) + '\n';
const output = new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/interactions.json', import.meta.url);
if (process.argv.includes('--write')) await writeFile(output, corpus);
else if (await readFile(output, 'utf8') !== corpus) throw new Error('Agentflow interaction corpus drift; review before --write.');
console.log(`Agentflow interaction corpus: ${cases.length} cases.`);
