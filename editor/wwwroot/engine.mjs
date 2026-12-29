// The calls to C#. Without `?dev` they run the WebAssembly module in a worker, so that typing never waits for a drawing;
// with it they go to the development server. docs/internal/live-editor.md has the contract.

const dev = new URLSearchParams(location.search).has('dev');

// One call at a time, the most urgent first. A newer call with the same key takes the place of the one that still waits.
export const Urgent = 0, Normal = 1, Idle = 2;
const waiting = [];
let running = false;
let run = null;

export class StaleError extends Error {
    constructor() { super('A newer call took its place.'); }
}

function call(name, args, { urgency = Normal, key = null } = {}) {
    return new Promise((resolve, reject) => {
        if (key !== null) {
            const old = waiting.findIndex(item => item.key === key);
            if (old >= 0) waiting.splice(old, 1)[0].reject(new StaleError());
        }
        waiting.push({ name, args, urgency, key, resolve, reject });
        next();
    });
}

async function next() {
    if (running || waiting.length === 0) return;
    running = true;
    let best = 0;
    for (let i = 1; i < waiting.length; i++) if (waiting[i].urgency < waiting[best].urgency) best = i;
    const item = waiting.splice(best, 1)[0];
    try {
        run ??= await open();
        item.resolve(await run(item.name, item.args));
    } catch (error) {
        item.reject(error);
    } finally {
        running = false;
        next();
    }
}

async function open() {
    if (dev) return askServer;
    try {
        return await openWorker();
    } catch {
        // A browser without module workers: the same module on this thread.
        const editor = await (await import('./browser/Editor.mjs')).open();
        return async (name, args) => editor[name](...args);
    }
}

async function askServer(name, args) {
    const answer = await fetch(`./engine/${name}`, { method: 'POST', body: JSON.stringify(args) });
    if (!answer.ok) throw new Error(`${name}: ${answer.status} ${await answer.text()}`);
    return name === 'png' ? new Uint8Array(await answer.arrayBuffer()) : answer.text();
}

function openWorker() {
    return new Promise((resolve, reject) => {
        const worker = new Worker(new URL('./worker.mjs', import.meta.url), { type: 'module' });
        const open = new Map();
        let id = 0;
        worker.onerror = event => {
            event.preventDefault();
            const error = new Error(event.message || 'The engine did not start.');
            for (const item of open.values()) item.reject(error);
            open.clear();
            reject(error);
        };
        worker.onmessage = ({ data }) => {
            if (data.ready) {
                resolve((name, args) => new Promise((done, failed) => {
                    open.set(++id, { resolve: done, reject: failed });
                    worker.postMessage({ id, name, args });
                }));
            } else if (data.failed) {
                worker.terminate();
                reject(new Error(data.failed));
            } else {
                const item = open.get(data.id);
                open.delete(data.id);
                if (!item) return;
                if (data.error !== undefined) item.reject(new Error(data.error));
                else item.resolve(data.value);
            }
        };
    });
}

const json = async (name, args, options) => JSON.parse(await call(name, args, options));

export const render = (source, settings = {}, options) => json('render', [source, JSON.stringify(settings)], options);
export const model = (source, options) => json('model', [source], options);
export const edit = (source, change) => json('edit', [source, JSON.stringify(change)], { urgency: Urgent });
export const text = (source, width, ascii) => call('text', [source, width, ascii], { key: 'text' });
export const terminal = (source, protocol) => call('terminal', [source, protocol]);
export const png = (source, scale, background) => call('png', [source, scale, background]);
export const csharp = source => json('csharp', [source]);
