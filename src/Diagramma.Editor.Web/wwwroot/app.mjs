// Our own page around <diagramma-editor>: the reader's drafts, links that hold a diagram, and the site's colours.
import { Engine } from './element/diagramma-editor.mjs';
import { button, h } from './element/dom.mjs';
import * as drafts from './drafts.mjs';
import { fillIcons } from './element/icons.mjs';
import { clearHash, fromHash, openedHash, toLink } from './share.mjs';
import { followSite } from './site.mjs';

const $ = id => document.getElementById(id);
const empty = 'flowchart LR\n';
const editor = $('editor'), { shell } = editor;
let draft = null, saveTimer = 0;

fillIcons(document);
followSite(theme => { editor.theme = theme; });
editor.toLink = toLink;
// With `?dev` the calls go to the development server in place of the WebAssembly module.
if (new URLSearchParams(location.search).has('dev')) editor.engine = new Engine({ call: askServer });

async function askServer(name, args) {
    const answer = await fetch(`./engine/${name}`, { method: 'POST', body: JSON.stringify(args.map(arg => arg instanceof Uint8Array ? [...arg] : arg)) });
    if (!answer.ok) throw new Error(`${name}: ${answer.status} ${await answer.text()}`);
    return name === 'png' ? new Uint8Array(await answer.arrayBuffer()) : answer.text();
}

// ---- Drafts ----

editor.addEventListener('change', () => {
    clearTimeout(saveTimer);
    saveTimer = setTimeout(keepNow, 300);
});
function keepNow() {
    clearTimeout(saveTimer);
    saveTimer = 0;
    if (!draft) return;
    drafts.save(draft.id, editor.value);
    showKept();
}
function showKept() { $('saved').textContent = drafts.kept ? '' : 'Not saved: this browser refuses storage'; }
addEventListener('pagehide', () => { if (saveTimer) keepNow(); });

function showName() {
    draft = drafts.current();
    $('draft-name').textContent = editor.name = draft.name;
}

function openDraft(id) {
    if (saveTimer) keepNow();
    drafts.open(id);
    showName();
    editor.load(drafts.source(id));
}

function newDraft(name, text) {
    if (saveTimer) keepNow();
    openDraft(drafts.create(name, text).id);
    if (!drafts.kept) showKept();
}

editor.addEventListener('template', event => {
    event.preventDefault();
    newDraft(event.detail.title, event.detail.value);
});

editor.addEventListener('open', event => {
    event.preventDefault();
    const { name, value } = event.detail;
    openOrKeep(name, value);
});

// The same diagram again opens the draft it made before, if nobody changed it.
function openOrKeep(name, text) {
    // What was just typed is no part of the kept text yet.
    if (saveTimer) keepNow();
    const same = drafts.list().find(d => drafts.source(d.id) === text);
    if (same) openDraft(same.id); else newDraft(name, text);
}

$('new').addEventListener('click', () => {
    newDraft('Untitled', empty);
    editor.showPosition(empty.length);
    editor.show('code');
    shell.toast('A new diagram. The old one is in your diagrams.');
});

$('drafts').addEventListener('click', () => {
    if (saveTimer) keepNow();
    const name = h('input', { type: 'text', value: draft.name, 'aria-label': 'Name of this diagram', maxlength: '80', onkeydown: event => { if (event.key === 'Enter') { event.preventDefault(); shell.shutMenu(); } }, onchange: () => {
        const value = name.value.trim();
        if (!value) return;
        drafts.rename(draft.id, value);
        showName();
    } });
    const list = h('div', { class: 'draft-list' }, drafts.list().map(d => h('div', { class: 'draft-row' },
        shell.item([h('span', {}, d.name), h('span', { class: 'faint' }, when(d.changed))], () => { if (d.id !== draft.id) openDraft(d.id); }, { checked: d.id === draft.id, label: d.name }),
        button('trash', `Delete ${d.name}`, () => removeDraft(d), { class: 'quiet only-icon danger' }))));
    shell.openMenu($('drafts'), h('div', { class: 'drafts-menu' }, h('label', { class: 'field' }, h('span', {}, 'Name'), name), h('div', { class: 'menu-title' }, 'Your diagrams, kept in this browser'), list), { label: 'Your diagrams', takeFocus: true });
});

function removeDraft(d) {
    shell.shutMenu();
    const text = drafts.source(d.id), here = d.id === draft.id;
    drafts.remove(d.id);
    if (here) {
        clearTimeout(saveTimer);
        saveTimer = 0;
        const next = drafts.list()[0];
        if (next) openDraft(next.id); else newDraft('Untitled', empty);
    }
    shell.toast(`Deleted “${d.name}”. `, false, h('button', { type: 'button', class: 'as-link', onclick: () => { newDraft(d.name, text); shell.hideToast(); } }, 'Bring it back'));
}

function when(time) {
    const minutes = Math.round((Date.now() - time) / 60000);
    return minutes < 1 ? 'now' : minutes < 60 ? `${minutes} min ago` : minutes < 60 * 24 ? `${Math.round(minutes / 60)} h ago` : new Date(time).toLocaleDateString();
}

// ---- The page is nothing but the editor ----

$('skip').addEventListener('click', event => { event.preventDefault(); editor.show('code'); });
addEventListener('keydown', event => editor.handleKey(event));

try { editor.codeWidth = Number(localStorage.getItem('diagramma.split')) || 38; } catch { /* Then as the editor has it. */ }
editor.addEventListener('codewidth', event => {
    try { localStorage.setItem('diagramma.split', String(event.detail)); } catch { /* Only this visit, then. */ }
});
try { editor.codeView = localStorage.getItem('diagramma.codeview') || 'mermaid'; } catch { /* Mermaid, then. */ }
editor.addEventListener('codeview', event => {
    try { localStorage.setItem('diagramma.codeview', event.detail); } catch { /* Only this visit, then. */ }
});

// ---- Start ----

async function openLink() {
    const hash = openedHash();
    if (!hash) return false;
    clearHash();
    try {
        const text = await fromHash(hash);
        if (text === null) return await editor.open(hash);
        openOrKeep('From a link', text);
        shell.say('The diagram from the link is open.');
        return true;
    } catch (error) {
        shell.toast(error.message, true);
        return false;
    }
}

async function firstDiagram() {
    try {
        const answer = await fetch('./element/templates/flowchart/start.mmd');
        return answer.ok ? await answer.text() : empty;
    } catch {
        return empty;
    }
}

async function start() {
    if (!await openLink()) {
        const last = drafts.current() ?? drafts.list()[0];
        if (last) openDraft(last.id);
        else newDraft('My first diagram', await firstDiagram());
    }
    addEventListener('hashchange', openLink);
    try { if (window.parent !== window) window.parent.addEventListener('hashchange', openLink); } catch { /* Another origin holds the page. */ }
    await editor.settled();
    document.documentElement.dataset.ready = '';
}
start();
