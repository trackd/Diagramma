// The Share menu: the link, the picture with the link behind it, and HTML for a page of one's own. Nothing is sent anywhere; all of it goes to the clipboard.
import { h } from './dom.mjs';

const escaped = text => text.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);

/** The bytes as a `data:` address, in pieces: a call takes only so many arguments. */
function dataAddress(bytes, type) {
    let text = '';
    for (let at = 0; at < bytes.length; at += 0x8000) text += String.fromCharCode(...bytes.subarray(at, at + 0x8000));
    return `data:${type};base64,${btoa(text)}`;
}

export const pictureHtml = ({ svg, width, height }, name) =>
    `<img src="${dataAddress(new TextEncoder().encode(svg), 'image/svg+xml')}" width="${width}" height="${height}" alt="${escaped(name)}">`;

export const editorHtml = (source, name) => `<script type="module" src="/diagramma-editor/diagramma-editor.mjs"></script>
<diagramma-editor file-name="${escaped(name)}" value="${escaped(source)}"></diagramma-editor>
`;

export class ShareMenu {
    #shell; #state;

    /** `state()` gives a promise of {source, name, drawn, engine, toLink, includeSource}; `drawn` is null when the source has no drawing. */
    constructor(shell, state) {
        this.#shell = shell;
        this.#state = state;
    }

    open(anchor) {
        const entry = (name, about, action) => this.#shell.item(h('span', { class: 'told' }, name, h('span', { class: 'faint' }, about)), action);
        this.#shell.openMenu(anchor, h('div', { class: 'share-menu' },
            entry('Copy link', 'Opens the whole diagram, including comments, in the live editor', () => this.copyLink()),
            entry('Copy picture with link', 'For a chat, a mail or a document', () => this.#copyPicture()),
            h('div', { class: 'menu-title' }, 'HTML for your own page'),
            entry('Copy as a picture', 'An img tag that holds the drawing', () => this.#copyHtml()),
            entry('Copy as an editor', 'A tag with this diagram; your page needs the editor’s files', () => this.#copyEditor())), { label: 'Share' });
    }

    async copyLink() {
        const { source, toLink } = await this.#state();
        try {
            await this.#shell.copy(await toLink(source), 'Link copied. It holds the whole diagram.');
        } catch (error) {
            this.#shell.toast(error.message, true);
        }
    }

    // The browser wants to be asked at once, with what is still being made as promises.
    async #copyPicture() {
        const made = this.#state().then(async ({ source, name, drawn, engine, toLink }) => {
            if (!drawn) throw new Error(noDrawing);
            const [link, png] = await Promise.all([toLink(source), engine.png(source, 2, 'theme', false)]);
            if (!png.length) throw new Error('The picture would be too large.');
            return { link, png, html: `<a href="${escaped(link)}"><img src="${dataAddress(png, 'image/png')}" width="${drawn.width}" height="${drawn.height}" alt="${escaped(name)}"></a>` };
        });
        const blob = (type, of) => made.then(all => new Blob([of(all)], { type }));
        try {
            await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob('image/png', all => all.png), 'text/html': blob('text/html', all => all.html), 'text/plain': blob('text/plain', all => all.link) })]);
            this.#shell.toast('Picture copied. A click on it opens the diagram, where the program keeps links on pictures.', false, null, 4500);
        } catch {
            const wrong = await made.then(() => 'The browser does not let the page copy pictures. Copy the link, or save the picture with Export.', error => error.message);
            this.#shell.toast(wrong, true);
        }
    }

    async #copyHtml() {
        const { source, name, drawn, engine, includeSource } = await this.#state();
        if (!drawn) { this.#shell.toast(noDrawing, true); return; }
        const answer = await engine.render(source, { includeSource });
        if (!answer.svg) { this.#shell.toast(noDrawing, true); return; }
        const html = pictureHtml(answer, name);
        await this.#shell.copy(html, `HTML copied, ${Math.max(1, Math.round(html.length / 1024))} kB.`);
    }

    async #copyEditor() {
        const { source, name } = await this.#state();
        await this.#shell.copy(editorHtml(source, name), 'HTML copied. Put the editor’s files where its first line says.');
    }
}
const noDrawing = 'The code has a mistake, so there is no picture of it.';
