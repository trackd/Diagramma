// The page in VS Code's panels: one <diagramma-editor>. The document is VS Code's, and so are the drawings: each call to C# goes to the extension.
import { Engine } from './element/diagramma-editor.mjs';

const vscode = acquireVsCodeApi(), { body } = document;
const editor = document.createElement('diagramma-editor');
const calls = new Map();
let lastCall = 0, shown = '';

const isDark = () => body.classList.contains('vscode-dark') || body.classList.contains('vscode-high-contrast') && !body.classList.contains('vscode-high-contrast-light');

function call(name, args) {
    // A diagram that names no theme is light or dark as VS Code is.
    if (name === 'render' && isDark()) args = [args[0], JSON.stringify({ theme: 'mermaid13-dark' })];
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
    editor.engine = new Engine({ call });
}

const does = {
    answer({ id, value, error }) {
        const { resolve, reject } = calls.get(id);
        calls.delete(id);
        if (error === undefined) resolve(value); else reject(new Error(error));
    },
    document({ text, key, position }) {
        // Another diagram starts anew; a change in this one keeps the place and the zoom.
        if (key === shown) editor.value = text; else editor.load(text);
        shown = key;
        if (position !== undefined) editor.showPosition(position);
    },
    position({ position }) { editor.showPosition(position); },
};

editor.panels = '';
editor.readOnly = true;
followTheme();
new MutationObserver(followTheme).observe(body, { attributeFilter: ['class'] });
editor.addEventListener('elementselect', ({ detail }) => { if (detail?.length) vscode.postMessage({ kind: 'select', start: detail.start, length: detail.length }); });
addEventListener('message', ({ data }) => { if (Object.hasOwn(does, data?.kind)) does[data.kind](data); });
body.append(editor);
vscode.postMessage({ kind: 'ready' });
