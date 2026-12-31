// <diagramma-editor> on another page than our own: embedded, twice, removed and added again, and under the policy that the guide names.
import assert from 'node:assert/strict';
import { after, before, it } from 'node:test';
import { start, strictPolicy } from './page.mjs';

let site;
before(async () => { site = await start(); }, { timeout: 660_000 });
after(() => site?.stop());

const flow = 'flowchart LR\n  a[Alpha] --> b[Beta]\n';
const one = `<h1>Host</h1><diagramma-editor id="one" value="${flow}"></diagramma-editor><p>After</p>`;
const wasm = !!process.env.EDITOR_WASM;
const texts = (page, id = 'one') => page.evaluate(id => [...document.getElementById(id).shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].map(t => t.textContent.trim()), id);
const events = (page, name) => page.evaluate(name => events.filter(e => e.name === name).map(e => e.detail), name);
it('is a part of a page: its own size and styles, and nothing kept', async () => {
    const at = await site.embed(`<div id="room">${one}</div>`, { css: '#room { width: 620px; transform: translate(40px, 10px); } button { background: red !important; } diagramma-editor { height: 460px; --diagramma-accent: #7a1fa2; }' }), { page } = at;
    assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
    const box = await page.locator('#one').boundingBox();
    assert.deepEqual([box.width, box.height], [620, 460]);
    // Small in a wide window: tabs, as on a phone.
    assert.equal(await page.locator('#tab-code').isVisible(), true);
    assert.equal(await page.locator('#code-pane').isVisible(), false);
    assert.equal(await page.evaluate(() => getComputedStyle(document.querySelector('#one').shadowRoot.getElementById('export')).backgroundColor), 'rgb(122, 31, 162)');
    // The menu opens at its button though the page moves the editor.
    await page.locator('#stage').focus();
    await page.keyboard.press('ArrowRight');
    await page.waitForSelector('#tools:not([hidden])');
    await page.locator('#tools button[aria-label*="olour"]').click();
    const button = await page.locator('#tools button[aria-label*="olour"]').boundingBox(), menu = await page.locator('#menu').boundingBox();
    assert.ok(Math.abs(menu.y - button.y) < 260 && menu.x <= button.x + 1 && menu.x + menu.width > button.x, JSON.stringify({ button, menu }));
    await page.keyboard.press('Escape');
    assert.deepEqual(await page.evaluate(() => [localStorage.length, sessionStorage.length, document.cookie, location.hash]), [0, 0, '', '']);
    await at.close();
});

it('works twice on one page', async () => {
    const at = await site.embed(`<diagramma-editor id="one" value="${flow}"></diagramma-editor><diagramma-editor id="two" value="pie\n  &quot;Pears&quot; : 3"></diagramma-editor>`), { page } = at;
    assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
    assert.ok((await texts(page, 'two')).some(text => /Pears/.test(text)));
    await page.locator('#two #source').fill('flowchart LR\n  x[Second]\n');
    await page.evaluate(() => document.getElementById('two').settled());
    assert.deepEqual(await texts(page, 'two'), ['Second']);
    assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
    // A key is for the editor that has the focus.
    await page.locator('#two #source').focus();
    await page.keyboard.press('Control+k');
    assert.equal(await page.locator('#two #gallery').isVisible(), true);
    assert.equal(await page.locator('#one #gallery').isVisible(), false);
    assert.deepEqual([...new Set(await page.evaluate(() => events.filter(e => e.name === 'change').map(e => e.id)))], ['two']);
    await at.close();
});

it('two editors can share one engine', async () => {
    const at = await site.embed('<p>None yet</p>'), { page } = at;
    const drawn = await page.evaluate(async wasm => {
        const { Engine } = await import('./element/diagramma-editor.mjs');
        const engine = wasm ? new Engine() : prepare({}).engine;
        const all = ['One', 'Two', 'Three'].map(name => Object.assign(document.createElement('diagramma-editor'), { engine, value: `flowchart LR\n  a[${name}]\n` }));
        document.body.append(...all);
        await Promise.all(all.map(editor => editor.settled()));
        all[0].remove();
        await new Promise(done => setTimeout(done, 20));
        all[1].value = 'flowchart LR\n  a[Again]\n';
        await all[1].settled();
        return all.map(editor => editor.shadowRoot.querySelector('.drawing-holder').shadowRoot.querySelector('text').textContent);
    }, wasm);
    assert.deepEqual(drawn, ['One', 'Again', 'Three']);
    await at.close();
});

it('leaves nothing behind when it is removed, and works when it comes back', async () => {
    const at = await site.embed(one, {
        before: () => {
            // Every listener of the editor on the window, the document and the media queries, and every worker. The tests' browser has its own.
            const open = window.open_ = new Set(), add = EventTarget.prototype.addEventListener, remove = EventTarget.prototype.removeEventListener;
            const global = target => target === window || target === document || target instanceof MediaQueryList;
            EventTarget.prototype.addEventListener = function (name, listener, options) {
                if (global(this ?? window) && new Error().stack.includes('/element/')) { const entry = { name, listener }; open.add(entry); options?.signal?.addEventListener('abort', () => open.delete(entry)); }
                return add.call(this ?? window, name, listener, options);
            };
            EventTarget.prototype.removeEventListener = function (name, listener, options) {
                if (global(this ?? window)) for (const entry of open) if (entry.name === name && entry.listener === listener) open.delete(entry);
                return remove.call(this ?? window, name, listener, options);
            };
            window.workers = 0;
            window.Worker = class extends Worker {
                constructor(...all) { super(...all); window.workers++; }
                terminate() { window.workers--; super.terminate(); }
            };
        },
    }), { page } = at;
    await page.locator('#source').fill(flow.replace('Beta', 'Gamma'));
    await page.evaluate(() => document.getElementById('one').settled());
    // The listeners of an open menu go as well.
    await page.locator('#stage').focus();
    await page.keyboard.press('ArrowRight');
    await page.locator('#tools button[aria-label*="olour"]').click();
    assert.ok(await page.evaluate(() => [...open_].some(e => e.name === 'pointerdown')));
    await page.evaluate(() => document.getElementById('one').show('export'));
    assert.equal(await page.evaluate(() => workers), wasm ? 1 : 0);
    const left = await page.evaluate(async () => {
        window.kept = document.getElementById('one');
        kept.remove();
        await new Promise(done => setTimeout(done, 50));
        return { listeners: [...open_].map(e => e.name), workers };
    });
    assert.deepEqual(left, { listeners: [], workers: 0 });
    await page.evaluate(async () => { document.body.append(kept); await kept.settled(); });
    assert.deepEqual(await texts(page), ['Alpha', 'Gamma']);
    assert.equal(await page.locator('#export-dialog').isVisible(), false);
    await page.locator('#source').fill(flow.replace('Beta', 'Delta'));
    await page.evaluate(() => document.getElementById('one').settled());
    assert.deepEqual(await texts(page), ['Alpha', 'Delta']);
    // Moved at once: the same editor goes on.
    await page.evaluate(async () => { document.body.prepend(kept); await kept.settled(); });
    assert.equal(await page.evaluate(() => workers), wasm ? 1 : 0);
    await at.close();
});

it('a source from outside keeps the selection and is no change; what the reader does is one, with its smallest range', async () => {
    const at = await site.embed(one), { page } = at;
    await page.evaluate(async () => {
        const editor = document.getElementById('one'), area = editor.shadowRoot.getElementById('source');
        area.focus();
        const at = editor.value.indexOf('Beta');
        area.setSelectionRange(at, at + 4);
        editor.value = '%% new first line\r\n' + editor.value.replace('Alpha', 'A');
        await editor.settled();
    });
    assert.equal(await page.evaluate(() => { const area = document.getElementById('one').shadowRoot.getElementById('source'); return area.value.slice(area.selectionStart, area.selectionEnd); }), 'Beta');
    assert.deepEqual(await events(page, 'change'), []);
    assert.deepEqual(await texts(page), ['A', 'Beta']);
    await page.keyboard.press('End');
    await page.keyboard.type('!');
    await page.evaluate(() => { document.getElementById('one').shadowRoot.getElementById('source').value; return document.getElementById('one').settled(); });
    const [change] = await events(page, 'change'), value = await page.evaluate(() => document.getElementById('one').value);
    assert.equal(change.value, value);
    const line = '  a[A] --> b[Beta]'.length;
    assert.deepEqual({ ...change, value: '' }, { value: '', start: value.indexOf('!'), length: 0, text: '!', from: { line: 2, character: line }, to: { line: 2, character: line }, isTyped: true });
    // By mouse: a rename is a change of the label alone.
    await page.evaluate(async () => { events.length = 0; const editor = document.getElementById('one'); editor.value = 'flowchart LR\n  a[Alpha] --> b[Beta 😀]\n'; await editor.settled(); });
    await page.locator('#stage').focus();
    await page.keyboard.press('ArrowRight');
    await page.keyboard.press('Enter');
    await page.keyboard.press('Control+a');
    await page.keyboard.type('Omega');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /Omega/.test(document.getElementById('one').value));
    const renamed = (await events(page, 'change')).at(-1);
    assert.equal(renamed.value, 'flowchart LR\n  a["Omega"] --> b[Beta 😀]\n');
    assert.deepEqual([renamed.start, renamed.length, renamed.text, renamed.from], [17, 5, '"Omega"', { line: 1, character: 4 }]);
    await at.close();
});

it('with no-undo the undo is the page’s', async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" no-undo')), { page } = at;
    assert.equal(await page.locator('#undo').isVisible(), false);
    await page.locator('#source').focus();
    await page.keyboard.type('%% ');
    await page.evaluate(() => { window.keys = []; addEventListener('keydown', event => keys.push([event.key, event.defaultPrevented])); });
    const typed = await page.evaluate(() => document.getElementById('one').value);
    await page.keyboard.press('Control+z');
    assert.equal(await page.evaluate(() => document.getElementById('one').value), typed);
    assert.deepEqual((await page.evaluate(() => keys)).at(-1), ['z', false]);
    assert.equal(await page.evaluate(() => { const editor = document.getElementById('one'); editor.undo(); return editor.canUndo; }), false);
    await at.close();
});

it('read-only: seen and exported, not changed', async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" readonly')), { page } = at;
    for (const id of ['undo', 'templates', 'style', 'palette']) assert.equal(await page.locator(`#${id}`).isVisible(), false, id);
    assert.equal(await page.locator('#export').isVisible(), true);
    await page.locator('#source').focus();
    await page.keyboard.type('x');
    await page.keyboard.press('Enter');
    await page.locator('#stage').focus();
    await page.keyboard.press('ArrowRight');
    await page.keyboard.press('Delete');
    await page.keyboard.press('n');
    await page.evaluate(() => document.getElementById('one').settled());
    assert.equal(await page.evaluate(() => document.getElementById('one').value), flow);
    assert.deepEqual(await events(page, 'change'), []);
    await at.close();
});

it('each panel can be left out, also while it runs', async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" panels=""')), { page } = at;
    const seen = () => page.evaluate(() => ['code-pane', 'palette', 'templates', 'export', 'style', 'drawing-pane'].filter(id => document.getElementById('one').shadowRoot.getElementById(id).checkVisibility()));
    const show = panels => page.evaluate(async panels => { const editor = document.getElementById('one'); editor.panels = panels; await editor.settled(); }, panels);
    await page.setViewportSize({ width: 1500, height: 820 });
    assert.deepEqual(await seen(), ['drawing-pane']);
    const width = await page.locator('#stage').evaluate(stage => stage.clientWidth);
    assert.ok(width > 1400, String(width));
    await show(['designer']);
    assert.deepEqual(await seen(), ['palette', 'style', 'drawing-pane']);
    await show('code export');
    assert.deepEqual(await seen(), ['code-pane', 'export', 'drawing-pane']);
    assert.equal(await page.locator('#code-views').isVisible(), false);
    // C# alone, for a page that only shows how a diagram is built.
    await show('csharp');
    assert.deepEqual(await seen(), ['code-pane', 'drawing-pane']);
    await page.waitForFunction(() => document.getElementById('one').shadowRoot.querySelector('#csharp-code code').textContent.includes('Alpha'));
    assert.equal(await page.locator('#source').isVisible(), false);
    await show('templates');
    assert.deepEqual(await seen(), ['templates', 'drawing-pane']);
    await page.keyboard.press('Control+e');
    assert.equal(await page.locator('#export-dialog').isVisible(), false);
    await page.locator('#templates').click();
    await page.locator('.card').first().click();
    await page.waitForFunction(() => events.some(e => e.name === 'change'));
    await at.close();
});

it('tells what is selected and what is wrong, and shows a place of the source', async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" panels="designer"')), { page } = at;
    await page.locator('#stage').focus();
    await page.keyboard.press('ArrowRight');
    const [selected] = await events(page, 'elementselect');
    assert.equal(selected.kind, 'element');
    assert.match(flow.slice(selected.start, selected.start + selected.length), /^(?:a\[Alpha\]|b\[Beta\])$/);
    await page.evaluate(() => { events.length = 0; });
    await page.evaluate(async at => { const editor = document.getElementById('one'); editor.showPosition(at); await editor.settled(); }, flow.indexOf('Beta'));
    assert.equal(await page.locator('#details textarea').inputValue(), 'Beta');
    assert.deepEqual(await events(page, 'elementselect'), []);
    // Asked for before the drawing is there: shown when it is.
    await page.evaluate(async () => { const editor = document.getElementById('one'); editor.value = editor.value.replace('Alpha', 'First'); editor.showPosition(editor.value.indexOf('First')); await editor.settled(); });
    assert.equal(await page.locator('#details textarea').inputValue(), 'First');
    await page.evaluate(async () => { const editor = document.getElementById('one'); editor.value = 'flowchart LR\n  a[Alpha --> b'; await editor.settled(); });
    const wrong = (await events(page, 'diagnostics')).at(-1);
    assert.equal(wrong.value, 'flowchart LR\n  a[Alpha --> b');
    assert.ok(wrong.diagnostics.some(d => d.severity === 'error' && d.code === 'UnbalancedBracket' && d.id === 'DGM102' && d.line === 2), JSON.stringify(wrong));
    await at.close();
});

it('exports by a call, and a page can take the files', async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" file-name="My plan"')), { page } = at;
    const got = await page.evaluate(async () => {
        const editor = document.getElementById('one'), png = await editor.export('png', { scale: 1 });
        const wrong = [];
        for (const kind of ['nothing', 'constructor']) await editor.export(kind).catch(error => wrong.push(error.name));
        const answer = { svg: (await editor.export('svg')).slice(0, 4), png: [...png.subarray(1, 4)], text: await editor.export('text', { ascii: true }), csharp: (await editor.export('csharp')).code.includes('Alpha'), mermaid: await editor.export('mermaid'), wrong };
        answer.kept = [await editor.export('svg'), await editor.export('svg', { includeSource: false })].map(svg => svg.includes('<metadata>'));
        editor.value = 'flowchart LR\n  a[';
        answer.broken = await editor.export('svg').catch(error => error.message);
        editor.value = answer.mermaid;
        await editor.settled();
        editor.addEventListener('save', event => { event.preventDefault(); window.file = event.detail; });
        return answer;
    });
    assert.deepEqual({ ...got, text: /Alpha/.test(got.text), broken: got.broken.length > 5 }, { svg: '<svg', png: [80, 78, 71], text: true, csharp: true, mermaid: flow, wrong: ['TypeError', 'TypeError'], kept: [true, false], broken: true });
    await page.locator('#export').click();
    assert.equal(await page.locator('#export-link').count(), 0);
    await page.getByRole('button', { name: 'Save SVG' }).click();
    assert.deepEqual(await page.evaluate(() => [file.name, file.type, file.data.slice(0, 4)]), ['My-plan.svg', 'image/svg+xml', '<svg']);
    await at.close();
});

it('without a worker the drawing is made on the page’s own thread, under the same policy', { skip: !wasm && 'needs WebAssembly' }, async () => {
    const at = await site.embed(one, { policy: strictPolicy.replace("worker-src 'self'", "worker-src 'none'") }), { page } = at;
    assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
    assert.equal(page.workers().length, 0);
    // What the browser says of the refused worker is all it may say.
    const refused = at.wrong.splice(0);
    assert.ok(refused.every(text => /worker/i.test(text)), refused.join('\n'));
    await at.close();
});

for (const where of ['in a worker', 'on the page’s own thread']) {
    it(`a part of the module loads at its first use, ${where}: the drawing goes on meanwhile, and a part that does not come is asked for again`, { skip: !wasm && 'needs WebAssembly' }, async () => {
        const at = await site.embed(one, { before: where === 'in a worker' ? null : () => { delete window.Worker; } }), { page } = at;
        const asked = [];
        let come;
        const wait = new Promise(resolve => { come = resolve; });
        await page.context().route('**/*.lazy.wasm', async route => {
            asked.push(new URL(route.request().url()).pathname);
            if (asked.length === 1) return route.abort();
            await wait;
            return route.continue();
        });
        assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
        assert.match(await page.evaluate(() => document.getElementById('one').export('text').catch(error => error.message)), /a part of the editor could not be loaded\. Try again/);
        await page.evaluate(() => { window.late = document.getElementById('one').export('text'); });
        for (const end = Date.now() + 6000; asked.length < 2 && Date.now() < end;) await page.waitForTimeout(20);
        assert.equal(asked.length, 2, 'the part is asked for again');
        await page.evaluate(() => { const editor = document.getElementById('one'); editor.value = 'flowchart LR\n  c[Gamma]\n'; return editor.settled(); });
        assert.deepEqual(await texts(page), ['Gamma']);
        come();
        assert.match(await page.evaluate(() => window.late), /Alpha/);
        assert.match(await page.evaluate(() => document.getElementById('one').export('text')), /Gamma/);
        assert.equal(asked.length, 2);
        // The browser itself writes the file that did not come.
        assert.ok(at.wrong.every(text => /Failed to load resource/.test(text)), at.wrong.join('\n'));
        at.wrong.length = 0;
        await at.close();
    });
}

it('its files can lie at another address', { skip: !wasm && 'needs WebAssembly' }, async () => {
    const at = await site.embed(one.replace('id="one"', 'id="one" base="/elsewhere/"'), {
        // The same files under a second name.
        also: ['**/elsewhere/**', url => url.replace('/elsewhere/', '/element/')],
    }), { page } = at;
    assert.deepEqual(await texts(page), ['Alpha', 'Beta']);
    const asked = await page.evaluate(() => performance.getEntriesByType('resource').map(entry => new URL(entry.name).pathname));
    for (const file of ['/elsewhere/editor.css', '/elsewhere/worker.mjs', '/elsewhere/templates/index.json']) assert.ok(asked.includes(file), `${file} in ${asked}`);
    await at.close();
});

it('our own page takes the colours and the theme of a site around it', async () => {
    const at = await site.embed('<iframe id="frame" src="./index.html" width="900" height="600"></iframe>'.replace('index.html', `index.html${wasm ? '' : '?dev'}`), {
        policy: strictPolicy + "; frame-src 'self'", css: ':root { --accent: #123456; --button-ink: #fedcba; }', before: () => { if (window.top === window) document.addEventListener('DOMContentLoaded', () => { document.documentElement.dataset.theme = 'dark'; }); },
    }), { page } = at;
    const frame = page.frames().find(f => f.url().includes('index.html'));
    await frame.waitForSelector('html[data-ready]');
    const look = () => frame.evaluate(() => { const editor = document.querySelector('diagramma-editor'), styles = getComputedStyle(editor.shadowRoot.getElementById('export')); return [editor.theme, styles.backgroundColor, styles.color]; });
    assert.deepEqual(await look(), ['dark', 'rgb(18, 52, 86)', 'rgb(254, 220, 186)']);
    await page.evaluate(() => { document.documentElement.dataset.theme = 'light'; });
    await frame.waitForFunction(() => document.querySelector('diagramma-editor').theme === 'light');
    await at.close();
});

it('C# beside the drawing follows the text and the drawing, and is made only while it is seen', async () => {
    const at = await site.embed(one), { page } = at;
    await page.setViewportSize({ width: 1400, height: 820 });
    await page.evaluate(() => {
        window.asked = 0;
        const editor = document.getElementById('one'), { engine } = editor, write = engine.csharp.bind(engine);
        engine.csharp = (...args) => { asked++; return write(...args); };
        editor.addEventListener('codeview', event => events.push({ name: 'codeview', detail: event.detail }));
    });
    const code = () => page.locator('#csharp-code code').textContent(), has = word => page.waitForFunction(word => document.getElementById('one').shadowRoot.querySelector('#csharp-code code').textContent.includes(word), word);
    const set = value => page.evaluate(async value => { const editor = document.getElementById('one'); editor.value = value; await editor.settled(); }, value);
    await set('flowchart LR\n  a[Alpha] --> b[Gamma]\n');
    assert.equal(await page.evaluate(() => asked), 0);

    await page.getByRole('button', { name: 'C#', exact: true }).click();
    await has('Gamma');
    assert.deepEqual([await page.locator('#source').isVisible(), await page.locator('#csharp-notes').isVisible(), await events(page, 'codeview')], [false, false, [{ codeView: 'csharp' }]]);
    // A name changed in the drawing.
    await page.evaluate(() => { const editor = document.getElementById('one'); editor.showPosition(editor.value.indexOf('Gamma')); });
    await page.locator('#details textarea').fill('Delta');
    await page.locator('#details textarea').blur();
    await has('Delta');
    assert.match(await page.locator('#csharp-code .is-here').evaluate(here => here.getRootNode().querySelector('.csharp-ink').textContent.split('\n')[(here.offsetTop - 10) / 20]), /"Delta"/);

    // What no builder has a call for is said, and marked.
    await set('flowchart LR\n  a[Alpha] e1@--> b[Gamma]\n');
    await has('.Raw(');
    assert.match(await page.locator('#csharp-notes').textContent(), /raw Mermaid text/);
    assert.ok(await page.locator('#csharp-code .is-raw').count() > 0);

    // A mistake keeps the C# from before it, and says so.
    const before = await code();
    await set('flowchart LR\n  a[Alpha');
    assert.match(await page.locator('#csharp-message').textContent(), /mistake/);
    assert.equal(await code(), before);

    // Both: the text can be typed in, and the C# follows. Back in Mermaid nothing is asked.
    await page.getByRole('button', { name: 'Both' }).click();
    await page.locator('#source').fill(flow);
    await has('Beta');
    assert.equal(await page.locator('#csharp-message').isVisible(), false);
    await page.getByRole('button', { name: 'Mermaid', exact: true }).click();
    const asked = await page.evaluate(() => window.asked);
    await set('flowchart LR\n  a[Alpha] --> b[Omega]\n');
    assert.equal(await page.evaluate(() => window.asked), asked);
    await at.close();
});

it('C# on a phone has a tab, by keyboard too', async () => {
    const at = await site.embed(one), { page } = at;
    await page.setViewportSize({ width: 480, height: 760 });
    await page.locator('#tab-csharp').click();
    await page.waitForFunction(() => document.getElementById('one').shadowRoot.querySelector('#csharp-code code').textContent.includes('Alpha'));
    await page.keyboard.press('ArrowLeft');
    const state = () => page.evaluate(() => { const root = document.getElementById('one').shadowRoot; return [root.activeElement.id, root.getElementById('source').checkVisibility(), root.getElementById('csharp').checkVisibility(), document.getElementById('one').codeView]; });
    assert.deepEqual(await state(), ['tab-code', true, false, 'mermaid']);
    await page.keyboard.press('ArrowLeft');
    assert.equal((await state())[0], 'tab-drawing');
    await at.close();
});
