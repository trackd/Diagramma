// Opening what others made: files with diagrams, and links of Mermaid Live.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { after, before, test } from 'node:test';
import { deflateSync, inflateSync } from 'node:zlib';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); }, { timeout: 600_000 });
after(() => site?.stop());
const it = (name, work, options = {}) => test(name, { timeout: 25_000, ...options }, work);
const flow = 'flowchart LR\n  a[Alpha] --> b[Beta]\n';
const file = (name, text) => ({ name, mimeType: 'text/plain', buffer: Buffer.isBuffer(text) ? text : Buffer.from(text) });
const notes = `# Plans\n\n## The way in\n\n\`\`\`mermaid\n${flow}\`\`\`\n\n\`\`\`js\n// \`\`\`mermaid\n\`\`\`\n\n## Shares ##\n> ~~~ mermaid\n> pie\n>   "Cats" : 3\n> ~~~\n\n- ::: mermaid\n  mindmap\n    Root\n  :::\n`;

async function choose(page, ...files) {
    const [chooser] = await Promise.all([page.waitForEvent('filechooser'), page.click('#open')]);
    await chooser.setFiles(files);
}
/** Drops files on the editor, as the browser tells it. */
const drop = (page, files) => page.evaluate(files => {
    const data = new DataTransfer();
    for (const { name, text } of files) data.items.add(new File([text], name));
    const target = document.querySelector('diagramma-editor').shadowRoot.getElementById('source'), told = [];
    for (const type of ['dragenter', 'dragover', 'drop']) {
        const event = new DragEvent(type, { bubbles: true, composed: true, cancelable: true, dataTransfer: data });
        told.push(!target.dispatchEvent(event), !document.querySelector('diagramma-editor').shadowRoot.getElementById('drop-here').hidden);
    }
    return told;
}, files);
const toast = page => page.waitForFunction(() => { const node = inside.getElementById('toast'); return !node.hidden && node.textContent; }).then(handle => handle.jsonValue());
const nameIs = (page, name) => page.waitForFunction(name => document.getElementById('draft-name').textContent === name, name);

it('a file opens as a diagram of its own', async () => {
    const at = await site.open({ source: 'pie\n  "Mine" : 1\n' }), { page } = at;
    await choose(page, file('plan.mmd', flow.replaceAll('\n', '\r\n')));
    await nameIs(page, 'plan');
    await at.drawn();
    assert.equal(await at.source(), flow);
    await at.at('Beta');
    // What was there is still among the drafts, and the same file again makes no second one.
    await choose(page, file('plan.mmd', flow));
    await at.drawn();
    await page.click('#drafts');
    assert.equal(await page.locator('.draft-row').count(), 2);
    // Windows PowerShell writes UTF-16.
    await page.keyboard.press('Escape');
    await choose(page, file('wide.txt', Buffer.from('\uFEFFpie\n"Käse" : 2\n', 'utf16le')));
    await nameIs(page, 'wide');
    assert.equal(await at.source(), 'pie\n"Käse" : 2\n');
    await at.close();
});

it('a Markdown file with several diagrams gives a list', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await choose(page, file('notes.md', notes));
    await page.waitForSelector('.open-list');
    assert.deepEqual(await page.locator('.open-list .menu-item').allInnerTexts().then(all => all.map(text => text.replace(/\s+/g, ' '))),
        ['The way in flowchart, line 5', 'Shares pie, line 15', 'Shares mindmap, line 20']);
    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('Enter');
    await nameIs(page, 'Shares');
    await at.drawn();
    assert.equal(await at.source(), 'pie\n  "Cats" : 3');
    // Escape leaves everything as it was.
    await choose(page, file('notes.md', notes));
    await page.waitForSelector('.open-list');
    await page.keyboard.press('Escape');
    assert.equal(await at.source(), 'pie\n  "Cats" : 3');
    await at.close();
});

it('files are dropped on the editor', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    assert.deepEqual(await drop(page, [{ name: 'one.md', text: '```mermaid\npie\n"A" : 1\n```' }]), [true, true, true, true, true, false]);
    await nameIs(page, 'one');
    assert.equal(await at.source(), 'pie\n"A" : 1');
    await drop(page, [{ name: 'a.mmd', text: 'pie\n"B" : 1' }, { name: 'b.mermaid', text: 'pie\n"C" : 1' }]);
    assert.match(await page.locator('.open-list').innerText(), /2 diagrams[\s\S]*pie, a[\s\S]*pie, b/);
    await at.close();
});

it('what cannot be opened is said, and changes nothing', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    for (const [wrong, says] of [
        [file('picture.gif', 'x'), /can’t be opened here: choose a \.mmd/],
        [file('picture.png', 'x'), /“picture\.png” holds no Mermaid text\. Only pictures saved with “Keep the Mermaid text in the picture”/],
        [file('other.svg', '<svg xmlns="http://www.w3.org/2000/svg"><text>flowchart LR</text></svg>'), /holds no Mermaid text/],
        [file('huge.png', Buffer.alloc(5_000_001)), /too large/],
        [file('raw.txt', Buffer.from([0xC3, 0x28, 0, 1])), /can’t be read as text/],
        [file('empty.mmd', ' \n'), /empty/],
        [file('words.md', '# No diagram\n```js\n1\n```'), /has no Mermaid diagram/],
        [file('long.mmd', `flowchart LR\n${'%% x\n'.repeat(12_000)}`), /has 60,013 characters. A diagram can have up to 50,000/],
        [file('huge.md', Buffer.alloc(5_000_001, 32)), /too large: a file can have up to 5 MB/],
    ]) {
        await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
        await choose(page, wrong);
        assert.match(await toast(page), says);
        assert.equal(await at.source(), flow);
    }
    await at.close();
});

const secret = `%% for our eyes: <b> & ]]> 🧀\n${flow}`;
async function saved(page, kind) {
    await page.locator('#export-kinds').getByRole('tab', { name: kind, exact: false }).first().click();
    await page.waitForSelector('#export-panel .preview:not([aria-busy]) img');
    const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: `Save ${kind}` }).click()]);
    return { name: download.suggestedFilename(), mimeType: '', buffer: await readFile(await download.path()) };
}

it('a saved picture holds its diagram and opens again, unless the reader says no', async () => {
    const at = await site.open({ source: secret }), { page } = at, box = page.getByRole('checkbox', { name: 'Keep the Mermaid text in the picture' });
    await page.keyboard.press('Control+e');
    const kept = [];
    for (const kind of ['SVG', 'PNG']) {
        kept.push(await saved(page, kind));
        assert.equal(await box.isChecked(), true);
        assert.match(await page.locator('.keeping').innerText(), /can read the text, comments included/);
    }
    // The choice holds for the other kind too, and when the window opens again.
    await box.uncheck();
    const bare = [await saved(page, 'PNG')];
    await page.keyboard.press('Escape');
    await page.keyboard.press('Control+e');
    bare.push(await saved(page, 'SVG'));
    assert.equal(await box.isChecked(), false);
    await page.keyboard.press('Escape');
    assert.ok(kept[0].buffer.includes('for our eyes') && !bare[1].buffer.includes('for our eyes') && kept[1].buffer.length > bare[0].buffer.length);
    for (const picture of kept) {
        await page.fill('#source', 'pie\n"A" : 1');
        await choose(page, { ...picture, name: `again-${picture.name}` });
        await page.waitForFunction(text => inside.getElementById('source').value === text, secret);
        await at.drawn();
    }
    for (const picture of bare) {
        await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
        await choose(page, picture);
        assert.match(await toast(page), /holds no Mermaid text/);
        assert.equal(await at.source(), secret);
    }
    await at.close();
});

it('a copied SVG opens where it is pasted; a copied PNG has lost its text on the way', async () => {
    const at = await site.open({ source: secret, permissions: ['clipboard-read', 'clipboard-write'] }), { page } = at;
    await page.keyboard.press('Control+e');
    await page.waitForSelector('#export-panel .preview:not([aria-busy]) img');
    await page.getByRole('button', { name: 'Copy the markup' }).click();
    assert.match(await toast(page), /SVG copied/);
    await page.keyboard.press('Escape');
    await page.fill('#source', 'pie\n"A" : 1');
    await page.focus('#source');
    await page.keyboard.press('Control+v');
    await page.waitForFunction(text => inside.getElementById('source').value === text, secret);
    await page.keyboard.press('Control+e');
    await page.locator('#export-png').click();
    await page.waitForSelector('#export-panel .preview:not([aria-busy]) img');
    await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
    await page.getByRole('button', { name: 'Copy the picture' }).click();
    assert.match(await toast(page), /Picture copied/);
    // Chromium writes the picture anew. When this fails, it no longer does: then the line under the box and the guide can go.
    assert.equal(await page.evaluate(async () => {
        const [item] = await navigator.clipboard.read();
        return new TextDecoder('latin1').decode(await (await item.getType('image/png')).arrayBuffer()).includes('iTXt');
    }), false);
    await page.keyboard.press('Escape');
    await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
    await page.focus('#source');
    await page.keyboard.press('Control+v');
    assert.match(await toast(page), /holds no Mermaid text/);
    assert.equal(await at.source(), secret);
    await at.close();
});

it('blocks are found as the extension for VS Code finds them', async () => {
    const at = await site.open(), { markdownDiagrams } = createRequire(import.meta.url)('../../Diagramma.VSCode/diagrams.cjs');
    const text = `${notes}\n1. ~~~~{.mermaid}\n   a\n   ~~~\n     b\n   ~~~~\n\n\`\`\`mermaid-js\nno\n\`\`\`\n::: note\n\`\`\`Mermaid title\nin a note\n\`\`\`\n:::\n> \`\`\`mermaid\n> open\nout\n\`\`\`mermaid\nto the end`;
    const ours = await at.page.evaluate(async text => (await import('./element/open.mjs')).markdownDiagrams(text).map(d => d.value), text);
    const theirs = markdownDiagrams(text);
    assert.equal(ours.length, 7);
    assert.deepEqual(ours, theirs.map(d => d.source));
    await at.close();
});

it('on another page the element says what was opened, and otherwise opens it itself', async () => {
    const at = await site.embed('<diagramma-editor id="one" value="pie&#10;&quot;A&quot; : 1"></diagramma-editor><diagramma-editor id="two" readonly></diagramma-editor><diagramma-editor id="three" panels="code designer"></diagramma-editor>'), { page } = at;
    const seen = await page.evaluate(async () => {
        const [one, two, three] = ['one', 'two', 'three'].map(id => document.getElementById(id)), told = [], file = new File(['pie\n"B" : 2'], 'b.mmd');
        one.addEventListener('open', event => { told.push(event.detail); if (told.length === 2) event.preventDefault(); });
        const opened = await one.open(file), now = one.value;
        one.undo();
        const undone = one.value;
        await one.open(file);
        return { opened, now, undone, kept: one.value, told, buttons: [one, two, three].map(editor => editor.shadowRoot.getElementById('open').hidden) };
    });
    assert.deepEqual(seen, { opened: true, now: 'pie\n"B" : 2', undone: 'pie\n"A" : 1', kept: 'pie\n"A" : 1', told: Array(2).fill({ name: 'b', value: 'pie\n"B" : 2', leftOut: [] }), buttons: [false, true, true] });
    await at.close();
});

const pako = state => `pako:${deflateSync(typeof state === 'string' ? state : JSON.stringify(state)).toString('base64url')}`;
const base64 = state => `base64:${Buffer.from(JSON.stringify(state)).toString('base64url')}`;
/** Pastes in the code, or on what has the focus there. */
const paste = (page, text, id = 'source') => page.evaluate(([text, id]) => {
    const data = new DataTransfer();
    data.setData('text/plain', text);
    return !inside.getElementById(id).dispatchEvent(new ClipboardEvent('paste', { bubbles: true, composed: true, cancelable: true, clipboardData: data }));
}, [text, id]);

it('a Mermaid Live link opens from the address, with its settings', async () => {
    const at = await site.open({ hash: `#${pako({ code: flow, mermaid: '{\n  "theme": "forest",\n  "flowchart": {"curve": "step"}\n}', autoSync: true })}` }), { page } = at;
    await nameIs(page, 'From Mermaid Live');
    assert.equal(await at.source(), `---\nconfig:\n  theme: forest\n  flowchart:\n    curve: step\n---\n${flow}`);
    await at.at('Beta');
    assert.equal(new URL(page.url()).hash, '');
    // Another one while the page is open; an older link has the settings as an object.
    await page.evaluate(hash => { location.hash = hash; }, base64({ code: 'pie\n"Käse" : 1', mermaid: { theme: 'dark' } }));
    await page.waitForFunction(() => inside.getElementById('source').value.includes('Käse'));
    assert.equal(await at.source(), '---\nconfig:\n  theme: dark\n---\npie\n"Käse" : 1');
    await at.close();
});

it('a pasted Mermaid Live link opens its diagram, and other text is pasted', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    assert.equal(await paste(page, 'see https://mermaid.live/edit#pako:eNo'), false);
    assert.equal(await paste(page, 'https://example.org/#other'), false);
    assert.equal(await paste(page, ` https://mermaid.live/edit#${pako({ code: 'pie\n"One" : 1' })}\n`), true);
    await page.waitForFunction(() => inside.getElementById('source').value === 'pie\n"One" : 1');
    assert.equal(await paste(page, `https://mermaid.ink/img/${pako({ code: 'pie\n"Two" : 1' })}?type=png`, 'stage'), true);
    await page.waitForFunction(() => inside.getElementById('source').value === 'pie\n"Two" : 1');
    await at.close();
});

it('Mermaid pasted on the drawing opens, and in the code it is text but where a whole diagram can only be meant', async () => {
    const at = await site.open({ asNew: true }), { page } = at, value = () => page.evaluate(() => document.querySelector('diagramma-editor').value);
    const isPasted = text => page.waitForFunction(text => document.querySelector('diagramma-editor').value === text, text);
    // A new reader: the focus is nowhere, and the code is hidden.
    await page.evaluate(text => {
        const data = new DataTransfer();
        data.setData('text/plain', text);
        document.body.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, composed: true, cancelable: true, clipboardData: data }));
    }, flow);
    await isPasted(flow);
    await nameIs(page, 'Pasted diagram');
    // A block as people copy it from a README, front matter and all.
    assert.equal(await paste(page, `\`\`\`mermaid\n---\ntitle: T\n---\npie\n"A" : 1\n\`\`\`\n`, 'stage'), true);
    await isPasted('---\ntitle: T\n---\npie\n"A" : 1');
    // A page of notes with several asks which one.
    await paste(page, notes, 'stage');
    await page.waitForSelector('.open-list');
    await page.keyboard.press('Escape');
    // What is no diagram changes nothing, and says so.
    const old = await value();
    assert.equal(await paste(page, 'Dear all, the graph is late.', 'stage'), true);
    assert.match(await toast(page), /no Mermaid diagram/);
    assert.equal(await value(), old);
    // An empty diagram: the link shows the code, and a whole diagram there takes the first line's place.
    await page.click('#new');
    await page.locator('#empty').getByRole('button', { name: 'Or write or paste Mermaid text' }).click();
    assert.equal(await page.locator('#source').evaluate(node => node.getRootNode().activeElement === node), true);
    assert.equal(await paste(page, 'A --> B'), false);
    assert.equal(await paste(page, flow), true);
    await isPasted(flow);
    await at.drawn();
    // With a diagram there, its text is pasted as text; a block over all of it is put in without its fences.
    assert.equal(await paste(page, 'pie\n"A" : 1'), false);
    await page.focus('#source');
    await page.keyboard.press('Control+a');
    assert.equal(await paste(page, '```mermaid\npie\n"A" : 1\n```'), true);
    await isPasted('pie\n"A" : 1');
    await at.close();
});

it('a hostile Mermaid Live link sets only what Mermaid takes, and says what it left out', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    const bad = '{"code":"pie\\n\\"A\\" : 1","rough":true,"__proto__":{"polluted":1},"mermaid":"{\\"securityLevel\\":\\"loose\\",\\"__proto__\\":{\\"polluted\\":1},\\"constructor\\":{\\"prototype\\":{\\"polluted\\":1}},\\"<img src=x onerror=alert(1)>\\":1,\\"theme\\":\\"dark\\"}"}';
    await paste(page, `#${pako(bad)}`);
    const said = await toast(page);
    for (const name of ['securityLevel', '__proto__.polluted', 'constructor.prototype.polluted', '<img src=x onerror=alert(1)>', 'hand-drawn']) assert.ok(said.includes(name), `${name}: ${said}`);
    assert.equal(await at.source(), '---\nconfig:\n  theme: dark\n---\npie\n"A" : 1');
    assert.deepEqual(await page.evaluate(() => [({}).polluted, inside.querySelector('#toast img')]), [undefined, null]);
    for (const [link, says] of [
        [pako(`{"code":"pie","x":"${'a'.repeat(3_000_000)}"}`), /damaged|too large/], [pako({ code: 'x'.repeat(50_001) }), /up to 50,000/], [pako({ code: 1 }), /damaged/], [pako('null'), /damaged/],
        [pako('['.repeat(1_000_000)), /damaged/], ['pako:AAAA', /damaged/], ['base64:A', /damaged/], [pako({ code: '' }), /empty/],
    ]) {
        await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
        await paste(page, link);
        assert.match(await toast(page), says);
    }
    await paste(page, pako({ code: 'pie\n"B" : 1', mermaid: '{theme' }));
    await page.waitForFunction(() => inside.getElementById('source').value === 'pie\n"B" : 1');
    assert.match(await toast(page), /all settings, which can’t be read/);
    await at.close();
});

it('a diagram is copied as a Mermaid Live link, and nothing is opened or sent', async () => {
    const source = `---\nconfig:\n  theme: forest\n---\nflowchart LR\n  a["Käse 🧀 ~ > ?"] --> b["${'long '.repeat(1000)}"]\n`;
    const at = await site.open({ source, permissions: ['clipboard-read', 'clipboard-write'] }), { page } = at, asked = [];
    page.context().on('request', request => asked.push(request.url()));
    page.context().on('page', opened => asked.push(opened.url()));
    await page.keyboard.press('Control+e');
    for (const tab of ['Mermaid', 'Link']) {
        await page.evaluate(() => navigator.clipboard.writeText(''));
        await page.locator('#export-kinds').getByRole('tab', { name: tab, exact: false }).click();
        await page.getByRole('button', { name: 'Copy as a Mermaid Live link' }).click();
        assert.match(await toast(page), /mermaid\.live, another site/);
        const [, code] = /^https:\/\/mermaid\.live\/edit#pako:([\w-]+)$/.exec(await page.evaluate(() => navigator.clipboard.readText()));
        const state = JSON.parse(inflateSync(Buffer.from(code, 'base64url')));
        assert.equal(state.code, source);
        assert.deepEqual(JSON.parse(state.mermaid), {});
        await page.evaluate(() => { inside.getElementById('toast').hidden = true; });
    }
    assert.deepEqual(asked.filter(url => /mermaid/.test(new URL(url).host)), []);
    // It opens here again as it was.
    const link = await page.evaluate(() => navigator.clipboard.readText());
    await page.keyboard.press('Escape');
    await page.fill('#source', 'pie\n"A" : 1');
    assert.equal(await paste(page, link), true);
    await page.waitForFunction(text => inside.getElementById('source').value === text, source);
    await at.close();
});
