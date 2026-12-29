// Mermaid blocks in VS Code's Markdown preview, with the packed extension: what its plugin writes, and what its script does with that in Chromium.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { after, afterEach, before, it } from 'node:test';
import { openExtension, startBrowser, until } from './vscode.mjs';

let browser, at;
before(async () => { browser = await startBrowser(); });
afterEach(async () => { await at?.close(); at = null; });
after(() => browser?.close());

/** As much of markdown-it as the plugin touches: code blocks at the margin, and what a renderer without it does. */
function markdownWith(...plugins) {
    const markdown = {
        options: { highlight: text => `<pre>${text}</pre>` },
        renderer: {
            rules: { fence: (tokens, i, options) => options.highlight(tokens[i].content, tokens[i].info) },
            renderAttrs: ({ attrs }) => attrs.map(([name, value]) => ` ${name}="${value}"`).join(''),
        },
        block: { ruler: { before() { } } },
        render(text, uri = 'file:///work/notes.md') {
            const tokens = [], env = { currentDocument: uri }, { rules } = markdown.renderer;
            for (const { 1: info, 2: content, index } of text.matchAll(/^```(.*)\n([^]*?)^```$/gm)) {
                const line = text.slice(0, index).split('\n').length - 1;
                tokens.push({ type: 'fence', info, content, map: [line, 0], attrs: [['data-line', String(line)], ['class', 'code-line']] });
            }
            return tokens.map((_, i) => rules.fence(tokens, i, markdown.options, env, markdown.renderer)).join('');
        },
    };
    for (const plugin of plugins) plugin(markdown);
    return markdown;
}
const fences = (...sources) => sources.map(source => `\`\`\`mermaid\n${source}\n\`\`\`\n`).join('\n');
const idsOf = html => [...html.matchAll(/<div id="([^"]+)"/g)].map(([, id]) => id);
const pageBlocks = html => html.split(/(?=<div id=)/);
const refreshes = () => at.opened.filter(([name]) => name === 'markdown.preview.refresh').length;

it('draws every block at once, by itself in any order of extensions, with ids of its own', async () => {
    at = await openExtension();
    const ours = at.exports.extendMarkdownIt, theirs = ({ options }) => { const { highlight } = options; options.highlight = (text, info) => info === 'mermaid' ? '<pre class="mermaid"></pre>' : highlight(text, info); };
    const text = `${fences('flowchart LR\n  a[One] --> b[Two]', 'flowchart LR\n  a[One] --> b[Two]')}\n\`\`\`js\n1\n\`\`\`\n`;
    const html = markdownWith(theirs, ours).render(text);
    assert.equal(markdownWith(ours, theirs).render(text), html);
    assert.equal(html.match(/<svg /g).length, 2);
    assert.match(html, /<pre>1\n<\/pre>$/);
    assert.doesNotMatch(html, /class="mermaid"/);
    assert.match(html, /<div id="[^"]+" data-line="0" class="diagramma-block code-line"/);
    const ids = [...html.matchAll(/\sid="([^"]+)"/g)].map(([, id]) => id);
    assert.equal(new Set(ids).size, ids.length);
    for (const [, id] of html.matchAll(/url\(#([^)]+)\)/g)) assert.ok(ids.includes(id), id);
    assert.equal(refreshes(), 0);

    at.set('diagramma.markdown.enabled', false);
    assert.equal(refreshes(), 1);
    for (const plugins of [[theirs, ours], [ours, theirs]]) assert.match(markdownWith(...plugins).render(text), /class="mermaid"[^]*class="mermaid"/);
});

it('keeps the last good drawing and the element of a block while it is typed', async () => {
    at = await openExtension();
    const markdown = markdownWith(at.exports.extendMarkdownIt), first = 'flowchart LR\n  a[One] --> b[Two]', second = 'flowchart LR\n  c[Three]';
    const ids = idsOf(markdown.render(fences(first, second)));
    const [broken, next] = pageBlocks(markdown.render(fences(`${first}\n  b[open --> c`, second)));
    assert.match(broken, /One[^]*class="diagramma-mistake">Line 4: /);
    assert.doesNotMatch(next, /mistake/);
    // A block that comes before the others leaves them what they were.
    const html = markdown.render(fences('info', `${first}\n  b[open --> c`, second));
    assert.deepEqual(idsOf(html).slice(1), ids);
    assert.match(pageBlocks(html)[1], /One[^]*Line 8: /);
    // Without a drawing to keep there is the text.
    assert.match(markdown.render(fences('flowchart LR\n  a[<b>'), 'file:///work/other.md'), /<pre><code>flowchart LR\n  a\[&lt;b&gt;<\/code><\/pre><p slot="mistake"/);
    assert.equal(refreshes(), 0);
});

it('follows the colours and the settings', async () => {
    at = await openExtension({ dark: true });
    const markdown = markdownWith(at.exports.extendMarkdownIt), text = fences('flowchart LR\n  a --> b'), dark = markdown.render(text);
    at.vscode.window.activeColorTheme.kind = 4;
    at.events.theme.fire();
    const light = markdown.render(text);
    assert.notEqual(light, dark);
    assert.match(light, /data-size="fit" data-click="true"/);
    at.set('diagramma.markdown.theme', 'dark');
    assert.equal(markdown.render(text), dark);
    at.set('diagramma.markdown.defaultSize', 'natural');
    at.set('diagramma.markdown.clickToOpen', false);
    assert.match(markdown.render(text), /data-size="natural" data-click="false"/);
    assert.equal(refreshes(), 4);
});

it('goes on when the engine takes too long, and refreshes once when it is there', async () => {
    at = await openExtension();
    // An engine that has not started yet, and is asked not to be waited for.
    const { MarkdownDrawings } = at.require('markdown.cjs'), { Engine } = at.require('engine.cjs');
    const engine = new Engine(path.join(at.folder, 'media/engine-worker.mjs'));
    let refreshed = 0;
    try {
        const drawings = new MarkdownDrawings({ renderNow: (source, settings, _, late) => engine.renderNow(source, settings, 0, late) }, () => ({ enabled: true, theme: 'mermaid13', size: 'fit', click: true }), () => { refreshed++; });
        const markdown = markdownWith(markdown => drawings.extend(markdown)), text = fences('pie\n"a" : 1', 'info');
        assert.doesNotMatch(markdown.render(text), /<svg/);
        await until(() => refreshed, 'The refresh');
        assert.equal(markdown.render(text).match(/<svg /g).length, 2);
        assert.equal(refreshed, 1);
    } finally { engine.dispose(); }
});

it('shows a drawing over its block in the text, with links', async () => {
    at = await openExtension();
    const document = at.open('notes.md', 'Text\n\n> ```mermaid\n> flowchart LR\n>   a --> b\n> ```\n'), hover = line => at.hovers[0].provideHover(document, { line, character: 0 }, {});
    const { contents, range } = await hover(4);
    assert.deepEqual([range.start.line, range.end.line], [2, 5]);
    const [, data] = /data:image\/svg\+xml;base64,([^|]+)\|width=\d+,height=\d+\)/.exec(contents.value);
    assert.match(Buffer.from(data, 'base64').toString(), /^<svg /);
    const [, args] = /command:diagramma\.preview\?([^)]+)/.exec(contents.value);
    await at.run('preview', ...JSON.parse(decodeURIComponent(args)));
    assert.equal(at.panels.length, 1);
    assert.equal(await hover(0), null);
    at.set('diagramma.markdown.hover', false);
    assert.equal(await hover(4), null);
});

it('opens and changes one block in the designer, and stays with it', async () => {
    at = await openExtension();
    const before = '```mermaid\npie\n```\n\n> ```mermaid\n> flowchart LR\n>   a --> b\n> ```\n', document = at.open('notes.md', before);
    // What the menu on a drawing gives.
    await at.run('openDesigner', { webviewSection: 'diagramma', diagrammaUri: document.uri.toString(), diagrammaLine: 4 });
    assert.equal(at.opened.at(-1)[2], 'diagramma.blockDesigner');
    // VS Code makes the panel while it opens.
    const panel = at.panel('diagramma.blockDesigner', 'notes'), last = kind => panel.sent.findLast(message => message.kind === kind);
    at.vscode.commands.executeCommand = async () => at.customEditors.get('diagramma.blockDesigner').resolveCustomTextEditor(document, panel);
    await at.run('openDesigner', document.uri, 4);
    panel.receive({ kind: 'ready' });
    await until(() => last('document'));
    assert.deepEqual([last('document').text, last('document').name], ['flowchart LR\n  a --> b', 'notes-2']);

    const edit = async (from, to, text) => { const { length } = panel.sent; panel.receive({ kind: 'edit', version: document.version, from, to, text }); return until(() => panel.sent[length]); };
    assert.equal((await edit({ line: 1, character: 9 }, { line: 1, character: 9 }, '\n  b --> c')).kind, 'accepted');
    assert.equal(document.getText(), before.replace('a --> b\n', 'a --> b\n>   b --> c\n'));
    // A fence in the text would end the block.
    assert.equal((await edit({ line: 0, character: 0 }, { line: 0, character: 0 }, '```\n')).kind, 'rejected');

    // The block above goes, then this one too.
    at.write(document, document.getText().slice(document.getText().indexOf('>')));
    await until(() => last('document').name === 'notes');
    assert.equal(last('document').text, 'flowchart LR\n  a --> b\n  b --> c');
    at.write(document, 'Nothing\n');
    await until(() => last('document').readOnly);
    assert.equal(last('document').text, '');
});

/** The preview's page under the policy of VS Code's own, whose strict one allows files of extensions, their styles and no more. */
async function openPreview(text, { width = 700 } = {}) {
    const markdown = markdownWith(at.exports.extendMarkdownIt), context = await browser.newContext({ viewport: { width, height: 600 } }), page = await context.newPage();
    at.panels.push({ page });
    page.setDefaultTimeout(10_000);
    page.on('pageerror', error => at.wrong.push(error.message));
    page.on('console', message => { if (message.type() === 'error') at.wrong.push(message.text()); });
    const host = 'https://files.webview.test', html = `<!doctype html><meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'self' ${host} data:; script-src 'nonce-n' ${host}; style-src 'self' ${host} 'unsafe-inline'; font-src ${host}">
<body class="vscode-body vscode-light"><link rel="stylesheet" href="${host}/media/markdown-preview.css"><div class="markdown-body">${markdown.render(text)}<p style="height:1500px">End</p></div>
<script async nonce="n" src="${host}/media/markdown-preview.js"></script></body>`;
    await page.route('**/*', async route => {
        const url = new URL(route.request().url()), types = { '.js': 'text/javascript', '.mjs': 'text/javascript', '.css': 'text/css' };
        if (url.origin !== host) return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html });
        return route.fulfill({ body: await readFile(path.join(at.folder, url.pathname)), contentType: types[path.extname(url.pathname)], headers: { 'access-control-allow-origin': '*' } });
    });
    await page.goto('https://preview.webview.test/');
    await page.waitForFunction(() => [...document.querySelectorAll('.diagramma-block')].every(block => block.shadowRoot));
    /** Another text, put in as VS Code does: the elements with the same id stay. */
    page.retype = text => page.evaluate(html => {
        const made = document.createElement('div');
        made.innerHTML = html;
        for (const block of made.querySelectorAll('.diagramma-block')) document.getElementById(block.id)?.replaceChildren(...block.childNodes);
        dispatchEvent(new CustomEvent('vscode.markdown.updateContent'));
    }, markdown.render(text));
    return page;
}
const widthOf = page => page.locator('.diagramma-block > svg').first().evaluate(svg => Math.round(svg.getBoundingClientRect().width));
const large = page => page.evaluate(() => {
    const dialog = [...document.body.children].map(element => element.shadowRoot?.querySelector('dialog')).find(Boolean), holder = dialog?.querySelector('.drawing-holder').shadowRoot;
    return dialog?.open ? { zoom: dialog.querySelector('.bar span').textContent, text: holder.querySelector('text').textContent.trim() } : null;
});

it('has buttons on a drawing, and a size that lasts while the text changes and the page loads anew', async () => {
    at = await openExtension();
    const text = fences('flowchart LR\n  a[One] --> b[Two]'), page = await openPreview(text), bar = page.locator('.diagramma-block .bar'), button = name => bar.getByRole('button', { name });
    assert.equal(await bar.evaluate(bar => getComputedStyle(bar).opacity), '0');
    await page.locator('.diagramma-block').hover();
    await until(async () => await bar.evaluate(bar => getComputedStyle(bar).opacity) === '1', 'The buttons');
    const natural = await widthOf(page);
    await button('Larger').click();
    assert.equal(await widthOf(page), Math.round(natural * 1.25));
    await page.retype(text.replace('Two', 'Six'));
    assert.match(await page.locator('.diagramma-block > svg').textContent(), /Six/);
    const larger = await widthOf(page);
    await page.reload();
    await page.waitForFunction(() => document.querySelector('.diagramma-block').shadowRoot);
    assert.equal(await widthOf(page), larger);
    await button('Fit to width').click();
    assert.equal(await widthOf(page), natural);
    // VS Code makes its own menu of the event, and of what stands at the element.
    await page.evaluate(() => addEventListener('contextmenu', event => { window.menu = event.target.dataset.vscodeContext; }));
    await button('Designer, copy and export').click();
    assert.deepEqual(JSON.parse(await page.evaluate(() => window.menu)), { webviewSection: 'diagramma', diagrammaUri: 'file:///work/notes.md', diagrammaLine: 0, preventDefaultContextMenuItems: true });
});

it('opens a drawing large by mouse and keys, goes to the next, and gives the focus back', async () => {
    at = await openExtension();
    const page = await openPreview(fences('flowchart LR\n  a[One] --> b[Two]', 'flowchart LR\n  c[Three]')), stage = page.locator('.diagramma-block .stage').first();
    await page.locator('.diagramma-block > svg').first().click();
    await until(async () => (await large(page))?.text === 'One', 'The large view');
    await page.keyboard.press('PageDown');
    assert.equal((await large(page)).text, 'Three');
    await page.keyboard.press('PageDown');
    await page.keyboard.press('PageUp');
    assert.equal((await large(page)).text, 'One');
    await page.keyboard.press('1');
    assert.equal((await large(page)).zoom, '100 %');
    await page.mouse.move(350, 300);
    await page.mouse.wheel(0, -200);
    await until(async () => parseInt((await large(page)).zoom, 10) > 100, 'The zoom');
    // The text changes below: the large one shows it, at the same zoom.
    const { zoom } = await large(page);
    await page.retype(fences('flowchart LR\n  a[New] --> b[Two]', 'flowchart LR\n  c[Three]'));
    assert.deepEqual(await large(page), { zoom, text: 'New' });
    await page.keyboard.press('Escape');
    assert.equal(await large(page), null);
    await stage.focus();
    await page.keyboard.press('Enter');
    assert.ok(await large(page));
    // Beside the drawing.
    await page.mouse.click(350, 580);
    assert.equal(await large(page), null);
    assert.ok(await stage.evaluate(stage => stage.getRootNode().activeElement === stage));
    assert.equal(at.panels.length, 1);
});

it('opens a drawing larger than it is on the page, at the place of the click', async () => {
    at = await openExtension();
    const chain = Array.from({ length: 14 }, (_, i) => `s${i}[Step number ${i}]`).join(' --> ');
    const page = await openPreview(fences(`flowchart LR\n  ${chain}`, 'flowchart LR\n  a[One]')), svg = page.locator('.diagramma-block > svg');
    // The scale on the page, the scale in the large view, and what lies behind each side of the pane.
    const state = () => page.evaluate(() => {
        const outer = [...document.body.children].find(node => node.shadowRoot?.querySelector('dialog')), pane = outer.shadowRoot.querySelector('.pane');
        const drawing = pane.querySelector('.drawing-holder').shadowRoot.querySelector('svg').getBoundingClientRect(), room = pane.getBoundingClientRect();
        return { width: drawing.width, left: room.left - drawing.left, right: drawing.right - room.right, room: room.width, shades: ['left', 'right'].map(side => pane.style.getPropertyValue(`--${side}`)) };
    });
    const wide = await svg.first().boundingBox();
    await svg.first().click({ position: { x: wide.width / 2, y: wide.height / 2 } });
    await until(() => large(page), 'The large view');
    let now = await state();
    assert.ok(parseInt((await large(page)).zoom, 10) >= 100 && now.width >= 1.5 * wide.width);
    assert.ok(Math.abs(now.left - now.right) < 4, `The middle that was clicked: ${JSON.stringify(now)}`);
    assert.deepEqual(now.shades, ['18px', '18px']);
    // The arrow keys go to the end and no further.
    for (let i = 0; i < 40; i++) await page.keyboard.press('ArrowRight');
    now = await state();
    assert.ok(now.right <= 0 && now.right > -10);
    assert.deepEqual(now.shades, ['18px', '0']);
    // A small one grows to three times at most; the whole of a large one is a key away.
    const small = await svg.nth(1).boundingBox();
    await page.keyboard.press('PageDown');
    now = await state();
    assert.ok(now.width >= 1.5 * small.width && now.left <= 0 && now.right <= 0);
    await page.keyboard.press('PageUp');
    // By keyboard it opens at the start.
    now = await state();
    assert.ok(now.left <= 0 && now.left > -10 && now.right > 0);
    await page.keyboard.press('0');
    now = await state();
    assert.ok(now.left <= 0 && now.right <= 0);
});
