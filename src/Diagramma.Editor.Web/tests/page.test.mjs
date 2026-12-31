// The page around the designer: typing, mistakes, templates, links, files, drafts, keys and small screens.
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { after, before, test } from 'node:test';
import { root, start } from './page.mjs';

let site;
before(async () => { site = await start(); }, { timeout: 600_000 });
after(() => site?.stop());
const it = (name, work, options = {}) => test(name, { timeout: 25_000, ...options }, work);
const flow = 'flowchart LR\n  a[Alpha] --> b[Beta]\n';

it('typing draws, and indents', async () => {
    const at = await site.open(), { page } = at;
    await page.fill('#source', '');
    await page.focus('#source');
    await page.keyboard.type('flowchart LR\nsubgraph g\na[One] --> b[Two]\n');
    await page.keyboard.press('Shift+Tab');
    await page.keyboard.type('end');
    await at.drawn();
    assert.equal(await at.source(), 'flowchart LR\nsubgraph g\n  a[One] --> b[Two]\nend');
    await at.at('Two');
    await at.close();
});

it('the colours lie exactly under the letters, with tabs, wide letters and long lines', async () => {
    const at = await site.open(), { page } = at;
    const text = `flowchart LR\n\ta["漢字 und \u{1F680} é"] --> b["${'long '.repeat(80)}"]\n${'  c --> d\n'.repeat(300)}`;
    await at.write(text);
    await page.evaluate(() => inside.getElementById('source').scrollTo(0, 0));
    await page.waitForSelector('.ink [data-line="1"]');
    const same = await page.evaluate(() => {
        // The pane's own scroll size says how wide its longest line is: as wide as the coloured one with the space before it.
        const area = inside.getElementById('source'), row = inside.querySelector('.ink [data-line="1"]'), range = document.createRange();
        range.selectNodeContents(row);
        return [range.getBoundingClientRect().width + 4, area.scrollWidth, area.scrollHeight, area.value.split('\n').length];
    });
    assert.ok(Math.abs(same[0] - same[1]) < 1, String(same));
    assert.equal(same[2], same[3] * 20 + 16);
    await at.close();
});

it('a mistake is marked at its place, listed, and keeps the last good drawing', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await at.write(`${flow}  c[Open --> d\n`);
    assert.ok(await page.locator('.ink [data-line="2"] .is-error').count() > 0);
    assert.ok(await page.locator('#stage.is-stale').count());
    await at.at('Alpha');
    await page.locator('.problem').first().click();
    const line = await page.evaluate(() => { const s = inside.getElementById('source'); return s.value.slice(0, s.selectionStart).split('\n').length; });
    assert.equal(line, 3);
    await at.write(flow);
    assert.equal(await page.locator('#problems').isVisible(), false);
    assert.equal(await page.locator('#stage.is-stale').count(), 0);
    await at.close();
});

it('offers a correction at the message and in the line, and makes it in one step', async () => {
    const at = await site.open({ source: flow }), { page } = at, wrong = 'flowchart LR\nsubgraph Shop\n  A --> B\n  B -> C\n';
    const text = () => page.evaluate(() => inside.getElementById('source').value);
    await at.write(wrong);
    await page.locator('#problem-list .fix').first().waitFor();
    assert.deepEqual((await page.locator('#problem-list .fix').allTextContents()).sort(), ["Add 'end'", "Change to '-->'"]);
    assert.equal(await text(), wrong);

    // By key: the caret goes to the line with the mistake, and to the button beside it.
    await page.evaluate(() => { const s = inside.getElementById('source'); s.focus(); s.setSelectionRange(45, 45); });
    await page.locator('.code-fixes .fix').waitFor();
    await page.keyboard.press('Control+.');
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => inside.activeElement.id), 'source');
    await page.keyboard.press('Control+.');
    await page.keyboard.press('Enter');
    assert.equal(await text(), wrong.replace('B -> C', 'B --> C'));
    await page.locator('#undo').click();
    assert.equal(await text(), wrong);

    // By mouse, at the message.
    await page.locator('#problem-list .fix', { hasText: "Add 'end'" }).click();
    assert.equal(await text(), 'flowchart LR\nsubgraph Shop\n  A --> B\n  B -> C\nend\n');
    await page.locator('#problem-list .fix', { hasText: '-->' }).click();
    await page.waitForFunction(() => inside.querySelectorAll('.fix').length === 0 && !inside.querySelector('#stage.is-stale'));
    await at.at('Shop');

    // A choice, and nothing to press where the text is only read.
    await at.write('erDiagram\n  Customer --> Order : places\n');
    await page.waitForFunction(() => inside.querySelectorAll('#problem-list .fix').length === 3);
    await page.evaluate(() => { inside.host.readOnly = true; });
    await page.waitForFunction(() => inside.querySelectorAll('.fix').length === 0);
    await at.close();
});

it('each template of every type draws without a remark', async () => {
    const index = JSON.parse(await readFile(`${root}wwwroot/element/templates/index.json`, 'utf8')), wrong = [];
    const at = await site.open(), { page } = at;
    for (const { file, type } of index.templates) {
        const source = await readFile(`${root}wwwroot/element/templates/${file}`, 'utf8');
        const answer = await page.evaluate(async text => document.querySelector('diagramma-editor').engine.render(text), source);
        if (!answer.svg || answer.type !== type || answer.diagnostics.length) wrong.push(`${file}: ${answer.type} ${answer.diagnostics.map(d => d.message)}`);
    }
    assert.deepEqual(wrong, []);
    await at.close();
    for (const { id } of index.types) assert.ok(index.templates.filter(t => t.type === id).length >= 2, id);
});

it('the gallery finds, filters, draws and opens a template as a new draft', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.keyboard.press('Control+k');
    await page.waitForSelector('.thumb img');
    await page.getByLabel('Search templates').fill('binary');
    assert.equal(await page.locator('.card').count(), 1);
    await page.getByLabel('Search templates').fill('');
    await page.locator('.type', { hasText: 'Gantt' }).click();
    assert.equal(await page.locator('.card').count(), 3);
    await page.locator('.card').first().click();
    await page.waitForFunction(() => inside.getElementById('source').value.startsWith('gantt'));
    await at.drawn();
    await page.click('#drafts');
    assert.equal(await page.locator('.draft-row').count(), 2);
    await page.locator('.draft-row', { hasText: 'My first diagram' }).locator('.menu-item').click();
    await at.drawn();
    assert.equal(await at.source(), flow);
    await at.close();
});

it('Ctrl S takes the name that is being typed into the link', async () => {
    const at = await site.open({ source: flow, permissions: ['clipboard-read', 'clipboard-write'] }), { page } = at;
    await page.waitForFunction(() => [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].some(text => text.textContent.trim() === 'Beta'));
    await page.locator('.drawing-holder text', { hasText: 'Beta' }).first().click();
    await page.keyboard.press('Enter');
    await page.locator('.rename').fill('Delta');
    await page.keyboard.press('Control+s');
    await page.waitForSelector('#toast:not([hidden])');
    assert.match(await page.evaluate(() => inside.getElementById('source').value), /Delta/);
    assert.equal(await page.locator('.rename').count(), 0);
    await at.close();
});

it('a link holds the diagram and opens beside the reader’s own', async () => {
    const text = 'flowchart LR\n  a["Grüße, 漢字 & <b>"] --> b\n';
    const at = await site.open({ source: text, permissions: ['clipboard-read', 'clipboard-write'] }), { page } = at;
    await page.click('#share');
    await page.getByRole('menuitem', { name: 'Copy link' }).click();
    await page.waitForSelector('#toast:not([hidden])');
    const link = new URL(await page.evaluate(() => navigator.clipboard.readText()));
    assert.match(link.hash, /^#d=[\w-]+$/);
    assert.doesNotMatch(link.search, /d=/);
    await at.close();
    const other = await site.open({ source: flow });
    await other.page.waitForTimeout(350);
    await other.page.goto('about:blank');
    await other.page.goto(link.href);
    await other.page.waitForFunction(wanted => inside.getElementById('source')?.value === wanted, text);
    assert.equal(new URL(other.page.url()).hash, '');
    await other.page.click('#drafts');
    assert.equal(await other.page.locator('.draft-row').count(), 2);
    await other.close();
    const broken = await site.open({ hash: '#d=AAAA_broken' });
    assert.match(await broken.page.locator('#toast').innerText(), /damaged/);
    await broken.close();
});

it('every export gives a file', async () => {
    const at = await site.open({ source: flow, permissions: ['clipboard-read', 'clipboard-write'] }), { page } = at;
    await page.keyboard.press('Control+e');
    const file = async (tab, button = 'Save') => {
        await page.locator('#export-kinds').getByRole('tab', { name: tab }).click();
        await page.waitForSelector('#export-panel:not(:has([aria-busy]))');
        const [download] = await Promise.all([page.waitForEvent('download'), page.locator('#export-panel').getByRole('button', { name: button }).click()]);
        return { name: download.suggestedFilename(), data: await readFile(await download.path()) };
    };
    await page.waitForSelector('#export-panel img');
    const svg = await file('SVG');
    assert.match(svg.name, /\.svg$/);
    assert.match(String(svg.data), /<svg[^]*Alpha/);
    const widths = [];
    for (const size of ['1x', '4x']) {
        await page.locator('#export-kinds').getByRole('tab', { name: 'PNG' }).click();
        await page.getByRole('radio', { name: size }).check();
        await page.waitForSelector('#export-panel:not(:has([aria-busy]))');
        const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Save PNG' }).click()]);
        widths.push((await readFile(await download.path())).readUInt32BE(16));
    }
    assert.ok(Math.abs(widths[1] - 4 * widths[0]) <= 4, String(widths));
    const text = await file('Terminal text');
    assert.match(String(text.data), /[─│][^]*Alpha|Alpha[^]*[─│]/);
    await page.getByRole('radio', { name: 'ASCII' }).check();
    await page.waitForFunction(() => /\+-/.test(inside.querySelector('#export-panel pre').textContent) && !/[─│]/.test(inside.querySelector('#export-panel pre').textContent));
    await page.locator('#export-kinds').getByRole('tab', { name: 'Terminal picture' }).click();
    for (const [name, begin] of [['Sixel', '\x1bP'], ['Kitty', '\x1b_G'], ['iTerm2', '\x1b]1337']]) {
        await page.getByRole('radio', { name }).check();
        const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Save as a file' }).click()]);
        assert.ok(String(await readFile(await download.path())).startsWith(begin), name);
    }
    assert.equal(String((await file('Mermaid')).data), flow);
    await page.locator('#export-kinds').getByRole('tab', { name: 'Link' }).click();
    await page.waitForFunction(() => inside.querySelector('.link-text').value.includes('#d='));
    await at.close();
});

it('C# with colours', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.keyboard.press('Control+e');
    await page.locator('#export-kinds').getByRole('tab', { name: 'C#' }).click();
    await page.waitForSelector('#export-panel .t-string');
    const program = await page.locator('#export-panel pre').innerText();
    assert.match(program, /Alpha/);
    // Names of types and namespaces, which WebAssembly does not know at run time.
    assert.match(program, /^using Diagramma\.Mermaid;$/m);
    assert.match(program, /DiagramDirection\.LeftToRight/);
    await at.close();
});

it('theme and direction are written into the source, and undone', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.selectOption('#direction', 'TB');
    await page.waitForFunction(() => /flowchart T[BD]/.test(inside.getElementById('source').value));
    await at.drawn();
    await page.selectOption('#theme', 'forest');
    await page.waitForFunction(() => /theme: forest/.test(inside.getElementById('source').value));
    await at.drawn();
    assert.equal(await page.inputValue('#theme'), 'forest');
    await page.click('#undo');
    await page.click('#undo');
    await at.drawn();
    assert.equal(await at.source(), flow);
    await at.close();
});

it('the draft is there after a reload, and undo works in the code', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    await page.focus('#source');
    await page.keyboard.press('Control+End');
    await page.keyboard.type('  b --> c');
    await page.keyboard.press('Control+z');
    assert.equal(await at.source(), flow);
    await page.keyboard.press('Control+Shift+z');
    assert.equal(await at.source(), `${flow}  b --> c`);
    await page.reload();
    await page.waitForSelector('html[data-ready]');
    assert.equal(await at.source(), `${flow}  b --> c`);
    await at.close();
});

it('works when the browser refuses storage, and says so', async () => {
    const at = await site.open({ before: () => Object.defineProperty(window, 'localStorage', { get() { throw new DOMException('no', 'SecurityError'); } }) }), { page } = at;
    await page.click('#code-toggle');
    await at.write(flow);
    await page.waitForFunction(() => /Not saved/.test(document.getElementById('saved').textContent));
    await at.close();
});

it('find counts and moves on', async () => {
    const at = await site.open({ source: 'flowchart LR\n  one --> two\n  two --> one\n' }), { page } = at;
    await page.focus('#source');
    await page.keyboard.press('Control+f');
    await page.keyboard.type('two');
    assert.equal(await page.locator('#find-count').innerText(), '1 of 2');
    await page.keyboard.press('Enter');
    assert.equal(await page.locator('#find-count').innerText(), '2 of 2');
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(() => { const s = inside.getElementById('source'); return s.value.slice(s.selectionStart, s.selectionEnd); }), 'two');
    await at.close();
});

it('wheel and buttons zoom, a drag moves, and Fit brings it back', async () => {
    const at = await site.open({ source: flow }), { page } = at, before = await at.at('Alpha');
    await page.click('#zoom-in');
    assert.notDeepEqual(await at.at('Alpha'), before);
    const stage = await page.locator('#stage').boundingBox();
    const from = { x: stage.x + stage.width / 2, y: stage.y + stage.height - 40 }, old = await at.at('Alpha');
    await at.drag(from, { x: from.x + 50, y: from.y - 30 });
    const moved = await at.at('Alpha');
    assert.ok(Math.abs(moved.x - old.x - 50) < 2 && Math.abs(moved.y - old.y + 30) < 2);
    await page.mouse.wheel(0, 240);
    await page.click('#zoom-fit');
    const now = await at.at('Alpha');
    assert.ok(Math.abs(now.x - before.x) < 1 && Math.abs(now.y - before.y) < 1);
    await at.close();
});

it('a phone has tabs, no sideways scrolling, and the designer by touch', async () => {
    const at = await site.open({ viewport: { width: 390, height: 780 }, hasTouch: true, isMobile: true }), { page } = at;
    assert.equal(await page.locator('#code-pane').isVisible(), false);
    await page.locator('#tab-code').tap();
    await at.write(flow);
    await page.locator('#tab-drawing').tap();
    await page.waitForTimeout(100);
    const beta = await at.at('Beta');
    await page.touchscreen.tap(beta.x, beta.y);
    await page.waitForSelector('#tools:not([hidden])');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 390);
    await page.locator('#templates').tap();
    await page.waitForSelector('.card');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 390);
    await at.close();
});

it('every control has a name, and text has a contrast of 4.5 in light and dark', async () => {
    for (const colorScheme of ['light', 'dark']) {
        const at = await site.open({ source: flow, colorScheme }), { page } = at;
        await at.click('Beta');
        const wrong = await page.evaluate(() => {
            const out = [], canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
            const rgb = color => { canvas.clearRect(0, 0, 1, 1); canvas.fillStyle = color; canvas.fillRect(0, 0, 1, 1); return [...canvas.getImageData(0, 0, 1, 1).data]; };
            const light = c => { const [r, g, b] = c.map(v => (v /= 255) <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
            const behind = node => { for (; node; node = node.parentElement) { const c = rgb(getComputedStyle(node).backgroundColor); if (c[3] > 200) return c; } return [255, 255, 255, 255]; };
            for (const node of inside.querySelectorAll('button, input, select, textarea, [role=separator]')) {
                if (!node.checkVisibility()) continue;
                const name = node.getAttribute('aria-label') || node.labels?.[0]?.textContent || node.textContent;
                if (!name.trim()) out.push(`No name: ${node.outerHTML.slice(0, 120)}`);
            }
            for (const node of inside.querySelectorAll('.bar *, .code-pane *, .foot *, .details *, .palette *')) {
                if (!node.checkVisibility({ visibilityProperty: true }) || node.closest(':disabled, .hidden-text, select:disabled') || ![...node.childNodes].some(c => c.nodeType === 3 && c.data.trim()) || node.matches('option, textarea#source, optgroup')) continue;
                const a = light(rgb(getComputedStyle(node).color)), b = light(behind(node)), ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
                if (ratio < 4.5) out.push(`${ratio.toFixed(2)}: ${node.className} ${node.textContent.slice(0, 30)}`);
            }
            return out;
        });
        assert.deepEqual(wrong, [], colorScheme);
        await at.close();
    }
});

it('the bar fits at every width, with a long name too', async () => {
    const at = await site.open(), { page } = at, over = [];
    for (const name of ['My first diagram', 'A very long name of a diagram that goes on and on']) {
        await page.evaluate(name => { document.getElementById('draft-name').textContent = name; }, name);
        for (const width of [360, 760, 761, 840, 841, 1100, 1101, 1240, 1280, 1340, 1341, 1366, 1920]) {
            await page.setViewportSize({ width, height: 820 });
            const wide = await page.evaluate(() => inside.querySelector('.bar').scrollWidth);
            if (wide > width) over.push(`${width}: ${wide} (${name})`);
        }
    }
    assert.deepEqual(over, []);
    await at.close();
});

it('a new reader begins in the drawing, and the code comes and goes with its button', async () => {
    const at = await site.open({ asNew: true }), { page } = at, isShown = () => page.locator('#code-pane').isVisible();
    assert.equal(await isShown(), false);
    assert.equal(await page.locator('#theme').isVisible(), true);
    await page.click('#new');
    await page.locator('#empty').getByRole('button', { name: 'Decision' }).click();
    await page.locator('.rename').fill('Ready?');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => document.querySelector('diagramma-editor').value.includes('Ready?'));
    await at.drawn();
    await at.at('Ready?');
    await page.click('#undo');
    await page.click('#code-toggle');
    assert.equal(await isShown(), true);
    await page.reload();
    await page.waitForSelector('html[data-ready]');
    assert.equal(await isShown(), true);
    await page.click('#code-toggle');
    assert.equal(await isShown(), false);
    // What needs the code brings it.
    await page.keyboard.press('Control+f');
    assert.equal(await isShown(), true);
    await at.close();
});

it('the reader arranges the editor, by the menu and by dragging, and finds it so again', async () => {
    const at = await site.open({ source: flow }), { page } = at;
    const box = async id => { const { x, y, width, height } = await page.locator(id).boundingBox(); return { left: x, top: y, right: x + width, bottom: y + height }; };
    const choose = async name => { await page.click('#view'); await page.locator('#menu').getByText(name, { exact: true }).click(); };
    await choose('Right');
    assert.ok((await box('#code-pane')).left >= (await box('#drawing-pane')).right);
    await choose('Below');
    assert.ok((await box('#code-pane')).top >= (await box('#drawing-pane')).bottom);
    await page.focus('#split');
    const { top } = await box('#code-pane');
    await page.keyboard.press('ArrowUp');
    assert.ok((await box('#code-pane')).top < top);
    await choose('Panel left, shapes right');
    assert.ok((await box('.side')).right <= (await box('#stage')).left);
    assert.ok((await box('#palette')).left >= (await box('#stage')).right);
    await page.reload();
    await page.waitForSelector('html[data-ready]');
    assert.ok((await box('#code-pane')).top >= (await box('#drawing-pane')).bottom);
    await choose('Shapes');
    assert.equal(await page.locator('#palette').isVisible(), false);
    // Without its column the panel is a row that the small toolbar opens, and the style is in the bar.
    await choose('Panel');
    assert.equal(await page.locator('#theme').isVisible(), false);
    await page.click('#style-open');
    assert.equal(await page.locator('#theme').isVisible(), true);
    await page.keyboard.press('Escape');
    await choose('Drawing with the mouse');
    assert.deepEqual([await page.locator('#code-pane').isVisible(), await page.locator('#palette').isVisible(), await page.locator('#theme').isVisible()], [false, true, true]);
    await choose('Writing with a live preview');
    assert.deepEqual([await page.locator('#code-pane').isVisible(), await page.locator('#palette').isVisible(), await page.locator('#theme').isVisible()], [true, false, false]);
    await choose('Reset layout');
    assert.ok((await box('#code-pane')).right <= (await box('#drawing-pane')).left);
    // By its head to the right.
    const head = await box('.pane-head');
    await page.mouse.move((head.left + head.right) / 2, (head.top + head.bottom) / 2);
    await page.mouse.down();
    await page.mouse.move(1000, 300, { steps: 4 });
    assert.equal(await page.locator('#dock').isVisible(), true);
    await page.mouse.up();
    assert.equal(await page.locator('#dock').isVisible(), false);
    assert.ok((await box('#code-pane')).left >= (await box('#drawing-pane')).right);
    await at.close();
});
