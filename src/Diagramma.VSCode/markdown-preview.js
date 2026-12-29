// In VS Code's Markdown preview: the buttons on each drawing, its size, and the large view. markdown.cjs wrote the drawings into the page.
// What this adds to a block stands in a shadow root: VS Code changes the page in place while the text is typed, and does not see it there.
(() => {
    const base = document.currentScript.src, blocks = new WeakMap(), smallest = 0.1, largest = 8, margin = 6;
    let parts = null, large = null;
    const load = () => parts ??= Promise.all(['view', 'dom', 'icons'].map(name => import(new URL(`element/${name}.mjs`, base).href))).then(([{ DrawingView, readSvg }, { button }, { icon }]) => ({ DrawingView, readSvg, button, icon }));

    const sheet = text => { const made = new CSSStyleSheet(); made.replaceSync(text); return made; };
    const buttons = `
        .bar { display: flex; gap: 2px; padding: 3px; border-radius: 6px; background: var(--vscode-editorWidget-background, #fff); border: 1px solid var(--vscode-editorWidget-border, #8886); }
        button { all: unset; box-sizing: border-box; display: grid; place-items: center; width: 26px; height: 26px; border-radius: 4px; color: var(--vscode-icon-foreground, currentColor); cursor: pointer; }
        button:hover { background: var(--vscode-toolbar-hoverBackground, #8883); }
        :focus-visible { outline: 1px solid var(--vscode-focusBorder, #0078d4); outline-offset: -1px; }
        dialog:focus-visible { outline: none; }
        button[disabled] { opacity: .4; cursor: default; }
        svg { width: 16px; height: 16px; }`;
    const blockSheet = sheet(`${buttons}
        :host { display: block; position: relative; margin: 0 0 16px; }
        .stage { overflow: auto; border-radius: 4px; }
        .stage.opens { cursor: zoom-in; }
        /* The page's own rules come before those for what stands in a slot, but for these words. */
        ::slotted(svg) { display: block; margin: 0 auto; height: auto !important; max-width: 100% !important; }
        .natural ::slotted(svg), .sized ::slotted(svg) { max-width: none !important; }
        .sized ::slotted(svg) { width: var(--width) !important; }
        /* Mostly above the drawing: a small one stays in sight. */
        .bar { position: absolute; top: -28px; right: 6px; z-index: 1; opacity: 0; transition: opacity .1s; }
        :host(:hover) .bar, .bar:focus-within, .stage:focus-visible + .bar { opacity: 1; }
        @media (hover: none) { .bar { opacity: 1; } }
        @media print { .bar { display: none; } }`);
    const largeSheet = sheet(`${buttons}
        dialog { all: unset; display: none; position: fixed; inset: 0; background: var(--vscode-editor-background, #fff); color: var(--vscode-editor-foreground, #000); font: 13px var(--vscode-font-family, sans-serif); }
        dialog[open] { display: block; }
        .pane { position: absolute; inset: 0; overflow: hidden; cursor: grab; touch-action: none; }
        .pane.is-panning { cursor: grabbing; }
        /* A shade at each side where the drawing goes on. */
        .pane::after { content: ""; position: absolute; inset: 0; pointer-events: none; --shade: color-mix(in srgb, currentColor 26%, transparent); background:
            linear-gradient(to right, var(--shade), transparent) left / var(--left, 0) 100% no-repeat, linear-gradient(to left, var(--shade), transparent) right / var(--right, 0) 100% no-repeat,
            linear-gradient(to bottom, var(--shade), transparent) top / 100% var(--top, 0) no-repeat, linear-gradient(to top, var(--shade), transparent) bottom / 100% var(--bottom, 0) no-repeat; }
        .bar { position: absolute; top: 6px; right: 6px; align-items: center; }
        .bar span { min-width: 44px; text-align: center; font-variant-numeric: tabular-nums; }`);

    const uriOf = host => host.dataset.uri ?? '';
    // The page may be loaded anew while the preview is open, as for another colour theme.
    const store = { key: host => `diagramma ${uriOf(host)} ${host.id}`, get(host) { try { return Number(sessionStorage.getItem(this.key(host))) || 0; } catch { return 0; } }, set(host, value) { try { if (value) sessionStorage.setItem(this.key(host), value); else sessionStorage.removeItem(this.key(host)); } catch { /* It lasts as long as the page. */ } } };

    /** VS Code opens its own menu at the place, with the commands of package.json for a diagram. */
    const openMenu = (host, from) => {
        const { left, bottom } = from.getBoundingClientRect();
        host.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: left, clientY: bottom }));
    };

    class Block {
        #host; #stage; #bar; #scale; #fits = false;

        constructor(host, { button }) {
            this.#host = host;
            this.#scale = store.get(host);
            const root = host.attachShadow({ mode: 'open' });
            root.adoptedStyleSheets = [blockSheet];
            this.#stage = document.createElement('div');
            this.#stage.append(document.createElement('slot'));
            this.#stage.addEventListener('click', event => { if (this.#opens && !event.target.closest?.('a')) this.open(event); });
            this.#stage.addEventListener('keydown', event => { if ((event.key === 'Enter' || event.key === ' ') && event.target === this.#stage) { event.preventDefault(); this.open(); } });
            this.#bar = document.createElement('div');
            this.#bar.className = 'bar';
            this.#bar.setAttribute('role', 'toolbar');
            this.#bar.setAttribute('aria-label', 'Diagram');
            this.#bar.append(
                button('minus', 'Smaller', () => this.#resize(1 / 1.25)), button('plus', 'Larger', () => this.#resize(1.25)), button('fit', 'Fit to width', () => this.#set(0)),
                button('expand', 'Open large', () => this.open()), button('more', 'Designer, copy and export', ({ currentTarget }) => openMenu(host, currentTarget)));
            const mistake = document.createElement('slot');
            mistake.name = 'mistake';
            root.append(this.#stage, this.#bar, mistake);
            this.update();
        }

        get svg() { return this.#host.querySelector(':scope > svg'); }
        get #opens() { return this.#host.dataset.click === 'true' && !!this.svg; }

        /** After the page's text changed: the block may have another drawing now. */
        update() {
            const { svg } = this, stage = this.#stage;
            this.#host.dataset.vscodeContext = JSON.stringify({ webviewSection: 'diagramma', diagrammaUri: uriOf(this.#host), diagrammaLine: Number(this.#host.dataset.line), preventDefaultContextMenuItems: true });
            this.#bar.hidden = !svg;
            this.#bar.style.display = svg ? '' : 'none';
            stage.className = `stage${this.#opens ? ' opens' : ''}${this.#scale ? ' sized' : this.#host.dataset.size === 'natural' && !this.#fits ? ' natural' : ''}`;
            if (this.#opens) { stage.tabIndex = 0; stage.setAttribute('role', 'button'); stage.setAttribute('aria-label', 'Diagram. Open large'); }
            else for (const name of ['tabindex', 'role', 'aria-label']) stage.removeAttribute(name);
            if (svg) stage.style.setProperty('--width', `${svg.viewBox.baseVal.width * this.#scale}px`);
        }

        #resize(by) {
            const { svg } = this;
            this.#set(Math.min(largest, Math.max(smallest, svg.getBoundingClientRect().width / svg.viewBox.baseVal.width * by)));
        }
        #set(scale) {
            this.#scale = scale;
            store.set(this.#host, scale);
            // Fit to width is that, also where the setting is the natural size.
            this.#fits = !scale;
            this.update();
        }

        /** With a click it opens at the place that was clicked, otherwise at the start. */
        async open(click = null) {
            const box = this.svg.getBoundingClientRect(), place = click ? { x: (click.clientX - box.left) / box.width, y: (click.clientY - box.top) / box.height } : undefined;
            large ??= new Large(await load());
            large.open(this.#host, place);
        }
    }

    /** One drawing over the whole preview, in the browser's top layer: the page below keeps its place, and gets the focus back. */
    class Large {
        #dialog = document.createElement('dialog'); #view; #zoom = document.createElement('span'); #host = null; #shown = null; #pane; #readSvg; #steps;

        constructor({ DrawingView, readSvg, button }) {
            this.#readSvg = readSvg;
            const outer = document.createElement('div'), pane = document.createElement('div'), holder = document.createElement('div'), bar = document.createElement('div');
            const root = outer.attachShadow({ mode: 'open' });
            root.adoptedStyleSheets = [largeSheet];
            pane.className = 'pane';
            holder.className = 'drawing-holder';
            bar.className = 'bar';
            pane.append(holder);
            this.#pane = pane;
            this.#view = new DrawingView(pane);
            this.#steps = [button('left', 'Previous diagram (Page Up)', () => this.#step(-1)), button('right', 'Next diagram (Page Down)', () => this.#step(1))];
            bar.append(...this.#steps, button('minus', 'Smaller (−)', () => this.#view.zoomTo(this.#view.zoom / 1.25)), this.#zoom, button('plus', 'Larger (+)', () => this.#view.zoomTo(this.#view.zoom * 1.25)),
                button('fit', 'Show the whole diagram (0)', () => this.#view.fit()), button('actual', '100 % (1)', () => this.#view.zoomTo(1)), button('close', 'Close (Esc)', () => this.#dialog.close()));
            this.#dialog.setAttribute('aria-label', 'Diagram');
            this.#dialog.tabIndex = -1;
            this.#dialog.append(pane, bar);
            root.append(this.#dialog);
            document.body.append(outer);
            this.#view.addEventListener('moved', () => { this.#zoom.textContent = `${Math.round(this.#view.zoom * 100)} %`; this.#shade(); });
            pane.addEventListener('pointerdown', event => { if (event.button === 0) this.#view.startPan(event); });
            // Beside the drawing. The end of a drag is a click too.
            pane.addEventListener('click', event => {
                const { left, right, top, bottom } = this.#view.svg.getBoundingClientRect(), { clientX: x, clientY: y } = event;
                if (!this.#view.panned && (x < left || x > right || y < top || y > bottom)) this.#dialog.close();
            });
            this.#dialog.addEventListener('keydown', event => this.#key(event));
            this.#dialog.addEventListener('close', () => { document.documentElement.style.overflow = ''; this.#host = null; });
        }

        #all() { return [...document.querySelectorAll('.diagramma-block')].filter(host => host.querySelector(':scope > svg')); }

        open(host, place = { x: 0, y: 0 }) {
            this.#host = host;
            if (!this.#dialog.open) {
                document.documentElement.style.overflow = 'hidden';
                this.#dialog.showModal();
            }
            this.#show();
            this.#enlarge(place);
        }

        /**
         * Larger than on the page, by half at least. A drawing that is too large for the pane gets its own size or more, with `place` (a part of
         * its width and height) in the middle; a smaller one grows until it fills the pane, up to three times.
         */
        #enlarge(place) {
            const svg = this.#host.querySelector(':scope > svg'), { width, height } = svg.viewBox.baseVal, { clientWidth, clientHeight } = this.#pane;
            const onPage = svg.getBoundingClientRect().width / width, fits = Math.min((clientWidth - 2 * margin) / width, (clientHeight - 2 * margin) / height);
            this.#view.zoomTo(Math.min(largest, Math.max(fits < 1 ? 1 : Math.min(fits, 3), 1.5 * onPage)));
            const box = this.#view.svg.getBoundingClientRect(), pane = this.#pane.getBoundingClientRect();
            const to = (length, room, part) => length <= room ? (room - length) / 2 : Math.min(margin, Math.max(room - margin - length, room / 2 - part * length));
            this.#view.pan(pane.left + to(box.width, clientWidth, place.x) - box.left, pane.top + to(box.height, clientHeight, place.y) - box.top);
        }

        /** How far the drawing goes on behind each side of the pane; negative where there is room. */
        #beyond() {
            const box = this.#view.svg.getBoundingClientRect(), pane = this.#pane.getBoundingClientRect();
            return { left: pane.left - box.left, right: box.right - pane.right, top: pane.top - box.top, bottom: box.bottom - pane.bottom };
        }

        #shade() {
            if (!this.#view.svg) return;
            for (const [side, length] of Object.entries(this.#beyond())) this.#pane.style.setProperty(`--${side}`, length > 1 ? '18px' : '0');
        }

        /** An arrow key moves to what is behind that side, and not past the end. */
        #move(side) {
            const { clientWidth, clientHeight } = this.#pane, isAcross = side === 'left' || side === 'right';
            const by = Math.min(this.#beyond()[side] + margin, (isAcross ? clientWidth : clientHeight) / 5);
            if (by > 0) this.#view.pan(...isAcross ? [side === 'left' ? by : -by, 0] : [0, side === 'top' ? by : -by]);
        }

        update() {
            if (!this.#host) return;
            if (!this.#host.isConnected || !this.#all().includes(this.#host)) this.#dialog.close(); else this.#show();
        }

        #show() {
            const svg = this.#host.querySelector(':scope > svg'), text = new XMLSerializer().serializeToString(svg), all = this.#all(), at = all.indexOf(this.#host);
            this.#steps[0].disabled = at === 0;
            this.#steps[1].disabled = at === all.length - 1;
            // A button that is off gives the focus away, and the keys go nowhere.
            const focused = this.#dialog.getRootNode().activeElement;
            if (!focused || focused.disabled) this.#dialog.focus();
            if (text === this.#shown) return;
            const copy = this.#readSvg(text), { width, height } = svg.viewBox.baseVal;
            if (!copy) return;
            this.#shown = text;
            this.#view.show(copy, width, height, []);
        }

        #step(by) {
            const all = this.#all(), next = all[all.indexOf(this.#host) + by];
            if (!next) return;
            next.scrollIntoView({ block: 'center' });
            this.open(next);
        }

        #key(event) {
            if (event.ctrlKey || event.metaKey || event.altKey) return;
            const does = { PageUp: () => this.#step(-1), PageDown: () => this.#step(1), ArrowLeft: () => this.#move('left'), ArrowRight: () => this.#move('right'), ArrowUp: () => this.#move('top'), ArrowDown: () => this.#move('bottom'), '+': () => this.#view.zoomTo(this.#view.zoom * 1.25), '=': () => this.#view.zoomTo(this.#view.zoom * 1.25), '-': () => this.#view.zoomTo(this.#view.zoom / 1.25), 0: () => this.#view.fit(), 1: () => this.#view.zoomTo(1) }[event.key];
            if (!does) return;
            event.preventDefault();
            event.stopPropagation();
            does();
        }
    }

    function dress(loaded) {
        for (const host of document.querySelectorAll('.diagramma-block')) {
            const block = blocks.get(host);
            if (block) block.update(); else blocks.set(host, new Block(host, loaded));
        }
        large?.update();
    }

    let ready = null;
    // Sent in the same task as the change of the page, so nothing is seen without its size and its buttons.
    addEventListener('vscode.markdown.updateContent', () => { if (ready) dress(ready); });
    load().then(loaded => { ready = loaded; dress(loaded); });
})();
