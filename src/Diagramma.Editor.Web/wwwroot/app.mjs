// Our own page around <diagramma-editor>: the reader's drafts, links that hold a diagram, and the site's colours.
import { Engine } from './element/diagramma-editor.mjs';
import { button, h } from './element/dom.mjs';
import * as drafts from './drafts.mjs';
import * as versions from './versions.mjs';
import { fillIcons, icon } from './element/icons.mjs';
import { clearHash, fromHash, openedHash, toLink } from './share.mjs';
import { followSite } from './site.mjs';

const $ = id => document.getElementById(id);
const empty = 'flowchart LR\n';
const editor = $('editor'), { shell } = editor;
let draft = null, saveTimer = 0, told = '';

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
    drafts.save(draft, editor.value);
    showKept();
}
// The text itself is safe in the editor; what is lost is only that it is here the next time.
const troubles = { full: 'Not saved: this browser’s storage is full', refused: 'Not saved: this browser refuses storage' };
function showKept() {
    const trouble = drafts.trouble();
    $('saved').textContent = troubles[trouble] ?? '';
    if (trouble && trouble !== told) shell.toast(`${troubles[trouble]}. Your diagram is here until you close this page. ${trouble === 'full' ? 'Delete a diagram that you no longer need, or export this one.' : 'Export it to keep it.'}`, true);
    told = trouble;
}
addEventListener('beforeunload', event => { if (told && editor.canUndo) event.preventDefault(); });
addEventListener('pagehide', () => { if (saveTimer) keepNow(); });

function showName() {
    draft = drafts.current();
    $('draft-name').textContent = editor.fileName = draft.name;
}

function openDraft(id) {
    if (saveTimer) keepNow();
    drafts.open(id);
    showName();
    editor.load(drafts.source(id));
}

function newDraft(name, text, isLinked = false) {
    if (saveTimer) keepNow();
    openDraft(drafts.create(name, text, isLinked).id);
    showKept();
}

editor.addEventListener('template', event => {
    event.preventDefault();
    newDraft(event.detail.title, event.detail.value);
});

editor.addEventListener('open', event => {
    event.preventDefault();
    const { name, value } = event.detail;
    openOrKeep(name, value, isLinkOpening);
});

// The same diagram again opens the draft it made before, if nobody changed it.
function openOrKeep(name, text, isLinked = false) {
    // What was just typed is no part of the kept text yet.
    if (saveTimer) keepNow();
    const same = drafts.list().find(d => drafts.source(d.id) === text);
    if (same) openDraft(same.id); else newDraft(name, text, isLinked);
}

$('new').addEventListener('click', () => {
    newDraft('Untitled', empty);
    editor.show('drawing');
    shell.toast('A new diagram. The old one is in your diagrams.');
});

$('drafts').addEventListener('click', openDrafts);
function openDrafts() {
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
    shell.openMenu($('drafts'), h('div', { class: 'drafts-menu' }, h('label', { class: 'field' }, h('span', {}, 'Name'), name),
        shell.item([h('span', {}, 'Earlier versions…'), h('span', { class: 'faint' }, String(versions.list(draft.id).length || ''))], openVersions), h('div', { class: 'menu-title' }, 'Your diagrams, kept in this browser'), list), { label: 'Your diagrams', takeFocus: true });
}

// ---- Earlier versions of a draft ----

function openVersions() {
    if (saveTimer) keepNow();
    const all = versions.list(draft.id), name = h('input', { type: 'text', 'aria-label': 'Name for a version of the diagram as it is now', placeholder: 'Such as: before the review', maxlength: '80', autocomplete: 'off', onkeydown: event => { if (event.key === 'Enter') { event.preventDefault(); keep(); } } });
    const keep = () => {
        const value = name.value.trim();
        if (!value) { name.focus(); return; }
        const wrong = versions.keepNamed(draft.id, editor.value, value);
        if (!wrong) reopen();
        shell.toast(wrong || `Kept as “${value}”.`, !!wrong);
    };
    const rows = all.map(version => {
        const time = momentOf(version.time), label = version.name ? `${version.name}, ${time}` : time, lines = version.text.trimEnd().split('\n').length;
        return h('div', { class: 'draft-row' },
            shell.item(version.name ? [h('strong', {}, version.name), h('span', { class: 'faint' }, time)] : [h('span', {}, time), h('span', { class: 'faint' }, lines === 1 ? '1 line' : `${lines} lines`)], () => restore(version), { label: `Go back to ${label}` }),
            button('trash', `Delete the version ${label}`, () => { versions.remove(draft.id, version.id); reopen(); }, { class: 'quiet only-icon danger' }));
    });
    shell.openMenu($('drafts'), h('div', { class: 'drafts-menu' },
        shell.item([icon('left'), h('span', {}, 'Your diagrams')], openDrafts),
        h('div', { class: 'field' }, h('span', {}, `Keep “${draft.name}” as it is now`), h('div', { class: 'version-new' }, name, h('button', { type: 'button', onclick: keep }, 'Keep'))),
        h('div', { class: 'menu-title' }, all.length ? 'Go back to' : 'No versions yet. While you change the diagram, one is kept every minute.'), h('div', { class: 'draft-list' }, rows)), { label: `Versions of ${draft.name}` });
}
function reopen() {
    shell.shutMenu();
    openVersions();
}

function restore(version) {
    if (saveTimer) keepNow();
    if (editor.value === version.text) { shell.toast('The diagram is like this version already.'); return; }
    // What is here now becomes a version too, so there are two ways back: undo, and the list.
    drafts.save(draft, version.text, true);
    editor.value = version.text;
    showKept();
    if (!drafts.trouble()) shell.toast(version.name ? `This is “${version.name}”. ` : `This is the version of ${momentOf(version.time)}. `, false, h('button', { type: 'button', class: 'as-link', onclick: () => { editor.undo(); shell.hideToast(); } }, 'Undo'), 6000);
}

function momentOf(time) {
    const at = new Date(time), clock = at.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
    return at.toDateString() === new Date().toDateString() ? clock : `${at.toLocaleDateString([], { day: 'numeric', month: 'short' })}, ${clock}`;
}

function removeDraft(d) {
    shell.shutMenu();
    const text = drafts.source(d.id), earlier = versions.list(d.id), here = d.id === draft.id;
    drafts.remove(d.id);
    if (here) {
        clearTimeout(saveTimer);
        saveTimer = 0;
        const next = drafts.list()[0];
        if (next) openDraft(next.id); else newDraft('Untitled', empty);
    } else if (told) keepNow();
    shell.toast(`Deleted “${d.name}”. `, false, h('button', { type: 'button', class: 'as-link', onclick: () => { newDraft(d.name, text); versions.restoreAll(draft.id, earlier); shell.hideToast(); } }, 'Bring it back'));
}

function when(time) {
    const minutes = Math.round((Date.now() - time) / 60000);
    return minutes < 1 ? 'now' : minutes < 60 ? `${minutes} min ago` : minutes < 60 * 24 ? `${Math.round(minutes / 60)} h ago` : new Date(time).toLocaleDateString();
}

// ---- The page is nothing but the editor ----

$('skip').addEventListener('click', event => { event.preventDefault(); editor.show('code'); });
addEventListener('keydown', event => editor.handleKey(event));
addEventListener('paste', event => editor.handlePaste(event));

try { editor.codeWidth = Number(localStorage.getItem('diagramma.split')) || 38; } catch { /* Then as the editor has it. */ }
editor.addEventListener('codewidth', event => {
    try { localStorage.setItem('diagramma.split', String(event.detail.codeWidth)); } catch { /* Only this visit, then. */ }
});
// The drawing has all the room until somebody asks for the code.
try { editor.arrangement = localStorage.getItem('diagramma.arrangement') ?? 'no-code'; } catch { editor.arrangement = 'no-code'; }
editor.addEventListener('arrange', event => {
    try { localStorage.setItem('diagramma.arrangement', event.detail.arrangement); } catch { /* Only this visit, then. */ }
});
try { editor.codeView = localStorage.getItem('diagramma.codeview') || 'mermaid'; } catch { /* Mermaid, then. */ }
editor.addEventListener('codeview', event => {
    try { localStorage.setItem('diagramma.codeview', event.detail.codeView); } catch { /* Only this visit, then. */ }
});

// ---- Start ----

let isLinkOpening = false;
async function openLink() {
    const hash = openedHash();
    if (!hash) return false;
    clearHash();
    try {
        const text = await fromHash(hash);
        isLinkOpening = true;
        if (text === null) return await editor.open(hash);
        openOrKeep('From a link', text, true);
        shell.say('The diagram from the link is open.');
        return true;
    } catch (error) {
        shell.toast(error.message, true);
        return false;
    } finally {
        isLinkOpening = false;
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
