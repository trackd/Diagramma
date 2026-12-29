// The designer: every change by mouse and by keyboard, for each type that can be changed by hand.
import assert from 'node:assert/strict';
import { after, before, test } from 'node:test';
import { start } from './page.mjs';

let site;
before(async () => { site = await start(); }, { timeout: 600_000 });
after(() => site?.stop());
const it = (name, work) => test(name, { timeout: 25_000 }, work);

// One small diagram per type: `a` and `b` are drawn words of two elements that a link joins, `kind` another kind of element, `link` another line.
const types = {
    flowchart: { source: 'flowchart LR\n  %% kept\n  a[Alpha] --> b[Beta]\n  c[Gamma]\n', a: 'Alpha', b: 'Beta', c: 'Gamma', kind: 'Decision', kindText: /b\{Beta\}|shape: diam/, line: 'Dotted arrow', lineText: /-\.->/ },
    sequence: { source: 'sequenceDiagram\n  %% kept\n  participant Alpha\n  participant Beta\n  participant Gamma\n  Alpha->>Beta: Hello\n', a: 'Alpha', b: 'Beta', c: 'Gamma', kind: 'Actor', kindText: /actor Beta/, line: 'Reply', lineText: /Alpha-->>Beta/ },
    class: { source: 'classDiagram\n  %% kept\n  class Alpha\n  class Beta\n  class Gamma\n  Alpha --> Beta\n', a: 'Alpha', b: 'Beta', c: 'Gamma', kind: 'Interface', kindText: /<<interface>>/i, line: 'Composition', lineText: /Alpha \*-- Beta/ },
    state: { source: 'stateDiagram-v2\n  %% kept\n  Alpha --> Beta\n  Beta --> Gamma\n', a: 'Alpha', b: 'Beta', c: 'Gamma', kind: 'Choice', kindText: /<<choice>>/ },
    er: { source: 'erDiagram\n  %% kept\n  ALPHA ||--o{ BETA : has\n  GAMMA {\n    int id\n  }\n', a: 'ALPHA', b: 'BETA', c: 'GAMMA', line: 'One to one', lineText: /ALPHA \|\|--\|\| BETA/ },
};
const only = process.env.EDITOR_TYPES?.split(',');
const handle = async (page, from) => {
    await from.hover();
    await page.waitForSelector('.handle');
    const box = await page.locator('.handle').last().boundingBox();
    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
};

for (const [type, one] of Object.entries(types)) {
    if (only && !only.includes(type)) continue;
    const open = () => site.open({ source: one.source });

    it(`${type}: add with the palette, name it, undo in one step each`, async () => {
        const at = await open(), { page } = at;
        await page.locator('.palette-item').first().click();
        await page.locator('.rename').fill('Delta');
        await page.keyboard.press('Enter');
        await page.waitForFunction(() => /Delta/.test(inside.getElementById('source').value));
        await at.drawn();
        assert.match(await at.source(), /%% kept/);
        await page.keyboard.press('Control+z');
        await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), one.source);
        await at.close();
    });

    it(`${type}: drag from one element to another to connect`, async () => {
        const at = await open(), { page } = at;
        const hover = async () => { const p = await at.at(one.b); await page.mouse.move(p.x, p.y); };
        await at.drag(await handle(page, { hover }), await at.at(one.c));
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        await at.drawn();
        const line = (await at.source()).split('\n').find(l => l.includes(type === 'flowchart' ? 'b' : one.b) && l.includes(type === 'flowchart' ? 'c' : one.c) && /--|->/.test(l));
        assert.ok(line, await at.source());
        await at.close();
    });

    it(`${type}: double click renames in place`, async () => {
        const at = await open(), { page } = at;
        await at.doubleClick(one.a);
        await page.locator('.rename').fill('Omega');
        await page.keyboard.press('Enter');
        await page.waitForFunction(() => /Omega/.test(inside.getElementById('source').value));
        await at.drawn();
        await at.at('Omega');
        assert.match(await at.source(), /%% kept/);
        await at.close();
    });

    if (one.kind) it(`${type}: another kind from the toolbar`, async () => {
        const at = await open(), { page } = at;
        await at.click(one.b);
        await page.locator('#tools .tool').first().click();
        await page.locator('.shape-menu').getByRole('menuitemradio', { name: one.kind, exact: true }).click();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        assert.match(await at.source(), one.kindText);
        await at.drawn();
        await at.close();
    });

    if (one.line) it(`${type}: another line, then turned around`, async () => {
        const at = await open(), { page } = at;
        const a = await at.at(one.a);
        await page.mouse.click(a.x, a.y);
        await page.locator('.link-list button').first().click();
        await page.locator('#tools .tool').first().click();
        await page.locator('.line-menu').getByRole('menuitemradio', { name: one.line, exact: true }).click();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        assert.match(await at.source(), one.lineText);
        await at.drawn();
        const before = await at.source();
        await page.locator('#tools').getByRole('button', { name: 'Turn around' }).click();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, before);
        await at.drawn();
        await at.close();
    });

    it(`${type}: delete, with the mouse and with the key`, async () => {
        const at = await open(), { page } = at;
        await at.click(one.b);
        await page.locator('#tools').getByRole('button', { name: 'Delete' }).click();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        await at.drawn();
        await assert.rejects(at.at(one.b));
        await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), one.source);
        await at.click(one.c);
        await page.keyboard.press('Delete');
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        await at.drawn();
        await assert.rejects(at.at(one.c));
        await at.close();
    });

    it(`${type}: only the keyboard: select, rename, add connected, connect, let go`, async () => {
        const at = await open(), { page } = at;
        await page.focus('#stage');
        await page.keyboard.press('ArrowRight');
        await page.waitForFunction(() => inside.querySelector('.marks .selected'));
        await page.keyboard.press('Enter');
        await page.locator('.rename').fill('Sigma');
        await page.keyboard.press('Enter');
        await page.waitForFunction(() => /Sigma/.test(inside.getElementById('source').value));
        await at.drawn();
        const count = await page.evaluate(() => inside.getElementById('source').value.length);
        await page.keyboard.press('Tab');
        await page.locator('.rename').fill('Theta');
        await page.keyboard.press('Enter');
        await page.waitForFunction(() => /Theta/.test(inside.getElementById('source').value));
        await at.drawn();
        assert.ok((await at.source()).length > count);
        await page.keyboard.press('Escape');
        assert.equal(await page.locator('.marks .selected').count(), 0);
        await at.close();
    });
}

it('flowchart: colour, group and a shape dropped on an element', async () => {
    const at = await site.open({ source: types.flowchart.source }), { page } = at;
    await at.click('Alpha');
    await page.getByRole('button', { name: 'Colour' }).click();
    await page.getByRole('menuitem', { name: 'Green', exact: true }).click();
    await page.waitForFunction(() => /#d3f2d9/i.test(inside.getElementById('source').value));
    await at.drawn();
    await page.locator('#tools').getByRole('button', { name: 'Group' }).click();
    await page.getByPlaceholder('New group').fill('Front');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /subgraph[^]*Front[^]*end/.test(inside.getElementById('source').value));
    await at.drawn();
    await page.keyboard.press('Control+z');
    await at.drawn();
    assert.doesNotMatch(await at.source(), /subgraph/, 'a new group and the move into it are one step');
    const box = await page.locator('.palette-item[data-kind=cyl]').boundingBox();
    await at.drag({ x: box.x + 15, y: box.y + 12 }, await at.at('Gamma'));
    await page.locator('.rename').fill('Store');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /Store/.test(inside.getElementById('source').value));
    await at.drawn();
    assert.match(await at.source(), /c --> \w+/);
    await at.close();
});

it('sequence: a message is put where it is dropped', { skip: only && !only.includes('sequence') }, async () => {
    const at = await site.open({ source: 'sequenceDiagram\n  participant Alpha\n  participant Beta\n  Alpha->>Beta: One\n  Beta-->>Alpha: Two\n' }), { page } = at;
    const one = await at.at('One'), two = await at.at('Two'), beta = await at.at('Beta'), alpha = await at.at('Alpha'), y = (one.y + two.y) / 2 + 8;
    await page.mouse.move(alpha.x, y);
    await at.drag({ x: alpha.x, y }, { x: beta.x, y: y + 2 });
    await page.locator('.rename').fill('Between');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /One\n[^\n]*Between\n[^\n]*Two/.test(inside.getElementById('source').value));
    await at.close();
});

it('a click in the drawing marks the code, and the caret in the code marks the drawing', async () => {
    const at = await site.open({ source: types.flowchart.source }), { page } = at;
    await at.click('Beta');
    assert.equal(await page.evaluate(() => { const s = inside.getElementById('source'); return s.value.slice(s.selectionStart, s.selectionEnd); }), 'b[Beta]');
    await page.locator('#source').focus();
    await page.evaluate(() => inside.getElementById('source').setSelectionRange(29, 29));
    await page.waitForFunction(() => inside.querySelector('#details textarea')?.value === 'Alpha');
    await at.close();
});

// The types whose elements are their statements: `a` and `b` are drawn words of two that stand one after the other.
const statements = {
    pie: ['pie title Fruit\n  %% kept\n  "Pears" : 3\n  "Plums" : 5\n', 'Pears', 'Plums'],
    mindmap: ['mindmap\n  %% kept\n  Root\n    Pears\n      Green\n    Plums\n', 'Pears', 'Plums'],
    timeline: ['timeline\n  %% kept\n  Pears : one\n  Plums : two\n', 'Pears', 'Plums'],
    gantt: ['gantt\n  %% kept\n  dateFormat YYYY-MM-DD\n  Pears :2026-01-01, 9d\n  Plums :2026-01-02, 9d\n', 'Pears', 'Plums'],
    git: ['gitGraph\n  %% kept\n  commit id: "Pears"\n  commit id: "Plums"\n', 'Pears', 'Plums'],
    kanban: ['kanban\n  %% kept\n  Pears\n    c1[Pick]\n  Plums\n    c2[Wash]\n', 'Pears', 'Plums'],
    wardley: ['wardley-beta\n  %% kept\n  component Pears [0.7, 0.3]\n  component Plums [0.3, 0.7]\n', 'Pears', 'Plums'],
    architecture: ['architecture-beta\n  %% kept\n  service p(server)[Pears]\n  service q(database)[Plums]\n  p:R -- L:q\n', 'Pears', 'Plums'],
    c4: ['C4Context\n  %% kept\n  System(p, "Pears")\n  System(q, "Plums")\n', 'Pears', 'Plums'],
    usecase: ['usecase-beta\n  %% kept\n  actor Pears\n  actor Plums\n', 'Pears', 'Plums', 'Pears("Cherries")'],
    treemap: ['treemap-beta\n  %% kept\n  "Pears": 4\n  "Plums": 5\n', 'Pears', 'Plums'],
};

// The fourth is what a rename writes where the id stays.
for (const [type, [source, a, b, renamed = 'Cherries']] of Object.entries(statements)) {
    if (only && !only.includes(type)) continue;

    it(`${type}: select, rename, add behind, move and delete a statement`, async () => {
        const at = await site.open({ source }), { page } = at;
        const now = test => page.waitForFunction(test => new RegExp(test).test(inside.getElementById('source').value), test);
        const field = value => page.waitForFunction(value => inside.querySelector('#details textarea')?.value === value, value);
        await at.click(a);
        await field(a);
        await page.keyboard.press('Alt+ArrowDown');
        await now(`${b}[^]*${a}`);
        await field(a);
        await page.locator('#tools button[aria-label="Move up"]').click();
        await now(`${a}[^]*${b}`);
        await at.drawn();
        assert.equal(await at.source(), source);
        await page.locator('#stage').focus();
        await page.keyboard.press('F2');
        await page.locator('.rename').fill('Cherries');
        await page.keyboard.press('Enter');
        await now('Cherries');
        await field('Cherries');
        await page.keyboard.press('Tab');
        await page.locator('.rename').fill('Figs');
        await page.keyboard.press('Enter');
        await now(`Cherries[^]*Figs[^]*${b}`);
        await field('Figs');
        await page.keyboard.press('Delete');
        await now(`^[^]*Cherries(?![^]*Figs)[^]*${b}`);
        await field('Cherries');
        await at.drawn();
        assert.equal(await at.source(), source.replace(a, renamed));
        await page.keyboard.press('Control+z');
        await now('Figs');
        await at.close();
    });
}

it('double click renames a statement, and what is selected is dragged to the place of another', async () => {
    const at = await site.open({ source: 'timeline\n  Pears : one\n  Plums : two\n  Figs : three\n' }), { page } = at;
    await at.doubleClick('Pears');
    await page.locator('.rename').fill('Cherries');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /Cherries/.test(inside.getElementById('source').value));
    await at.drawn();
    await at.drag(await at.at('Cherries'), await at.at('Figs'));
    await page.waitForFunction(() => /Plums[^]*Figs[^]*Cherries : one/.test(inside.getElementById('source').value));
    await at.drawn();
    // One step to undo.
    await page.keyboard.press('Control+z');
    await at.drawn();
    assert.equal(await at.source(), 'timeline\n  Cherries : one\n  Plums : two\n  Figs : three\n');
    await at.close();
});

it('a value takes a number, and a refusal says why', async () => {
    const at = await site.open({ source: 'xychart-beta\n  x-axis [Jan, Feb]\n  bar [12, 18]\n' }), { page } = at;
    await page.evaluate(() => { const s = inside.getElementById('source'); s.focus(); const p = s.value.indexOf('12'); s.setSelectionRange(p + 1, p + 1); });
    await page.waitForFunction(() => inside.querySelector('#details textarea')?.value === '12');
    await page.locator('#details textarea').fill('many');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /needs a number/.test(inside.querySelector('.toast')?.textContent ?? inside.textContent));
    await page.locator('#details textarea').fill('13.5');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /bar \[13\.5, 18\]/.test(inside.getElementById('source').value));
    await at.close();
});

it('a click on a slice of a pie selects that slice', async () => {
    const at = await site.open({ source: 'pie showData\n  "Computing" : 4200\n  "Databases" : 2650\n  "Storage" : 980\n  "Network" : 740\n  "Logs" : 1130\n' }), { page } = at;
    for (const [percent, name] of [['43%', 'Computing'], ['27%', 'Databases'], ['10%', 'Storage'], ['8%', 'Network'], ['12%', 'Logs']]) {
        await page.locator('#stage').focus();
        await page.keyboard.press('Escape');
        await at.click(percent);
        assert.equal(await page.inputValue('#details textarea'), name, percent);
    }
    await at.close();
});

it('a line that is not drawn as a part is changed from the code', async () => {
    const at = await site.open({ source: 'quadrantChart\n  x-axis Low --> High\n  Pears: [0.3, 0.6]\n' }), { page } = at;
    await page.evaluate(() => { const s = inside.getElementById('source'); s.focus(); const p = s.value.indexOf('Low') + 1; s.setSelectionRange(p, p); });
    await page.waitForFunction(() => inside.querySelector('#details textarea')?.value === 'Low');
    await page.locator('#details textarea').fill('Cheap');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /x-axis Cheap --> High/.test(inside.getElementById('source').value));
    await at.close();
});

it('adds at the end when nothing is selected', async () => {
    const at = await site.open({ source: 'pie\n  "Pears" : 3\n  "New" : 5\n' }), { page } = at;
    await page.locator('.palette-item').click();
    await page.locator('.rename').press('Enter');
    await page.waitForFunction(() => /"New" : 5\n\s+"New 2" : 10/.test(inside.getElementById('source').value));
    await at.close();
});

it('never has its panel over the drawing, at any width', async () => {
    for (const width of [500, 786, 1000, 1400]) {
        const at = await site.open({ viewport: { width, height: 760 } }), { page } = at;
        if (width <= 760) await page.click('#tab-code');
        await at.write('flowchart LR\n  a[First] --> b[Second]\n  b --> c[Third] --> d[Fourth]\n');
        if (width <= 760) await page.click('#tab-drawing');
        // A stage that is new or has another size fits the drawing in the next frame.
        const placed = () => page.waitForFunction(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))));
        await placed();
        await at.click('Fourth');
        if (width <= 1100) {
            // The toolbar is enough at first.
            assert.equal(await page.locator('#details').isVisible(), false);
            await page.locator('#tools').getByRole('button', { name: 'More' }).click();
        }
        for (const name of ['Fourth', 'Third', 'Second', 'First']) {
            await placed();
            await at.click(name);
            await page.waitForFunction(name => inside.querySelector('#details textarea')?.value === name, name);
            const { panel, stage } = await page.evaluate(() => Object.fromEntries(['details', 'stage'].map(id => [id === 'details' ? 'panel' : id, inside.getElementById(id).getBoundingClientRect().toJSON()])));
            assert.ok(panel.top >= stage.bottom - 1 || panel.left >= stage.right - 1, `${width} px, ${name}`);
            assert.ok(stage.height > 150 && panel.height > 100, `${width} px: ${stage.height}, ${panel.height}`);
        }
        await at.close();
    }
});

// The words that the toolbar lies over, but for those of the selection.
const covered = (page, own) => page.evaluate(own => {
    const tools = inside.getElementById('tools').getBoundingClientRect();
    return [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].filter(text => {
        const box = text.getBoundingClientRect();
        return text.textContent.trim() !== own && box.left < tools.right && box.right > tools.left && box.top < tools.bottom && box.bottom > tools.top;
    }).map(text => text.textContent.trim());
}, own);

for (const [type, source, word] of [
    ['pie', 'pie showData\n  title Bill\n  "Computing" : 42\n  "Databases" : 26\n  "Storage" : 10\n', 'Databases [26]'],
    ['kanban', 'kanban\n  a[Ready]\n    b[Search]\n    c[Lists]\n  d[Doing]\n    e[Export]\n', 'Search'],
    ['git', 'gitGraph\n  commit id: "one"\n  commit id: "two"\n  branch side\n  commit id: "three"\n', 'one'],
    ['timeline', 'timeline\n  title Month\n  Day 1 : Keys\n  Week 1 : Buddy\n  Week 2 : Shadow\n', 'Week 1'],
]) it(`${type}: the toolbar leaves the words beside the selection free`, async () => {
    const at = await site.open({ source }), { page } = at;
    await at.click(word);
    await page.waitForSelector('#tools:not([hidden])');
    assert.deepEqual(await covered(page, word), []);
    await at.close();
});

it('pie: the outline is that of the slice, not of the slice and its row of the legend', async () => {
    const at = await site.open({ source: 'pie\n  "A" : 60\n  "B" : 40\n' }), { page } = at;
    await at.click('B');
    const { mark, legend } = await page.evaluate(() => {
        const words = [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(t => t.textContent.trim() === 'B');
        return { mark: inside.querySelector('.marks path.selected').getBoundingClientRect().right, legend: words.getBoundingClientRect().left };
    });
    assert.ok(mark < legend, `${mark} < ${legend}`);
    await at.close();
});

for (const [name, source, word, label] of [
    ['a section of a gantt', 'gantt\n  dateFormat YYYY-MM-DD\n  section Before\n  Backup : a, 2027-05-08, 3d\n  section After\n  Watch : b, after a, 3d\n', 'After', 'After'],
    ['a category of a chart', 'xychart\n  x-axis [jan, feb]\n  bar [3, 5]\n', 'feb', 'feb'],
    ['an axis of a quadrant chart', 'quadrantChart\n  x-axis Low --> High\n  y-axis Cheap --> Dear\n  A: [0.3, 0.6]\n', 'Low', 'Low'],
]) it(`${name} is selected by its words`, async () => {
    const at = await site.open({ source }), { page } = at;
    await at.click(word);
    assert.equal(await page.locator('#details textarea').first().inputValue(), label);
    await at.close();
});

// The other types with links: `a` and `c` are drawn words of two elements without a link, `made` is what a drag from one to the other writes.
// `kind` is another kind of link and what it writes; `add` is what the bar has besides the first, and `added` what a click on it writes.
const linked = {
    architecture: { source: 'architecture-beta\n  %% kept\n  service web(server)[Alpha]\n  service db(database)[Gamma]\n  service api(server)[Beta]\n  web:R --> L:api\n', a: 'Beta', c: 'Gamma', made: /api:[LRTB] --> [LRTB]:db/, kind: ['Line', /api:[LRTB] -- [LRTB]:db/], add: 'Junction', added: /junction \w+/ },
    block: { source: 'block\n  columns 3\n  a["Alpha"] space b["Beta"]\n', a: 'Alpha', c: 'Beta', made: /a --> b/, kind: ['Dotted arrow', /a -\.-> b/], add: 'Circle', added: /\(\("New"\)\)/ },
    requirement: { source: 'requirementDiagram\n  requirement Alpha {\n    id: 1\n  }\n  element Beta {\n    type: page\n  }\n', a: 'Beta', c: 'Alpha', made: /Beta - satisfies -> Alpha/, kind: ['Verifies', /Beta - verifies -> Alpha/], add: 'Element', added: /element "?New"? \{/ },
    c4: { source: 'C4Context\n  Person(a, "Alpha")\n  System(b, "Beta")\n', a: 'Alpha', c: 'Beta', made: /Rel\(a, b, ""\)/, kind: ['Arrow both ways', /BiRel\(a, b, ""\)/], add: 'System', added: /System\(\w+, "New"\)/ },
    usecase: { source: 'usecase\n  actor a("Alpha")\n  b("Beta")\n', a: 'Alpha', c: 'Beta', made: /a --> b/, kind: ['Line', /a -- b/], add: 'Use case', added: /\("New"\)/ },
    agentflow: { source: 'agentflow\n  a["Alpha"]@{ shape: input }\n  b["Beta"]@{ shape: action }\n', a: 'Alpha', c: 'Beta', made: /a --> b/, add: 'Tool', added: /"New"\]@\{ shape: tool \}/ },
    eventmodeling: { source: 'eventmodeling\n  tf 01 ui Alpha\n  tf 02 cmd Beta\n', a: 'Alpha', c: 'Beta', made: /Beta ->> 01/, add: 'Event', added: /tf 03 evt New/ },
    wardley: { source: 'wardley-beta\n  component Alpha [0.8, 0.2]\n  component Beta [0.3, 0.7]\n', a: 'Alpha', c: 'Beta', made: /Alpha -> Beta/, kind: ['Dotted link', /Alpha -\.-> Beta/], add: 'Note', added: /note "New"/ },
    sankey: { source: 'sankey-beta\nAlpha,Middle,5\nMiddle,Beta,5\n', a: 'Alpha 5', c: 'Beta 5', made: /Alpha,Beta,1/ },
    cynefin: { source: 'cynefin-beta\n  complex\n    "Alpha"\n  clear\n    "Beta"\n', a: 'Alpha', c: 'Beta', made: /complex --> clear/, add: 'Item', added: /"New"/ },
    zenuml: { source: 'zenuml\n  Alpha\n  Beta\n  Alpha->Beta: hello\n', a: 'Beta', c: 'Alpha', made: /Beta->Alpha: message/ },
};
for (const [type, one] of Object.entries(linked)) {
    if (only && !only.includes(type)) continue;
    const change = async (at, does, wanted) => {
        const old = await at.source();
        await does();
        await at.page.waitForFunction(old => inside.getElementById('source').value !== old, old, { timeout: 5000 });
        await at.drawn();
        assert.match(await at.source(), wanted);
    };

    it(`${type}: a link is drawn from a handle, gets another kind, and goes`, async () => {
        const at = await site.open({ source: one.source }), { page } = at;
        const hover = async () => { const p = await at.at(one.a); await page.mouse.move(p.x, p.y); };
        const from = await handle(page, { hover });
        await change(at, async () => at.drag(from, await at.at(one.c)), one.made);
        await page.waitForSelector('#details .route');
        if (one.kind) await change(at, () => page.locator('#details [data-key=kind]').selectOption({ label: one.kind[0] }), one.kind[1]);
        await change(at, () => page.locator('#details').getByRole('button', { name: 'Delete' }).click(), /./);
        await page.keyboard.press('Control+z');
        await page.keyboard.press('Control+z');
        if (one.kind) await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), one.source);
        await at.close();
    });

    if (one.add) it(`${type}: the bar has what the type is made of`, async () => {
        const at = await site.open({ source: one.source }), { page } = at;
        await change(at, () => page.getByRole('button', { name: `Add ${one.add}`, exact: true }).click(), one.added);
        await at.close();
    });
}

it('a link of an architecture leaves on the side where the other element stands', async () => {
    const at = await site.open({ source: linked.architecture.source.replace('Beta', 'Middle') }), { page } = at;
    const hover = async () => { const p = await at.at('Middle'); await page.mouse.move(p.x, p.y); }, from = await handle(page, { hover });
    const [a, b] = [await at.at('Middle'), await at.at('Gamma')], x = b.x - a.x, y = b.y - a.y;
    await at.drag(from, b);
    await page.waitForFunction(() => /api:. -->/.test(inside.getElementById('source').value));
    assert.ok((await at.source()).includes(Math.abs(x) >= Math.abs(y) ? x > 0 ? 'api:R --> L:db' : 'api:L --> R:db' : y > 0 ? 'api:B --> T:db' : 'api:T --> B:db'), await at.source());
    await at.close();
});

it('something from the bar dropped on an element is linked to it, in one step', async () => {
    const at = await site.open({ source: linked.c4.source }), { page } = at, bar = await page.getByRole('button', { name: 'Add System', exact: true }).boundingBox();
    await at.drag({ x: bar.x + 20, y: bar.y + 10 }, await at.at('Alpha'));
    await page.locator('.rename').fill('Delta');
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => /System\((\w+), "Delta"\)[\s\S]*Rel\(a, \1,/.test(inside.getElementById('source').value));
    await at.drawn();
    await page.keyboard.press('Control+z');
    await page.keyboard.press('Control+z');
    await at.drawn();
    assert.equal(await at.source(), linked.c4.source);
    await at.close();
});

it('an empty drawing says how to begin, and the bar begins it', async () => {
    for (const [source, first] of [['gantt\n', 'Task'], ['architecture-beta\n', 'Service'], ['flowchart LR\n', 'Box'], ['kanban\n', 'Column'], ['classDiagram\n', 'Class'], ['C4Context\n', 'Person']]) {
        const at = await site.open({ source }), { page } = at;
        await page.waitForSelector('#empty:not([hidden])');
        assert.match(await page.locator('#empty').textContent(), new RegExp(`Click ${first}`));
        await page.getByRole('button', { name: `Add ${first}`, exact: true }).click();
        await page.locator('.rename').press('Enter');
        await at.drawn();
        assert.equal(await page.locator('#empty').isVisible(), false);
        await at.close();
    }
});
