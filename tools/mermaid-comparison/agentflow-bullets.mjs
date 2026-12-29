import {readFile,writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {parseAgentflow} from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
import { openBrowser } from './browser.mjs';
const reference=JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json',import.meta.url))).version;
if(reference!=='13.0.0')throw new Error(`Reference version drift: ${reference}`);
const labels={
  "simple": "- First\n- Second",
  "nested": "- First\n  - Nested\n- Last",
  "commonIndent": "  - First\n    - Nested\n  - Last",
  "stars": "* First\n* Second",
  "mixed": "Intro\n- **Bold** item\n- *Italic* item\nEnding",
  "code": "- Use `code`\n- Then **save**",
  "deep": "- First\n  - Second\n    - Third\n- Last",
  "blank": "- First\n\n- Last",
  "plus": "+ First\n+ Second",
  "empty": "- \n- Filled",
  "literal": "Text - item\nText * item",
  "reset": "  - First\n- New top\n  - Nested",
  "tabs": "- First\n\t- Nested",
  "breaks": "- First<br>- Second",
  "unicode": "- Café 👩🏽‍💻\n  - 漢字"
};
const cases=[];
for(const [id,text] of Object.entries(labels))cases.push({id,source:`agentflow-beta\nA@{label: ${JSON.stringify(text)}, labelType: markdown}`,ast:'n:A'});
if(!process.env.CHROME_PATH)throw new Error('Set CHROME_PATH for painted bullet-label checks.');
const browser=await openBrowser();
try{
 const page=await browser.newPage();
 for(const entry of cases){
  const parsed=parseAgentflow(entry.source);
  entry.error=parsed.diagnostics.some(item=>item.severity==='error');
  if(entry.error)throw new Error(`Invalid reference source ${entry.id}`);
  mermaid.initialize({startOnLoad:false,agentflow:{wrappingWidth:1000}});
  const result=await mermaid.render('bullet-label-reference',entry.source);
  await page.setContent(result.svg);
  entry.runs=await page.evaluate(ast=>{
   const root=[...document.querySelectorAll('[data-ast]')].find(item=>item.getAttribute('data-ast')===ast);
   if(!root)throw new Error(`Missing reference target ${ast}`);
   const text=(root.matches('text')?root:root.querySelector('text'))??(ast.startsWith('e:')?document.querySelector('.edgeLabel text'):null);
   if(!text)throw new Error(`Missing reference text ${ast}`);
   const runs=[];let line=-1;
   const spans=[...text.querySelectorAll('tspan')];
   for(const span of spans.length?spans:[text]){
    if(span.hasAttribute('x'))line++;
    const style=getComputedStyle(span);
    const next={text:span.textContent,bold:Number(style.fontWeight)>=600||style.fontWeight==='bold',italic:style.fontStyle==='italic',mono:/monospace|mono|consolas/i.test(style.fontFamily),line:Math.max(0,line)};
    const previous=runs.at(-1);
    if(previous&&previous.line===next.line&&previous.bold===next.bold&&previous.italic===next.italic&&previous.mono===next.mono)previous.text+=next.text;
    else if(next.text)runs.push(next);
   }
   return runs;
  },entry.ast);
  if(entry.id==='entityMarks')entry.exception={reason:'Decode standard HTML numeric entities once; the pinned preprocessor leaves an extra ampersand.',runs:entry.runs.map(run=>({...run,text:run.text.replaceAll('&*','*')}))};
 }
}finally{await browser.close();}
const content=JSON.stringify({reference,cases},null,2)+'\n';
const output=new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/bullets.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(output,content);
else if(await readFile(output,'utf8')!==content)throw new Error('Agentflow bullet-label corpus drift.');
console.log(`Agentflow bullet-label corpus: ${cases.length} cases.`);
