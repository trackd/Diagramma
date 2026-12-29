// The diagram in the link's hash, which a browser never sends to a server: `#d=` and the deflated source as base64url.
const prefix = '#d=';
// More than this is no diagram: a small link can unpack to very much.
const maxLength = 2_000_000;

async function pass(bytes, stream, limit = Infinity) {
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

export async function toLink(source) {
    const bytes = await pass(new TextEncoder().encode(source), new CompressionStream('deflate-raw'));
    let binary = '';
    for (let i = 0; i < bytes.length; i += 0x8000) binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
    const code = btoa(binary).replaceAll('+', '-').replaceAll('/', '_').replace(/=+$/, '');
    // Inside the site the address people see is the site's, not the frame's.
    let place = location;
    try {
        if (window.parent !== window && window.parent.location.origin === location.origin) place = window.parent.location;
    } catch {
        // Another origin holds the page: the frame's own address works too.
    }
    return place.origin + place.pathname + (place === location ? location.search : '') + prefix + code;
}

/** The source in a link's hash; null when it has none; throws when it is damaged. */
export async function fromHash(hash) {
    if (!hash.startsWith(prefix)) return null;
    try {
        const binary = atob(hash.slice(prefix.length).replaceAll('-', '+').replaceAll('_', '/'));
        const bytes = await pass(Uint8Array.from(binary, c => c.charCodeAt(0)), new DecompressionStream('deflate-raw'), maxLength);
        return new TextDecoder('utf-8', { fatal: true }).decode(bytes);
    } catch (error) {
        throw new Error('This link is damaged, so its diagram can’t be read.', { cause: error });
    }
}

/** The hash that opened the page: the frame's own, or the one of the site's page around it. */
export function openedHash() {
    if (location.hash.startsWith(prefix)) return location.hash;
    try {
        if (window.parent !== window && window.parent.location.hash.startsWith(prefix)) return window.parent.location.hash;
    } catch {
        // Another origin holds the page.
    }
    return '';
}

/** Takes the diagram out of the address, so that a reload shows the reader's draft and not the link again. */
export function clearHash() {
    for (const place of [window, window.parent]) {
        try {
            if (place.location.hash.startsWith(prefix)) place.history.replaceState(null, '', place.location.pathname + place.location.search);
        } catch {
            // Another origin holds the page.
        }
    }
}
