import {readFile,writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {parseAgentflow} from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
import { openBrowser } from './browser.mjs';
const reference=JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json',import.meta.url))).version;
if(reference!=='13.0.0')throw new Error(`Reference version drift: ${reference}`);
const cases=[
  {
    "id": "cjk-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**漢字漢字漢字漢字**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "cjk-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**漢字漢字漢字漢字**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "cjk-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**漢字漢字漢字漢字**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "japanese-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**「東京」、京都。大阪！**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "japanese-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**「東京」、京都。大阪！**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "japanese-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**「東京」、京都。大阪！**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "mixed-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**Order漢字漢字** *ready漢字*\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "mixed-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**Order漢字漢字** *ready漢字*\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "mixed-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**Order漢字漢字** *ready漢字*\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "hyphen-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**request-response-status**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "hyphen-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**request-response-status**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "hyphen-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**request-response-status**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "zeroWidth-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**alpha​beta​gamma**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "zeroWidth-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**alpha​beta​gamma**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "zeroWidth-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**alpha​beta​gamma**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "softHyphen-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**co­operate**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "softHyphen-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**co­operate**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "softHyphen-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**co­operate**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "multipleSoft-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**inter­oper­ability**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "multipleSoft-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**inter­oper­ability**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "multipleSoft-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**inter­oper­ability**\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "emoji-40",
    "width": 40,
    "source": "agentflow-beta\nA@{label: \"**👩🏽‍💻👩🏽‍💻** and *done*\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "emoji-80",
    "width": 80,
    "source": "agentflow-beta\nA@{label: \"**👩🏽‍💻👩🏽‍💻** and *done*\", labelType: markdown}",
    "ast": "n:A"
  },
  {
    "id": "emoji-160",
    "width": 160,
    "source": "agentflow-beta\nA@{label: \"**👩🏽‍💻👩🏽‍💻** and *done*\", labelType: markdown}",
    "ast": "n:A"
  }
];
if(!process.env.CHROME_PATH)throw new Error('Set CHROME_PATH for painted label-wrap checks.');
const browser=await openBrowser();
try{
 const page=await browser.newPage();
 for(const entry of cases){
  const parsed=parseAgentflow(entry.source);
  entry.error=parsed.diagnostics.some(item=>item.severity==='error');
  if(entry.error)throw new Error(`Invalid reference source ${entry.id}`);
  mermaid.initialize({startOnLoad:false,agentflow:{wrappingWidth:entry.width}});
  const result=await mermaid.render('label-wrap-reference',entry.source);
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
const output=new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/label-wraps.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(output,content);
else if(await readFile(output,'utf8')!==content)throw new Error('Agentflow label-wrap corpus drift.');
console.log(`Agentflow label-wrap corpus: ${cases.length} cases.`);
