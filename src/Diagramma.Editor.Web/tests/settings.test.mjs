// The list of a diagram's settings, and the choices of the bar, which are the same.
import assert from 'node:assert/strict';
import { after, before, it } from 'node:test';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); });
after(() => site?.stop());

const flow = 'flowchart LR\n  a[Alpha] --> b[Beta]\n';
const field = (page, key) => page.locator(`[id="setting-${key.replace(/\./g, '-')}"]`);
const values = (page, select) => page.locator(`${select} option`).evaluateAll(all => all.map(option => option.value));
const says = (page, text) => page.waitForFunction(text => inside.getElementById('source').value.includes(text), text);
const shown = page => page.locator('.setting:not([hidden]) code').allTextContents();
async function openSettings(page) { await page.click('#settings-open'); await page.waitForSelector('.setting'); }

it('the bar offers what the type takes, and nothing that Mermaid 13 removed', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    assert.equal(await page.locator('#look').count(), 0);
    const layouts = await values(page, '#layout'), themes = await values(page, '#theme');
    assert.ok(layouts.includes('tidy-tree') && themes.includes('redux-dark'));
    assert.ok(!layouts.includes('elk') && !layouts.includes('cose-bilkent'));
    await openSettings(page);
    assert.deepEqual(await field(page, 'layout').locator('option').evaluateAll(all => all.map(option => option.value)), layouts);
    assert.deepEqual(await field(page, 'theme').locator('option').evaluateAll(all => all.map(option => option.value)), themes);
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'settings-open');
    await at.write('pie\n  "a" : 1\n');
    assert.ok(await page.locator('#layout').isDisabled());
    assert.ok(await page.locator('#theme').isEnabled());
    await at.write('mindmap\n  a\n    b\n');
    assert.ok((await values(page, '#layout')).includes('tree'));
    await at.close();
});

it('a word that is not offered stays in the text and in the control', async () => {
    const source = `---\nconfig:\n  layout: elk\n  look: neo\n---\n${flow}`, at = await site.open({ source }), { page } = at;
    assert.equal(await page.inputValue('#layout'), 'elk');
    assert.match(await page.locator('#problem-list').textContent(), /look/i);
    await openSettings(page);
    assert.equal(await field(page, 'layout').inputValue(), 'elk');
    await page.keyboard.press('Escape');
    assert.equal(await at.source(), source);
    await page.selectOption('#layout', 'grid');
    await says(page, 'layout: grid');
    await at.drawn();
    assert.ok(!(await values(page, '#layout')).includes('elk'));
    await at.close();
});

it('settings are found, changed, checked, taken back and undone, by keyboard', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.focus('#settings-open');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.setting');
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'settings-search');
    await page.keyboard.type('node spacing');
    assert.deepEqual(await shown(page), ['flowchart.nodeSpacing']);
    const spacing = field(page, 'flowchart.nodeSpacing');
    assert.equal(await spacing.getAttribute('placeholder'), '50');
    await spacing.focus();
    await page.keyboard.type('-4');
    await page.keyboard.press('Enter');
    await page.waitForSelector('.setting-error:not([hidden])');
    assert.equal(await page.locator('.setting-error:not([hidden])').textContent(), 'This is a number, 0 or more.');
    assert.equal(await spacing.getAttribute('aria-invalid'), 'true');
    assert.equal(await spacing.inputValue(), '-4');
    assert.equal(await at.source(), flow);
    await spacing.fill('90');
    await page.keyboard.press('Enter');
    await says(page, 'nodeSpacing: 90');
    await at.drawn();
    assert.equal(await spacing.getAttribute('aria-invalid'), null);
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'setting-flowchart-nodeSpacing');
    await page.fill('#settings-search', '');
    await field(page, 'curve').selectOption('step');
    await says(page, 'curve: step');
    await at.drawn();
    await page.check('#settings-changed');
    assert.deepEqual(await shown(page), ['curve', 'flowchart.nodeSpacing']);
    assert.equal(await page.locator('#settings-count').textContent(), '2 set');
    await page.click('button[aria-label="Back to the default: Curve"]');
    await page.waitForFunction(() => !inside.getElementById('source').value.includes('curve'));
    await page.keyboard.press('Escape');
    await page.click('#undo');
    await says(page, 'curve: step');
    await page.click('#undo');
    await page.click('#undo');
    assert.equal(await at.source(), flow);
    await at.close();
});

it('the bar and the list follow each other', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.selectOption('#theme', 'forest');
    await says(page, 'theme: forest');
    await at.drawn();
    await openSettings(page);
    await page.waitForFunction(() => inside.getElementById('setting-theme').value === 'forest');
    await field(page, 'theme').selectOption('dark');
    await says(page, 'theme: dark');
    await at.drawn();
    assert.equal(await page.inputValue('#theme'), 'dark');
    await at.close();
});

it('a narrow page has the list as a sheet under the drawing', async () => {
    const at = await site.open({ viewport: { width: 500, height: 900 } }), { page } = at;
    await page.click('#tab-code');
    await at.write(flow);
    await page.click('#style-open');
    const group = await page.locator('#style').boundingBox();
    assert.ok(group.x >= 0 && group.x + group.width <= 500);
    await openSettings(page);
    const list = await page.locator('#settings').boundingBox(), beta = await at.at('Beta');
    assert.ok(list.x >= 0 && list.x + list.width <= 500 && beta.y < list.y, 'The drawing is in sight');
    assert.equal(await page.evaluate(() => inside.getElementById('settings-list').scrollWidth <= inside.getElementById('settings-list').clientWidth), true);
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'style-open');
    await at.close();
});
