// Runs the WebAssembly module off the page's thread; engine.mjs talks to it.
import { answerOf } from './answer.mjs';

try {
    const editor = await (await import('./browser/Editor.mjs')).open();
    self.onmessage = ({ data: { id, name, args } }) => {
        try {
            const value = answerOf(name, editor[name](...args));
            self.postMessage({ id, value }, value instanceof Uint8Array ? [value.buffer] : []);
        } catch (error) {
            self.postMessage({ id, error: String(error?.message ?? error) });
        }
    };
    self.postMessage({ ready: true });
} catch (error) {
    self.postMessage({ failed: String(error?.message ?? error) });
}
