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
const allSent = () => { sendTyped(); return isWaiting || changes.length ? new Promise(resolve => whenSent.push(resolve)) : Promise.resolve(); };

// Each change is one step in VS Code's undo list. Letters typed in one go are held back for a moment and sent as one: a word, or a run of deletions.
const pause = 400;
/** `from`, `to` and `text` are the change so far, `end` is where the last letter went in the text as it is now. */
let typed = null, timer = 0;

function sendTyped() {
    clearTimeout(timer);
    if (!typed) return;
    const { from, to, text } = typed;
    typed = null;
    changes.push({ from, to, text });
    sendNext();
}

/** Whether a change was one with what is held back; then that has it now. */
function joined({ start, length, text, from, to }) {
    if (!typed) return false;
    if (text !== '') {
        // The next letter of the word, or the space behind it.
        if (typed.text === '' || length || start !== typed.end || /\s$/.test(typed.text) && /^\S/.test(text)) return false;
        typed.text += text;
        typed.end += text.length;
        return true;
    }
    if (typed.text !== '') return false;
    if (start + length === typed.end) {
        // Backspace: what stands before it is still at the same place.
        typed.from = from;
        typed.end = start;
        return true;
    }
    // Delete: the letters behind move up, so on one line the end is as much further.
    if (start !== typed.end || from.line !== to.line || typed.from.line !== typed.to.line) return false;
    typed.to = { line: typed.to.line, character: typed.to.character + length };
    return true;
}

function hold(change) {
    if (!joined(change)) {
        sendTyped();
        const { from, to, text, start } = change;
        typed = { from, to, text, end: start + text.length };
    }
    clearTimeout(timer);
    timer = setTimeout(sendTyped, pause);
}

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
        typed = null;
        does.document(message);
        editor.shell.toast(reason, true);
        sendNext();
    },
    document({ text, key, position, name, readOnly, ...message }) {
        sendTyped();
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
    settings({ includeSource }) { editor.includeSource = includeSource; },
    position({ position }) { editor.showPosition(position); },
};

if (isPreview) {
    editor.panels = '';
    editor.readOnly = true;
    editor.addEventListener('elementselect', ({ detail }) => { if (detail?.length) vscode.postMessage({ kind: 'select', start: detail.start, length: detail.length }); });
} else {
    // The undo list is the document's.
    editor.noUndo = true;
    // Files are opened by VS Code itself.
    editor.panels = 'code csharp designer templates export';
    // Mermaid or C#, as this panel had it: VS Code makes the page anew when the panel comes back.
    editor.codeView = vscode.getState()?.codeView ?? 'mermaid';
    editor.addEventListener('codeview', ({ detail }) => vscode.setState({ ...vscode.getState(), codeView: detail }));
    editor.addEventListener('change', ({ detail }) => {
        const { from, to, text } = detail;
        // A new line, and a paste or a tool that writes for the person, is a step of its own.
        if (detail.isTyped && text.length <= 2 && !text.includes('\n')) { hold(detail); return; }
        sendTyped();
        changes.push({ from, to, text });
        sendNext();
    });
    // Whoever leaves the page may close, save or undo from a menu.
    addEventListener('blur', sendTyped);
    editor.addEventListener('focusout', sendTyped);
    addEventListener('pagehide', sendTyped);
    // Ctrl+S, and undo and redo while a change is on its way: VS Code would do them before it has the change. Any other key of its own finds the change sent.
    addEventListener('keydown', async event => {
        if (!event.ctrlKey && !event.metaKey && !event.altKey && !/^F\d/.test(event.key)) return;
        const key = event.key.toLowerCase(), isCommand = (event.ctrlKey || event.metaKey) && !event.altKey;
        const isSave = isCommand && !event.shiftKey && key === 's', isUndo = isCommand && (key === 'z' || key === 'y');
        const isLate = typed || isWaiting || changes.length > 0;
        if (!isSave && !(isUndo && isLate)) { sendTyped(); return; }
        event.preventDefault();
        event.stopImmediatePropagation();
        if (isSave) await editor.finish();
        await allSent();
        vscode.postMessage({ kind: isSave ? 'saveDocument' : key === 'y' || event.shiftKey ? 'redo' : 'undo' });
    }, { capture: true });
    editor.openCSharp = text => vscode.postMessage({ kind: 'openCSharp', text });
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
