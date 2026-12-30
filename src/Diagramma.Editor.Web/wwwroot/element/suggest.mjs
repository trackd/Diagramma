// The list of suggestions at the caret. The textarea keeps the focus and every key keeps its meaning until somebody goes into the list with an arrow
// key: only then does Enter take a suggestion. Tab takes one too when a letter of it is typed.
import { h } from './dom.mjs';

const rowHeight = 26, shownRows = 8;
const kinds = { type: 'diagram', keyword: 'keyword', setting: 'setting', value: 'value', shape: 'shape', link: 'link', element: 'in the diagram', icon: 'icon' };

export class Suggestions {
    #area; #list; #placeOf; #take; #say; #all = null; #shown = []; #at = -1; #turn = 0; #closed = -1;
    /** Gives what may stand at a place of a text, as `complete` of the engine does; without it there is no list. */
    find = null;

    /** `placeOf(offset)` gives the place of a letter in the list's parent: its left, top and bottom. `take(start, text, again)` writes a suggestion from `start` to the caret. */
    constructor(area, list, { placeOf, take, say }) {
        this.#area = area;
        this.#list = list;
        this.#placeOf = placeOf;
        this.#take = take;
        this.#say = say;
        // A press in the list, or on its scrollbar, leaves the focus where it is.
        list.addEventListener('mousedown', event => event.preventDefault());
        list.addEventListener('click', event => {
            const at = [...list.children].indexOf(event.target.closest('[role=option]'));
            if (at >= 0) this.#use(at);
        });
        area.addEventListener('blur', () => this.close());
    }

    get isOpen() { return !this.#list.hidden; }

    /** The text has another letter: the list gets shorter at once, and the engine's answer follows. */
    typed() {
        this.#narrow();
        void this.ask(false);
    }

    /** The caret went elsewhere without a letter typed. */
    moved() {
        const { selectionStart: caret, selectionEnd: end } = this.#area;
        if (this.#all && (caret !== end || caret !== this.#all.caret)) this.close();
    }

    scrolled() {
        if (!this.isOpen) return;
        const { top, bottom } = this.#placeOf(this.#all.start);
        if (top < 0 || bottom > this.#area.clientHeight) this.close(); else this.#place();
    }

    /** Asks what may stand at the caret. `wanted`: somebody asked for the list, so it also opens before a letter is typed, and says when there is nothing. */
    async ask(wanted) {
        const area = this.#area, text = area.value, caret = area.selectionStart, mine = ++this.#turn;
        if (!this.find || area.readOnly || caret !== area.selectionEnd) { this.close(); return; }
        let found;
        try { found = await this.find(text, caret); } catch { return; }
        if (mine !== this.#turn || area.value !== text || area.selectionStart !== caret || area.getRootNode().activeElement !== area) return;
        const { start, length, choice, items } = found;
        // Closed with Escape, the list stays away until another word begins.
        if (caret <= this.#closed || items.length && start !== this.#closed) this.#closed = -1;
        if (!items.length || !wanted && (start === this.#closed || !length && !choice)) {
            this.close();
            if (wanted) this.#say('There is nothing to suggest here.', true);
            return;
        }
        this.#all = { start, caret, items };
        this.#show(items);
    }

    close() {
        this.#turn++;
        this.#all = null;
        this.#shown = [];
        this.#at = -1;
        if (!this.isOpen) return;
        this.#list.hidden = true;
        this.#list.replaceChildren();
        this.#area.removeAttribute('aria-activedescendant');
        this.#area.removeAttribute('aria-controls');
    }

    /** Whether the key was for the list. */
    key(event) {
        if (!this.isOpen || event.isComposing || event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return false;
        const last = this.#shown.length - 1, at = this.#at, isIn = at >= 0;
        switch (event.key) {
            case 'ArrowDown': this.#go(at === last ? 0 : at + 1); break;
            case 'ArrowUp': this.#go(at <= 0 ? last : at - 1); break;
            case 'PageDown': if (!isIn) return false; this.#go(Math.min(last, at + shownRows)); break;
            case 'PageUp': if (!isIn) return false; this.#go(Math.max(0, at - shownRows)); break;
            case 'Escape': {
                const { start } = this.#all;
                this.close();
                this.#closed = start;
                event.stopPropagation();
                break;
            }
            case 'Enter': if (!isIn) return false; this.#use(at); break;
            case 'Tab':
                if (!isIn && !this.#startsFirst()) return false;
                this.#use(Math.max(0, at));
                break;
            default: return false;
        }
        event.preventDefault();
        return true;
    }

    #word() { return this.#area.value.slice(this.#all.start, this.#area.selectionStart).toLowerCase(); }

    #startsFirst() {
        const word = this.#word();
        return word.length > 0 && this.#shown[0].text.toLowerCase().startsWith(word);
    }

    #narrow() {
        if (!this.#all) return;
        const caret = this.#area.selectionStart, { start, items } = this.#all, word = caret > start ? this.#word() : '';
        const left = /^\S+$/.test(word) ? items.filter(({ text, name = '' }) => text.toLowerCase().includes(word) || name.toLowerCase().includes(word)) : [];
        if (!left.length) { this.close(); return; }
        this.#all.caret = caret;
        this.#show(left);
    }

    #show(items) {
        const area = this.#area, list = this.#list, wasOpen = this.isOpen;
        this.#shown = items;
        this.#at = -1;
        list.replaceChildren(...items.map(({ kind, text, name }, i) => h('div', { role: 'option', id: `suggestion-${i}`, class: 'suggestion', 'aria-selected': 'false' },
            h('span', { class: 'suggestion-text' }, text), h('span', { class: 'suggestion-kind' }, name || kinds[kind]))));
        list.hidden = false;
        list.scrollTop = 0;
        area.removeAttribute('aria-activedescendant');
        area.setAttribute('aria-controls', list.id);
        this.#place();
        if (!wasOpen) this.#say(items.length === 1 ? `Suggestion: ${items[0].text}. Down arrow to choose it.` : `${items.length} suggestions. Down arrow to choose.`);
    }

    // Under the word, or over it where there is more room.
    #place() {
        const list = this.#list, pane = list.parentElement, at = this.#placeOf(this.#all.start);
        const below = pane.clientHeight - at.bottom - 6, above = at.top - 6, row = list.firstElementChild.offsetHeight || rowHeight;
        const wanted = Math.min(shownRows, this.#shown.length) * row + 10, isBelow = below >= Math.min(wanted, above);
        list.style.maxHeight = `${Math.max(row + 10, Math.min(wanted, isBelow ? below : above))}px`;
        list.style.left = `${Math.max(4, Math.min(at.left - 10, pane.clientWidth - list.offsetWidth - 4))}px`;
        list.style.top = `${isBelow ? at.bottom + 2 : at.top - list.offsetHeight - 2}px`;
    }

    #go(at) {
        const { children } = this.#list;
        children[this.#at]?.setAttribute('aria-selected', 'false');
        this.#at = at;
        const row = children[at];
        row.setAttribute('aria-selected', 'true');
        row.scrollIntoView({ block: 'nearest' });
        this.#area.setAttribute('aria-activedescendant', row.id);
    }

    #use(at) {
        const { text, insert = text, kind } = this.#shown[at], { start } = this.#all;
        this.close();
        // After the name of a setting comes its value.
        this.#take(start, insert, kind === 'setting');
    }
}
