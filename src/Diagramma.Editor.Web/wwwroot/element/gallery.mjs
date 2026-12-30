// The templates: an index, their sources read when needed, and pictures that the engine draws when a card comes into view.
import { closeButtons, h } from './dom.mjs';
import { Idle } from './engine.mjs';
import { readSvg } from './view.mjs';

export class Gallery {
    #shell; #$; #dialog; #type = ''; #choose; #see; #host; #index = null; #sources = new Map(); #pictures = new Map();

    /** `host` has the `engine` and the `address(path)` of a file; `choose({title, file, …})` gets what the reader picked. */
    constructor(shell, host, choose) {
        this.#shell = shell;
        this.#$ = shell.$;
        this.#host = host;
        this.#dialog = shell.$('gallery');
        this.#choose = choose;
        closeButtons(this.#dialog);
        this.#$('gallery-search').addEventListener('input', () => this.#list());
        // Enter takes the first one found.
        this.#$('gallery-search').addEventListener('keydown', event => {
            if (event.key === 'Enter') { event.preventDefault(); this.#$('gallery-list').querySelector('.card')?.click(); }
            else if (event.key === 'ArrowDown') { event.preventDefault(); this.#$('gallery-list').querySelector('.card')?.focus(); }
        });
        this.#see = new IntersectionObserver(entries => {
            for (const { target, isIntersecting } of entries) {
                if (!isIntersecting) continue;
                this.#see.unobserve(target);
                this.#draw(target);
            }
        }, { root: this.#$('gallery-list'), rootMargin: '150px' });
        this.#$('gallery-list').addEventListener('keydown', event => this.#key(event));
    }

    async index() {
        this.#index ??= await (await fetch(this.#host.address('templates/index.json'))).json();
        return this.#index;
    }

    template(file) {
        if (!this.#sources.has(file)) this.#sources.set(file, fetch(this.#host.address(`templates/${file}`)).then(answer => {
            if (!answer.ok) throw new Error('The template could not be read.');
            return answer.text();
        }).catch(error => {
            this.#sources.delete(file);
            throw error;
        }));
        return this.#sources.get(file);
    }

    /** Lets go of the pictures. */
    close() {
        for (const url of this.#pictures.values()) if (url) URL.revokeObjectURL(url);
        this.#pictures.clear();
    }

    async open() {
        if (!this.#dialog.open) this.#dialog.showModal();
        let index;
        try {
            index = await this.index();
        } catch {
            this.#$('gallery-list').replaceChildren(h('p', { class: 'empty-list' }, 'The templates could not be read. Check the connection and open this again.'));
            return;
        }
        const count = new Map();
        for (const t of index.templates) count.set(t.type, (count.get(t.type) ?? 0) + 1);
        this.#$('gallery-types').replaceChildren(...[{ id: '', name: 'All types' }, ...index.types].map(type => h('button', {
            type: 'button', class: 'type', 'aria-pressed': String(type.id === this.#type), onclick: event => {
                this.#type = type.id;
                for (const node of this.#$('gallery-types').children) node.setAttribute('aria-pressed', String(node === event.currentTarget));
                this.#list();
            },
        }, h('span', {}, type.name), h('span', { class: 'faint' }, String(type.id ? count.get(type.id) ?? 0 : index.templates.length)))));
        this.#list();
        this.#$('gallery-search').focus();
        this.#$('gallery-search').select();
    }

    #list() {
        const index = this.#index;
        if (!index) return;
        const words = this.#$('gallery-search').value.toLowerCase().split(/\s+/).filter(Boolean), names = new Map(index.types.map(t => [t.id, t.name]));
        const found = index.templates.filter(t => (!this.#type || t.type === this.#type)
            && words.every(word => `${t.title} ${t.description} ${names.get(t.type)} ${t.type} ${t.tags.join(' ')}`.toLowerCase().includes(word)));
        this.#see.disconnect();
        const cards = found.map(t => h('div', { role: 'listitem' }, h('button', { type: 'button', class: 'card', 'data-file': t.file, onclick: async () => {
            this.#dialog.close();
            await this.#choose(t);
        } }, h('span', { class: 'thumb', 'aria-hidden': 'true' }), h('span', { class: 'card-type' }, names.get(t.type)), h('strong', {}, t.title), h('span', { class: 'card-text' }, t.description))));
        this.#$('gallery-list').replaceChildren(...(cards.length ? cards : [h('p', { class: 'empty-list' }, 'Nothing found. Try another word, or all types.')]));
        this.#$('gallery-list').scrollTop = 0;
        for (const card of this.#$('gallery-list').querySelectorAll('.card')) this.#see.observe(card);
    }

    async #draw(card) {
        const { file } = card.dataset, place = card.querySelector('.thumb'), { screen } = this.#host, key = `${file} ${screen.theme ?? ''}`;
        place.classList.toggle('is-dark', !!screen.theme);
        try {
            if (!this.#pictures.has(key)) {
                const drawn = await this.#host.engine.render(await this.template(file), screen, { urgency: Idle });
                // An image can neither run anything nor take the page's styles.
                this.#pictures.set(key, drawn.svg && readSvg(drawn.svg) ? URL.createObjectURL(new Blob([drawn.svg], { type: 'image/svg+xml' })) : null);
            }
            const url = this.#pictures.get(key);
            if (url) place.replaceChildren(h('img', { src: url, alt: '', draggable: 'false' }));
        } catch {
            // The card's words are enough.
        }
    }

    #key(event) {
        const steps = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: 'row', ArrowUp: '-row' }, step = steps[event.key];
        if (!step) return;
        const cards = [...this.#$('gallery-list').querySelectorAll('.card')], here = cards.indexOf(this.#shell.focused);
        if (here < 0) return;
        event.preventDefault();
        const row = Math.max(1, cards.filter(card => card.offsetTop === cards[0].offsetTop && card.getBoundingClientRect().top === cards[0].getBoundingClientRect().top).length);
        const next = here + (step === 'row' ? row : step === '-row' ? -row : step);
        if (next < 0) this.#$('gallery-search').focus(); else cards[Math.min(next, cards.length - 1)].focus();
    }
}
