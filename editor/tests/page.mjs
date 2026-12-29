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
            if (options.before) await page.addInitScript(options.before);
            await page.goto(`${server.url}${process.env.EDITOR_WASM ? '' : '?dev'}${hash}`);
            await page.waitForSelector('html[data-ready]');
            const it = {
                page, context, wrong,
                source: () => page.inputValue('#source'),
                async write(text) { await page.fill('#source', text); await it.drawn(); },
                /** Until the drawing is of the text as it is now. */
                async drawn() { await page.waitForFunction(() => document.documentElement.dataset.drawn === String(document.getElementById('source').value.length) && !document.documentElement.dataset.busy); },
                /** The middle of a drawn text, in the page's pixels. */
                at: text => page.evaluate(wanted => {
                    const node = [...document.querySelector('.drawing-holder').shadowRoot.querySelectorAll('text')].find(t => t.textContent.trim() === wanted);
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
        async stop() { await browser.close(); server.stop(); },
    };
}
