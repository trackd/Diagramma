// Changing the diagram with the mouse and the keyboard. Nothing here writes Mermaid: a change is a request to C#, whose answer is the new text.
import { button, h } from './dom.mjs';
import { icon, linePicture, shapePicture } from './icons.mjs';
import { edgeOf, landing } from './landing.mjs';
import { ValueDrag, gripPoint, nudged, shown, written } from './values.mjs';

const ns = 'http://www.w3.org/2000/svg';
const colors = [['Red', '#ffd9d4'], ['Orange', '#ffe4c4'], ['Yellow', '#fff3bf'], ['Green', '#d3f2d9'], ['Teal', '#c9f1ea'], ['Blue', '#d3e5ff'], ['Purple', '#e6dcff'], ['Grey', '#e3e8ee']];
// What the palette shows before "More": the shapes people reach for most.
const paletteSize = 8;
// What a statement takes, as C# says it for the types whose elements are their statements.
const can = { rename: 1, remove: 2, add: 4, up: 8, down: 16, connect: 32, inside: 64, into: 128, form: 256 };
// What the forms of an element are called, where they are not its kind.
const formWords = { block: 'Shape', agentflow: 'Shape', mindmap: 'Shape', architecture: 'Icon' };
// What a link that ends beside every element makes there, where that is not the first in the bar. A Cynefin domain is one of five.
const nextKinds = { c4: 'System', usecase: 'usecase', agentflow: 'action', eventmodeling: 'cmd', cynefin: null };
// Types whose elements stand in one another: Enter writes one beside the selection, Tab one in it.
const nested = new Set(['mindmap', 'treeview', 'treemap', 'ishikawa', 'kanban', 'timeline', 'journey', 'gantt']);
const messages = { sequence: 'Message', class: 'Relation', state: 'Transition', er: 'Relation' };

// What an empty drawing begins with, where the first in the bar has to stand in something.
const firstKinds = { mindmap: 'root', kanban: 'column', ishikawa: 'problem', cynefin: 'complex' };

const isFlow = type => type === 'flowchart' || type === 'swimlane';
const contains = (outer, inner) => !!inner && inner.x >= outer.x - 2 && inner.y >= outer.y - 2 && inner.x + inner.w <= outer.x + outer.w + 2 && inner.y + inner.h <= outer.y + outer.h + 2;
const overlap = (box, x, y, w, h) => Math.max(0, Math.min(box.x + box.w, x + w) - Math.max(box.x, x)) * Math.max(0, Math.min(box.y + box.h, y + h) - Math.max(box.y, y));
const centre = part => ({ x: part.x + part.w / 2, y: part.y + part.h / 2 });

export class Designer extends EventTarget {
    #shell; #view; #attempt; #stage; #palette; #tools; #details; #marks; #handles; #edit; #model = null; #parts = []; #selected = null; #hover = null; #drag = null; #next = null; #renaming = null;
    #partOf = new Map(); #thingOf = new Map();

    /** `edit(change)` asks C#, puts the new text in place, draws it and gives the answer; `attempt(change)` gives the drawing it would make, or null. */
    constructor(shell, view, edit, attempt) {
        super();
        this.#shell = shell;
        this.#view = view;
        this.#edit = edit;
        this.#attempt = attempt;
        this.#stage = shell.$('stage');
        this.#palette = shell.$('palette');
        this.#tools = shell.$('tools');
        this.#details = shell.$('details');
        this.#marks = this.#stage.querySelector('.marks');
        this.#handles = shell.$('handles');
        const stage = this.#stage;
        view.addEventListener('moved', () => this.#paint());
        view.addEventListener('pinch', () => this.#dropDrag());
        // A click needs no frame around the drawing; the keyboard does.
        stage.addEventListener('pointerdown', () => stage.classList.add('by-mouse'), true);
        stage.addEventListener('keydown', event => { if (event.key === 'Tab' || event.target === stage && event.key.startsWith('Arrow')) stage.classList.remove('by-mouse'); }, true);
        stage.addEventListener('blur', () => stage.classList.remove('by-mouse'));
        stage.addEventListener('pointerdown', event => this.#down(event));
        stage.addEventListener('pointermove', event => this.#move(event));
        stage.addEventListener('pointerup', event => this.#up(event));
        stage.addEventListener('pointercancel', () => this.#dropDrag());
        stage.addEventListener('pointerleave', () => { if (!this.#drag) this.#setHover(null); });
        stage.addEventListener('dblclick', event => {
            const thing = this.#thingAt(event);
            if (thing && !this.#isOwn(event.target)) { this.select(thing); this.rename(); }
        });
        stage.addEventListener('keydown', event => this.#key(event));
    }

    /** The editor got wider or narrower: the panel has its own column in a wide one. */
    resize() { this.#showDetails(); }

    get model() { return this.#model; }
    /** What an empty drawing can begin with. */
    get firsts() {
        const { kinds = [], elements = [], type } = this.#model ?? {};
        if (!this.editable && !this.items || elements.length) return [];
        const only = kinds.find(kind => kind.id === firstKinds[type]);
        return only ? [only] : kinds.slice(0, 4);
    }
    get editable() { return this.#model?.editable === true && !this.#paused; }
    /** The type has no boxes and links to edit here: its elements are its statements, and each says what it takes. */
    get items() { return this.#model?.items === true && !this.#paused; }
    #paused = false;

    #can(what, thing = this.#selected) {
        if (!thing || this.#isPart(thing)) return false;
        if (this.items && what === 'remove' && this.#linkOf(thing)) return true;
        if (this.items) return this.#isLink(thing) ? what === 'remove' || what === 'rename' && this.#model.type !== 'eventmodeling' : (thing.actions & can[what]) !== 0;
        return this.editable && (what !== 'connect' || !this.#isLink(thing) && !this.#isGroup(thing) && thing.kind !== 'end');
    }
    /** The link that a thing is: itself, or the one that its statement writes. */
    #linkOf(thing) {
        if (!thing || this.#isLink(thing)) return thing ?? null;
        return this.items && !(thing.actions & can.connect) ? this.#links().find(l => l.span.start === thing.span.start && l.span.length === thing.span.length) ?? null : null;
    }
    // What a link at this thing joins: itself, or what it stands in, as an item in a domain.
    #end(thing) {
        while (thing && !this.#can('connect', thing)) thing = this.items ? this.#elements().find(e => e.id === thing.group) : null;
        return thing ?? null;
    }
    #thingOfLink(link) { return this.items && link ? this.#elements().find(e => this.#linkOf(e) === link) ?? link : link; }

    /** The code has a mistake: nothing can be changed by mouse, but the palette keeps its place. */
    pause() {
        if (this.#drag?.kind === 'value') this.#letGo();
        this.#paused = true;
        this.#partOf = new Map();
        this.#thingOf = new Map();
        this.#hover = null;
        this.#set(null, false);
        for (const node of this.#palette.querySelectorAll('button')) node.disabled = true;
    }
    get selected() { return this.#selected; }

    /** Brings what is selected into view. */
    reveal() {
        const part = this.#partOf.get(this.#selected);
        if (part) this.#view.reveal(part);
    }

    /** What an outsider may know of a thing. */
    about(thing) { return { kind: this.#isLink(thing) || thing.partKind === 'edge' || this.items && thing.kind === 'link' ? 'link' : this.#isGroup(thing) || thing.partKind === 'group' ? 'group' : 'element', id: thing.id ?? null }; }

    /** A new drawing. The selection stays on the same element when there still is one. */
    update(model, parts, source = '') {
        const old = this.#selected, known = new Set(this.#model?.elements.map(e => e.id)), type = this.#model?.type;
        const pending = this.#next, paused = this.#paused;
        if (this.#drag?.kind === 'value') this.#letGo();
        this.#next = null;
        this.#paused = false;
        this.#model = model;
        this.#source = source;
        this.#parts = parts;
        this.#shapeOf = new Map();
        this.#inTheWay = null;
        this.#join();
        for (const thing of this.items ? new Set([...this.#elements(), ...this.#things()]) : this.#things()) thing.range = rangeOf(thing, source);
        if (paused || type !== model?.type || this.#palette.hidden === (this.editable || this.items)) this.#showPalette();
        let next = null;
        if (pending && model) {
            if (pending.item) next = this.#written(pending);
            else if (pending.id) next = [...this.#elements(), ...this.#groups()].find(e => e.id === pending.id) ?? null;
            else if (pending.element) next = this.#elements().find(e => !known.has(e.id)) ?? null;
            else if (pending.link) next = this.#links().find(l => l.span.start <= pending.at && l.span.start + l.span.length >= pending.at) ?? this.#links().at(-1) ?? null;
            if (pending.link) next = this.#thingOfLink(next);
        }
        next ??= old && this.#same(old);
        this.#hover = null;
        this.#set(next ?? null, false);
        if (pending?.rename && next && this.#can('rename', next)) this.rename();
    }

    #elements() { return this.#model?.elements ?? []; }
    #links() { return this.#model?.links ?? []; }
    #groups() { return (this.#model?.groups ?? []).filter(group => !this.#elements().some(e => e.id === group.id)); }
    #isLink(thing) { return thing?.index !== undefined; }
    #isGroup(thing) { return !!thing && this.#model?.groups?.includes(thing); }
    #isPart(thing) { return thing?.partOnly === true; }

    #same(old) {
        if (this.#isPart(old)) return this.#things().find(t => t.id === old.id && t.partKind === old.partKind);
        if (this.#isLink(old)) {
            const link = this.#links().find(l => l.index === old.index);
            return link && (link.from === old.from && link.to === old.to || link.from === old.to && link.to === old.from) ? link : this.#links().find(l => l.from === old.from && l.to === old.to);
        }
        return this.#elements().find(e => e.id === old.id) ?? this.#groups().find(g => g.id === old.id);
    }

    // The statement that an edit wrote or moved.
    #written({ at = -1, length = 0, item }) {
        const all = this.#elements();
        if (item.kind) return all.find(e => e.kind === item.kind && e.label === item.label && e.span.start >= at && e.span.start <= at + length) ?? null;
        return all.find(e => e.labelSpan.length && e.labelSpan.start === at) ?? all.find(e => e.span.start === at) ?? this.#around(at, 0);
    }

    // The smallest statement that holds a piece of the text.
    #around(start, length) {
        let best = null;
        for (const element of this.#elements()) {
            const { span } = element;
            if (span.start <= start && span.start + span.length >= start + length && (!best || span.length <= best.span.length)) best = element;
        }
        return best;
    }

    // The engine's parts and the model's elements are two lists of the same things: joined by id, and links by their place in the text.
    #join() {
        this.#partOf = new Map();
        this.#thingOf = new Map();
        const pair = (thing, part) => {
            if (!part) return;
            if (!this.#partOf.has(thing)) this.#partOf.set(thing, part);
            this.#thingOf.set(part, thing);
        };
        if (this.editable) {
            for (const element of [...this.#elements(), ...this.#groups()])
                for (const part of this.#parts) if (part.kind !== 'edge' && part.id === element.id && !this.#thingOf.has(part)) pair(element, part);
            const edges = this.#parts.filter(part => part.kind === 'edge'), left = [];
            for (const link of this.#links()) {
                const part = edges.find(e => !this.#thingOf.has(e) && e.start === link.span.start && e.length === link.span.length)
                    ?? edges.find(e => !this.#thingOf.has(e) && e.start === link.span.start);
                if (part) pair(link, part); else left.push(link);
            }
            // Links that share a statement (`a & b --> c`) are drawn in the order they are written.
            for (const link of left) pair(link, edges.find(e => !this.#thingOf.has(e) && e.start < link.span.start + link.span.length && e.start + e.length > link.span.start));
        } else if (this.items) {
            // A part is drawn for a statement, for the start of one, or for something in one.
            const exact = new Map(), first = new Map();
            for (const element of this.#elements()) {
                exact.set(`${element.span.start} ${element.span.length}`, element);
                if (!first.has(element.span.start)) first.set(element.span.start, element);
            }
            const left = this.#parts.filter(part => part.length > 0 && (!exact.has(`${part.start} ${part.length}`) || (pair(exact.get(`${part.start} ${part.length}`), part), false)));
            const inside = left.filter(part => !first.has(part.start) || (pair(first.get(part.start), part), false));
            for (const part of inside) { const element = this.#around(part.start, part.length); if (element) pair(element, part); }
            // Links that the engine gives no place in the text for are drawn in the order they are written.
            const written = new Set(this.#elements().map(e => this.#linkOf(e)));
            const bare = this.#parts.filter(part => part.kind === 'edge' && part.length === 0);
            const open = [...this.#elements().filter(e => e.kind === 'link'), ...this.#links().filter(l => !written.has(l))].filter(e => !this.#partOf.has(e));
            if (bare.length === open.length) open.forEach((element, i) => pair(element, bare[i]));
            this.#joinWords(pair);
        } else {
            for (const part of this.#parts) pair({ partOnly: true, id: part.id, partKind: part.kind, label: part.id, span: { start: part.start, length: part.length } }, part);
        }
    }

    // The engine gives no part for a section, an axis or a title. Its words in the drawing are one, unless they are those of another statement.
    #joinWords(pair) {
        const words = this.#view.words(), taken = new Set(), made = [];
        if (!words.length || words.length > 3000) return;
        const same = text => plain(text).replace(/\s+/g, '').toLowerCase();
        if (this.#model.type === 'sankey') {
            // A node is a narrow bar, with its name and value beside it: both are the node.
            for (const word of words) {
                const node = this.#elements().find(e => e.kind === 'node' && word.text.startsWith(plain(e.label)) && /^\s*[\d.,]*$/.test(word.text.slice(plain(e.label).length)) && this.#partOf.has(e));
                if (!node) continue;
                const part = { ...this.#partOf.get(node), x: word.x, y: word.y, w: word.w, h: word.h };
                made.push(part);
                pair(node, part);
            }
            if (made.length) this.#view.add(made);
            return;
        }
        const places = new Map();
        for (const word of words) places.set(same(word.text), [...places.get(same(word.text)) ?? [], word]);
        const owned = [...this.#partOf].map(([thing, part]) => [same(thing.label), part]);
        for (const element of this.#elements()) {
            // The names in a union are those of its sets, which have parts.
            if (this.#partOf.has(element) || !element.label || element.kind === 'name') continue;
            const label = same(element.label);
            const word = places.get(label)?.find(w => !taken.has(w) && !owned.some(([text, part]) => text === label && contains(part, w)));
            if (!word) continue;
            taken.add(word);
            const part = { kind: 'node', id: element.id, start: element.span.start, length: element.span.length, x: word.x, y: word.y, w: word.w, h: word.h };
            made.push(part);
            pair(element, part);
        }
        if (made.length) this.#view.add(made);
    }

    #things() { return [...this.#partOf.keys()]; }

    #thingAt(event, wanted = () => true) {
        const point = this.#view.fromEvent(event);
        if (this.items && this.#model.type === 'pie') return this.#sliceAt(point);
        const part = this.#view.partAt(point, p => this.#thingOf.has(p) && wanted(this.#thingOf.get(p)));
        return part ? this.#thingOf.get(part) : null;
    }

    // The boxes of slices lie over each other: it is the slice itself that counts, or its row of the legend.
    #sliceAt({ x, y }) {
        for (const [thing, part] of this.#partOf) {
            const shape = this.#shapes(part);
            if (shape?.path.isPointInFill(new DOMPoint(x, y).matrixTransform(shape.to.inverse()))) return thing;
        }
        const row = this.#view.words().find(word => x > word.x - 24 && x < word.x + word.w && y > word.y && y < word.y + word.h);
        return row ? this.#things().find(thing => row.text.startsWith(plain(thing.label))) ?? null : null;
    }

    #isOwn(target) { return target instanceof Element && target.closest('#tools, #handles, .rename, #empty') !== null; }

    /** The smallest thing whose text holds a place in the code. */
    thingAtText(offset) {
        let best = null;
        // A statement that the drawing has no part for, such as an axis, is found in the code alone.
        for (const thing of this.items ? this.#elements() : this.#things()) {
            const { start, length } = thing.range;
            if (length === 0 || offset < start || offset > start + length) continue;
            if (!best || length < best.range.length) best = thing;
        }
        return best;
    }

    select(thing) { this.#set(thing, true); }
    /** From the code pane: shown, but the code keeps its own selection. */
    selectQuietly(thing) { if (thing !== this.#selected) this.#set(thing, false); }

    #set(thing, tell) {
        const changed = thing !== this.#selected;
        if (!thing) this.#details.classList.remove('is-open');
        this.#selected = thing;
        if (changed || !thing) this.#endRename(false);
        this.#showDetails();
        this.#paint();
        this.#showTools();
        if (tell) {
            if (thing) this.#shell.say(this.#describe(thing));
            this.dispatchEvent(new CustomEvent('select', { detail: thing }));
        }
    }

    #name(id) { const element = this.#elements().find(e => e.id === id); return element?.label || (this.items && element ? this.#kindName(element.kind) : id); }
    #describe(thing) {
        if (this.#isPart(thing)) return `${thing.partKind === 'edge' ? 'Link' : ''} ${thing.label}`.trim();
        if (this.#isLink(thing)) return `${this.#linkWord()} from ${plain(this.#name(thing.from))} to ${plain(this.#name(thing.to))}${thing.label ? `, ${plain(thing.label)}` : ''}`;
        return `${this.#isGroup(thing) ? 'Group' : this.#kindName(thing.kind)} ${plain(thing.label || (this.items ? '' : thing.id))}`.trim();
    }
    #kindName(id) { return this.#model.kinds.find(k => k.id === id)?.name ?? { start: 'Start', end: 'End' }[id] ?? (this.items ? id[0].toUpperCase() + id.slice(1) : 'Element'); }
    #linkWord() { return messages[this.#model?.type] ?? 'Link'; }

    // ---- What is drawn over the drawing ----

    #setHover(thing) {
        if (thing === this.#hover) return;
        this.#hover = thing;
        this.#stage.classList.toggle('over', thing !== null);
        this.#paint();
        this.dispatchEvent(new CustomEvent('hover', { detail: thing }));
    }

    #outline(thing, name) {
        const part = this.#partOf.get(thing);
        if (!part) return [];
        const line = part.kind === 'edge' ? this.#view.lineOf(part) : null;
        if (line) {
            const node = document.createElementNS(ns, 'polyline');
            node.setAttribute('points', line.map(p => this.#view.toPane(p.x, p.y)).map(p => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' '));
            node.setAttribute('class', `${name} is-line`);
            return [node];
        }
        const shape = this.#shapes(part);
        if (shape) {
            const node = document.createElementNS(ns, 'path');
            node.setAttribute('d', shape.d);
            node.setAttribute('transform', this.#view.transformOf(shape));
            node.setAttribute('class', `${name} is-shape`);
            return [node];
        }
        const box = this.#view.boxOf(part), node = document.createElementNS(ns, 'rect'), room = 4;
        for (const [key, value] of Object.entries({ x: box.x - room, y: box.y - room, width: box.w + 2 * room, height: box.h + 2 * room, rx: 5, class: name })) node.setAttribute(key, value);
        return [node];
    }

    #paint() {
        const marks = [];
        if (this.#hover && this.#hover !== this.#selected) marks.push(...this.#outline(this.#hover, 'hover'));
        if (this.#selected && this.#drag?.kind !== 'value') marks.push(...this.#outline(this.#selected, 'selected'));
        if (this.#drag?.kind === 'value' && this.#drag.moved) marks.push(...this.#outline(this.#drag.thing, 'selected'));
        if (this.#drag?.target) marks.push(...this.#outline(this.#drag.target, 'target'));
        if (this.#drag?.landing) marks.push(...this.#landingMarks(this.#drag.landing));
        if (this.#drag?.line) {
            const { from, to } = this.#drag.line, node = document.createElementNS(ns, 'path');
            const a = this.#view.toPane(from.x, from.y), b = this.#view.toPane(to.x, to.y);
            node.setAttribute('d', `M${a.x},${a.y}L${b.x},${b.y}`);
            node.setAttribute('class', 'live');
            marks.push(node, arrow(a, b));
        }
        this.#marks.replaceChildren(...marks);
        this.#placeHandles();
        this.#placeTools();
        this.#placeRename();
    }

    // Where what is dragged goes: a line beside another, or a frame around what it goes into.
    #landingMarks({ at, side }) {
        if (!at || !side) {
            if (at) return this.#outline(at, 'target');
            const { x, y, w, h: height } = this.#view.bounds, node = document.createElementNS(ns, 'rect');
            for (const [key, value] of Object.entries({ x, y, width: w, height, rx: 5, class: 'target' })) node.setAttribute(key, value);
            return [node];
        }
        const [x1, y1, x2, y2] = edgeOf(this.#view.boxOf(this.#partOf.get(at)), side), node = document.createElementNS(ns, 'path');
        node.setAttribute('d', `M${x1},${y1}L${x2},${y2}`);
        node.setAttribute('class', 'landing');
        return [node];
    }
    #landingWords({ parent, at, side, isOut }) {
        if (isOut) return 'Out of the group';
        const name = thing => { const text = plain(thing.label) || this.#kindName(thing.kind); return text.length > 40 ? `${text.slice(0, 39)}…` : text; };
        return side ? `${side === 'top' || side === 'left' ? 'Before' : 'After'} ${name(at)}` : parent ? `Into ${name(parent)}` : 'To the top level';
    }

    #placeHandles() {
        const owner = this.#drag ? null : this.#end(this.#hover) ?? this.#selected;
        const part = this.#can('connect', owner) && this.#partOf.get(owner), grips = [...this.#gripNodes(), this.#insertNode()].filter(Boolean);
        if (!part || this.#renaming) { this.#setHandles(grips); return; }
        const box = this.#view.boxOf(part);
        const places = this.#model.type === 'sequence'
            ? [[box.x + box.w / 2, Math.max(box.y + Math.min(box.h, this.#headHeight(part) * this.#view.zoom) + 12, Math.min(this.#lifeY ?? 0, box.y + this.#lifeEnd() * this.#view.zoom))]]
            : [[box.x + box.w / 2, box.y - 13], [box.x + box.w + 13, box.y + box.h / 2], [box.x + box.w / 2, box.y + box.h + 13], [box.x - 13, box.y + box.h / 2]];
        const before = this.#sideBefore(owner), isMessage = this.#model.type === 'sequence', what = isMessage ? 'send a message' : 'add a connected one';
        this.#setHandles([...grips, ...places.map(([x, y], side) => {
            const adds = nextKinds[this.#model.type] !== null, isBefore = side === before;
            const node = h('span', { class: `handle${adds ? ' is-plus' : ''}`, title: adds ? `Click: ${what}${isBefore ? ' before it' : ''}. Drag to another: connect` : 'Drag to another element to connect', 'aria-hidden': 'true' }, adds ? icon('plus') : null);
            if (isBefore) node.dataset.before = '';
            node.style.left = `${x}px`;
            node.style.top = `${y}px`;
            node.dataset.id = owner.id;
            return node;
        })]);
    }

    // The side that links come in from, as a place in the list of handles: what is added there comes before.
    #sideBefore(owner) {
        const { type, direction } = this.#model;
        if (!this.editable || type === 'sequence' || owner.kind === 'start') return -1;
        return { LR: 3, RL: 1, BT: 2 }[direction] ?? 0;
    }

    // In the middle of a link, or beside its label: puts a step in it.
    #insertNode() {
        const link = [this.#hover, this.#selected].find(thing => this.#isLink(thing)), part = this.#partOf.get(link);
        if (!part || !this.editable || !isFlow(this.#model.type) && this.#model.type !== 'state' || this.#drag || this.#renaming) return null;
        const line = this.#view.lineOf(part)?.map(p => this.#view.toPane(p.x, p.y));
        const place = line && along(line, link.label ? 0.16 : 0.5);
        if (!place || place.length < 26) return null;
        const node = h('button', { type: 'button', class: 'insert', tabindex: '-1', title: 'Put a step in between', 'aria-label': 'Put a step in between', onclick: () => this.insert(link) }, icon('plus'));
        node.style.left = `${place.x}px`;
        node.style.top = `${place.y}px`;
        return node;
    }

    /** A new element between the two that a link joins, as one step to undo. The line keeps its kind, and its first half the label. */
    async insert(link) {
        const { from, to, kind, label } = link, ends = this.#elements().filter(e => e.id === from || e.id === to);
        const group = ends.every(e => e.group === ends[0].group) ? ends[0]?.group ?? undefined : undefined;
        const known = new Set(this.#elements().map(e => e.id)), type = this.#model.kinds[0].id;
        if (!await this.#change({ op: 'add', kind: type, label: this.#freshLabel(type), group }, { element: true })) return false;
        const added = this.#elements().find(e => !known.has(e.id));
        const old = this.#links().find(l => l.from === from && l.to === to && l.kind === kind && l.label === label);
        if (!added || !old) return false;
        for (const change of [{ op: 'deleteLink', index: old.index }, { op: 'connect', from, to: added.id, kind, ...label ? { label } : {} }, { op: 'connect', from: added.id, to, kind }]) {
            const answer = await this.#edit(change, () => { }, true);
            if (answer?.error) { this.#shell.toast(answer.error, true); return false; }
        }
        this.select(this.#elements().find(e => e.id === added.id) ?? null);
        this.rename();
        return true;
    }

    // A handle that has the keyboard keeps it.
    #setHandles(nodes) {
        const focused = this.#handles.contains(this.#shell.focused) ? this.#shell.focused.dataset.grip : null;
        this.#handles.replaceChildren(...nodes);
        if (focused) (nodes.find(node => node.dataset.grip === focused) ?? this.#stage).focus({ preventScroll: true });
    }

    // ---- Values: where the drawing has an edge or a place that is one ----

    #gripNodes() {
        if (!this.items || this.#drag || this.#renaming) return [];
        const nodes = [];
        for (const thing of new Set([this.#selected, this.#hover])) {
            const part = this.#partOf.get(thing);
            for (const grip of part?.grips ?? []) {
                const place = gripPoint(grip, part, this.#view);
                // What is dragged by itself needs no handle for the mouse, only one for the keys.
                if (!place || grip.edge === '' && grip.form === 'line' && thing !== this.#selected) continue;
                const { x, y } = this.#view.toPane(place.x, place.y), names = grip.values.map(pull => pull.name), own = thing.values.filter(value => names.includes(value.name));
                const node = h('button', { type: 'button', class: `grip is-${grip.form === 'angle' ? 'rim' : grip.edge || 'body'}`, tabindex: thing === this.#selected ? '0' : '-1', role: 'slider', title: `Drag to change: ${names.join(' and ')}`,
                    'aria-label': `${names.join(' and ')} of ${this.#valueName(thing)}`, 'aria-valuenow': own[0]?.number ?? '0', 'aria-valuetext': own.map(value => `${value.name} ${value.text}`).join(', ') });
                // A bar of a few pixels still has two ends to take.
                const narrow = (grip.edge === 'left' || grip.edge === 'right') && part.grips.length > 1 && part.w * this.#view.zoom < 26 ? 7 : 0;
                node.style.left = `${x + (grip.edge === 'left' ? -narrow : narrow)}px`;
                node.style.top = `${y}px`;
                node.dataset.grip = `${thing.id} ${grip.edge}`;
                nodes.push(node);
            }
        }
        return nodes;
    }

    #gripOf(node) {
        const [, id, edge] = /^(.*) (\w*)$/s.exec(node.dataset.grip), thing = this.#elements().find(e => e.id === id);
        return thing ? { thing, grip: this.#partOf.get(thing)?.grips?.find(g => g.edge === edge) } : null;
    }

    #startValue(event, thing, grip) {
        event.preventDefault();
        this.#drag = new ValueDrag({ id: event.pointerId, thing, grip, part: this.#partOf.get(thing), view: this.#view, type: this.#model.type, from: { x: event.clientX, y: event.clientY },
            attempt: values => this.#attempt({ op: 'values', id: thing.id, values }), shown: drag => { this.#partOf.set(thing, drag.part); this.#shapeOf = new Map(); this.#paint(); this.#showValue(drag); } });
        this.#stage.setPointerCapture(event.pointerId);
    }

    #dragValue(event) {
        const drag = this.#drag;
        if (!drag.tag) {
            const x = event.clientX - drag.from.x, y = event.clientY - drag.from.y;
            if (Math.hypot(x, y) < (drag.grip.edge === '' && drag.grip.form === 'line' ? 6 : 2)) return;
            // A bar that has a place across only goes up and down as any other statement does.
            const across = drag.grip.values.some(pull => Number(pull.x)), up = drag.grip.values.some(pull => Number(pull.y));
            if (drag.grip.edge === '' && drag.grip.form === 'line' && (Math.abs(x) > Math.abs(y) ? !across : !up)) {
                this.#drag = null;
                if (!this.#isMovable(drag.thing)) { this.#view.startPan(event); return; }
                if (drag.thing !== this.#selected) this.select(drag.thing);
                this.#drag = { kind: 'move', id: event.pointerId, start: drag.from, thing: drag.thing, landing: null, moved: true };
                this.#move(event);
                return;
            }
            if (drag.thing !== this.#selected) this.select(drag.thing);
            drag.tag = h('div', { class: 'value-tag', 'aria-hidden': 'true' });
            this.#stage.append(drag.tag);
            this.#stage.classList.add(drag.grip.edge === '' ? 'is-moving' : 'is-linking');
            drag.begin();
        }
        const box = this.#stage.getBoundingClientRect();
        drag.at = { x: event.clientX - box.left, y: event.clientY - box.top };
        drag.to(event.clientX - drag.from.x, event.clientY - drag.from.y);
        this.#showValue(drag);
    }

    // Beside the pointer, and in the panel.
    #showValue(drag) {
        const given = drag.values;
        drag.tag.textContent = drag.thing.values.filter(value => given[value.name] !== undefined).map(value => `${value.name} ${shown(value, given[value.name])}`).join('  ') || 'As it was';
        drag.tag.style.left = `${Math.max(4, Math.min(drag.at.x + 14, this.#stage.clientWidth - drag.tag.offsetWidth - 4))}px`;
        drag.tag.style.top = `${Math.max(4, drag.at.y - 34)}px`;
        for (const value of drag.thing.values) {
            // A statement that is nothing but a number has it in the field for its text.
            const own = isNumber(this.#model.type, drag.thing.kind) && value === drag.thing.values[0] ? 'label' : `value-${value.name}`;
            for (const input of this.#details.querySelectorAll(`[data-key="${own}"], .is-selected [data-key$="-${value.name}"]`)) input.value = given[value.name] === undefined ? value.text : shown(value, given[value.name]);
        }
    }

    // One step to undo, however long the way was.
    async #endValue() {
        const drag = this.#drag;
        if (!drag.tag) { this.#drag = null; this.#paint(); if (drag.thing !== this.#selected || drag.grip.edge === '') this.select(drag.thing); return; }
        drag.ended = true;
        const values = await drag.settled();
        if (this.#drag !== drag) return;
        if (!Object.keys(values).length || !await this.#change({ op: 'values', id: drag.thing.id, values })) { if (this.#drag === drag) this.#dropDrag(); return; }
        const thing = this.#selected;
        if (thing?.values) this.#shell.say(`${this.#valueName(thing)}: ${thing.values.map(value => `${value.name} ${value.text}`).join(', ')}`);
    }

    // The drag is over and another drawing takes its place.
    #letGo() {
        const drag = this.#drag;
        this.#drag = null;
        drag.over = true;
        drag.tag?.remove();
        drag.hold?.release();
        this.#stage.classList.remove('is-linking', 'is-moving');
    }

    // Arrow keys: a run of them is one step to undo.
    #lastNudge = null; #nudging = Promise.resolve(); #waitingNudges = 0;
    #nudge(thing, change, key) {
        if (this.#waitingNudges > 3) return;
        this.#waitingNudges++;
        const id = thing.id;
        this.#nudging = this.#nudging.then(async () => {
            const now = this.#elements().find(e => e.id === id), values = now && change(now);
            if (!values || !Object.keys(values).length) return;
            const joined = this.#lastNudge?.key === key && performance.now() - this.#lastNudge.time < 1000;
            const done = await this.#change({ op: 'values', id, values }, null, joined);
            this.#lastNudge = done ? { key, time: performance.now() } : null;
        }).catch(() => { }).finally(() => { this.#waitingNudges--; });
    }

    #gripKey(event) {
        const way = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[event.key], own = this.#gripOf(event.target.closest('.grip'));
        if (event.key === 'Escape') { if (this.#drag) this.#dropDrag(); this.#stage.focus({ preventScroll: true }); }
        else if (way && own?.grip && !event.ctrlKey && !event.metaKey && !event.altKey) this.#nudge(own.thing, thing => nudged(thing, this.#partOf.get(thing)?.grips?.find(g => g.edge === own.grip.edge), ...way, event.shiftKey ? 10 : 1), `${own.thing.id} ${own.grip.edge}`);
        else return;
        event.preventDefault();
        event.stopPropagation();
    }

    // What a value is called by, where its own label is only the number.
    #valueName(thing) {
        const { type } = this.#model, link = this.#linkOf(thing);
        if (link) return `${plain(this.#name(link.from))} to ${plain(this.#name(link.to))}`;
        if (!isNumber(type, thing.kind)) return plain(thing.label) || this.#kindName(thing.kind);
        const all = this.#elements(), outer = all.find(e => e.id === thing.group), at = all.filter(e => e.group === thing.group && e.kind === thing.kind).indexOf(thing);
        const names = all.filter(e => e.kind === (type === 'radar' ? 'axis' : 'category')), series = all.filter(e => e.kind === outer?.kind);
        const of = plain(outer?.label ?? '') || (outer ? `${this.#kindName(outer.kind)}${series.length > 1 ? ` ${series.indexOf(outer) + 1}` : ''}` : '');
        return [of, plain(names[at]?.label ?? '') || at + 1].filter(Boolean).join(', ');
    }

    // A number, a date, a length or a text, which alone may be empty: Enter or leaving the field writes it, the arrow keys change it by a step.
    #valueInput(thing, value, key, name) {
        const of = { thing, source: this.#source }, isDay = !key.startsWith('cell') && value.kind === 'date' && /^\d{4}-\d\d-\d\d$/.test(value.text);
        let typed = false;
        const send = () => {
            const text = input.value.trim();
            typed = false;
            if (text === value.text || text === input.dataset.sent || !text && value.kind !== 'text') return;
            input.dataset.sent = text;
            this.#change({ op: 'values', id: thing.id, values: { [value.name]: text } }, null, false, of).then(ok => { if (!ok) delete input.dataset.sent; });
        };
        const input = h('input', { type: isDay ? 'date' : 'text', 'data-key': key, inputmode: value.kind === 'number' ? 'decimal' : null, autocomplete: 'off', spellcheck: 'false', 'aria-label': name, placeholder: ['number', 'text'].includes(value.kind) ? 'None' : null,
            // A date field says each digit of a year that is typed.
            onchange: () => { if (!isDay || !typed) send(); }, onblur: () => { if (isDay && typed) send(); },
            onkeydown: event => {
                typed = true;
                const step = { ArrowUp: 1, ArrowDown: -1 }[event.key];
                if (event.key === 'Enter') { event.preventDefault(); send(); }
                else if (event.key === 'Escape' && input.value !== value.text) { event.preventDefault(); event.stopPropagation(); input.value = value.text; }
                else if (step && !isDay && value.kind !== 'text' && !event.altKey && !event.ctrlKey && !event.metaKey && input.value === value.text) {
                    event.preventDefault();
                    this.#nudge(thing, now => written(now.values.find(v => v.name === value.name), step * (event.shiftKey ? 10 : 1), this.#partOf.get(now)?.grips), `${key} ${thing.id}`);
                }
            } });
        input.defaultValue = value.text;
        return input;
    }

    #valueRows(thing) {
        return (thing.values ?? []).filter(() => !isNumber(this.#model.type, thing.kind)).map(value => field(valueNames[value.name] ?? value.name, this.#valueInput(thing, value, `value-${value.name}`, null)));
    }

    #isTableOpen = true;
    // Every number and date of the diagram, a row for each statement.
    #valueTable() {
        const all = this.items ? this.#elements().filter(e => e.values?.some(value => value.kind !== 'text')) : [];
        if (all.length < 2) return [];
        // What most have comes first: the panel is narrow.
        const count = new Map(), most = 200;
        for (const { name } of all.flatMap(e => e.values)) count.set(name, (count.get(name) ?? 0) + 1);
        const names = [...count.keys()].sort((a, b) => count.get(b) - count.get(a));
        const isWide = names.length > 2 || all.some(e => e.values.some(value => value.text.length > 9));
        const table = h('table', {}, h('thead', {}, h('tr', {}, h('th', { scope: 'col' }, 'Name'), names.map(name => h('th', { scope: 'col' }, name)))), h('tbody', {}, all.slice(0, most).map((element, row) => {
            const called = this.#valueName(element);
            return h('tr', { class: [element === this.#selected && 'is-selected', element.values.length > 1 && 'is-tall'].filter(Boolean).join(' ') || null }, h('th', { scope: 'row' }, h('button', { type: 'button', class: 'as-link', title: called, onclick: () => this.select(element) }, called)),
                names.map(name => { const value = element.values.find(v => v.name === name); return h('td', { 'data-name': value ? name : null, class: value?.text.length > 9 ? 'is-long' : null }, value ? this.#valueInput(element, value, `cell-${row}-${name}`, `${name} of ${called}`) : null); }));
        })));
        const node = h('details', { class: 'values', open: this.#isTableOpen ? '' : null }, h('summary', {}, 'All values'), h('div', { class: `values-table${isWide ? ' is-wide' : ''}` }, table), all.length > most ? h('p', {}, `${all.length - most} more are in the code.`) : null);
        node.addEventListener('toggle', () => { this.#isTableOpen = node.open; });
        return [node];
    }

    // Sequence: a participant's part is its box, or its box and its life line. Its messages lie below the box.
    #lifeY = null;
    #headHeight(part) { return Math.min(part.h, 80); }
    #lifeEnd() { return this.#view.svg?.viewBox?.baseVal?.height ?? 1000; }

    // ---- Pointer ----

    #down(event) {
        this.#dropped = null;
        if (event.button > 1 || this.#renaming && event.target.closest('.rename')) return;
        if (event.target.closest('#tools, #empty')) return;
        this.#shell.shutMenu(false);
        this.#stage.focus({ preventScroll: true });
        if (this.#drag?.kind === 'value') return;
        const taken = event.target.closest('.grip');
        if (taken) {
            const own = event.button === 0 && this.#gripOf(taken);
            if (own?.grip) this.#startValue(event, own.thing, own.grip);
            return;
        }
        const handle = event.target.closest('.handle');
        if (handle) {
            const from = this.#elements().find(e => e.id === handle.dataset.id);
            if (from) { this.#startLink(event, from); this.#drag.before = 'before' in handle.dataset; }
            return;
        }
        if (event.target.closest('.insert')) return;
        this.#drag = null;
        // A place that is a value goes with the pointer. A finger moves the drawing, until the thing is selected.
        const under = event.button === 0 && this.items ? this.#thingAt(event) : null, body = this.#partOf.get(under)?.grips?.find(g => g.edge === '' && g.form === 'line');
        if (body && (under === this.#selected || event.pointerType === 'mouse')) { this.#startValue(event, under, body); return; }
        // What is selected can be dragged to the place of another beside it; anything else moves the drawing.
        // With a mouse, what can stand in another goes with the pointer at once.
        if (under && this.#isMovable(under) && (under === this.#selected || event.pointerType === 'mouse')) {
            this.#drag = { kind: 'move', id: event.pointerId, start: { x: event.clientX, y: event.clientY }, thing: under, landing: null, moved: false };
            this.#stage.setPointerCapture(event.pointerId);
            return;
        }
        // A shape goes into a group, or out of one. Its place among the others is Mermaid's to choose.
        const lifted = event.button === 0 && this.#isGrouped ? this.#thingAt(event) : null;
        if (lifted && !this.#isLink(lifted) && !this.#isGroup(lifted) && !this.#isPart(lifted) && (lifted === this.#selected || event.pointerType === 'mouse')) {
            this.#drag = { kind: 'move', isLift: true, id: event.pointerId, start: { x: event.clientX, y: event.clientY }, thing: lifted, landing: null, moved: false };
            this.#stage.setPointerCapture(event.pointerId);
            return;
        }
        this.#view.startPan(event);
    }
    get #isGrouped() { return this.editable && (isFlow(this.#model.type) || this.#groups().length > 0 && this.#model.type !== 'sequence'); }

    #startLink(event, from) {
        event.preventDefault();
        const start = this.#view.fromEvent(event), part = this.#partOf.get(from);
        this.#drag = { kind: 'link', id: event.pointerId, from, start, target: null, line: { from: this.#model.type === 'sequence' ? { x: centre(part).x, y: start.y } : centre(part), to: start } };
        this.#stage.setPointerCapture(event.pointerId);
        this.#stage.classList.add('is-linking');
        this.#paint();
    }

    #dropped = null;
    #dropDrag() {
        if (this.#drag?.kind === 'value') {
            const drag = this.#drag;
            this.#letGo();
            this.#partOf.set(drag.thing, drag.first);
            this.#shapeOf = new Map();
            if (drag.tag) { drag.hold?.restore(); this.#showDetails(); }
            // The button is still down: letting it go is not a click.
            this.#dropped = drag.id;
        }
        this.#drag?.ghost?.remove();
        this.#drag?.tag?.remove();
        this.#drag = null;
        this.#stage.classList.remove('is-linking', 'is-moving');
        this.#paint();
    }

    #move(event) {
        const box = this.#stage.getBoundingClientRect();
        this.#lifeY = event.clientY - box.top;
        if (this.#drag?.kind === 'value') {
            if (this.#drag.id === event.pointerId && !this.#drag.ended) this.#dragValue(event);
            return;
        }
        if (this.#drag?.kind === 'link' && this.#drag.id === event.pointerId) {
            const to = this.#view.fromEvent(event);
            this.#drag.line.to = to;
            if (this.#model.type === 'sequence') this.#drag.line.from.y = to.y;
            this.#drag.target = this.#target(event);
            this.#paint();
            return;
        }
        if (this.#drag?.kind === 'move' && this.#drag.id === event.pointerId) {
            this.#drag.moved ||= Math.hypot(event.clientX - this.#drag.start.x, event.clientY - this.#drag.start.y) > 6;
            if (!this.#drag.moved) return;
            if (this.#drag.thing !== this.#selected) this.select(this.#drag.thing);
            this.#showLanding(this.#drag, event);
            return;
        }
        if (event.pointerType === 'touch' || event.buttons || this.#isOwn(event.target)) return;
        const thing = this.#thingAt(event) ?? (this.editable && this.#model.type === 'sequence' ? this.#lifeAt(event, 10) : null);
        if (thing === this.#hover && this.#model?.type === 'sequence') this.#placeHandles();
        this.#setHover(thing);
    }

    // The participant whose life line is close to the pointer.
    #lifeAt(event, room = Infinity) {
        const { x } = this.#view.fromEvent(event);
        let best = null, near = room / this.#view.zoom;
        for (const element of this.#elements()) {
            const part = this.#partOf.get(element);
            if (part && Math.abs(centre(part).x - x) < near) { near = Math.abs(centre(part).x - x); best = element; }
        }
        return best;
    }

    // Those that the selection can change places with, one step after another.
    #beside() {
        const thing = this.#selected, all = this.#elements().filter(e => e.group === thing.group && e.actions & (can.up | can.down)), at = all.indexOf(thing);
        let first = at, last = at;
        while (first > 0 && all[first].actions & can.up) first--;
        while (last < all.length - 1 && all[last].actions & can.down) last++;
        return at < 0 ? [] : all.slice(first, last + 1);
    }

    // The one beside the selection that is, or holds, what is under the pointer.
    #besideAt(event) {
        const beside = this.#beside(), byId = new Map(this.#elements().map(e => [e.id, e]));
        for (let thing = this.#thingAt(event); thing; thing = byId.get(thing.group)) if (beside.includes(thing)) return thing === this.#selected ? null : thing;
        return null;
    }

    #isMovable(thing) { return this.#can('into', thing) || thing === this.#selected && (this.#can('up') || this.#can('down')); }

    // What can only change places lands on the far side of the one that it passes.
    #landingAt(event) {
        const own = this.#selected;
        if (this.#drag?.isLift) {
            const group = this.#thingAt(event, thing => this.#isGroup(thing)), id = group?.id ?? null;
            return id === (own?.group ?? null) ? null : { parent: group, at: group, isOut: !group };
        }
        if (this.#can('into')) return landing({ own, hit: this.#thingAt(event), point: this.#view.fromEvent(event), model: this.#model, partOf: this.#partOf, can: (what, thing) => this.#can(what, thing) });
        const beside = this.#beside(), other = this.#besideAt(event);
        if (!other) return null;
        const a = centre(this.#partOf.get(own)), part = this.#partOf.get(other);
        if (!part) return null;
        const b = centre(part), isLater = beside.indexOf(other) > beside.indexOf(own), isLine = Math.abs(b.y - a.y) >= Math.abs(b.x - a.x);
        return { swap: other, at: other, side: isLine ? isLater ? 'bottom' : 'top' : isLater ? 'right' : 'left' };
    }

    #showLanding(drag, event) {
        if (!drag.tag) {
            drag.tag = h('div', { class: 'value-tag', 'aria-hidden': 'true' });
            this.#stage.append(drag.tag);
            this.#stage.classList.add('is-moving');
        }
        const box = this.#stage.getBoundingClientRect();
        drag.landing = this.#landingAt(event);
        drag.tag.textContent = drag.landing ? this.#landingWords(drag.landing) : drag.isLift ? `Mermaid places the shapes${this.#groups().length ? '. Drop it on a group to put it in' : ' itself'}` : plain(drag.thing.label) || this.#kindName(drag.thing.kind);
        drag.tag.classList.toggle('is-nowhere', !drag.landing);
        drag.tag.style.left = `${Math.max(4, Math.min(event.clientX - box.left + 14, this.#stage.clientWidth - drag.tag.offsetWidth - 4))}px`;
        drag.tag.style.top = `${Math.max(4, event.clientY - box.top - 34)}px`;
        this.#paint();
    }

    /** The selection goes into another element, or null for the diagram itself: before one in there, or as the last. */
    async moveInto(parent, before = null) {
        const thing = this.#selected, words = parent ? `Moved into ${plain(parent.label) || this.#kindName(parent.kind)}` : 'Moved to the top level';
        const done = await this.#change({ op: 'moveInto', id: thing.id, group: parent?.id ?? null, before: before?.id ?? null }, { item: thing });
        if (done) this.#shell.say(before ? `${words}, before ${plain(before.label)}` : words);
        return done;
    }

    // What the selection can go into, but for what it is in.
    #newHomes(thing = this.#selected) {
        const homes = this.#can('into', thing) ? this.#model.homes?.[thing.kind] ?? [] : [], byId = new Map(this.#elements().map(e => [e.id, e]));
        if (!homes.length) return [];
        const isIn = element => { for (let e = element; e; e = byId.get(e.group)) if (e === thing) return true; return false; };
        return this.#elements().filter(e => e.id !== thing.group && homes.includes(e.kind) && this.#can('inside', e) && !isIn(e));
    }

    // Alt with an arrow to the side: out of what it is in and into the one before it, or from one column to the next.
    #moveAside(step) {
        const thing = this.#selected, all = this.#elements(), outer = all.find(e => e.id === thing.group), homes = this.#newHomes();
        if (this.#can('into') && this.#model.homes[thing.kind].includes(thing.kind)) {
            const beside = all.filter(e => e.group === thing.group), before = beside[beside.indexOf(thing) - 1];
            if (step > 0 && homes.includes(before)) return this.moveInto(before);
            const around = outer && all.find(e => e.id === outer.group), next = outer && all.filter(e => e.group === outer.group && e.kind !== 'link');
            if (step < 0 && outer && (around ? homes.includes(around) : this.#model.homes[thing.kind].includes(''))) return this.moveInto(around ?? null, next[next.indexOf(outer) + 1] ?? null);
        } else {
            const at = all.indexOf(outer), to = step > 0 ? homes.find(e => all.indexOf(e) > at) : homes.findLast(e => all.indexOf(e) < at);
            if (to) return this.moveInto(to);
        }
        this.#shell.say('There is no other place on that side');
        return false;
    }

    async #moveTo(target) {
        const beside = this.#beside(), steps = beside.indexOf(target) - beside.indexOf(this.#selected);
        for (let step = 0; step < Math.abs(steps); step++) if (!await this.move(steps < 0 ? -1 : 1, step > 0)) return;
    }

    #target(event) {
        if (this.#model.type === 'sequence') return this.#lifeAt(event);
        if (this.items) {
            return this.#end(this.#thingAt(event, thing => !this.#linkOf(thing)));
        }
        return this.#thingAt(event, thing => !this.#isLink(thing) && !this.#isGroup(thing) && thing.kind !== 'start');
    }

    // Sequence: the index of the message above this height, or -1 before the first.
    #messageAbove(y) {
        let last = -1, height = -Infinity;
        for (const link of this.#links()) {
            const part = this.#partOf.get(link);
            if (part && centre(part).y < y && centre(part).y > height) { height = centre(part).y; last = link.index; }
        }
        return last;
    }

    async #up(event) {
        const drag = this.#drag;
        if (this.#dropped === event.pointerId) { this.#dropped = null; return; }
        if (drag?.kind === 'value') {
            if (drag.id === event.pointerId && !drag.ended) await this.#endValue();
            return;
        }
        if (drag?.kind === 'link' && drag.id === event.pointerId) {
            const target = this.#target(event), end = this.#view.fromEvent(event);
            const moved = Math.hypot(end.x - drag.start.x, end.y - drag.start.y) * this.#view.zoom > 8;
            this.#dropDrag();
            if (!moved) { await this.#addAt(drag, end); return; }
            if (target) await this.connect(drag.from.id, target.id, this.#model.type === 'sequence' ? this.#messageAbove(end.y) : undefined);
            else if (this.#model.type !== 'sequence') await this.addConnected(drag.from, end);
            return;
        }
        if (drag?.kind === 'move' && drag.id === event.pointerId) {
            const place = drag.moved ? this.#landingAt(event) : null;
            this.#dropDrag();
            if (drag.isLift && place) { await this.#send({ op: 'group', id: drag.thing.id, group: place.parent?.id ?? null }); return; }
            if (place?.swap) await this.#moveTo(place.swap);
            else if (place) await this.moveInto(place.parent, place.before);
            else if (!drag.moved) this.select(drag.thing);
            return;
        }
        if (this.#view.panned || event.button !== 0 || this.#isOwn(event.target) || event.target.closest('.handle, .grip')) return;
        this.select(this.#thingAt(event));
    }

    // A click on a handle, where a drag would connect.
    async #addAt({ from, before }, end) {
        if (this.#model.type === 'sequence') {
            const all = this.#elements();
            await this.connect(from.id, all[(all.indexOf(from) + 1) % all.length].id, this.#messageAbove(end.y));
        } else if (before) await this.addBefore(from);
        else if (nextKinds[this.#model.type] !== null) await this.addConnected(from);
    }

    // ---- Keyboard ----

    #key(event) {
        if (event.target !== this.#stage) {
            if (event.target.closest('.grip')) { this.#gripKey(event); return; }
            if (event.key === 'Escape' && event.target.closest('#tools')) this.#stage.focus();
            return;
        }
        const thing = this.#selected, plainKey = !event.ctrlKey && !event.metaKey && !event.altKey;
        const arrows = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
        let used = true;
        if (this.items && event.altKey && !event.ctrlKey && !event.metaKey && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) this.move(event.key === 'ArrowUp' ? -1 : 1);
        else if (this.items && event.altKey && !event.ctrlKey && !event.metaKey && this.#can('into') && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) this.#moveAside(event.key === 'ArrowLeft' ? -1 : 1);
        else if (this.items && nested.has(this.#model.type) && plainKey && !event.shiftKey && event.key === 'Enter' && this.#can('add')) this.addAfter();
        else if (this.items && nested.has(this.#model.type) && plainKey && !event.shiftKey && event.key === 'Tab' && this.#can('inside')) this.addInside();
        else if (arrows[event.key] && plainKey) {
            if (event.shiftKey) this.#view.pan(...arrows[event.key].map(v => -60 * v));
            else this.#go(...arrows[event.key]);
        } else if ((event.key === 'Enter' || event.key === 'F2') && plainKey) this.rename();
        else if ((event.key === 'Delete' || event.key === 'Backspace') && plainKey) this.remove();
        else if (event.key === 'Escape') {
            if (this.#drag) this.#dropDrag();
            else if (thing) this.select(null);
            else used = false;
        } else if (event.key === 'Tab' && plainKey && !event.shiftKey && this.#can('connect') && nextKinds[this.#model.type] !== null) this.addConnected(thing);
        else if (this.items && plainKey && !event.shiftKey && (event.key === 'Tab' && this.#can('add') || event.key.toLowerCase() === 'n')) this.#can('add') || !this.#model.kinds.length ? this.addAfter() : this.add();
        else if (event.key.toLowerCase() === 'n' && plainKey && this.editable) this.add();
        else if (event.key.toLowerCase() === 'v' && plainKey && thing?.values?.length) {
            const grip = this.#handles.querySelector('.grip');
            if (grip) grip.focus({ preventScroll: true });
            else { this.#openPanel(true); this.#details.querySelector('[data-key^="value-"], [data-key="label"]')?.focus(); }
        } else if (event.key.toLowerCase() === 'c' && plainKey && this.#can('connect')) { this.#openPanel(true); this.#details.querySelector('.connect-to')?.focus(); }
        else if ((event.key === 'ContextMenu' || event.key === 'F10' && event.shiftKey) && thing) this.#tools.querySelector('button')?.focus();
        else if (event.key === '+' || event.key === '=') this.#view.zoomTo(this.#view.zoom * 1.25);
        else if (event.key === '-') this.#view.zoomTo(this.#view.zoom / 1.25);
        else if (event.key === '0' && plainKey) this.#view.zoomTo(1);
        else if (event.key === '1' && plainKey) this.#view.fit();
        else used = false;
        if (used) { event.preventDefault(); event.stopPropagation(); }
    }

    #go(x, y) {
        const all = this.#things().filter(thing => !this.#isLink(thing) || this.#model?.type === 'sequence');
        if (!all.length) return;
        const from = this.#selected && this.#partOf.get(this.#selected);
        let best = null, cost = Infinity;
        for (const thing of all) {
            if (thing === this.#selected) continue;
            const to = centre(this.#partOf.get(thing));
            if (!from) {
                if (to.x + to.y < cost) { cost = to.x + to.y; best = thing; }
                continue;
            }
            const here = centre(from), along = (to.x - here.x) * x + (to.y - here.y) * y, aside = Math.abs((to.x - here.x) * y) + Math.abs((to.y - here.y) * x);
            if (along <= 1) continue;
            const far = along + 2.5 * aside;
            if (far < cost) { cost = far; best = thing; }
        }
        if (!best) return;
        this.select(best);
        this.#view.reveal(this.#partOf.get(best));
    }

    // ---- Changes ----

    // What the model was read from.
    #source = '';

    /** `of` is `{thing, source}` for a text that was typed for a thing: it may be sent when the source is another one already. */
    async #change(change, next = null, joined = false, of = null) {
        this.#next = next;
        this.#lastNudge = joined ? this.#lastNudge : null;
        const answer = await this.#edit(change, select => { if (next && select) { next.at = select.start; next.length = select.length; } }, joined, of);
        if (answer?.error) {
            this.#next = null;
            this.#shell.toast(answer.error, true);
        }
        return !answer?.error;
    }

    /** A new statement behind the selection, or behind the last that takes one. */
    addAfter() {
        const last = this.#can('add') ? this.#selected : this.#elements().findLast(e => !e.group && e.actions & can.add) ?? this.#elements().findLast(e => e.actions & can.add);
        if (!last) { this.#shell.toast('Nothing can be added here.', true); return false; }
        return this.#change({ op: 'addAfter', id: last.id, label: this.#freshLabel() }, { item: {}, rename: true });
    }

    /** A new statement in the selection, of the kind that it takes. */
    addInside() { return this.#can('inside') ? this.add(null, { group: this.#selected.id }) : false; }

    /** The selection changes places with the one before it (-1) or behind it (1). */
    async move(step, joined = false) {
        const thing = this.#selected;
        if (!this.#can(step < 0 ? 'up' : 'down')) { if (thing) this.#shell.say('It is the last on that side'); return false; }
        const done = await this.#change({ op: step < 0 ? 'moveUp' : 'moveDown', id: thing.id }, { item: thing }, joined);
        if (done) this.#shell.say(step < 0 ? 'Moved before the last one' : 'Moved behind the next one');
        return done;
    }

    add(kind = this.#model.kinds[0]?.id, more = {}) {
        const label = this.#freshLabel(kind);
        return this.#change({ op: 'add', kind, label, ...more }, this.items ? { item: {}, rename: true } : { element: true, rename: true });
    }

    #freshLabel(kind) {
        const word = { class: 'NewClass', er: 'ENTITY', sequence: 'New' }[this.#model.type] ?? 'New';
        const used = new Set(this.#elements().map(e => e.label));
        if (this.#model.type === 'state' && kind !== 'state') return '';
        let label = word;
        for (let n = 2; used.has(label); n++) label = `${word}${isFlow(this.#model.type) || this.items ? ' ' : ''}${n}`;
        return label;
    }

    // Adds one and links it, as one step. `beside` is what the new one stands in or behind.
    async #addLinked(kind, from, beside, to) {
        if (!await this.#change({ op: 'add', kind, label: this.#freshLabel(kind), group: beside.id }, { item: {} })) return false;
        // What is written before another moves it, and an id has the place in it.
        const again = old => this.#elements().find(e => e.id === old.id && e.label === old.label) ?? this.#elements().find(e => e.kind === old.kind && e.label === old.label);
        const added = this.#selected, start = again(from);
        if (added && start && added !== start && this.#can('connect', added)) {
            const answer = await this.#edit({ op: 'connect', from: start.id, to: added.id, ...this.#sides(start, added, to) }, () => { }, true);
            if (answer?.error) this.#shell.toast(answer.error, true);
            this.select(again(added) ?? null);
        }
        this.rename();
        return true;
    }

    // The sides that a link of an architecture leaves and enters: those that face each other, where the two stand or the new one was dropped.
    #sides(from, to, at = null) {
        if (this.#model.type !== 'architecture') return {};
        const a = this.#partOf.get(from), b = at ?? (this.#partOf.has(to) ? centre(this.#partOf.get(to)) : null);
        if (!a || !b) return {};
        const x = b.x - centre(a).x, y = b.y - centre(a).y;
        return { sides: Math.abs(x) >= Math.abs(y) ? x >= 0 ? 'RL' : 'LR' : y > 0 ? 'BT' : 'TB' };
    }

    /** `at`: where a link was dropped beside every element. */
    async addConnected(from, at = null) {
        if (this.items) {
            const kind = nextKinds[this.#model.type] === undefined ? this.#model.kinds[0].id : nextKinds[this.#model.type];
            if (kind === null) { this.#shell.say('Let go over another one to link them'); return false; }
            return this.#addLinked(kind, from, from, at);
        }
        if (this.#model.type === 'sequence') {
            // The next participant answers; alone it writes to itself.
            const all = this.#elements(), to = all[(all.indexOf(from) + 1) % all.length];
            return this.connect(from.id, to.id, this.#links().at(-1)?.index ?? -1);
        }
        const kind = this.#model.kinds[0].id, group = from.group ?? undefined;
        const known = new Set(this.#elements().map(e => e.id));
        if (!await this.#change({ op: 'add', kind, label: this.#freshLabel(kind), group, from: from.id }, { element: true })) return false;
        const added = this.#elements().find(e => !known.has(e.id));
        if (!added) return false;
        if (!this.#links().some(l => l.from === from.id && l.to === added.id)) await this.#edit({ op: 'connect', from: from.id, to: added.id, ...this.#newLabel() }, () => { }, true);
        this.select(this.#elements().find(e => e.id === added.id) ?? null);
        this.rename();
        return true;
    }

    /** A new element that links to this one. */
    async addBefore(to) {
        const kind = this.#model.kinds[0].id, known = new Set(this.#elements().map(e => e.id));
        if (!await this.#change({ op: 'add', kind, label: this.#freshLabel(kind), group: to.group ?? undefined }, { element: true })) return false;
        const added = this.#elements().find(e => !known.has(e.id));
        if (!added) return false;
        const answer = await this.#edit({ op: 'connect', from: added.id, to: to.id, ...this.#newLabel() }, () => { }, true);
        if (answer?.error) this.#shell.toast(answer.error, true);
        this.select(this.#elements().find(e => e.id === added.id) ?? null);
        this.rename();
        return true;
    }

    // An entity relation must have a label in Mermaid.
    #newLabel() { return this.#model.type === 'er' ? { label: 'has' } : this.#model.type === 'sequence' ? { label: 'New message' } : {}; }

    connect(from, to, after) {
        const find = id => this.#elements().find(e => e.id === id);
        return this.#change({ op: 'connect', from, to, ...this.#newLabel(), ...this.#sides(find(from), find(to)), ...(after === undefined ? {} : { after }) }, { link: true, rename: this.#model.type === 'sequence' });
    }

    remove() {
        const thing = this.#selected;
        if (!thing || !this.editable && !this.items) return;
        const own = this.items && !(thing.actions & can.remove) ? this.#linkOf(thing) : null;
        if (this.items && !own) {
            if (!this.#can('remove')) { this.#shell.toast('This cannot go by itself: delete what it is in.', true); return; }
            // What is before it keeps its place in the text, and so its id.
            const near = this.#elements().filter(e => e.group === thing.group && e.span.start < thing.span.start).at(-1)?.id ?? thing.group;
            this.#change({ op: 'delete', id: thing.id }).then(ok => {
                if (!ok) return;
                this.#shell.say('Deleted');
                this.select(this.#elements().find(e => e.id === near) ?? null);
            });
            return;
        }
        // The next arrow key goes on from a neighbour.
        const link = this.#links().find(l => l.to === thing.id || l.from === thing.id);
        const neighbour = !this.#isLink(thing) && link ? link.to === thing.id ? link.from : link.to : null;
        const done = own || this.#isLink(thing) ? this.#change({ op: 'deleteLink', index: (own ?? thing).index }) : this.#change({ op: 'delete', id: thing.id });
        done.then(ok => {
            if (!ok) return;
            this.#shell.say('Deleted');
            this.select(this.#elements().find(e => e.id === neighbour) ?? null);
        });
    }

    #send(change) { return this.#change(change); }

    // ---- Rename in place ----

    rename() {
        const thing = this.#selected;
        if (this.items && thing && !this.#can('rename')) { this.#shell.say('This has no text of its own'); return; }
        if (!thing || !this.editable && !this.items || this.#isPart(thing) || ['start', 'end', 'choice', 'fork', 'join'].includes(thing.kind) && this.#model.type === 'state') return;
        if (!this.#partOf.has(thing)) { this.#openPanel(true); this.#details.querySelector('[data-key=label]')?.focus(); return; }
        this.#endRename(false);
        const field = h('textarea', { class: 'rename', rows: '1', 'aria-label': this.#isLink(thing) ? 'Label' : 'Name', autocomplete: 'off', spellcheck: 'false' });
        field.value = thing.label ?? '';
        field.addEventListener('input', () => this.#placeRename());
        field.addEventListener('keydown', event => {
            // Saving is for the page, which finishes the name first.
            if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === 's') return;
            event.stopPropagation();
            if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) { event.preventDefault(); this.#endRename(true); this.#stage.focus({ preventScroll: true }); }
            else if (event.key === 'Escape') { event.preventDefault(); this.#endRename(false); this.#stage.focus({ preventScroll: true }); }
            else if (event.key === 'Tab') { event.preventDefault(); this.#endRename(true); this.#stage.focus({ preventScroll: true }); }
        });
        field.addEventListener('blur', () => this.#endRename(true));
        this.#renaming = { thing, field, source: this.#source };
        this.#stage.append(field);
        this.#tools.hidden = true;
        this.#paint();
        field.focus({ preventScroll: true });
        field.select();
    }

    #placeRename() {
        if (!this.#renaming) return;
        const part = this.#partOf.get(this.#renaming.thing), { field } = this.#renaming;
        if (!part) return;
        const box = this.#view.boxOf(part), line = this.#view.lineOf(part), middle = line ? line[line.length >> 1] : null;
        const at = middle ? this.#view.toPane(middle.x, middle.y) : { x: box.x + box.w / 2, y: this.#model.type === 'class' || this.#model.type === 'er' || this.#isGroup(this.#renaming.thing) ? box.y + Math.min(box.h / 2, 16 * this.#view.zoom) : box.y + box.h / 2 };
        const width = Math.min(Math.max(middle ? 160 : box.w, 140), 360, this.#stage.clientWidth - 16);
        field.style.width = `${width}px`;
        field.rows = Math.min(8, field.value.split('\n').length);
        field.style.left = `${Math.max(8, Math.min(at.x - width / 2, this.#stage.clientWidth - width - 8))}px`;
        field.style.top = `${Math.max(8, Math.min(at.y - 15, this.#stage.clientHeight - 38))}px`;
    }

    #endRename(keep) {
        const renaming = this.#renaming;
        if (!renaming) return;
        this.#renaming = null;
        const value = renaming.field.value.trim();
        renaming.field.remove();
        this.#showTools();
        this.#placeHandles();
        if (keep && value !== (renaming.thing.label ?? '')) this.#renamed = this.#rename(renaming, value);
    }
    #renamed = null;

    /** Takes the name that is being typed; resolves when it is in the text. */
    async finishRename() {
        this.#endRename(true);
        await this.#renamed;
    }

    #rename(of, label) {
        const { thing } = of;
        const link = this.#linkOf(thing);
        if (link) return this.#change({ op: 'linkLabel', index: link.index, label }, null, false, of);
        if (label) return this.#change({ op: 'rename', id: thing.id, label }, this.items ? { item: {} } : null, false, of);
    }

    // ---- The palette ----

    #showPalette() {
        this.#palette.hidden = !this.editable && !this.items;
        if (this.items && !this.#model.kinds.length) {
            this.#palette.replaceChildren(h('span', { class: 'palette-title' }, 'Add'),
                h('button', { type: 'button', class: 'palette-item', title: 'Add behind the selection, or at the end', 'aria-label': 'Add', onclick: () => this.addAfter() }, icon('plus'), h('span', {}, 'Add')));
            return;
        }
        if (!this.editable && !this.items) { this.#palette.replaceChildren(); return; }
        const { kinds, type } = this.#model;
        const make = kind => {
            const node = h('button', { type: 'button', class: 'palette-item', title: `Add: ${kind.name}`, 'aria-label': `Add ${kind.name}`, 'data-kind': kind.id }, shapePicture(kind.id, type), h('span', {}, kind.name));
            node.addEventListener('pointerdown', event => this.#startAdd(event, kind));
            node.addEventListener('click', event => { if (event.detail === 0 || !this.#added) this.add(kind.id, this.#place()); this.#added = false; });
            return node;
        };
        const nodes = [h('span', { class: 'palette-title' }, 'Add'), ...kinds.slice(0, paletteSize).map(make)];
        if (kinds.length > paletteSize) {
            const more = h('button', { type: 'button', class: 'palette-item more', title: this.items ? 'More to add' : 'More shapes', 'aria-label': this.items ? 'More to add' : 'More shapes', 'aria-haspopup': 'menu' }, icon('grid'), h('span', {}, 'More'));
            more.addEventListener('click', () => this.#shapeMenu(more, null, kind => this.add(kind, this.#place())));
            nodes.push(more);
        }
        if (type === 'sequence') nodes.push(h('button', { type: 'button', class: 'palette-item', title: 'Add a message', 'aria-label': 'Add a message', onclick: () => this.addMessage() }, linePicture('->>', 'sequence'), h('span', {}, 'Message')));
        this.#palette.replaceChildren(...nodes);
    }
    #added = false;

    // A new element goes into the group of what is selected.
    #place() {
        const thing = this.#selected;
        if (!thing || this.#isLink(thing) || this.#isPart(thing)) return {};
        if (this.items) return { group: thing.id };
        const group = this.#isGroup(thing) ? thing.id : thing.group;
        return group ? { group } : {};
    }

    addMessage() {
        const all = this.#elements();
        if (!all.length) { this.#shell.toast('Add a participant first.'); return; }
        const thing = this.#selected;
        if (this.#isLink(thing)) return this.connect(thing.to, thing.from, thing.index);
        return this.addConnected(thing && !this.#isGroup(thing) ? thing : all[0]);
    }

    #startAdd(event, kind) {
        if (event.button !== 0) return;
        const start = { x: event.clientX, y: event.clientY }, node = event.currentTarget;
        this.#added = false;
        node.setPointerCapture(event.pointerId);
        let ghost = null;
        const over = e => {
            const box = this.#stage.getBoundingClientRect();
            return e.clientX > box.left && e.clientX < box.right && e.clientY > box.top && e.clientY < box.bottom;
        };
        const move = e => {
            if (!ghost && Math.hypot(e.clientX - start.x, e.clientY - start.y) < 6) return;
            if (!ghost) { ghost = h('div', { class: 'ghost' }, shapePicture(kind.id, this.#model.type)); this.#shell.raise(ghost); this.#added = true; }
            ghost.style.left = `${e.clientX}px`;
            ghost.style.top = `${e.clientY}px`;
            this.#drag = { kind: 'add', ghost, target: over(e) ? this.#thingAt(e, thing => !this.#linkOf(thing)) : null };
            this.#paint();
        };
        const up = e => {
            node.removeEventListener('pointermove', move);
            node.removeEventListener('pointerup', up);
            node.removeEventListener('pointercancel', up);
            if (!ghost) return;
            const target = this.#drag?.target;
            this.#dropDrag();
            if (e.type === 'pointercancel' || !over(e)) return;
            this.#drop(kind.id, target);
        };
        node.addEventListener('pointermove', move);
        node.addEventListener('pointerup', up);
        node.addEventListener('pointercancel', up);
    }

    // On an element: joined to it. On a group: inside it. On nothing: on its own; the layout finds the place.
    async #drop(kind, target) {
        if (this.items) return target && this.#can('connect', target) ? this.#addLinked(kind, target, target) : this.add(kind, target ? { group: target.id } : {});
        if (!target || this.#isGroup(target) || this.#model.type === 'sequence') return this.add(kind, this.#isGroup(target) ? { group: target.id } : {});
        const known = new Set(this.#elements().map(e => e.id));
        if (!await this.#change({ op: 'add', kind, label: this.#freshLabel(kind), group: target.group ?? undefined }, { element: true })) return;
        const added = this.#elements().find(e => !known.has(e.id));
        if (!added) return;
        await this.#edit({ op: 'connect', from: target.id, to: added.id, ...this.#newLabel() }, () => { }, true);
        this.select(this.#elements().find(e => e.id === added.id) ?? null);
        this.rename();
    }

    // ---- The toolbar at the selection ----

    #showTools() {
        const thing = this.#selected;
        if (!thing || !this.editable && !this.items || this.#renaming || this.#isPart(thing)) { this.#tools.hidden = true; return; }
        const { type } = this.#model, nodes = [];
        const menuButton = (picture, label, open) => {
            const node = h('button', { type: 'button', class: 'quiet tool', title: label, 'aria-label': label, 'aria-haspopup': 'menu' }, picture, icon('down'));
            node.addEventListener('click', () => open(node));
            return node;
        };
        if (this.items) {
            if (this.#can('rename')) nodes.push(button('pen', 'Rename', () => this.rename()));
            if (this.#can('form')) nodes.unshift(menuButton(shapePicture(thing.form, type), formWords[type] ?? 'Kind', node => this.#shapeMenu(node, thing.form, kind => this.#send({ op: 'kind', id: thing.id, kind }), this.#model.forms[thing.forms], formWords[type])));
            const link = this.#linkOf(thing);
            if (link && this.#model.linkKinds.length > 1) nodes.unshift(menuButton(linePicture(link.kind, type), 'Line', node => this.#lineMenu(node, link)));
            if (link && !oneWay.has(type)) nodes.push(button('swap', 'Turn around', () => this.#send({ op: 'reverse', index: link.index })));
            if (this.#can('connect') && nextKinds[type] !== null) nodes.push(button('connect', 'Add a connected element', () => this.addConnected(thing)));
            if (nested.has(type) && this.#can('inside')) nodes.push(button('inside', 'Add in it', () => this.addInside()));
            if (this.#can('add')) nodes.push(button('plus', 'Add after', () => this.addAfter()));
            if (this.#can('up')) nodes.push(button('up', 'Move up', () => this.move(-1)));
            if (this.#can('down')) nodes.push(button('down', 'Move down', () => this.move(1)));
        } else if (this.#isLink(thing)) {
            if (this.#model.linkKinds.length > 1) nodes.push(menuButton(linePicture(thing.kind, type), 'Line and arrowhead', node => this.#lineMenu(node, thing)));
            nodes.push(button('text', 'Label', () => this.rename()));
            if (type === 'sequence') nodes.push(button('plus', 'Add a message below', () => this.addMessage()));
            nodes.push(button('swap', 'Turn around', () => this.#send({ op: 'reverse', index: thing.index })));
        } else if (this.#isGroup(thing)) {
            nodes.push(button('pen', 'Rename', () => this.rename()), button('plus', 'Add inside', () => this.add(undefined, { group: thing.id })));
        } else {
            if (this.#model.kinds.length > 1 && this.#model.kinds.some(k => k.id === thing.kind)) nodes.push(menuButton(shapePicture(thing.kind), isFlow(type) ? 'Shape' : 'Kind', node => this.#shapeMenu(node, thing.kind, kind => this.#send({ op: 'kind', id: thing.id, kind }))));
            if (type !== 'sequence' && !['start', 'end'].includes(thing.kind)) nodes.push(menuButton(icon('drop'), 'Colour', node => this.#colorMenu(node, thing)));
            if (isFlow(type) || this.#groups().length) nodes.push(menuButton(icon('group'), 'Group', node => this.#groupMenu(node, thing)));
            if (thing.kind !== 'end') nodes.push(button('connect', type === 'sequence' ? 'Send a message' : 'Add a connected element', () => this.addConnected(thing)));
            if (!['start', 'end'].includes(thing.kind)) nodes.push(button('pen', 'Rename', () => this.rename()));
        }
        nodes.push(button('more', 'More', () => this.#openPanel(!this.#details.classList.contains('is-open')), { class: 'quiet only-icon narrow-only' }));
        if (this.#can('remove')) nodes.push(button('trash', 'Delete', () => { this.remove(); this.#stage.focus({ preventScroll: true }); }, { class: 'quiet only-icon danger' }));
        this.#tools.replaceChildren(...nodes);
        this.#tools.hidden = false;
        this.#placeTools();
    }

    // Beside the selection, where it covers least of the drawing: above, below, right or left, else at the drawing's edge.
    #placeTools() {
        const part = this.#selected && this.#partOf.get(this.#selected);
        if (this.#tools.hidden) return;
        if (!part || this.#drag) { this.#tools.style.visibility = 'hidden'; return; }
        this.#tools.style.visibility = '';
        const { offsetWidth: w, offsetHeight: h } = this.#tools, { clientWidth, clientHeight } = this.#stage, edge = 6;
        const inside = (at, size, room) => Math.max(edge, Math.min(at, room - size - edge));
        // A box has handles around it; a link and a statement have none.
        const box = this.#view.boxOf(this.#shapes(part)?.box ?? part), gap = this.editable && !this.#isLink(this.#selected) || this.#can('connect') ? 26 : 10;
        const middle = box.x + (box.w - w) / 2, level = box.y + (box.h - h) / 2, { x, y, w: width, h: height } = this.#view.bounds;
        const places = [[middle, box.y - h - gap], [middle, box.y + box.h + gap], [box.x + box.w + gap, level], [box.x - w - gap, level],
            [box.x + box.w - w, box.y - h - gap], [box.x, box.y - h - gap], [box.x + box.w - w, box.y + box.h + gap], [box.x, box.y + box.h + gap],
            [middle, y - h - edge], [middle, y + height + edge], [x + width + edge, level], [x - w - edge, level]];
        let best = null, least = Infinity;
        const covered = this.#obstacles().map(o => this.#view.boxOf(o));
        // Moving the drawing keeps the side that was chosen, as long as it has room there.
        const kept = this.#side?.part === part && this.#side.zoom === this.#view.zoom && this.#side.width === w ? this.#side.place : -1;
        places.forEach(([left, top], place) => {
            const l = inside(left, w, clientWidth), t = inside(top, h, clientHeight);
            let cost = place / 2 + (Math.abs(l + w / 2 - box.x - box.w / 2) + Math.abs(t + h / 2 - box.y - box.h / 2)) / 12;
            if (place === kept && l === left && t === top) cost -= 60;
            cost += overlap(box, l, t, w, h) / 4;
            // A small thing that is hidden is missed as much as a large one.
            for (const o of covered) { const hidden = overlap(o, l, t, w, h); if (hidden > 4) cost += 12 + hidden / 12; }
            if (cost < least) { least = cost; best = { place, l, t }; }
        });
        this.#side = { part, zoom: this.#view.zoom, width: w, place: best.place };
        this.#tools.style.left = `${best.l}px`;
        this.#tools.style.top = `${best.t}px`;
    }
    #side = null; #inTheWay = null; #shapeOf = new Map();

    // What a reader wants to see and click: words, and the boxes that don't hold the selection.
    #obstacles() {
        if (this.#inTheWay?.parts === this.#parts && this.#inTheWay.selected === this.#selected) return this.#inTheWay.boxes;
        const own = this.#partOf.get(this.#selected);
        const boxes = [...this.#view.words(), ...this.#parts.filter(p => p !== own && p.kind !== 'edge' && p.kind !== 'group' && !contains(p, own)).map(p => this.#shapes(p)?.box ?? p)].slice(0, 3000);
        this.#inTheWay = { parts: this.#parts, selected: this.#selected, boxes };
        return boxes;
    }

    // A slice's part holds its row of the legend too: the slice itself is the shape to outline.
    #shapes(part) {
        if (this.#model?.type !== 'pie' || part.kind === 'edge') return null;
        if (!this.#shapeOf.has(part)) this.#shapeOf.set(part, this.#view.shapeIn(part));
        return this.#shapeOf.get(part);
    }

    #shapeMenu(anchor, current, choose, kinds = this.#model.kinds, label = 'Kind') {
        const grid = h('div', { class: 'shape-menu' }, kinds.map(kind => this.#shell.item([shapePicture(kind.id, this.#model.type), h('span', {}, kind.name)], () => choose(kind.id), { checked: current === null ? null : kind.id === current, label: kind.name })));
        this.#shell.openMenu(anchor, grid, { label, columns: this.#shell.width <= 480 ? 2 : 3 });
    }

    #lineMenu(anchor, link) {
        this.#shell.openMenu(anchor, h('div', { class: 'line-menu' }, this.#model.linkKinds.map(kind => this.#shell.item([linePicture(kind.id, this.#model.type), h('span', {}, kind.name)],
            () => this.#send({ op: 'linkKind', index: link.index, kind: kind.id }), { checked: kind.id === link.kind }))), { label: 'Line and arrowhead' });
    }

    #colorMenu(anchor, thing) {
        // Dark letters on the pale colour, whatever the theme.
        const set = color => this.#send({ op: 'color', id: thing.id, fill: color, color: color && '#1f2937' });
        const own = h('input', { type: 'color', 'aria-label': 'Another colour', title: 'Another colour', value: '#d3e5ff', onchange: () => { const color = own.value; this.#shell.shutMenu(); set(color); } });
        this.#shell.openMenu(anchor, h('div', { class: 'color-menu' }, colors.map(([name, color]) => {
            const swatch = h('span', { class: 'swatch' });
            swatch.style.background = color;
            return this.#shell.item(swatch, () => set(color), { label: name });
        }), this.#shell.item(h('span', { class: 'swatch none' }), () => set(''), { label: 'No colour' }), own), { label: 'Colour', columns: 5 });
    }

    #groupMenu(anchor, thing) {
        const nodes = [this.#shell.item('No group', () => this.#send({ op: 'group', id: thing.id, group: null }), { checked: !thing.group }),
            ...this.#groups().map(group => this.#shell.item(plain(group.label || group.id), () => this.#send({ op: 'group', id: thing.id, group: group.id }), { checked: group.id === thing.group }))];
        if (this.#model.type !== 'sequence') {
            const name = h('input', { type: 'text', placeholder: 'New group', 'aria-label': 'Name of a new group', onkeydown: event => { if (event.key === 'Enter') { event.preventDefault(); make(); } } });
            const make = () => {
                const label = name.value.trim();
                if (!label) { name.focus(); return; }
                this.#shell.shutMenu();
                this.#newGroup(thing, label);
            };
            nodes.push(h('div', { class: 'new-group' }, name, button('check', 'Make the group', make)));
        }
        this.#shell.openMenu(anchor, h('div', {}, nodes), { label: 'Group' });
    }

    async #newGroup(thing, label) {
        const id = this.#freeId(label);
        const made = await this.#edit({ op: 'add', kind: 'group', id, label });
        const moved = made.error ? made : await this.#edit({ op: 'group', id: thing.id, group: id }, () => { }, true);
        if (moved.error) this.#shell.toast(moved.error, true);
    }

    #freeId(label) {
        const base = label.normalize('NFKD').replace(/[^A-Za-z0-9]+/g, '').replace(/^(?=\d|$)/, 'group') || 'group';
        const used = new Set([...this.#elements(), ...(this.#model.groups ?? [])].map(e => e.id));
        const word = /^(end|graph|subgraph|flowchart|style|class|click|default|state|note|namespace)$/i.test(base) ? `${base}Group` : base;
        let id = word;
        for (let n = 2; used.has(id); n++) id = `${word}${n}`;
        return id;
    }

    // ---- The panel ----

    /** In an editor that is not wide the panel is a row under the drawing, so the drawing gets lower: what is selected stays in view. */
    #openPanel(open) {
        this.#details.classList.toggle('is-open', open);
        const part = this.#partOf.get(this.#selected);
        // When the stage has its new size and the drawing has its place in it.
        if (part) requestAnimationFrame(() => requestAnimationFrame(() => { if (this.#partOf.get(this.#selected) === part) this.#view.reveal(part); }));
    }

    #showDetails() {
        const thing = this.#selected, panel = this.#details, old = panel.contains(this.#shell.focused) ? this.#shell.focused : null;
        // The field with the keyboard keeps it, and what is typed in it and not sent yet.
        const keep = () => {
            const node = old?.dataset.key && panel.querySelector(`[data-key="${old.dataset.key}"]`);
            if (!node) return;
            const typed = /^(cell|value)-/.test(old.dataset.key) && old.value !== old.defaultValue && old.value !== old.dataset.sent;
            if (typed) node.value = old.value;
            node.focus({ preventScroll: true });
            if (typed && node.type === 'text') node.setSelectionRange(old.selectionStart, old.selectionEnd);
        };
        if (!thing || !this.editable && !this.items || this.#isPart(thing)) {
            // Focus must not fall to the page when the panel goes.
            if (old && !old.dataset.key?.startsWith('cell')) this.#stage.focus({ preventScroll: true });
            // Beside the drawing the panel stays, also while the code has a mistake, or the drawing would jump.
            const stays = this.#shell.beside && (this.#model?.editable === true || this.#model?.items === true);
            panel.hidden = !stays;
            panel.classList.remove('has-thing');
            panel.replaceChildren(...stays ? [...this.#valueTable(), this.#tips()] : []);
            keep();
            return;
        }
        const { type } = this.#model, of = { thing, source: this.#source };
        // Enter sends the text, and the browser says once more that it changed when the field goes: by then another thing may have this place.
        let sent = null;
        const send = () => {
            const label = text.value.trim();
            if (label === (thing.label ?? '') || label === sent) return;
            sent = label;
            void this.#rename(of, label)?.then(ok => { if (!ok) sent = null; });
        };
        const nodes = [h('div', { class: 'details-head' }, h('strong', {}, this.#isLink(thing) ? this.#linkWord() : this.#isGroup(thing) ? 'Group' : this.#kindName(thing.kind)), button('close', 'Close', () => { this.select(null); this.#stage.focus({ preventScroll: true }); }))];
        const text = h('textarea', { rows: String(Math.min(6, (thing.label ?? '').split('\n').length)), 'data-key': 'label', autocomplete: 'off', spellcheck: 'false', value: thing.label ?? '', onkeydown: event => { if (event.key === 'Enter' && !event.shiftKey) { event.preventDefault(); send(); } }, onchange: send });
        const fixed = ['start', 'end'].includes(thing.kind) || type === 'state' && thing.kind !== 'state' && !this.#isLink(thing) && !this.#isGroup(thing);
        if (this.items ? this.#can('rename') : !fixed) nodes.push(field(this.items && isNumber(type, thing.kind) ? 'Value' : this.#linkOf(thing) ? 'Label' : this.items ? 'Text' : 'Name', text));
        if (this.items) nodes.push(...this.#valueRows(thing), ...this.#itemRows(thing), ...this.#valueTable());
        else if (this.#isLink(thing)) {
            nodes.push(...this.#linkRows(thing));
        } else {
            if (!this.#isGroup(thing) && !['start', 'end'].includes(thing.kind) && this.#model.kinds.length > 1) {
                const select = h('select', { 'data-key': 'kind', onchange: () => this.#send({ op: 'kind', id: thing.id, kind: select.value }) }, options(this.#model.kinds.map(k => [k.id, k.name]), thing.kind));
                nodes.push(field(isFlow(type) ? 'Shape' : 'Kind', select));
            }
            if (!this.#isGroup(thing) && this.#groups().length) {
                const select = h('select', { 'data-key': 'group', onchange: () => this.#send({ op: 'group', id: thing.id, group: select.value || null }) }, options(this.#groups().map(g => [g.id, plain(g.label || g.id)]), thing.group, 'None'));
                nodes.push(field('Group', select));
            }
            nodes.push(...this.#connectRows(thing), ...this.#idRow(thing));
        }
        nodes.push(h('div', { class: 'row' }, h('button', { type: 'button', onclick: () => this.dispatchEvent(new CustomEvent('show-code', { detail: thing })) }, icon('code'), 'Show code'),
            this.#can('remove') ? h('button', { type: 'button', class: 'danger', onclick: () => this.remove() }, icon('trash'), 'Delete') : null));
        panel.replaceChildren(...nodes);
        panel.hidden = false;
        panel.classList.add('has-thing');
        keep();
    }

    // What the mouse can do here, for the type at hand.
    #tips() {
        const { type, kinds } = this.#model, links = this.editable || this.#elements().some(e => e.actions & can.connect);
        return h('div', { class: 'tips' }, h('strong', {}, 'In the drawing'), h('ul', {}, [
            ['Click', 'something to change it'], ['Double-click', 'to rename'],
            kinds.length && ['Drag', 'from the left to add'],
            links && nextKinds[type] !== null && ['+', type === 'sequence' ? 'sends a message; drag it to choose who gets it' : 'adds a connected one; drag it to another to connect'],
            this.items && this.#elements().some(e => e.actions & (can.into | can.up | can.down)) && ['Drag', 'something to move it'],
            this.#isGrouped && this.#groups().length > 0 && ['Drag', 'a shape into a group or out of it'],
        ].filter(Boolean).map(([key, what]) => h('li', {}, h('b', {}, key), ` ${what}`))));
    }

    // The name that the text knows it by, as F2 in the code: for those who have no such key, too.
    #idRow(thing) {
        const { id, span: { start } } = thing, ahead = /^(?:(?:participant|actor|namespace|state|subgraph)[ \t]+)?/.exec(this.#source.slice(start, start + 200))[0].length, index = start + ahead;
        if (!this.#source.startsWith(id, index) || /[\p{L}\p{N}_]/u.test(this.#source.charAt(index + id.length))) return [];
        let sent = id;
        const input = h('input', { type: 'text', 'data-key': 'id', value: id, title: 'Another id is written wherever the diagram uses this one', autocomplete: 'off', autocapitalize: 'off', spellcheck: 'false', onchange: () => {
            const wanted = input.value.trim();
            if (wanted === sent) return;
            sent = wanted;
            void this.#change({ op: 'renameId', index, id: wanted }, { id: wanted }).then(ok => { if (!ok) sent = id; });
        } });
        return [field('Id in the code', input)];
    }

    // The two that a link joins, its kind and its direction.
    #linkRows(thing) {
        const nodes = [];
        nodes.push(h('p', { class: 'route' }, h('button', { type: 'button', class: 'as-link', onclick: () => this.#toElement(thing.from) }, plain(this.#name(thing.from))), icon('connect'),
            h('button', { type: 'button', class: 'as-link', onclick: () => this.#toElement(thing.to) }, plain(this.#name(thing.to)))));
        if (this.#model.linkKinds.length > 1) {
            const select = h('select', { 'data-key': 'kind', onchange: () => this.#send({ op: 'linkKind', index: thing.index, kind: select.value }) }, options(this.#model.linkKinds.map(k => [k.id, k.name]), thing.kind, this.#model.linkKinds.some(k => k.id === thing.kind) ? undefined : thing.kind));
            nodes.push(field('Line', select));
        }
        if (!oneWay.has(this.#model.type)) nodes.push(h('div', { class: 'row' }, h('button', { type: 'button', onclick: () => this.#send({ op: 'reverse', index: thing.index }) }, icon('swap'), 'Turn around')));
        return nodes;
    }

    // To link an element without the mouse, and its links.
    #connectRows(thing) {
        const nodes = [], { type } = this.#model, others = this.#elements().filter(e => this.items ? this.#can('connect', e) : e.kind !== 'start');
        if (this.#can('connect', thing) && others.length) {
            const select = h('select', { 'data-key': 'connect', class: 'connect-to', onkeydown: event => { if (event.key === 'Enter' && select.value) { event.preventDefault(); go(); } } }, options(others.map(e => [e.id, plain(e.label || this.#kindName(e.kind))]), null, 'Choose'));
            const go = () => { if (select.value) this.connect(thing.id, select.value, type === 'sequence' ? this.#links().at(-1)?.index ?? -1 : undefined); else select.focus(); };
            nodes.push(h('div', { class: 'field with-button' }, h('label', {}, h('span', {}, type === 'sequence' ? 'Send a message to' : 'Connect to'), select), button('check', 'Connect', go)));
        }
        const links = this.#links().filter(l => l.from === thing.id || l.to === thing.id);
        if (links.length) nodes.push(h('div', { class: 'field' }, h('span', {}, type === 'sequence' ? 'Messages' : 'Links'), h('ul', { class: 'link-list' }, links.slice(0, 30).map(l => h('li', {},
            h('button', { type: 'button', class: 'as-link', onclick: () => { this.select(this.#thingOfLink(l)); this.#stage.focus({ preventScroll: true }); } }, `${l.from === thing.id ? 'To' : 'From'} ${plain(this.#name(l.from === thing.id ? l.to : l.from))}${l.label ? `: ${plain(l.label)}` : ''}`))))));
        return nodes;
    }

    // What a statement is in, what is in it, and what it takes.
    #itemRows(thing) {
        const nodes = [], row = [], go = element => h('button', { type: 'button', class: 'as-link', onclick: () => { this.select(element); this.#stage.focus({ preventScroll: true }); } }, `${this.#kindName(element.kind)} ${plain(element.label)}`.trim());
        const outer = this.#elements().find(e => e.id === thing.group), inner = this.#isLink(thing) ? [] : this.#elements().filter(e => e.group === thing.id);
        if (outer) nodes.push(h('div', { class: 'field' }, h('span', {}, 'In'), h('div', {}, go(outer))));
        if (inner.length) nodes.push(h('div', { class: 'field' }, h('span', {}, 'In it'), h('ul', { class: 'link-list' }, inner.slice(0, 30).map(element => h('li', {}, go(element))))));
        if (this.#can('form', thing)) {
            const forms = this.#model.forms[thing.forms].map(form => [form.id, form.name]);
            // The icon of a pack, or several tags: what is written, until another is chosen.
            if (!forms.some(([id]) => id === thing.form)) forms.unshift([thing.form, thing.form || 'None']);
            const select = h('select', { 'data-key': 'form', onchange: () => this.#send({ op: 'kind', id: thing.id, kind: select.value }) }, options(forms, thing.form));
            nodes.push(field(formWords[this.#model.type] ?? 'Kind', select));
        }
        const link = this.#linkOf(thing);
        if (link) nodes.push(...this.#linkRows(link));
        else if (this.#can('connect', thing)) nodes.push(...this.#connectRows(thing));
        const act = (key, picture, name, does) => row.push(h('button', { type: 'button', 'data-key': key, onclick: does }, icon(picture), name));
        const homes = this.#newHomes(thing), isOut = !!thing.group && this.#can('into', thing) && this.#model.homes[thing.kind].includes('');
        if (homes.length || isOut) {
            const select = h('select', { 'data-key': 'home', onchange: () => { if (select.value) this.moveInto(homes.find(e => e.id === select.value) ?? null); } }, options([...isOut ? [['-', 'The top level']] : [], ...homes.slice(0, 500).map(e => [e.id, plain(e.label) || this.#kindName(e.kind)])], null, 'Choose'));
            nodes.push(field('Move into', select));
        }
        if (nested.has(this.#model.type) && this.#can('inside', thing)) act('inside', 'inside', 'Add in it', () => this.addInside());
        if (this.#can('add', thing)) act('add', 'plus', 'Add after', () => this.addAfter());
        if (this.#can('up', thing)) act('up', 'up', 'Move up', () => this.move(-1));
        if (this.#can('down', thing)) act('down', 'down', 'Move down', () => this.move(1));
        if (row.length) nodes.push(h('div', { class: 'row' }, row));
        return nodes;
    }

    #toElement(id) {
        const element = this.#elements().find(e => e.id === id);
        if (element) { this.select(element); this.#stage.focus({ preventScroll: true }); }
    }
}

// Mermaid reads their links one way only.
// Where the name of a value alone doesn't say what it is.
const valueNames = { From: 'Axis from', To: 'Axis to', Size: 'Size of the circle' };
const oneWay = new Set(['eventmodeling', 'sankey']);

const field = (label, node) => h('label', { class: 'field' }, h('span', {}, label), node);
const options = (list, value, empty) => [empty === undefined ? null : new Option(empty, ''), ...list.map(([id, name]) => new Option(name, id, false, id === value))];
/** The place at a part of a line's length, and that length. */
function along(line, part) {
    let length = 0;
    for (let i = 1; i < line.length; i++) length += Math.hypot(line[i].x - line[i - 1].x, line[i].y - line[i - 1].y);
    let left = length * part;
    for (let i = 1; i < line.length; i++) {
        const step = Math.hypot(line[i].x - line[i - 1].x, line[i].y - line[i - 1].y);
        if (left <= step && step) return { x: line[i - 1].x + (line[i].x - line[i - 1].x) * left / step, y: line[i - 1].y + (line[i].y - line[i - 1].y) * left / step, length };
        left -= step;
    }
    return null;
}
const isNumber = (type, kind) => kind === 'value' && (type === 'xychart' || type === 'radar') || type === 'sankey' && kind === 'link';

/** Where a thing stands in the text: its name, and the brackets with its label when they follow. */
function rangeOf({ span = { start: 0, length: 0 }, labelSpan }, source) {
    const end = labelSpan?.length ? labelSpan.start + labelSpan.length : 0;
    if (end <= span.start + span.length || labelSpan.start < span.start || source.slice(span.start, labelSpan.start).includes('\n')) return span;
    return { start: span.start, length: end + /^["`]*[\])}/\\|]*/.exec(source.slice(end, end + 8))[0].length - span.start };
}

/** A label without Mermaid's line breaks and markdown quotes, for lists. */
const plain = label => String(label).replace(/<br\s*\/?>|\\n|\n/gi, ' ').replace(/^"?`|`"?$/g, '').trim();

function arrow(a, b) {
    const angle = Math.atan2(b.y - a.y, b.x - a.x), node = document.createElementNS(ns, 'path');
    const at = turn => `${b.x - 11 * Math.cos(angle + turn)},${b.y - 11 * Math.sin(angle + turn)}`;
    node.setAttribute('d', `M${at(0.45)}L${b.x},${b.y}L${at(-0.45)}`);
    node.setAttribute('class', 'live head');
    return node;
}
