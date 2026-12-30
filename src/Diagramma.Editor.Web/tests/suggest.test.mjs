// Suggestions while typing, and another name for an id.
import assert from 'node:assert/strict';
import { after, before, it } from 'node:test';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); });
after(() => site?.stop());

const options = page => page.locator('#suggestions [role=option] .suggestion-text').allTextContents();
const listed = page => page.waitForSelector('#suggestions:not([hidden])');
const caretAt = (page, at) => page.evaluate(at => { const area = inside.querySelector('#source'); area.focus(); area.setSelectionRange(at, at); }, at);
const caret = page => page.evaluate(() => inside.querySelector('#source').selectionStart);
/** Until the engine has answered everything that was asked. */
async function quiet(it) { await it.drawn(); await it.page.waitForTimeout(150); }

it('offers what may stand there, and takes it with the arrow and Enter in one step', async () => {
    const it = await site.open({ source: 'flowchart LR\n  Shop[Our shop] --> Cart\n  Cart --> ' }), { page } = it;
    await caretAt(page, (await it.source()).length);
    await page.keyboard.type('Sh');
    await listed(page);
    assert.deepEqual(await options(page), ['Shop']);
    assert.equal(await page.locator('.suggestion-kind').textContent(), 'Our shop');
    assert.match(await page.locator('#say').textContent(), /^Suggestion: Shop\./);
    assert.equal(await page.locator('#source').getAttribute('aria-activedescendant'), null);
    await page.keyboard.press('ArrowDown');
    assert.equal(await page.locator('#source').getAttribute('aria-activedescendant'), 'suggestion-0');
    await page.keyboard.press('Enter');
    assert.equal(await it.source(), 'flowchart LR\n  Shop[Our shop] --> Cart\n  Cart --> Shop');
    assert.ok(await page.locator('#suggestions').isHidden());
    await page.keyboard.press('Control+z');
    assert.ok((await it.source()).endsWith('Cart --> Sh'));
    await it.close();
});

it('an id has a field in the panel too, for a phone without F2', async () => {
    const it = await site.open({ viewport: { width: 500, height: 900 } }), { page } = it;
    await page.click('#tab-code');
    await it.write('flowchart LR\n  subgraph G[Group]\n    Shop[Our shop] --> Cart\n  end\n  Cart --> Shop\n');
    await page.click('#tab-drawing');
    // The drawing fits itself into the pane when that is shown.
    await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
    await it.click('Our shop');
    await page.locator('#tools').getByRole('button', { name: 'More' }).click();
    const id = page.locator('[data-key=id]');
    assert.equal(await id.inputValue(), 'Shop');
    await id.fill('Cart');
    await id.press('Enter');
    await page.waitForSelector('#toast.is-error:not([hidden])');
    assert.match(await it.source(), /Shop\[Our shop\]/);
    await id.fill('Store');
    await id.press('Enter');
    await page.waitForFunction(() => inside.getElementById('source').value.includes('Cart --> Store'));
    await it.drawn();
    assert.equal(await it.source(), 'flowchart LR\n  subgraph G[Group]\n    Store[Our shop] --> Cart\n  end\n  Cart --> Store\n');
    assert.equal(await id.inputValue(), 'Store');
    await it.close();
});

it('leaves Enter and Tab alone until a choice is meant', async () => {
    const it = await site.open({ source: 'flowchart LR\n  A --> B' }), { page } = it;
    await caretAt(page, 0);
    await page.keyboard.press('End');
    await page.keyboard.press('Enter');
    await page.keyboard.type('subg');
    await listed(page);
    await page.keyboard.press('Enter');
    assert.equal(await it.source(), 'flowchart LR\nsubg\n\n  A --> B');
    assert.ok(await page.locator('#suggestions').isHidden());
    // Nothing is typed yet of one of a few: the list helps, and Tab still indents.
    await it.write('');
    await page.locator('#source').focus();
    await page.keyboard.type('flowchart ');
    await listed(page);
    assert.deepEqual(await options(page), ['TB', 'TD', 'BT', 'LR', 'RL']);
    await page.keyboard.press('Tab');
    assert.equal(await it.source(), 'flowchart   ');
    // A letter is typed, and the first begins with it: Tab means that.
    await it.write('');
    await page.keyboard.type('flowchart L');
    await listed(page);
    await page.waitForFunction(() => inside.querySelectorAll('#suggestions [role=option]').length === 1);
    await page.keyboard.press('Tab');
    assert.equal(await it.source(), 'flowchart LR');
    await it.close();
});

it('goes away with Escape and stays away in this word, and with the focus', async () => {
    const it = await site.open({ source: 'flowchart LR\n  Shop --> Shelf\n  ' }), { page } = it;
    await caretAt(page, (await it.source()).length);
    await page.keyboard.type('S');
    await listed(page);
    await page.keyboard.press('Escape');
    assert.ok(await page.locator('#suggestions').isHidden());
    await page.keyboard.type('h');
    await quiet(it);
    assert.ok(await page.locator('#suggestions').isHidden());
    // That Escape was for the list: Tab still belongs to the code.
    await page.keyboard.press('Tab');
    assert.ok((await it.source()).endsWith('Sh  '));
    await page.keyboard.press('Enter');
    await page.keyboard.type('S');
    await listed(page);
    await page.locator('#title, #find-open, #help').first().focus();
    assert.ok(await page.locator('#suggestions').isHidden());
    await it.close();
});

it('comes when asked with Control and Space, and says when there is nothing', async () => {
    const it = await site.open({ source: 'flowchart LR\n  Shop --> Shelf\n  ' }), { page } = it;
    await caretAt(page, (await it.source()).length);
    await quiet(it);
    assert.ok(await page.locator('#suggestions').isHidden());
    await page.keyboard.press('Control+Space');
    await listed(page);
    assert.ok((await options(page)).includes('Shop'));
    await page.locator('#suggestions [role=option]', { hasText: 'Shelf' }).click();
    assert.ok((await it.source()).endsWith('\n  Shelf'));
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'source');
    await it.write('flowchart LR\n  A[some text] --> B\n');
    await caretAt(page, 20);
    await page.keyboard.press('Control+Space');
    await page.waitForSelector('#toast:has-text("nothing to suggest")');
    await it.close();
});

it('goes from a setting to its values', async () => {
    const it = await site.open({ source: '---\nconfig:\n  \n---\nflowchart LR\n  A --> B\n' }), { page } = it;
    await caretAt(page, 14);
    await page.keyboard.type('the');
    await listed(page);
    await page.keyboard.press('Tab');
    await page.waitForSelector('#suggestions:has-text("forest")');
    assert.match(await it.source(), /\n {2}theme: \n/);
    await page.keyboard.type('for');
    await page.waitForFunction(() => inside.querySelectorAll('#suggestions [role=option]').length === 1);
    await page.keyboard.press('Tab');
    assert.match(await it.source(), /\n {2}theme: forest\n/);
    await it.close();
});

it('renames an id everywhere with F2, as one step', async () => {
    const source = 'flowchart LR\n  Shop[Shop here] --> Cart\n  Cart -->|to Shop| Shop\n  style Shop fill:#eee\n';
    const it = await site.open({ source }), { page } = it;
    await caretAt(page, source.indexOf('Shop') + 2);
    await page.keyboard.press('F2');
    await page.waitForSelector('#new-id:not([hidden])');
    assert.equal(await page.inputValue('#new-id-text'), 'Shop');
    assert.match(await page.locator('#new-id-hint').textContent(), /^Used in 3 places/);
    // One that is there already is refused, beside the field.
    await page.keyboard.type('Cart');
    await page.keyboard.press('Enter');
    await page.waitForSelector('#new-id-hint.is-wrong');
    assert.equal(await it.source(), source);
    await page.locator('#new-id-text').fill('Store');
    await page.keyboard.press('Enter');
    await page.waitForSelector('#new-id', { state: 'hidden' });
    assert.equal(await it.source(), 'flowchart LR\n  Store[Shop here] --> Cart\n  Cart -->|to Shop| Store\n  style Store fill:#eee\n');
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'source');
    await page.keyboard.press('Control+z');
    assert.equal(await it.source(), source);
    // Escape leaves it, and the caret is back in the code.
    const at = await caret(page);
    await page.keyboard.press('F2');
    await page.waitForSelector('#new-id:not([hidden])');
    await page.keyboard.press('Escape');
    assert.ok(await page.locator('#new-id').isHidden());
    assert.equal(await caret(page), at);
    await caretAt(page, 3);
    await page.keyboard.press('F2');
    await page.waitForSelector('#toast:has-text("no id")');
    await it.close();
});

it('has neither where the code can only be read', async () => {
    const it = await site.open({ source: 'flowchart LR\n  Shop --> Cart\n' }), { page } = it;
    await page.evaluate(() => { document.querySelector('diagramma-editor').readOnly = true; });
    await caretAt(page, 16);
    await page.keyboard.press('F2');
    await page.keyboard.press('Control+Space');
    await quiet(it);
    assert.ok(await page.locator('#new-id').isHidden());
    assert.ok(await page.locator('#suggestions').isHidden());
    await it.close();
});
