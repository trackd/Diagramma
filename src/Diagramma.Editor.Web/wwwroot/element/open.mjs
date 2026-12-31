// Opens a reader's own files. They are read here, in the browser, and go nowhere.
import { h } from './dom.mjs';
import { readLiveLink } from './live.mjs';

/** The most characters that are drawn (SecurityProfile.Strict); a file may have more around its diagrams. */
const maxDiagram = 50_000;
const maxFile = 5_000_000, maxFiles = 20, maxListed = 200;
const markdown = /\.(?:md|markdown)$/i, plain = /\.(?:mmd|mermaid|txt)$/i, picture = /\.(?:svg|png)$/i;

export const fileTypes = '.mmd,.mermaid,.txt,.md,.markdown,.svg,.png';

/** Whether a text is an SVG's markup, from its start alone. */
export const isSvg = text => /^\s*<(?:svg|\?xml)[\s>]/.test(text.slice(0, 200));

// The same rules as the extension's (Diagramma.VSCode/diagrams.cjs), which needs each line's place too; a test holds the two together.
const opening = /^((?:[ \t]|>|[-*+][ \t]|\d{1,9}[.)][ \t])*)(`{3,}|~{3,}|:{3,})[ \t]*(.*)$/s;
const isMermaidInfo = info => /^\s*(?:mermaid(?![\w-])|\{\s*\.?mermaid\b)/i.test(info);
const lineEnd = /\r\n|\r|\n/;

/** The Mermaid blocks of a Markdown text: `{value, line, title}`, `line` from 1 and `title` the heading above. */
export function markdownDiagrams(text) {
    const found = [], lines = text.split(lineEnd);
    let title = '';
    for (let i = 0; i < lines.length; i++) {
        const match = opening.exec(lines[i]);
        if (!match || match[2][0] === '`' && match[3].includes('`') || match[2][0] === ':' && !isMermaidInfo(match[3])) {
            if (/^ {0,3}#{1,6}[ \t]/.test(lines[i])) title = lines[i].replace(/^[ #]+/, '').replace(/[ \t]+#*[ \t]*$/, '').slice(0, 80);
            continue;
        }
        const [, prefix, fence, info] = match, quotes = prefix.split('>').length - 1, indent = prefix.length - (prefix.lastIndexOf('>') + 1);
        const closing = new RegExp(`^[ \\t]*\\${fence[0]}{${fence.length},}[ \\t]*$`), own = [];
        let end = i + 1, closed = false;
        for (; end < lines.length; end++) {
            const line = lines[end];
            let at = 0, seen = 0;
            for (; seen < quotes; seen++) {
                const mark = /^[ \t]*>/.exec(line.slice(at));
                if (!mark) break;
                at += mark[0].length;
            }
            if (seen < quotes) break;
            if (closing.test(line.slice(at))) { closed = true; break; }
            for (let spaces = 0; spaces < indent && (line[at] === ' ' || line[at] === '\t'); spaces++) at++;
            own.push(line.slice(at));
        }
        if (isMermaidInfo(info)) found.push({ value: own.join('\n'), line: i + 1, title });
        i = closed ? end : end - 1;
    }
    return found;
}

/** The text of a file; throws for one that is no text. Windows writes UTF-16 with a mark in front. */
function decode(bytes) {
    const wide = bytes[0] === 0xFF && bytes[1] === 0xFE ? 'utf-16le' : bytes[0] === 0xFE && bytes[1] === 0xFF ? 'utf-16be' : 'utf-8';
    const text = new TextDecoder(wide, { fatal: true }).decode(bytes);
    if (text.includes('\0')) throw new TypeError('No text.');
    return text;
}

/**
 * The diagrams of one file: `{name, value, line, title}`. Throws with a message for the reader when it has none.
 * `readSource(bytes)` is the engine's: only C# looks into a picture.
 */
async function readFile(file, readSource) {
    const isMarkdown = markdown.test(file.name), isPicture = picture.test(file.name);
    if (!isMarkdown && !isPicture && !plain.test(file.name)) throw new Error(`“${file.name}” can’t be opened here: choose a .mmd, .mermaid, .txt, .md, .svg or .png file.`);
    if (file.size > maxFile) throw new Error(`“${file.name}” is too large: a file can have up to ${maxFile / 1e6} MB.`);
    if (isPicture) {
        const value = await readSource(new Uint8Array(await file.arrayBuffer()));
        if (value === null) throw new Error(`“${file.name}” holds no Mermaid text. Only pictures saved with “Keep the Mermaid text in the picture” can be opened.`);
        return [{ name: file.name.replace(/\.[^.]+$/, ''), value, line: 0, title: '' }];
    }
    let text;
    try { text = decode(new Uint8Array(await file.arrayBuffer())); } catch (error) { throw new Error(`“${file.name}” can’t be read as text.`, { cause: error }); }
    // Notes in a .txt often are Markdown; one without a block is the diagram itself.
    const blocks = isMarkdown || /\.txt$/i.test(file.name) ? markdownDiagrams(text) : [], name = file.name.replace(/\.[^.]+$/, '');
    if (blocks.length) return blocks.map(block => ({ ...block, name }));
    if (isMarkdown) throw new Error(`“${file.name}” has no Mermaid diagram: none of its code blocks says mermaid.`);
    return [{ name, value: text, line: 0, title: '' }];
}

const frontMatter = /^\s*---[ \t]*\r?\n[\s\S]*?\n[ \t]*---[ \t]*(?:\r?\n|$)/;
const kindOf = value => /^[ \t]*(?!%%|---)([A-Za-z][\w-]*)/m.exec(value.replace(frontMatter, ''))?.[1] ?? '';

// The first words of the types, as Mermaid 13 and Diagramma read them.
const headers = /^(?:flowchart(?:-elk)?|graph|swimlane|sequenceDiagram|classDiagram(?:-v2)?|stateDiagram(?:-v2)?|erDiagram|gantt|pie|xychart|mindmap|timeline|gitGraph|journey|C4(?:Context|Container|Component|Dynamic|Deployment)?|kanban|quadrantChart|radar|sankey|treemap|requirement(?:Diagram)?|architecture|block|packet|info|agentflow|cynefin|eventmodeling|ishikawa|json|yaml|railroad(?:-ebnf|-abnf|-peg|-diagram)?|treeView|usecase(?:Diagram)?|venn|wardley|zenuml)(?:-beta)?$/i;

/** Whether a text is a whole diagram, from its first word alone: behind front matter, comments and directives. */
export function isMermaid(text) {
    if (text.length > maxDiagram) return false;
    text = text.replace(frontMatter, '');
    for (let at = 0; ;) {
        at += text.slice(at).search(/\S|$/);
        if (!text.startsWith('%%', at)) return headers.test(/^[\w-]*/.exec(text.slice(at, at + 40))[0]);
        const isDirective = text[at + 2] === '{', end = text.indexOf(isDirective ? '}%%' : '\n', at + 2);
        if (end < 0) return false;
        at = end + (isDirective ? 3 : 1);
    }
}

export class Opener {
    #shell; #use; #engine; #turn = 0;

    /** `use({name, value, leftOut})` puts a diagram in the editor; `engine()` gives the engine. */
    constructor(shell, use, engine) {
        this.#shell = shell;
        this.#use = use;
        this.#engine = engine;
    }

    /** Asks for a file. The browser shows its own dialog, and only after a click or a key. */
    ask() {
        const field = h('input', { type: 'file', accept: fileTypes, multiple: true, onchange: () => this.files(field.files) });
        field.click();
    }

    /** Opens the files' diagram, or a list to choose from when there are several. True when one was opened. */
    async files(files) {
        const turn = ++this.#turn, found = [];
        try {
            // Of a few files, one that cannot be read does not hide the others.
            let wrong = null;
            for (const file of [...files].slice(0, maxFiles)) {
                try { found.push(...await readFile(file, bytes => this.#engine().readSource(bytes))); } catch (error) { wrong ??= error; }
            }
            if (turn !== this.#turn) return false;
            if (wrong && (!found.length || files.length > 1)) this.#shell.toast(wrong.message, true);
            if (found.length > 1) { this.#choose(found, files.length > 1); return false; }
            return found.length === 1 && this.#take(found[0]);
        } catch (error) {
            this.#shell.toast(error.message, true);
            return false;
        }
    }

    /** Opens pasted text: a diagram, or the Mermaid blocks of a Markdown text. */
    text(text) {
        ++this.#turn;
        const found = isMermaid(text) ? [] : text.length <= maxFile ? markdownDiagrams(text) : [];
        if (found.length > 1) { this.#choose(found, false); return false; }
        if (found.length || text.length > maxDiagram || isMermaid(text)) return this.#take({ name: found[0]?.title || 'Pasted diagram', value: found[0]?.value ?? text });
        this.#shell.toast('The pasted text is no Mermaid diagram: none begins like one, such as with flowchart or sequenceDiagram.', true);
        return false;
    }

    /** Opens the diagram of a Mermaid Live link. Its settings go into the front matter, as far as Mermaid takes them from there; the others are named. */
    async link(text) {
        const turn = ++this.#turn;
        try {
            const { code, settings, handDrawn } = await readLiveLink(text), leftOut = [];
            let value = code;
            if (value.length <= maxDiagram && value.trim()) {
                let all = null;
                try { all = JSON.parse(settings); } catch { leftOut.push('all settings, which can’t be read'); }
                if (all !== null && typeof all === 'object') {
                    // What another page made is passed on as text, never merged into an object here.
                    const answer = await this.#engine().edit(code, { op: 'settings', settings: all });
                    if (answer.error) leftOut.push('all settings'); else { value = answer.source; leftOut.push(...answer.leftOut ?? []); }
                }
                if (handDrawn) leftOut.push('the hand-drawn look');
            }
            return turn === this.#turn && this.#take({ name: 'From Mermaid Live', value, leftOut });
        } catch (error) {
            if (turn === this.#turn) this.#shell.toast(error.message, true);
            return false;
        }
    }

    #take({ name, value, leftOut = [] }) {
        value = value.replace(/\r\n?/g, '\n');
        if (value.length > maxDiagram) {
            this.#shell.toast(`This diagram has ${value.length.toLocaleString('en')} characters. A diagram can have up to ${maxDiagram.toLocaleString('en')}.`, true);
            return false;
        }
        if (!value.trim()) { this.#shell.toast('This diagram is empty.', true); return false; }
        this.#use({ name, value, leftOut });
        // Behind the page's own answer to the event, which may load another text.
        if (leftOut.length) this.#shell.toast(`The diagram is open. Left out of its settings: ${leftOut.slice(0, 6).join(', ')}${leftOut.length > 6 ? ` and ${leftOut.length - 6} more` : ''}.`, false, null, 9000);
        return true;
    }

    #choose(found, several) {
        const shell = this.#shell, shown = found.slice(0, maxListed);
        shell.shutMenu(false);
        shell.openMenu(shell.$('open'), h('div', { class: 'open-list' },
            h('div', { class: 'menu-title' }, `${found.length} diagrams. Which one?${found.length > shown.length ? ` The first ${maxListed} are here.` : ''}`),
            shown.map((one, i) => {
                const title = one.title || `Diagram ${i + 1}`;
                return shell.item([h('span', {}, title), h('span', { class: 'faint' }, [kindOf(one.value).slice(0, 24), several && one.name.slice(0, 24), one.line && `line ${one.line}`].filter(Boolean).join(', '))],
                    () => this.#take({ name: one.title || one.name, value: one.value }), { label: `${title}, line ${one.line}` });
            })), { label: 'Diagrams in the file' });
    }
}
