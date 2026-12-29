import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { mkdtemp, mkdir, readFile, writeFile, rm } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { openBrowser } from './browser.mjs';
import { PNG } from 'pngjs';

test('exported native SVG links activate by mouse and keyboard without visible paint changes', {
  skip: !process.env.CHROME_PATH || !process.env.DIAGRAMMA_SVG_EXPORTER,
}, async () => {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-svg-native-'));
  let browser;
  try {
    const fixtures = path.join(directory, 'fixtures'), output = path.join(directory, 'output');
    await mkdir(fixtures);
    await writeFile(path.join(fixtures, 'native.mmd'), 'agentflow-beta LR\nflow work[Work]\n A[Linked] --> B[Also linked] --> C[Plain]\nend\nclick A,B href "/orders?one=1&two=2" "Order information" _blank\nclick A launch\nclick work href "/ignored" "Group information"\nclassDef clickable fill:#abcdef,stroke:#123456,color:#000000');
    execFileSync('dotnet', [process.env.DIAGRAMMA_SVG_EXPORTER, fixtures, output, '--available-width', '960', '--parts']);
    const svg = await readFile(path.join(output, 'native.svg'), 'utf8');
    const parts = JSON.parse(await readFile(path.join(output, 'native.parts.json'), 'utf8'));
    browser = await openBrowser();
    const page = await browser.newPage();
    await page.setViewport({ width: 900, height: 500 });
    await page.setContent(`<style>body{margin:0}svg{width:800px;height:400px;max-width:none!important}</style>${svg}`);
    assert.equal(await page.evaluate(() => [...document.querySelectorAll('rect')].filter(rect => getComputedStyle(rect).fill === 'rgb(171, 205, 239)').length), 3);
    await page.evaluate(() => {
      window.calls = [];
      window.launched = false;
      window.launch = () => { window.launched = true; };
      document.addEventListener('click', event => {
        event.preventDefault();
        const anchor = event.target.closest('a');
        window.calls.push(anchor ? { href: anchor.getAttribute('href'), target: anchor.getAttribute('target') } : null);
      });
    });
    async function point(id, header = false) {
      const bounds = parts.find(part => part.Id === id).Bounds;
      return page.evaluate(({ bounds, header }) => {
        const svg = document.querySelector('svg');
        const point = svg.createSVGPoint();
        point.x = bounds[0] + bounds[2] / 2;
        point.y = header ? bounds[1] + 4 : bounds[1] + bounds[3] / 2;
        const screen = point.matrixTransform(svg.getScreenCTM());
        const element = document.elementFromPoint(screen.x, screen.y);
        return { x: screen.x, y: screen.y, id: element.closest('[data-id]')?.getAttribute('data-id'),
          title: element.closest('[data-id]')?.querySelector('title')?.textContent ?? null };
      }, { bounds, header });
    }
    const linked = await point('A');
    assert.equal(linked.id, 'A');
    assert.equal(linked.title, 'Order information');
    await page.mouse.click(linked.x, linked.y);
    await page.evaluate(() => document.querySelector('a[href]').focus());
    await page.keyboard.press('Enter');
    assert.deepEqual(await page.evaluate(() => window.calls), [
      { href: '/orders?one=1&two=2', target: '_blank' }, { href: '/orders?one=1&two=2', target: '_blank' },
    ]);
    const second = await point('B');
    assert.equal(second.id, 'B');
    assert.equal(second.title, 'Order information');
    await page.mouse.click(second.x, second.y);
    assert.deepEqual((await page.evaluate(() => window.calls)).at(-1), { href: '/orders?one=1&two=2', target: '_blank' });
    const plain = await point('C');
    assert.equal(plain.id, 'C');
    assert.equal(plain.title, null);
    await page.mouse.click(plain.x, plain.y);
    assert.equal((await page.evaluate(() => window.calls)).at(-1), null);
    const group = await point('work', true);
    assert.equal(group.id, 'work');
    assert.equal(group.title, null);
    assert.equal(await page.evaluate(() => window.launched), false);
    assert.equal(await page.evaluate(() => document.querySelectorAll('script,[onclick]').length), 0);
    await page.mouse.move(0, 0);
    await page.evaluate(() => document.activeElement?.blur());
    await page.evaluate(() => document.fonts.ready);
    const annotated = PNG.sync.read(Buffer.from(await page.screenshot()));
    await page.evaluate(() => document.querySelector('[data-interactions]').remove());
    const plainImage = PNG.sync.read(Buffer.from(await page.screenshot()));
    assert.equal(annotated.width, plainImage.width);
    assert.equal(annotated.height, plainImage.height);
    let maximumDelta = 0, changedPixels = 0;
    for (let offset = 0; offset < annotated.data.length; offset += 4) {
      let changed = false;
      for (let channel = 0; channel < 4; channel++) {
        const delta = Math.abs(annotated.data[offset + channel] - plainImage.data[offset + channel]);
        maximumDelta = Math.max(maximumDelta, delta);
        changed ||= delta !== 0;
      }
      if (changed) changedPixels++;
    }
    // Removing transparent hit regions can change a few antialiased edge pixels
    // by one color level in Chromium. Visible paint or an outline must still fail.
    assert.ok(maximumDelta <= 1, `Interaction paint changed a channel by ${maximumDelta}.`);
    assert.ok(changedPixels <= annotated.width * annotated.height * 0.0001,
      `Interaction paint changed ${changedPixels} pixels.`);
  } finally {
    await browser?.close();
    if (!path.resolve(directory).startsWith(path.resolve(tmpdir()) + path.sep) || !path.basename(directory).startsWith('diagramma-svg-native-'))
      throw new Error('Unexpected temporary test directory.');
    await rm(directory, { recursive: true, force: true });
  }
});
