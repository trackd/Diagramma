import {readFile,writeFile} from 'node:fs/promises';
import mermaid from 'mermaid13';
import {parseAgentflow} from './node_modules/mermaid13/dist/chunks/diagram-agentflow-language.mjs';
import { openBrowser } from './browser.mjs';
const reference=JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json',import.meta.url))).version;
if(reference!=='13.0.0')throw new Error(`Reference version drift: ${reference}`);
const labels={
 bold:'Ready **now**',italic:'Ready *later*',underscore:'Ready _later_',doubleUnderscore:'Ready __now__',
 mixed:'**Ready** and *waiting*',nested:'**bold and *italic* still bold**',triple:'***Both***',
 intraword:'snake_case and a_b_c',literalMath:'2 * 3 and 4 _ 5',unmatched:'left *open and __unfinished',
 code:'Use `snake_case` and `**literal**`',codeBold:'**Use `code` now**',emptyCode:'empty `` span',unmatchedCode:'open `code',
 escape:'escaped \\*literal\\* and **bold**',html:'<b>Bold</b> and <i>Italic</i>',htmlNested:'<strong>Bold <em>both</em></strong>',
 htmlAcrossLines:'<b>First\nsecond</b>',entities:'&lt;b&gt;literal&lt;/b&gt; and **bold**',entityMarks:'&#42;literal&#42; and *italic*',
 lineBreak:'**First**<br/>*second*',whitespace:'  **Bold**   and\t*italic*  ',unicode:'**Café 👩🏽‍💻** and *漢字*',
 codeEntities:'`&amp; **raw**`',htmlPlain:'List<T> and <b>bold</b>',tagCase:'<B>Bold</B> and <EM>Italic</EM>',
 closingOnly:'close</b> still plain',repeatedHtml:'<b>one <b>two</b> three</b>',script:'Before<script>hidden</script>after',
 style:'Before<style>hidden</style>after',markdownLink:'[visible](https://example.test)',strike:'~~visible~~',
 codeAcrossLines:'`first\nsecond`',codeAcrossBr:'`first<br>second`',emphasisAcrossLines:'**first\nsecond**',emphasisAcrossBr:'**first<br>second**',
 encodedBreak:'&lt;br&gt; and **bold**',blankParagraph:'**First**\n\n*Second*',htmlBlankLines:'<b>First\n\nsecond</b>',
 htmlSelfClosing:'<i/>Italic',noCloseScript:'<script>visible **bold**',numericMermaid:'#42;literal#42; and *italic*',
 namedMermaid:'#lt;b#gt;literal#lt;/b#gt; and **bold**',codeHtmlLiteral:'`<b>literal</b>` and **bold**',
 encodedOnly:'&lt;br&gt;',encodedLegacyOnly:'#lt;br#gt;',
 tagAcrossLines:'<b\n>literal</b>',
 brAttribute:"first<br class='x'>second",brSlashSpace:'first<br / >second',brExtraSlash:'first<br//>second',
};
const cases=[];
for(const [id,text] of Object.entries(labels))cases.push({id,source:`agentflow-beta\nA@{label: ${JSON.stringify(text)}, labelType: markdown}`,ast:'n:A'});
cases.push({id:'literal-text',source:'agentflow-beta\nA@{label: "**Literal** and *stars*",labelType: text}',ast:'n:A'});
cases.push({id:'literal-string',source:'agentflow-beta\nA@{label: "**Literal** and *stars*",labelType: string}',ast:'n:A'});
cases.push({id:'literal-html',source:'agentflow-beta\nA@{label: "<b>Bold</b> and *stars*",labelType: string}',ast:'n:A'});
cases.push({id:'literal-text-entity',source:'agentflow-beta\nA@{label: "&lt;br&gt;",labelType: text}',ast:'n:A'});
cases.push({id:'literal-string-entity',source:'agentflow-beta\nA@{label: "&lt;br&gt;",labelType: string}',ast:'n:A'});
cases.push({id:'flow-title',source:'agentflow-beta\nflow work["`**Work** and *review*`"]\nA\nend',ast:'s:work'});
cases.push({id:'collapsed-title',source:'agentflow-beta\nflow work["`**Work** and *review*`"]@{view: collapsed}\nA\nend',ast:'s:work'});
cases.push({id:'edge-label',source:'agentflow-beta\nA -->|"`**Ready** and *waiting*`"| B',ast:'e:A>B'});
cases.push({id:'base-bold',source:'agentflow-beta\nA@{label: "Plain and *italic*"}\nstyle A font-weight:bold',ast:'n:A'});
if(!process.env.CHROME_PATH)throw new Error('Set CHROME_PATH for painted rich-label checks.');
const browser=await openBrowser();
try{
 const page=await browser.newPage();
 for(const entry of cases){
  const parsed=parseAgentflow(entry.source);
  entry.error=parsed.diagnostics.some(item=>item.severity==='error');
  if(entry.error)throw new Error(`Invalid reference source ${entry.id}`);
  mermaid.initialize({startOnLoad:false,agentflow:{wrappingWidth:1000}});
  const result=await mermaid.render('rich-label-reference',entry.source);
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
const output=new URL('../../tests/Diagramma.Tests/Fixtures/Agentflow/rich-labels.json',import.meta.url);
if(process.argv.includes('--write'))await writeFile(output,content);
else if(await readFile(output,'utf8')!==content)throw new Error('Agentflow rich-label corpus drift.');
console.log(`Agentflow rich-label corpus: ${cases.length} cases.`);
