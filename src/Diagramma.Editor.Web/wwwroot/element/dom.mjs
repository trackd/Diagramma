// Small helpers for the editor's parts: nodes, and a shell for each editor with its one menu at a time and its messages.
import { icon } from './icons.mjs';

/** h('button', { class: 'x', onclick() {} }, 'text', node) */
export function h(name, values = {}, ...children) {
    const node = document.createElement(name);
    for (const [key, value] of Object.entries(values)) {
        if (value === undefined || value === null || value === false) continue;
        if (key.startsWith('on')) node.addEventListener(key.slice(2), value);
        else if (key === 'value' || key === 'checked' || key === 'selected') node[key] = value;
        else node.setAttribute(key, value === true ? '' : value);
    }
    node.append(...children.flat().filter(child => child !== null && child !== undefined && child !== false));
    return node;
}

export const button = (iconName, label, onclick, more = {}) => h('button', { type: 'button', class: 'quiet only-icon', title: label, 'aria-label': label, onclick, ...more }, icon(iconName));

/** What one editor's parts share: its shadow root, its menu, its messages, and the page around it. */
export class Shell {
    #closeMenu = null; #toastTimer = 0;

    constructor(root) {
        this.root = root;
    }

    $ = id => this.root.getElementById(id);
    /** The node with the focus, inside the editor; null when the focus is elsewhere. */
    get focused() { return this.root.activeElement; }
    /** The editor's own width: it may be a small part of a wide page. The same steps as in editor.css. */
    get width() { return this.root.host.clientWidth; }
    /** Whether the panel has a column of its own. */
    get beside() { return this.width >= 1101 && !this.$('work').classList.contains('no-panel'); }

    /** Puts a node above everything on the page, whatever the page does with the editor's surroundings. */
    raise(node) {
        node.hidden = false;
        node.popover = 'manual';
        if (!node.isConnected) this.root.append(node);
        if (node.matches(':popover-open')) node.hidePopover();
        node.showPopover();
    }

    /** Opens `content` beside `anchor`. Arrow keys move in it, Escape and a press outside close it, and the focus goes back. */
    openMenu(anchor, content, { role = 'menu', label = '', columns = 1, takeFocus = true } = {}) {
        const again = this.#closeMenu?.anchor === anchor;
        this.#closeMenu?.();
        if (again) return;
        const menu = this.$('menu'), back = this.focused;
        menu.replaceChildren(content);
        menu.setAttribute('role', role);
        menu.setAttribute('aria-label', label);
        this.raise(menu);
        anchor.setAttribute('aria-expanded', 'true');
        const at = anchor.getBoundingClientRect(), box = menu.getBoundingClientRect();
        menu.style.left = `${Math.max(6, Math.min(at.left, innerWidth - box.width - 6))}px`;
        menu.style.top = `${at.bottom + box.height + 10 > innerHeight && at.top > box.height + 10 ? at.top - box.height - 6 : Math.max(6, Math.min(at.bottom + 6, innerHeight - box.height - 6))}px`;
        const items = () => [...menu.querySelectorAll('button:not(:disabled), input, a[href], select')];
        // From the window an event's target is the editor as a whole; its path has the node itself.
        const outside = event => { const path = event.composedPath(); if (!path.includes(menu) && !path.includes(anchor)) close(false); };
        const keys = event => {
            if (event.key === 'Escape') {
                event.preventDefault();
                event.stopPropagation();
                close(true);
                return;
            }
            if (event.key === 'Tab') { close(true); return; }
            const step = { ArrowDown: columns, ArrowUp: -columns, ArrowRight: columns > 1 ? 1 : 0, ArrowLeft: columns > 1 ? -1 : 0 }[event.key];
            if (!step || event.target.matches('input[type=text]') && !['ArrowDown', 'ArrowUp'].includes(event.key)) return;
            event.preventDefault();
            event.stopPropagation();
            const all = items(), here = all.indexOf(this.focused);
            all[here < 0 ? 0 : (here + step + all.length) % all.length]?.focus();
        };
        const close = focus => {
            menu.hidden = true;
            menu.replaceChildren();
            anchor.removeAttribute('aria-expanded');
            removeEventListener('pointerdown', outside, true);
            menu.removeEventListener('keydown', keys);
            this.#closeMenu = null;
            if (focus) (anchor.isConnected ? anchor : back)?.focus();
        };
        close.anchor = anchor;
        this.#closeMenu = close;
        addEventListener('pointerdown', outside, true);
        menu.addEventListener('keydown', keys);
        if (takeFocus) (menu.querySelector('[aria-checked=true], [autofocus]') ?? items()[0])?.focus();
    }

    shutMenu(focus = true) { this.#closeMenu?.(focus); }

    /** One entry of a menu; `checked` makes it a choice. */
    item(content, onclick, { checked = null, label = null, danger = false } = {}) {
        return h('button', {
            type: 'button', class: `menu-item${danger ? ' danger' : ''}`, role: checked === null ? 'menuitem' : 'menuitemradio', 'aria-checked': checked === null ? null : String(checked), 'aria-label': label, title: label,
            onclick: () => { this.shutMenu(); onclick(); },
        }, content);
    }

    /** A message for a moment, `time` in milliseconds; `action` is a node behind it, such as a button. */
    toast(message, isError = false, action = null, time = isError ? 7000 : 2600) {
        if (!this.root.host.isConnected) return;
        const node = this.$('toast'), box = this.root.host.getBoundingClientRect();
        node.replaceChildren(message, ...action ? [action] : []);
        node.classList.toggle('is-error', isError);
        node.style.left = `${box.left + box.width / 2}px`;
        node.style.bottom = `${Math.min(innerHeight - 90, Math.max(0, innerHeight - box.bottom) + 56)}px`;
        clearTimeout(this.#toastTimer);
        this.raise(node);
        this.#toastTimer = setTimeout(() => this.hideToast(), time);
    }
    hideToast() {
        clearTimeout(this.#toastTimer);
        this.$('toast').hidden = true;
    }

    /** For screen readers only. */
    say(message) { this.$('say').textContent = message; }

    async copy(value, done = 'Copied') {
        try {
            await navigator.clipboard.writeText(value);
            this.toast(done);
            return true;
        } catch {
            // The browser refuses the clipboard: let people copy the text themselves.
            const field = h('textarea', { class: 'copy-by-hand', readonly: true, 'aria-label': 'Text to copy' });
            field.value = value;
            const dialog = h('dialog', { class: 'by-hand', 'aria-label': 'Copy it yourself', onclose() { dialog.remove(); } },
                h('p', {}, 'The browser does not let the page copy. Select the text and copy it yourself.'), field,
                h('div', { class: 'row-end' }, h('button', { type: 'button', class: 'main', onclick() { dialog.close(); } }, 'Close')));
            this.root.append(dialog);
            dialog.showModal();
            field.select();
            return false;
        }
    }

    /** Gives a file to the reader, unless the page takes it. */
    save(name, data, type) {
        if (!this.root.host.dispatchEvent(new CustomEvent('save', { cancelable: true, detail: { name, type, data } }))) return;
        const url = URL.createObjectURL(new Blob([data], { type }));
        const link = h('a', { href: url, download: name });
        this.root.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);
    }

    /** The editor leaves the page: nothing of it stays behind. */
    close() {
        this.shutMenu(false);
        this.hideToast();
        for (const dialog of this.root.querySelectorAll('dialog[open]')) dialog.close();
    }
}

export function closeButtons(dialog) {
    for (const node of dialog.querySelectorAll('[data-close]')) node.addEventListener('click', () => dialog.close());
    // A press on the dark part around the dialog.
    dialog.addEventListener('pointerdown', event => {
        if (event.target !== dialog) return;
        const box = dialog.getBoundingClientRect();
        if (event.clientX < box.left || event.clientX > box.right || event.clientY < box.top || event.clientY > box.bottom) dialog.close();
    });
}
