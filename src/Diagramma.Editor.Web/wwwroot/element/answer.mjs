// JSON and SVG leave the WebAssembly module as UTF-8, which TextDecoder reads far faster than a .NET string is copied letter by letter.
const utf8 = new TextDecoder();

/** What a call gives: a string, or bytes for `png`. A copy: the bytes may be a view of the module's own memory. */
export const answerOf = (name, value) => value instanceof Uint8Array ? name === 'png' ? value.slice() : utf8.decode(value) : value;
