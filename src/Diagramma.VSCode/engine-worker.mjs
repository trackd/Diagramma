// The thread that runs the WebAssembly module; engine.cjs talks to it.
import { parentPort } from 'node:worker_threads';
import { answerOf } from './element/answer.mjs';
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
        answer({ value: answerOf(name, editor[name](...args)) });
    } catch (error) {
        answer({ error: String(error?.message ?? error) });
    }
});
