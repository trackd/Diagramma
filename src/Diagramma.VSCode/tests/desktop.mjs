// The packed extension in a real VS Code, over its debugging port. Run-ExtensionTest.ps1 starts it and sets the two variables.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { after, afterEach, before, it } from 'node:test';
import { playwright, until as waitFor } from './vscode.mjs';

const { DIAGRAMMA_VSCODE: address, DIAGRAMMA_WORKSPACE: workspace } = process.env;
const control = process.platform === 'darwin' ? 'Meta' : 'Control';
let browser, page;

// A page that is not there yet, or gone again, is no answer.
const until = (test, what) => waitFor(() => test().catch(() => null), what, 25_000);

async function run(command) {
    const row = page.locator('.quick-input-list .monaco-list-row', { hasText: command }).first();
    // A page that has just got another text may take the focus back from the list.
    await until(async () => {
        await page.keyboard.press('F1');
        await page.locator('.quick-input-widget input').first().waitFor({ timeout: 2000 });
        await page.keyboard.insertText(command);
        await row.click({ timeout: 2000 });
        return true;
    }, command);
}
async function open(name) {
    await page.keyboard.press(`${control}+p`);
    await page.locator('.quick-input-widget input').waitFor();
    await page.keyboard.insertText(name);
    await page.locator('.quick-input-list .monaco-list-row', { hasText: name }).first().click();
    await page.locator('.tab.active', { hasText: name }).first().waitFor();
}
/** The page, `preview` or `designer`, that shows these texts. */
const panel = (view, ...texts) => until(async () => {
    for (const frame of page.frames()) {
        const drawn = await frame.evaluate(view => {
            const editor = document.querySelector('diagramma-editor');
            return editor && document.body.dataset.view === view && [...editor.shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].map(text => text.textContent.trim());
        }, view).catch(() => null);
        if (drawn && texts.every(text => drawn.includes(text))) return frame;
    }
    return null;
}, `A drawing of ${texts} in the ${view}`);
const inside = (frame, does) => frame.evaluate(does => new Function('editor', 'root', `return ${does}`)(document.querySelector('diagramma-editor'), document.querySelector('diagramma-editor').shadowRoot), does);
const text = name => readFile(path.join(workspace, name), 'utf8');
const problems = () => page.locator('.markers-panel .monaco-list-row').allTextContents();

before(async () => {
    browser = await playwright().chromium.connectOverCDP(address);
    page = await until(async () => browser.contexts().flatMap(context => context.pages()).find(page => page.url().includes('workbench.html')), 'The workbench');
    page.setDefaultTimeout(20_000);
    await page.locator('.monaco-workbench .explorer-folders-view').waitFor();
});
// A picture of how each test ended, passed or not.
let pictures = 0;
afterEach(() => page?.screenshot({ path: path.join(workspace, `../${++pictures}.png`) }).catch(() => { }));
after(() => browser?.close());

it('previews a file as it is typed', async () => {
    await open('plan.mmd');
    await run('Diagramma: Preview Diagram');
    const frame = await panel('preview', 'Alpha', 'Beta');
    assert.equal(await inside(frame, 'editor.theme'), 'dark');
    assert.equal(await inside(frame, "root.querySelector('.bar').hidden"), true);
    await page.locator('.editor-group-container .monaco-editor').first().click();
    await page.keyboard.press(`${control}+End`);
    await page.keyboard.insertText('  b --> c[Gamma]\n');
    await panel('preview', 'Alpha', 'Beta', 'Gamma');
    await run('File: Revert File');
    await until(async () => !(await inside(await panel('preview', 'Alpha'), 'editor.value')).includes('Gamma'), 'The old text');
});

it('suggests while typing, and renames an id', async () => {
    await open('plan.mmd');
    await page.locator('.editor-group-container .monaco-editor').first().click();
    await page.keyboard.press(`${control}+End`);
    // The words of the file, which VS Code offers without us, hold no arrow and no label.
    await page.keyboard.type('  b -');
    const list = page.locator('.suggest-widget.visible .monaco-list-row');
    await list.filter({ hasText: '-.->' }).first().waitFor();
    await page.keyboard.press('Escape');
    await page.keyboard.type('-> ');
    await page.keyboard.type('a');
    await list.filter({ hasText: 'Alpha' }).first().waitFor();
    await page.keyboard.press('Escape');
    await page.keyboard.press('F2');
    const name = page.locator('.rename-box input');
    await name.waitFor();
    await name.fill('first');
    await page.keyboard.press('Enter');
    const code = async () => (await page.locator('.editor-group-container .view-lines').first().innerText()).replace(/\u00a0/g, ' ');
    await until(async () => /first\[Alpha\] --> b/.test(await code()) && /b --> first/.test(await code()), 'The new name in both places');
    await run('File: Revert File');
});

it('lists mistakes without a panel of its own', async () => {
    await open('broken.mmd');
    await run('Problems: Focus on Problems View');
    await until(async () => (await problems()).some(row => /Unbalanced bracket/.test(row) && /DGM102/.test(row)), 'The mistake in the list');
});

it('corrects a mistake from the menu of the light bulb', async () => {
    await open('broken.mmd');
    await run('Go to Next Problem in Files (Error, Warning, Info)');
    await page.keyboard.press('Escape');
    await run('Quick Fix...');
    await page.locator('.action-widget .monaco-list-row', { hasText: 'Add the missing ]' }).first().click();
    await run('File: Save');
    await until(async () => (await text('broken.mmd')).includes('a[Alpha] --> b'), 'The corrected file');
});

it('designs a file: one change by mouse, undo, save', async () => {
    await open('plan.mmd');
    await run('Diagramma: Open in the Designer');
    const frame = await panel('designer', 'Alpha', 'Beta');
    const before = await text('plan.mmd');
    const name = await until(async () => (await frame.evaluateHandle(() => [...document.querySelector('diagramma-editor').shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(node => node.textContent.trim() === 'Beta'))).asElement(), 'The box');
    await name.click();
    await page.keyboard.press('Enter');
    await page.keyboard.press(`${control}+a`);
    await page.keyboard.insertText('Gamma');
    await page.keyboard.press('Enter');
    await panel('designer', 'Alpha', 'Gamma');
    // VS Code's own keys work in the page: undo, redo and save are of the document.
    await page.keyboard.press(`${control}+z`);
    await until(async () => (await inside(frame, 'editor.value')).includes('Beta'), 'Undo');
    await page.keyboard.press(`${control}+Shift+z`);
    await until(async () => (await inside(frame, 'editor.value')).includes('Gamma'), 'Redo');
    // Undo right after typing in the code takes the word back, and nothing else.
    // A narrow panel has the code behind its tab.
    await inside(frame, "root.querySelector('#tab-code').click()");
    await inside(frame, "root.querySelector('#source').focus() ?? root.querySelector('#source').setSelectionRange(9999, 9999)");
    await page.keyboard.type('%% word');
    await page.keyboard.press(`${control}+z`);
    await until(async () => (await inside(frame, 'editor.value')).endsWith('%% '), 'Undo of the word');
    await page.keyboard.press(`${control}+z`);
    await until(async () => !(await inside(frame, 'editor.value')).includes('%%'), 'Undo of the rest');
    assert.ok((await inside(frame, 'editor.value')).includes('Gamma'));
    await page.keyboard.press(`${control}+s`);
    const saved = await until(async () => { const now = await text('plan.mmd'); return now !== before && now; }, 'The saved file');
    assert.match(saved, /^flowchart LR\r\n  a\[Alpha\] --> b\["?Gamma"?\]\r\n$/);
});

it('previews a block of Markdown by its lens', async () => {
    await open('notes.md');
    await page.locator('.codelens-decoration a', { hasText: 'Preview diagram' }).click();
    await panel('preview', 'First', 'Second');
});

it('draws the blocks of Markdown in VS Code\'s own preview', async () => {
    await open('notes.md');
    await run('Markdown: Open Preview to the Side');
    const drawn = (test, what) => until(async () => {
        for (const frame of page.frames()) if (await frame.evaluate(test).catch(() => false)) return frame;
        return null;
    }, what);
    const frame = await drawn(() => /First[^]*Second/.test(document.querySelector('.diagramma-block > svg')?.textContent) && !!document.querySelector('.diagramma-block').shadowRoot, 'The drawing in the page');
    assert.equal(await frame.evaluate(() => document.querySelectorAll('.mermaid').length), 0);
    // While it is typed the page is not loaded anew, and there is a drawing in every frame.
    await frame.evaluate(() => {
        window.missing = 0;
        const look = () => { if (!document.querySelector('.diagramma-block > svg')) window.missing++; requestAnimationFrame(look); };
        look();
    });
    // VS Code gives a new preview the focus when its page is there, which can be just after a click in the text.
    await until(async () => {
        await page.locator('.editor-group-container .monaco-editor .view-line', { hasText: 'Second' }).first().click();
        await new Promise(resolve => setTimeout(resolve, 200));
        return page.evaluate(() => !!document.activeElement.closest('.monaco-editor'));
    }, 'The cursor in the text');
    await page.keyboard.press('End');
    await page.keyboard.press('Enter');
    await page.keyboard.type('two --> three[Third]', { delay: 60 });
    await drawn(() => /Third/.test(document.querySelector('.diagramma-block > svg')?.textContent) && window.missing === 0, 'The new drawing in the same page');
    await frame.locator('.diagramma-block > svg').click();
    const isLarge = () => frame.evaluate(() => [...document.body.children].some(element => element.shadowRoot?.querySelector('dialog')?.open));
    await until(isLarge, 'The large view');
    await page.keyboard.press('Escape');
    await until(async () => !await isLarge(), 'The page again');
    // The menu is VS Code's, and its commands know the diagram.
    await frame.locator('.diagramma-block').hover();
    await frame.locator('.diagramma-block .bar button').last().click();
    const item = page.locator('.monaco-menu .action-label', { hasText: 'Open in the Designer' });
    // A menu takes no click in its first moment.
    await until(async () => { if (await item.count()) await item.click({ timeout: 1000 }); return !await item.count(); }, 'The menu\'s command');
    await panel('designer', 'First', 'Third');
    await run('File: Revert File');
    await run('View: Close All Editors');
    await open('notes.md');
});

it('exports with VS Code\'s own dialog, and starts from a template', async () => {
    await run('Diagramma: Export Diagram as SVG');
    const field = page.locator('.quick-input-widget input[type=text]').last();
    await until(async () => (await field.inputValue()).endsWith('notes.svg'), 'The dialog');
    await page.keyboard.press('Enter');
    assert.match(await until(() => text('notes.svg'), 'The file'), /^<svg [\s\S]*First/);
    await run('Diagramma: New Diagram from a Template');
    await page.locator('.quick-input-widget input[placeholder^="Pick a template"]').waitFor();
    await page.keyboard.insertText('Bug triage');
    await page.locator('.quick-input-list .monaco-list-row', { hasText: 'Bug triage' }).first().click();
    await page.locator('.tab.active', { hasText: 'Untitled' }).first().waitFor();
    await until(async () => (await inside(await panel('preview'), 'editor.value'))!== 'flowchart LR\n  one[First] --> two[Second]', 'The preview of the template');
});
