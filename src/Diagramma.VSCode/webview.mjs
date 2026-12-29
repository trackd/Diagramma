// The page in VS Code's panels: one <diagramma-editor>. The document is VS Code's, and so are the drawings: each call to C# goes to the extension.
import { Engine } from './element/diagramma-editor.mjs';

const vscode = acquireVsCodeApi(), { body } = document;
const editor = document.createElement('diagramma-editor');
const isPreview = body.dataset.view === 'preview', calls = new Map();
let lastCall = 0, shown = '';

const isDark = () => body.classList.contains('vscode-dark') || body.classList.contains('vscode-high-contrast') && !body.classList.contains('vscode-high-contrast-light');

/** On the screen a diagram that names no theme is light or dark as VS Code is, in the preview and in the designer. An export is not. */
class PanelEngine extends Engine {
    render(source, settings, options) {
        // What the editor draws to show has an urgency; an export asks without options.
        return super.render(source, options && isDark() ? { ...settings, theme: 'mermaid13-dark' } : settings, options);
    }
}

function call(name, args) {
    return new Promise((resolve, reject) => {
        calls.set(++lastCall, { resolve, reject });
        vscode.postMessage({ kind: 'call', id: lastCall, name, args });
    });
}

function followTheme() {
    const theme = isDark() ? 'dark' : 'light';
    if (editor.theme === theme) return;
    editor.theme = theme;
    // A new engine draws the diagram again.
    editor.engine = new PanelEngine({ call });
}

// ---- The designer's changes ----

// Each change was made in the text that the one before left, so they go one by one, and each says which version of the document it is for.
let version = 0, isWaiting = false;
const changes = [];
const whenSent = [];
/** Resolves when the document has every change, or has refused one. */
const allSent = () => isWaiting || changes.length ? new Promise(resolve => whenSent.push(resolve)) : Promise.resolve();

function sendNext() {
    if (isWaiting) return;
    if (!changes.length) {
        for (const resolve of whenSent.splice(0)) resolve();
        return;
    }
    isWaiting = true;
    vscode.postMessage({ kind: 'edit', version, ...changes.shift() });
}

const does = {
    answer({ id, value, error }) {
        const { resolve, reject } = calls.get(id);
        calls.delete(id);
        if (error === undefined) resolve(value); else reject(new Error(error));
    },
    accepted(message) {
        isWaiting = false;
        version = message.version;
        sendNext();
    },
    rejected({ reason, ...message }) {
        // The document is right. What was changed here meanwhile stood on a text that is gone.
        isWaiting = false;
        changes.length = 0;
        does.document(message);
        editor.shell.toast(reason, true);
        sendNext();
    },
    document({ text, key, position, name, readOnly, ...message }) {
        // The answer to the change on its way comes after this, and brings the text again when the change could not be made.
        if (isWaiting || changes.length) return;
        version = message.version;
        if (!isPreview) {
            editor.name = name;
            editor.readOnly = readOnly;
        }
        // Another diagram starts anew; a change in this one keeps the place and the zoom.
        if (key === shown) editor.value = text; else editor.load(text);
        shown = key;
        if (position !== undefined) editor.showPosition(position);
    },
    position({ position }) { editor.showPosition(position); },
};

if (isPreview) {
    editor.panels = '';
    editor.readOnly = true;
    editor.addEventListener('elementselect', ({ detail }) => { if (detail?.length) vscode.postMessage({ kind: 'select', start: detail.start, length: detail.length }); });
} else {
    // The undo list is the document's.
    editor.noUndo = true;
    editor.addEventListener('change', ({ detail: { from, to, text } }) => {
        changes.push({ from, to, text });
        sendNext();
    });
    // Ctrl+S: a name that is still being typed goes into the file too. VS Code would save before it has it.
    addEventListener('keydown', async event => {
        if (!(event.ctrlKey || event.metaKey) || event.altKey || event.shiftKey || event.key.toLowerCase() !== 's') return;
        event.preventDefault();
        event.stopImmediatePropagation();
        await editor.finish();
        await allSent();
        vscode.postMessage({ kind: 'saveDocument' });
    }, { capture: true });
    // A page in VS Code has no downloads.
    editor.addEventListener('save', event => {
        event.preventDefault();
        const { name, data } = event.detail;
        vscode.postMessage({ kind: 'save', name, data });
    });
}
followTheme();
new MutationObserver(followTheme).observe(body, { attributeFilter: ['class'] });
addEventListener('message', ({ data }) => { if (Object.hasOwn(does, data?.kind)) does[data.kind](data); });
body.append(editor);
vscode.postMessage({ kind: 'ready' });
