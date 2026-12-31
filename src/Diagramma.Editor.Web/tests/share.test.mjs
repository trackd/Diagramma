// The Share menu: what goes to the clipboard, and that it works where it is pasted.
import assert from 'node:assert/strict';
import { after, before, it } from 'node:test';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); });
after(() => site?.stop());

const permissions = ['clipboard-read', 'clipboard-write'], source = 'flowchart LR\n  a["Grüße & <b>"] --> b[Beta]\n';
async function choose(page, name) {
    await page.click('#share');
    await page.getByRole('menuitem', { name }).click();
    await page.waitForSelector('#toast:not([hidden])');
}
const text = page => page.evaluate(() => navigator.clipboard.readText());

it('a picture goes with its link', async () => {
    const at = await site.open({ source, permissions }), { page } = at;
    await choose(page, 'Copy picture with link');
    const got = await page.evaluate(async () => {
        const [item] = await navigator.clipboard.read(), read = async type => (await item.getType(type));
        const node = new DOMParser().parseFromString(await (await read('text/html')).text(), 'text/html'), picture = await createImageBitmap(await read('image/png'));
        return { types: item.types, href: node.querySelector('a').href, image: node.querySelector('a > img').src.slice(0, 22), plain: await (await read('text/plain')).text(), width: picture.width, alt: node.querySelector('img').alt };
    });
    assert.deepEqual(got.types.toSorted(), ['image/png', 'text/html', 'text/plain']);
    assert.match(got.plain, /#d=[\w-]+$/);
    assert.equal(got.href, got.plain);
    assert.equal(got.image, 'data:image/png;base64,');
    assert.equal(got.alt, 'My first diagram');
    assert.ok(got.width > 200);
    await at.close();
});

it('HTML with the picture, and with the editor, holds the diagram', async () => {
    const at = await site.open({ source, permissions }), { page } = at;
    await choose(page, 'Copy as a picture');
    const html = await text(page), size = await page.evaluate(async html => {
        const image = new DOMParser().parseFromString(html, 'text/html').querySelector('img'), svg = new TextDecoder().decode(Uint8Array.from(atob(image.src.split(',')[1]), c => c.charCodeAt(0)));
        return { width: image.width, height: image.height, svg };
    }, html);
    assert.match(html, /^<img src="data:image\/svg\+xml;base64,[\w+/=]+" width="\d+" height="\d+" alt="My first diagram">$/);
    assert.ok(size.width > 100 && size.height > 20);
    assert.match(size.svg, /Grüße &amp; /);
    await page.keyboard.press('Escape');
    await choose(page, 'Copy as an editor');
    const given = await page.evaluate(html => {
        const node = new DOMParser().parseFromString(html, 'text/html').querySelector('diagramma-editor');
        return [node.getAttribute('value'), node.getAttribute('file-name')];
    }, await text(page));
    assert.deepEqual(given, [source, 'My first diagram']);
    await at.close();
});

it('says why there is no picture', async () => {
    const at = await site.open({ source: 'flowchart LR\n  a -->', permissions }), { page } = at;
    await choose(page, 'Copy picture with link');
    assert.match(await page.locator('#toast').textContent(), /mistake/);
    await at.close();
});
