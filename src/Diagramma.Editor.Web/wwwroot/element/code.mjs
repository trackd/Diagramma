// The code pane: a textarea that people type in, and behind it the same text with colours. Only the lines in view are written, so a long
// source stays quick. The pane keeps its own undo list, because a change by mouse has to be one step in it too.
import { nextState, tokens } from './highlight.mjs';
import { Suggestions } from './suggest.mjs';

const indent = '  ';
const maxUndoLength = 20_000_000;

export class CodePane extends EventTarget {
    #area; #ink; #gutter; #lines = ['']; #starts = [0]; #states = ['top']; #problems = []; #marks = []; #lineHeight = 20;
    #ownUndo = true; #undo = []; #redo = []; #last = null; #lastKind = ''; #lastTime = 0; #composing = false; #focused = null; #tip; #fixes = []; #fixBox; #suggestions;

    constructor(root, say = () => { }) {
        super();
        this.#area = root.querySelector('textarea');
        this.#ink = root.querySelector('.ink-lines');
        this.#gutter = root.querySelector('.gutter-lines');
        this.#tip = root.querySelector('.code-tip');
        this.#fixBox = root.querySelector('.code-fixes');
        // A press on a button leaves the caret where it is.
        this.#fixBox.addEventListener('mousedown', event => event.preventDefault());
        this.#fixBox.addEventListener('keydown', event => { if (event.key === 'Escape') { event.stopPropagation(); this.focus(); } });
        this.#fixBox.addEventListener('focusout', () => requestAnimationFrame(() => this.#draw()));
        const area = this.#area;
        this.#suggestions = new Suggestions(area, root.querySelector('.suggestions'), {
            placeOf: offset => this.placeOf(offset), say,
            take: (start, text, again) => {
                this.#remember();
                area.setRangeText(text, start, area.selectionStart, 'end');
                this.#typed('suggestion');
                this.reveal(area.selectionStart);
                if (again) void this.#suggestions.ask(false);
            },
        });
        this.#last = { text: area.value, start: 0, end: 0 };
        area.addEventListener('beforeinput', event => {
            if (event.inputType === 'historyUndo') { event.preventDefault(); this.undo(); }
            else if (event.inputType === 'historyRedo') { event.preventDefault(); this.redo(); }
            else if (!this.#composing) this.#remember();
        });
        area.addEventListener('compositionstart', () => { this.#remember(); this.#before = this.#last; this.#composing = true; });
        area.addEventListener('compositionend', () => { this.#composing = false; this.#last = this.#before ?? this.#last; this.#typed('composition'); this.#suggestions.typed(); });
        area.addEventListener('input', event => {
            this.#typed(event.inputType);
            if (this.#composing) return;
            if (event.inputType === 'insertText' || event.inputType?.startsWith('deleteContent') && this.#suggestions.isOpen) this.#suggestions.typed();
            else this.#suggestions.close();
        });
        area.addEventListener('scroll', () => { this.#draw(); this.#suggestions.scrolled(); }, { passive: true });
        area.addEventListener('keydown', event => this.#key(event));
        area.addEventListener('mousemove', event => this.#hover(event));
        area.addEventListener('mouseleave', () => { this.#tip.hidden = true; });
        // Newer browsers tell the field itself; the editor passes on what the document hears.
        area.addEventListener('selectionchange', () => this.selectionChanged());
        new ResizeObserver(() => this.#draw()).observe(area);
        this.#read();
    }

    get hasFocus() { return this.#area.getRootNode().activeElement === this.#area; }
    selectionChanged() { if (this.hasFocus) this.#moved(); }

    set readOnly(value) { this.#area.readOnly = value; }
    /** Off for a page that has the source in an editor of its own, with its own undo. */
    set ownUndo(value) {
        this.#ownUndo = value;
        if (!value) this.#undo = this.#redo = [];
    }

    get text() { return this.#area.value; }
    get selection() { return { start: this.#area.selectionStart, end: this.#area.selectionEnd }; }
    get canUndo() { return this.#undo.length > 0; }
    get canRedo() { return this.#redo.length > 0; }
    focus() { this.#area.focus({ preventScroll: true }); }

    /** Another diagram: a new undo list. */
    load(text) {
        this.#undo = [];
        this.#redo = [];
        this.#area.value = text;
        this.#area.setSelectionRange(0, 0);
        this.#area.scrollTo(0, 0);
        this.#keep('load');
        this.#read();
        this.#tell('load');
    }

    /** One change from outside, such as a designer's edit: one step to undo, or a part of the step before when `joined`. */
    replace(text, select = null, joined = false) {
        if (text === this.text) return;
        if (!joined) this.#push(this.#now());
        const top = this.#area.scrollTop, left = this.#area.scrollLeft;
        this.#area.value = text;
        if (select) this.#area.setSelectionRange(select.start, select.start + select.length);
        this.#area.scrollTo(left, top);
        this.#keep('replace');
        this.#read();
        this.#tell('replace');
    }

    undo() { this.#step(this.#undo, this.#redo); }
    redo() { this.#step(this.#redo, this.#undo); }

    #step(from, to) {
        if (!from.length) return;
        to.push(this.#now());
        const state = from.pop();
        this.#area.value = state.text;
        this.#area.setSelectionRange(state.start, state.end);
        this.#keep('step');
        this.#read();
        this.reveal(state.start);
        this.#tell('undo');
    }

    #now() { return { text: this.#area.value, start: this.#area.selectionStart, end: this.#area.selectionEnd }; }
    #keep(kind) { this.#suggestions.close(); this.#last = this.#now(); this.#lastKind = kind; this.#lastTime = performance.now(); }
    #remember() { this.#last = this.#now(); }

    #push(state) {
        if (!this.#ownUndo) return;
        this.#undo.push(state);
        this.#redo = [];
        let length = 0;
        for (let i = this.#undo.length - 1; i >= 0; i--) {
            length += this.#undo[i].text.length;
            if (length > maxUndoLength || this.#undo.length - i > 1000) { this.#undo.splice(0, i + 1); break; }
        }
    }

    // Letters typed in one go are one step; a pause, a new line, or another kind of change starts the next.
    #typed(kind) {
        if (this.#composing) { this.#read(); return; }
        // A browser may tell of one long insertion several times.
        if (this.#last.text === this.#area.value) return;
        const now = performance.now();
        const grouped = kind === this.#lastKind && (kind === 'insertText' || kind.startsWith('deleteContent')) && now - this.#lastTime < 900;
        if (!grouped) this.#push(this.#last);
        else this.#redo = [];
        // A paste, or a tool that writes for the person, is a step of its own.
        this.#lastKind = Math.abs(this.#area.value.length - this.#last.text.length) > 2 ? '' : kind;
        this.#lastTime = now;
        this.#last = this.#now();
        this.#read();
        this.#tell('type');
    }

    #tell(reason) { this.dispatchEvent(new CustomEvent('change', { detail: reason })); }
    #moved() { this.#suggestions.moved(); this.#draw(); this.dispatchEvent(new CustomEvent('move')); }

    #key(event) {
        const area = this.#area;
        const command = event.ctrlKey || event.metaKey;
        if (area.readOnly) return;
        if (this.#suggestions.key(event)) return;
        if (event.ctrlKey && event.key === ' ') {
            event.preventDefault();
            void this.#suggestions.ask(true);
        } else if (event.key === 'F2' && !command && !event.altKey && !event.shiftKey) {
            event.preventDefault();
            this.dispatchEvent(new CustomEvent('rename'));
        } else if (command && !event.altKey && !this.#ownUndo && ['z', 'y'].includes(event.key.toLowerCase())) {
            // The page's undo: the key goes on to it.
        } else if (command && !event.altKey && event.key.toLowerCase() === 'z') {
            event.preventDefault();
            if (event.shiftKey) this.redo(); else this.undo();
        } else if (command && !event.altKey && event.key.toLowerCase() === 'y') {
            event.preventDefault();
            this.redo();
        } else if (command && event.key === '.' && !this.#fixBox.hidden) {
            event.preventDefault();
            this.#fixBox.firstElementChild.focus();
        } else if (command && event.key === '/') {
            event.preventDefault();
            this.#eachLine(lines => lines.every(line => !line.trim() || /^\s*%%/.test(line))
                ? lines.map(line => line.replace(/^(\s*)%% ?/, '$1'))
                : lines.map(line => line.trim() ? line.replace(/^(\s*)/, '$1%% ') : line));
        } else if (event.key === 'Escape') {
            // The next Tab leaves the pane, for people who can't use a mouse.
            this.#leaving = true;
        } else if (event.key === 'Tab' && !command && !event.altKey && !this.#leaving) {
            event.preventDefault();
            const several = this.text.slice(area.selectionStart, area.selectionEnd).includes('\n');
            if (event.shiftKey) this.#eachLine(lines => lines.map(line => line.replace(/^(?: {1,2}|\t)/, '')));
            else if (several) this.#eachLine(lines => lines.map(line => line ? indent + line : line));
            else this.#insert(indent);
        } else if (event.key === 'Enter' && !command && !event.isComposing) {
            const line = this.text.slice(this.text.lastIndexOf('\n', area.selectionStart - 1) + 1, area.selectionStart);
            const space = /^[ \t]*/.exec(line)[0];
            const opens = /^\s*(?:subgraph|loop|alt|else|opt|par|and|critical|option|box|section|systemBoundary)\b|\{\s*$/.test(line);
            event.preventDefault();
            this.#insert('\n' + space + (opens ? indent : ''));
        } else if (event.key !== 'Shift') {
            this.#leaving = false;
        }
    }
    #leaving = false;
    #before = null;

    #insert(text) {
        this.#suggestions.close();
        this.#remember();
        this.#area.setRangeText(text, this.#area.selectionStart, this.#area.selectionEnd, 'end');
        this.#typed(text === indent ? 'tab' : 'newline');
        this.reveal(this.#area.selectionStart);
    }

    #eachLine(change) {
        const { start, end } = this.selection;
        const from = this.text.lastIndexOf('\n', start - 1) + 1;
        let to = this.text.indexOf('\n', Math.max(from, end > start && this.text[end - 1] === '\n' ? end - 1 : end));
        if (to < 0) to = this.text.length;
        const old = this.text.slice(from, to);
        const written = change(old.split('\n')).join('\n');
        if (written === old) return;
        this.#remember();
        this.#suggestions.close();
        this.#area.setRangeText(written, from, to, 'preserve');
        if (end > start) this.#area.setSelectionRange(from, from + written.length);
        this.#typed('lines');
    }

    #read() {
        const lines = this.text.split('\n');
        this.#lines = lines;
        this.#starts = new Array(lines.length);
        this.#states = new Array(lines.length);
        let at = 0, state = 'top';
        for (let i = 0; i < lines.length; i++) {
            this.#starts[i] = at;
            this.#states[i] = state;
            at += lines[i].length + 1;
            if (state !== 'body') state = nextState(state, lines[i]);
        }
        this.#problems = [];
        this.#fixes = [];
        this.#marks = [];
        this.#draw();
    }

    lineOf(offset) {
        let low = 0, high = this.#starts.length - 1;
        while (low < high) {
            const middle = (low + high + 1) >> 1;
            if (this.#starts[middle] <= offset) low = middle; else high = middle - 1;
        }
        return low;
    }

    set problems(all) { this.#problems = all; this.#fixes = []; this.#draw(); }
    /** The corrections of the text as it is, each with its `button()`; they show while the caret is in the line of the mistake. */
    set fixes(all) { this.#fixes = all; this.#draw(); }
    /** What may stand at a place of a text: `complete` of the engine. */
    set suggest(find) { this.#suggestions.find = find; }
    /** What the find box found. */
    set marks(all) { this.#marks = all; this.#draw(); }
    /** The part of the text that belongs to what is selected or under the pointer in the drawing. */
    set focused(range) { this.#focused = range; this.#draw(); }

    select(start, length, focus = true) {
        this.#area.setSelectionRange(start, start + length);
        this.reveal(start);
        if (focus) this.focus();
    }

    reveal(offset) {
        const line = this.lineOf(offset), y = line * this.#lineHeight, area = this.#area;
        if (y < area.scrollTop + this.#lineHeight || y > area.scrollTop + area.clientHeight - 3 * this.#lineHeight)
            area.scrollTop = Math.max(0, y - area.clientHeight / 3);
        requestAnimationFrame(() => {
            const row = this.#ink.querySelector(`[data-line="${line}"]`);
            if (!row) return;
            const range = document.createRange();
            const [node, at] = place(row, offset - this.#starts[line]);
            range.setStart(node, at);
            const x = range.getBoundingClientRect().left - row.getBoundingClientRect().left;
            if (x < area.scrollLeft || x > area.scrollLeft + area.clientWidth - 60) area.scrollLeft = Math.max(0, x - area.clientWidth / 3);
        });
        this.#draw();
    }

    /** The place of a letter of a line in view, in pixels from the corner of the pane. */
    placeOf(offset) {
        const line = this.lineOf(offset), pane = this.#fixBox.parentElement.getBoundingClientRect(), row = this.#ink.querySelector(`[data-line="${line}"]`);
        const top = 8 + line * this.#lineHeight - this.#area.scrollTop;
        if (!row) return { left: 0, top, bottom: top + this.#lineHeight };
        const range = document.createRange();
        range.setStart(...place(row, offset - this.#starts[line]));
        return { left: range.getBoundingClientRect().left - pane.left, top, bottom: top + this.#lineHeight };
    }

    #draw() {
        const area = this.#area, height = this.#lineHeight;
        const first = Math.max(0, Math.floor(area.scrollTop / height) - 5);
        const last = Math.min(this.#lines.length, Math.ceil((area.scrollTop + area.clientHeight) / height) + 5);
        const ink = [], numbers = [];
        const caret = this.hasFocus ? this.lineOf(area.selectionStart) : -1;
        const worst = new Map();
        for (const problem of this.#problems) {
            const line = this.lineOf(problem.start);
            if (worst.get(line) !== 'error') worst.set(line, problem.severity);
        }
        for (let i = first; i < last; i++) {
            const row = document.createElement('div');
            row.className = i === caret ? 'row here' : 'row';
            row.dataset.line = i;
            row.style.top = `${i * height}px`;
            this.#fill(row, i);
            ink.push(row);
            const number = document.createElement('div');
            number.className = `row${worst.has(i) ? ` has-${worst.get(i)}` : ''}${i === caret ? ' here' : ''}`;
            number.style.top = row.style.top;
            number.textContent = i + 1;
            numbers.push(number);
        }
        this.#ink.replaceChildren(...ink);
        this.#showFixes(caret);
        this.#gutter.replaceChildren(...numbers);
        this.#ink.style.transform = `translate(${-area.scrollLeft}px, ${-area.scrollTop}px)`;
        this.#gutter.style.transform = `translateY(${-area.scrollTop}px)`;
        this.#gutter.parentElement.style.width = `${Math.max(2, String(this.#lines.length).length) + 2.5}ch`;
    }

    // At the right end of the caret's line, or under it where the text would lie below.
    #showFixes(caret) {
        const box = this.#fixBox, isIn = box.contains(box.getRootNode().activeElement);
        // Somebody is on a button: the caret's line is still the same.
        if (isIn && this.#fixes.length) return;
        const here = caret < 0 || this.#area.readOnly ? [] : this.#fixes.filter(fix => this.lineOf(fix.start) === caret);
        box.hidden = here.length === 0;
        if (box.hidden) { box.replaceChildren(); return; }
        const shown = here.slice(0, 3);
        if (shown.length !== box.childElementCount || shown.some((fix, i) => box.children[i].fix !== fix))
            box.replaceChildren(...shown.map(fix => Object.assign(fix.button(), { fix })));
        const area = this.#area, pane = box.parentElement;
        const top = 8 + caret * this.#lineHeight - area.scrollTop, isTight = pane.clientWidth - box.offsetWidth - 24 < 60 + this.#widthOf(caret);
        const below = top + this.#lineHeight;
        box.style.top = `${!isTight ? top - 2 : below + box.offsetHeight + 4 > pane.clientHeight ? top - box.offsetHeight - 2 : below + 2}px`;
    }

    #widthOf(line) {
        const row = this.#ink.querySelector(`[data-line="${line}"]`);
        if (!row) return 0;
        const range = document.createRange();
        range.selectNodeContents(row);
        return range.getBoundingClientRect().width;
    }

    // Cuts the line at every border of a colour, a mistake, a mark or the focus, so that they can lie over each other.
    #fill(row, index) {
        const line = this.#lines[index], start = this.#starts[index], end = start + line.length;
        const layers = tokens(line, this.#states[index]).map(([a, b, kind]) => [a, b, `t-${kind}`]);
        const add = (range, name) => {
            if (range.start > end || range.start + range.length < start) return;
            const a = Math.max(0, range.start - start), b = Math.min(line.length, range.start + range.length - start);
            if (b > a) layers.push([a, b, name]);
            else if (range.start >= start && range.length === 0 || a === line.length && range.start >= start) layers.push([Math.max(0, line.length - 1), line.length, name]);
        };
        if (this.#focused) {
            const { start: from, length } = this.#focused;
            if (from < end && from + length > start) add(this.#focused, 'is-focus');
        }
        for (const problem of this.#problems) add(problem, `is-${problem.severity}`);
        for (const mark of this.#marks) if (mark.start <= end && mark.start + mark.length >= start) add(mark, mark.here ? 'is-found here' : 'is-found');
        if (layers.length === 0) { row.textContent = line; return; }
        const cuts = [...new Set([0, line.length, ...layers.flatMap(([a, b]) => [a, b])])].sort((a, b) => a - b);
        for (let i = 0; i + 1 < cuts.length; i++) {
            const names = layers.filter(([a, b]) => a <= cuts[i] && b >= cuts[i + 1]).map(layer => layer[2]);
            const piece = line.slice(cuts[i], cuts[i + 1]);
            if (names.length === 0) { row.append(piece); continue; }
            const span = document.createElement('span');
            span.className = names.join(' ');
            span.textContent = piece;
            row.append(span);
        }
    }

    #hover(event) {
        const tip = this.#tip;
        const mark = [...this.#ink.querySelectorAll('.is-error, .is-warning, .is-info')].find(item => {
            const box = item.getBoundingClientRect();
            return event.clientX >= box.left - 3 && event.clientX <= box.right + 3 && event.clientY >= box.top && event.clientY <= box.bottom;
        });
        if (!mark) { tip.hidden = true; return; }
        const line = Number(mark.parentElement.dataset.line);
        const near = this.#problems.filter(p => this.lineOf(p.start) <= line && this.lineOf(p.start + Math.max(0, p.length - 1)) >= line);
        tip.textContent = [...new Set(near.map(p => p.message))].join('\n');
        tip.hidden = false;
        const box = mark.getBoundingClientRect(), pane = tip.parentElement.getBoundingClientRect();
        tip.style.left = `${Math.max(4, Math.min(box.left - pane.left, pane.width - tip.offsetWidth - 8))}px`;
        const below = box.bottom - pane.top + 4;
        tip.style.top = `${below + tip.offsetHeight > pane.height ? box.top - pane.top - tip.offsetHeight - 4 : below}px`;
    }
}

function place(row, offset) {
    const walk = document.createTreeWalker(row, NodeFilter.SHOW_TEXT);
    let node = walk.nextNode();
    while (node && offset > node.length) {
        offset -= node.length;
        node = walk.nextNode();
    }
    return node ? [node, offset] : [row, 0];
}
