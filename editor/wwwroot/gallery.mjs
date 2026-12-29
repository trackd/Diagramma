// The templates: an index, their sources read when needed, and pictures that the engine draws when a card comes into view.
import { $, closeButtons, h } from './dom.mjs';
import * as engine from './engine.mjs';
import { readSvg } from './view.mjs';

let index = null;
const sources = new Map(), pictures = new Map();

export async function templates() {
    index ??= await (await fetch(new URL('./templates/index.json', import.meta.url))).json();
    return index;
}

export function template(file) {
    if (!sources.has(file)) sources.set(file, fetch(new URL(`./templates/${file}`, import.meta.url)).then(answer => {
        if (!answer.ok) { sources.delete(file); throw new Error('The template could not be read.'); }
        return answer.text();
    }));
    return sources.get(file);
}

export class Gallery {
    #dialog = $('gallery'); #type = ''; #choose; #see;

    constructor(choose) {
        this.#choose = choose;
        closeButtons(this.#dialog);
        $('gallery-search').addEventListener('input', () => this.#list());
        // Enter takes the first one found.
        $('gallery-search').addEventListener('keydown', event => {
            if (event.key === 'Enter') { event.preventDefault(); $('gallery-list').querySelector('.card')?.click(); }
            else if (event.key === 'ArrowDown') { event.preventDefault(); $('gallery-list').querySelector('.card')?.focus(); }
        });
        this.#see = new IntersectionObserver(entries => {
            for (const { target, isIntersecting } of entries) {
                if (!isIntersecting) continue;
                this.#see.unobserve(target);
                this.#draw(target);
            }
        }, { root: $('gallery-list'), rootMargin: '150px' });
        $('gallery-list').addEventListener('keydown', event => this.#key(event));
    }

    async open() {
        this.#dialog.showModal();
        try {
            await templates();
        } catch {
            $('gallery-list').replaceChildren(h('p', { class: 'empty-list' }, 'The templates could not be read. Check the connection and open this again.'));
            return;
        }
        const count = new Map();
        for (const t of index.templates) count.set(t.type, (count.get(t.type) ?? 0) + 1);
        $('gallery-types').replaceChildren(...[{ id: '', name: 'All types' }, ...index.types].map(type => h('button', {
            type: 'button', class: 'type', 'aria-pressed': String(type.id === this.#type), onclick: event => {
                this.#type = type.id;
                for (const node of $('gallery-types').children) node.setAttribute('aria-pressed', String(node === event.currentTarget));
                this.#list();
            },
        }, h('span', {}, type.name), h('span', { class: 'faint' }, String(type.id ? count.get(type.id) ?? 0 : index.templates.length)))));
        this.#list();
        $('gallery-search').focus();
        $('gallery-search').select();
    }

    #list() {
        const words = $('gallery-search').value.toLowerCase().split(/\s+/).filter(Boolean), names = new Map(index.types.map(t => [t.id, t.name]));
        const found = index.templates.filter(t => (!this.#type || t.type === this.#type)
            && words.every(word => `${t.title} ${t.description} ${names.get(t.type)} ${t.type} ${t.tags.join(' ')}`.toLowerCase().includes(word)));
        this.#see.disconnect();
        const cards = found.map(t => h('div', { role: 'listitem' }, h('button', { type: 'button', class: 'card', 'data-file': t.file, onclick: async () => {
            this.#dialog.close();
            await this.#choose(t);
        } }, h('span', { class: 'thumb', 'aria-hidden': 'true' }), h('span', { class: 'card-type' }, names.get(t.type)), h('strong', {}, t.title), h('span', { class: 'card-text' }, t.description))));
        $('gallery-list').replaceChildren(...(cards.length ? cards : [h('p', { class: 'empty-list' }, 'Nothing found. Try another word, or all types.')]));
        $('gallery-list').scrollTop = 0;
        for (const card of $('gallery-list').querySelectorAll('.card')) this.#see.observe(card);
    }

    async #draw(card) {
        const { file } = card.dataset, place = card.querySelector('.thumb');
        try {
            if (!pictures.has(file)) {
                const drawn = await engine.render(await template(file), {}, { urgency: engine.Idle });
                // An image can neither run anything nor take the page's styles.
                pictures.set(file, drawn.svg && readSvg(drawn.svg) ? URL.createObjectURL(new Blob([drawn.svg], { type: 'image/svg+xml' })) : null);
            }
            const url = pictures.get(file);
            if (url) place.replaceChildren(h('img', { src: url, alt: '', draggable: 'false' }));
        } catch {
            // The card's words are enough.
        }
    }

    #key(event) {
        const steps = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: 'row', ArrowUp: '-row' }, step = steps[event.key];
        if (!step) return;
        const cards = [...$('gallery-list').querySelectorAll('.card')], here = cards.indexOf(document.activeElement);
        if (here < 0) return;
        event.preventDefault();
        const row = Math.max(1, cards.filter(card => card.offsetTop === cards[0].offsetTop && card.getBoundingClientRect().top === cards[0].getBoundingClientRect().top).length);
        const next = here + (step === 'row' ? row : step === '-row' ? -row : step);
        if (next < 0) $('gallery-search').focus(); else cards[Math.min(next, cards.length - 1)].focus();
    }
}
