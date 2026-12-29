// The reader's diagrams, kept in this browser only. Storage may be refused or full: then they last as long as the page.
const listKey = 'diagramma.drafts', currentKey = 'diagramma.current', textKey = id => `diagramma.draft.${id}`;
const memory = new Map();
export let kept = true;

function read(key) {
    try {
        return localStorage.getItem(key) ?? memory.get(key) ?? null;
    } catch {
        kept = false;
        return memory.get(key) ?? null;
    }
}

function write(key, value) {
    try {
        localStorage.setItem(key, value);
        memory.delete(key);
        kept = true;
    } catch {
        memory.set(key, value);
        kept = false;
    }
}

function erase(key) {
    memory.delete(key);
    try {
        localStorage.removeItem(key);
    } catch {
        kept = false;
    }
}

/** [{id, name, changed}], the last changed first. */
export function list() {
    try {
        const all = JSON.parse(read(listKey) ?? '[]');
        return Array.isArray(all) ? all.filter(d => typeof d?.id === 'string' && typeof d.name === 'string').sort((a, b) => b.changed - a.changed) : [];
    } catch {
        return [];
    }
}

const change = (id, values) => write(listKey, JSON.stringify(list().map(d => d.id === id ? { ...d, ...values } : d)));

export const current = () => list().find(d => d.id === read(currentKey)) ?? null;
export const open = id => write(currentKey, id);
export const source = id => read(textKey(id)) ?? '';
export const rename = (id, name) => change(id, { name });

export function save(id, text) {
    write(textKey(id), text);
    change(id, { changed: Date.now() });
}

export function create(name, text) {
    const all = list();
    let free = name;
    for (let n = 2; all.some(d => d.name === free); n++) free = `${name} ${n}`;
    const draft = { id: crypto.getRandomValues(new Uint32Array(2)).join('-'), name: free, changed: Date.now() };
    write(textKey(draft.id), text);
    write(listKey, JSON.stringify([draft, ...all]));
    open(draft.id);
    return draft;
}

export function remove(id) {
    erase(textKey(id));
    write(listKey, JSON.stringify(list().filter(d => d.id !== id)));
}
