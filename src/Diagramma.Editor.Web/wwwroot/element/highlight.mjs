// Colours for one line at a time. A token is [start, end, class]; the classes are in editor.css.

const words = new Set(('flowchart graph subgraph end direction classDef class click style linkStyle sequenceDiagram participant actor create destroy box loop alt '
    + 'else opt par and critical option break rect note Note over activate deactivate autonumber title accTitle accDescr classDiagram namespace '
    + 'stateDiagram stateDiagram-v2 state erDiagram gantt dateFormat axisFormat tickInterval excludes includes section todayMarker weekday pie showData xychart '
    + 'xychart-beta x-axis y-axis bar line horizontal mindmap root timeline journey kanban quadrantChart quadrant-1 quadrant-2 quadrant-3 '
    + 'quadrant-4 gitGraph commit branch checkout merge cherry-pick radar radar-beta axis curve max min graticule sankey sankey-beta treemap treemap-beta '
    + 'requirementDiagram requirement element block block-beta columns space architecture architecture-beta group service junction in packet packet-beta info showInfo '
    + 'C4Context C4Container C4Component C4Dynamic C4Deployment agentflow agentflow-beta flow cynefin cynefin-beta complex complicated clear chaotic confusion '
    + 'eventmodeling tf rf timeframe ui cmd command evt event rmo readmodel pcr processor data ishikawa ishikawa-beta json json-beta yaml yaml-beta '
    + 'railroad-beta railroad-ebnf railroad-ebnf-beta railroad-abnf-beta railroad-peg-beta swimlane swimlane-beta treeView treeView-beta usecase usecase-beta '
    + 'systemBoundary venn venn-beta set union text wardley wardley-beta anchor component evolve pipeline zenuml if while try catch finally return new '
    + 'LR RL TB TD BT').split(' '));

const mermaid = /(%%.*)|("(?:[^"\\]|\\.)*"?|`[^`]*`?)|(\|[^|]*\|)|(#[0-9a-fA-F]{3,8}\b)|((?:[<ox|}*.]?(?:--+|==+|-\.+-?|\.\.+|~~~)[>ox|{*.)]*)|->>?|&)|([\p{L}_][\p{L}\p{N}_]*(?:-[\p{L}\p{N}_]+)*)|(\d+(?:\.\d+)?)|([[\](){}<>:;,@]+)/gu;
const classes = ['comment', 'string', 'label', 'color', 'link', 'word', 'number', 'mark'];
const setting = /^(\s*(?:- )?)([^\s:#][^:]*)(:)(.*)$/;

const startsElement = /^\s*(?:[<ox|}*.]*(?:--|==|-\.|\.\.|~~~|->)|[[({&]|:::)/;
const later = /^(?:LR|RL|TB|TD|BT|end|in|over|horizontal|showData|as)$/;

/** The state a line starts in: 'top' before the diagram, 'front' in the block at the top, 'body' after it. */
export function nextState(state, line) {
    if (state === 'top') return line.trim() === '---' ? 'front' : line.trim() === '' ? 'top' : 'body';
    if (state === 'front') return line.trim() === '---' ? 'body' : 'front';
    return 'body';
}

/** What `key` is under `config:` in the block at the top, as a plain word; '' when it is not there. The text may be anybody's: each line is read once. */
export function configured(text, key) {
    const wanted = new RegExp(`^[ \\t]+${key}:[ \\t]*["']?([\\w-]+)`);
    let state = 'top', inside = false;
    for (let at = 0; at < text.length;) {
        let end = text.indexOf('\n', at);
        if (end < 0) end = text.length;
        const line = text.slice(at, end);
        at = end + 1;
        state = nextState(state, line);
        if (state === 'body') return '';
        if (state !== 'front' || line.trim() === '') continue;
        if (!/^[ \t]/.test(line)) inside = /^config:\s*$/.test(line);
        else if (inside) {
            const found = wanted.exec(line);
            if (found) return found[1];
        }
    }
    return '';
}

export function tokens(line, state) {
    const found = [];
    if (state === 'front' || state === 'top' && line.trim() === '---') {
        const match = setting.exec(line);
        if (!match) return line.trim() === '' ? found : [[0, line.length, /^\s*#/.test(line) ? 'comment' : 'mark']];
        const key = match[1].length, colon = key + match[2].length;
        found.push([key, colon, 'word'], [colon, colon + 1, 'mark']);
        if (match[4]) found.push([colon + 1, line.length, 'string']);
        return found;
    }
    if (line.length > 5000) return found;
    let first = true, depth = 0;
    for (const match of line.matchAll(mermaid)) {
        const kind = classes[match.slice(1).findIndex(group => group !== undefined)];
        const isWord = kind === 'word';
        const end = match.index + match[0].length;
        if (kind === 'mark') for (const c of match[0]) depth = Math.max(0, depth + ('[({'.includes(c) ? 1 : '])}'.includes(c) ? -1 : 0));
        // Words between brackets are a label. A word is only a keyword where a statement can have one: at its start, unless a link or a
        // bracket follows, or one of the few that stand after another word.
        const plain = isWord && !(depth === 0 && words.has(match[0]) && (first ? !startsElement.test(line.slice(end)) : later.test(match[0]))) || kind === 'number' && depth > 0;
        if (!plain) found.push([match.index, end, kind]);
        first = false;
    }
    return found;
}

// `#:` is what `dotnet run` reads at the top of a file.
const sharp = /(\/\/.*|^#:.*)|(\$?@?"(?:[^"\\]|\\.)*"?|'(?:[^'\\]|\\.)*')|\b(using|var|new|public|static|void|class|return|string|int|true|false|null|await|namespace|with)\b|\b(\d[\w.]*)\b|\b([A-Z]\w*)\b/gm;
const sharpClasses = ['comment', 'string', 'word', 'number', 'type'];

/** C# as DOM nodes. Raw strings (""" … """) keep one colour over their lines. */
export function csharp(code) {
    const out = document.createDocumentFragment();
    const add = (text, kind) => {
        if (!text) return;
        if (!kind) return out.append(text);
        const span = document.createElement('span');
        span.className = `t-${kind}`;
        span.textContent = text;
        out.append(span);
    };
    code.split(/("""[\s\S]*?""")/).forEach((piece, index) => {
        if (index % 2) return add(piece, 'string');
        let last = 0;
        for (const match of piece.matchAll(sharp)) {
            add(piece.slice(last, match.index));
            add(match[0], sharpClasses[match.slice(1).findIndex(group => group !== undefined)]);
            last = match.index + match[0].length;
        }
        add(piece.slice(last));
    });
    return out;
}
