// The calls to C#: Diagramma as WebAssembly, once for the whole extension, on a thread of its own so that no diagram holds VS Code up.
// docs/internal/live-editor.md has the calls.
const { Worker } = require('node:worker_threads');

const calls = new Set(['render', 'model', 'edit', 'text', 'terminal', 'png', 'csharp']);

class Engine {
    #file; #worker = null; #open = new Map(); #last = 0;

    /** `file` is the path of engine-worker.mjs. */
    constructor(file) { this.#file = file; }

    /** The call's string, or bytes for `png`. The first call starts the module. */
    call(name, args) {
        if (!calls.has(name) || !Array.isArray(args)) return Promise.reject(new TypeError(`There is no call '${name}'.`));
        return new Promise((resolve, reject) => {
            const id = ++this.#last;
            this.#open.set(id, { resolve, reject });
            (this.#worker ??= this.#start()).postMessage({ id, name, args });
        });
    }

    async render(source, settings = {}) { return JSON.parse(await this.call('render', [source, JSON.stringify(settings)])); }

    dispose() { this.#end(this.#worker, new Error('The engine has stopped.')); }

    #start() {
        const worker = new Worker(this.#file);
        worker.on('message', ({ id, value, error }) => {
            const waiting = this.#open.get(id);
            this.#open.delete(id);
            if (error === undefined) waiting?.resolve(value); else waiting?.reject(new Error(error));
        });
        // A thread that broke is gone: the next call starts a new one.
        worker.on('error', error => this.#end(worker, error));
        worker.on('exit', () => this.#end(worker, new Error('The engine ended.')));
        return worker;
    }

    #end(worker, error) {
        if (!worker || worker !== this.#worker) return;
        this.#worker = null;
        void worker.terminate();
        const waiting = [...this.#open.values()];
        this.#open.clear();
        for (const { reject } of waiting) reject(error);
    }
}

module.exports = { Engine };
