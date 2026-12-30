// The small field under an id in the code: another name for it, written wherever the id is used and nowhere else.
export class IdField {
    #code; #form; #field; #hint; #find; #apply; #done; #at = 0; #old = ''; #busy = false;

    /** `find(source, position)` is the engine's findId; `apply(change)` makes an edit; `done(message)` tells that the field is gone, with what was done. */
    constructor(code, root, { find, apply, done }) {
        this.#code = code;
        this.#form = root.querySelector('.new-id');
        this.#field = this.#form.querySelector('input');
        this.#hint = this.#form.querySelector('output');
        this.#find = find;
        this.#apply = apply;
        this.#done = done;
        this.#form.addEventListener('submit', event => { event.preventDefault(); void this.#use(); });
        this.#form.addEventListener('focusout', event => { if (!this.#form.contains(event.relatedTarget)) this.close(); });
        this.#form.addEventListener('keydown', event => {
            // The keys of the page around it are not for somebody who writes a name.
            event.stopPropagation();
            if (event.key !== 'Escape') return;
            event.preventDefault();
            this.close();
            code.focus();
        });
    }

    async open() {
        const code = this.#code, source = code.text, at = code.selection.start;
        let found;
        try { found = await this.#find(source, at); } catch { return; }
        if (code.text !== source || code.selection.start !== at || !code.hasFocus) return;
        if (!found.id) { this.#done('There is no id at the caret to rename.'); return; }
        const { id, start, uses } = found, form = this.#form, pane = form.parentElement;
        this.#at = at;
        this.#old = id;
        code.marks = uses.map(use => ({ ...use, here: use.start === start }));
        code.reveal(start);
        this.#field.value = id;
        this.#field.removeAttribute('aria-invalid');
        this.#tell(`${uses.length === 1 ? 'Used once' : `Used in ${uses.length} places`}. Enter renames, Esc does not.`);
        form.hidden = false;
        const place = code.placeOf(start), below = place.bottom + 4;
        form.style.left = `${Math.max(4, Math.min(place.left - 10, pane.clientWidth - form.offsetWidth - 6))}px`;
        form.style.top = `${Math.max(4, below + form.offsetHeight > pane.clientHeight ? place.top - form.offsetHeight - 4 : below)}px`;
        this.#field.focus({ preventScroll: true });
        this.#field.select();
    }

    close() {
        if (this.#form.hidden) return;
        this.#form.hidden = true;
        this.#code.marks = [];
        this.#done();
    }

    #tell(message, isWrong = false) {
        this.#hint.textContent = message;
        this.#hint.classList.toggle('is-wrong', isWrong);
    }

    async #use() {
        const id = this.#field.value.trim(), old = this.#old;
        if (this.#busy) return;
        if (id === old) { this.close(); this.#code.focus(); return; }
        this.#busy = true;
        const answer = await this.#apply({ op: 'renameId', index: this.#at, id }).finally(() => { this.#busy = false; });
        if (this.#form.hidden) return;
        if (answer.error) {
            this.#field.setAttribute('aria-invalid', 'true');
            this.#tell(answer.error, true);
            this.#field.focus();
            return;
        }
        this.close();
        this.#code.focus();
        this.#done(`${old} is now ${id}.`);
    }
}
