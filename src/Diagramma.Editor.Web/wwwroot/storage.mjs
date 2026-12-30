// The browser's storage for this page. It may be refused or full: then what was to be written lasts as long as the page.
const memory = new Map();
const own = 'diagramma.';

let why = '';

/** Why something is only in the page: `full`, `refused`, or empty when the browser has everything. */
export const trouble = () => memory.size ? why : '';

export function read(key) {
    if (memory.has(key)) return memory.get(key);
    try {
        return localStorage.getItem(own + key);
    } catch {
        return null;
    }
}

const isFull = error => error instanceof DOMException && (error.name === 'QuotaExceededError' || error.name === 'NS_ERROR_DOM_QUOTA_REACHED');

/** Writes only if the browser takes it: for what the page can do without. */
export function tryWrite(key, value) {
    try {
        localStorage.setItem(own + key, value);
        return true;
    } catch {
        return false;
    }
}

/** Writes what must not be lost: `makeRoom` drops something of less worth, and is false when there is nothing left to drop. */
export function write(key, value, makeRoom = () => false) {
    for (;;) {
        try {
            localStorage.setItem(own + key, value);
            memory.delete(key);
            return true;
        } catch (error) {
            if (isFull(error) && makeRoom()) continue;
            memory.set(key, value);
            why = isFull(error) ? 'full' : 'refused';
            return false;
        }
    }
}

export function erase(key) {
    memory.delete(key);
    try {
        localStorage.removeItem(own + key);
    } catch { /* Then it was never there. */ }
}

/** The keys that begin so, without what the site has of its own. */
export function keys(start) {
    const found = [];
    try {
        for (let i = 0; i < localStorage.length; i++) {
            const key = localStorage.key(i);
            if (key.startsWith(own + start)) found.push(key.slice(own.length));
        }
    } catch { /* None, then. */ }
    return found;
}

/** A list that this page wrote, or that somebody else did: only entries that `isRight`. */
export function readList(key, isRight) {
    try {
        const all = JSON.parse(read(key) ?? '[]');
        return Array.isArray(all) ? all.filter(entry => entry !== null && typeof entry === 'object' && isRight(entry)) : [];
    } catch {
        return [];
    }
}
