const vscode = require('vscode');
const { randomBytes } = require('node:crypto');
const { posix } = require('node:path');
const { pathToFileURL } = require('node:url');
const { fileDiagram, markdownDiagrams, matchDiagrams } = require('./diagrams.cjs');
const { Engine } = require('./engine.cjs');
const { MarkdownDrawings } = require('./markdown.cjs');

// After a change of a document, until its mistakes are looked for and its preview is drawn.
const checkDelay = 250;
const drawDelay = 120;

const isMermaid = document => document.languageId === 'mermaid' || /\.(?:mmd|mermaid)$/i.test(document.uri.path);
const isMarkdown = document => document.languageId === 'markdown';
const diagramsOf = document => isMermaid(document) ? [fileDiagram(document.getText())] : isMarkdown(document) ? markdownDiagrams(document.getText()) : [];
const same = (one, other) => one?.toString() === other?.toString();

/** The number of the diagram that holds the line, or -1. */
const indexAt = (diagrams, line) => diagrams.findIndex(diagram => diagram.holds(line));

function rangeOf(diagram, start, length) {
    const from = diagram.placeOf(start), to = diagram.placeOf(start + length);
    return new vscode.Range(from.line, from.character, to.line, to.character);
}

/** Runs what an event or a command asks for, and tells what went wrong. */
const told = does => async (...args) => {
    try {
        return await does(...args);
    } catch (error) {
        void vscode.window.showErrorMessage(`Diagramma: ${error.message}`);
    }
};

// ---- Mistakes and warnings ----

class Problems {
    #engine; #list = vscode.languages.createDiagnosticCollection('diagramma'); #timers = new Map();

    constructor(engine) { this.#engine = engine; }

    /** Not for the old side of a comparison or another text that nobody can change. */
    #concerns(document) {
        return (isMermaid(document) || isMarkdown(document)) && (document.uri.scheme === 'untitled' || vscode.workspace.fs.isWritableFileSystem(document.uri.scheme) === true);
    }

    check(document, delay = 0) {
        if (!this.#concerns(document)) return;
        const key = document.uri.toString();
        clearTimeout(this.#timers.get(key));
        this.#timers.set(key, setTimeout(() => {
            this.#timers.delete(key);
            this.#checkNow(document).catch(error => console.error('Diagramma:', error));
        }, delay));
    }

    async #checkNow(document) {
        const { version } = document, found = [];
        for (const diagram of diagramsOf(document)) {
            if (!diagram.source.trim()) continue;
            const { diagnostics } = await this.#engine.render(diagram.source);
            if (document.isClosed || document.version !== version) return;
            for (const { severity, code, id, message, start, length } of diagnostics) {
                const problem = new vscode.Diagnostic(rangeOf(diagram, start, length), message,
                    { error: vscode.DiagnosticSeverity.Error, warning: vscode.DiagnosticSeverity.Warning }[severity] ?? vscode.DiagnosticSeverity.Information);
                problem.source = 'Diagramma';
                problem.code = id ? `${id} ${code}` : code;
                found.push(problem);
            }
        }
        this.#list.set(document.uri, found);
    }

    forget(document) {
        clearTimeout(this.#timers.get(document.uri.toString()));
        this.#timers.delete(document.uri.toString());
        this.#list.delete(document.uri);
    }

    dispose() {
        for (const timer of this.#timers.values()) clearTimeout(timer);
        this.#list.dispose();
    }
}

/** The corrections in VS Code's own menu for a mistake (Ctrl+.), for a Mermaid file and for the blocks of a Markdown file. */
const corrections = engine => ({
    async provideCodeActions(document, range, { diagnostics }, cancel) {
        const ours = diagnostics.filter(problem => problem.source === 'Diagramma'), actions = [];
        if (!ours.length) return actions;
        const { version } = document;
        for (const diagram of diagramsOf(document)) {
            const mistakes = ours.filter(problem => diagram.holds(problem.range.start.line));
            if (!mistakes.length) continue;
            const fixes = await engine.fixes(diagram.source);
            if (cancel.isCancellationRequested || document.version !== version) return [];
            for (const problem of mistakes) {
                const own = fixes.filter(fix => String(problem.code).endsWith(` ${fix.code}`) && rangeOf(diagram, fix.start, fix.length).isEqual(problem.range));
                for (const { title, changes } of own) {
                    const action = new vscode.CodeAction(title, vscode.CodeActionKind.QuickFix);
                    action.diagnostics = [problem];
                    // A choice is for the person to make.
                    action.isPreferred = own.length === 1;
                    action.edit = new vscode.WorkspaceEdit();
                    for (const { start, length, text } of changes) action.edit.replace(document.uri, rangeOf(diagram, start, length), diagram.write(text));
                    actions.push(action);
                }
            }
        }
        return actions;
    },
});

// ---- Suggestions and names ----

/** The diagram around a place of a document, and the place in its source; nothing on a fence or outside. */
function diagramAt(document, position) {
    const diagram = diagramsOf(document).find(diagram => diagram.holds(position.line));
    if (!diagram) return null;
    const at = diagram.offsetOf(position), place = diagram.placeOf(at);
    return place.line === position.line && place.character === position.character ? { diagram, at } : null;
}

// After these VS Code asks without a letter. Not after a blank or a brace: Enter behind one means a new line, and in VS Code it would take the first suggestion.
const askAfter = [':', '-', '.', '>', '"'];

const suggestions = engine => ({
    async provideCompletionItems(document, position, cancel, { triggerKind } = {}) {
        const here = diagramAt(document, position), { version } = document;
        if (!here) return null;
        const { start, length, choice, items } = await engine.complete(here.diagram.source, here.at);
        if (cancel.isCancellationRequested || document.version !== version) return null;
        if (!items.length || triggerKind === vscode.CompletionTriggerKind.TriggerCharacter && !length && !choice) return null;
        const kinds = vscode.CompletionItemKind, range = rangeOf(here.diagram, start, here.at - start);
        const kindOf = { type: kinds.Class, keyword: kinds.Keyword, setting: kinds.Property, value: kinds.Value, shape: kinds.EnumMember, link: kinds.Operator, element: kinds.Variable, icon: kinds.Constant };
        return new vscode.CompletionList(items.map(({ kind, text, name, insert = text }, i) => {
            const item = new vscode.CompletionItem(name ? { label: text, description: name } : text, kindOf[kind]);
            item.insertText = insert;
            item.range = range;
            // The order is ours, and a shape is also found by what people call it.
            item.sortText = String(i).padStart(3, '0');
            item.filterText = name ? `${text} ${name}` : text;
            // After the name of a setting comes its value.
            if (kind === 'setting') item.command = { command: 'editor.action.triggerSuggest', title: 'Suggest a value' };
            return item;
        }), true);
    },
});

const renaming = engine => ({
    async prepareRename(document, position) {
        const here = diagramAt(document, position), found = here && await engine.findId(here.diagram.source, here.at);
        if (!found?.id) throw new Error('There is no id of a diagram here.');
        return { range: rangeOf(here.diagram, found.start, found.length), placeholder: found.id };
    },
    async provideRenameEdits(document, position, name, cancel) {
        const here = diagramAt(document, position), { version } = document, id = name.trim();
        if (!here) return null;
        const { diagram, at } = here, found = await engine.findId(diagram.source, at);
        if (!found.id || found.id === id) return null;
        // The engine refuses a name that would make another diagram of it, and says why.
        const { error } = JSON.parse(await engine.call('edit', [diagram.source, JSON.stringify({ op: 'renameId', index: at, id })]));
        if (error) throw new Error(error);
        if (cancel.isCancellationRequested || document.version !== version) return null;
        const edit = new vscode.WorkspaceEdit();
        for (const { start, length } of found.uses) edit.replace(document.uri, rangeOf(diagram, start, length), id);
        return edit;
    },
});

// ---- The page in a panel ----

/** Puts the editor's page in a webview and answers its calls to C#; what else it says goes to `heard`. */
function openPage(webview, assets, engine, view, heard) {
    webview.options = { enableScripts: true, localResourceRoots: [assets] };
    const messages = webview.onDidReceiveMessage(told(async message => {
        if (message.kind !== 'call') return heard(message);
        let answer;
        try { answer = { value: await engine.call(message.name, message.args) }; } catch (error) { answer = { error: error.message }; }
        await webview.postMessage({ kind: 'answer', id: message.id, ...answer });
    }));
    const uri = name => webview.asWebviewUri(vscode.Uri.joinPath(assets, name)).toString();
    const source = webview.cspSource, nonce = randomBytes(16).toString('base64');
    // The nonce is for the first script; what it imports comes from the extension's own folder.
    webview.html = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'nonce-${nonce}' ${source}; style-src ${source}; connect-src ${source}; img-src blob:; base-uri 'none'; form-action 'none'">
<title>Diagramma</title>
<link rel="stylesheet" href="${uri('webview.css')}">
</head>
<body data-view="${view}">
<script type="module" nonce="${nonce}" src="${uri('webview.mjs')}"></script>
</body>
</html>`;
    return messages;
}

/** One panel, which shows the diagram that the cursor is in, as the Markdown preview does. */
class Preview {
    #assets; #engine; #panel = null; #document = null; #index = 0; #shown = null; #timer = 0; #revealed = null;

    constructor(assets, engine) { this.#assets = assets; this.#engine = engine; }

    /** The document and the number of the diagram that it shows; null and 0 without a panel. */
    get document() { return this.#document; }
    get index() { return this.#index; }

    show(document, index) {
        this.#document = document;
        this.#index = index;
        if (this.#panel) {
            this.#panel.reveal(undefined, true);
            this.#send();
            return;
        }
        const panel = this.#panel = vscode.window.createWebviewPanel('diagramma.preview', 'Diagram', { viewColumn: vscode.ViewColumn.Beside, preserveFocus: true }, { retainContextWhenHidden: true });
        panel.iconPath = vscode.Uri.joinPath(this.#assets, 'icon.png');
        const messages = openPage(panel.webview, this.#assets, this.#engine, 'preview', message => {
            if (message.kind === 'ready') this.#send();
            else if (message.kind === 'select') return this.#reveal(message);
        });
        panel.onDidDispose(() => {
            clearTimeout(this.#timer);
            messages.dispose();
            this.#panel = this.#document = this.#shown = null;
        });
    }

    changed(document) {
        if (!this.#panel || document !== this.#document) return;
        clearTimeout(this.#timer);
        this.#timer = setTimeout(() => this.#send(true), drawDelay);
    }

    /** The cursor moved, or another editor has the focus. */
    follow(editor) {
        if (!this.#panel || !editor) return;
        const { document, selection } = editor, diagrams = diagramsOf(document), index = indexAt(diagrams, selection.active.line);
        if (index < 0) return;
        if (document !== this.#document || index !== this.#index) {
            this.#document = document;
            this.#index = index;
            this.#send();
        } else if (this.#shown?.version === document.version && !(this.#revealed && selection.isEqual(this.#revealed))) {
            this.#revealed = null;
            void this.#panel.webview.postMessage({ kind: 'position', position: this.#shown.diagram.offsetOf(selection.active) });
        }
    }

    #send(isChanged = false) {
        clearTimeout(this.#timer);
        const document = this.#document, diagrams = diagramsOf(document);
        const cursor = vscode.window.visibleTextEditors.find(editor => editor.document === document)?.selection.active;
        const at = cursor ? indexAt(diagrams, cursor.line) : -1;
        // A block that was written above this one moves the numbers: the cursor tells which one is meant.
        if (isChanged && at >= 0) this.#index = at;
        this.#index = Math.max(0, Math.min(this.#index, diagrams.length - 1));
        const diagram = diagrams[this.#index] ?? fileDiagram(''), name = posix.basename(document.uri.path);
        this.#shown = { diagram, version: document.version };
        this.#panel.title = diagrams.length > 1 ? `Diagram ${this.#index + 1} in ${name}` : `Diagram ${name}`;
        void this.#panel.webview.postMessage({ kind: 'document', text: diagram.source, key: `${this.#index} ${document.uri}`, position: at === this.#index ? diagram.offsetOf(cursor) : undefined });
    }

    /** Selects in the text what was clicked in the drawing. */
    async #reveal({ start, length }) {
        const document = this.#document;
        if (this.#shown?.version !== document.version) return;
        const range = rangeOf(this.#shown.diagram, start, length);
        const editor = vscode.window.visibleTextEditors.find(editor => editor.document === document)
            ?? await vscode.window.showTextDocument(document, { viewColumn: vscode.ViewColumn.One, preserveFocus: true });
        editor.selection = this.#revealed = new vscode.Selection(range.start, range.end);
        editor.revealRange(range, vscode.TextEditorRevealType.InCenterIfOutsideViewport);
    }

    dispose() { this.#panel?.dispose(); }
}

/** Asks where a picture or a text made from the document goes, and writes it; `data` is a string or bytes. True when it was written. */
async function saveFile(document, name, data) {
    const folder = document.uri.scheme === 'untitled' ? vscode.workspace.workspaceFolders?.[0]?.uri : vscode.Uri.joinPath(document.uri, '..');
    const file = posix.basename(name), ending = posix.extname(file).slice(1);
    const target = await vscode.window.showSaveDialog({ defaultUri: folder && vscode.Uri.joinPath(folder, file), filters: { [ending.toUpperCase()]: [ending] } });
    if (!target) return false;
    await vscode.workspace.fs.writeFile(target, typeof data === 'string' ? Buffer.from(data, 'utf8') : data);
    return true;
}

// ---- The designer ----

/** The diagram of a document that a designer has open: it stays the same one when the text around it changes. */
class Place {
    #document; #sources; #opened = 0;
    /** `changed` runs when another diagram of the document is wanted. */
    changed = () => { };

    constructor(document, line) {
        this.#document = document;
        this.show(line);
    }

    show(line) {
        const diagrams = diagramsOf(this.#document);
        this.#sources = diagrams.map(({ source }) => source);
        this.index = Math.max(0, indexAt(diagrams, line));
        this.#opened++;
        this.changed();
    }

    /** `{diagram, key, name}`; `diagram` is undefined while the text has it no more. */
    now() {
        const { path } = this.#document.uri, name = posix.parse(path).name, diagrams = diagramsOf(this.#document), sources = diagrams.map(({ source }) => source);
        const index = matchDiagrams(this.#sources, sources).indexOf(this.index);
        if (index >= 0) [this.index, this.#sources] = [index, sources];
        return { diagram: diagrams[index], key: `${this.#opened} ${this.#document.uri}`, name: diagrams.length > 1 ? `${name}-${this.index + 1}` : name };
    }

    /** The document's text after a change of the diagram, or null when the diagram would then end somewhere else, as by a fence in it. */
    after(text, source) { return diagramsOf({ languageId: this.#document.languageId, uri: this.#document.uri, getText: () => text })[this.index]?.source === source ? text : null; }
}

/** The program that builds a diagram, as a new C# file beside the drawing. */
async function openCSharp(content) {
    const document = await vscode.workspace.openTextDocument({ language: 'csharp', content });
    await vscode.window.showTextDocument(document, { viewColumn: vscode.ViewColumn.Beside, preview: false });
}

/** The whole editor for a .mmd file or for one block of Markdown. The document is VS Code's: undo, saving and what is not saved yet are as in the text editor. */
class Designer {
    #assets; #engine; #memory; #lines = new Map(); #places = new Map();

    /** `memory` keeps how the person has arranged the designer, for every file. */
    constructor(assets, engine, memory) { this.#assets = assets; this.#engine = engine; this.#memory = memory; }

    /** Opens the designer, for a Markdown document with the diagram at the line. */
    async open(document, line) {
        const key = document.uri.toString();
        this.#lines.set(key, line);
        this.#places.get(key)?.show(line);
        try { await vscode.commands.executeCommand('vscode.openWith', document.uri, isMarkdown(document) ? 'diagramma.blockDesigner' : 'diagramma.designer'); } finally { this.#lines.delete(key); }
    }

    /** The number of the diagram that is open in the document's designer. */
    indexOf(document) { return this.#places.get(document.uri.toString())?.index ?? 0; }

    resolveCustomTextEditor(document, panel) {
        const { webview } = panel, documentKey = document.uri.toString(), place = new Place(document, this.#lines.get(documentKey) ?? 0);
        this.#places.set(documentKey, place);
        let timer = 0, expected = null;
        const send = (kind = 'document', reason = undefined) => {
            clearTimeout(timer);
            const { diagram, key, name } = place.now();
            return webview.postMessage({
                kind, reason, text: diagram?.source ?? '', version: document.version, key, name,
                readOnly: !diagram || vscode.workspace.fs.isWritableFileSystem(document.uri.scheme) === false,
            });
        };
        place.changed = send;

        // One small change of the text, made only in the very text that the page had.
        const edit = async ({ version, from, to, text }) => {
            const { diagram } = place.now();
            if (version !== document.version || expected !== null || !diagram) return send('rejected', 'The file changed elsewhere at the same moment. Here is the new text; make your last change again.');
            const start = diagram.offsetAt(from), end = diagram.offsetAt(to), range = rangeOf(diagram, start, end - start), old = document.getText();
            const eol = document.eol === vscode.EndOfLine.CRLF ? '\r\n' : '\n', written = diagram.write(text).replace(/\n/g, eol);
            const wanted = place.after(old.slice(0, document.offsetAt(range.start)) + written + old.slice(document.offsetAt(range.end)), diagram.source.slice(0, start) + text + diagram.source.slice(end));
            if (wanted === null) return send('rejected', 'With this text the mermaid block would end too early, or not at all.');
            const change = new vscode.WorkspaceEdit();
            change.replace(document.uri, range, written);
            expected = wanted;
            let done = false;
            try { done = await vscode.workspace.applyEdit(change) && document.getText() === expected; } catch { /* It is told below. */ } finally { expected = null; }
            if (!done) return send('rejected', 'VS Code could not change the file.');
            place.now();
            return webview.postMessage({ kind: 'accepted', version: document.version });
        };

        const sendSettings = () => webview.postMessage({ kind: 'settings', includeSource: includesSource(), arrangement: this.#memory.get('arrangement', '') });
        const settings = vscode.workspace.onDidChangeConfiguration(event => { if (event.affectsConfiguration('diagramma.export')) void sendSettings(); });
        const messages = openPage(webview, this.#assets, this.#engine, 'designer', message => {
            if (message.kind === 'ready') { void sendSettings(); return send(); }
            if (message.kind === 'edit') return edit(message);
            if (message.kind === 'saveDocument') return document.save();
            if (message.kind === 'undo' || message.kind === 'redo') return vscode.commands.executeCommand(message.kind);
            if (message.kind === 'arrange') return this.#memory.update('arrangement', message.arrangement);
            if (message.kind === 'openCSharp') return openCSharp(message.text);
            if (message.kind === 'save') return saveFile(document, message.name, message.data);
        });
        const changes = vscode.workspace.onDidChangeTextDocument(event => {
            if (event.document !== document || !event.contentChanges.length || document.getText() === expected) return;
            // Which diagram it is, is seen from each change by itself.
            place.now();
            clearTimeout(timer);
            timer = setTimeout(() => { void send(); }, drawDelay);
        });
        panel.onDidDispose(() => {
            clearTimeout(timer);
            if (this.#places.get(documentKey) === place) this.#places.delete(documentKey);
            messages.dispose();
            settings.dispose();
            changes.dispose();
        });
    }
}

// ---- In the text ----

const previewLenses = {
    provideCodeLenses: document => markdownDiagrams(document.getText()).map(({ line }) =>
        new vscode.CodeLens(new vscode.Range(line, 0, line, 0), { title: '$(open-preview) Preview diagram', command: 'diagramma.preview', arguments: [document.uri, line] })),
};

// VS Code cuts a hover off at 100,000 characters.
const longestHover = 90_000, hoverWidth = 480, hoverHeight = 320;

/** The drawing over a mermaid block, small, with the ways to a larger one. */
const drawingHover = engine => ({
    async provideHover(document, { line }, token) {
        const settings = markdownSettings();
        if (!settings.hover) return null;
        const diagram = markdownDiagrams(document.getText()).find(diagram => diagram.holds(line));
        if (!diagram?.source.trim()) return null;
        const { svg, width, height } = await engine.render(diagram.source, { theme: settings.theme });
        // What is wrong stands in the hover of the mistake itself.
        if (!svg || token.isCancellationRequested) return null;
        const scale = Math.min(1, hoverWidth / width, hoverHeight / height), data = Buffer.from(svg).toString('base64');
        const args = encodeURIComponent(JSON.stringify([document.uri.toString(), diagram.line])), content = new vscode.MarkdownString();
        content.isTrusted = { enabledCommands: ['diagramma.preview', 'diagramma.openDesigner'] };
        content.value = `${data.length > longestHover ? 'This diagram is too large to show here.' : `![Diagram](data:image/svg+xml;base64,${data}|width=${Math.round(width * scale)},height=${Math.round(height * scale)})`}\n\n`
            + `[Preview](command:diagramma.preview?${args}) · [Designer](command:diagramma.openDesigner?${args})`;
        return new vscode.Hover(content, new vscode.Range(diagram.line, 0, diagram.end, Number.MAX_SAFE_INTEGER));
    },
});

/** The editor's own colours for a .mmd file, when no other extension has a grammar for the language. */
async function addColours(context, assets) {
    if (vscode.extensions.all.some(({ packageJSON }) => packageJSON.contributes?.grammars?.some(({ language }) => language === 'mermaid'))) return;
    const { nextState, tokens } = await import(pathToFileURL(vscode.Uri.joinPath(assets, 'element/highlight.mjs').fsPath).href);
    // The editor's kinds and the names that VS Code's themes know; words that are the reader's own have no colour.
    const names = { comment: 'comment', string: 'string', label: 'string', color: 'number', number: 'number', link: 'operator', word: 'keyword' }, legend = new vscode.SemanticTokensLegend([...new Set(Object.values(names))]);
    context.subscriptions.push(vscode.languages.registerDocumentSemanticTokensProvider({ language: 'mermaid' }, {
        provideDocumentSemanticTokens(document) {
            const builder = new vscode.SemanticTokensBuilder(legend);
            let state = 'top';
            fileDiagram(document.getText()).source.split('\n').forEach((text, line) => {
                for (const [start, end, kind] of tokens(text, state))
                    if (names[kind]) builder.push(new vscode.Range(line, start, line, end), names[kind]);
                state = nextState(state, text);
            });
            return builder.build();
        },
    }, legend));
}

// ---- Commands ----

/** What a command was given: a file from a menu, a file and a line from a link, or a drawing in the Markdown preview. */
function targetOf(what, line) {
    if (what instanceof vscode.Uri) return { uri: what, line: typeof line === 'number' ? line : undefined };
    if (typeof what === 'string') return { uri: vscode.Uri.parse(what), line };
    return what?.diagrammaUri ? { uri: vscode.Uri.parse(what.diagrammaUri), line: what.diagrammaLine } : {};
}

/** The diagram a command is for: at `line` of the document `uri`; or else where the cursor is, in a designer, or in the preview, as one of them is in front. */
async function findDiagram(preview, designer, { uri, line } = {}) {
    const editor = vscode.window.activeTextEditor, tab = vscode.window.tabGroups.activeTabGroup.activeTab?.input;
    const isDesigner = !uri && tab instanceof vscode.TabInputCustom && ['diagramma.designer', 'diagramma.blockDesigner'].includes(tab.viewType);
    if (isDesigner) ({ uri } = tab);
    const document = uri ? await vscode.workspace.openTextDocument(uri) : editor?.document ?? preview.document;
    if (!document) throw new Error('Open a .mmd file or a Markdown file with a mermaid block first.');
    const diagrams = diagramsOf(document);
    let index = isDesigner ? designer.indexOf(document) : !uri && !editor ? preview.index : -1;
    if (index < 0) index = indexAt(diagrams, line ?? (document === editor?.document ? editor.selection.active.line : -1));
    if (index < 0 && diagrams.length === 1) index = 0;
    if (!diagrams[index]) throw new Error(diagrams.length ? 'Put the cursor in one of the mermaid blocks.' : 'There is no Mermaid diagram in this file.');
    const name = posix.parse(document.uri.path).name;
    return { document, index, line: diagrams[index].line, source: diagrams[index].source, name: diagrams.length > 1 ? `${name}-${index + 1}` : name };
}

const said = message => { vscode.window.setStatusBarMessage(`Diagramma: ${message}`, 4000); };

/** The commands that make something of a diagram: `{command: does}`, each given what findDiagram found. */
/** Whether exported pictures hold their Mermaid text. */
const includesSource = () => vscode.workspace.getConfiguration('diagramma.export').get('includeSource', true);

const exportsOf = (engine, assets) => {
    /** The drawing, or what is wrong. */
    const draw = async source => {
        const { svg, diagnostics } = await engine.render(source, { includeSource: includesSource() });
        const mistake = diagnostics.find(({ severity }) => severity === 'error');
        if (!svg) throw new Error(mistake ? `Line ${mistake.line} of the diagram has a mistake: ${mistake.message}` : 'There is nothing to draw.');
        return svg;
    };
    const save = async (document, name, data) => { if (await saveFile(document, name, data)) said(`${posix.extname(name).slice(1).toUpperCase()} saved`); };
    // The C#, and what the builders have no call for.
    const csharp = async (source, take, done) => {
        await draw(source);
        const { code, notes } = JSON.parse(await engine.call('csharp', [source]));
        await take(code);
        said(done);
        if (notes.length) void vscode.window.showInformationMessage(`Diagramma: ${done}. ${notes.join(' ')}`);
    };
    return {
        async exportSvg({ document, source, name }) { await save(document, `${name}.svg`, await draw(source)); },
        async exportPng({ document, source, name }) {
            await draw(source);
            const picked = await vscode.window.showQuickPick([1, 2, 3, 4].map(scale => ({ label: `${scale}x`, description: { 1: 'the size on the screen', 2: 'for sharp screens and documents', 4: 'for print' }[scale], scale })),
                { title: 'Export as PNG', placeHolder: 'How large?' });
            if (!picked) return;
            const png = await engine.call('png', [source, picked.scale, 'theme', includesSource()]);
            if (!png.length) throw new Error('The picture would be too large. Pick a smaller scale.');
            await save(document, `${name}.png`, png);
        },
        async copyLink({ source }) {
            const { publishedLink } = await import(pathToFileURL(vscode.Uri.joinPath(assets, 'element/live.mjs').fsPath).href);
            await vscode.env.clipboard.writeText(await publishedLink(source));
            said('Link copied. It includes the full diagram and comments.');
        },
        async copySvg({ source }) {
            await vscode.env.clipboard.writeText(await draw(source));
            said('SVG copied');
        },
        async copyText({ source }) {
            await draw(source);
            await vscode.env.clipboard.writeText(await engine.call('text', [source, 100, false]));
            said('terminal text copied');
        },
        copyCSharp: ({ source }) => csharp(source, code => vscode.env.clipboard.writeText(code), 'C# copied'),
        openCSharp: ({ source }) => csharp(source, openCSharp, 'C# opened'),
    };
};

/** A new text from one of the editor's templates, not saved yet, with its preview. */
async function newDiagram(assets, preview) {
    const read = async name => Buffer.from(await vscode.workspace.fs.readFile(vscode.Uri.joinPath(assets, 'element/templates', name))).toString('utf8');
    const { types, templates } = JSON.parse(await read('index.json'));
    const items = types.flatMap(({ id, name }) => [
        { label: name, kind: vscode.QuickPickItemKind.Separator },
        ...templates.filter(({ type }) => type === id).map(({ title, description, file }) => ({ label: title, description: name, detail: description, file })),
    ]);
    const picked = await vscode.window.showQuickPick(items, { title: 'New Diagram', placeHolder: 'Pick a template, or type to search by name or type', matchOnDescription: true, matchOnDetail: true });
    if (!picked) return;
    const document = await vscode.workspace.openTextDocument({ language: 'mermaid', content: await read(picked.file) });
    await vscode.window.showTextDocument(document);
    preview.show(document, 0);
}

// ---- VS Code's own Markdown preview ----

function markdownSettings() {
    const settings = vscode.workspace.getConfiguration('diagramma.markdown'), theme = settings.get('theme', 'auto'), { Dark, HighContrast } = vscode.ColorThemeKind;
    const isDark = theme === 'auto' ? [Dark, HighContrast].includes(vscode.window.activeColorTheme.kind) : theme === 'dark';
    return { enabled: settings.get('enabled', true), hover: settings.get('hover', true), theme: isDark ? 'mermaid13-dark' : 'mermaid13', size: settings.get('defaultSize', 'fit'), click: settings.get('clickToOpen', true) };
}

/** What VS Code's Markdown preview asks of an extension that changes it: `{extendMarkdownIt}`, when the first drawing can be made at once. */
async function markdownPlugin(context, engine) {
    let settings = markdownSettings();
    const refresh = () => vscode.commands.executeCommand('markdown.preview.refresh').then(undefined, () => { /* VS Code's Markdown extension is off. */ });
    const changed = () => { settings = markdownSettings(); void refresh(); };
    context.subscriptions.push(
        vscode.workspace.onDidChangeConfiguration(event => { if (event.affectsConfiguration('diagramma.markdown')) changed(); }),
        vscode.window.onDidChangeActiveColorTheme(changed)
    );
    const drawings = new MarkdownDrawings(engine, () => settings, refresh);
    // The preview waits for this: its first page then has its drawings. Without an engine it says so in their place.
    if (settings.enabled) await engine.render('').catch(error => console.error('Diagramma:', error));
    return { extendMarkdownIt: markdown => drawings.extend(markdown) };
}

function activate(context) {
    const assets = vscode.Uri.joinPath(context.extensionUri, 'media');
    const engine = new Engine(vscode.Uri.joinPath(assets, 'engine-worker.mjs').fsPath);
    const problems = new Problems(engine), preview = new Preview(assets, engine), designer = new Designer(assets, engine, context.globalState);
    const find = (...args) => findDiagram(preview, designer, targetOf(...args));
    const command = (name, does) => vscode.commands.registerCommand(`diagramma.${name}`, told(does));
    context.subscriptions.push(
        problems, preview, engine,
        vscode.workspace.onDidOpenTextDocument(document => problems.check(document)),
        vscode.workspace.onDidCloseTextDocument(document => problems.forget(document)),
        vscode.workspace.onDidChangeTextDocument(({ document, contentChanges }) => {
            if (!contentChanges.length) return;
            problems.check(document, checkDelay);
            preview.changed(document);
        }),
        vscode.window.onDidChangeTextEditorSelection(({ textEditor }) => preview.follow(textEditor)),
        vscode.window.onDidChangeActiveTextEditor(editor => preview.follow(editor)),
        command('preview', async (...args) => {
            const { document, index } = await find(...args);
            preview.show(document, index);
        }),
        vscode.languages.registerCodeActionsProvider([{ language: 'mermaid' }, { language: 'markdown' }], corrections(engine), { providedCodeActionKinds: [vscode.CodeActionKind.QuickFix] }),
        vscode.languages.registerCompletionItemProvider([{ language: 'mermaid' }, { language: 'markdown' }], suggestions(engine), ...askAfter),
        vscode.languages.registerRenameProvider([{ language: 'mermaid' }, { language: 'markdown' }], renaming(engine)),
        vscode.languages.registerCodeLensProvider({ language: 'markdown' }, previewLenses),
        vscode.languages.registerHoverProvider({ language: 'markdown' }, drawingHover(engine)),
        ...['designer', 'blockDesigner'].map(name => vscode.window.registerCustomEditorProvider(`diagramma.${name}`, designer, { webviewOptions: { retainContextWhenHidden: true } })),
        command('openDesigner', async (...args) => {
            const { document, line } = await find(...args);
            await designer.open(document, line);
        }),
        command('newDiagram', () => newDiagram(assets, preview)),
        ...Object.entries(exportsOf(engine, assets)).map(([name, does]) => command(name, async (...args) => does(await find(...args))))
    );
    for (const document of vscode.workspace.textDocuments) problems.check(document);
    void told(addColours)(context, assets);
    return markdownPlugin(context, engine);
}

module.exports = { activate };
