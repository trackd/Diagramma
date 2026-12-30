// The reader's diagrams, kept in this browser only.
import { erase, read, readList, write } from './storage.mjs';
import * as versions from './versions.mjs';

export { trouble } from './storage.mjs';

const textKey = id => `draft.${id}`;
// Links are made by others: the diagrams that only came from one, and that nobody changed here, have this much place together.
export const mostLinked = { count: 20, size: 500_000 };

/** [{id, name, changed, linked?}], the last changed first. `linked` came from a link and is still as it was there. */
export const list = () => readList('drafts', d => typeof d.id === 'string' && typeof d.name === 'string').sort((a, b) => b.changed - a.changed);

const keepList = all => write('drafts', JSON.stringify(all), versions.makeRoom);
const change = (id, values) => keepList(list().map(d => d.id === id ? { ...d, linked: undefined, ...values } : d));

export const current = () => list().find(d => d.id === read('current')) ?? null;
export const open = id => { write('current', id, versions.makeRoom); };
export const source = id => read(textKey(id)) ?? '';
export const rename = (id, name) => change(id, { name });

/** The draft's present text. What it had before may become a version; `isDue` keeps it in any case. */
export function save({ id, name }, text, isDue = false) {
    const all = list(), old = all.find(d => d.id === id), before = source(id);
    if (old && before === text) return;
    if (old) versions.keep(id, before, old.changed, isDue);
    // Another tab may have deleted it.
    if (!old) keepList([{ id, name, changed: Date.now() }, ...all]);
    else change(id, { changed: Date.now() });
    // The text is last: whether it is kept is what the page says.
    write(textKey(id), text, versions.makeRoom);
}

export function create(name, text, isLinked = false) {
    const all = list();
    let free = name;
    for (let n = 2; all.some(d => d.name === free); n++) free = `${name} ${n}`;
    const draft = { id: crypto.getRandomValues(new Uint32Array(2)).join('-'), name: free, changed: Date.now(), linked: isLinked || undefined };
    keepList([draft, ...isLinked ? withoutOldLinks(all, text.length) : all]);
    open(draft.id);
    // The reader's versions do not make room for what somebody else sent.
    write(textKey(draft.id), text, isLinked ? undefined : versions.makeRoom);
    return draft;
}

// The oldest go first. What the link had is still in the link.
function withoutOldLinks(all, size) {
    let count = 1;
    return all.filter(d => {
        if (!d.linked) return true;
        size += source(d.id).length;
        if (++count <= mostLinked.count && size <= mostLinked.size) return true;
        forget(d.id);
        return false;
    });
}

function forget(id) {
    erase(textKey(id));
    versions.removeAll(id);
}

export function remove(id) {
    forget(id);
    keepList(list().filter(d => d.id !== id));
}
