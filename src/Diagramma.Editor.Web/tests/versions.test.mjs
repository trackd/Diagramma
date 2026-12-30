// Earlier versions of a draft in the page: kept, named, gone back to and undone. tests/drafts.test.mjs has the rules without a browser.
import assert from 'node:assert/strict';
import { after, before, it } from 'node:test';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); });
after(() => site?.stop());

const first = 'flowchart LR\n  a[Alpha] --> b[Beta]\n', second = 'flowchart LR\n  a[Alpha] --> c[Gamma]\n';
const saved = (page, text) => page.waitForFunction(text => Object.keys(localStorage).some(key => key.startsWith('diagramma.draft.') && localStorage.getItem(key) === text), text);
async function openVersions(page) {
    await page.click('#drafts');
    await page.getByRole('menuitem', { name: 'Earlier versions' }).click();
    await page.waitForSelector('.version-new');
}

it('goes back to an earlier version, by keyboard, and that can be undone', async () => {
    const at = await site.open({ source: first }), { page } = at;
    await saved(page, first);
    await page.focus('#drafts');
    await page.keyboard.press('Enter');
    await page.keyboard.press('ArrowUp');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.version-new');
    await page.locator('.version-new input').fill('Before the review');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.draft-row strong');
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => document.activeElement.id), 'drafts');
    await at.write(second);
    await saved(page, second);
    await openVersions(page);
    await page.getByRole('menuitem', { name: 'Go back to Before the review' }).click();
    await at.drawn();
    assert.equal(await at.source(), first);
    await saved(page, first);
    await page.click('#undo');
    await at.drawn();
    assert.equal(await at.source(), second);
    await saved(page, second);
    // The list has both, so there is a way back after a reload too.
    await page.reload();
    await page.waitForSelector('html[data-ready]');
    assert.equal(await at.source(), second);
    await openVersions(page);
    await page.getByRole('menuitem', { name: 'Go back to Before the review' }).click();
    await page.locator('#toast').getByRole('button', { name: 'Undo' }).click();
    await at.drawn();
    assert.equal(await at.source(), second);
    await openVersions(page);
    const count = await page.locator('.draft-row').count();
    await page.getByRole('button', { name: 'Delete the version Before the review' }).click();
    assert.equal(await page.locator('.draft-row').count(), count - 1);
    await at.close();
});

it('says that the storage is full, and loses nothing', async () => {
    const at = await site.open({ source: first }), { page } = at;
    await saved(page, first);
    await page.evaluate(() => {
        for (let size = 4_000_000; size >= 1; size = Math.floor(size / 2)) for (let i = 0; i < 3; i++) try { localStorage.setItem(`other.${size}.${i}`, 'x'.repeat(size)); } catch { /* Full to that size. */ }
    });
    const long = `${first}  %% ${'long '.repeat(500)}\n`;
    await at.write(long);
    await page.waitForFunction(() => /full/.test(document.getElementById('saved').textContent));
    assert.match(await page.locator('#toast').textContent(), /storage is full.*Your diagram is here until you close/);
    // To another draft and back, within the page.
    await page.click('#new');
    await page.waitForFunction(() => inside.getElementById('source').value === 'flowchart LR\n');
    await page.click('#drafts');
    await page.locator('.draft-row', { hasText: 'My first diagram' }).locator('.menu-item').click();
    assert.equal(await at.source(), long);
    await page.evaluate(() => { for (const key of Object.keys(localStorage)) if (key.startsWith('other.')) localStorage.removeItem(key); });
    await page.focus('#source');
    await page.keyboard.press('Control+End');
    await page.keyboard.type('  b --> d');
    await saved(page, `${long}  b --> d`);
    assert.equal(await page.locator('#saved').textContent(), '');
    await at.close();
});
