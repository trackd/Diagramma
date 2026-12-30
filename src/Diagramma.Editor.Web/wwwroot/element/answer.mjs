// JSON and SVG leave the WebAssembly module as UTF-8, which TextDecoder reads far faster than a .NET string is copied letter by letter.
const utf8 = new TextDecoder();

/**
 * Calls the WebAssembly module: a string, or bytes for `png`. Those are a copy: they may be a view of the module's own memory.
 * What a page does not need for its first drawing is in files of their own, which the first call that needs one loads (Program.cs has the list).
 */
export async function ask(editor, name, args) {
    let value = editor[name](...args);
    if (value instanceof Promise) {
        try {
            value = await value;
        } catch (error) {
            // C# answers its own mistakes. The next call tries to load the file again.
            if (error?.name === 'NetWasmManagedError') throw error;
            throw new Error(`a part of the editor could not be loaded. Try again, or reload the page (${error?.message ?? error})`);
        }
    }
    return value instanceof Uint8Array ? name === 'png' ? value.slice() : utf8.decode(value) : value;
}
