// Runs the WebAssembly module off the page's thread; engine.mjs talks to it.
try {
    const editor = await (await import('./browser/Editor.mjs')).open();
    self.onmessage = ({ data: { id, name, args } }) => {
        try {
            const value = editor[name](...args);
            if (value instanceof Uint8Array) {
                // A copy: the bytes may be a view of the module's own memory.
                const bytes = value.slice();
                self.postMessage({ id, value: bytes }, [bytes.buffer]);
            } else {
                self.postMessage({ id, value });
            }
        } catch (error) {
            self.postMessage({ id, error: String(error?.message ?? error) });
        }
    };
    self.postMessage({ ready: true });
} catch (error) {
    self.postMessage({ failed: String(error?.message ?? error) });
}
