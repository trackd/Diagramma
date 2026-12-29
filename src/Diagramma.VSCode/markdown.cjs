// Mermaid blocks in VS Code's own Markdown preview, drawn in place by a plugin for its markdown-it. Nothing of VS Code here.
// The preview's text is made without waiting, and a refresh afterwards loads its whole page anew. So the drawing is asked for while the thread
// waits, for a moment at most; what takes longer comes with one refresh, and until then the last good drawing stands.
const { isMermaidInfo, matchDiagrams } = require('./diagrams.cjs');

const container = 'diagramma_container';
// For how long one pass over a document may hold VS Code's extensions up, in ms, and what is kept: drawings, their characters, and documents.
const patience = 400, keptDrawings = 200, keptCharacters = 32_000_000, keptDocuments = 50;

const escaped = text => String(text).replace(/[&<>"]/g, sign => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[sign]);

/** The drawing with ids of its own: a page may have the same one twice. */
const withIds = (svg, id) => svg.replace(/<[^>]*>/g, tag => tag.replace(/(\sid="|url\(#|href="#|="#)diagramma-/g, `$1${id}-`));

class MarkdownDrawings {
    #engine; #settings; #refresh; #drawings = new Map(); #characters = 0; #late = new Set(); #documents = new Map(); #passes = new WeakMap(); #lastId = 0;

    /** `settings()` gives `{enabled, theme, size, click}` as they are now; `refresh()` asks for the previews to be made again. */
    constructor(engine, settings, refresh) {
        this.#engine = engine;
        this.#settings = settings;
        this.#refresh = refresh;
    }

    /** The plugin. Others that draw Mermaid change what a code block's text becomes, or have a ::: rule before 'fence': this one is asked first in any order. */
    extend(markdown) {
        const { rules } = markdown.renderer, fence = rules.fence;
        rules.fence = (tokens, index, options, env, self) => this.#isOurs(tokens[index]) ? this.#block(tokens, index, env, self)
            : fence ? fence(tokens, index, options, env, self) : self.renderToken(tokens, index, options);
        rules[container] = (tokens, index, options, env, self) => this.#block(tokens, index, env, self);
        markdown.block.ruler.before('table', container, (state, start, end, silent) => this.#readContainer(state, start, end, silent), { alt: ['paragraph', 'reference', 'blockquote', 'list'] });
        return markdown;
    }

    #isOurs(token) { return token.type === container || token.type === 'fence' && isMermaidInfo(token.info) && this.#settings().enabled; }

    /** ::: mermaid … ::: */
    #readContainer(state, start, end, silent) {
        const lineOf = line => state.src.slice(state.bMarks[line] + state.tShift[line], state.eMarks[line]);
        if (state.sCount[start] - state.blkIndent >= 4) return false;
        const [, marks, info] = /^(:{3,})(.*)$/.exec(lineOf(start)) ?? [];
        if (!marks || !isMermaidInfo(info) || !this.#settings().enabled) return false;
        if (silent) return true;
        const closing = new RegExp(`^:{${marks.length},}\\s*$`);
        let line = start + 1, isClosed = false;
        for (; line < end; line++) {
            // The end of the quote or the list that it stands in.
            if (lineOf(line) && state.sCount[line] < state.blkIndent) break;
            if (closing.test(lineOf(line))) { isClosed = true; break; }
        }
        const token = state.push(container, 'div', 0);
        Object.assign(token, { info, markup: marks, block: true, map: [start, line], content: state.getLines(start + 1, line, state.sCount[start], true) });
        state.line = line + (isClosed ? 1 : 0);
        return true;
    }

    #block(tokens, index, env, self) {
        // All of a document's drawings at its first one: which is which is seen from their order.
        let pass = env && this.#passes.get(env);
        if (!pass) {
            pass = this.#draw(tokens.filter(token => this.#isOurs(token)), env?.currentDocument?.toString());
            if (env) this.#passes.set(env, pass);
        }
        const token = tokens[index], { size, click } = this.#settings(), { id, drawing, mistake, source } = pass.get(token) ?? this.#draw([token]).get(token);
        token.attrs = (token.attrs ?? []).filter(([name]) => name !== 'id');
        const attributes = self.renderAttrs(token).replace(/ class="/, ' class="diagramma-block '), own = /class="/.test(attributes) ? '' : ' class="diagramma-block"';
        const uri = env?.currentDocument ? ` data-uri="${escaped(env.currentDocument)}"` : '';
        const picture = drawing ? withIds(drawing.svg, id) : mistake ? `<pre><code>${escaped(source)}</code></pre>` : '';
        return `<div id="${id}"${attributes}${own}${uri} data-size="${size}" data-click="${click}">${picture}${mistake ? `<p slot="mistake" class="diagramma-mistake">${escaped(mistake)}</p>` : ''}</div>\n`;
    }

    /** What to show for each token: `{id, source, drawing, mistake}`. Without a drawing of its own, a block has the last good one that stood there. */
    #draw(tokens, uri) {
        const old = uri && this.#documents.get(uri) || [], { theme } = this.#settings(), end = performance.now() + patience;
        const sources = tokens.map(({ content }) => content.replace(/\r\n?/g, '\n').replace(/\n$/, '')), matches = matchDiagrams(old.map(({ source }) => source), sources);
        const blocks = sources.map((source, i) => {
            const last = old[matches[i]];
            const found = this.#drawingOf(source, theme, end), error = found?.diagnostics.find(({ severity }) => severity === 'error');
            const drawing = found?.svg && !error ? found : last?.drawing ?? (found?.svg ? found : null);
            return { id: last?.id ?? `diagramma-${++this.#lastId}`, source, drawing, mistake: error && `Line ${(tokens[i].map?.[0] ?? -1) + 1 + error.line}: ${error.message}` };
        });
        if (uri) {
            this.#documents.delete(uri);
            this.#documents.set(uri, blocks);
            if (this.#documents.size > keptDocuments) this.#documents.delete(this.#documents.keys().next().value);
        }
        return new Map(tokens.map((token, i) => [token, blocks[i]]));
    }

    /** What the engine says of the source, or undefined while it is on its way. */
    #drawingOf(source, theme, end) {
        const key = `${theme} ${source}`, kept = this.#drawings.get(key);
        if (kept) {
            this.#drawings.delete(key);
            this.#drawings.set(key, kept);
            return kept;
        }
        if (this.#late.has(key)) return undefined;
        this.#late.add(key);
        const drawn = this.#engine.renderNow(source, { theme }, end - performance.now(), result => {
            this.#keep(key, result);
            if (!this.#late.size) this.#refresh();
        });
        if (drawn) this.#keep(key, drawn);
        return drawn ?? undefined;
    }

    #keep(key, result) {
        this.#late.delete(key);
        const { svg, diagnostics } = result ?? { svg: '', diagnostics: [{ severity: 'error', line: 1, message: 'The engine stopped. Change the diagram to try again.' }] };
        this.#drawings.set(key, { svg, diagnostics });
        this.#characters += svg.length;
        for (const [oldest, { svg }] of this.#drawings) {
            if (this.#drawings.size <= keptDrawings && this.#characters <= keptCharacters || oldest === key) break;
            this.#drawings.delete(oldest);
            this.#characters -= svg.length;
        }
    }
}

module.exports = { MarkdownDrawings };
