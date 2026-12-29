// JavaScript-side engines. Each engine: {name, version, where, setup(), render(source) -> svg string, close()}.
//   mermaid13-node    mermaid 13.0.0 in Node (the DOM-free @mermaid-js/core pipeline behind mermaid's default export)
//   mermaid13-chrome  mermaid 13.0.0's browser bundle (mermaid.min.js) in a headless Chrome page
//   mermaid-cli       @mermaid-js/mermaid-cli 12.2.0's renderMermaid() in headless Chrome; it pins mermaid ^12.2.0
//                     (12.4.1 installed), so it renders Mermaid 12, not 13
//   pele, beautiful-mermaid   optional JS renderers in Node
//   merman-wasi       merman's wasm32-wasip1 reactor (ABI 1) under node:wasi, one instance reused
import {readFile, readdir} from 'node:fs/promises';
import {createRequire} from 'node:module';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {WASI} from 'node:wasi';
import {openBrowser} from '../../mermaid-comparison/browser.mjs';
import {cache, versions} from '../versions.mjs';

const here = import.meta.dirname;
const require = createRequire(path.join(here, 'package.json'));
export {cache};
const version = name => JSON.parse(require('fs').readFileSync(path.join(here, 'node_modules', name, 'package.json'), 'utf8')).version;

export async function findChrome(kind = 'chrome-headless-shell') {
  // BENCH_CHROME names a browser to use instead (Linux, or a machine without the Puppeteer download);
  // BENCH_CHROME_ARGS adds launch arguments, space-separated (--no-sandbox for root in a container).
  if (process.env.BENCH_CHROME) return process.env.BENCH_CHROME;
  const root = path.join(cache, 'puppeteer', kind);
  for (const dir of await readdir(root)) {
    const exe = path.join(root, dir, kind === 'chrome' ? 'chrome-win64/chrome.exe' : 'chrome-headless-shell-win64/chrome-headless-shell.exe');
    try { await readFile(exe, {flag: 'r'}).then(() => {}); return exe; } catch { /* next */ }
  }
  throw new Error('no ' + kind + ' under ' + root + '; run npm install in tools/benchmarks/js');
}

let browser;
export async function getBrowser() {
  if (!browser) {
    browser = await openBrowser({launcher: (await import('puppeteer')).default, executablePath: await findChrome(), args: ['--enable-precise-memory-info', '--js-flags=--expose-gc', ...(process.env.BENCH_CHROME_ARGS?.split(' ').filter(Boolean) ?? [])]});
  }
  return browser;
}
export async function closeBrowser() { if (browser) await browser.close(); browser = undefined; }

export const engines = {
  'mermaid13-node': () => {
    let mermaid, n = 0;
    return {
      name: 'mermaid13-node', version: version('mermaid'), where: 'Node ' + process.version,
      async setup() {
        mermaid = (await import(pathToFileURL(require.resolve('mermaid')))).default;
        mermaid.initialize({startOnLoad: false, securityLevel: 'strict'});
      },
      async render(source) { return (await mermaid.render('d' + (n++), source, {availableWidth: 800})).svg; },
      async close() {},
    };
  },
  'mermaid13-chrome': () => {
    let page;
    return {
      name: 'mermaid13-chrome', version: version('mermaid'), where: 'headless Chrome',
      async setup() {
        page = await (await getBrowser()).newPage();
        await page.setContent('<!doctype html><html><body></body></html>');
        await page.addScriptTag({path: path.join(path.dirname(require.resolve('mermaid/package.json')), 'dist/mermaid.min.js')});
        await page.evaluate(() => {
          mermaid.initialize({startOnLoad: false, securityLevel: 'strict'});
          let n = 0;
          window.__render = async source => {
            const div = document.createElement('div');
            div.style.width = '800px';
            document.body.append(div);
            try { return (await mermaid.render('d' + (n++), source, div)).svg; } finally { div.remove(); }
          };
        });
      },
      async render(source) { return page.evaluate(s => window.__render(s), source); },
      page: () => page,
      async close() { await page?.close(); },
    };
  },
  'mermaid-cli': () => {
    let renderMermaid, b;
    return {
      name: 'mermaid-cli', version: version('@mermaid-js/mermaid-cli') + ' (mermaid ' + JSON.parse(require('fs').readFileSync(path.join(here, 'node_modules/@mermaid-js/mermaid-cli/node_modules/mermaid/package.json'), 'utf8')).version + ')', where: 'headless Chrome via Puppeteer',
      async setup() { ({renderMermaid} = await import(pathToFileURL(path.join(here, 'node_modules/@mermaid-js/mermaid-cli/src/index.js')))); b = await getBrowser(); },
      async render(source) {
        const {data} = await renderMermaid(b, source, 'svg', {mermaidConfig: {securityLevel: 'strict'}, viewport: {width: 800, height: 600}});
        return new TextDecoder().decode(data);
      },
      async close() {},
    };
  },
  pele: () => {
    let render;
    return {
      name: 'pele', version: version('pele'), where: 'Node ' + process.version,
      async setup() { ({render} = await import(pathToFileURL(require.resolve('pele')))); },
      async render(source) { return render(source).svg; },
      async close() {},
    };
  },
  'beautiful-mermaid': () => {
    let renderMermaidSVG;
    return {
      name: 'beautiful-mermaid', version: version('beautiful-mermaid'), where: 'Node ' + process.version,
      async setup() { ({renderMermaidSVG} = await import(pathToFileURL(path.join(here, 'node_modules/beautiful-mermaid/dist/index.js')))); },
      async render(source) { return renderMermaidSVG(source); },
      async close() {},
    };
  },
  'merman-wasi': () => {
    const client = new MermanWasi();
    return {
      name: 'merman-wasi', version: versions.merman + ' (sdk-wasi-standard)', where: 'Node ' + process.version + ' node:wasi',
      setup: () => client.open(),
      async render(source) { return client.svg(source); },
      async close() { client.close(); },
    };
  },
};

// A Node port of the SDK's python-wasi client (examples/python-wasi/client.py), without the fuel limits.
export class MermanWasi {
  static modulePath = path.join(cache, 'merman-wasi/merman-sdk-wasi-standard-wasm32-wasip1/lib/merman_wasi.wasm');
  async open() {
    const wasi = new WASI({version: 'preview1', args: [], env: {}, returnOnExit: true});
    const module = await WebAssembly.compile(await readFile(MermanWasi.modulePath));
    this.instance = await WebAssembly.instantiate(module, wasi.getImportObject());
    this.x = this.instance.exports;
    wasi.initialize(this.instance);
    if (this.call('abi_version') !== 1) throw new Error('merman-wasi: ABI 1 required');
    const config = Buffer.from(JSON.stringify({version: 1, options: {resources: {profile: 'interactive'}}, fonts: []}));
    this.handle = this.result(this.withInputs([config, Buffer.alloc(0)], ([c]) => this.call('engine_new', c, config.length, 0, 0)))[0];
  }
  call(name, ...args) { const v = this.x['merman_wasi_' + name](...args); return v === undefined ? 0 : v >>> 0; }
  mem() { return new Uint8Array(this.x.memory.buffer); }
  withInputs(buffers, fn) {
    const pointers = buffers.map(b => { if (!b.length) return 0; const p = this.call('alloc', b.length); this.mem().set(b, p); return p; });
    try { return fn(pointers); } finally { for (const p of pointers.reverse()) if (p) this.call('free', p); }
  }
  result(handle) {
    if (!handle) throw new Error('merman-wasi: no owned result');
    try {
      const p = this.call('result_info', handle);
      const f = new Uint32Array(this.x.memory.buffer.slice(p, p + 40));
      const read = i => Buffer.from(this.mem().subarray(f[i], f[i] + f[i + 1]));
      const media = read(4).toString('utf8'), data = read(6), raw = read(8);
      const metadata = raw.length ? JSON.parse(raw.toString('utf8')) : null;
      if (f[2] === 1) throw new Error(`${metadata.code_name}: ${metadata.message}`);
      return [f[3], media, data, metadata];
    } finally { this.call('result_free', handle); }
  }
  svg(source) {
    const request = Buffer.from(JSON.stringify({version: 1, operation_id: 'svg'}));
    const src = Buffer.from(source, 'utf8');
    const [, , data] = this.result(this.withInputs([request, src], ([r, s]) => this.call('execute', this.handle, r, request.length, s, src.length)));
    return data.toString('utf8');
  }
  close() { if (this.handle) this.call('engine_close', this.handle); this.handle = 0; }
}
