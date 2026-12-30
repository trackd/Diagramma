// Earlier versions of a draft: the text before a change, at most one a minute, and those that the reader named. All of them together have a bounded
// place, and give it up when the present text of a draft needs it.
import { erase, keys, readList, tryWrite } from './storage.mjs';

const start = 'versions.', minute = 60_000;
/** For each draft; and in characters, for each draft and for all of them. */
export const most = { automatic: 20, named: 20, ofOne: 500_000, ofAll: 1_500_000 };

const isVersion = v => typeof v.id === 'string' && typeof v.text === 'string' && Number.isFinite(v.time) && (v.name === undefined || typeof v.name === 'string');
const sizeOf = all => all.reduce((sum, version) => sum + version.text.length, 0);

/** [{id, time, text, name?}], the newest first; one without a name was kept by itself. */
export const list = draft => readList(start + draft, isVersion).sort((a, b) => b.time - a.time);

function store(draft, all) {
    if (!all.length) { erase(start + draft); return true; }
    while (!tryWrite(start + draft, JSON.stringify(all))) if (!dropOldest(all, draft)) return false;
    return true;
}

/** Takes the oldest version without a name away, of any draft. `all` are those of `draft` that are not written yet. False when there is none. */
function dropOldest(all = null, draft = null) {
    let oldest = null;
    for (const key of keys(start)) {
        const id = key.slice(start.length), versions = id === draft ? all : list(id);
        // The newest one of what is being written is why there is no room.
        const last = versions.findLastIndex((version, i) => version.name === undefined && (id !== draft || i > 0));
        if (last >= 0 && (!oldest || versions[last].time < oldest.time)) oldest = { id, versions, at: last, time: versions[last].time };
    }
    if (!oldest) return false;
    oldest.versions.splice(oldest.at, 1);
    if (oldest.id === draft) return true;
    if (oldest.versions.length) return tryWrite(start + oldest.id, JSON.stringify(oldest.versions));
    erase(start + oldest.id);
    return true;
}
export const makeRoom = () => dropOldest();

function add(draft, version) {
    const all = [version, ...list(draft)];
    const dropLast = () => {
        const last = all.findLastIndex((other, i) => i > 0 && other.name === undefined);
        if (last < 0) return false;
        all.splice(last, 1);
        return true;
    };
    while (all.filter(other => other.name === undefined).length > most.automatic && dropLast());
    while (sizeOf(all) > most.ofOne) if (!dropLast()) return false;
    let others = 0;
    for (const key of keys(start)) if (key !== start + draft) others += sizeOf(list(key.slice(start.length)));
    while (others + sizeOf(all) > most.ofAll) {
        const before = sizeOf(all);
        if (!dropOldest(all, draft)) return false;
        others = sizeOf(all) < before ? others : keys(start).reduce((sum, key) => key === start + draft ? sum : sum + sizeOf(list(key.slice(start.length))), 0);
    }
    return store(draft, all);
}

const newVersion = (text, time, name) => ({ id: crypto.getRandomValues(new Uint32Array(2)).join('-'), time, text, ...name && { name } });

/** Keeps `text`, which a change is about to replace, unless one was kept within the last minute; `isDue` keeps it anyway. */
export function keep(draft, text, time, isDue = false) {
    const all = list(draft);
    if (!text.trim() || all.some(version => version.text === text)) return;
    const last = all.find(version => version.name === undefined);
    if (isDue || !last || !(Math.abs(Date.now() - (last.kept ?? last.time)) < minute)) add(draft, { ...newVersion(text, time), kept: Date.now() });
}

/** Keeps `text` under a name; says what was wrong, or nothing. */
export function keepNamed(draft, text, name) {
    if (list(draft).filter(version => version.name !== undefined).length >= most.named) return `There is room for ${most.named} named versions. Delete one first.`;
    return add(draft, newVersion(text, Date.now(), name)) ? '' : 'There is no room for this version. Delete another version or diagram first.';
}

export const remove = (draft, id) => { store(draft, list(draft).filter(version => version.id !== id)); };
export const removeAll = draft => erase(start + draft);
export const restoreAll = (draft, all) => { store(draft, all); };
