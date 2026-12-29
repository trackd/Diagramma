// The packed extension in a real VS Code, over its debugging port. Run-ExtensionTest.ps1 starts it and sets the two variables.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { execSync } from 'node:child_process';
import path from 'node:path';
import { after, afterEach, before, it } from 'node:test';

const { DIAGRAMMA_VSCODE: address, DIAGRAMMA_WORKSPACE: workspace } = process.env;
const control = process.platform === 'darwin' ? 'Meta' : 'Control';
let browser, page;

function playwright() {
    for (const place of [() => import.meta.url, () => '/opt/node22/lib/node_modules/', () => path.join(execSync('npm root -g').toString().trim(), '/')]) {
        try { return createRequire(place())('playwright'); } catch (error) { if (error.code !== 'MODULE_NOT_FOUND') throw error; }
    }
    throw new Error('Playwright is not installed: npm install -g playwright');
}

async function until(test, what) {
    const end = Date.now() + 25_000;
    for (; ;) {
        const value = await test().catch(() => null);
        if (value) return value;
        if (Date.now() > end) throw new Error(`${what} did not happen in time.`);
        await new Promise(resolve => setTimeout(resolve, 100));
    }
}

async function run(command) {
    await page.keyboard.press('F1');
    await page.locator('.quick-input-widget input').waitFor();
    await page.keyboard.insertText(command);
    await page.locator('.quick-input-list .monaco-list-row', { hasText: command }).first().click();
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

it('lists mistakes without a panel of its own', async () => {
    await open('broken.mmd');
    await run('Problems: Focus on Problems View');
    await until(async () => (await problems()).some(row => /Unbalanced bracket/.test(row) && /MD102/.test(row)), 'The mistake in the list');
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
    await page.keyboard.press(`${control}+s`);
    const saved = await until(async () => { const now = await text('plan.mmd'); return now !== before && now; }, 'The saved file');
    assert.match(saved, /^flowchart LR\r\n  a\[Alpha\] --> b\["?Gamma"?\]\r\n$/);
});

it('previews a block of Markdown by its lens', async () => {
    await open('notes.md');
    await page.locator('.codelens-decoration a', { hasText: 'Preview diagram' }).click();
    await panel('preview', 'First', 'Second');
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
