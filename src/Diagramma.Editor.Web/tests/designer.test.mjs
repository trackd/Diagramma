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

// One in it by Tab, one beside it by Enter, then to another place by the keys and by the panel.
const grown = {
    mindmap: ['mindmap\n  root((Middle))\n    Alpha\n    Beta\n', 'Alpha', /Alpha\n {6}\w+\[Leaf\]\n {4}Beta/, /Alpha\n {4}\w+\[Twig\]\n {4}Beta/],
    treeview: ['treeView-beta\n  Alpha\n  Beta\n', 'Alpha', /Alpha\n {4}Leaf\n {2}Beta/, /Alpha\n {2}Twig\n {2}Beta/],
    treemap: ['treemap-beta\n"Alpha"\n  "One": 5\n"Beta"\n  "Two": 5\n', 'Alpha', /"One": 5\n {2}"Leaf": 10\n"Beta"/, /"One": 5\n"Twig"[^]*"Beta"/],
    ishikawa: ['ishikawa-beta\n  Problem\n    Alpha\n    Beta\n', 'Alpha', /Alpha\n {6}Leaf\n {4}Beta/, /Alpha\n {4}Twig\n {4}Beta/],
    kanban: ['kanban\n  a[Alpha]\n  b[Beta]\n', 'Alpha', /\[Alpha\]\n {4}\w+\[Leaf\]\n {2}b/, /\[Alpha\]\n {2}\w+\[Twig\]\n {2}b/],
    timeline: ['timeline\n  Alpha : x\n  Beta : y\n', 'Alpha', /Alpha : x\s+: Leaf\n {2}Beta/, /Alpha : x\n {2}Twig.*\n {2}Beta/],
    journey: ['journey\n  section Alpha\n    One: 3: Me\n  section Beta\n    Two: 3: Me\n', 'Alpha', /One: 3: Me\n {4}Leaf: 3.*\n {2}section Beta/, /One: 3: Me\n {2}section Twig\n {2}section Beta/],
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
        await page.keyboard.press(grown[type] ? 'Enter' : 'Tab');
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

it('an empty drawing offers what to begin with', async () => {
    for (const [source, first] of [['gantt\n', 'Task'], ['architecture-beta\n', 'Service'], ['flowchart LR\n', 'Box'], ['kanban\n', 'Column'], ['classDiagram\n', 'Class'], ['C4Context\n', 'Person']]) {
        const at = await site.open({ source }), { page } = at;
        await page.waitForSelector('#empty:not([hidden])');
        await page.locator('#empty').getByRole('button', { name: first, exact: true }).click();
        await page.locator('.rename').press('Enter');
        await at.drawn();
        assert.equal(await page.locator('#empty').isVisible(), false);
        await at.close();
    }
});

/** What each type's elements can become: the words that find one, the name in the menu, what is written, and a second one from the panel. */
const forms = {
    block: ['block-beta\n  a["Ants"] b["Bees"]\n', 'Ants', 'Database', 'a[("Ants")]', 'circle', 'a(("Ants"))'],
    architecture: ['architecture-beta\n  service a(server)[Ants]\n  service b(server)[Bees]\n', 'Ants', 'Disk', 'a(disk)[Ants]', 'cloud', 'a(cloud)[Ants]'],
    requirement: ['requirementDiagram\n  requirement Ants {\n    id: 1\n  }\n', 'Ants', 'Design constraint', 'designConstraint Ants', 'functionalRequirement', 'functionalRequirement Ants'],
    c4: ['C4Context\n  System(a, "Ants", "Dig")\n', 'Ants', 'Container', 'Container(a, "Ants", "", "Dig")', 'Person', 'Person(a, "Ants", "Dig")'],
    agentflow: ['agentflow-beta\n  a["Ants"]@{ shape: input } --> b["Bees"]\n', 'Ants', 'Tool', '{ shape: tool }', 'decision', '{ shape: decision }'],
    eventmodeling: ['eventmodeling\n  tf 01 ui Ants\n  tf 02 cmd Bees\n', 'Bees', 'Event', 'tf 02 evt Bees', 'rmo', 'tf 02 rmo Bees'],
    mindmap: ['mindmap\n  root((Farm))\n    Ants\n', 'Ants', 'Cloud', ')Ants(', 'hex', '{{Ants}}'],
    gantt: ['gantt\n  Ants :2026-01-01, 9d\n', 'Ants', 'Critical', 'Ants :crit, 2026-01-01, 9d', 'done', 'Ants :done, 2026-01-01, 9d'],
    git: ['gitGraph\n  commit id: "Ants"\n  commit id: "Bees"\n', 'Ants', 'Highlight', '"Ants" type: HIGHLIGHT', 'REVERSE', '"Ants" type: REVERSE'],
    xychart: ['xychart-beta\n  x-axis [Jan, Feb]\n  bar "Ants" [12, 18]\n', 'Ants', 'Line', 'line "Ants"', 'bar', 'bar "Ants"'],
};
for (const [type, [source, label, name, written, second, after]] of Object.entries(forms)) {
    it(`${type}: what an element is changes from its menu and in the panel`, async () => {
        const at = await site.open({ source }), { page } = at;
        await page.evaluate(label => { const s = inside.getElementById('source'); s.focus(); const p = s.value.indexOf(label); s.setSelectionRange(p + 1, p + 1); }, label);
        await page.waitForSelector('#details [data-key=form]');
        await page.locator('#tools button[title=Shape], #tools button[title=Icon], #tools button[title=Kind]').first().click();
        await page.getByRole('menuitemradio', { name, exact: true }).click();
        await page.waitForFunction(text => inside.getElementById('source').value.includes(text), written);
        await at.drawn();
        await page.locator('#details [data-key=form]').selectOption(second);
        await page.waitForFunction(text => inside.getElementById('source').value.includes(text), after);
        await at.drawn();
        await page.focus('#stage');
        await page.keyboard.press('Control+z');
        await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), source);
        await at.close();
    });
}

// ---- Values: fields, the table, and what is dragged in the drawing ----

/** What each type's drag is of: the words that find the statement, the edge, the way, and what the drag changes. `near` is how far from the pointer the edge may stop. */
const drags = {
    gantt: { source: 'gantt\n  dateFormat YYYY-MM-DD\n  Alpha :a, 2026-01-01, 100d\n  Beta :2026-01-20, 20d\n', id: 'Beta', edge: 'right', x: 60, y: 0, to: /Beta :2026-01-20, \d+d$/m, near: 8 },
    xychart: { source: 'xychart-beta\n  x-axis [Jan, Feb, Mar]\n  y-axis 0 --> 100\n  bar [20, 40, 90]\n', id: '40', edge: 'top', x: 0, y: -50, to: /bar \[20, 5\d(?:\.\d+)?, 90\]/, near: 4 },
    pie: { source: 'pie\n  "Cats" : 40\n  "Dogs" : 30\n  "Fish" : 30\n', id: 'Cats', edge: '', x: 45, y: 30, to: /"Cats" : (?!40)\d+/, near: 7 },
    treemap: { source: 'treemap-beta\n  "S"\n    "Large": 60\n    "Small": 40\n  "T": 50\n', id: 'Small', edge: null, x: -15, y: -15, to: /"Small": (?!40)\d+/, near: 8 },
    venn: { source: 'venn-beta\n  set A["Ants"]: 200\n  set B["Bees"]: 120\n  union A,B["Both"]: 40\n', id: 'Bees', edge: 'right', x: 20, y: 0, to: /"Bees"\]: (?!120)\d+/, near: 5 },
    sankey: { source: 'sankey-beta\n  Sun,House,60\n  Wind,House,40\n  House,Heat,70\n  House,Light,30\n', id: 'Wind', edge: 'band', x: 0, y: -30, to: /Wind,House,(?!40)\d+/, near: 8 },
    packet: { source: 'packet-beta\n  0-7: "Kind"\n  8-15: "Size"\n  16-31: "Rest"\n', id: 'Kind', edge: 'right', x: 60, y: 0, to: /0-(?!7)\d+: "Kind"/, near: 18 },
    radar: { source: 'radar-beta\n  axis a["One"], b["Two"], c["Three"]\n  curve x["X"]{50, 60, 70}\n  max 100\n', id: '50', edge: '', x: 0, y: -40, to: /\{(?!50)[\d.]+, 60, 70\}/, near: 5 },
    quadrant: { source: 'quadrantChart\n  x-axis Low --> High\n  Alpha: [0.3, 0.6]\n  Beta: [0.7, 0.2]\n', id: 'Alpha', edge: '', x: 50, y: 40, to: /Alpha: \[0\.[4-5]\d*, 0\.[45]\d*\]/, near: 5 },
    wardley: { source: 'wardley-beta\n  component Tea [0.8, 0.6]\n  component Cup [0.4, 0.3]\n  Tea -> Cup\n', id: 'Cup', edge: '', x: 50, y: -40, to: /Cup \[0\.5\d+, 0\.4\d+\]/, near: 6 },
    journey: { source: 'journey\n  section Day\n    Work: 2: Me\n    Rest: 4: Me\n', id: 'Work', edge: '', x: 0, y: -62, to: /Work: [345]: Me/, near: 16 },
};

/** Where the handle or the middle of a statement is now, in the page's pixels, read off the engine's own answer for the text as it is. */
const edgeOf = (page, one, id) => page.evaluate(async ({ id, edge, band }) => {
    const editor = document.querySelector('diagramma-editor'), source = editor.value, model = await editor.engine.model(source), { parts } = await editor.engine.render(source);
    const links = model.links ?? [], of = e => e.label === id || links.some(l => l.span.start === e.span.start && model.elements.find(n => n.id === l.from)?.label === id);
    const thing = model.elements.find(e => e.values?.length && of(e)), part = parts.find(p => p.start === thing.span.start && p.grips?.length), grip = part.grips.find(g => edge === null || g.edge === edge);
    const svg = inside.querySelector('.drawing-holder').shadowRoot.querySelector('svg'), to = svg.getScreenCTM();
    let x = part.x + part.w / 2, y = part.y + part.h / 2;
    if (grip.edge === 'left') x = part.x;
    if (grip.edge === 'right') x = part.x + part.w;
    if (grip.edge === 'top') y = part.y;
    if (grip.edge === 'bottom') y = part.y + part.h;
    if (grip.form === 'angle') {
        // The far corner of the slice's own path, not what the grip says.
        const turn = 2 * Math.PI * grip.turn;
        x = +grip.cx + grip.radius * Math.sin(turn); y = +grip.cy - grip.radius * Math.cos(turn);
        const corners = [...svg.querySelectorAll('path')].flatMap(path => { const m = path.getScreenCTM(), d = path.getTotalLength(); return d > 50 ? Array.from({ length: 400 }, (_, i) => path.getPointAtLength(d * i / 400).matrixTransform(m)) : []; });
        const p = new DOMPoint(x, y).matrixTransform(to), near = Math.min(...corners.map(c => Math.hypot(c.x - p.x, c.y - p.y)));
        if (near > 4) throw new Error(`No slice ends at the handle: ${near}`);
    }
    if (grip.edge === 'band') {
        const shape = [...svg.querySelectorAll('polygon')].find(s => { const b = s.getBBox(); return Math.abs(b.y - part.y) < 1 && Math.abs(b.height - part.h) < 1 && Math.abs(b.x - part.x) < 1; }), last = shape.points.getItem(shape.points.numberOfItems - 1);
        // The column's lowest link stands on the ground: its upper edge is the one that moves.
        x = last.x; y = last.y > Math.max(...parts.filter(p => p.kind !== 'edge').map(p => p.y + p.h)) - 3 ? shape.points.getItem(0).y : last.y;
    }
    const at = new DOMPoint(x, y).matrixTransform(to), pull = grip.values;
    const low = new DOMPoint(x, part.y + part.h).matrixTransform(to).y;
    return { x: at.x, y: at.y, low, edge: grip.edge, form: grip.form, across: pull.some(p => +p.x), up: pull.some(p => +p.y) };
}, { id, edge: one.edge });

for (const [type, one] of Object.entries(drags)) {
    if (only && !only.includes(type)) continue;

    it(`${type}: a value is dragged in the drawing: seen on the way, dropped by Escape, one step to undo, the edge where the pointer let go`, async () => {
        const at = await site.open({ source: one.source }), { page } = at;
        const from = await edgeOf(page, one, one.id), before = await page.evaluate(() => inside.querySelector('.drawing-holder').shadowRoot.innerHTML);
        const take = async () => {
            if (from.edge === '' && from.form === 'line') { await page.mouse.move(from.x, from.y); return; }
            // The handles come when the pointer is over the thing: a little inside the edge.
            const inner = { left: [6, 0], right: [-6, 0], top: [0, 6], bottom: [0, -6], band: [8, -6], '': null }[from.edge] ?? await page.evaluate(({ x, y }) => { const svg = inside.querySelector('.drawing-holder').shadowRoot.querySelector('svg'), box = [...svg.querySelectorAll('path')].map(p => p.getBoundingClientRect()); const l = Math.min(...box.map(b => b.x)), t = Math.min(...box.map(b => b.y)), size = Math.max(...box.map(b => b.bottom)) - t; return [(l + size / 2 - x) * 0.2 + 6, (t + size / 2 - y) * 0.2 - 12]; }, from);
            await page.mouse.move(from.x + inner[0], from.y + inner[1]);
            await page.waitForSelector('.grip');
            await page.mouse.move(from.x, from.y);
        };
        const x = from.across || from.form !== 'line' ? one.x : 0, y = from.up || from.form === 'angle' ? one.y : 0, end = { x: from.x + x, y: from.y + y };
        const move = async () => { await page.mouse.down(); await page.mouse.move(from.x + x / 2, from.y + y / 2, { steps: 3 }); await page.mouse.move(end.x, end.y, { steps: 3 }); await page.waitForSelector('.value-tag'); };

        await take();
        await move();
        // Another drawing is there while the text is the old one.
        await page.waitForFunction(old => inside.querySelector('.drawing-holder').shadowRoot.innerHTML !== old, before);
        assert.equal(await at.source(), one.source);
        // A statement that is only a number has it in the panel's first field.
        if (/^\d/.test(one.id)) assert.equal(await page.locator('[data-key=label]').inputValue(), (await page.locator('.value-tag').textContent()).split(' ').at(-1));
        await page.keyboard.press('Escape');
        await page.mouse.up();
        assert.equal(await page.locator('.value-tag').count(), 0);
        await at.drawn();
        assert.equal(await at.source(), one.source);
        assert.equal(await page.evaluate(() => inside.querySelector('.drawing-holder').shadowRoot.innerHTML), before);

        await page.mouse.move(5, 5);
        await take();
        await move();
        await page.mouse.up();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        await at.drawn();
        assert.match(await at.source(), one.to);
        const label = /^\d/.test(one.id) ? await page.evaluate(() => document.querySelector('diagramma-editor').value.match(/bar \[20, ([\d.]+)|\{([\d.]+), 60/)).then(m => m[1] ?? m[2]) : one.id, after = await edgeOf(page, one, label);
        const off = from.form === 'angle' ? Math.abs(Math.sin(await angle(page, after, end))) * 185 : Math.max(from.across || from.form === 'square' ? Math.abs(after.x - end.x) : 0, from.up ? Math.abs(type === 'journey' ? after.low - from.low - y : after.y - end.y) : 0);
        assert.ok(off <= one.near, `${type}: the edge is ${off.toFixed(1)} px from the pointer; ${await at.source()}`);
        await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), one.source);
        await at.close();
    });
}

it('the table of values fits its panel, wide and narrow', async () => {
    for (const type of ['gantt', 'wardley', 'quadrant', 'xychart', 'sankey']) for (const width of [500, 1400]) {
        const at = await site.open({ viewport: { width, height: 800 } }), { page } = at;
        if (width === 500) await page.click('#tab-code');
        await at.write(drags[type].source);
        if (width === 500) await page.click('#tab-drawing');
        await page.focus('#stage');
        await page.keyboard.press('ArrowRight');
        if (width === 500) await page.click('#tools [aria-label=More]');
        await page.waitForSelector('.values-table input');
        const over = await page.evaluate(() => { const table = inside.querySelector('.values-table'), { right } = table.getBoundingClientRect(); return table.scrollWidth > table.clientWidth ? 99 : [...table.querySelectorAll('input, th, td')].filter(n => n.getBoundingClientRect().right > right + 1).length; });
        assert.equal(over, 0, `${type} at ${width}`);
        await at.close();
    }
});

it('a slice of a pie is taken by its row and by itself, and has its own outline, with values that are equal', async () => {
    const at = await site.open({ source: 'pie\n  "Cats" : 8\n  "Dogs" : 8\n  "Fish" : 8\n' }), { page } = at;
    const seen = new Set();
    for (const name of ['Cats', 'Dogs', 'Fish']) {
        await at.click(name);
        await page.waitForFunction(name => inside.querySelector('[data-key=label]')?.value === name, name);
        seen.add(await page.locator('.marks path.selected').getAttribute('d'));
    }
    assert.equal(seen.size, 3);
    // Where the boxes of all three lie over each other.
    for (const [name, turn] of [['Cats', 60], ['Dogs', 180], ['Fish', 300]]) {
        const place = await page.evaluate(({ turn }) => { const box = [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('path')].map(p => p.getBoundingClientRect()).filter(b => b.width > 50), left = Math.min(...box.map(b => b.x)), top = Math.min(...box.map(b => b.y)), r = (Math.max(...box.map(b => b.bottom)) - top) / 2; return { x: left + r + r / 3 * Math.sin(turn * Math.PI / 180), y: top + r - r / 3 * Math.cos(turn * Math.PI / 180) }; }, { turn });
        await page.mouse.click(place.x, place.y);
        await page.waitForFunction(name => inside.querySelector('[data-key=label]')?.value === name, name);
    }
    await at.close();
});

// Per type: what is dragged, what it is let go on and where in that (across, down, of its size), what the mark says, and the text after it.
const moves = {
    kanban: [
        ['kanban\n  todo[Todo]\n    a[One]\n    b[Two]\n  done[Done]\n    c[Three]\n', 'One', 'Three', [0.5, 1], 'After Three', 'kanban\n  todo[Todo]\n    b[Two]\n  done[Done]\n    c[Three]\n    a[One]\n'],
        ['kanban\n  todo[Todo]\n    a[One]\n    b[Two]\n  done[Done]\n', 'One', 'Done', [0.5, 0.5], 'Into Done', 'kanban\n  todo[Todo]\n    b[Two]\n  done[Done]\n    a[One]\n'],
    ],
    mindmap: [['mindmap\n  root((Middle))\n    Alpha\n      Deep\n    Beta\n', 'Deep', 'Beta', [0.5, 0.5], 'Into Beta', 'mindmap\n  root((Middle))\n    Alpha\n    Beta\n      Deep\n']],
    treeview: [
        ['treeView-beta\n  Alpha\n    Deep\n  Beta\n', 'Deep', 'Beta', [0.5, 0.5], 'Into Beta', 'treeView-beta\n  Alpha\n  Beta\n    Deep\n'],
        ['treeView-beta\n  Alpha\n    Deep\n  Beta\n', 'Beta', 'Deep', [0.5, 0], 'Before Deep', 'treeView-beta\n  Alpha\n    Beta\n    Deep\n'],
    ],
    treemap: [['treemap-beta\n"Alpha"\n  "One": 6\n  "Two": 7\n"Beta"\n  "Three": 5\n', 'One', 'Three', [0.5, 0.5], 'Into Beta', 'treemap-beta\n"Alpha"\n  "Two": 7\n"Beta"\n  "Three": 5\n  "One": 6\n']],
    ishikawa: [['ishikawa-beta\n  Problem\n    Alpha\n      Deep\n    Beta\n', 'Deep', 'Beta', [0.5, 0.5], 'Into Beta', 'ishikawa-beta\n  Problem\n    Alpha\n    Beta\n      Deep\n']],
    timeline: [['timeline\n  2002 : Alpha : Beta\n  2003 : Gamma\n', 'Alpha', 'Gamma', [0.5, 1], 'After Gamma', 'timeline\n  2002 : Beta\n  2003 : Gamma : Alpha\n']],
    agentflow: [['agentflow-beta\n  flow a["Plan"]\n    s["One"]@{ shape: task }\n    t["Two"]\n    s --> t\n  end\n  flow b["Build"]\n    u["Three"]\n  end\n', 'One', 'Build', [0.5, 0.5], 'Before Three',
        'agentflow-beta\n  flow a["Plan"]\n    t["Two"]\n  end\n  flow b["Build"]\n    s["One"]@{ shape: task }\n    u["Three"]\n  end\n  s --> t\n']],
    journey: [['journey\n  section First\n    Alpha: 3: Me\n    Beta: 3: Me\n  section Second\n    Gamma: 3: Me\n', 'Alpha', 'Gamma', [1, 0.5], 'After Gamma', 'journey\n  section First\n    Beta: 3: Me\n  section Second\n    Gamma: 3: Me\n    Alpha: 3: Me\n']],
};
for (const [type, all] of Object.entries(moves)) for (const [source, one, other, [x, y], says, to] of all) {
    if (only && !only.includes(type)) continue;

    it(`${type}: ${one} is dragged ${says[0].toLowerCase()}${says.slice(1)}: a mark says where it lands, Escape drops it, one step to undo`, async () => {
        const at = await site.open({ source }), { page } = at;
        const from = await at.at(one), end = await page.evaluate(({ other, x, y }) => {
            const node = [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(t => t.textContent.trim() === other), box = node.getBoundingClientRect();
            return { x: box.x + box.width * x, y: box.y + box.height * y };
        }, { other, x, y });
        const go = async () => { await page.mouse.move(from.x, from.y); await page.mouse.down(); await page.mouse.move(from.x + 9, from.y + 3, { steps: 2 }); await page.mouse.move(end.x, end.y, { steps: 6 }); };
        await go();
        assert.equal(await page.locator('.value-tag').textContent(), says);
        assert.equal(await page.locator('.marks .landing, .marks .target').count(), 1);
        await page.keyboard.press('Escape');
        await page.mouse.up();
        assert.equal(await page.locator('.value-tag').count(), 0);
        assert.equal(await at.source(), source);
        await go();
        await page.mouse.up();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, source);
        await at.drawn();
        assert.equal(await at.source(), to);
        assert.equal(await page.locator('[data-key=label]').inputValue(), one);
        await page.keyboard.press('Control+z');
        await at.drawn();
        assert.equal(await at.source(), source);
        await at.close();
    });
}

for (const [type, [source, name, leaf, twig]] of Object.entries(grown)) {
    if (only && !only.includes(type)) continue;

    it(`${type}: Tab adds one in the selection, Enter one beside it, and the buttons do the same`, async () => {
        const at = await site.open({ source }), { page } = at;
        const pick = async () => { await at.click(name); await page.waitForFunction(name => inside.querySelector('[data-key=label]')?.value === name, name); };
        // What is not drawn while it is empty, as a section of a journey, gets its name in the panel.
        const named = async (text, like) => { await page.waitForFunction(() => inside.activeElement?.matches('.rename, [data-key=label]') && /^New/.test(inside.activeElement.value)); await page.keyboard.press('Control+a'); await page.keyboard.type(text); await page.keyboard.press('Enter'); await page.waitForFunction(text => inside.getElementById('source').value.includes(text), text); await at.drawn(); assert.match(await at.source(), like); };
        const back = async () => { await page.keyboard.press('Control+z'); await page.keyboard.press('Control+z'); await at.drawn(); assert.equal(await at.source(), source); };
        await pick(); await page.keyboard.press('Tab'); await named('Leaf', leaf); await back();
        await pick(); await page.keyboard.press('Enter'); await named('Twig', twig); await back();
        await pick(); await page.locator('#tools [aria-label="Add in it"]').click(); await named('Leaf', leaf); await back();
        await pick(); await page.locator('#details [data-key=add]').click(); await named('Twig', twig); await back();
        await at.close();
    });
}

it('a name that is sent late never lands on a neighbour', async () => {
    const source = 'journey\n  section Alpha\n    One: 3: Me\n  section Beta\n    Two: 3: Me\n', at = await site.open({ source }), { page } = at;
    // The drawing is held back, so that the panel still shows what the text no longer has.
    const hold = () => page.evaluate(() => {
        const { engine } = document.querySelector('diagramma-editor'), { render } = engine;
        const wait = new Promise(resolve => { window.release = () => { engine.render = render; resolve(); }; });
        engine.render = async (...args) => { await wait; return render.apply(engine, args); };
    });
    const begin = async () => {
        await at.click('Alpha');
        await page.waitForFunction(() => inside.querySelector('[data-key=label]')?.value === 'Alpha');
        await page.keyboard.press('Enter');
        await page.waitForFunction(() => inside.activeElement?.matches('[data-key=label]') && /^New/.test(inside.activeElement.value));
        await at.drawn();
        await page.keyboard.press('Control+a');
        await page.keyboard.type('Twig');
        await hold();
    };
    const end = async () => {
        await page.evaluate(() => { inside.getElementById('stage').focus(); window.release(); });
        await page.evaluate(() => new Promise(resolve => setTimeout(resolve, 300)));
        await at.drawn();
        assert.equal(await at.source(), source);
    };
    // Sent with Enter, undone twice, and then the browser says that the field changed.
    await begin();
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => inside.getElementById('source').value.includes('section Twig'));
    await page.evaluate(() => { const editor = document.querySelector('diagramma-editor'); editor.undo(); editor.undo(); });
    assert.equal(await at.source(), source);
    await end();
    // Typed, and its section undone before it is sent.
    await begin();
    await page.evaluate(() => document.querySelector('diagramma-editor').undo());
    assert.equal(await at.source(), source);
    await end();
    assert.match(await page.locator('#toast').innerText(), /has changed meanwhile/);
    // A change elsewhere moves the place, and the name still finds it.
    await begin();
    await page.evaluate(() => { const editor = document.querySelector('diagramma-editor'); editor.value = editor.value.replace('journey\n', 'journey\n  title Longer\n'); inside.getElementById('stage').focus(); window.release(); });
    await page.waitForFunction(() => inside.getElementById('source').value.includes('section Twig\n  section Beta'));
    assert.match(await at.source(), /title Longer\n {2}section Alpha\n/);
    await at.close();
});

it('the tag of a commit is a field: written, changed and taken out', async () => {
    const source = 'gitGraph\n  commit id: "Alpha"\n  commit id: "Beta"\n', at = await site.open({ source }), { page } = at;
    const now = text => page.waitForFunction(text => inside.getElementById('source').value === text, text);
    await at.click('Alpha');
    const tag = page.locator('[data-key="value-Tag"]');
    for (const [text, written] of [['v1.0', ' tag: "v1.0"'], ['v2 & more', ' tag: "v2 & more"'], ['', '']]) {
        await tag.fill(text);
        await tag.press('Enter');
        await now(source.replace('"Alpha"', `"Alpha"${written}`));
        await at.drawn();
        assert.equal(await tag.inputValue(), text);
    }
    // A table is for numbers and dates.
    assert.equal(await page.locator('.values-table').count(), 0);
    await at.close();
});

it('a statement goes into another by the keys and by the panel', async () => {
    const at = await site.open({ source: 'kanban\n  a[Alpha]\n    x[One]\n  b[Beta]\n' }), { page } = at, now = text => page.waitForFunction(text => inside.getElementById('source').value === text, text);
    await at.click('One');
    await page.waitForFunction(() => inside.querySelector('[data-key=home]'));
    await page.keyboard.press('Alt+ArrowRight');
    await now('kanban\n  a[Alpha]\n  b[Beta]\n    x[One]\n');
    await at.drawn();
    await page.locator('[data-key=home]').selectOption({ label: 'Alpha' });
    await now('kanban\n  a[Alpha]\n    x[One]\n  b[Beta]\n');
    await at.close();
    const tree = await site.open({ source: 'treeView-beta\n  Alpha\n  Beta\n    Deep\n' });
    const then = text => tree.page.waitForFunction(text => inside.getElementById('source').value === text, text);
    await tree.click('Beta');
    await tree.page.waitForFunction(() => inside.querySelector('[data-key=label]')?.value === 'Beta');
    await tree.page.keyboard.press('Alt+ArrowRight');
    await then('treeView-beta\n  Alpha\n    Beta\n      Deep\n');
    await tree.drawn();
    await tree.page.keyboard.press('Alt+ArrowLeft');
    await then('treeView-beta\n  Alpha\n  Beta\n    Deep\n');
    await tree.close();
});

it('a drag past where the edge can follow still changes the value', async () => {
    // The larger circle and the larger tile come first: both jump when they get to be that, and no value has its edge at the pointer.
    for (const [type, x] of [['venn', 120], ['treemap', -120]]) {
        const one = drags[type], at = await site.open({ source: one.source }), { page } = at, from = await edgeOf(page, one, one.id), side = from.edge === 'left' ? 6 : -6;
        await page.mouse.move(from.x + side, from.y);
        await page.waitForSelector('.grip');
        await page.mouse.move(from.x, from.y);
        await page.mouse.down();
        await page.mouse.move(from.x + x, from.y, { steps: 5 });
        await page.mouse.up();
        await page.waitForFunction(old => inside.getElementById('source').value !== old, one.source);
        const [, now] = type === 'venn' ? /"Bees"\]: (\d+)/.exec(await at.source()) : /"Small": (\d+)/.exec(await at.source());
        assert.ok(+now > (type === 'venn' ? 200 : 60) && +now < 1000, now);
        await at.close();
    }
});

/** The turn between two places around the middle of a pie. */
const angle = (page, a, b) => page.evaluate(async ({ a, b }) => {
    const editor = document.querySelector('diagramma-editor'), { parts } = await editor.engine.render(editor.value), grip = parts.find(p => p.grips?.length).grips[0], svg = inside.querySelector('.drawing-holder').shadowRoot.querySelector('svg');
    const c = new DOMPoint(+grip.cx, +grip.cy).matrixTransform(svg.getScreenCTM());
    return Math.atan2(a.y - c.y, a.x - c.x) - Math.atan2(b.y - c.y, b.x - c.x);
}, { a, b });

it('values are fields and a table in the panel, and the arrow keys change them', async () => {
    const source = 'gantt\n  dateFormat YYYY-MM-DD\n  Alpha :a, 2026-01-01, 10d\n  Beta :after a, 5d\n', at = await site.open({ source }), { page } = at;
    const now = text => page.waitForFunction(text => inside.getElementById('source').value.includes(text), text);
    await at.click('Alpha');
    const length = page.locator('[data-key="value-Length"]');
    assert.equal(await length.inputValue(), '10d');
    await length.fill('2w');
    await length.press('Enter');
    await now('2026-01-01, 2w');
    await at.drawn();
    // Up in the field: a day more, and the field keeps the keyboard.
    await length.press('ArrowUp');
    await now('2026-01-01, 15d');
    await at.drawn();
    assert.equal(await page.evaluate(() => inside.activeElement.dataset.key), 'value-Length');
    await page.locator('[data-key="value-Start"]').fill('2026-02-03');
    await page.locator('[data-key="value-Start"]').press('Enter');
    await now('2026-02-03, 15d');
    await at.drawn();
    // The table has the other task too; it follows, so it has no start of its own.
    const cell = page.getByLabel('Length of Beta');
    await cell.fill('1w');
    await cell.press('Tab');
    await now(':after a, 1w');
    await at.drawn();
    assert.equal(await page.getByLabel('Start of Beta').count(), 0);
    // A handle by the keys: a run of them is one step to undo.
    await page.locator('#stage').focus();
    await page.keyboard.press('v');
    await page.waitForFunction(() => inside.activeElement.getAttribute('role') === 'slider');
    await page.keyboard.press('ArrowRight');
    await now('2026-02-04');
    await page.keyboard.press('ArrowRight');
    await now('2026-02-05');
    await at.drawn();
    assert.equal(await page.evaluate(() => inside.activeElement.getAttribute('role')), 'slider');
    await page.keyboard.press('Escape');
    await page.keyboard.press('Control+z');
    await now('2026-02-03');
    await at.drawn();
    await cell.fill('soon');
    await cell.press('Enter');
    await page.waitForFunction(() => /needs a date|a length such as/.test(inside.textContent));
    await at.close();
});

it('a click on the plus of a side adds a connected element there, after or before', async () => {
    for (const [source, side, wanted] of [
        ['flowchart LR\n  a[Alpha]\n', 1, /a --> New\n/], ['flowchart LR\n  a[Alpha]\n', 3, /New --> a\n/], ['flowchart TD\n  a[Alpha]\n', 0, /New --> a\n/], ['flowchart BT\n  a[Alpha]\n', 0, /a --> New\n/],
        ['stateDiagram-v2\n  direction LR\n  Alpha\n', 3, /--> Alpha/], ['erDiagram\n  Alpha\n', 2, /Alpha .*ENTITY/], ['classDiagram\n  class Alpha\n', 2, /Alpha .*New/],
    ]) {
        const at = await site.open({ source }), { page } = at, { x, y } = await at.at('Alpha');
        await page.mouse.move(x, y);
        const box = await page.locator('.handle').nth(side).boundingBox();
        await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
        await page.locator('.rename').press('Enter');
        await at.drawn();
        assert.match(await at.source(), wanted, `${source} ${side}`);
        await at.close();
    }
});

it('a dark editor draws a diagram without a theme dark, and exports it as it is', async () => {
    const at = await site.open({ source: 'flowchart LR\n  a --> b\n', colorScheme: 'dark' }), { page } = at;
    const paper = () => page.evaluate(() => inside.querySelector('.drawing-holder').shadowRoot.querySelector('[data-paper]').dataset.paper);
    assert.notEqual(await paper(), '#ffffff');
    assert.match(await page.evaluate(() => document.querySelector('diagramma-editor').export('svg')), /fill="#ffffff"/);
    await page.emulateMedia({ colorScheme: 'light' });
    await page.waitForFunction(() => inside.querySelector('.drawing-holder').shadowRoot.querySelector('[data-paper]').dataset.paper === '#ffffff');
    await at.write('---\nconfig:\n  theme: forest\n---\nflowchart LR\n  a --> b\n');
    const own = await paper();
    await page.emulateMedia({ colorScheme: 'dark' });
    await at.drawn();
    assert.equal(await paper(), own);
    await at.close();
});

it('the plus on a link puts a step in between, which one undo takes out', async () => {
    const source = 'flowchart LR\n  a[Alpha] -. maybe .-> b[Beta]\n  b --> c[Gamma]\n', at = await site.open({ source }), { page } = at;
    await page.click('#code-toggle');
    await at.drawn();
    await page.waitForTimeout(200);
    const label = await at.at('maybe');
    // Both halves of a line that its label parts are the link.
    for (const off of [-34, 34]) {
        await page.mouse.move(5, 500);
        await page.mouse.move(label.x + off, label.y);
        await page.waitForSelector('.insert');
    }
    await page.locator('.insert').click();
    await page.locator('.rename').press('Escape');
    const text = await at.source();
    assert.match(text, /a -\.->\|"maybe"\| New\n/);
    assert.match(text, /New -\.-> b\n/);
    assert.match(text, /b --> c\[Gamma\]/);
    await page.keyboard.press('Control+z');
    await at.drawn();
    assert.equal(await at.source(), source);
    await at.close();
});

it('a shape is dragged into a group and out of it', async () => {
    const source = 'flowchart LR\n  a[Alpha] --> b[Beta]\n  subgraph g[Team]\n    b\n    c[Gamma]\n  end\n', at = await site.open({ source }), { page } = at;
    const team = await at.at('Team');
    await at.drag(await at.at('Alpha'), team);
    await page.waitForFunction(old => inside.getElementById('source').value !== old, source);
    await at.drawn();
    assert.match(await at.source(), /subgraph g\[Team\][^]*\n    a\n[^]*end/);
    const { x, y } = await at.at('Gamma');
    await at.drag({ x, y }, { x, y: y + 260 });
    await page.waitForFunction(() => /end\n[^]*c\[Gamma\]|c\[Gamma\][^]*subgraph/.test(inside.getElementById('source').value));
    await at.close();
});
