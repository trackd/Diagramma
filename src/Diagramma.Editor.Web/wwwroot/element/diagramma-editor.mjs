// <diagramma-editor>: joins the code pane, the drawing, the designer and the dialogs. The source text is the only state. Nothing here reads the
// page's address or storage; what a page may want to do itself is an option or an event. docs/guide/editor.md is for those who use it.
import { CodePane } from './code.mjs';
import { CSharpPane } from './csharp.mjs';
import { Designer } from './designer.mjs';
import { closeButtons, h, Shell } from './dom.mjs';
import { IdField } from './new-id.mjs';
import { Engine, Idle, StaleError, Urgent } from './engine.mjs';
import { ExportDialog } from './export.mjs';
import { Gallery } from './gallery.mjs';
import { configured } from './highlight.mjs';
import { fillIcons, shapePicture } from './icons.mjs';
import { markup } from './markup.mjs';
import { isLiveLink } from './live.mjs';
import { isMermaid, isSvg, markdownDiagrams, Opener } from './open.mjs';
import { fillChoices, SettingsDialog } from './settings.mjs';
import { ShareMenu } from './share.mjs';
import { DrawingView, readSvg } from './view.mjs';

export { Engine };

const directions = [['TB', 'Down'], ['BT', 'Up'], ['LR', 'Right'], ['RL', 'Left']];
const allPanels = ['code', 'csharp', 'designer', 'templates', 'open', 'export'];
/** What a reader can arrange, in the words of the attribute. */
const arrangements = ['code-right', 'code-below', 'no-code', 'swapped', 'no-shapes', 'no-panel'];
const codeAt = place => Object.fromEntries(['code-right', 'code-below', 'no-code'].map(word => [word, word === place]));
const systemDark = matchMedia('(prefers-color-scheme: dark)');
const codeViews = ['mermaid', 'csharp', 'both'];
const maxShownProblems = 100;
const defaultCodeWidth = 38;

const lines = text => text.replace(/\r\n?/g, '\n');

/** The smallest range of `old` that `text` replaces; a pair of surrogates stays whole. */
function difference(old, text) {
    const most = Math.min(old.length, text.length);
    let start = 0, end = 0;
    while (start < most && old.charCodeAt(start) === text.charCodeAt(start)) start++;
    if (start > 0 && isHigh(old.charCodeAt(start - 1))) start--;
    while (end < most - start && old.charCodeAt(old.length - 1 - end) === text.charCodeAt(text.length - 1 - end)) end++;
    if (end > 0 && isLow(old.charCodeAt(old.length - end))) end--;
    return { start, length: old.length - start - end, text: text.slice(start, text.length - end) };
}
const isHigh = unit => unit >= 0xD800 && unit <= 0xDBFF;
const isLow = unit => unit >= 0xDC00 && unit <= 0xDFFF;

/** A place as line and character, both from 0: the same in a text with other line ends. */
function placeOf(text, offset) {
    let line = 0, start = 0;
    for (let at = text.indexOf('\n'); at >= 0 && at < offset; at = text.indexOf('\n', start)) { line++; start = at + 1; }
    return { line, character: offset - start };
}

export class DiagrammaEditor extends HTMLElement {
    static observedAttributes = ['value', 'panels', 'readonly', 'no-undo', 'base', 'code-width', 'code-view', 'arrangement', 'theme'];

    #shell; #$; #code; #newId; #view; #designer; #gallery; #exporting; #settings; #share; #opener; #csharp; #codeView = 'mermaid'; #sheet; #styled; #atStyled;
    // Of this editor alone: a page may share one engine between several.
    #keys = { draw: Symbol('draw'), model: Symbol('model'), csharp: Symbol('csharp'), fixes: Symbol('fixes'), settings: Symbol('settings'), complete: Symbol('complete') };
    #engine = null; #own = null; #link = null; #live = false; #globals = null;
    #value = ''; #outside = false; #drawn = null; #answer = null; #model = null; #choices = new Map(); #choicesOf = null; #typeNames = new Map(); #wanted = null; #isBlank = false;
    #drawTimer = 0; #turn = 0; #busy = false; #drawing = Promise.resolve(); #linking = false; #editing = Promise.resolve(); #found = []; #foundAt = 0;

    constructor() {
        super();
        const root = this.attachShadow({ mode: 'open' });
        root.innerHTML = markup;
        fillIcons(root);
        this.#shell = new Shell(root);
        this.#$ = this.#shell.$;
        this.#styled = new Promise(resolve => { this.#atStyled = resolve; });
        this.#code = new CodePane(this.#$('code-pane'), (message, isShown) => isShown ? this.#shell.toast(message) : this.#shell.say(message));
        this.#code.suggest = (source, position) => this.engine.complete(source, position, { urgency: Idle, key: this.#keys.complete });
        this.#newId = new IdField(this.#code, this.#$('code-pane'), {
            find: (source, position) => this.engine.findId(source, position, { urgency: Urgent }),
            apply: change => this.#applyEdit(change),
            done: message => { if (!this.#$('find').hidden) this.#find(0, false); if (message) this.#shell.toast(message); },
        });
        this.#code.addEventListener('rename', () => { void this.#newId.open(); });
        this.#view = new DrawingView(this.#$('stage'));
        this.#designer = new Designer(this.#shell, this.#view, (...change) => this.#applyEdit(...change), change => this.#attempt(change));
        const editor = this;
        this.#gallery = new Gallery(this.#shell, { get engine() { return editor.engine; }, get screen() { return editor.#screen; }, address: path => this.#address(path) }, entry => this.#useTemplate(entry));
        this.#opener = new Opener(this.#shell, found => this.#useOpened(found), () => this.engine);
        this.#exporting = new ExportDialog(this.#shell, () => ({
            source: this.value, name: this.fileName, broken: !this.#current, engine: this.engine, isLighter: this.#isDark && !this.#model?.theme, toLink: this.#link,
        }));
        this.#share = new ShareMenu(this.#shell, async () => {
            // A name that is being typed and the last letters belong to it.
            await this.finish();
            if (this.#drawn?.source !== this.value) await this.#draw();
            return { source: this.value, name: this.fileName, drawn: this.#current ? this.#drawn : null, engine: this.engine, isLighter: this.#isDark && !this.#model?.theme, toLink: this.#link, includeSource: this.includeSource };
        });
        this.#settings = new SettingsDialog(this.#shell, change => this.#applyEdit(change));
        this.#csharp = new CSharpPane(this.#shell, () => this.#writeCSharp(), () => this.fileName);
        closeButtons(this.#$('keys'));
        this.#listen(root);
        this.#setSplit(defaultCodeWidth, false);
        this.#showPanels();
    }

    // ---- What a page sets and reads ----

    /** The Mermaid source. Setting it is a change from outside: the selection stays where it can, and there is no `change` event. */
    get value() { return this.#code.text; }
    set value(value) {
        const text = lines(String(value ?? '')), old = this.#code.text;
        if (text === old) return;
        if (!old) { this.load(text); return; }
        const { start, length, text: written } = difference(old, text), end = start + length, { selection } = this.#code;
        const moved = at => at <= start ? at : at >= end ? at + written.length - length : Math.min(at, start + written.length);
        const from = moved(selection.start);
        this.#quietly(() => this.#code.replace(text, { start: from, length: Math.max(0, moved(selection.end) - from) }));
        this.#draw();
    }

    /** Another diagram: like `value`, but the undo list, the selection and the place of the drawing start anew. */
    load(source) {
        this.#view.clear();
        this.#quietly(() => this.#code.load(lines(String(source ?? ''))));
    }

    /** The name for exported files. */
    get fileName() { return this.getAttribute('file-name') || 'diagram'; }
    set fileName(value) { this.setAttribute('file-name', value); }

    /** `light`, `dark`, or empty: as the system. A diagram that names no theme is drawn to match on the screen; what is exported is not. */
    get theme() { return this.getAttribute('theme') ?? ''; }
    set theme(value) { if (value) this.setAttribute('theme', value); else this.removeAttribute('theme'); }

    get #isDark() { return this.theme === 'dark' || this.theme !== 'light' && systemDark.matches; }
    /** What a drawing for the screen asks of the engine. */
    get #screen() { return this.#isDark ? { theme: 'mermaid13-dark' } : {}; }

    /** The panels to show: `code csharp designer templates open export`, which is all of them, or fewer. The drawing is always there. */
    get panels() { return this.getAttribute('panels') ?? allPanels.join(' '); }
    set panels(value) { this.setAttribute('panels', Array.isArray(value) ? value.join(' ') : value); }

    get readOnly() { return this.hasAttribute('readonly'); }
    set readOnly(value) { this.toggleAttribute('readonly', !!value); }

    /** True for a page that has the source in an editor with its own undo. */
    get noUndo() { return this.hasAttribute('no-undo'); }
    set noUndo(value) { this.toggleAttribute('no-undo', !!value); }

    /** The address of the editor's files, when they are not beside this module. */
    get base() { return this.getAttribute('base') ?? ''; }
    set base(value) { this.setAttribute('base', value); }

    /** The code's part of the width, in percent. */
    get codeWidth() { return Number(this.#$('split').getAttribute('aria-valuenow')); }
    set codeWidth(value) { this.setAttribute('code-width', value); }

    /** What the code's place shows: `mermaid`, `csharp` (the program that builds the diagram, read only) or `both`. */
    get codeView() { return !this.#has('csharp') ? 'mermaid' : !this.#has('code') ? 'csharp' : this.#codeView; }
    set codeView(value) { this.setAttribute('code-view', value); }

    /** Where things stand, as words: `code-right`, `code-below`, `no-code`, `swapped` (the panel left and the shapes right), `no-shapes`, `no-panel`. Empty: as at first.
     * The reader's own changes come with an `arrange` event. */
    get arrangement() { const words = (this.getAttribute('arrangement') ?? '').split(/\s+/); return arrangements.filter(word => words.includes(word)).join(' '); }
    set arrangement(value) { if (value) this.setAttribute('arrangement', value); else this.removeAttribute('arrangement'); }

    /** An Engine to use in place of the editor's own; the page that made it closes it. */
    get engine() { return this.#engine ?? (this.#own ??= new Engine(this.base ? { base: this.#address('') } : {})); }
    set engine(value) {
        this.#own?.close();
        this.#own = null;
        this.#engine = value ?? null;
        this.#draw();
    }

    /** A host that handles Save itself can keep the Share menu without binding Ctrl+S. */
    copyLinkShortcut = true;

    /** `async source => address`: with it the editor offers to copy a link that holds the diagram. */
    get toLink() { return this.#link; }
    set toLink(value) {
        this.#link = value ?? null;
        this.#showPanels();
    }

    /** `code => …`: with it the C# view has a button that opens the program in an editor of the page's own. */
    get openCSharp() { return this.#csharp.open; }
    set openCSharp(value) { this.#csharp.open = value ?? null; }

    /** Whether pictures from the export window hold the Mermaid text: the box there, which the reader can change. */
    get includeSource() { return this.#exporting.includeSource; }
    set includeSource(value) { this.#exporting.includeSource = Boolean(value); }

    /** The menu, the messages and the clipboard, for a page's own buttons in the editor's bar. Not a promise to others: it may change. */
    get shell() { return this.#shell; }

    get canUndo() { return this.#code.canUndo; }
    get canRedo() { return this.#code.canRedo; }
    undo() { if (!this.readOnly) this.#code.undo(); }
    redo() { if (!this.readOnly) this.#code.redo(); }

    /** Puts the focus in the code, or on the drawing when the code is not shown. */
    focus() { if (this.codeView === 'csharp') { this.#showTab('csharp'); this.#csharp.focus(); } else if (this.#has('code')) { this.#showTab('code'); this.#code.focus(); } else this.#$('stage').focus({ preventScroll: true }); }

    /** Opens files, or a link of Mermaid Live, as if the reader had: one diagram goes into the editor, of several the reader picks. True when one was opened. */
    open(...things) { return typeof things[0] === 'string' ? this.#opener.link(things[0]) : this.#opener.files(things); }

    /** Opens `templates` or `export`, or goes to `code`, `csharp` or `drawing`. */
    show(panel) {
        if (panel === 'code' && this.#has('code')) { this.#showTab('code'); this.#code.focus(); }
        else if (panel === 'csharp' && this.#has('csharp')) { this.#showTab('csharp'); this.#csharp.focus(); }
        else if (panel === 'drawing') { this.#showTab('drawing'); this.#$('stage').focus({ preventScroll: true }); }
        else if (panel === 'templates' && this.#hasTemplates) this.#gallery.open();
        else if (panel === 'export' && this.#has('export')) this.#openExport();
    }

    /** Shows a place of the source: selects it in the code, and the element that it belongs to in the drawing. The focus stays; no event. */
    showPosition(start, length = 0) {
        const most = this.value.length;
        start = Math.min(most, Math.max(0, start));
        this.#linking = true;
        this.#code.select(start, Math.min(length, most - start), false);
        this.#linking = false;
        this.#wanted = start;
        if (this.#current) this.#showWanted();
    }

    /** Resolves when the drawing is of the source as it is. */
    async settled() {
        await this.#styled;
        while (this.#busy) await new Promise(resolve => { this.#waiting.push(resolve); });
    }
    #waiting = [];

    /**
     * The diagram as `svg`, `mermaid` or `text` (a string; `width` and `ascii` for `text`), `png` (bytes; `scale` 1 to 4, `background` `theme`,
     * `transparent` or `#rrggbb`), `terminal` (a string; `protocol` `sixel`, `kitty` or `iterm2`) or `csharp` (`{code, notes}`).
     * `includeSource` keeps the Mermaid text in an `svg` or `png`, unless it is false. Throws for a source with mistakes, but for `mermaid`.
     */
    async export(kind, { scale = 2, background = 'theme', width = 100, ascii = false, protocol = 'sixel', includeSource = true } = {}) {
        const source = this.value, { engine } = this;
        if (kind === 'mermaid') return source;
        const calls = {
            svg: () => svg, png: () => engine.png(source, scale, background, includeSource), text: () => engine.text(source, width, ascii), terminal: () => engine.terminal(source, protocol), csharp: () => engine.csharp(source),
        };
        if (!Object.hasOwn(calls, kind)) throw new TypeError(`There is no export '${kind}'.`);
        const { svg, diagnostics } = await engine.render(source, { includeSource });
        if (!svg) throw new Error(diagnostics.find(d => d.severity === 'error')?.message ?? 'There is nothing to draw.');
        const answer = await calls[kind]();
        if (!answer.length && kind !== 'csharp') throw new Error('The picture would be too large.');
        return answer;
    }

    /** Takes the name that is being typed in the drawing, as before the text is saved; resolves when `value` has it. */
    async finish() { await this.#designer?.finishRename(); }

    /** A key that was pressed outside the editor, for a page that is nothing but the editor. True when the editor used it. */
    handleKey(event) {
        if (event.defaultPrevented || this.#shell.root.querySelector('dialog[open]')) return false;
        const command = (event.ctrlKey || event.metaKey) && !event.altKey, key = event.key.toLowerCase(), target = event.composedPath()[0];
        const inField = target instanceof Element && target.matches('input, textarea');
        if (command && key === 'k' && this.#hasTemplates) this.#gallery.open();
        else if (command && key === 'e' && this.#has('export')) this.#openExport();
        else if (command && key === 's' && this.#link && this.copyLinkShortcut) void this.#share.copyLink();
        else if (command && key === 'f' && this.#has('code')) this.#openFind();
        else if (command && (key === 'z' || key === 'y') && !inField && !this.noUndo) { if (key === 'y' || event.shiftKey) this.redo(); else this.undo(); }
        else if (event.key === 'F6' && this.#hasCode) { if (this.#$('drawing-pane').contains(this.#shell.focused)) this.focus(); else this.show('drawing'); }
        else if (event.key === '?' && !inField && !(target instanceof Element && target.matches('select'))) this.#$('keys').showModal();
        else return false;
        event.preventDefault();
        return true;
    }

    // ---- On the page and off it ----

    connectedCallback() {
        if (this.#live) return;
        this.#live = true;
        // What a page set before this module had been read.
        for (const name of ['value', 'fileName', 'theme', 'panels', 'readOnly', 'noUndo', 'base', 'codeWidth', 'codeView', 'arrangement', 'engine', 'toLink', 'openCSharp']) if (Object.hasOwn(this, name)) {
            const value = this[name];
            delete this[name];
            this[name] = value;
        }
        this.#globals = new AbortController();
        document.addEventListener('selectionchange', () => this.#code.selectionChanged(), { signal: this.#globals.signal });
        systemDark.addEventListener('change', () => { if (!this.theme) this.#draw(); }, { signal: this.#globals.signal });
        if (!this.#sheet) this.#style();
        this.#gallery.index().then(index => {
            this.#typeNames = new Map(index.types.map(t => [t.id, t.name]));
            if (this.#answer) this.#showStatus(this.#answer);
        }).catch(() => { /* The types keep their short names. */ });
        this.#draw();
    }

    disconnectedCallback() {
        // An element that only moves within the page is back at once.
        queueMicrotask(() => {
            if (this.isConnected || !this.#live) return;
            this.#live = false;
            this.#globals.abort();
            clearTimeout(this.#drawTimer);
            this.#turn++;
            this.#setBusy(false);
            this.#shell.close();
            this.#closeStyle();
            this.#gallery.close();
            this.#own?.close();
        });
    }

    attributeChangedCallback(name, old, value) {
        if (old === value) return;
        if (name === 'value') this.value = value;
        else if (name === 'code-width') this.#setSplit(Number(value) || defaultCodeWidth, false);
        else if (name === 'code-view') this.#setCodeView(codeViews.includes(value) ? value : 'mermaid', false);
        else if (name === 'arrangement') this.#showArranged();
        else if (name === 'theme') this.#draw();
        else if (name === 'base') {
            if (this.#sheet) this.#style();
            this.#own?.close();
            this.#own = null;
            this.#draw();
        } else {
            this.#showPanels();
            this.#draw();
        }
    }

    #address(path) { return this.base ? new URL(path, new URL(this.base, document.baseURI)).href : new URL(`./${path}`, import.meta.url).href; }

    #style() {
        this.#sheet?.remove();
        this.#sheet = h('link', { rel: 'stylesheet', href: this.#address('editor.css') });
        // Nothing is shown without its styles; without a style sheet at all, plain is better than nothing.
        const show = () => { this.#$('work').parentElement.hidden = false; this.#atStyled(); };
        this.#sheet.addEventListener('load', show);
        this.#sheet.addEventListener('error', show);
        this.shadowRoot.prepend(this.#sheet);
    }

    #has(panel) { return this.panels.split(/[\s,]+/).includes(panel); }
    get #hasCode() { return this.#has('code') || this.#has('csharp'); }
    get #hasTemplates() { return this.#has('templates') && !this.readOnly; }
    get #opens() { return this.#has('open') && !this.readOnly; }
    get #designs() { return this.#has('designer') && !this.readOnly; }

    #showPanels() {
        const code = this.#has('code'), exports = this.#has('export'), own = !this.noUndo && !this.readOnly;
        this.#code.readOnly = this.readOnly;
        this.#code.ownUndo = !this.noUndo;
        this.#$('work').classList.toggle('without-code', !this.#hasCode);
        for (const [id, shown] of [['tab-code', code], ['tab-csharp', this.#has('csharp')], ['find-open', code], ['code-views', code && this.#has('csharp')], ['templates', this.#hasTemplates], ['open', this.#opens], ['style-open', this.#designs], ['style', this.#designs], ['share', !!this.#link], ['export', exports], ['undo', own], ['redo', own]]) this.#$(id).hidden = !shown;
        this.#$('tab-code').parentElement.hidden = !this.#hasCode;
        this.#showCodeView();
        this.#showArranged();
        const start = this.shadowRoot.querySelector('slot[name=start]');
        this.shadowRoot.querySelector('.bar').hidden = !(this.#hasTemplates || this.#opens || this.#designs || this.#link || exports || own && code || start.assignedNodes().length);
        this.#$('undo').disabled = !this.canUndo;
        this.#$('redo').disabled = !this.canRedo;
        this.#showKeys();
    }

    #isArranged(word) { return this.arrangement.split(' ').includes(word); }

    #showArranged() {
        const work = this.#$('work'), split = this.#$('split'), isBelow = this.#isArranged('code-below');
        for (const word of arrangements) work.classList.toggle(word, this.#isArranged(word));
        split.setAttribute('aria-orientation', isBelow ? 'horizontal' : 'vertical');
        split.setAttribute('aria-label', isBelow ? 'Height of the code' : 'Width of the code');
        this.#$('code-toggle').hidden = !this.#hasCode;
        this.#$('code-toggle').setAttribute('aria-pressed', String(!this.#isArranged('no-code')));
        this.#$('view').hidden = !this.#hasCode && !this.#designs;
        this.#placeStyle();
        this.#designer?.resize();
        if (!this.#isArranged('no-code')) void this.#writeCSharp();
    }

    // The reader's own wish: words to put in or, when false, to take out.
    #arrange(wishes) {
        const old = this.arrangement, words = arrangements.filter(word => wishes[word] ?? this.#isArranged(word)).join(' ');
        if (words === old) return;
        this.arrangement = words;
        this.#tell('arrange', { arrangement: words });
    }

    #openView() {
        const item = (name, wishes, checked, isMany = false) => {
            const node = this.#shell.item(name, () => this.#arrange(wishes), { checked });
            if (isMany) node.role = 'menuitemcheckbox';
            return node;
        };
        const title = text => h('div', { class: 'menu-title' }, text), is = word => this.#isArranged(word), nodes = [];
        if (this.#hasCode && this.#designs) nodes.push(title('Arranged for'),
            item('Drawing with the mouse', { 'no-code': true, 'no-shapes': false, 'no-panel': false }, is('no-code') && !is('no-shapes') && !is('no-panel')),
            item('Writing with a live preview', { 'no-code': false, 'no-shapes': true, 'no-panel': true }, !is('no-code') && is('no-shapes') && is('no-panel')));
        if (this.#hasCode) nodes.push(title('Code'), ...[['Left', 'code-left'], ['Right', 'code-right'], ['Below', 'code-below'], ['Hidden', 'no-code']].map(([name, word]) => item(name, codeAt(word), word === this.#codePlace)));
        if (this.#designs) nodes.push(title('Shapes and panel'), item('Shapes left, panel right', { swapped: false }, !is('swapped')), item('Panel left, shapes right', { swapped: true }, is('swapped')),
            title('Show'), item('Shapes', { 'no-shapes': !is('no-shapes') }, !is('no-shapes'), true), item('Panel', { 'no-panel': !is('no-panel') }, !is('no-panel'), true));
        if (this.arrangement) nodes.push(h('hr'), this.#shell.item('Reset layout', () => { this.#arrange(Object.fromEntries(arrangements.map(word => [word, false]))); this.#setSplit(defaultCodeWidth); }));
        this.#shell.openMenu(this.#$('view'), h('div', { class: 'view-menu' }, nodes), { label: 'Arrange the editor' });
    }
    get #codePlace() { return ['no-code', 'code-right', 'code-below'].find(word => this.#isArranged(word)) ?? 'code-left'; }

    // A pane is dragged by its head to where it should stand, as in VS Code. `placeAt` gives [wishes, the frame to show there], or null.
    #dockable(area, heads, placeAt) {
        let from = null, place = null;
        const frame = this.#$('dock'), end = () => { from = place = null; frame.hidden = true; };
        area.addEventListener('pointerdown', event => {
            if (event.button || event.pointerType === 'touch' || !event.target.closest(heads) || event.target.closest('button, input, select')) return;
            from = { x: event.clientX, y: event.clientY };
            area.setPointerCapture(event.pointerId);
        });
        area.addEventListener('pointermove', event => {
            if (!from || frame.hidden && Math.hypot(event.clientX - from.x, event.clientY - from.y) < 8) return;
            place = placeAt(event);
            frame.hidden = false;
            const work = this.#$('work').getBoundingClientRect(), { left, top, width, height } = place[1];
            Object.assign(frame.style, { left: `${left - work.left}px`, top: `${top - work.top}px`, width: `${width}px`, height: `${height}px` });
        });
        area.addEventListener('pointerup', () => { const wanted = place; end(); if (wanted) this.#arrange(wanted[0]); });
        area.addEventListener('pointercancel', end);
        area.addEventListener('keydown', event => { if (event.key === 'Escape' && from) { end(); event.preventDefault(); } });
    }

    #placeStyle() {
        const style = this.#$('style'), panel = this.#$('diagram-panel'), beside = this.#shell.beside && this.#designs;
        panel.hidden = !beside;
        this.#$('style-open').hidden = beside || !this.#designs;
        if (style.parentElement === (beside ? panel : this.shadowRoot.querySelector('.bar'))) return;
        this.#closeStyle();
        if (beside) panel.append(style); else this.#$('style-open').after(style);
    }

    #tell(name, detail) { this.dispatchEvent(new CustomEvent(name, { detail })); }

    // The code's own change event comes at once, so a flag tells whose change it is.
    #quietly(change) {
        this.#outside = true;
        try { change(); } finally { this.#outside = false; }
    }

    // ---- Drawing ----

    get #current() { return !!this.#drawn?.svg && this.#drawn.source === this.value; }

    #setBusy(busy) {
        this.#busy = busy;
        if (!busy) for (const done of this.#waiting.splice(0)) done();
    }

    #draw(wait = 0) {
        clearTimeout(this.#drawTimer);
        if (!this.#live) return Promise.resolve();
        this.#setBusy(true);
        if (wait) this.#drawTimer = setTimeout(() => { this.#drawing = this.#drawNow(); }, wait);
        else this.#drawing = this.#drawNow();
        return this.#drawing;
    }

    async #drawNow() {
        const mine = ++this.#turn;
        try {
            await this.#drawTurn(mine);
        } finally {
            if (mine === this.#turn) this.#setBusy(false);
        }
    }

    async #drawTurn(mine) {
        const source = this.value;
        if (!source.trim()) {
            this.#drawn = this.#answer = null;
            this.#view.clear();
            this.#designer.update(null, []);
            this.#showProblems([]);
            this.#showEmpty(this.#has('code') || this.#hasTemplates ? `An empty page. ${[this.#has('code') && 'Write Mermaid in the code', this.#hasTemplates && 'pick a template'].filter(Boolean).join(', or ')}.` : 'An empty page.');
            this.#showStatus();
            this.#tell('diagnostics', { value: source, diagnostics: [] });
            void this.#writeCSharp();
            return;
        }
        const { engine } = this;
        let answer, model = null, isEmpty = false;
        try {
            answer = await engine.render(source, this.#screen, { urgency: Urgent, key: this.#keys.draw });
            if (mine !== this.#turn) return;
            isEmpty = !answer.svg && this.#designs && answer.diagnostics.filter(d => d.severity === 'error').every(d => d.code === 'EmptyDiagram');
            if (answer.svg || isEmpty) model = await engine.model(source, { urgency: Urgent, key: this.#keys.model });
        } catch (error) {
            if (error instanceof StaleError || mine !== this.#turn) return;
            this.#showEmpty('The drawing part did not start. Reload the page to try again.');
            this.#shell.toast(`The drawing did not work: ${error.message}`, true);
            return;
        }
        if (mine !== this.#turn) return;
        const svg = answer.svg ? readSvg(answer.svg) : null;
        this.#answer = answer;
        this.#showProblems(answer.diagnostics);
        this.#$('stage').classList.toggle('is-stale', !svg);
        if (svg) {
            this.#$('empty').hidden = true;
            this.#drawn = { ...answer, source };
            this.#model = model;
            this.#view.show(svg, answer.width, answer.height, answer.parts);
            this.#designer.update(this.#designs ? model : { ...model, editable: false, items: false }, answer.parts, source);
            this.#showFirst();
            this.#showStyle(model);
            this.#showWanted();
            await this.#readSettings(source, model.type);
        } else if (isEmpty) {
            // Mermaid takes an empty class diagram for a mistake. Somebody who builds one with the mouse has to begin somewhere.
            this.#view.clear();
            this.#$('stage').classList.remove('is-stale');
            this.#model = model;
            this.#designer.update(model, [], source);
            this.#showFirst();
            await this.#readSettings(source, model.type);
        } else {
            this.#designer.pause();
            if (this.#settings.isOpen) await this.#readSettings(source, answer.type);
            if (!this.#view.svg) this.#showEmpty(`The code has a mistake. ${this.#has('code') ? 'The list under the code shows where.' : answer.diagnostics.find(d => d.severity === 'error')?.message ?? ''}`);
        }
        this.#showStatus(answer);
        this.#tell('diagnostics', { value: source, diagnostics: answer.diagnostics });
        if (this.#has('code') && !this.readOnly && answer.diagnostics.some(d => d.severity !== 'info')) void this.#findFixes(source, answer.diagnostics, mine);
        void this.#writeCSharp(true);
    }

    // ---- C# ----

    // Only for somebody who sees it, and after the drawing: the pane asks again when it comes into view.
    async #writeCSharp(isDrawn = !this.#busy) {
        const source = this.value, pane = this.#csharp;
        if (!this.#live || !pane.isVisible || pane.source === source) return;
        if (!source.trim()) { pane.clear('An empty page has no C#.'); return; }
        if (!this.#current) { if (isDrawn) pane.pause('The C# comes when the code has no mistakes.'); return; }
        try {
            const answer = await this.engine.csharp(source, { key: this.#keys.csharp, urgency: Idle });
            if (this.value !== source) return;
            pane.show(source, answer);
            this.#pointInCSharp();
        } catch (error) {
            if (!(error instanceof StaleError)) pane.clear(`The C# could not be written: ${error.message}`);
        }
    }

    #pointInCSharp() { const thing = this.#designer.selected; this.#csharp.point(thing ? [thing.label, thing.id] : []); }

    #setCodeView(view, tell = true) {
        const old = this.codeView;
        this.#codeView = view;
        this.#showCodeView();
        if (tell && this.codeView !== old) this.#tell('codeview', { codeView: view });
    }

    #showCodeView() {
        const view = this.codeView, both = this.#has('code') && this.#has('csharp');
        this.#$('code-pane').dataset.view = view;
        for (const node of this.#$('code-views').children) node.setAttribute('aria-pressed', String(node.dataset.view === view));
        const title = this.#$('code-title');
        title.textContent = view === 'csharp' ? 'C#' : 'Mermaid';
        title.classList.toggle('is-spare', both);
        this.#$('find-open').disabled = view === 'csharp';
        this.#showTabs();
    }

    #showWanted() {
        if (this.#wanted === null) return;
        const thing = this.#designer.thingAtText(this.#wanted);
        this.#wanted = null;
        this.#designer.selectQuietly(thing);
        this.#designer.reveal();
        this.#pointInCSharp();
    }

    // An empty drawing says how to add the first thing.
    #showFirst() {
        const { firsts } = this.#designer;
        this.#isBlank = firsts.length > 0;
        if (!firsts.length) return;
        this.#showEmpty('Nothing is here yet. Begin with:');
        this.#$('empty').append(h('div', { class: 'firsts' }, firsts.map(kind => h('button', { type: 'button', onclick: () => this.#designer.add(kind.id) }, shapePicture(kind.id, this.#model.type), kind.name))),
            ...this.#hasTemplates ? [h('button', { type: 'button', class: 'as-link', onclick: () => this.#gallery.open() }, 'Or another type, or a template')] : [],
            ...this.#has('code') && !this.readOnly ? [h('br'), h('button', { type: 'button', class: 'as-link', onclick: () => this.#writeFirst() }, 'Or write or paste Mermaid text')] : []);
    }

    // The code, with the cursor behind the first line.
    #writeFirst() {
        this.show('code');
        this.#code.select(this.value.length, 0);
    }

    #showEmpty(message) {
        const empty = this.#$('empty');
        empty.textContent = message;
        if (!this.#view.svg && !this.value.trim() && this.#hasTemplates) empty.append(h('br'), h('button', { type: 'button', class: 'main', onclick: () => this.#gallery.open() }, 'Open templates'));
        empty.hidden = false;
    }

    #showStatus(answer = null) {
        const type = answer?.type ?? '', name = this.#typeNames.get(type) ?? type, status = this.#$('status');
        status.replaceChildren();
        this.#$('diagram-type').textContent = name || 'Diagram';
        if (!answer) return;
        if (!answer.svg) { status.append(this.#view.svg ? 'The last drawing, until the mistake is gone' : ''); return; }
        status.append(h('span', { class: 'status-type' }, name));
        if (this.#designs && this.#has('code') && !this.#designer.editable && !this.#designer.items) status.append(h('span', { class: 'status-hint' }, 'Here the mouse finds text: click a part to see it in the code. Change this type in the code.'));
        else status.append(h('span', { class: 'faint' }, `${answer.width} × ${answer.height}, ${answer.ms < 1 ? 'under 1' : Math.round(answer.ms)} ms`));
    }

    #showProblems(all) {
        this.#code.problems = all;
        const box = this.#$('problems'), errors = all.filter(p => p.severity === 'error').length, others = all.length - errors;
        if (box.hidden && errors) box.open = true;
        box.hidden = all.length === 0;
        box.classList.toggle('has-errors', errors > 0);
        for (const id of ['tab-code', 'code-toggle']) this.#$(id).classList.toggle('has-errors', errors > 0);
        const parts = [];
        if (errors) parts.push(errors === 1 ? '1 mistake' : `${errors} mistakes`);
        if (others) parts.push(others === 1 ? '1 remark' : `${others} remarks`);
        this.#$('problem-count').textContent = parts.join(', ');
        this.#$('problem-list').replaceChildren(...all.slice(0, maxShownProblems).map(problem => h('li', {}, h('button', { type: 'button', class: `problem is-${problem.severity}`, onclick: () => { this.#showTab('code'); this.#code.select(problem.start, problem.length); } },
            h('span', { class: 'place' }, `Line ${problem.line}`), h('span', {}, problem.message)))));
    }

    // Corrections come after the drawing, which nobody should wait for: each becomes a button at its message and in its line. Nothing is made without a press.
    async #findFixes(source, problems, mine) {
        let fixes;
        try { fixes = await this.engine.fixes(source, { urgency: Idle, key: this.#keys.fixes }); } catch { return; }
        if (mine !== this.#turn || this.value !== source || !fixes.length) return;
        const button = fix => h('button', { type: 'button', class: 'fix', title: 'Make this correction', onclick: () => this.#applyFix(source, fix) }, fix.title);
        this.#code.fixes = fixes.map(fix => ({ ...fix, button: () => button(fix) }));
        const rows = this.#$('problem-list').children;
        problems.slice(0, maxShownProblems).forEach((problem, i) => {
            const own = fixes.filter(fix => fix.code === problem.code && fix.start === problem.start);
            if (own.length) rows[i]?.append(h('div', { class: 'fixes', role: 'group', 'aria-label': `Corrections for line ${problem.line}` }, own.map(button)));
        });
    }

    #applyFix(source, { title, changes }) {
        if (this.value !== source || this.readOnly) return;
        let text = '', at = 0;
        for (const { start, length, text: put } of changes) {
            text += source.slice(at, start) + put;
            at = start + length;
        }
        const first = changes[0];
        // The other corrections are for the text as it was; the next drawing brings theirs.
        for (const row of this.#$('problem-list').querySelectorAll('.fixes')) row.remove();
        this.#code.replace(text + source.slice(at), { start: first.start + first.text.length, length: 0 });
        this.#code.reveal(first.start);
        this.#code.focus();
        void this.#draw();
        this.#shell.toast(`Done: ${title}`);
    }

    // ---- Changes by mouse ----

    // One after the other: each is made in the text that the one before left.
    #applyEdit(change, onSelect = () => { }, joined = false, of = null) {
        const run = async () => {
            if (this.readOnly) return { error: 'This diagram can only be read.' };
            for (let tries = 0; tries < 3; tries++) {
                const source = this.value;
                let answer;
                try {
                    const place = of && of.source !== source ? await this.#findAgain(change, of, source) : {};
                    if (!place) return { error: 'What this text was for has changed meanwhile, so it was not written.' };
                    answer = await this.engine.edit(source, { ...change, ...place });
                } catch (error) { return { error: `This change did not work: ${error.message}` }; }
                if (answer.error) return answer;
                if (this.value !== source) continue;
                onSelect(answer.select);
                this.#linking = true;
                this.#code.replace(answer.source, answer.select, joined);
                if (answer.select) this.#code.reveal(answer.select.start);
                this.#linking = false;
                await this.#draw();
                return answer;
            }
            return { error: 'The code changed meanwhile. Try again.' };
        };
        return this.#editing = this.#editing.then(run, run);
    }

    // Many ids and the numbers of links only say which one of its kind a thing is: after an undo the same id can be its neighbour's. So the thing is looked for
    // at its place in the text. Null when that place is gone.
    async #findAgain(change, { thing, source: old }, source) {
        const isLink = change.op === 'linkLabel', model = await this.engine.model(source, { urgency: Urgent });
        if (!isLink && !model.items) return {};
        const { start, length, text } = difference(old, source), from = thing.span.start, to = from + thing.span.length;
        // What changed is within the thing, or beside it.
        if (start < from ? start + length > from : start < to && start + length > to) return null;
        const at = start < from ? from + text.length - length : from;
        const found = (isLink ? model.links : model.elements).find(other => other.span.start === at && other.kind === thing.kind);
        return found ? isLink ? { index: found.index } : { id: found.id } : null;
    }

    // The drawing that a change would make, for a drag that is still going on.
    async #attempt(change) {
        const edit = await this.engine.edit(this.value, change);
        if (edit.error) return null;
        const answer = await this.engine.render(edit.source, this.#screen, { urgency: Urgent });
        return answer.svg ? { ...answer, svg: readSvg(answer.svg) } : null;
    }

    async #useTemplate(entry) {
        try {
            this.#replaceAll('template', { title: entry.title, type: entry.type, value: await this.#gallery.template(entry.file) });
        } catch (error) {
            this.#shell.toast(error.message, true);
        }
    }

    #useOpened(found) {
        this.#replaceAll('open', found);
        this.#shell.say(`${found.name} is open.`);
    }

    /**
     * What a paste means: a diagram, the link or the picture of one is opened, and other text goes into the code as ever. The editor does it by
     * itself while the focus is in it; a page that is nothing but the editor passes the pastes on that nobody else takes, as with `handleKey`.
     */
    handlePaste(event) {
        const root = this.shadowRoot, [target] = event.composedPath(), isInCode = target === this.#$('source');
        if (event.defaultPrevented || !this.#opens || root.querySelector('dialog[open]') || !isInCode && target.matches?.('input, textarea, [contenteditable]')) return;
        const text = event.clipboardData?.getData('text/plain') ?? '';
        if (this.#isDiagramPaste(text, isInCode)) {
            event.preventDefault();
            this.#opener.text(text);
            return;
        }
        // A link of Mermaid Live, a picture and the markup of one are no Mermaid: pasted alone, they mean their diagram.
        const pictures = isLiveLink(text) ? [] : text ? isSvg(text) ? [new File([text], 'Pasted picture.svg')] : [] : [...event.clipboardData?.files ?? []];
        if (!isLiveLink(text) && !pictures.length) return;
        event.preventDefault();
        void (pictures.length ? this.#opener.files(pictures) : this.#opener.link(text));
    }

    // Text pasted on the drawing is a diagram to open. In the code it is text as ever, but for two: a whole diagram where there is only the
    // first line of one, and a whole Markdown block in place of all the code.
    #isDiagramPaste(text, isInCode) {
        if (!text.trim() || isLiveLink(text) || isSvg(text)) return false;
        if (!isInCode) return true;
        const { start, end } = this.#code.selection, isAll = end - start === this.value.length || !this.value.trim();
        return isAll && /^\s*(?:`{3,}|~{3,}|:{3,})/.test(text) && markdownDiagrams(text).length > 0 ||
            this.#isBlank && this.#drawn?.source === this.value && end === this.value.length && isMermaid(text);
    }

    // The page may take another diagram itself; else it takes the place of the one that is here.
    #replaceAll(name, detail) {
        if (this.dispatchEvent(new CustomEvent(name, { cancelable: true, detail }))) {
            // One step to undo, and drawn from the start like any new diagram.
            this.#view.clear();
            this.#code.replace(lines(detail.value), { start: 0, length: 0 });
            this.#draw();
        }
        this.#$('stage').focus({ preventScroll: true });
    }

    // Only files: a word that is dragged within the code goes where it went before.
    #listenDrop(root) {
        const cover = this.#$('drop-here'), carries = event => this.#opens && event.dataTransfer?.types.includes('Files') && !root.querySelector('dialog[open]');
        const over = event => {
            if (!carries(event)) return;
            event.preventDefault();
            event.dataTransfer.dropEffect = 'copy';
            cover.hidden = false;
        };
        this.addEventListener('dragenter', over);
        this.addEventListener('dragover', over);
        this.addEventListener('dragleave', event => { if (!event.relatedTarget || !this.contains(event.relatedTarget)) cover.hidden = true; });
        this.addEventListener('drop', event => {
            cover.hidden = true;
            if (!carries(event)) return;
            event.preventDefault();
            void this.#opener.files(event.dataTransfer.files);
        });
    }

    // ---- Theme, layout, direction, and the list of all settings ----

    // Both the bar and the list offer what C# says the type has: asked once for a type, and after each change while the list is open.
    async #readSettings(source, type, force = this.#settings.isOpen) {
        if (!this.#designs || !force && type === this.#choicesOf) return;
        let settings;
        try { settings = await this.engine.settings(source, { urgency: Urgent, key: this.#keys.settings }); } catch { return; }
        if (this.value !== source) return;
        if (settings.length) {
            this.#choicesOf = type;
            this.#choices = new Map(settings.map(setting => [setting.key, setting]));
            this.#showStyle(this.#model);
        }
        this.#settings.show(settings, this.#typeNames.get(type) ?? type);
    }

    async #openSettings() {
        this.#closeStyle();
        this.#showTab('drawing');
        this.#settings.open();
        await this.#readSettings(this.value, this.#answer?.type ?? '', true);
    }

    // The C# side writes these; reading one plain key is enough to show it.
    #showStyle(model) {
        for (const select of this.shadowRoot.querySelectorAll('[data-config]')) {
            const key = select.dataset.config, setting = this.#choices.get(key);
            fillChoices(select, setting, model?.[key] ?? configured(this.value, key));
            select.disabled = !setting;
        }
        const direction = this.#$('direction'), turns = model?.editable && ['flowchart', 'class', 'state', 'er', 'swimlane'].includes(model.type);
        direction.disabled = !turns;
        direction.value = turns ? { TD: 'TB', '': 'TB' }[model.direction] ?? model.direction : 'TB';
    }

    async #restyle(change) {
        const answer = await this.#applyEdit(change);
        if (answer.error) { this.#shell.toast(answer.error, true); this.#showStyle(this.#model); }
    }

    #styleOutside = event => { const path = event.composedPath(); if (!path.includes(this.#$('style')) && !path.includes(this.#$('style-open'))) this.#closeStyle(); };
    #openStyle() {
        this.#$('style').classList.add('is-open');
        this.#$('style-open').setAttribute('aria-expanded', 'true');
        addEventListener('pointerdown', this.#styleOutside);
        this.#$('theme').focus();
    }
    #closeStyle() {
        this.#$('style').classList.remove('is-open');
        this.#$('style-open').setAttribute('aria-expanded', 'false');
        removeEventListener('pointerdown', this.#styleOutside);
    }

    // ---- What the reader does ----

    #listen(root) {
        const $ = this.#$, code = this.#code, designer = this.#designer, view = this.#view;
        const on = (id, name, does) => $(id).addEventListener(name, does);

        $('direction').replaceChildren(...directions.map(([value, name]) => new Option(name, value)));
        this.#showStyle(null);
        on('settings-open', 'click', () => { void this.#openSettings(); });
        // The button is in a group that a narrow editor shows only when asked.
        on('settings', 'close', () => { if (!this.#shell.focused?.offsetParent) (($('settings-open').offsetParent ? $('settings-open') : $('style-open')).focus()); });
        for (const select of root.querySelectorAll('[data-config]')) select.addEventListener('change', () => this.#restyle({ op: 'config', key: select.dataset.config, value: select.value || null }));
        on('direction', 'change', () => this.#restyle({ op: 'direction', direction: $('direction').value }));
        on('code-toggle', 'click', () => { this.#arrange({ 'no-code': !this.#isArranged('no-code') }); if (!this.#isArranged('no-code')) this.focus(); });
        on('view', 'click', () => this.#openView());
        on('style-open', 'click', () => { if ($('style').classList.contains('is-open')) this.#closeStyle(); else this.#openStyle(); });
        on('style', 'keydown', event => { if (event.key === 'Escape' && $('style').classList.contains('is-open')) { this.#closeStyle(); $('style-open').focus(); } });

        // Code and drawing point at each other.
        designer.addEventListener('select', ({ detail: thing }) => {
            this.#pointInCSharp();
            const span = thing?.range;
            code.focused = span?.length ? span : null;
            if (span?.length) {
                this.#linking = true;
                code.select(span.start, span.length, false);
                this.#linking = false;
            }
            this.#tell('elementselect', thing ? { ...designer.about(thing), start: span?.start ?? 0, length: span?.length ?? 0 } : { kind: null });
        });
        designer.addEventListener('hover', event => { code.focused = event.detail?.range ?? designer.selected?.range ?? null; });
        designer.addEventListener('show-code', ({ detail: { range } }) => {
            if (this.#has('code')) { this.#showTab('code'); code.select(range.start, range.length); }
        });
        code.addEventListener('move', () => {
            // Only when the drawing is of this very text are the places right.
            if (this.#linking || !this.#current || !code.hasFocus) return;
            designer.selectQuietly(designer.thingAtText(code.selection.start));
            this.#pointInCSharp();
        });
        code.addEventListener('change', ({ detail: reason }) => {
            const old = this.#value, value = this.#value = code.text;
            code.focused = null;
            this.#wanted = null;
            $('undo').disabled = !code.canUndo;
            $('redo').disabled = !code.canRedo;
            if (!$('find').hidden) this.#find(0, false);
            if (!this.#outside) {
                const { start, length, text } = difference(old, value);
                this.#tell('change', { value, start, length, text, from: placeOf(old, start), to: placeOf(old, start + length), isTyped: reason === 'type' });
                // The page may have answered with a text of its own.
                if (this.value !== value) return;
            }
            if (reason === 'replace') return;
            // A pause of a blink: a quick typist's half words are not drawn, and a slow drawing holds nothing up.
            this.#draw(reason === 'type' ? Math.min(400, Math.max(60, (this.#drawn?.ms ?? 0) * 1.5)) : 0);
        });

        on('undo', 'click', () => this.undo());
        on('redo', 'click', () => this.redo());
        on('templates', 'click', () => this.#gallery.open());
        on('open', 'click', () => this.#opener.ask());
        this.#listenDrop(root);
        root.addEventListener('paste', event => this.handlePaste(event), true);
        on('export', 'click', () => this.#openExport());
        on('share', 'click', () => this.#share.open($('share')));
        on('help', 'click', () => $('keys').showModal());
        root.addEventListener('keydown', event => this.handleKey(event));
        root.querySelector('slot[name=start]').addEventListener('slotchange', () => this.#showPanels());

        on('find-open', 'click', () => this.#openFind());
        on('find-close', 'click', () => this.#closeFind());
        on('find-text', 'input', () => this.#find());
        on('find-before', 'click', () => this.#find(-1));
        on('find', 'submit', event => { event.preventDefault(); this.#find(1); });
        on('find', 'keydown', event => {
            if (event.key === 'Escape') { event.preventDefault(); this.#closeFind(); }
            if (event.key === 'Enter' && event.shiftKey && event.target === $('find-text')) { event.preventDefault(); this.#find(-1); }
        });

        on('zoom-in', 'click', () => view.zoomTo(view.zoom * 1.25));
        on('zoom-out', 'click', () => view.zoomTo(view.zoom / 1.25));
        on('zoom-full', 'click', () => view.zoomTo(1));
        on('zoom-fit', 'click', () => view.fit());
        view.addEventListener('moved', () => { $('zoom-full').textContent = `${Math.round(view.zoom * 100)}%`; });

        const split = $('split'), work = $('work');
        on('split', 'pointerdown', event => { split.setPointerCapture(event.pointerId); event.preventDefault(); split.focus({ preventScroll: true }); });
        on('split', 'pointermove', event => {
            if (!split.hasPointerCapture(event.pointerId)) return;
            const box = work.getBoundingClientRect(), x = (event.clientX - box.left) / box.width * 100;
            this.#setSplit(this.#isArranged('code-below') ? (box.bottom - event.clientY) / box.height * 100 : this.#isArranged('code-right') ? 100 - x : x);
        });
        on('split', 'dblclick', () => this.#setSplit(defaultCodeWidth));
        on('split', 'keydown', event => {
            const step = this.#isArranged('code-below') ? { ArrowUp: 2, ArrowDown: -2 }[event.key] : { ArrowLeft: -2, ArrowRight: 2 }[event.key] * (this.#isArranged('code-right') ? -1 : 1);
            if (step) { event.preventDefault(); this.#setSplit(this.codeWidth + step); }
        });

        this.#dockable($('code-pane'), '.pane-head', event => {
            const box = work.getBoundingClientRect(), x = (event.clientX - box.left) / box.width, y = (event.clientY - box.top) / box.height, part = this.codeWidth / 100;
            if (y > 0.66 && y - 0.5 > Math.abs(x - 0.5)) return [codeAt('code-below'), { left: box.left, top: box.top + box.height * (1 - part), width: box.width, height: box.height * part }];
            return [codeAt(x > 0.5 ? 'code-right' : 'code-left'), { left: x > 0.5 ? box.left + box.width * (1 - part) : box.left, top: box.top, width: box.width * part, height: box.height }];
        });
        for (const [area, isShapes] of [[root.querySelector('.side'), false], [$('palette'), true]]) this.#dockable(area, '.palette-title, .diagram-panel > strong, .details-head', event => {
            const box = $('drawing-pane').getBoundingClientRect(), isRight = event.clientX > box.left + box.width / 2, { width, height } = area.getBoundingClientRect();
            return [{ swapped: isRight === isShapes }, { left: isRight ? box.right - width : box.left, top: box.top, width, height }];
        });

        for (const node of $('code-views').children) node.addEventListener('click', () => this.#setCodeView(node.dataset.view));
        for (const tab of ['code', 'csharp', 'drawing']) {
            on(`tab-${tab}`, 'click', () => this.#showTab(tab));
            on(`tab-${tab}`, 'keydown', event => {
                const step = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
                if (!step) return;
                const shown = ['code', 'csharp', 'drawing'].filter(name => !$(`tab-${name}`).hidden), next = shown[(shown.indexOf(tab) + step + shown.length) % shown.length];
                this.#showTab(next);
                $(`tab-${next}`).focus();
            });
        }

        let beside = null;
        new ResizeObserver(() => {
            if (beside === this.#shell.beside) return;
            beside = this.#shell.beside;
            this.#placeStyle();
            designer.resize();
        }).observe(this);
    }

    #setSplit(percent, tell = true) {
        percent = Math.min(75, Math.max(20, percent));
        this.#$('work').style.setProperty('--code-width', `${percent}%`);
        this.#$('split').setAttribute('aria-valuenow', String(Math.round(percent)));
        if (tell) this.#tell('codewidth', { codeWidth: percent });
    }

    // `code` and `csharp` share the code's place; with both of them in it there is nothing to change.
    #showTab(name) {
        if (name !== 'drawing') this.#arrange({ 'no-code': false });
        this.#$('work').dataset.tab = name === 'drawing' ? 'drawing' : 'code';
        if (name === 'code' && this.codeView === 'csharp') this.#setCodeView('mermaid');
        else if (name === 'csharp' && this.codeView === 'mermaid') this.#setCodeView('csharp');
        this.#showTabs();
    }

    #showTabs() {
        const place = this.#$('work').dataset.tab, now = place === 'drawing' ? place : this.codeView === 'csharp' ? 'csharp' : 'code';
        for (const tab of ['code', 'csharp', 'drawing']) {
            this.#$(`tab-${tab}`).setAttribute('aria-selected', String(tab === now));
            this.#$(`tab-${tab}`).tabIndex = tab === now ? 0 : -1;
        }
    }

    async #openExport() {
        // What was typed last may still wait to be drawn.
        if (this.#drawn?.source !== this.value) await this.#draw();
        this.#exporting.open();
    }

    // ---- Find ----

    #find(step = 0, jump = true) {
        const word = this.#$('find-text').value.toLowerCase(), text = this.value.toLowerCase(), found = this.#found = [];
        if (word) for (let at = text.indexOf(word); at >= 0 && found.length < 5000; at = text.indexOf(word, at + word.length)) found.push(at);
        if (step === 0) this.#foundAt = Math.max(0, found.findIndex(at => at >= this.#code.selection.start));
        else this.#foundAt = (this.#foundAt + step + found.length) % (found.length || 1);
        this.#$('find-count').textContent = word ? found.length ? `${this.#foundAt + 1} of ${found.length}` : 'Nothing found' : '';
        this.#code.marks = found.map((start, i) => ({ start, length: word.length, here: i === this.#foundAt }));
        if (jump && found.length) this.#code.select(found[this.#foundAt], word.length, false);
    }
    #openFind() {
        this.#showTab('code');
        const { start, end } = this.#code.selection, field = this.#$('find-text');
        if (end > start && end - start < 80 && !this.value.slice(start, end).includes('\n')) field.value = this.value.slice(start, end);
        this.#$('find').hidden = false;
        field.focus();
        field.select();
        this.#find(0, false);
    }
    #closeFind() {
        this.#$('find').hidden = true;
        this.#code.marks = [];
        this.#code.focus();
    }

    // ---- The list of keys ----

    #showKeys() {
        const control = /Mac|iP/.test(navigator.platform) ? '⌘' : 'Ctrl', code = this.#has('code'), undo = !this.noUndo && !this.readOnly;
        const shortcuts = [
            ['Everywhere', [this.#hasTemplates && [`${control} K`, 'Templates'], this.#has('export') && [`${control} E`, 'Export'], this.#link && this.copyLinkShortcut && [`${control} S`, 'Copy a link'], code && [`${control} F`, 'Find in the code'],
                undo && [`${control} Z`, 'Undo'], undo && [`${control} Shift Z`, 'Redo'], this.#hasCode && ['F6', 'Between code and drawing'], ['?', 'This list, in the drawing']]],
            ['Code', code && !this.readOnly && [['Tab', 'Indent'], ['Shift Tab', 'Less indent'], [`${control} /`, 'Comment on or off'], ['Ctrl Space', 'Suggestions, then ↓'], ['F2', 'Rename the id at the caret everywhere'], [`${control} .`, 'Correct the mistake in this line'], ['Esc, then Tab', 'Leave the code']]],
            ['Drawing', [['Arrows', 'Next element that way'], ...this.#designs ? [['Enter', 'Rename'], ['Tab', 'Add a connected element, or one behind'], ['N', 'Add an element'], ['C', 'Connect to…'], ['V, then arrows', 'Change a value, such as the end of a bar'], ['Alt ↑  Alt ↓', 'Move a line of a chart, tree or plan'], ['Shift F10', 'Tools of the selection'], ['Delete', 'Delete']] : [],
                ['Esc', 'Let go'], ['Shift arrows', 'Move the drawing'], ['+  -', 'Zoom'], ['0  1', 'Full size, fit']]],
        ];
        this.#$('keys-list').replaceChildren(...shortcuts.filter(([, rows]) => rows).map(([title, rows]) => h('section', {}, h('h3', {}, title), h('dl', {}, rows.filter(Boolean).map(([keys, what]) => h('div', {}, h('dt', {}, h('kbd', {}, keys)), h('dd', {}, what)))))));
    }
}

if (!customElements.get('diagramma-editor')) customElements.define('diagramma-editor', DiagrammaEditor);
