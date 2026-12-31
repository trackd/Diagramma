// The extension's pages in Chromium, under the policy that they carry, with the extension itself behind them.
import assert from 'node:assert/strict';
import { after, afterEach, before, it } from 'node:test';
import { openExtension, startBrowser, until } from './vscode.mjs';
import { fromHash } from '../../Diagramma.Editor.Web/wwwroot/share.mjs';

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
    // The designer beside it draws the same; what it exports is the diagram as it is anywhere else.
    const other = at.open('other.mmd', 'flowchart LR\n  a[Alpha]\n'), designer = await (await design(other)).draw();
    await designer.evaluate(() => { document.body.className = 'vscode-dark'; });
    await shows(designer, 'Alpha');
    await until(async () => { await settled(designer); return await fill(designer) === dark; }, 'The dark drawing');
    const exported = await inside(designer, "editor.export('svg')");
    await designer.evaluate(() => { document.body.className = 'vscode-light'; });
    await until(async () => { await settled(designer); return await fill(designer) !== dark; }, 'The light drawing');
    assert.equal(await inside(designer, "editor.export('svg')"), exported);
});

/** The designer of a document, as VS Code opens it. */
async function design(document) {
    const panel = at.panel('diagramma.designer', document.uri.path);
    at.customEditors.get('diagramma.designer').resolveCustomTextEditor(document, panel);
    return panel;
}

it('shares the designer source through the public editor without replacing Save', async () => {
    at = await openExtension({ browser });
    const source = 'flowchart LR\n  a[Alpha] --> b[Beta]\n';
    const page = await (await design(at.open('plan.mmd', source))).draw();
    await shows(page, 'Alpha', 'Beta');
    await page.evaluate(() => {
        Object.defineProperty(navigator, 'clipboard', { value: { writeText: async text => { window.copied = text; } } });
    });
    await page.click('#share');
    await page.getByRole('menuitem', { name: 'Copy link' }).click();
    const link = new URL(await until(() => page.evaluate(() => window.copied), 'The shared link'));
    assert.equal(link.origin + link.pathname, 'https://x64.se/lib/diagramma/editor/');
    assert.equal(await fromHash(link.hash), source);
    assert.equal(await inside(page, 'editor.copyLinkShortcut'), false);
});

it('designs a file with small changes of its text, one by one', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', '%% Ours\r\nflowchart LR\r\n  a[Alpha] --> b[Beta]\r\n'), panel = await design(document), page = await panel.draw();
    await shows(page, 'Alpha', 'Beta');
    // By mouse: rename a box. The rest of the text and its line ends stay.
    await click(page, 'Beta');
    await page.keyboard.press('Enter');
    await page.keyboard.press('Control+a');
    await page.keyboard.type('Gamma');
    await page.keyboard.press('Enter');
    await until(() => document.getText().includes('Gamma'), 'The new name in the document');
    assert.match(document.getText(), /^%% Ours\r\nflowchart LR\r\n  a\[Alpha\] --> b\["?Gamma"?\]\r\n$/);
    assert.equal(document.version, 2);
    assert.equal(at.lastEdit.range.start.line, 2);
    // Quick typing in the code, in order.
    await inside(page, "root.querySelector('#source').focus() ?? root.querySelector('#source').setSelectionRange(99, 99)");
    await page.keyboard.type('  b --> c[Third one]\nc --> d', { delay: 0 });
    await until(() => document.getText().endsWith('\r\n  b --> c[Third one]\r\n  c --> d'), 'The typed text');
    assert.equal(await inside(page, 'editor.value'), document.getText().replaceAll('\r\n', '\n'));
    // VS Code's undo: the document changes outside, and the page follows without a change of its own.
    const { version } = document;
    at.write(document, 'flowchart LR\r\n  a[Before]\r\n');
    await shows(page, 'Before');
    await new Promise(resolve => setTimeout(resolve, 200));
    assert.equal(document.version, version + 1);
    assert.deepEqual(at.errors, []);
});

it('gives VS Code what is typed in runs, and loses nothing of it', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'flowchart LR\n  a[Alpha]\n'), page = await (await design(document)).draw();
    const atEnd = () => inside(page, "root.querySelector('#source').focus() ?? root.querySelector('#source').setSelectionRange(9999, 9999)");
    const steps = from => [...document.undone.slice(from), document.getText()].map(text => text.slice('flowchart LR\n  a[Alpha]\n'.length));
    await shows(page, 'Alpha');
    await atEnd();
    // A word is one step, and the next word another.
    await page.keyboard.type('%% two words');
    await until(() => document.getText().endsWith('words'), 'The pause after typing');
    assert.deepEqual(steps(0), ['', '%% ', '%% two ', '%% two words']);
    // Deletions are a run of their own, by Backspace and by Delete.
    let from = document.undone.length;
    for (let i = 0; i < 5; i++) await page.keyboard.press('Backspace');
    await page.keyboard.type('x');
    await until(() => document.getText().endsWith('two x'), 'The letter');
    assert.deepEqual(steps(from), ['%% two words', '%% two ', '%% two x']);
    from = document.undone.length;
    for (let i = 0; i < 5; i++) await page.keyboard.press('ArrowLeft');
    for (let i = 0; i < 4; i++) await page.keyboard.press('Delete');
    await until(() => document.getText().endsWith('%% x'), 'Delete');
    assert.equal(document.undone.length, from + 1);
    // Undo right after typing: the document has the letters before it is asked to undo.
    await atEnd();
    await page.keyboard.type('yz');
    await page.keyboard.press('Control+z');
    await until(() => at.opened.some(([command]) => command === 'undo'), 'Undo');
    assert.match(document.getText(), /xyz$/);
    // Leaving the code, saving, and a change by mouse send it at once too.
    await page.keyboard.type('1');
    await page.keyboard.press('Control+s');
    await until(() => document.saved?.endsWith('xyz1'), 'Saving');
    await page.keyboard.type('2');
    await inside(page, "root.querySelector('#source').blur()");
    await until(() => document.getText().endsWith('xyz12'), 'Leaving the code');
    await atEnd();
    await page.keyboard.type('3');
    await click(page, 'Alpha');
    await page.keyboard.press('Delete');
    await until(() => !document.getText().includes('Alpha'), 'The change by mouse');
    assert.match(document.getText(), /xyz123$/);
    assert.equal(await inside(page, 'editor.value'), document.getText());
    assert.deepEqual(at.errors, []);
});

it('saves with the name that is still being typed', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'flowchart LR\n  a[Alpha] --> b[Beta]\n'), panel = await design(document), page = await panel.draw();
    await shows(page, 'Alpha', 'Beta');
    await click(page, 'Beta');
    await page.keyboard.press('Enter');
    await page.keyboard.press('Control+a');
    await page.keyboard.type('Gamma');
    await page.keyboard.press('Control+s');
    await until(() => document.saved, 'Saving');
    assert.match(document.saved, /Gamma/);
    await page.keyboard.press('Control+s');
    await until(() => !document.isDirty, 'Saving again');
    assert.deepEqual(at.errors, []);
});

it('gives way when the file changes at the same moment, or cannot be changed', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'flowchart LR\n  a[Alpha]\n'), panel = await design(document), page = await panel.draw();
    await shows(page, 'Alpha');
    // The page has not heard of this change yet when it makes its own.
    at.write(document, 'flowchart LR\n  a[Outside]\n');
    await inside(page, "root.querySelector('#source').focus() ?? root.querySelector('#source').setSelectionRange(99, 99)");
    await page.keyboard.type('x');
    await shows(page, 'Outside');
    assert.equal(document.getText(), 'flowchart LR\n  a[Outside]\n');
    assert.match(await inside(page, "root.querySelector('#toast').textContent"), /changed elsewhere/);
    at.refuseEdits = true;
    await page.keyboard.type('y');
    await until(() => inside(page, "/could not change/.test(root.querySelector('#toast').textContent)"), 'The message');
    assert.equal(await inside(page, 'editor.value'), document.getText());
    // And the next one works.
    at.refuseEdits = false;
    await inside(page, "root.querySelector('#source').setSelectionRange(99, 99)");
    await page.keyboard.type('%% z');
    await until(() => document.getText().endsWith('%% z'), 'The next change');
});

it('saves what the designer exports through VS Code, and only reads a file that nobody can change', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'flowchart LR\n  a[Alpha]\n'), page = await (await design(document)).draw();
    await shows(page, 'Alpha');
    at.saveAs = at.vscode.Uri.joinPath(document.uri, '../out.png');
    await inside(page, "root.querySelector('#export').click()");
    await inside(page, "root.querySelector('#export-png').click()");
    await page.locator('#export-panel output').filter({ hasText: /\d+ × \d+/ }).waitFor();
    await page.locator('#export-panel button', { hasText: 'Save PNG' }).click();
    const png = await until(() => at.written.get('file:///work/out.png'), 'The picture');
    assert.deepEqual([...png.subarray(0, 4)], [0x89, 0x50, 0x4E, 0x47]);
    assert.equal(at.lastSave.defaultUri.path, '/work/plan.png');
    // The box follows the setting, also while the designer is open.
    assert.equal(Buffer.from(png).includes('iTXt'), true);
    at.set('diagramma.export.includeSource', false);
    await until(() => inside(page, '!editor.includeSource'), 'The setting');

    const old = at.open('old.mmd', 'flowchart LR\n  a[Old]\n', { scheme: 'git' }), other = await (await design(old)).draw();
    await shows(other, 'Old');
    assert.equal(await inside(other, 'editor.readOnly'), true);
});

it('shows the C# of the diagram in the designer, and keeps that view', async () => {
    at = await openExtension({ browser });
    const document = at.open('plan.mmd', 'pie\n  "Paid" : 42\n  "Open" : 8\n'), page = await (await design(document)).draw();
    const code = () => inside(page, "root.querySelector('#csharp-code code').textContent");
    await until(async () => { await settled(page); return (await drawn(page)).includes('Paid'); }, 'The drawing');
    // A panel beside the text is narrow: C# has a tab there, and a button in a wide one.
    await inside(page, "root.querySelector('#tab-csharp').click()");
    await until(async () => (await code()).includes('.Slice("Paid", 42)'), 'The C#');
    at.write(document, document.getText().replace('Paid', 'Settled'));
    await until(async () => (await code()).includes('.Slice("Settled", 42)'), 'The C# of the new text');
    assert.deepEqual(await page.evaluate(() => window.kept), { codeView: 'csharp' });
    await page.getByRole('button', { name: 'Open C# in editor' }).click();
    const program = await until(() => at.documents.find(({ languageId }) => languageId === 'csharp'), 'The C# in an editor');
    assert.equal(program.getText(), await code());
    assert.deepEqual(at.errors, []);
});

it('keeps how the designer is arranged, for the next file too', async () => {
    at = await openExtension({ browser });
    const page = await (await design(at.open('plan.mmd', 'flowchart LR\n  a --> b\n'))).draw();
    await page.setViewportSize({ width: 1300, height: 800 });
    await page.getByRole('button', { name: 'Arrange the editor' }).click();
    await page.getByRole('menuitemradio', { name: 'Below' }).click();
    await until(() => at.memory.arrangement === 'code-below', 'The arrangement');
    const other = await (await design(at.open('other.mmd', 'pie\n  "Paid" : 42\n'))).draw();
    await until(() => inside(other, 'editor.arrangement === "code-below"'), 'The arrangement in the other file');
    assert.deepEqual(at.errors, []);
});
