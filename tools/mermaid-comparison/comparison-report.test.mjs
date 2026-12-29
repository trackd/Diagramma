import test from 'node:test';
import assert from 'node:assert/strict';
import {renderEngines,comparisonReport} from './comparison-report.mjs';

test('comparison renders every engine even when Mermaid rejects the source',async()=>{
 const calls=[];
 const results=await renderEngines({v13:async()=>{calls.push('v13');throw new Error('unsupported');},diagramma:async()=>{calls.push('diagramma');return {svg:'<svg>ours</svg>'};}});
 assert.deepEqual(calls.sort(),['diagramma','v13']);
 assert.match(results.v13.error,/unsupported/);
 assert.equal(results.diagramma.svg,'<svg>ours</svg>');
});
test('comparison report keeps both panels, the version label and escaped source and errors',()=>{
 const result={name:'case',source:'<script>bad</script>',diagnostics:'warning',engines:{v13:{svg:'<svg/>',file:'v13.svg',preview:'v13.png',previewData:'data:image/png;base64,AA==',warnings:['missing <icon>']},diagramma:{error:'<rejected>'}}};
 const html=comparisonReport([result],{v13:'13.0.0'},{portable:true,checkedAt:'2026-12-19'});
 assert.equal((html.match(/data-engine=/g)??[]).length,2);
 assert.match(html,/Mermaid 13\.0\.0/);
 assert.doesNotMatch(html,/Mermaid 12/);
 assert.match(html,/&lt;rejected&gt;/);
 assert.match(html,/missing &lt;icon&gt;/);
 assert.match(html,/&lt;script&gt;bad&lt;\/script&gt;/);
 assert.doesNotMatch(html,/<script>bad/);
 assert.match(html,/data:image\/png;base64,AA==/);
 assert.equal((html.match(/data:image\/svg\+xml;base64,/g)??[]).length,1);
});
test('ignored source configuration warnings stay visible beside their renderer in both report forms',()=>{
 const result={name:'configuration',source:'sequenceDiagram',engines:{v13:{svg:'<svg/>',warnings:[{code:'INVALID_DIRECTIVE',message:'Ignored <unquoted> key.'}]},diagramma:{svg:'<svg/>'}}};
 for(const portable of [false,true]){
  const html=comparisonReport([result],{v13:'13.0.0'},{portable});
  const panel=html.match(/<figure data-engine="v13">([\s\S]*?)<\/figure>/)?.[1];
  assert.ok(panel);
  assert.match(panel,/<details open class="warnings">/);
  assert.match(panel,/Renderer warnings \(1\)/);
  assert.match(panel,/INVALID_DIRECTIVE/);
  assert.match(panel,/Ignored &lt;unquoted&gt; key/);
  assert.doesNotMatch(panel,/<unquoted>/);
  assert.equal((html.match(/<details open class="warnings">/g)??[]).length,1);
 }
});
