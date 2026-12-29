// Makes docs/guide/images/gallery.png, the picture at the top of the README, and the package's icon.png.
// node tools/readme/gallery.mjs <folder with the SVG of each editor template, named type-template.svg>
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
const { chromium } = createRequire(import.meta.url)('playwright');

const [folder] = process.argv.slice(2), root = path.resolve(import.meta.dirname, '../..');
const tiles = [
    ['flowchart-web-architecture', 'Flowchart'], ['sequence-webhook', 'Sequence'], ['class-strategy', 'Class'], ['state-start', 'State'],
    ['er-school', 'Entity relationship'], ['architecture-web-app', 'Architecture'], ['sankey-energy', 'Sankey'], ['mindmap-launch-ideas', 'Mindmap'],
    ['git-release-branches', 'Git'], ['radar-skills', 'Radar'], ['xychart-response-times', 'XY chart'], ['usecase-library', 'Use case'],
];
const picture = file => `data:image/svg+xml;base64,${fs.readFileSync(file).toString('base64')}`;
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1280, height: 900 }, deviceScaleFactor: 2 });
await page.setContent(`<style>
    body { margin: 0; font: 600 15px system-ui, sans-serif; color: #3c4a55 }
    main { width: 1280px; box-sizing: border-box; padding: 16px; display: grid; grid-template-columns: repeat(4, 1fr); gap: 14px; background: #eef2f4 }
    figure { margin: 0; padding: 12px; background: #fff; border-radius: 10px; border: 1px solid #dbe2e6 }
    img { display: block; width: 100%; height: 210px; object-fit: contain }
    figcaption { padding-top: 10px; text-align: center }
</style><main>${tiles.map(([name, title]) => `<figure><img src="${picture(path.join(folder, `${name}.svg`))}"><figcaption>${title}</figcaption></figure>`).join('')}</main>`);
await page.waitForFunction(() => [...document.images].every(image => image.complete));
await page.locator('main').screenshot({ path: path.join(root, 'docs/guide/images/gallery.png') });
const icon = await browser.newPage({ viewport: { width: 128, height: 128 } });
await icon.setContent(`<style>body { margin: 0 } img { display: block; width: 128px }</style><img src="${picture(path.join(root, 'src/Diagramma.Editor.Web/wwwroot/icon.svg'))}">`);
await icon.waitForFunction(() => document.images[0].complete);
await icon.screenshot({ path: path.join(root, 'src/icon.png'), omitBackground: true });
await browser.close();
