// The diagram in the link's hash, which a browser never sends to a server: `#d=` and the deflated source as base64url. Links of Mermaid Live
// (`#pako:`, `#base64:`) are the element's to read.
import { bytesOf, isLiveLink, maxUnpacked, pass } from './element/live.mjs';

const prefix = '#d=';
const holds = hash => hash.startsWith(prefix) || isLiveLink(hash);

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
        const bytes = await pass(bytesOf(hash.slice(prefix.length)), new DecompressionStream('deflate-raw'), maxUnpacked);
        return new TextDecoder('utf-8', { fatal: true }).decode(bytes);
    } catch (error) {
        throw new Error('This link is damaged, so its diagram can’t be read.', { cause: error });
    }
}

/** The hash that opened the page: the frame's own, or the one of the site's page around it. */
export function openedHash() {
    if (holds(location.hash)) return location.hash;
    try {
        if (window.parent !== window && holds(window.parent.location.hash)) return window.parent.location.hash;
    } catch {
        // Another origin holds the page.
    }
    return '';
}

/** Takes the diagram out of the address, so that a reload shows the reader's draft and not the link again. */
export function clearHash() {
    for (const place of [window, window.parent]) {
        try {
            if (holds(place.location.hash)) place.history.replaceState(null, '', place.location.pathname + place.location.search);
        } catch {
            // Another origin holds the page.
        }
    }
}
