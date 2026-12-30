// A stand-in for VS Code: enough of its API to run the packed extension in Node, and its webviews as real pages in Chromium under the policy that
// the extension writes. `openExtension()` unpacks the .vsix of DIAGRAMMA_VSIX, or the newest one in artifacts/vscode.
import { execSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import Module, { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { inflateRawSync } from 'node:zlib';

const root = fileURLToPath(new URL('../../../', import.meta.url));

export function vsixPath() {
    if (process.env.DIAGRAMMA_VSIX) return path.resolve(process.env.DIAGRAMMA_VSIX);
    const folder = path.join(root, 'artifacts/vscode');
    const [newest] = readdirSync(folder).filter(name => name.endsWith('.vsix')).map(name => path.join(folder, name)).sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs);
    if (!newest) throw new Error('Build the extension first: src/Diagramma.VSCode/Build-Vsix.ps1');
    return newest;
}

/** The files of a zip, by name. */
export function unzip(file) {
    const data = readFileSync(file), files = new Map();
    let end = data.length - 22;
    while (data.readUInt32LE(end) !== 0x06054b50) end--;
    for (let at = data.readUInt32LE(end + 16), left = data.readUInt16LE(end + 10); left > 0; left--) {
        const method = data.readUInt16LE(at + 10), packed = data.readUInt32LE(at + 20), start = data.readUInt32LE(at + 42);
        const nameLength = data.readUInt16LE(at + 28), name = data.toString('utf8', at + 46, at + 46 + nameLength);
        const from = start + 30 + data.readUInt16LE(start + 26) + data.readUInt16LE(start + 28), bytes = data.subarray(from, from + packed);
        if (!name.endsWith('/')) files.set(name, method === 8 ? inflateRawSync(bytes) : bytes);
        at += 46 + nameLength + data.readUInt16LE(at + 30) + data.readUInt16LE(at + 32);
    }
    return files;
}

export class Event {
    #listeners = new Set();
    on = listener => { this.#listeners.add(listener); return { dispose: () => this.#listeners.delete(listener) }; };
    fire(value) { for (const listener of [...this.#listeners]) listener(value); }
}

class Uri {
    constructor(scheme, path) { this.scheme = scheme; this.path = path; }
    static file(name) { return new Uri('file', pathToFileURL(name).pathname); }
    static joinPath(uri, ...parts) { return new Uri(uri.scheme, path.posix.join(uri.path, ...parts)); }
    static parse(text) { const { protocol, pathname } = new URL(text); return new Uri(protocol.slice(0, -1), pathname); }
    get fsPath() { return fileURLToPath(this.toString()); }
    with({ path }) { return new Uri(this.scheme, path); }
    toString() { return `${this.scheme}://${this.path}`; }
}
class Position {
    constructor(line, character) { this.line = line; this.character = character; }
    isEqual(other) { return this.line === other.line && this.character === other.character; }
}
class Range {
    constructor(a, b, c, d) { [this.start, this.end] = typeof a === 'number' ? [new Position(a, b), new Position(c, d)] : [a, b]; }
    isEqual(other) { return this.start.isEqual(other.start) && this.end.isEqual(other.end); }
}
class Selection extends Range { get active() { return this.end; } get anchor() { return this.start; } }
class Diagnostic { constructor(range, message, severity) { Object.assign(this, { range, message, severity }); } }
class WorkspaceEdit {
    edits = [];
    replace(uri, range, text) { this.edits.push({ uri, range, text }); }
}

class TextDocument {
    #text; version = 1; isClosed = false; isDirty = false; undone = [];
    constructor(uri, languageId, text) { Object.assign(this, { uri, languageId, eol: text.includes('\r\n') ? 2 : 1 }); this.#text = text; }
    getText(range) { return range ? this.#text.slice(this.offsetAt(range.start), this.offsetAt(range.end)) : this.#text; }
    offsetAt({ line, character }) { return this.#text.split('\n').slice(0, line).reduce((sum, text) => sum + text.length + 1, 0) + character; }
    positionAt(offset) { const before = this.#text.slice(0, offset).split('\n'); return new Position(before.length - 1, before.at(-1).length); }
    async save() { this.saved = this.#text; this.isDirty = false; return true; }
    set(text) { this.undone.push(this.#text); this.#text = text; this.version++; this.isDirty = true; }
}

export async function openExtension({ browser = null, dark = false, extensions = [] } = {}) {
    const folder = mkdtempSync(path.join(process.env.TMPDIR ?? tmpdir(), 'diagramma-vscode-'));
    for (const [name, data] of unzip(vsixPath())) {
        await mkdir(path.dirname(path.join(folder, name)), { recursive: true });
        await writeFile(path.join(folder, name), data);
    }
    const events = Object.fromEntries(['open', 'close', 'change', 'select', 'active', 'tabs', 'settings', 'theme'].map(name => [name, new Event()]));
    const it = {
        folder: path.join(folder, 'extension'), documents: [], problems: new Map(), commands: new Map(), panels: [], errors: [], customEditors: new Map(), lenses: [], hovers: [], actions: [], completions: [], renames: [], settings: {}, clipboard: '', messages: [], picks: [], saveAs: null, written: new Map(),
        events, tokens: [], opened: [], refuseEdits: false, wrong: [],
    };
    const vscode = {
        Uri, Position, Range, Selection, Diagnostic, WorkspaceEdit,
        MarkdownString: class { value = ''; }, Hover: class { constructor(contents, range) { Object.assign(this, { contents, range }); } }, ColorThemeKind: { Light: 1, Dark: 2, HighContrast: 3, HighContrastLight: 4 },
        CodeAction: class { constructor(title, kind) { Object.assign(this, { title, kind }); } }, CodeActionKind: { QuickFix: 'quickfix' },
        CompletionItem: class { constructor(label, kind) { Object.assign(this, { label, kind }); } }, CompletionList: class { constructor(items, isIncomplete) { Object.assign(this, { items, isIncomplete }); } },
        CompletionItemKind: { Class: 6, Keyword: 13, Property: 9, Value: 11, EnumMember: 19, Operator: 23, Variable: 5, Constant: 20 }, CompletionTriggerKind: { Invoke: 0, TriggerCharacter: 1 },
        CodeLens: class { constructor(range, command) { Object.assign(this, { range, command }); } },
        SemanticTokensLegend: class { constructor(types) { this.types = types; } },
        SemanticTokensBuilder: class { found = []; push(...token) { this.found.push(token); } build() { return this.found; } },
        DiagnosticSeverity: { Error: 0, Warning: 1, Information: 2 }, EndOfLine: { LF: 1, CRLF: 2 }, ViewColumn: { Active: -1, Beside: -2, One: 1 }, TextEditorRevealType: { InCenterIfOutsideViewport: 2 },
        QuickPickItemKind: { Separator: -1 }, TabInputCustom: class { constructor(uri, viewType) { Object.assign(this, { uri, viewType }); } },
        extensions: { all: extensions },
        env: { clipboard: { writeText: async text => { it.clipboard = text; } } },
        commands: { registerCommand: (name, does) => { it.commands.set(name, does); return { dispose() { } }; }, executeCommand: async (...args) => { it.opened.push(args); } },
        languages: {
            createDiagnosticCollection: () => ({ set: (uri, list) => it.problems.set(uri.toString(), list), delete: uri => it.problems.delete(uri.toString()), dispose() { } }),
            registerHoverProvider: (_, provider) => { it.hovers.push(provider); return { dispose() { } }; },
            registerCompletionItemProvider: (_, provider, ...triggers) => { it.completions.push({ provider, triggers }); return { dispose() { } }; },
            registerRenameProvider: (_, provider) => { it.renames.push(provider); return { dispose() { } }; },
            registerCodeActionsProvider: (_, provider) => { it.actions.push(provider); return { dispose() { } }; },
            registerCodeLensProvider: (_, provider) => { it.lenses.push(provider); return { dispose() { } }; },
            registerDocumentSemanticTokensProvider: (_, provider, legend) => { it.tokens.push({ provider, legend }); return { dispose() { } }; },
        },
        workspace: {
            get textDocuments() { return it.documents; },
            fs: {
                isWritableFileSystem: scheme => ({ file: true, git: false })[scheme],
                readFile: uri => readFile(uri.fsPath), writeFile: async (uri, data) => { it.written.set(uri.toString(), data); },
            },
            getConfiguration: section => ({ get: (name, usual) => it.settings[`${section}.${name}`] ?? usual }), onDidChangeConfiguration: events.settings.on,
            onDidOpenTextDocument: events.open.on, onDidCloseTextDocument: events.close.on, onDidChangeTextDocument: events.change.on,
            async openTextDocument(what) {
                if (what instanceof Uri) return it.documents.find(document => document.uri.toString() === what.toString());
                return it.open('Untitled-1', what.content, { language: what.language, scheme: 'untitled' });
            },
            async applyEdit({ edits: [{ uri, range, text }] }) {
                if (it.refuseEdits) return false;
                const document = it.documents.find(d => d.uri.toString() === uri.toString());
                it.lastEdit = { range, text };
                const old = document.getText();
                it.write(document, old.slice(0, document.offsetAt(range.start)) + text + old.slice(document.offsetAt(range.end)));
                return true;
            },
        },
        window: {
            activeTextEditor: undefined, visibleTextEditors: [], tabGroups: { activeTabGroup: { activeTab: undefined } },
            activeColorTheme: { kind: dark ? 2 : 1 }, onDidChangeActiveColorTheme: events.theme.on,
            onDidChangeTextEditorSelection: events.select.on, onDidChangeActiveTextEditor: events.active.on,
            createWebviewPanel: (viewType, title) => it.panel(viewType, title),
            registerCustomEditorProvider: (viewType, provider) => { it.customEditors.set(viewType, provider); return { dispose() { } }; },
            async showErrorMessage(message) { it.errors.push(message); }, async showInformationMessage(message) { it.messages.push(message); }, setStatusBarMessage(message) { it.messages.push(message); },
            async showSaveDialog(options) { it.lastSave = options; return it.saveAs; },
            async showQuickPick(items, options) { it.lastPick = { items: await items, options }; const wanted = it.picks.shift(); return it.lastPick.items.find(item => item.label === wanted); },
            async showTextDocument(document) { return it.show(document); },
        },
    };
    Object.assign(it, {
        vscode, memory: {},
        open(name, text, { language = name.endsWith('.md') ? 'markdown' : /\.(mmd|mermaid)$/.test(name) ? 'mermaid' : 'plaintext', scheme = 'file' } = {}) {
            const document = new TextDocument(new Uri(scheme, `/work/${name}`), language, text);
            it.documents.push(document);
            events.open.fire(document);
            return document;
        },
        /** The document in a text editor that has the focus. */
        show(document, line = 0, character = 0) {
            let editor = vscode.window.visibleTextEditors.find(e => e.document === document);
            if (!editor) {
                let selection = new Selection(line, character, line, character);
                editor = { document, revealed: null, revealRange(range) { this.revealed = range; }, get selection() { return selection; }, set selection(value) { selection = value; events.select.fire({ textEditor: editor }); } };
                vscode.window.visibleTextEditors.push(editor);
            }
            vscode.window.activeTextEditor = editor;
            events.active.fire(editor);
            return editor;
        },
        write(document, text) { document.set(text); events.change.fire({ document, contentChanges: [{}] }); },
        run: (name, ...args) => it.commands.get(`diagramma.${name}`)(...args),
        panel(viewType, title) {
            const received = new Event(), closed = new Event(), panel = {
                viewType, title, sent: [], page: null, revealed: 0,
                webview: {
                    cspSource: 'https://*.webview.test', options: {}, html: '', onDidReceiveMessage: received.on,
                    asWebviewUri: uri => new Uri('https', `files.webview.test${uri.path.slice(Uri.file(it.folder).path.length)}`),
                    async postMessage(message) { panel.sent.push(message); await panel.page?.evaluate(data => { window.postMessage(data, '*'); }, message).catch(() => { }); return true; },
                },
                onDidDispose: closed.on, reveal() { panel.revealed++; }, dispose() { closed.fire(); }, receive: message => received.fire(message),
                /** Opens the page as VS Code does: another origin for the files, and the colours as variables and a class. */
                async draw() {
                    const context = await browser.newContext({ viewport: { width: 1100, height: 760 } }), page = await context.newPage();
                    page.setDefaultTimeout(15_000);
                    page.on('console', message => { if (['error', 'warning'].includes(message.type())) it.wrong.push(message.text()); });
                    page.on('pageerror', error => it.wrong.push(error.message));
                    await page.exposeFunction('toExtension', message => received.fire(message.data ? { ...message, data: typeof message.data === 'string' ? message.data : Uint8Array.from(message.data) } : message));
                    await page.addInitScript(isDark => {
                        window.acquireVsCodeApi = () => ({ getState: () => window.kept, setState: state => { window.kept = state; }, postMessage: message => { window.toExtension(message.data instanceof Uint8Array ? { ...message, data: [...message.data] } : message); } });
                        new MutationObserver((_, observer) => { if (document.body) { observer.disconnect(); document.body.classList.add(isDark ? 'vscode-dark' : 'vscode-light'); } }).observe(document, { childList: true, subtree: true });
                    }, dark);
                    await page.route('**/*', async route => {
                        const url = new URL(route.request().url());
                        if (url.origin === 'https://panel.webview.test') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: panel.webview.html });
                        if (url.origin !== 'https://files.webview.test' || !url.pathname.startsWith('/media/')) { it.wrong.push(`Request to ${url}`); return route.abort(); }
                        const types = { '.mjs': 'text/javascript', '.css': 'text/css', '.json': 'application/json' };
                        const body = await readFile(path.join(it.folder, url.pathname)).catch(() => null);
                        return route.fulfill(body ? { body, contentType: types[path.extname(url.pathname)] ?? 'application/octet-stream', headers: { 'access-control-allow-origin': '*' } } : { status: 404 });
                    });
                    panel.page = page;
                    panel.sent.length = 0;
                    await page.goto('https://panel.webview.test/');
                    await page.waitForFunction(() => document.querySelector('diagramma-editor'));
                    return page;
                },
            };
            it.panels.push(panel);
            return panel;
        },
        /** Another setting, as `diagramma.markdown.enabled`. */
        set(name, value) { it.settings[name] = value; events.settings.fire({ affectsConfiguration: section => name.startsWith(section) }); },
        async close() {
            for (const { dispose } of context.subscriptions.map(s => ({ dispose: () => s.dispose() }))) dispose();
            for (const { page } of it.panels) await page?.context().close();
            rmSync(folder, { recursive: true, force: true });
            if (it.wrong.length) throw new Error(it.wrong.join('\n'));
        },
    });
    const context = { extensionUri: Uri.file(it.folder), subscriptions: [], globalState: { get: (key, usual) => it.memory[key] ?? usual, async update(key, value) { it.memory[key] = value; } } };
    const load = Module._load;
    Module._load = function (name, ...rest) { return name === 'vscode' ? vscode : load.call(this, name, ...rest); };
    it.require = name => createRequire(import.meta.url)(path.join(it.folder, name));
    try { it.exports = await createRequire(import.meta.url)(path.join(it.folder, 'extension.cjs')).activate(context); } finally { Module._load = load; }
    return it;
}

/** Waits for what `test` gives, with a deadline. */
export async function until(test, what = 'It', time = 10_000) {
    const end = Date.now() + time;
    for (; ;) {
        const value = await test();
        if (value) return value;
        if (Date.now() > end) throw new Error(`${what} did not happen in time.`);
        await new Promise(resolve => setTimeout(resolve, 20));
    }
}

/** Playwright, from a node_modules above or installed with `npm install -g playwright`. */
export function playwright() {
    for (const place of [() => import.meta.url, () => path.join(execSync('npm root -g').toString().trim(), '/')]) {
        try { return createRequire(place())('playwright'); } catch (error) { if (error.code !== 'MODULE_NOT_FOUND') throw error; }
    }
    throw new Error('Playwright is not installed: npm install -g playwright');
}

/** Playwright's own browser, or the one of CHROME_PATH. */
export const startBrowser = () => playwright().chromium.launch({ executablePath: process.env.CHROME_PATH });
