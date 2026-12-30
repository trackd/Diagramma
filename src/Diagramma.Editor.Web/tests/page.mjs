// Starts the development server (or uses EDITOR_URL) and one Chromium for a test file. With EDITOR_WASM=1 the address in EDITOR_URL serves
// the published page, and the tests run on its WebAssembly.
import { spawn } from 'node:child_process';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

export const root = fileURLToPath(new URL('../', import.meta.url));

function playwright() {
    for (const place of [import.meta.url, '/opt/', '/opt/node22/lib/node_modules/']) {
        try { return createRequire(place)('playwright'); } catch { /* The next place. */ }
    }
    throw new Error('Playwright is not installed: npm install -g playwright');
}

/** A server that runs already, or a new one: its first start builds the library, which takes minutes. */
async function serve() {
    if (process.env.EDITOR_URL) return { url: process.env.EDITOR_URL, stop() { } };
    const port = 20000 + process.pid % 20000;
    const child = spawn('dotnet', ['run', '--project', 'DevServer', '--', String(port)], { cwd: root, stdio: ['ignore', 'pipe', 'inherit'], detached: true });
    const url = await new Promise((resolve, reject) => {
        const timer = setTimeout(() => reject(new Error('The server did not start.')), 600_000);
        child.stdout.on('data', data => { const found = /http:\/\/[\d.:]+\//.exec(String(data)); if (found) { clearTimeout(timer); resolve(found[0]); } });
        child.once('exit', code => reject(new Error(`The server ended: ${code}`)));
    });
    // The group: `dotnet run` has the server as its child.
    return { url, stop() { try { process.kill(-child.pid); } catch { /* It has ended. */ } } };
}

/** What docs/guide/editor.md asks of a page, and nothing more. */
export const strictPolicy = "default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; worker-src 'self'; style-src 'self'; connect-src 'self'; img-src blob:; base-uri 'none'; form-action 'none'";

export async function start() {
    const server = await serve(), browser = await playwright().chromium.launch();
    return {
        url: server.url,
        /** A fresh reader with an open page; `check()` fails on an error in the console or a request to elsewhere. */
        async open({ source = null, hash = '', ...options } = {}) {
            const context = await browser.newContext({ viewport: { width: 1360, height: 820 }, acceptDownloads: true, ...options });
            const page = await context.newPage(), wrong = [];
            page.setDefaultTimeout(6000);
            page.on('console', message => { if (['error', 'warning'].includes(message.type())) wrong.push(message.text()); });
            page.on('pageerror', error => wrong.push(error.message));
            page.on('request', request => { if (!/^(?:blob|data):/.test(request.url()) && new URL(request.url()).origin !== new URL(server.url).origin) wrong.push(`Request to ${request.url()}`); });
            // What the tests look up in the page is in the editor's shadow root.
            await page.addInitScript(() => Object.defineProperty(window, 'inside', { get: () => document.querySelector('diagramma-editor').shadowRoot }));
            // Most tests write in the code, which a new reader's page keeps put away.
            if (!options.asNew) await page.addInitScript(() => { try { localStorage.setItem('diagramma.arrangement', localStorage.getItem('diagramma.arrangement') ?? ''); } catch { /* A test of a browser without storage. */ } });
            if (options.before) await page.addInitScript(options.before);
            await page.goto(`${server.url}${process.env.EDITOR_WASM ? '' : '?dev'}${hash}`);
            await page.waitForSelector('html[data-ready]');
            const it = {
                page, context, wrong,
                source: () => page.inputValue('#source'),
                async write(text) { await page.fill('#source', text); await it.drawn(); },
                /** Until the drawing is of the text as it is now. */
                async drawn() { await page.evaluate(() => document.querySelector('diagramma-editor').settled()); },
                /** The middle of a drawn text, in the page's pixels. */
                at: text => page.evaluate(wanted => {
                    const node = [...inside.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(t => t.textContent.trim() === wanted);
                    if (!node) throw new Error(`Nothing drawn says ${wanted}`);
                    const box = node.getBoundingClientRect();
                    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
                }, text),
                async click(text, options) { const { x, y } = await it.at(text); await page.mouse.click(x, y, options); },
                async doubleClick(text) { const { x, y } = await it.at(text); await page.mouse.dblclick(x, y); },
                async drag(from, to) { await page.mouse.move(from.x, from.y); await page.mouse.down(); await page.mouse.move((from.x + to.x) / 2, (from.y + to.y) / 2, { steps: 4 }); await page.mouse.move(to.x, to.y, { steps: 4 }); await page.mouse.up(); },
                check() { if (wrong.length) throw new Error(wrong.join('\n')); },
                async close() { await context.close(); it.check(); },
            };
            if (source !== null) await it.write(source);
            return it;
        },
        /** Another page that holds the element: `body` is its HTML; `policy` what it allows. `window.ready` is there when the element is. */
        async embed(body, { policy = strictPolicy, css = '', also = null, before = null } = {}) {
            const context = await browser.newContext({ viewport: { width: 1360, height: 820 } });
            const page = await context.newPage(), wrong = [];
            page.setDefaultTimeout(process.env.EDITOR_WASM ? 20_000 : 6000);
            page.on('console', message => { if (['error', 'warning'].includes(message.type())) wrong.push(message.text()); });
            page.on('pageerror', error => wrong.push(error.message));
            await page.route('**/host.html', route => route.fulfill({
                contentType: 'text/html; charset=utf-8', headers: { 'Content-Security-Policy': policy },
                body: `<!DOCTYPE html><html lang="en"><head><title>Host</title><link rel="stylesheet" href="host.css"><script type="module" src="host.mjs"></script></head><body>${body}</body></html>`,
            }));
            await page.route('**/host.css', route => route.fulfill({ contentType: 'text/css', body: css }));
            await page.route('**/host.mjs', route => route.fulfill({
                contentType: 'text/javascript', body: `import { Engine } from './element/diagramma-editor.mjs';
const call = ${process.env.EDITOR_WASM ? 'null' : "async (name, args) => { const answer = await fetch(`./engine/${name}`, { method: 'POST', body: JSON.stringify(args.map(arg => arg instanceof Uint8Array ? [...arg] : arg)) }); return name === 'png' ? new Uint8Array(await answer.arrayBuffer()) : answer.text(); }"};
window.prepare = editor => { if (call) editor.engine = new Engine({ call }); return editor; };
window.events = [];
for (const editor of document.querySelectorAll('diagramma-editor')) {
    prepare(editor);
    for (const name of ['change', 'diagnostics', 'elementselect', 'codewidth']) editor.addEventListener(name, event => events.push({ name, id: editor.id, detail: event.detail }));
}
await Promise.all([...document.querySelectorAll('diagramma-editor')].map(editor => editor.settled()));
window.ready = true;`,
            }));
            if (also) await context.route(also[0], async route => route.fulfill({ response: await route.fetch({ url: also[1](route.request().url()) }) }));
            if (before) await page.addInitScript(before);
            await page.goto(`${server.url}host.html`);
            await page.waitForFunction(() => window.ready);
            return { page, wrong, async close() { await context.close(); if (wrong.length) throw new Error(wrong.join('\n')); } };
        },
        async stop() { await browser.close(); server.stop(); },
    };
}
