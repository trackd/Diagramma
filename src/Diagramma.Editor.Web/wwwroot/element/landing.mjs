// Where a statement goes that is dragged over the drawing: into another one, or before or behind one beside it.

// Here the drawing has an order of its own, so that only what a thing is in can be shown.
const unordered = new Set(['treemap', 'architecture']);
// Which way those in one parent stand when there are not two to see it by.
const across = { timeline: ['period', 'section'], journey: ['task', 'section'] };

const middle = part => ({ x: part.x + part.w / 2, y: part.y + part.h / 2 });

/**
 * `own`: what is dragged. `hit`: what is under the pointer, or null beside everything. `point`: the pointer, in the drawing's places.
 * `model`: elements, homes and type. `partOf`: their parts. `can(what, thing)`: what a thing takes.
 * Gives null where it cannot land or stands already, else { parent, before, side, at }: `parent` and `before` are elements or null, and
 * the mark is a line on the `side` of `at`, or all of `at` without one; `at` is null for the diagram itself.
 */
export function landing({ own, hit, point, model, partOf, can }) {
    const { elements, type } = model, byId = new Map(elements.map(element => [element.id, element])), parent = thing => byId.get(thing.group) ?? null;
    const homes = can('into', own) ? model.homes?.[own.kind] ?? [] : [], order = !unordered.has(type);
    const takes = thing => thing ? can('inside', thing) && homes.includes(thing.kind) : homes.includes('');
    const inside = thing => elements.filter(e => e !== own && e.group === (thing?.id ?? null) && e.kind !== 'link' && partOf.has(e));
    const isDown = (all, thing) => {
        const [a, b] = all.map(e => middle(partOf.get(e)));
        return a && b ? Math.abs(b.y - a.y) >= Math.abs(b.x - a.x) : !across[type]?.includes(thing.kind);
    };
    const land = (into, before, at, side = null) => {
        const around = elements.filter(e => e.group === own.group && e.kind !== 'link'), next = around[around.indexOf(own) + 1] ?? null;
        // Where it is now.
        if ((into?.id ?? null) === (own.group ?? null) && (before === own || before === next || !order)) return null;
        return { parent: into, before, at, side };
    };
    const beside = (thing, isLater, isLine) => {
        const all = elements.filter(e => e.group === thing.group && e.kind !== 'link');
        return land(parent(thing), isLater ? all[all.indexOf(thing) + 1] ?? null : thing, thing, isLine ? isLater ? 'bottom' : 'top' : isLater ? 'right' : 'left');
    };

    for (let thing = hit; thing; thing = parent(thing)) if (thing === own) return null;
    for (let thing = hit; thing; thing = parent(thing)) {
        const part = partOf.get(thing), holds = takes(thing), isSibling = order && part && thing.kind !== 'link' && thing.kind !== 'name' && (takes(parent(thing)) || parent(thing) === parent(own)) && (thing.kind === own.kind || !holds);
        if (isSibling) {
            const all = [thing, ...inside(parent(thing)).filter(e => e !== thing)], isLine = isDown(all, own);
            const place = isLine ? (point.y - part.y) / part.h : (point.x - part.x) / part.w;
            // The middle of one that takes it is in it, its ends are beside it.
            if (!holds || place < 0.25 || place > 0.75) return beside(thing, place > 0.5, isLine);
        }
        if (!holds) continue;
        const all = order && thing.kind !== own.kind ? inside(thing) : [];
        if (all.length) {
            const isLine = isDown(all, own), next = all.find(e => { const to = middle(partOf.get(e)); return isLine ? point.y < to.y : point.x < to.x; });
            return next ? beside(next, false, isLine) : beside(all.at(-1), true, isLine);
        }
        return land(thing, null, thing);
    }
    return own.group && !hit && takes(null) ? land(null, null, null) : null;
}

/** The two ends of the line that marks a side of a box. */
export function edgeOf({ x, y, w, h }, side, room = 5) {
    switch (side) {
        case 'top': return [x, y - room, x + w, y - room];
        case 'bottom': return [x, y + h + room, x + w, y + h + room];
        case 'left': return [x - room, y, x - room, y + h];
        default: return [x + w + room, y, x + w + room, y + h];
    }
}
