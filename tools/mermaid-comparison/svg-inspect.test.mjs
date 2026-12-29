import { test } from 'node:test';
import { strict as assert } from 'node:assert';
import { openBrowser } from './browser.mjs';
import { inspectSvg } from './svg-inspect.mjs';
import { measureTaskRectangles } from './acceptance.mjs';

test('task measurement counts fill and outline once and preserves the second task', { skip: !process.env.CHROME_PATH }, async () => {
  const browser = await openBrowser();
  try {
    const page = await browser.newPage();
    await page.setContent(`<svg xmlns="http://www.w3.org/2000/svg">
      <rect x="75" y="50" width="60" height="20" rx="3" fill="gray"/>
      <rect x="75" y="50" width="60" height="20" rx="3" fill="none" stroke="black"/>
      <rect x="135" y="74" width="90" height="20" rx="3" fill="gray"/>
      <rect x="135" y="74" width="90" height="20" rx="3" fill="none" stroke="black"/>
    </svg>`);
    assert.deepEqual(await page.evaluate(measureTaskRectangles, ['compile', 'test']), {
      compile: [75, 50, 60, 20], test: [135, 74, 90, 20],
    });
    await assert.rejects(page.evaluate(measureTaskRectangles, ['compile']), /Expected 1 distinct task rectangles; got 2/);
    await assert.rejects(page.evaluate(measureTaskRectangles, ['compile', 'test', 'missing']), /Expected 3 distinct task rectangles; got 2/);
  } finally {
    await browser.close();
  }
});

test('flags crossing strokes and subsequent fills, not the label background', { skip: !process.env.CHROME_PATH }, async () => {
  const browser = await openBrowser();
  try {
    const page = await browser.newPage();
    await page.setContent(`<svg xmlns="http://www.w3.org/2000/svg" width="300" height="100" viewBox="0 0 300 100">
      <rect x="0" y="0" width="300" height="100" fill="white"/>
      <text x="20" y="45" font-size="24">Crossing</text>
      <path d="M20 35H120" stroke="black" stroke-width="2" fill="none"/>
      <text x="160" y="45" font-size="24">Covered</text>
      <rect x="160" y="25" width="100" height="25" fill="black"/>
      <g class="node" data-id="N"><rect x="270" y="70" width="20" height="20" fill="blue"/></g>
    </svg>`);
    const result = await page.evaluate(inspectSvg);
    assert.ok(result.overlaps.some(item => item.text === 'Crossing' && item.kind === 'stroke'));
    assert.ok(result.overlaps.some(item => item.text === 'Covered' && item.kind === 'later fill'));
    assert.ok(!result.overlaps.some(item => item.element === 'rect' && item.text === 'Crossing'));
    assert.equal(result.parts[0].text, 'Node:N');
  } finally {
    await browser.close();
  }
});
