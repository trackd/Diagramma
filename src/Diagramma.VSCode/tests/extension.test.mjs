// The packed extension in Node with a stand-in for VS Code (vscode.mjs): mistakes, the preview's messages, and what is in the package.
import assert from 'node:assert/strict';
import { mkdtempSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { afterEach, it } from 'node:test';
import { openExtension, until, unzip, vsixPath } from './vscode.mjs';
import { fromHash } from '../../Diagramma.Editor.Web/wwwroot/share.mjs';

const { Engine } = createRequire(import.meta.url)('../engine.cjs');
let at;
afterEach(async () => { await at?.close(); at = null; });
const problems = document => at.problems.get(document.uri.toString());
const short = ({ range: { start, end }, code, severity }) => [`${start.line}:${start.character}-${end.line}:${end.character}`, code, severity];

it('shows mistakes at their places, in files and in Markdown blocks', async () => {
    at = await openExtension();
    const file = at.open('plan.mmd', 'flowchart LR\r\n  A[open --> B\r\n');
    const [mistake] = await until(() => problems(file), 'The list of mistakes');
    assert.deepEqual([mistake.code, mistake.severity, mistake.source, mistake.range.start.line], ['DGM102 UnbalancedBracket', 0, 'Diagramma', 1]);
    const { character } = mistake.range.start;

    const notes = at.open('notes.md', '# Plan\n\n```mermaid\npie\n"a" : 1\n```\n\n> ```mermaid\n> flowchart LR\n>   A[open --> B\n> ```\n');
    const found = await until(() => problems(notes), 'The list for Markdown');
    assert.deepEqual([found[0].code, found[0].range.start.line, found[0].range.start.character], ['DGM102 UnbalancedBracket', 9, character + 2]);

    // The mistake is mended, then the document closed.
    at.write(file, 'flowchart LR\n  A[open] --> B\n');
    await until(() => problems(file).length === 0, 'An empty list');
    at.events.close.fire(file);
    assert.equal(problems(file), undefined);
});

it('offers corrections in the menu of a mistake, and makes none by itself', async () => {
    at = await openExtension();
    const actions = async (document, problem) => (await at.actions[0].provideCodeActions(document, problem.range, { diagnostics: [problem] }, {}))
        .map(({ title, kind, isPreferred, diagnostics, edit }) => ({ title, kind, isPreferred, own: diagnostics[0] === problem, edits: edit.edits.map(({ range: { start, end }, text }) => [start.line, start.character, end.line, end.character, text]) }));
    const text = 'flowchart LR\r\nsubgraph Shop\r\n  A --> B', file = at.open('plan.mmd', text);
    const [open] = await until(() => problems(file), 'The list of mistakes');
    assert.deepEqual(await actions(file, open), [{ title: "Add 'end'", kind: 'quickfix', isPreferred: true, own: true, edits: [[2, 9, 2, 9, '\nend']] }]);
    assert.equal(file.getText(), text);

    // In a quote every new line has its mark, and a choice has no favourite.
    const notes = at.open('notes.md', '> ```mermaid\n> flowchart LR\n> subgraph Shop\n>   A --> B\n> ```\n\n```mermaid\nerDiagram\nA --> B : has\n```\n');
    const [quoted, relation] = await until(() => problems(notes), 'The list for Markdown');
    assert.deepEqual((await actions(notes, quoted))[0].edits, [[3, 11, 3, 11, '\n> end']]);
    assert.deepEqual((await actions(notes, relation)).map(({ title, isPreferred, edits }) => [title, isPreferred, edits[0]]),
        [['||--o{', 'one to many'], ['||--||', 'one to one'], ['}o--o{', 'many to many']].map(([arrow, words]) => [`Change to '${arrow}', ${words}`, false, [8, 2, 8, 5, arrow]]));
    assert.deepEqual(await at.actions[0].provideCodeActions(file, open.range, { diagnostics: [] }, {}), []);
});

it('suggests what may stand there, in a file and in a block of Markdown', async () => {
    at = await openExtension();
    const [{ provider, triggers }] = at.completions, asked = async (document, line, character, triggerKind = 0) => {
        const found = await provider.provideCompletionItems(document, { line, character }, {}, { triggerKind });
        return found && found.items.map(({ label, insertText, range: { start, end }, command }) => [label.label ?? label, label.description, insertText, start.line, start.character, end.character, !!command]);
    };
    // Enter after a blank or a brace is a new line, so nothing comes there by itself.
    assert.ok(!triggers.includes(' ') && !triggers.includes('{'));
    const file = at.open('plan.mmd', '---\r\nconfig:\r\n  them\r\n---\r\nflowchart LR\r\n  Shop[Our shop] --> B\r\n  B --> Sh');
    assert.deepEqual(await asked(file, 6, 10), [['Shop', 'Our shop', 'Shop', 6, 8, 10, false]]);
    assert.deepEqual((await asked(file, 2, 6))[0], ['theme', 'usually default', 'theme: ', 2, 2, 6, true]);
    const notes = at.open('notes.md', 'Sh\n> ```mermaid\n> flowchart LR\n>   Shop --> B\n>   B --> Sh\n>   B --> \n> ```\nSh\n');
    assert.deepEqual(await asked(notes, 4, 12), [['Shop', undefined, 'Shop', 4, 10, 12, false]]);
    // Outside a diagram, on its fence and in its quote mark there is nothing; without a letter only when asked for.
    assert.deepEqual([await asked(notes, 0, 2), await asked(notes, 1, 5), await asked(notes, 4, 1), await asked(notes, 7, 2)], [null, null, null, null]);
    assert.equal(await asked(notes, 5, 10, 1), null);
    assert.ok((await asked(notes, 5, 10)).length >= 2);
});

it('renames an id everywhere in its own diagram, and says why it cannot', async () => {
    at = await openExtension();
    const [provider] = at.renames, notes = at.open('notes.md', 'Shop\n> ```mermaid\n> flowchart LR\n>   Shop[Shop] --> B\n>   B --> Shop\n> ```\n```mermaid\nflowchart LR\nShop\n```\n');
    const { range, placeholder } = await provider.prepareRename(notes, { line: 3, character: 6 });
    assert.deepEqual([placeholder, range.start.line, range.start.character, range.end.character], ['Shop', 3, 4, 8]);
    const { edits } = await provider.provideRenameEdits(notes, { line: 3, character: 6 }, ' Store ', {});
    assert.deepEqual(edits.map(({ range: { start, end }, text }) => [start.line, start.character, end.character, text]), [[3, 4, 8, 'Store'], [4, 10, 14, 'Store']]);
    await assert.rejects(provider.provideRenameEdits(notes, { line: 3, character: 6 }, 'B', {}));
    await assert.rejects(provider.prepareRename(notes, { line: 0, character: 2 }), /no id/);
    await assert.rejects(provider.prepareRename(notes, { line: 2, character: 4 }), /no id/);
});

it('leaves other texts, and texts that nobody can change, alone', async () => {
    at = await openExtension();
    const old = at.open('plan.mmd', 'flowchart LR\n  A[open', { scheme: 'git' }), code = at.open('a.js', '```mermaid\nnothing\n```'), last = at.open('last.mmd', 'flowchart LR\n  A[open');
    await until(() => problems(last), 'The list of the last file');
    assert.deepEqual([problems(old), problems(code)], [undefined, undefined]);
});

it('previews the diagram that the cursor is in, and says why it cannot', async () => {
    at = await openExtension();
    await at.run('preview');
    assert.match(at.errors.pop(), /Open a \.mmd file/);
    const notes = at.open('notes.md', 'Text\n```mermaid\npie\n"a" : 1\n```\n```mermaid\ninfo\n```\n'), editor = at.show(notes);
    await at.run('preview');
    assert.match(at.errors.pop(), /Put the cursor/);
    at.show(at.open('plain.md', 'Text'));
    await at.run('preview');
    assert.match(at.errors.pop(), /no Mermaid diagram/);

    at.show(notes);
    const { Selection } = at.vscode;
    editor.selection = new Selection(3, 1, 3, 1);
    await at.run('preview');
    const [panel] = at.panels, last = () => panel.sent.at(-1);
    panel.receive({ kind: 'ready' });
    assert.deepEqual([last().text, last().position, panel.title], ['pie\n"a" : 1', 5, 'Diagram 1 in notes.md']);
    // It follows the cursor within the diagram, into the next one, and stays when the cursor is in the text between.
    editor.selection = new Selection(2, 2, 2, 2);
    assert.deepEqual(last(), { kind: 'position', position: 2 });
    editor.selection = new Selection(6, 0, 6, 0);
    assert.deepEqual([last().text, panel.title], ['info', 'Diagram 2 in notes.md']);
    const count = panel.sent.length;
    editor.selection = new Selection(0, 0, 0, 0);
    assert.equal(panel.sent.length, count);
    // A click in the drawing selects the text, and the selection that it makes does not come back.
    panel.receive({ kind: 'select', start: 0, length: 4 });
    assert.ok(editor.selection.isEqual(new Selection(6, 0, 6, 4)), JSON.stringify(editor.selection));
    assert.equal(panel.sent.length, count);
    // Asked for another block than the cursor's: the same panel. A change in the cursor's block goes back to that one.
    await at.run('preview', notes.uri, 1);
    assert.deepEqual([at.panels.length, last().text, last().position], [1, 'pie\n"a" : 1', undefined]);
    at.write(notes, `\`\`\`mermaid\ninfo\n\`\`\`\n${notes.getText()}`);
    editor.selection = new Selection(9, 0, 9, 0);
    await until(() => last().text === 'info' && last().position === 0, 'The new number');
    assert.equal(panel.title, 'Diagram 3 in notes.md');
    assert.deepEqual(at.errors, []);
});

it('has a lens over every mermaid block of Markdown, which previews that block', async () => {
    at = await openExtension();
    const notes = at.open('notes.md', '# A\n```mermaid\ninfo\n```\n```js\n1\n```\n- ```mermaid\n  pie\n  "a" : 1\n  ```\n'), lenses = at.lenses[0].provideCodeLenses(notes);
    assert.deepEqual(lenses.map(({ range }) => range.start.line), [1, 7]);
    const { command, arguments: args } = lenses[1].command;
    await at.commands.get(command)(...args);
    at.panels[0].receive({ kind: 'ready' });
    assert.equal(at.panels[0].sent.at(-1).text, 'pie\n"a" : 1');
});

it('colours a file, unless another extension has a grammar', async () => {
    at = await openExtension();
    const document = at.open('a.mmd', '---\r\ntitle: Plan\r\n---\r\nflowchart LR\r\n  end1["Ready"] --> b %% why\r\n'), { provider } = await until(() => at.tokens[0], 'The colours');
    assert.deepEqual(provider.provideDocumentSemanticTokens(document).map(([{ start, end }, kind]) => [start.line, start.character, end.character, kind]),
        [[1, 0, 5, 'keyword'], [1, 6, 11, 'string'], [3, 0, 9, 'keyword'], [3, 10, 12, 'keyword'], [4, 7, 14, 'string'], [4, 16, 19, 'operator'], [4, 22, 28, 'comment']]);
    await at.close();
    at = await openExtension({ extensions: [{ packageJSON: { contributes: { grammars: [{ language: 'mermaid' }] } } }] });
    await new Promise(resolve => setTimeout(resolve, 200));
    assert.deepEqual(at.tokens, []);
});

it('copies a link the live editor can open, including Unicode and comments', async () => {
    at = await openExtension();
    const source = 'flowchart LR\n  A[Åland] --> B[東京]\n  %% Keep this comment\n';
    at.show(at.open('plan.mmd', source));
    await at.run('copyLink');
    const url = new URL(at.clipboard);
    assert.equal(url.origin + url.pathname + url.search, 'https://x64.se/lib/diagramma/editor/');
    assert.equal(await fromHash(url.hash), source);
});

it('exports and copies the diagram at the cursor, in the designer, or in the preview', async () => {
    at = await openExtension();
    const { Uri, Selection, TabInputCustom, window } = at.vscode;
    const notes = at.open('notes.md', '```mermaid\npie\n"Pears" : 1\n```\n```mermaid\nflowchart LR\nA --> B\n```\n'), editor = at.show(notes);
    at.saveAs = Uri.joinPath(notes.uri, '../x.svg');
    await at.run('exportSvg');
    assert.match(at.written.get('file:///work/x.svg').toString(), /^<svg [\s\S]*<metadata><source [\s\S]*Pears/);
    assert.equal(at.lastSave.defaultUri.path, '/work/notes-1.svg');

    // The preview is in front, with the other block.
    await at.run('preview', notes.uri, 5);
    window.activeTextEditor = undefined;
    await at.run('copyLink');
    assert.equal((await fromHash(new URL(at.clipboard).hash)).trim(), 'flowchart LR\nA --> B');
    await at.run('copyText');
    assert.match(at.clipboard, /│ A │─+▶│ B │/);
    await at.run('copyCSharp');
    assert.match(at.clipboard, /^#:property TargetFramework=net10\.0\n#:package Diagramma@\d[^\n]*\n\nusing [\s\S]*MermaidDiagram\.Flowchart/);
    await at.run('openCSharp');
    const program = at.documents.at(-1);
    assert.deepEqual([program.languageId, program.uri.scheme, program.getText()], ['csharp', 'untitled', at.clipboard]);

    // The designer is in front: it is the file's, whatever text has the cursor.
    const plan = at.open('plan.mmd', 'pie\n"Plums" : 1\n');
    window.activeTextEditor = editor;
    editor.selection = new Selection(6, 0, 6, 0);
    window.tabGroups.activeTabGroup.activeTab = { input: new TabInputCustom(plan.uri, 'diagramma.designer') };
    const sizes = [], hold = [];
    for (const scale of ['1x', '3x']) {
        at.picks.push(scale);
        // The setting is read at each export.
        at.settings['diagramma.export.includeSource'] = scale === '1x';
        await at.run('exportPng');
        const png = at.written.get('file:///work/x.svg');
        assert.equal(Buffer.from(png.subarray(1, 4)).toString(), 'PNG');
        sizes.push(Buffer.from(png).readUInt32BE(16));
        hold.push(Buffer.from(png).includes('iTXt'));
    }
    assert.deepEqual(hold, [true, false]);
    await at.run('copySvg');
    assert.doesNotMatch(at.clipboard, /<metadata>/);
    assert.ok(Math.abs(sizes[1] / sizes[0] - 3) < 0.02, sizes.join());
    assert.equal(at.lastSave.defaultUri.path, '/work/plan.png');

    // Nothing picked, no place chosen, and a mistake: nothing is written.
    at.written.clear();
    await at.run('exportPng');
    at.saveAs = undefined;
    await at.run('exportSvg');
    assert.deepEqual([at.written.size, at.errors], [0, []]);
    at.write(plan, 'flowchart LR\nA[open');
    await at.run('exportSvg');
    assert.match(at.errors.pop(), /Line 2 of the diagram has a mistake: Unbalanced bracket/);
});

it('starts a new diagram from a template, with its preview', async () => {
    at = await openExtension();
    at.picks.push('Bug triage');
    await at.run('newDiagram');
    const { document } = at.vscode.window.activeTextEditor;
    assert.deepEqual([document.languageId, document.uri.scheme, at.panels.length], ['mermaid', 'untitled', 1]);
    assert.match(document.getText(), /^(?:---[\s\S]*---\n)?flowchart/);
    assert.ok(at.lastPick.items.filter(({ file }) => file).length > 90);
    await at.run('newDiagram');
    assert.deepEqual([at.documents.length, at.errors], [1, []]);
});

it('answers calls to C#, and refuses those that there are not', async () => {
    at = await openExtension();
    const panel = await preview('info');
    const ask = async (id, name, args) => { panel.receive({ kind: 'call', id, name, args }); return until(() => panel.sent.find(message => message.id === id), `Answer ${id}`); };
    assert.match((await ask(1, 'constructor', [])).error, /no call/);
    assert.match((await ask(2, 'text', ['flowchart LR\nA --> B', 80, false])).value, /A.*B/);
});

it('starts its engine again after it broke', async () => {
    const folder = mkdtempSync(path.join(process.env.TMPDIR ?? tmpdir(), 'diagramma-engine-')), file = path.join(folder, 'worker.mjs');
    writeFileSync(file, "import { parentPort } from 'node:worker_threads'; parentPort.on('message', ({ id, args: [word] }) => { if (word === 'break') throw new Error('Broken'); parentPort.postMessage({ id, value: word }); });");
    const engine = new Engine(file);
    try {
        const both = await Promise.allSettled([engine.call('text', ['break']), engine.call('text', ['lost'])]);
        assert.deepEqual(both.map(({ reason }) => reason?.message), ['Broken', 'Broken']);
        assert.equal(await engine.call('text', ['well']), 'well');
    } finally {
        engine.dispose();
        rmSync(folder, { recursive: true });
    }
});

async function preview(text) {
    at.show(at.open('a.mmd', text));
    await at.run('preview');
    return at.panels.at(-1);
}

it('is a small package with the licences and nothing from elsewhere', () => {
    const files = unzip(vsixPath()), names = [...files.keys()], size = statSync(vsixPath()).size;
    assert.ok(size < 8_000_000, `${size} bytes`);
    for (const name of ['extension.cjs', 'package.json', 'icon.png', 'LICENSE.txt', 'ThirdPartyNotices.txt', 'media/webview.mjs', 'media/engine/Editor.wasm', 'media/engine/Editor.later.lazy.wasm', 'media/element/templates/index.json'])
        assert.ok(names.some(n => n === `extension/${name}` || n === `extension/${name.replace(/^LICENSE\.txt$/, 'LICENSE')}`), name);
    assert.deepEqual(names.filter(name => /\.(?:d\.mts|br|gz|map|ps1)$|node_modules|tests\//.test(name)), []);
    const readme = files.get([...files.keys()].find(name => /readme\.md$/i.test(name))).toString();
    assert.equal(JSON.parse(files.get('extension/package.json')).homepage, 'https://x64.se/lib/diagramma/vscode/');
    assert.ok(readme.includes('https://x64.se/lib/diagramma/editor/'));
    assert.deepEqual([...readme.matchAll(/\]\((?!https:|#)([^)]+)\)/g)].map(match => match[1]), [], 'every link in the README goes to the web');
});
