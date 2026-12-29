// The extension's pages in Chromium, under the policy that they carry, with the extension itself behind them.
import assert from 'node:assert/strict';
import { after, afterEach, before, it } from 'node:test';
import { openExtension, startBrowser, until } from './vscode.mjs';

let browser, at;
before(async () => { browser = await startBrowser(); }, { timeout: 60_000 });
after(() => browser?.close());
afterEach(async () => { await at?.close(); at = null; });

const inside = (page, does, argument) => page.evaluate(([does, argument]) => new Function('editor', 'root', 'argument', `return ${does}`)(document.querySelector('diagramma-editor'), document.querySelector('diagramma-editor').shadowRoot, argument), [does, argument]);
const settled = page => page.evaluate(() => document.querySelector('diagramma-editor').settled());
const drawn = page => page.evaluate(() => [...document.querySelector('diagramma-editor').shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].map(text => text.textContent.trim()));
const shows = (page, ...texts) => until(async () => { await settled(page); return JSON.stringify(await drawn(page)) === JSON.stringify(texts); }, `The drawing of ${texts}`);
const click = async (page, text) => {
    const { x, y } = await page.evaluate(wanted => {
        const box = [...document.querySelector('diagramma-editor').shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(node => node.textContent.trim() === wanted).getBoundingClientRect();
        return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
    }, text);
    await page.mouse.click(x, y);
};

it('draws the preview as the text changes, and joins it to the cursor', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'flowchart LR\r\n  a[Alpha] --> b[Beta]\r\n'), editor = at.show(document);
    await at.run('preview');
    const page = await at.panels[0].draw();
    await shows(page, 'Alpha', 'Beta');
    // Nothing but the drawing, and it can't be changed there.
    assert.equal(await inside(page, "[...root.querySelectorAll('.bar, #code-pane')].filter(node => node.getClientRects().length).length"), 0);
    await click(page, 'Beta');
    // As on the website, a box is found by its name.
    await until(() => document.getText(editor.selection) === 'b', 'The selection in the text');
    await page.keyboard.press('Delete');
    await page.keyboard.press('Control+z');
    assert.equal(document.version, 1);

    at.write(document, document.getText().replace('Beta', 'Gamma'));
    await shows(page, 'Alpha', 'Gamma');
    // The cursor in the first box outlines it in the drawing.
    editor.selection = new at.vscode.Selection(1, 4, 1, 4);
    await until(() => inside(page, 'editor.value.slice(editor.shadowRoot.querySelector("#source").selectionStart).startsWith("Alpha")'), 'The place in the drawing');
    // With a mistake the last drawing stays.
    at.write(document, 'flowchart LR\n  a[Alpha');
    await until(() => inside(page, "root.querySelector('#stage').classList.contains('is-stale')"), 'The old drawing');
    assert.deepEqual(await drawn(page), ['Alpha', 'Gamma']);
    assert.deepEqual(at.errors, []);
});

it('is light or dark as VS Code is, unless the diagram names a theme', async () => {
    at = await openExtension({ browser, dark: true });
    const document = at.open('plan.mmd', 'flowchart LR\n  a[Alpha]\n'), fill = page => inside(page, "[...root.querySelector('.drawing-holder').shadowRoot.querySelectorAll('svg *')].map(node => node.getAttribute('fill')).join()");
    at.show(document);
    await at.run('preview');
    const page = await at.panels[0].draw();
    await shows(page, 'Alpha');
    const dark = await fill(page);
    await page.evaluate(() => { document.body.className = 'vscode-light'; });
    await until(async () => { await settled(page); return await fill(page) !== dark; }, 'The light drawing');
    assert.equal(await inside(page, 'editor.theme'), 'light');
    at.write(document, '---\nconfig:\n  theme: forest\n---\nflowchart LR\n  a[Named]\n');
    await shows(page, 'Named');
    const forest = await fill(page);
    await page.evaluate(() => { document.body.className = 'vscode-dark'; });
    await until(() => inside(page, 'editor.theme === "dark"'));
    await settled(page);
    assert.equal(await fill(page), forest);
});
