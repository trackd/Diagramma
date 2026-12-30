// The drawing: the SVG in a shadow root, moved and zoomed as one piece, and a layer above it for outlines and handles.
// Coordinates: "drawing" ones are the engine's (parts have them), "pane" ones are pixels from the pane's corner.

const minZoom = 0.05, maxZoom = 16;
// Elements that could run or fetch something. The engine writes none; a drawing that has one isn't shown.
const unwanted = 'script, foreignObject, iframe, object, embed, audio, video, animate, set, animateTransform, animateMotion';

/** Points along a line, in the drawing's places. */
function pointsOf({ shape, to }) {
    const length = shape.getTotalLength(), steps = Math.min(200, Math.max(1, Math.ceil(length / 6)));
    return Array.from({ length: steps + 1 }, (_, i) => { const { x, y } = shape.getPointAtLength(length * i / steps).matrixTransform(to); return { x, y }; });
}
const paintOf = shape => { const { stroke, strokeWidth } = getComputedStyle(shape); return `${stroke} ${strokeWidth}`; };

/** The drawing as a node, or null when it is no SVG. */
export function readSvg(text) {
    const parsed = new DOMParser().parseFromString(text, 'image/svg+xml');
    const svg = parsed.documentElement;
    if (svg.localName !== 'svg' || parsed.querySelector('parsererror')) return null;
    if (svg.querySelector(unwanted)) return null;
    for (const node of [svg, ...svg.querySelectorAll('*')])
        for (const { name } of [...node.attributes]) if (/^on/i.test(name)) node.removeAttribute(name);
    // A link in a drawing opens beside the editor, never in its place.
    for (const link of svg.querySelectorAll('a')) { link.setAttribute('target', '_blank'); link.setAttribute('rel', 'noopener noreferrer'); link.setAttribute('tabindex', '-1'); }
    return document.importNode(svg, true);
}

export class DrawingView extends EventTarget {
    #pane; #holder; #shadow; #svg = null; #zoom = 1; #x = 0; #y = 0; #size = { width: 0, height: 0 }; #offset = { x: 0, y: 0 };
    #lines = []; #parts = []; #fits = true; #pointers = new Map(); #pinch = null; #panning = null;

    constructor(pane) {
        super();
        this.#pane = pane;
        this.#holder = pane.querySelector('.drawing-holder');
        this.#shadow = this.#holder.attachShadow({ mode: 'open' });
        const sheet = new CSSStyleSheet();
        sheet.replaceSync(':host{all:initial;position:absolute;left:0;top:0;transform-origin:0 0} svg{display:block;user-select:none;-webkit-user-select:none}');
        this.#shadow.adoptedStyleSheets = [sheet];
        pane.addEventListener('wheel', event => this.#wheel(event), { passive: false });
        pane.addEventListener('pointerdown', event => this.#down(event));
        pane.addEventListener('pointermove', event => this.#move(event));
        for (const name of ['pointerup', 'pointercancel']) pane.addEventListener(name, event => this.#up(event));
        // A click on a drawing's link selects its element; with Ctrl it opens.
        this.#shadow.addEventListener('click', event => { if (event.target.closest?.('a') && !(event.ctrlKey || event.metaKey)) event.preventDefault(); });
        new ResizeObserver(() => { if (this.#fits) this.fit(); else this.#apply(); }).observe(pane);
    }

    get svg() { return this.#svg; }
    get zoom() { return this.#zoom; }
    get parts() { return this.#parts; }

    show(svg, width, height, parts) {
        const first = this.#svg === null;
        this.#lay(svg);
        this.#shadow.replaceChildren(svg);
        this.#svg = svg;
        this.#size = { width, height };
        // Some types say `width="100%"`, which here would be a part of the pane.
        const { width: w, height: h } = svg;
        this.#natural = { width: w.baseVal.unitType === SVGLength.SVG_LENGTHTYPE_PERCENTAGE ? width : w.baseVal.value, height: h.baseVal.unitType === SVGLength.SVG_LENGTHTYPE_PERCENTAGE ? height : h.baseVal.value };
        const box = svg.viewBox?.baseVal;
        this.#offset = box && box.width ? { x: box.x, y: box.y } : { x: 0, y: 0 };
        this.#parts = parts;
        this.#lines = [];
        this.#linesRead = false;
        this.#words = null;
        if (first || this.#fits && !this.#held) this.fit(); else this.#apply();
    }
    #linesRead = false; #natural = null; #words = null;

    // The canvas takes the diagram's background, so that the diagram stands on it and not on a sheet of its own.
    #lay(svg) {
        const sheet = [...svg.children].find(node => !['metadata', 'title', 'desc', 'defs', 'style'].includes(node.localName));
        if (sheet?.localName !== 'rect' || sheet.getAttribute('width') !== '100%') { this.#pane.style.removeProperty('--paper'); return; }
        sheet.dataset.paper ??= sheet.getAttribute('fill');
        sheet.setAttribute('fill', 'none');
        this.#pane.style.setProperty('--paper', sheet.dataset.paper);
    }

    /** Keeps place and zoom while other drawings are shown, until `release`; `restore` brings this one back. */
    hold() {
        const svg = this.#svg, parts = this.#parts, size = this.#size, { x, y } = { x: this.#x, y: this.#y }, zoom = this.#zoom;
        this.#held = true;
        const release = () => { this.#held = false; };
        return { release, restore: () => { this.show(svg, size.width, size.height, parts); [this.#x, this.#y, this.#zoom] = [x, y, zoom]; release(); this.#apply(); } };
    }
    #held = false;

    /** Places to click that the engine gave no part for. */
    add(parts) { this.#parts = [...this.#parts, ...parts]; }

    /** The drawing's words with the boxes around them, each line on its own. */
    words() {
        if (this.#words || !this.#svg) return this.#words ?? [];
        const back = this.#svg.getScreenCTM()?.inverse();
        return this.#words = !back ? [] : [...this.#svg.querySelectorAll('text')].slice(0, 5000).flatMap(node => {
            const text = node.textContent.trim(), box = text && node.getBoundingClientRect();
            return box && box.width ? [{ text, ...between(back, box) }] : [];
        });
    }

    /** The whole drawing in the pane. */
    get bounds() { return { x: this.#x, y: this.#y, w: this.#size.width * this.#zoom, h: this.#size.height * this.#zoom }; }

    /** The filled path that lies in a part and reaches most of its edges, the largest of those: its outline, the way from its own places to the drawing's, and its box. Null without one. */
    shapeIn(part) {
        const toScreen = this.#svg?.getScreenCTM(), back = toScreen?.inverse();
        let best = null, most = 0;
        // Another slice can lie in the box of a slice and its row of the legend.
        const edges = box => [box.x - part.x, box.y - part.y, box.x + box.w - part.x - part.w, box.y + box.h - part.y - part.h].filter(off => Math.abs(off) < 2).length;
        if (back) for (const shape of this.#svg.querySelectorAll('path')) {
            const matrix = shape.getScreenCTM();
            if (!matrix || getComputedStyle(shape).fill === 'none') continue;
            const box = between(back, shape.getBoundingClientRect());
            if (!holds(part, box)) continue;
            const reach = edges(box) + 1 - 1 / (1 + box.w * box.h);
            if (reach > most) { most = reach; best = { d: shape.getAttribute('d'), to: back.multiply(matrix), box, path: shape }; }
        }
        return best;
    }

    /** What an SVG transform says to draw such an outline over the pane. */
    transformOf({ to }) {
        const zoom = this.#zoom;
        return `matrix(${[to.a * zoom, to.b * zoom, to.c * zoom, to.d * zoom, (to.e - this.#offset.x) * zoom + this.#x, (to.f - this.#offset.y) * zoom + this.#y].join(' ')})`;
    }

    clear() {
        this.#shadow.replaceChildren();
        this.#pane.style.removeProperty('--paper');
        this.#svg = null;
        this.#parts = [];
        this.#lines = [];
        this.#fits = true;
        this.#apply();
    }

    fit() {
        const { clientWidth, clientHeight } = this.#pane, { width, height } = this.#size;
        if (!width || !height || !clientWidth || !clientHeight) return;
        const room = Math.min(48, clientWidth / 10);
        this.#zoom = clamp(Math.min((clientWidth - 2 * room) / width, (clientHeight - 2 * room) / height, 1.5));
        this.#x = (clientWidth - width * this.#zoom) / 2;
        this.#y = (clientHeight - height * this.#zoom) / 2;
        this.#fits = true;
        this.#apply();
    }

    zoomTo(zoom, x = this.#pane.clientWidth / 2, y = this.#pane.clientHeight / 2) {
        zoom = clamp(zoom);
        this.#x = x - (x - this.#x) * zoom / this.#zoom;
        this.#y = y - (y - this.#y) * zoom / this.#zoom;
        this.#zoom = zoom;
        this.#fits = false;
        this.#apply();
    }

    pan(x, y) {
        this.#x += x;
        this.#y += y;
        this.#fits = false;
        this.#apply();
    }

    toPane(x, y) { return { x: (x - this.#offset.x) * this.#zoom + this.#x, y: (y - this.#offset.y) * this.#zoom + this.#y }; }
    fromPane(x, y) { return { x: (x - this.#x) / this.#zoom + this.#offset.x, y: (y - this.#y) / this.#zoom + this.#offset.y }; }
    fromEvent(event) {
        const box = this.#pane.getBoundingClientRect();
        return this.fromPane(event.clientX - box.left, event.clientY - box.top);
    }
    boxOf(part) {
        const a = this.toPane(part.x, part.y);
        return { x: a.x, y: a.y, w: part.w * this.#zoom, h: part.h * this.#zoom };
    }

    /** Moves the drawing as little as needed for the part to be in view. */
    reveal(part) {
        const box = this.boxOf(part), { clientWidth, clientHeight } = this.#pane, edge = 24;
        const by = (start, length, room) => start < edge ? edge - start : start + length > room - edge ? Math.max(edge - start, room - edge - start - length) : 0;
        const x = by(box.x, box.w, clientWidth), y = by(box.y, box.h, clientHeight);
        if (x || y) this.pan(x, y);
    }

    // The smallest of these parts that the shape at a place lies in.
    #shapeAt(point, parts) {
        const toScreen = this.#svg?.getScreenCTM();
        if (!toScreen) return null;
        const at = new DOMPoint(point.x, point.y).matrixTransform(toScreen), back = toScreen.inverse();
        for (const shape of [...this.#svg.querySelectorAll('path')].reverse()) {
            const matrix = shape.getScreenCTM();
            if (!matrix || getComputedStyle(shape).fill === 'none' || !shape.isPointInFill(at.matrixTransform(matrix.inverse()))) continue;
            const box = between(back, shape.getBoundingClientRect()), found = parts.find(part => holds(part, box));
            if (found) return found;
        }
        return null;
    }

    /** The part at a place: the smallest box around it, or a link's line close by. */
    partAt(point, wanted = () => true) {
        const under = this.#parts.filter(part => part.kind !== 'edge' && wanted(part) && point.x >= part.x && point.x <= part.x + part.w && point.y >= part.y && point.y <= part.y + part.h)
            .sort((a, b) => a.w * a.h - b.w * b.h);
        let best = under[0] ?? null;
        // Boxes that cross, as those of a pie's slices do: the shape under the pointer says which.
        if (under.length > 1 && !holds(under[1], best)) best = this.#shapeAt(point, under) ?? best;
        if (best && best.kind !== 'group') return best;
        let near = 9 / this.#zoom, line = null;
        for (const { part, points } of this.lines()) {
            if (!wanted(part)) continue;
            if (point.x < part.x - near || point.x > part.x + part.w + near || point.y < part.y - near || point.y > part.y + part.h + near) continue;
            for (let i = 1; i < points.length; i++) {
                const far = distance(point, points[i - 1], points[i]);
                if (far < near) { near = far; line = part; }
            }
        }
        line ??= this.#labelled(point, wanted);
        if (line) return line;
        // A link whose line wasn't found, such as one that is only an arrow and a label.
        const loose = this.#parts.filter(part => part.kind === 'edge' && wanted(part) && !this.#lines.some(l => l.part === part)
            && point.x >= part.x && point.x <= part.x + part.w && point.y >= part.y && point.y <= part.y + part.h);
        return loose.sort((a, b) => a.w * a.h - b.w * b.h)[0] ?? best;
    }

    // A link's words may stand beside its line: the link whose line is closest to the middle of the words under the pointer.
    #labelled(point, wanted) {
        const pane = this.#pane.getBoundingClientRect(), at = this.toPane(point.x, point.y);
        const word = this.#shadow.elementsFromPoint(at.x + pane.left, at.y + pane.top).find(node => node.closest?.('text') && this.#shadow.contains(node))?.closest('text');
        if (!word) return null;
        const box = word.getBoundingClientRect(), middle = this.fromPane(box.x + box.width / 2 - pane.left, box.y + box.height / 2 - pane.top);
        let best = null, near = 40;
        for (const { part, points } of this.lines()) {
            if (!wanted(part) || middle.x < part.x - 4 || middle.x > part.x + part.w + 4 || middle.y < part.y - 4 || middle.y > part.y + part.h + 4) continue;
            for (let i = 1; i < points.length; i++) {
                const far = distance(middle, points[i - 1], points[i]);
                if (far < near) { near = far; best = part; }
            }
        }
        return best;
    }

    // The engine gives a link's box; its line is the open path in the picture that fills that box best.
    lines() {
        if (this.#linesRead || !this.#svg) return this.#lines;
        this.#linesRead = true;
        const edges = this.#parts.filter(part => part.kind === 'edge');
        if (!edges.length || edges.length > 2000) return this.#lines;
        const shapes = [];
        for (const shape of this.#svg.querySelectorAll('path, line, polyline')) {
            // A run of lines may have its paint from the group around it.
            if (shape.localName === 'path' && shape.closest('[fill]')?.getAttribute('fill') !== 'none') continue;
            let box;
            try { box = shape.getBBox(); } catch { continue; }
            const to = this.#svg.getScreenCTM()?.inverse()?.multiply(shape.getScreenCTM());
            if (!to) continue;
            const a = new DOMPoint(box.x, box.y).matrixTransform(to), b = new DOMPoint(box.x + box.width, box.y + box.height).matrixTransform(to);
            shapes.push({ shape, to, x: Math.min(a.x, b.x), y: Math.min(a.y, b.y), right: Math.max(a.x, b.x), bottom: Math.max(a.y, b.y) });
        }
        const pairs = [];
        for (const part of edges) for (const item of shapes) {
            const slack = 4;
            if (item.x < part.x - slack || item.y < part.y - slack || item.right > part.x + part.w + slack || item.bottom > part.y + part.h + slack) continue;
            pairs.push({ part, item, rest: part.w + part.h - (item.right - item.x) - (item.bottom - item.y) });
        }
        pairs.sort((a, b) => a.rest - b.rest);
        const donePart = new Set(), doneShape = new Set();
        for (const { part, item } of pairs) {
            if (donePart.has(part) || doneShape.has(item)) continue;
            donePart.add(part);
            doneShape.add(item);
            this.#lines.push({ part, points: pointsOf(item), item });
        }
        // A label can stand in a gap of its line. The other half is what is left over within this link alone.
        const owners = new Map();
        for (const { part, item } of pairs) if (!doneShape.has(item)) owners.set(item, owners.has(item) ? null : part);
        for (const [item, part] of owners) {
            const line = part && this.#lines.find(l => l.part === part);
            if (!line || line.isWhole || paintOf(item.shape) !== paintOf(line.item.shape)) continue;
            const more = pointsOf(item), gap = (from, to) => Math.hypot(from.at(-1).x - to[0].x, from.at(-1).y - to[0].y);
            line.points = gap(line.points, more) <= gap(more, line.points) ? [...line.points, ...more] : [...more, ...line.points];
            line.isWhole = true;
        }
        return this.#lines;
    }

    /** Where a band begins, as Sankey's links are: the first and last corner of the polygon that fills the part. Null without one. */
    bandOf(part) {
        for (const shape of this.#svg?.querySelectorAll('polygon') ?? []) {
            const box = shape.getBBox();
            if (Math.abs(box.x - part.x) > 1 || Math.abs(box.y - part.y) > 1 || Math.abs(box.width - part.w) > 1 || Math.abs(box.height - part.h) > 1) continue;
            const first = shape.points.getItem(0), last = shape.points.getItem(shape.points.numberOfItems - 1);
            return { x: last.x, top: first.y, bottom: last.y };
        }
        return null;
    }

    lineOf(part) { return this.lines().find(line => line.part === part)?.points ?? null; }

    #apply() {
        this.#holder.style.transform = `translate(${this.#x}px, ${this.#y}px)`;
        // The drawing gets a size, and its viewBox does the rest. Scaled as a layer, Chromium 150 (in VS Code 1.151) left the labels at the zoom before.
        if (this.#svg) {
            this.#svg.style.width = `${this.#natural.width * this.#zoom}px`;
            this.#svg.style.height = `${this.#natural.height * this.#zoom}px`;
        }
        this.#pane.style.setProperty('--dot', `${dots(this.#zoom)}px`);
        this.#pane.style.setProperty('--dot-x', `${this.#x}px`);
        this.#pane.style.setProperty('--dot-y', `${this.#y}px`);
        this.dispatchEvent(new Event('moved'));
    }

    #wheel(event) {
        event.preventDefault();
        const box = this.#pane.getBoundingClientRect();
        const unit = event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? this.#pane.clientHeight : 1;
        if (event.ctrlKey || event.metaKey || !event.shiftKey && Math.abs(event.deltaY) >= 100 && event.deltaX === 0) {
            const by = Math.exp(-Math.max(-120, Math.min(120, event.deltaY * unit)) * (event.ctrlKey && Math.abs(event.deltaY) < 50 ? 0.01 : 0.0018));
            this.zoomTo(this.#zoom * by, event.clientX - box.left, event.clientY - box.top);
        } else {
            // Two fingers on a touch pad, or Shift and the wheel.
            this.pan(-(event.deltaX || event.shiftKey && event.deltaY) * unit, event.shiftKey ? 0 : -event.deltaY * unit);
        }
    }

    // The page starts panning itself: it knows whether a press is on something.
    startPan(event) {
        this.#panning = { id: event.pointerId, x: event.clientX, y: event.clientY, moved: false };
        try { this.#pane.setPointerCapture(event.pointerId); } catch { /* The pointer is already gone. */ }
    }
    get panned() { return this.#panning?.moved ?? false; }

    #down(event) {
        if (event.pointerType !== 'touch') return;
        this.#pointers.set(event.pointerId, event);
        if (this.#pointers.size === 2) {
            this.#pinch = this.#spread();
            this.#panning = null;
            this.dispatchEvent(new Event('pinch'));
        }
    }

    #spread() {
        const [a, b] = [...this.#pointers.values()], box = this.#pane.getBoundingClientRect();
        return { far: Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY) || 1, x: (a.clientX + b.clientX) / 2 - box.left, y: (a.clientY + b.clientY) / 2 - box.top };
    }

    #move(event) {
        if (this.#pointers.has(event.pointerId)) this.#pointers.set(event.pointerId, event);
        if (this.#pinch && this.#pointers.size === 2) {
            const now = this.#spread();
            this.pan(now.x - this.#pinch.x, now.y - this.#pinch.y);
            this.zoomTo(this.#zoom * now.far / this.#pinch.far, now.x, now.y);
            this.#pinch = now;
            return;
        }
        const pan = this.#panning;
        if (!pan || pan.ended || pan.id !== event.pointerId) return;
        const x = event.clientX - pan.x, y = event.clientY - pan.y;
        if (!pan.moved && Math.hypot(x, y) < 4) return;
        pan.moved = true;
        this.#pane.classList.add('is-panning');
        pan.x = event.clientX;
        pan.y = event.clientY;
        this.pan(x, y);
    }

    #up(event) {
        this.#pointers.delete(event.pointerId);
        if (this.#pointers.size < 2) this.#pinch = null;
        if (this.#panning?.id === event.pointerId) {
            // The click that follows asks whether this was a pan.
            const pan = this.#panning;
            pan.ended = true;
            setTimeout(() => { if (this.#panning === pan) this.#panning = null; });
            this.#pane.classList.remove('is-panning');
        }
    }
}

const clamp = zoom => Math.min(maxZoom, Math.max(minZoom, zoom));

function dots(zoom) {
    let step = 20 * zoom;
    while (step < 14) step *= 2;
    while (step > 40) step /= 2;
    return step;
}

function distance(p, a, b) {
    const x = b.x - a.x, y = b.y - a.y, length = x * x + y * y;
    const t = length ? Math.max(0, Math.min(1, ((p.x - a.x) * x + (p.y - a.y) * y) / length)) : 0;
    return Math.hypot(p.x - a.x - t * x, p.y - a.y - t * y);
}

// A box on the screen in the drawing's own places.
function between(back, box) {
    const a = new DOMPoint(box.left, box.top).matrixTransform(back), b = new DOMPoint(box.right, box.bottom).matrixTransform(back);
    return { x: Math.min(a.x, b.x), y: Math.min(a.y, b.y), w: Math.abs(b.x - a.x), h: Math.abs(b.y - a.y) };
}

const holds = (outer, inner) => inner.x >= outer.x - 2 && inner.y >= outer.y - 2 && inner.x + inner.w <= outer.x + outer.w + 2 && inner.y + inner.h <= outer.y + outer.h + 2;
