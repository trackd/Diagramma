// Taking the diagram away: pictures, terminal text and pictures, Mermaid, C# and a link.
import { closeButtons, h } from './dom.mjs';
import { StaleError } from './engine.mjs';
import { csharp } from './highlight.mjs';
import { icon } from './icons.mjs';
import { toLiveLink } from './live.mjs';

const kinds = [['svg', 'SVG', 'Sharp at any size'], ['png', 'PNG', 'For documents and chat'], ['text', 'Terminal text', 'Drawn with letters'], ['terminal', 'Terminal picture', 'Sixel, Kitty, iTerm2'],
    ['mermaid', 'Mermaid', 'The source'], ['csharp', 'C#', 'The same with the builders'], ['link', 'Link', 'Holds the whole diagram']];
const protocols = [['sixel', 'Sixel', 'six'], ['kitty', 'Kitty', 'kitty'], ['iterm2', 'iTerm2', 'iterm2']];

/** The source as a block of Markdown, in more backticks than it has in a row: nothing in it ends the block. */
export function fenced(source) {
    const longest = Math.max(2, ...(source.match(/`+/g) ?? []).map(run => run.length)), fence = '`'.repeat(longest + 1);
    return `${fence}mermaid\n${source.trimEnd()}\n${fence}\n`;
}

export class ExportDialog {
    #shell; #$; #dialog; #kinds = kinds; #kind = 'svg'; #state; #turn = 0; #urls = [];
    /** Whether pictures hold the Mermaid text they were drawn from. */
    includeSource = true;
    #png = { scale: 2, background: 'theme' }; #text = { width: 100, ascii: false }; #protocol = 'sixel';

    /** `state()` gives {source, svg, name, broken, engine, toLink}; without `toLink` there is no link to take. */
    constructor(shell, state) {
        this.#shell = shell;
        this.#$ = shell.$;
        this.#dialog = shell.$('export-dialog');
        this.#state = state;
        closeButtons(this.#dialog);
        this.#dialog.addEventListener('close', () => { this.#turn++; this.#free(); });
        const tabs = this.#$('export-kinds');
        tabs.addEventListener('keydown', event => {
            const step = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[event.key];
            if (!step) return;
            event.preventDefault();
            const next = (this.#kinds.findIndex(k => k[0] === this.#kind) + step + this.#kinds.length) % this.#kinds.length;
            this.#show(this.#kinds[next][0]);
            tabs.children[next].focus();
        });
    }

    open(kind = this.#kind) {
        const { toLink } = this.#state();
        this.#kinds = kinds.filter(([id]) => id !== 'link' || toLink);
        if (!this.#kinds.some(([id]) => id === kind)) kind = 'svg';
        this.#$('export-kinds').replaceChildren(...this.#kinds.map(([id, name, about]) => h('button', { type: 'button', role: 'tab', id: `export-${id}`, 'aria-controls': 'export-panel', onclick: () => this.#show(id) }, h('strong', {}, name), h('span', { class: 'faint' }, about))));
        if (!this.#dialog.open) this.#dialog.showModal();
        this.#show(kind);
        this.#$(`export-${this.#kind}`).focus();
    }

    #free() { this.#urls.splice(0).forEach(url => URL.revokeObjectURL(url)); }

    #show(kind) {
        this.#kind = kind;
        this.#turn++;
        this.#free();
        for (const node of this.#$('export-kinds').children) {
            const here = node.id === `export-${kind}`;
            node.setAttribute('aria-selected', String(here));
            node.tabIndex = here ? 0 : -1;
        }
        const panel = this.#$('export-panel');
        panel.setAttribute('aria-labelledby', `export-${kind}`);
        const state = this.#state();
        if (state.broken && !['mermaid', 'link'].includes(kind)) {
            panel.replaceChildren(h('p', { class: 'notice' }, state.source.trim() ? 'The code has a mistake, so there is no drawing to export. Fix it first; the list under the code shows where it is.' : 'There is nothing to export yet.'));
            return;
        }
        this[`_${kind}`](panel, state, this.#turn);
    }

    #file(state, ending) { return `${state.name.replace(/[^\p{L}\p{N} ._-]+/gu, '').trim().replace(/\s+/g, '-') || 'diagram'}.${ending}`; }
    #actions(...nodes) { return h('div', { class: 'actions' }, nodes); }
    #button(iconName, label, onclick, main = false) { return h('button', { type: 'button', class: main ? 'main' : '', onclick }, icon(iconName), label); }
    // Only copies: the site is never opened from here.
    #live(state) {
        const button = this.#button('link', 'Copy as a Mermaid Live link', async () => this.#shell.copy(await toLiveLink(state.source), 'Link copied. It opens the diagram on mermaid.live, another site.'));
        button.title = 'The link holds the whole diagram and opens it on mermaid.live, another site. Nothing is sent now.';
        return button;
    }
    #picture(data, type) {
        const url = URL.createObjectURL(new Blob([data], { type }));
        this.#urls.push(url);
        return h('img', { src: url, alt: 'Preview' });
    }

    // Runs a call and writes its answer, unless another panel or a newer choice came first.
    async #fill(place, turn, work) {
        place.setAttribute('aria-busy', 'true');
        try {
            const nodes = await work();
            if (turn === this.#turn) place.replaceChildren(...[nodes].flat());
        } catch (error) {
            if (turn === this.#turn && !(error instanceof StaleError)) place.replaceChildren(h('p', { class: 'notice' }, `This did not work: ${error.message}`));
        } finally {
            if (turn === this.#turn) place.removeAttribute('aria-busy');
        }
    }

    /** The box that keeps the Mermaid text in a picture, and what that means for whoever gets it. */
    #keeping(state, draw, more = '') {
        return h('div', { class: 'keeping' }, state.isLighter ? h('p', { class: 'faint' }, 'The picture is light, as this diagram names no theme; only your screen is dark. For a dark picture, choose the theme Dark.') : null, h('label', {}, h('input', { type: 'checkbox', checked: this.includeSource, 'aria-describedby': 'keeping-about', onchange: event => { this.includeSource = event.target.checked; draw(); } }), 'Keep the Mermaid text in the picture'),
            h('p', { class: 'faint', id: 'keeping-about' }, `Diagramma’s live editor can open the picture again as this diagram. Whoever gets the picture can read the text, comments included.${more}`));
    }
    #ready(data, action) { if (data) return action(data); this.#shell.toast('One moment, the picture is not ready yet.'); }

    _svg(panel, state) {
        const preview = h('div', { class: 'preview' });
        let svg = '';
        const draw = () => {
            svg = '';
            const turn = ++this.#turn;
            this.#fill(preview, turn, async () => {
                const answer = await state.engine.render(state.source, { includeSource: this.includeSource });
                if (!answer.svg) throw new Error('there is no drawing.');
                if (turn === this.#turn) { ({ svg } = answer); this.#free(); }
                return this.#picture(answer.svg, 'image/svg+xml');
            });
        };
        panel.replaceChildren(preview, this.#keeping(state, draw),
            this.#actions(this.#button('download', 'Save SVG', () => this.#ready(svg, data => this.#shell.save(this.#file(state, 'svg'), data, 'image/svg+xml')), true),
                this.#button('copy', 'Copy the markup', () => this.#ready(svg, data => this.#shell.copy(data, 'SVG copied')))));
        draw();
    }

    _png(panel, state) {
        const preview = h('div', { class: 'preview' }), size = h('output', { class: 'faint' });
        let bytes = null;
        const draw = () => {
            const turn = ++this.#turn;
            bytes = null;
            this.#fill(preview, turn, async () => {
                const got = await state.engine.png(state.source, this.#png.scale, this.#png.background, this.includeSource);
                if (!got.length) throw new Error('the picture would be too large. Choose a smaller size.');
                if (turn === this.#turn) {
                    bytes = got;
                    const view = new DataView(got.buffer, got.byteOffset);
                    size.textContent = `${view.getUint32(16)} × ${view.getUint32(20)}, ${Math.max(1, Math.round(got.length / 1024))} kB`;
                }
                preview.classList.toggle('checks', this.#png.background === 'transparent');
                this.#free();
                return this.#picture(got, 'image/png');
            });
        };
        panel.replaceChildren(h('div', { class: 'options' }, this.#choice('Size', [[1, '1x'], [2, '2x'], [3, '3x'], [4, '4x']], this.#png.scale, value => { this.#png.scale = value; draw(); }),
            this.#choice('Background', [['theme', 'Page'], ['transparent', 'None']], this.#png.background, value => { this.#png.background = value; draw(); }), size), preview, this.#keeping(state, draw, ' A copied PNG does not have it: browsers take it out.'),
        this.#actions(this.#button('download', 'Save PNG', () => this.#ready(bytes, data => this.#shell.save(this.#file(state, 'png'), data, 'image/png')), true),
            this.#button('copy', 'Copy the picture', () => this.#ready(bytes, async data => {
                try {
                    await navigator.clipboard.write([new ClipboardItem({ 'image/png': new Blob([data], { type: 'image/png' }) })]);
                    this.#shell.toast('Picture copied');
                } catch {
                    this.#shell.toast('The browser does not let the page copy pictures. Save the file instead.', true);
                }
            }))));
        draw();
    }

    _text(panel, state) {
        const preview = h('pre', { class: 'preview terminal', tabindex: '0', 'aria-label': 'Terminal text' });
        const width = h('input', { type: 'range', min: '40', max: '200', step: '5', value: String(this.#text.width) }), shown = h('output', {}, `${this.#text.width} columns`);
        const draw = () => this.#fill(preview, ++this.#turn, async () => {
            const text = await state.engine.text(state.source, this.#text.width, this.#text.ascii, { key: this });
            return text || 'The drawing does not fit in this width.';
        });
        width.addEventListener('input', () => { this.#text.width = Number(width.value); shown.textContent = `${width.value} columns`; draw(); });
        panel.replaceChildren(h('div', { class: 'options' }, this.#choice('Letters', [[false, 'Unicode'], [true, 'ASCII']], this.#text.ascii, value => { this.#text.ascii = value; draw(); }), h('label', { class: 'range' }, 'Width', width, shown)), preview,
            this.#actions(this.#button('copy', 'Copy', () => this.#shell.copy(preview.textContent, 'Text copied'), true), this.#button('download', 'Save as a file', () => this.#shell.save(this.#file(state, 'txt'), preview.textContent, 'text/plain'))));
        draw();
    }

    _terminal(panel, state) {
        const get = async action => {
            const [, name, ending] = protocols.find(p => p[0] === this.#protocol);
            let sequence;
            try { sequence = await state.engine.terminal(state.source, this.#protocol); } catch (error) {
                if (!(error instanceof StaleError)) this.#shell.toast(`This did not work: ${error.message}`, true);
                return;
            }
            if (sequence) action(sequence, name, ending); else this.#shell.toast('The picture would be too large for a terminal.', true);
        };
        panel.replaceChildren(h('div', { class: 'options' }, this.#choice('Terminal', protocols.map(([id, name]) => [id, name]), this.#protocol, value => { this.#protocol = value; })),
            h('p', {}, 'The file holds the picture as the terminal reads it. Print it in a terminal that shows pictures:'), h('pre', { class: 'preview terminal short' }, `cat ${this.#file(state, 'six')}`),
            h('p', { class: 'faint' }, 'Sixel works in Windows Terminal, foot, WezTerm and others. Kitty works in kitty, Ghostty and WezTerm. iTerm2 works in iTerm2 and WezTerm.'),
            this.#actions(this.#button('download', 'Save as a file', () => get((data, name, ending) => this.#shell.save(this.#file(state, ending), data, 'application/octet-stream')), true), this.#button('copy', 'Copy the sequence', () => get((data, name) => this.#shell.copy(data, `${name} sequence copied`)))));
    }

    _mermaid(panel, state) {
        panel.replaceChildren(h('pre', { class: 'preview code-preview', tabindex: '0', 'aria-label': 'Mermaid source' }, state.source),
            this.#actions(this.#button('copy', 'Copy', () => this.#shell.copy(state.source, 'Mermaid copied'), true), this.#button('text', 'Copy for Markdown', () => this.#shell.copy(fenced(state.source), 'Markdown copied')),
                this.#button('download', 'Save as .mmd', () => this.#shell.save(this.#file(state, 'mmd'), state.source, 'text/plain')), this.#live(state)));
    }

    _csharp(panel, state, turn) {
        const preview = h('pre', { class: 'preview code-preview', tabindex: '0', 'aria-label': 'C# code' }), notes = h('div', {});
        let code = '';
        const save = this.#button('download', 'Save as .cs', () => code && this.#shell.save(this.#file(state, 'cs'), code, 'text/plain'));
        save.title = 'Save, then: dotnet run --file diagram.cs (.NET 10 SDK)';
        panel.replaceChildren(preview, notes, this.#actions(this.#button('copy', 'Copy', () => code && this.#shell.copy(code, 'C# copied'), true), save));
        this.#fill(preview, turn, async () => {
            const answer = await state.engine.csharp(state.source);
            code = answer.code ?? '';
            const list = [answer.notes ?? []].flat().filter(Boolean);
            if (list.length && turn === this.#turn) notes.replaceChildren(h('div', { class: 'notice' }, h('strong', {}, 'Good to know'), h('ul', {}, list.map(note => h('li', {}, note)))));
            return code ? csharp(code) : 'There is no C# for this diagram.';
        });
    }

    _link(panel, state, turn) {
        const field = h('textarea', { class: 'link-text', readonly: true, rows: '5', 'aria-label': 'Link' });
        panel.replaceChildren(h('p', {}, 'The link holds the whole diagram, after the # sign. Browsers do not send that part to a server, so only people who have the link can read it.'), field, h('div', { class: 'faint', id: 'link-size' }),
            this.#actions(this.#button('copy', 'Copy the link', () => this.#shell.copy(field.value, 'Link copied'), true), this.#live(state)));
        this.#fill(h('div'), turn, async () => {
            field.value = await state.toLink(state.source);
            this.#$('link-size').textContent = `${field.value.length.toLocaleString('en')} characters${field.value.length > 8000 ? '. Some chat apps cut links this long; send the Mermaid file instead.' : ''}`;
            return [];
        });
    }

    #choice(label, all, value, change) {
        const group = h('fieldset', { class: 'choice' }, h('legend', {}, label));
        const name = `choice-${label}`;
        for (const [id, text] of all) group.append(h('label', {}, h('input', { type: 'radio', name, checked: id === value, onchange: () => change(id) }), h('span', {}, text)));
        return group;
    }
}
