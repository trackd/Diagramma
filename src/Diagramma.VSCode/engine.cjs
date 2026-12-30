// The calls to C#: Diagramma as WebAssembly, once for the whole extension, on a thread of its own so that no diagram holds VS Code up.
// docs/internal/live-editor.md has the calls.
const { MessageChannel, receiveMessageOnPort, Worker } = require('node:worker_threads');

const calls = new Set(['render', 'model', 'edit', 'text', 'terminal', 'png', 'readSource', 'fixes', 'complete', 'findId', 'settings', 'csharp']);

/** The answer to `render` is the SVG as it is, and the JSON on the last line. */
const drawingOf = answer => {
    const end = answer.lastIndexOf('\n');
    return { ...JSON.parse(answer.slice(end + 1)), svg: answer.slice(0, end) };
};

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

    /**
     * Draws for a caller that cannot wait for a promise, as the Markdown preview's renderer: the thread is held for `wait` ms at most. What render() gives,
     * or null when that was not enough; `late` then gets it, or null, when it is there.
     */
    renderNow(source, settings, wait, late) {
        const { port1, port2 } = new MessageChannel(), signal = new Int32Array(new SharedArrayBuffer(4));
        const read = ({ value, error }) => error === undefined ? drawingOf(value) : null;
        const worker = this.#worker ??= this.#start();
        worker.postMessage({ name: 'render', args: [source, JSON.stringify(settings)], port: port2, signal }, [port2]);
        if (wait > 0) Atomics.wait(signal, 0, 0, wait);
        const answer = receiveMessageOnPort(port1);
        if (answer) {
            port1.close();
            return read(answer.message);
        }
        let isDone = false;
        const done = value => {
            if (isDone) return;
            isDone = true;
            port1.close();
            late(value);
        };
        port1.on('message', message => done(read(message)));
        // The port closes by itself when its thread is gone.
        port1.on('close', () => done(null));
        return null;
    }

    async render(source, settings = {}) { return drawingOf(await this.call('render', [source, JSON.stringify(settings)])); }

    /** The corrections for the mistakes that render() gives, each `{code, start, length, title, changes}`. */
    async fixes(source) { return JSON.parse(await this.call('fixes', [source])).fixes; }
    async complete(source, position) { return JSON.parse(await this.call('complete', [source, position])); }
    async findId(source, position) { return JSON.parse(await this.call('findId', [source, position])); }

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
