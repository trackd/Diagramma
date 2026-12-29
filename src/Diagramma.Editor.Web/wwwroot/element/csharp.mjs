// The C# view: the program that builds the diagram, made anew from every drawing while somebody can see it. It is read only: C# is not read back.
import { h } from './dom.mjs';
import { csharp } from './highlight.mjs';

// Beyond this many characters colours cost more than they help.
const mostColoured = 200_000;
const lineHeight = 20, headRoom = 10;

export class CSharpPane {
    #shell; #ask; #pane; #paper; #ink; #numbers; #marks; #notes; #message; #buttons; #source = null; #code = ''; #lines = []; #near = null; #told = 0; #open = null;

    /** `ask()` is called when the pane comes into view and has not the C# of the source as it is. */
    constructor(shell, ask, name) {
        this.#shell = shell;
        this.#ask = ask;
        this.#pane = shell.$('csharp');
        this.#paper = shell.$('csharp-code');
        this.#ink = this.#paper.querySelector('code');
        this.#numbers = this.#paper.querySelector('.csharp-numbers');
        this.#marks = this.#paper.querySelector('.csharp-marks');
        this.#notes = shell.$('csharp-notes');
        this.#message = shell.$('csharp-message');
        this.#buttons = [shell.$('csharp-copy'), shell.$('csharp-save'), shell.$('csharp-open')];
        this.#buttons[0].addEventListener('click', () => shell.copy(this.#code, 'C# copied'));
        this.#buttons[1].addEventListener('click', () => shell.save(`${name()}.cs`, this.#code, 'text/plain'));
        this.#buttons[2].addEventListener('click', () => this.#open?.(this.#code));
        new ResizeObserver(() => { if (this.isVisible) this.#ask(); }).observe(this.#pane);
    }

    get isVisible() { return this.#pane.getClientRects().length > 0; }
    /** The source that the shown C# is of. */
    get source() { return this.#source; }
    get code() { return this.#code; }
    /** What opens the program in an editor of the page's own, or null. */
    get open() { return this.#open; }
    set open(value) { this.#open = value; this.#buttons[2].hidden = !value; }
    focus() { this.#paper.focus({ preventScroll: true }); }

    show(source, { code = '', notes = [] }) {
        this.#source = source;
        this.#say('');
        if (code !== this.#code) {
            this.#code = code;
            this.#lines = code.trimEnd().split('\n');
            // The reader stays where he was: only what is in the paper changes.
            this.#ink.replaceChildren(code.length > mostColoured ? code : csharp(code));
            this.#numbers.textContent = this.#lines.map((_, i) => i + 1).join('\n');
        }
        const raw = this.#raw();
        this.#notes.hidden = !notes.length;
        // A few are read at once; a long list opens when the reader wants it.
        if (notes.length !== this.#told) this.#notes.open = notes.length < 4;
        this.#told = notes.length;
        this.#notes.querySelector('summary').textContent = raw.length ? `${raw.length === 1 ? 'A part stays' : 'Some parts stay'} raw Mermaid text, marked below` : 'What to know about this C#';
        this.#notes.querySelector('ul').replaceChildren(...notes.map(note => h('li', {}, note)));
        for (const button of this.#buttons) button.disabled = !code;
        this.#mark(raw);
    }

    /** Nothing to show, or C# of an older source. */
    pause(message) {
        this.#source = null;
        this.#say(this.#code ? 'The C# from before the mistake. It follows again when the mistake is gone.' : message);
    }

    clear(message) {
        this.show(null, {});
        this.#say(message);
    }

    #say(text) {
        this.#message.textContent = text;
        this.#message.hidden = !text;
        this.#paper.classList.toggle('is-stale', !!text);
    }

    /** Marks the line that adds a thing, found by the texts in quotes that name it, and brings it into view. */
    point(names) {
        this.#near = names;
        this.#mark(this.#raw());
        const here = this.#marks.querySelector('.is-here');
        if (!here || !this.isVisible) return;
        const top = here.offsetTop, { scrollTop, clientHeight } = this.#paper;
        if (top < scrollTop + lineHeight || top > scrollTop + clientHeight - 2 * lineHeight) this.#paper.scrollTop = Math.max(0, top - clientHeight / 3);
    }

    // Each call of Raw, with the lines of its text.
    #raw() {
        const found = [], call = /\.Raw\(\s*("""[\s\S]*?"""|"(?:[^"\\]|\\.)*")/g;
        for (const match of this.#code.matchAll(call)) {
            const from = this.#lineAt(match.index);
            found.push([from, this.#lineAt(match.index + match[0].length) - from + 1]);
        }
        return found;
    }

    #lineAt(offset) {
        let line = 0;
        for (let at = this.#code.indexOf('\n'); at >= 0 && at < offset; at = this.#code.indexOf('\n', at + 1)) line++;
        return line;
    }

    #mark(raw) {
        const band = (kind, line, count) => {
            const node = h('div', { class: kind });
            node.style.top = `${headRoom + line * lineHeight}px`;
            node.style.height = `${count * lineHeight}px`;
            return node;
        };
        const here = this.#lineOf(this.#near);
        this.#marks.replaceChildren(...raw.slice(0, 1000).map(([line, count]) => band('is-raw', line, count)), ...here < 0 ? [] : [band('is-here', here, 1)]);
    }

    #lineOf(names) {
        for (const name of names ?? []) {
            const text = name && `"${name.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`;
            const line = text ? this.#lines.findIndex(line => line.includes(text) && !line.trimStart().startsWith('//')) : -1;
            if (line >= 0) return line;
        }
        return -1;
    }
}
