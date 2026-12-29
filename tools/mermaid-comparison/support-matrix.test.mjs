import {test} from 'node:test';
import {strict as assert} from 'node:assert';
import {readFile} from 'node:fs/promises';
import {generate,matrixPath,render} from './support-matrix.mjs';

test('docs/internal/support-matrix.md is exactly what its inputs generate',async()=>{
 // Edit the inputs (coverage, baselines, rulings, deliberate-differences.json), then run node support-matrix.mjs --write.
 assert.equal(await readFile(matrixPath,'utf8'),await generate());
});

test('deliberate-difference sections are tables after the meaning rulings',()=>{
 const matrix={reference:{tag:'mermaid@13.0.0',commit:'0123456789abcdef'},modules:[],features:[]};
 const text=render(matrix,{cases:[]},{mismatches:[]},{cases:[],deliberate:[]},
  {sections:[{title:'Some path',rows:[{output:'out',ruling:'a | b\n c',mermaid:'m'}]}]});
 assert.ok(text.endsWith('## Deliberate differences\n\nKnown meaning differences (`mermaid13-meaning-differences.json`) kept on purpose, because doing what\n'
  +'Mermaid 13 does would change what the author wrote. All 0 known differences are ruled here.\n\n'
  +'| Type | Cases | Ruling | First case |\n|---|--:|---|---|\n\nSome path:\n\n| Output | Ruling | Mermaid 13 |\n|---|---|---|\n| out | a \\| b c | m |\n'));
});
