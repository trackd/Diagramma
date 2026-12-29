// The diagrams in a document's text, and where their places are in it. Nothing of VS Code here.

/** One diagram: its source with `\n` as the end of a line, and for each of its lines how much of the document's line stands before it. */
class Diagram {
    #starts = [0];

    /** `first` is the document's line where the source starts, `line` to `end` the lines that belong to the diagram, fences included. */
    constructor(lines, { first = 0, before = null, line = first, end = first + lines.length - 1 } = {}) {
        this.source = lines.join('\n');
        this.first = first;
        this.before = before;
        this.line = line;
        this.end = end;
        for (const text of lines) this.#starts.push(this.#starts.at(-1) + text.length + 1);
        this.#starts.pop();
    }

    /** A place in the source, as line and character of the document. */
    placeOf(offset) {
        let low = 0, high = this.#starts.length - 1;
        while (low < high) {
            const middle = (low + high + 1) >> 1;
            if (this.#starts[middle] <= offset) low = middle; else high = middle - 1;
        }
        return { line: this.first + low, character: offset - this.#starts[low] + (this.before?.[low] ?? 0) };
    }

    /** A place in the document, as an offset in the source; one on a fence is at the source's start or end. */
    offsetOf({ line, character }) {
        const at = line - this.first;
        if (at < 0) return 0;
        if (at >= this.#starts.length) return this.source.length;
        const end = at + 1 < this.#starts.length ? this.#starts[at + 1] - 1 : this.source.length;
        return Math.min(end, this.#starts[at] + Math.max(0, character - (this.before?.[at] ?? 0)));
    }

    holds(line) { return line >= this.line && line <= this.end; }
}

const linesOf = text => text.split(/\r\n|\r|\n/);

const fileDiagram = text => new Diagram(linesOf(text));

// What may stand before a fence: spaces, quote marks and the marks of a list.
const opening = /^((?:[ \t]|>|[-*+][ \t]|\d{1,9}[.)][ \t])*)(`{3,}|~{3,})[ \t]*(.*)$/;

/** The mermaid blocks of a Markdown text, in order. A block without its closing fence goes on to the end of its quote or of the text. */
function markdownDiagrams(text) {
    const found = [], lines = linesOf(text);
    for (let i = 0; i < lines.length; i++) {
        const match = opening.exec(lines[i]);
        if (!match || match[2][0] === '`' && match[3].includes('`')) continue;
        const [, prefix, fence, info] = match, quotes = prefix.split('>').length - 1;
        const closing = new RegExp(`^[ \\t]*\\${fence[0]}{${fence.length},}[ \\t]*$`);
        // The spaces that a line of the block may lose: as many as stand before the fence, behind the last quote mark.
        const indent = prefix.length - (prefix.lastIndexOf('>') + 1);
        const own = [], before = [];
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
            before.push(at);
        }
        if (/^(?:mermaid(?![\w-])|\{\s*\.?mermaid\b)/i.test(info))
            found.push(new Diagram(own.length ? own : [''], { first: i + 1, before, line: i, end: closed ? end : end - 1 }));
        i = closed ? end : end - 1;
    }
    return found;
}

module.exports = { Diagram, fileDiagram, markdownDiagrams };
