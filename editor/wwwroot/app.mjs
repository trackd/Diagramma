// The page: joins the code pane, the drawing, the designer and the dialogs. The source text is the only state.
import { CodePane } from './code.mjs';
import { Designer } from './designer.mjs';
import { $, button, closeButtons, copy, h, item, openMenu, say, shutMenu, toast } from './dom.mjs';
import * as drafts from './drafts.mjs';
import * as engine from './engine.mjs';
import { StaleError } from './engine.mjs';
import { ExportDialog } from './export.mjs';
import { Gallery, template } from './gallery.mjs';
import { fillIcons } from './icons.mjs';
import { clearHash, fromHash, openedHash, toLink } from './share.mjs';
import './site.mjs';
import { DrawingView, readSvg } from './view.mjs';

const themes = [['', 'Default'], ['redux', 'Redux'], ['redux-dark', 'Redux dark'], ['redux-color', 'Redux colour'], ['redux-dark-color', 'Redux dark colour'], ['neo', 'Neo'], ['neo-dark', 'Neo dark'],
    ['classic', 'Classic'], ['classic-dark', 'Classic dark'], ['default', 'Lavender'], ['dark', 'Dark'], ['forest', 'Forest'], ['neutral', 'Neutral'], ['base', 'Base']];
const looks = [['', 'Default'], ['classic', 'Classic'], ['neo', 'Neo']];
const layouts = [['', 'Default'], ['dagre', 'Dagre'], ['elk', 'ELK'], ['tidy-tree', 'Tidy tree'], ['grid', 'Grid'], ['cose-bilkent', 'Cose']];
const directions = [['TB', 'Down'], ['BT', 'Up'], ['LR', 'Right'], ['RL', 'Left']];
const empty = 'flowchart LR\n';
const maxShownProblems = 100;

fillIcons(document);
const code = new CodePane($('code-pane'));
const view = new DrawingView($('stage'));
let draft = null, drawn = null, typeNames = new Map(), saveTimer = 0, drawTimer = 0, turn = 0, settled = Promise.resolve(), linking = false;

const designer = new Designer(view, applyEdit);
const gallery = new Gallery(useTemplate);
const exporting = new ExportDialog(() => ({ source: code.text, svg: drawn?.source === code.text ? drawn.svg : '', name: draft?.name ?? 'diagram', broken: drawn?.source !== code.text || !drawn.svg }));
closeButtons($('keys'));

// ---- Drawing ----

function draw(wait = 0) {
    clearTimeout(drawTimer);
    document.documentElement.dataset.busy = '';
    if (wait) drawTimer = setTimeout(() => { settled = drawNow(); }, wait);
    else settled = drawNow();
    return settled;
}

async function drawNow() {
    const mine = ++turn, page = document.documentElement;
    try {
        await drawTurn(mine);
    } finally {
        // For the tests, and for anyone who scripts the page: the drawing on show is of a text this long.
        if (mine === turn) { delete page.dataset.busy; page.dataset.drawn = String(code.text.length); }
    }
}

async function drawTurn(mine) {
    const source = code.text;
    if (!source.trim()) {
        drawn = null;
        view.clear();
        designer.update(null, []);
        showProblems([]);
        showEmpty('An empty page. Write Mermaid in the code, or pick a template.');
        showStatus();
        return;
    }
    let answer, model = null;
    try {
        answer = await engine.render(source, {}, { urgency: engine.Urgent, key: 'draw' });
        if (mine !== turn) return;
        if (answer.svg) model = await engine.model(source, { urgency: engine.Urgent, key: 'model' });
    } catch (error) {
        if (error instanceof StaleError || mine !== turn) return;
        showEmpty('The drawing part did not start. Reload the page to try again.');
        toast(`The drawing did not work: ${error.message}`, true);
        return;
    }
    if (mine !== turn) return;
    const svg = answer.svg ? readSvg(answer.svg) : null;
    showProblems(answer.diagnostics);
    $('stage').classList.toggle('is-stale', !svg);
    if (svg) {
        $('empty').hidden = true;
        drawn = { ...answer, source };
        view.show(svg, answer.width, answer.height, answer.parts);
        designer.update(model, answer.parts, source);
        showStyle(model);
    } else {
        designer.pause();
        if (!view.svg) showEmpty('The code has a mistake. The list under the code shows where.');
    }
    showStatus(answer);
}

function showEmpty(message) {
    $('empty').textContent = message;
    if (!view.svg && !code.text.trim()) $('empty').append(h('br'), h('button', { type: 'button', class: 'main', onclick: () => gallery.open() }, 'Open templates'));
    $('empty').hidden = false;
}

function showStatus(answer = null) {
    const type = answer?.type ?? '', name = typeNames.get(type) ?? type, status = $('status');
    status.replaceChildren();
    if (!answer) return;
    if (!answer.svg) { status.append(view.svg ? 'The last drawing, until the mistake is gone' : ''); return; }
    status.append(h('span', { class: 'status-type' }, name));
    if (!designer.editable) status.append(h('span', { class: 'status-hint' }, 'Here the mouse finds text: click a part to see it in the code. Change this type in the code.'));
    else status.append(h('span', { class: 'faint' }, `${answer.width} × ${answer.height}, ${answer.ms < 1 ? 'under 1' : Math.round(answer.ms)} ms`));
}

function showProblems(all) {
    code.problems = all;
    const box = $('problems'), errors = all.filter(p => p.severity === 'error').length, others = all.length - errors;
    if (box.hidden && errors) box.open = true;
    box.hidden = all.length === 0;
    box.classList.toggle('has-errors', errors > 0);
    $('tab-code').classList.toggle('has-errors', errors > 0);
    const parts = [];
    if (errors) parts.push(errors === 1 ? '1 mistake' : `${errors} mistakes`);
    if (others) parts.push(others === 1 ? '1 remark' : `${others} remarks`);
    $('problem-count').textContent = parts.join(', ');
    $('problem-list').replaceChildren(...all.slice(0, maxShownProblems).map(problem => h('li', {}, h('button', { type: 'button', class: `problem is-${problem.severity}`, onclick: () => { showTab('code'); code.select(problem.start, problem.length); } },
        h('span', { class: 'place' }, `Line ${problem.line}`), h('span', {}, problem.message)))));
}

// ---- Changes by mouse ----

// One after the other: each is made in the text that the one before left.
let editing = Promise.resolve();
function applyEdit(change, onSelect = () => { }, joined = false) {
    const run = async () => {
        for (let tries = 0; tries < 3; tries++) {
            const source = code.text;
            let answer;
            try { answer = await engine.edit(source, change); } catch (error) { return { error: `This change did not work: ${error.message}` }; }
            if (answer.error) return answer;
            if (code.text !== source) continue;
            onSelect(answer.select);
            linking = true;
            code.replace(answer.source, answer.select, joined);
            if (answer.select) code.reveal(answer.select.start);
            linking = false;
            await draw();
            return answer;
        }
        return { error: 'The code changed meanwhile. Try again.' };
    };
    return editing = editing.then(run, run);
}

// ---- Theme, look, layout, direction ----

function fill(select, all) { select.replaceChildren(...all.map(([value, name]) => new Option(name, value))); }
fill($('theme'), themes);
fill($('look'), looks);
fill($('layout'), layouts);
fill($('direction'), directions);

// What the block at the top says; the C# side writes it, reading one plain key is enough to show it.
function configured(key) {
    const front = /^\s*---\r?\n([\s\S]*?)\r?\n---/.exec(code.text)?.[1] ?? '';
    const line = new RegExp(`^config:\\s*\\r?\\n(?:[ \\t]+.*\\r?\\n?)*?[ \\t]+${key}:[ \\t]*["']?([\\w-]+)`, 'm').exec(front);
    return line?.[1] ?? '';
}

function showStyle(model) {
    for (const select of document.querySelectorAll('[data-config]')) {
        const value = model?.[select.dataset.config] ?? configured(select.dataset.config);
        select.querySelector('[data-own]')?.remove();
        if (![...select.options].some(option => option.value === value)) {
            const option = new Option(value, value);
            option.dataset.own = '';
            select.append(option);
        }
        select.value = value;
    }
    const direction = $('direction'), turns = model?.editable && ['flowchart', 'class', 'state', 'er', 'swimlane'].includes(model.type);
    direction.disabled = !turns;
    direction.value = turns ? { TD: 'TB', '': 'TB' }[model.direction] ?? model.direction : 'TB';
    $('layout').disabled = !['flowchart', 'class', 'state', 'er', 'mindmap', 'requirement', 'agentflow', 'swimlane', 'usecase'].includes(model?.type);
}

for (const select of document.querySelectorAll('[data-config]')) select.addEventListener('change', async () => {
    const answer = await applyEdit({ op: 'config', key: select.dataset.config, value: select.value || null });
    if (answer.error) { toast(answer.error, true); showStyle(designer.model); }
});
$('direction').addEventListener('change', async () => {
    const answer = await applyEdit({ op: 'direction', direction: $('direction').value });
    if (answer.error) { toast(answer.error, true); showStyle(designer.model); }
});
$('style-open').addEventListener('click', () => {
    const open = $('style').classList.toggle('is-open');
    $('style-open').setAttribute('aria-expanded', String(open));
    if (open) $('theme').focus();
});
addEventListener('pointerdown', event => { if (!event.target.closest?.('#style, #style-open')) closeStyle(); });
$('style').addEventListener('keydown', event => { if (event.key === 'Escape' && $('style').classList.contains('is-open')) { closeStyle(); $('style-open').focus(); } });
function closeStyle() {
    $('style').classList.remove('is-open');
    $('style-open').setAttribute('aria-expanded', 'false');
}

// ---- Code and drawing point at each other ----

designer.addEventListener('select', event => {
    const span = event.detail?.range;
    code.focused = span?.length ? span : null;
    if (span?.length) {
        linking = true;
        code.select(span.start, span.length, false);
        linking = false;
    }
});
designer.addEventListener('hover', event => { code.focused = event.detail?.range ?? designer.selected?.range ?? null; });
designer.addEventListener('show-code', event => { showTab('code'); code.select(event.detail.range.start, event.detail.range.length); });
code.addEventListener('move', () => {
    // Only when the drawing is of this very text are the places right.
    if (linking || drawn?.source !== code.text || document.activeElement !== $('source')) return;
    designer.selectQuietly(designer.thingAtText(code.selection.start));
});

code.addEventListener('change', event => {
    code.focused = null;
    $('undo').disabled = !code.canUndo;
    $('redo').disabled = !code.canRedo;
    if (!$('find').hidden) find(0, false);
    if (event.detail !== 'load') keep();
    if (event.detail === 'replace') return;
    // A pause of a blink: a quick typist's half words are not drawn, and a slow drawing holds nothing up.
    draw(event.detail === 'type' ? Math.min(400, Math.max(60, (drawn?.ms ?? 0) * 1.5)) : 0);
});

$('undo').addEventListener('click', () => code.undo());
$('redo').addEventListener('click', () => code.redo());

// ---- Find ----

let found = [], foundAt = 0;
function find(step = 0, jump = true) {
    const word = $('find-text').value.toLowerCase(), text = code.text.toLowerCase();
    found = [];
    if (word) for (let at = text.indexOf(word); at >= 0 && found.length < 5000; at = text.indexOf(word, at + word.length)) found.push(at);
    if (step === 0) foundAt = Math.max(0, found.findIndex(at => at >= code.selection.start));
    else foundAt = (foundAt + step + found.length) % (found.length || 1);
    $('find-count').textContent = word ? found.length ? `${foundAt + 1} of ${found.length}` : 'Nothing found' : '';
    code.marks = found.map((start, i) => ({ start, length: word.length, here: i === foundAt }));
    if (jump && found.length) code.select(found[foundAt], word.length, false);
}
function openFind() {
    showTab('code');
    const { start, end } = code.selection;
    if (end > start && end - start < 80 && !code.text.slice(start, end).includes('\n')) $('find-text').value = code.text.slice(start, end);
    $('find').hidden = false;
    $('find-text').focus();
    $('find-text').select();
    find(0, false);
}
function closeFind() {
    $('find').hidden = true;
    code.marks = [];
    code.focus();
}
$('find-open').addEventListener('click', openFind);
$('find-close').addEventListener('click', closeFind);
$('find-text').addEventListener('input', () => find());
$('find-before').addEventListener('click', () => find(-1));
$('find').addEventListener('submit', event => { event.preventDefault(); find(1); });
$('find').addEventListener('keydown', event => {
    if (event.key === 'Escape') { event.preventDefault(); closeFind(); }
    if (event.key === 'Enter' && event.shiftKey && event.target === $('find-text')) { event.preventDefault(); find(-1); }
});

// ---- Drafts ----

function keep() {
    clearTimeout(saveTimer);
    saveTimer = setTimeout(keepNow, 300);
}
function keepNow() {
    clearTimeout(saveTimer);
    saveTimer = 0;
    if (!draft) return;
    drafts.save(draft.id, code.text);
    $('saved').textContent = drafts.kept ? '' : 'Not saved: this browser refuses storage';
}
addEventListener('pagehide', () => { if (saveTimer) keepNow(); });

function openDraft(id) {
    if (saveTimer) keepNow();
    drafts.open(id);
    draft = drafts.current();
    $('draft-name').textContent = draft.name;
    view.clear();
    code.load(drafts.source(id));
}

function newDraft(name, text) {
    if (saveTimer) keepNow();
    openDraft(drafts.create(name, text).id);
    if (!drafts.kept) $('saved').textContent = 'Not saved: this browser refuses storage';
}

async function useTemplate(entry) {
    try {
        newDraft(entry.title, await template(entry.file));
        $('stage').focus({ preventScroll: true });
    } catch (error) {
        toast(error.message, true);
    }
}

$('new').addEventListener('click', () => {
    newDraft('Untitled', empty);
    showTab(matchMedia('(max-width: 760px)').matches ? 'code' : null);
    code.select(empty.length, 0);
    toast('A new diagram. The old one is in your diagrams.');
});
$('templates').addEventListener('click', () => gallery.open());

$('drafts').addEventListener('click', () => {
    if (saveTimer) keepNow();
    const name = h('input', { type: 'text', value: draft.name, 'aria-label': 'Name of this diagram', maxlength: '80', onkeydown: event => { if (event.key === 'Enter') { event.preventDefault(); shutMenu(); } }, onchange: () => {
        const value = name.value.trim();
        if (!value) return;
        drafts.rename(draft.id, value);
        draft = drafts.current();
        $('draft-name').textContent = draft.name;
    } });
    const list = h('div', { class: 'draft-list' }, drafts.list().map(d => h('div', { class: 'draft-row' },
        item([h('span', {}, d.name), h('span', { class: 'faint' }, when(d.changed))], () => { if (d.id !== draft.id) openDraft(d.id); }, { checked: d.id === draft.id, label: d.name }),
        button('trash', `Delete ${d.name}`, () => removeDraft(d), { class: 'quiet only-icon danger' }))));
    openMenu($('drafts'), h('div', { class: 'drafts-menu' }, h('label', { class: 'field' }, h('span', {}, 'Name'), name), h('div', { class: 'menu-title' }, 'Your diagrams, kept in this browser'), list), { label: 'Your diagrams', takeFocus: true });
});

function removeDraft(d) {
    shutMenu();
    const text = drafts.source(d.id), here = d.id === draft.id;
    drafts.remove(d.id);
    if (here) {
        clearTimeout(saveTimer);
        saveTimer = 0;
        const next = drafts.list()[0];
        if (next) openDraft(next.id); else newDraft('Untitled', empty);
    }
    toast(`Deleted “${d.name}”. `);
    $('toast').append(h('button', { type: 'button', class: 'as-link', onclick: () => { newDraft(d.name, text); $('toast').hidden = true; } }, 'Bring it back'));
}

function when(time) {
    const minutes = Math.round((Date.now() - time) / 60000);
    return minutes < 1 ? 'now' : minutes < 60 ? `${minutes} min ago` : minutes < 60 * 24 ? `${Math.round(minutes / 60)} h ago` : new Date(time).toLocaleDateString();
}

// ---- Bar ----

$('share').addEventListener('click', async () => copy(await toLink(code.text), 'Link copied. It holds the whole diagram.'));
$('export').addEventListener('click', openExport);
async function openExport() {
    // What was typed last may still wait to be drawn.
    if (drawn?.source !== code.text) await draw();
    exporting.open();
}

const mac = /Mac|iP/.test(navigator.platform), control = mac ? '⌘' : 'Ctrl';
const shortcuts = [
    ['Everywhere', [[`${control} K`, 'Templates'], [`${control} E`, 'Export'], [`${control} S`, 'Copy a link'], [`${control} F`, 'Find in the code'], [`${control} Z`, 'Undo'], [`${control} Shift Z`, 'Redo'], ['F6', 'Between code and drawing'], ['?', 'This list, in the drawing']]],
    ['Code', [['Tab', 'Indent'], ['Shift Tab', 'Less indent'], [`${control} /`, 'Comment on or off'], ['Esc, then Tab', 'Leave the code']]],
    ['Drawing', [['Arrows', 'Next element that way'], ['Enter', 'Rename'], ['Tab', 'Add a connected element'], ['N', 'Add an element'], ['C', 'Connect to…'], ['Shift F10', 'Tools of the selection'], ['Delete', 'Delete'], ['Esc', 'Let go'], ['Shift arrows', 'Move the drawing'], ['+  -', 'Zoom'], ['0  1', 'Full size, fit']]],
];
$('keys-list').append(...shortcuts.map(([title, rows]) => h('section', {}, h('h3', {}, title), h('dl', {}, rows.map(([keys, what]) => h('div', {}, h('dt', {}, h('kbd', {}, keys)), h('dd', {}, what)))))));
$('help').addEventListener('click', () => $('keys').showModal());

addEventListener('keydown', event => {
    if (document.querySelector('dialog[open]')) return;
    const command = (event.ctrlKey || event.metaKey) && !event.altKey, key = event.key.toLowerCase();
    if (command && key === 'k') gallery.open();
    else if (command && key === 'e') openExport();
    else if (command && key === 's') $('share').click();
    else if (command && key === 'f') openFind();
    else if (command && (key === 'z' || key === 'y') && !event.target.matches('input, textarea')) { if (key === 'y' || event.shiftKey) code.redo(); else code.undo(); }
    else if (event.key === 'F6') {
        const toCode = $('drawing-pane').contains(document.activeElement);
        showTab(toCode ? 'code' : 'drawing');
        if (toCode) code.focus(); else $('stage').focus();
    } else if (event.key === '?' && !event.target.matches('input, textarea, select')) $('keys').showModal();
    else return;
    event.preventDefault();
});

// ---- Zoom, split and tabs ----

$('zoom-in').addEventListener('click', () => view.zoomTo(view.zoom * 1.25));
$('zoom-out').addEventListener('click', () => view.zoomTo(view.zoom / 1.25));
$('zoom-full').addEventListener('click', () => view.zoomTo(1));
$('zoom-fit').addEventListener('click', () => view.fit());
view.addEventListener('moved', () => { $('zoom-full').textContent = `${Math.round(view.zoom * 100)}%`; });

const split = $('split'), work = $('work');
function setSplit(percent, remember = true) {
    percent = Math.min(75, Math.max(20, percent));
    work.style.setProperty('--code-width', `${percent}%`);
    split.setAttribute('aria-valuenow', String(Math.round(percent)));
    if (remember) try { localStorage.setItem('diagramma.split', String(percent)); } catch { /* Only this visit, then. */ }
}
split.addEventListener('pointerdown', event => { split.setPointerCapture(event.pointerId); event.preventDefault(); split.focus({ preventScroll: true }); });
split.addEventListener('pointermove', event => { if (split.hasPointerCapture(event.pointerId)) setSplit((event.clientX - work.getBoundingClientRect().left) / work.clientWidth * 100); });
split.addEventListener('dblclick', () => setSplit(38));
split.addEventListener('keydown', event => {
    const step = { ArrowLeft: -2, ArrowRight: 2 }[event.key];
    if (step) { event.preventDefault(); setSplit(Number(split.getAttribute('aria-valuenow')) + step); }
});
try { setSplit(Number(localStorage.getItem('diagramma.split')) || 38, false); } catch { setSplit(38, false); }

function showTab(name) {
    if (!name) return;
    work.dataset.tab = name;
    for (const tab of ['code', 'drawing']) {
        $(`tab-${tab}`).setAttribute('aria-selected', String(tab === name));
        $(`tab-${tab}`).tabIndex = tab === name ? 0 : -1;
    }
}
for (const tab of ['code', 'drawing']) {
    $(`tab-${tab}`).addEventListener('click', () => showTab(tab));
    $(`tab-${tab}`).addEventListener('keydown', event => {
        if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
        const other = tab === 'code' ? 'drawing' : 'code';
        showTab(other);
        $(`tab-${other}`).focus();
    });
}

// ---- Start ----

async function openLink() {
    const hash = openedHash();
    if (!hash) return false;
    clearHash();
    try {
        const text = await fromHash(hash);
        if (text === null) return false;
        // The same link again opens the draft it made before, if nobody changed it.
        const same = drafts.list().find(d => drafts.source(d.id) === text);
        if (same) openDraft(same.id); else newDraft('From a link', text);
        say('The diagram from the link is open.');
        return true;
    } catch (error) {
        toast(error.message, true);
        return false;
    }
}

async function start() {
    fetch(new URL('./templates/index.json', import.meta.url)).then(answer => answer.json()).then(index => {
        typeNames = new Map(index.types.map(t => [t.id, t.name]));
        if (drawn) showStatus(drawn);
    }).catch(() => { });
    if (!await openLink()) {
        const last = drafts.current() ?? drafts.list()[0];
        if (last) openDraft(last.id);
        else newDraft('My first diagram', await template('flowchart/start.mmd').catch(() => empty));
    }
    addEventListener('hashchange', openLink);
    try { if (window.parent !== window) window.parent.addEventListener('hashchange', openLink); } catch { /* Another origin holds the page. */ }
    await settled;
    document.documentElement.dataset.ready = '';
}
start();
