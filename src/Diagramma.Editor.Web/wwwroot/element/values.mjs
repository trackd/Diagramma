// The numbers, dates and lengths of a statement: how a drag of the drawing and the arrow keys change them. C# says what a pixel is worth, and writes them.

const units = [['w', 604800], ['d', 86400], ['h', 3600], ['m', 60], ['s', 1]];
const decimals = text => /\.(\d+)$/.exec(text)?.[1].length ?? 0;
const limited = (value, number) => Math.min(value.max === undefined ? Infinity : Number(value.max), Math.max(value.min === undefined ? -Infinity : Number(value.min), number));

/** How C# takes a number that is `step` exact: as many decimals as the value or the step has, a date in ISO form, a length in seconds. */
function textOf(value, number, step) {
    if (value.kind === 'date') return new Date(Math.round(number) * 1000).toISOString().replace(/(T00:00:00)?\.000Z$/, '');
    if (value.kind === 'duration') return `${Math.round(number)}s`;
    const own = decimals(value.text), text = number.toFixed(Math.min(12, Math.max(own, step < 1 ? Math.ceil(-Math.log10(step) - 1e-9) : 0)));
    // The zeros that the step brings are none that the author wrote.
    return decimals(text) > own ? text.replace(new RegExp(`(\\.\\d{${own}}\\d*?)0+$`), '$1').replace(/\.$/, '') : text;
}

/** How a person reads what `textOf` wrote. */
export function shown(value, text) {
    if (value.kind === 'duration') {
        const seconds = parseInt(text, 10), [unit, size] = units.slice(seconds % 604800 || !value.text.endsWith('w') ? 1 : 0).find(([, size]) => seconds % size === 0) ?? units.at(-1);
        return `${seconds / size}${unit}`;
    }
    return value.kind === 'date' ? text.replace('T', ' ') : text;
}

/** A value some steps on, as the values of an edit: from its field, which knows no direction. */
export function written(value, steps, grips) {
    if (value?.number === undefined) return {};
    const pull = grips?.find(grip => grip.values.some(own => own.name === value.name)), step = pull ? Number(pull.step) : value.kind === 'number' ? 10 ** -decimals(value.text) : 86400;
    const number = Number(value.number), next = limited(value, number + steps * step);
    return next === number ? {} : { [value.name]: textOf(value, next, step) };
}

/** What an arrow key does to a handle: the edge goes that way, by one step of its values. */
export function nudged(thing, grip, x, y, steps) {
    const values = {};
    for (const pull of grip?.values ?? []) {
        const value = thing.values.find(own => own.name === pull.name), way = Math.sign(Number(pull.x) * x + Number(pull.y) * y);
        // Around a circle, and across what goes only up, right and up are more.
        const alone = grip.values.length === 1 && !way ? x - y : way;
        if (value && alone) Object.assign(values, written(value, alone * steps, [{ ...grip, values: [pull] }]));
    }
    return values;
}

/** Sankey's column keeps its height, so the lowest link of one has its place at the bottom, and only its upper edge can move. Null when neither can. */
export function sideOf(grip, part, view) {
    if (grip.edge !== 'band') return grip.edge;
    const band = view.bandOf(part), all = view.parts.filter(other => other.kind !== 'edge' && other.h > 0);
    if (!band) return null;
    const low = Math.max(...all.map(other => other.y + other.h)), high = Math.min(...all.map(other => other.y));
    return band.bottom < low - 3 ? 'bottom' : band.top > high + 3 ? 'top' : null;
}

/** Where the handle of a grip stands in the drawing. */
export function gripPoint(grip, part, view, side = sideOf(grip, part, view)) {
    const middle = { x: part.x + part.w / 2, y: part.y + part.h / 2 };
    if (grip.form === 'angle') { const turn = 2 * Math.PI * Number(grip.turn), radius = Number(grip.radius); return { x: Number(grip.cx) + radius * Math.sin(turn), y: Number(grip.cy) - radius * Math.cos(turn) }; }
    switch (grip.edge) {
        case 'left': return { ...middle, x: part.x };
        case 'right': return { ...middle, x: part.x + part.w };
        case 'top': return { ...middle, y: part.y };
        case 'bottom': return { ...middle, y: part.y + part.h };
        case 'band': { const band = side && view.bandOf(part); return band ? { x: band.x, y: band[side] } : null; }
        default: return middle;
    }
}

// In these the scale or the places change with every value, so a formula is only a first guess: the drawing itself says where the edge went.
const moving = new Set(['treemap', 'venn', 'sankey']);

/** One drag of a handle. It draws what the value under the pointer would give, one drawing at a time. */
export class ValueDrag {
    kind = 'value'; tag = null; hold = null; over = false; ended = false; values = {};
    #zoom; #delta = { x: 0, y: 0 }; #place; #shown; #attempt; #view; #turn; #running = null; #wanted = false; #seen = new Map(); #drawn = '{}'; #goal = 0; #tries = 0; #side; #first = 0;

    constructor({ id, thing, grip, part, view, type, from, attempt, shown }) {
        Object.assign(this, { id, thing, grip, part, first: part, from });
        [this.#zoom, this.#view, this.#attempt, this.#shown] = [view.zoom, view, attempt, shown];
        this.follows = moving.has(type);
        this.#turn = Number(grip.turn ?? 0);
        this.#side = sideOf(grip, part, view);
        this.#place = gripPoint(grip, part, view, this.#side);
    }

    /** Whether the edge moves across, not up and down. */
    get #isAcross() { return Number(this.grip.values[0].x) !== 0; }

    get moved() { return this.tag !== null; }

    begin() {
        this.hold = this.#view.hold();
        if (this.follows) {
            const value = this.#own(this.grip.values[0]);
            this.#first = this.#edge(this.part);
            this.#seen.set(Number(value.number), this.#first);
        }
    }

    #own(pull) { return this.thing.values.find(value => value.name === pull.name); }

    // In the pane, which stays when a drawing gets another size.
    #edge(part) { const at = gripPoint(this.grip, part, this.#view, this.#side), { x, y } = at ? this.#view.toPane(at.x, at.y) : { x: NaN, y: NaN }; return this.#isAcross ? x : y; }

    /** The pointer went this far in the window: a drawing shown on the way can have other places for all. */
    to(x, y) {
        this.#delta = { x: x / this.#zoom, y: y / this.#zoom };
        this.#tries = 0;
        if (this.follows) {
            this.#goal = this.#first + (this.#isAcross ? x : y);
            this.#guess();
        } else this.values = this.grip.form === 'angle' ? this.#byAngle() : this.#byLine();
        this.#wanted = true;
        this.#running ??= this.#run().finally(() => { this.#running = null; });
    }

    #byLine() {
        const values = {}, numbers = new Map(this.thing.values.map(value => [value.name, Number(value.number)])), step = Number(this.grip.step);
        for (const pull of this.grip.values) {
            const value = this.#own(pull), number = Number(value.number), next = limited(value, number + Math.round((this.#delta.x * pull.x + this.#delta.y * pull.y) / step) * step);
            if (Math.abs(next - number) > step / 1e6) values[pull.name] = textOf(value, next, step);
            numbers.set(pull.name, next);
        }
        // One end stops before the other: a bar has no less than one step.
        const length = numbers.has('End') && numbers.has('Start') ? numbers.get('End') - numbers.get('Start') : numbers.get('Length');
        return this.grip.edge && length !== undefined && length < step ? this.values : values;
    }

    // The slice ends, and the last one begins, where the pointer is on its way around the circle.
    #byAngle() {
        const { grip } = this, before = Number(grip.before), others = Number(grip.others), step = Number(grip.step), value = this.#own(grip.values[0]), number = Number(value.number);
        const turn = Math.atan2(this.#place.x + this.#delta.x - grip.cx, grip.cy - this.#place.y - this.#delta.y) / (2 * Math.PI);
        this.#turn += (turn - this.#turn) - Math.round(turn - this.#turn);
        const at = grip.last ? Math.min(1, Math.max(0.02, this.#turn)) : Math.max(before / others, Math.min(0.98, this.#turn));
        const wanted = grip.last ? before / at - others : (at * others - before) / (1 - at);
        const next = limited(value, Math.max(step, number + Math.round((wanted - number) / step) * step));
        return next === number ? {} : { [value.name]: textOf(value, next, step) };
    }

    // The value whose edge is at the pointer, from those that were drawn: between two around it, or further out.
    #guess() {
        const pull = this.grip.values[0], value = this.#own(pull), step = Number(this.grip.step), start = Number(value.number), least = Math.max(step, Number(value.min ?? 0));
        const all = [...this.#seen].filter(([, edge]) => !Number.isNaN(edge)).sort((a, b) => a[0] - b[0]), off = edge => edge - this.#goal;
        // Of those that come as close, the one that changes least: where the edge goes no further, a larger value brings nothing.
        const nearest = Math.min(...all.map(one => Math.abs(off(one[1])))), best = all.filter(one => Math.abs(off(one[1])) <= nearest + 0.5).reduce((a, b) => Math.abs(b[0] - start) < Math.abs(a[0] - start) ? b : a);
        // Where the edge cannot get to the pointer, as when a tile that grows changes places with its neighbour, a pixel is still worth what it was at the start.
        let number = best[0];
        if (Math.abs(off(best[1])) > 4 && Math.abs(off(best[1])) > this.#coarse(all, best)) {
            const guess = this.#byFormula(value, start, step, least);
            if (Math.abs(guess - start) > Math.abs(number - start)) number = guess;
        }
        this.values = number === start ? {} : { [value.name]: textOf(value, number, step) };
        if (Math.abs(off(best[1])) < 0.6 || this.#tries > 16) return false;
        let next = null, near = Infinity;
        for (let i = 1; i < all.length; i++) {
            const [a, b] = [all[i - 1], all[i]], [from, to] = [off(a[1]), off(b[1])];
            if (from * to >= 0 || b[0] - a[0] < step * 1.5 || Math.min(Math.abs(from), Math.abs(to)) >= near) continue;
            near = Math.min(Math.abs(from), Math.abs(to));
            // Where the line between them crosses, and now and then the middle: the edge can jump.
            const share = this.#tries % 3 === 2 ? 0.5 : Math.min(0.95, Math.max(0.05, from / (from - to)));
            next = a[0] + (b[0] - a[0]) * share;
        }
        if (next === null) {
            const grows = Math.sign(Number(pull[this.#isAcross ? 'x' : 'y'])) * (this.#side === 'top' && this.grip.edge === 'band' ? -1 : 1), more = (this.#goal - best[1]) * grows > 0, end = more ? all.at(-1) : all[0], last = more ? all.at(-2) : all[1];
            const going = last ? (end[1] - last[1]) / (end[0] - last[0]) * grows : 0;
            // It goes no further: the edge of the whole, a drawing that has only this, or one that took another order.
            if (!more && end[0] <= least || more && end[0] > 200 * Math.max(start, step) || last && (going < 0 || this.#tries > 2 && Math.abs(last[1] - end[1]) < 0.3 && Math.abs(last[0] - end[0]) > 0.2 * end[0])) return false;
            // As the last two say, or a little further than it was, and never more than twice or half.
            const share = going > 0 ? Math.abs(off(end[1])) / going / end[0] * 1.1 : Math.abs(off(end[1])) / 200;
            next = more ? end[0] * (1 + Math.min(1, Math.max(0.03, share))) : end[0] / (1 + Math.min(1, Math.max(0.03, share)));
            if (Math.abs(next - end[0]) < step) next = end[0] + (more ? step : -step);
        }
        next = limited(value, Math.max(least, start + Math.round((next - start) / step) * step));
        if (this.#seen.has(this.#key(next))) return false;
        this.#next = this.#key(next);
        return true;
    }
    #next = null;

    // How far the edge goes by one step of the value, near the best one.
    #coarse(all, best) {
        const near = all.filter(one => one !== best && Math.abs(one[0] - best[0]) <= Number(this.grip.step) * 1.5).map(one => Math.abs(one[1] - best[1]));
        return near.length && Number(this.grip.step) > 1 ? Math.min(...near) : 0;
    }

    #byFormula(value, start, step, least) {
        const pull = this.grip.values[0], far = this.#isAcross ? this.#delta.x : this.#delta.y, way = this.grip.edge === 'band' && this.#side === 'top' ? -1 : 1;
        const wanted = this.grip.form === 'square' ? start * Math.max(0, 1 + far / Number(this.grip.radius)) ** 2 : start + far * way * Number(this.#isAcross ? pull.x : pull.y);
        return limited(value, Math.max(least, start + Math.round((wanted - start) / step) * step));
    }
    #key(number) { return Number(number.toPrecision(12)); }

    async #run() {
        while (this.#wanted && !this.over) {
            this.#wanted = false;
            const pull = this.grip.values[0];
            let { values } = this, trying = null;
            if (this.follows) {
                this.#next = null;
                if (this.#guess()) { trying = this.#next; values = { [pull.name]: textOf(this.#own(pull), trying, Number(this.grip.step)) }; this.#tries++; }
            }
            const text = JSON.stringify(values);
            if (text === this.#drawn) continue;
            const answer = await this.#attempt(Object.keys(values).length ? values : Object.fromEntries(this.grip.values.map(({ name }) => [name, this.#same(this.#own({ name }))]))).catch(() => null);
            if (this.over) return;
            const part = answer?.parts.find(part => part.start === this.first.start && part.kind === this.first.kind && part.grips?.length);
            if (part) {
                this.part = part;
                this.#drawn = text;
                this.#view.show(answer.svg, answer.width, answer.height, answer.parts);
                this.#shown(this);
            }
            if (trying !== null) { this.#seen.set(trying, part ? this.#edge(part) : NaN); this.#wanted = true; }
        }
    }

    // What the source has, for a pointer that came back.
    #same(value) { return value.kind === 'number' ? value.text : textOf(value, Number(value.number), 1); }

    /** The values, when the last drawing for them is done. */
    async settled() {
        while (this.#running) await this.#running;
        return this.values;
    }
}
