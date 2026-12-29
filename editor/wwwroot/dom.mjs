// Small helpers for the page's own parts: nodes, one menu at a time, messages.
import { icon } from './icons.mjs';

export const $ = id => document.getElementById(id);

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

let closeMenu = null;

/** Opens `content` beside `anchor`. Arrow keys move in it, Escape and a press outside close it, and the focus goes back. */
export function openMenu(anchor, content, { role = 'menu', label = '', columns = 1, takeFocus = true } = {}) {
    const again = closeMenu?.anchor === anchor;
    closeMenu?.();
    if (again) return;
    const menu = $('menu'), back = document.activeElement;
    menu.replaceChildren(content);
    menu.setAttribute('role', role);
    menu.setAttribute('aria-label', label);
    menu.hidden = false;
    anchor.setAttribute('aria-expanded', 'true');
    const at = anchor.getBoundingClientRect(), box = menu.getBoundingClientRect();
    menu.style.left = `${Math.max(6, Math.min(at.left, innerWidth - box.width - 6))}px`;
    menu.style.top = `${at.bottom + box.height + 10 > innerHeight && at.top > box.height + 10 ? at.top - box.height - 6 : Math.max(6, Math.min(at.bottom + 6, innerHeight - box.height - 6))}px`;
    const items = () => [...menu.querySelectorAll('button:not(:disabled), input, a[href], select')];
    const outside = event => { if (!menu.contains(event.target) && !anchor.contains(event.target)) close(false); };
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
        const all = items(), here = all.indexOf(document.activeElement);
        all[here < 0 ? 0 : (here + step + all.length) % all.length]?.focus();
    };
    const close = focus => {
        menu.hidden = true;
        menu.replaceChildren();
        anchor.removeAttribute('aria-expanded');
        removeEventListener('pointerdown', outside, true);
        menu.removeEventListener('keydown', keys);
        closeMenu = null;
        if (focus) (anchor.isConnected ? anchor : back)?.focus();
    };
    close.anchor = anchor;
    closeMenu = close;
    addEventListener('pointerdown', outside, true);
    menu.addEventListener('keydown', keys);
    if (takeFocus) (menu.querySelector('[aria-checked=true], [autofocus]') ?? items()[0])?.focus();
}

export const shutMenu = (focus = true) => closeMenu?.(focus);

/** One entry of a menu; `checked` makes it a choice. */
export function item(content, onclick, { checked = null, label = null, danger = false } = {}) {
    return h('button', {
        type: 'button', class: `menu-item${danger ? ' danger' : ''}`, role: checked === null ? 'menuitem' : 'menuitemradio', 'aria-checked': checked === null ? null : String(checked), 'aria-label': label, title: label,
        onclick() { shutMenu(); onclick(); },
    }, content);
}

let toastTimer = 0;
export function toast(message, isError = false) {
    const node = $('toast');
    node.textContent = message;
    node.classList.toggle('is-error', isError);
    node.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { node.hidden = true; }, isError ? 7000 : 2600);
}

/** For screen readers only. */
export const say = message => { $('say').textContent = message; };

export async function copy(value, done = 'Copied') {
    try {
        await navigator.clipboard.writeText(value);
        toast(done);
        return true;
    } catch {
        // The browser refuses the clipboard: let people copy the text themselves.
        const field = h('textarea', { class: 'copy-by-hand', readonly: true, 'aria-label': 'Text to copy' });
        field.value = value;
        const dialog = h('dialog', { class: 'by-hand', 'aria-label': 'Copy it yourself', onclose() { dialog.remove(); } },
            h('p', {}, 'The browser does not let the page copy. Select the text and copy it yourself.'), field,
            h('div', { class: 'row-end' }, h('button', { type: 'button', class: 'main', onclick() { dialog.close(); } }, 'Close')));
        document.body.append(dialog);
        dialog.showModal();
        field.select();
        return false;
    }
}

export function save(name, data, type) {
    const url = URL.createObjectURL(new Blob([data], { type }));
    const link = h('a', { href: url, download: name });
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 10_000);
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
