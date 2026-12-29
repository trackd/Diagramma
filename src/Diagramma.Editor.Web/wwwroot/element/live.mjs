// Links that hold a diagram: base64url, mostly deflated. Those of the Mermaid Live editor are read here and never visited. Whoever made a link is a stranger.

/** More than this is no diagram: a small link can unpack to very much. */
export const maxUnpacked = 2_000_000;

/** Sends bytes through a (de)compression stream; throws when more than `limit` come out. */
export async function pass(bytes, stream, limit = Infinity) {
    const reader = new Blob([bytes]).stream().pipeThrough(stream).getReader();
    const parts = [];
    let length = 0;
    for (;;) {
        const { done, value } = await reader.read();
        if (done) break;
        length += value.length;
        if (length > limit) {
            await reader.cancel();
            throw new Error('The diagram in the link is too large.');
        }
        parts.push(value);
    }
    return new Uint8Array(await new Blob(parts).arrayBuffer());
}

/** The bytes of a base64 or base64url text. */
export const bytesOf = code => Uint8Array.from(atob(code.replaceAll('-', '+').replaceAll('_', '/')), c => c.charCodeAt(0));

// The whole text is the link: an address (mermaid.live/edit#pako:…, mermaid.ink/img/pako:…), or only its end.
const link = /^(?:https?:\/\/[^\s#?]{1,200}(?:\?[^\s#]{0,200})?)?[#/]?(pako|base64):([\w+/=-]+)(?:[?&#]\S{0,200})?$/;
const maxLink = Math.ceil(maxUnpacked / 3) * 4;

export const isLiveLink = text => text.length <= maxLink + 500 && link.test(text.trim());

const own = (state, name) => state !== null && typeof state === 'object' && Object.hasOwn(state, name) ? state[name] : undefined;

/** What a Mermaid Live link holds: `{code, settings}`, the settings as JSON. Throws when it is damaged or too large. */
export async function readLiveLink(text) {
    try {
        const [, kind, code] = link.exec(text.trim());
        let bytes = bytesOf(code);
        if (kind === 'pako') bytes = await pass(bytes, new DecompressionStream('deflate'), maxUnpacked);
        else if (bytes.length > maxUnpacked) throw new Error('The diagram in the link is too large.');
        const state = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(bytes)), source = own(state, 'code'), settings = own(state, 'mermaid');
        if (typeof source !== 'string') throw new TypeError('No code.');
        // Older links have the settings as an object, newer ones as the text of the settings pane.
        return { code: source, settings: typeof settings === 'string' ? settings : JSON.stringify(settings ?? {}), handDrawn: own(state, 'rough') === true };
    } catch (error) {
        throw new Error('This Mermaid Live link is damaged, so its diagram can’t be read.', { cause: error });
    }
}
