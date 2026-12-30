// The settings of a diagram as a list: C# says which its type has, what each takes and what the text says; a change goes through C# into the text.
import { button, closeButtons, h } from './dom.mjs';

// Mermaid's own words are what a reader finds elsewhere too. Only the themes, one of them named "default", have names here.
const themeNames = { 'default': 'Lavender', 'redux': 'Redux', 'neo': 'Neo', 'classic': 'Classic', 'dark': 'Dark', 'forest': 'Forest', 'neutral': 'Neutral', 'base': 'Base' };
const sections = { '': 'Every diagram', ascii: 'Text drawing', grid: 'Layout: grid', tidyTree: 'Layout: tidy tree' };

const spaced = word => word.replace(/([a-z\d])([A-Z])/g, '$1 $2').replace(/[-_.]/g, ' ').toLowerCase();
const capital = text => text.charAt(0).toUpperCase() + text.slice(1);

function choiceName(path, value) {
    const key = path.slice(path.lastIndexOf('.') + 1);
    if (key === 'theme') return themeNames[value] ?? capital(value.replace(/-/g, ' '));
    if (key === 'layout') return capital(value.replace(/-/g, ' '));
    return value;
}

/** Fills a select with what a setting takes, and "Default" for none; `namesUsual` says which that is, where there is room. A value that is not among them stands there as the text has it. */
export function fillChoices(select, setting, value, namesUsual = false) {
    const { key = '', type, values = [], usual } = setting ?? {}, all = type === 'boolean' ? ['true', 'false', ...values] : values;
    const options = [['', usual && namesUsual ? `Default (${choiceName(key, usual)})` : 'Default'], ...all.map(word => [word, choiceName(key, word)])];
    if (!options.some(([word]) => word === value)) options.push([value, value]);
    if (select.options.length !== options.length || options.some(([word, name], i) => select.options[i].value !== word || select.options[i].text !== name)) {
        select.replaceChildren(...options.map(([word, name]) => new Option(name, word)));
    }
    select.value = value;
}

export class SettingsDialog {
    #$; #shell; #dialog; #list; #pane; #apply; #rows = new Map(); #shape = '';

    /** `apply(change)` makes an edit and says what was wrong with it. */
    constructor(shell, apply) {
        this.#shell = shell;
        this.#$ = shell.$;
        this.#dialog = shell.$('settings');
        this.#list = shell.$('settings-list');
        this.#pane = shell.$('drawing-pane');
        this.#apply = apply;
        this.#dialog.addEventListener('close', () => this.#makeRoom());
        new ResizeObserver(() => this.#makeRoom()).observe(this.#dialog);
        closeButtons(this.#dialog);
        this.#$('settings-search').addEventListener('input', () => this.#filter());
        this.#$('settings-changed').addEventListener('change', () => this.#filter());
    }

    get isOpen() { return this.#dialog.open; }

    open() {
        if (this.isOpen) return;
        this.#$('settings-search').value = '';
        this.#$('settings-changed').checked = false;
        this.#dialog.showModal();
        this.#makeRoom();
        this.#list.scrollTop = 0;
        this.#filter();
        this.#$('settings-search').focus();
    }

    // The drawing moves out from under the list, so that a change is seen as it is made.
    #makeRoom() {
        const { style } = this.#pane;
        style.padding = '';
        this.#pane.classList.remove('is-lent');
        if (!this.isOpen) return;
        const list = this.#dialog.getBoundingClientRect(), pane = this.#pane.getBoundingClientRect(), isBelow = list.width >= innerWidth - 1;
        const hidden = isBelow ? pane.bottom - list.top : pane.right - list.left, size = isBelow ? pane.height : pane.width;
        if (hidden <= 0 || size - hidden < 120) return;
        style[isBelow ? 'paddingBottom' : 'paddingRight'] = `${Math.ceil(hidden)}px`;
        // Its bar and panel can't be used meanwhile.
        this.#pane.classList.toggle('is-lent', !isBelow);
    }

    /** The settings as the text has them now. The rows stay for the same type, and with them the focus. */
    show(settings, typeName) {
        if (!this.isOpen) return;
        const shape = `${typeName}\n${settings.map(setting => setting.key).join('\n')}`;
        if (shape !== this.#shape || !settings.length) {
            this.#shape = shape;
            this.#rows.clear();
            const groups = new Map();
            for (const setting of settings) {
                const [first, second] = setting.key.split('.', 2), section = second === undefined ? '' : first;
                if (!groups.has(section)) groups.set(section, []);
                groups.get(section).push(this.#row(setting, section));
            }
            const own = [...groups.keys()].filter(section => !Object.hasOwn(sections, section)).length;
            this.#list.replaceChildren(...settings.length ? [...groups].map(([section, rows], i) => h('section', { 'aria-labelledby': `settings-group-${i}` },
                h('h3', { id: `settings-group-${i}` }, sections[section] ?? (own === 1 ? typeName : `${typeName}: ${section}`)), rows)) : [], h('p', { class: 'empty-list', hidden: true }));
        }
        for (const { key, value = '' } of settings) this.#rows.get(key).set(value);
        this.#filter();
    }

    #row(setting, section) {
        const { key, type, usual = '' } = setting, id = `setting-${key.replace(/[^\w-]/g, '-')}`, isChoice = type === 'boolean' || !!setting.values;
        const name = capital(spaced(section ? key.slice(section.length + 1) : key));
        const field = isChoice ? h('select', { id }) : h('input', { id, type: 'text', inputmode: type === 'number' ? 'decimal' : null, placeholder: usual, autocomplete: 'off', autocapitalize: 'off', spellcheck: 'false' });
        const error = h('p', { id: `${id}-error`, class: 'setting-error', role: 'alert', hidden: true });
        const back = button('undo', `Back to the default: ${name}`, () => { field.focus(); void change(''); });
        const node = h('div', { class: 'setting' }, h('label', { for: id }, name, h('code', {}, key)), field, back, error);
        const row = {
            node, words: `${name} ${key} ${(setting.values ?? []).join(' ')}`.toLowerCase(), value: '',
            set: value => {
                const isNew = value !== row.value;
                row.value = value;
                node.classList.toggle('is-set', value !== '');
                back.style.visibility = value === '' ? 'hidden' : '';
                if (isChoice) fillChoices(field, setting, value, true);
                // What was refused stays for its writer to correct, and what is being typed is not taken away.
                else if (isNew || this.#shell.focused !== field && error.hidden) field.value = value;
            },
        };
        const tell = message => {
            error.textContent = message;
            error.hidden = !message;
            if (message) { field.setAttribute('aria-invalid', 'true'); field.setAttribute('aria-describedby', error.id); }
            else { field.removeAttribute('aria-invalid'); field.removeAttribute('aria-describedby'); }
        };
        const change = async value => {
            tell('');
            if (value === '') field.value = '';
            if (value === row.value) return;
            const answer = await this.#apply({ op: 'setting', key, value });
            if (answer.error) tell(answer.error);
            else if (!isChoice) field.value = row.value;
        };
        field.addEventListener('change', () => { void change(field.value.trim()); });
        this.#rows.set(key, row);
        return node;
    }

    #filter() {
        const words = this.#$('settings-search').value.toLowerCase().split(/\s+/).filter(Boolean), onlySet = this.#$('settings-changed').checked;
        let shown = 0, set = 0;
        for (const { node, words: own, value } of this.#rows.values()) {
            if (value) set++;
            // The one that is being changed does not go away under the hand.
            const isShown = words.every(word => own.includes(word)) && (!onlySet || value !== '' || node.contains(this.#shell.focused));
            node.hidden = !isShown;
            if (isShown) shown++;
        }
        for (const section of this.#list.querySelectorAll('section')) section.hidden = !section.querySelector('.setting:not([hidden])');
        const empty = this.#list.querySelector('.empty-list');
        if (empty) {
            empty.hidden = shown > 0;
            empty.textContent = !this.#rows.size ? 'The settings come when the code says what type of diagram it is.' : onlySet && !words.length ? 'This diagram leaves every setting as it usually is.' : 'Nothing found. Try another word.';
        }
        this.#$('settings-count').textContent = `${set} set`;
    }
}
