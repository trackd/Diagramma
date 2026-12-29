// The thread that runs the WebAssembly module; engine.cjs talks to it.
import { parentPort } from 'node:worker_threads';
import { open } from './engine/Editor.node.mjs';

// What is asked before the module is there waits in the port.
const editor = await open();
parentPort.on('message', ({ id, name, args, port, signal }) => {
    // A caller that holds its own thread has a port of its own, and a number that wakes it.
    const answer = message => {
        if (!port) return parentPort.postMessage({ id, ...message });
        port.postMessage(message);
        Atomics.store(signal, 0, 1);
        Atomics.notify(signal, 0);
    };
    try {
        const value = editor[name](...args);
        // A copy of a picture: its bytes may be a view of the module's own memory.
        answer({ value: value instanceof Uint8Array ? value.slice() : value });
    } catch (error) {
        answer({ error: String(error?.message ?? error) });
    }
});
