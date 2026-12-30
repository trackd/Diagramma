// The calls to C#: the WebAssembly module in a worker, so that typing never waits for a drawing, or on the page's own thread where a worker
// can't start. docs/internal/live-editor.md has the contract.

import { ask } from './answer.mjs';

// One call at a time, the most urgent first. A newer call with the same key takes the place of the one that still waits.
export const Urgent = 0, Normal = 1, Idle = 2;

export class StaleError extends Error {
    constructor() { super('A newer call took its place.'); }
}

/** The answer of `render`: the SVG as it is, and the JSON on the last line. */
function readDrawing(answer) {
    const end = answer.lastIndexOf('\n');
    return { ...JSON.parse(answer.slice(end + 1)), svg: answer.slice(0, end) };
}

export class Engine {
    #base; #call; #waiting = []; #running = false; #run = null; #end = null; #turn = 0;
    // The first call of a name may have to load a part of the module: the other calls go on meanwhile.
    #known = new Set(); #loading = new Set();

    /**
     * `base` is the address of the folder with `worker.mjs` and `browser/`; this module's own when it is left out.
     * `call(name, args)` takes the place of the WebAssembly module: it gives the call's string, or bytes for `png`.
     */
    constructor({ base = import.meta.url, call = null } = {}) {
        this.#base = base;
        this.#call = call;
    }

    async render(source, settings = {}, options) { return readDrawing(await this.#ask('render', [source, JSON.stringify(settings)], options)); }
    model(source, options) { return this.#json('model', [source], options); }
    edit(source, change) { return this.#json('edit', [source, JSON.stringify(change)], { urgency: Urgent }); }
    text(source, width, ascii, options) { return this.#ask('text', [source, width, ascii], options); }
    terminal(source, protocol) { return this.#ask('terminal', [source, protocol]); }
    png(source, scale, background, includeSource = false) { return this.#ask('png', [source, scale, background, includeSource]); }
    /** The Mermaid text inside the bytes of an SVG or PNG file, or null when it holds none. */
    async readSource(picture) { return (await this.#json('readSource', [picture])).source ?? null; }
    /** The corrections for the mistakes that `render` gives, each `{code, start, length, title, changes}`. */
    complete(source, position, options) { return this.#json('complete', [source, position], options); }
    findId(source, position, options) { return this.#json('findId', [source, position], options); }
    /** The settings of the diagram's type, each `{key, type, values, minimum, maximum, usual, value}`. */
    async settings(source, options) { return (await this.#json('settings', [source], options)).settings; }
    async fixes(source, options) { return (await this.#json('fixes', [source], options)).fixes; }
    csharp(source, options) { return this.#json('csharp', [source], options); }

    /** Stops the module and gives its memory back; what waits fails with a StaleError. The next call starts it again. */
    close() {
        this.#turn++;
        this.#run = null;
        this.#known.clear();
        this.#loading.clear();
        this.#end?.();
        this.#end = null;
        for (const item of this.#waiting.splice(0)) item.reject(new StaleError());
    }

    async #json(name, args, options) { return JSON.parse(await this.#ask(name, args, options)); }

    #ask(name, args, { urgency = Normal, key = null } = {}) {
        return new Promise((resolve, reject) => {
            if (key !== null) {
                const old = this.#waiting.findIndex(item => item.key === key);
                if (old >= 0) this.#waiting.splice(old, 1)[0].reject(new StaleError());
            }
            this.#waiting.push({ name, args, urgency, key, resolve, reject });
            this.#next();
        });
    }

    async #next() {
        const waiting = this.#waiting;
        if (this.#running) return;
        let best = -1;
        for (let i = 0; i < waiting.length; i++) {
            if (!this.#loading.has(waiting[i].name) && (best < 0 || waiting[i].urgency < waiting[best].urgency)) best = i;
        }
        if (best < 0) return;
        this.#running = true;
        const item = waiting.splice(best, 1)[0], turn = this.#turn;
        try {
            const run = this.#run ?? await this.#open(turn);
            if (turn !== this.#turn) throw new StaleError();
            this.#run = run;
            if (this.#known.has(item.name)) item.resolve(await run(item.name, item.args));
            else void this.#first(run, item, turn);
        } catch (error) {
            item.reject(turn === this.#turn ? error : new StaleError());
        } finally {
            this.#running = false;
            this.#next();
        }
    }

    async #first(run, item, turn) {
        const { name } = item;
        this.#loading.add(name);
        try {
            item.resolve(await run(name, item.args));
            if (turn === this.#turn) this.#known.add(name);
        } catch (error) {
            item.reject(turn === this.#turn ? error : new StaleError());
        } finally {
            if (turn === this.#turn) {
                this.#loading.delete(name);
                this.#next();
            }
        }
    }

    async #open(turn) {
        if (this.#call) return this.#call;
        try {
            return await this.#openWorker();
        } catch {
            // No module workers, a policy or an address that allows none: the same module on this thread.
            if (turn !== this.#turn) throw new StaleError();
            const editor = await (await import(new URL('./browser/Editor.mjs', this.#base).href)).open();
            const end = () => { Promise.resolve(editor.close()).catch(() => { }); };
            if (turn === this.#turn) this.#end = end; else end();
            return (name, args) => ask(editor, name, args);
        }
    }

    #openWorker() {
        return new Promise((resolve, reject) => {
            const worker = new Worker(new URL('./worker.mjs', this.#base), { type: 'module' });
            const open = new Map();
            let id = 0;
            const fail = error => {
                worker.terminate();
                for (const item of open.values()) item.reject(error);
                open.clear();
                reject(error);
            };
            this.#end = () => fail(new StaleError());
            worker.onerror = event => {
                event.preventDefault();
                // A worker that broke is gone: the next call starts a new one.
                this.#run = null;
                this.#known.clear();
                fail(new Error(event.message || 'The engine did not start.'));
            };
            worker.onmessage = ({ data }) => {
                if (data.ready) {
                    resolve((name, args) => new Promise((done, failed) => {
                        open.set(++id, { resolve: done, reject: failed });
                        worker.postMessage({ id, name, args });
                    }));
                } else if (data.failed) {
                    fail(new Error(data.failed));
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
}
