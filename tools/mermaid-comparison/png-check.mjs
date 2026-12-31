// PNG correctness: Diagramma's PNG against its own SVG, rasterised by Chromium. Both come from one arranged scene
// (Exporter --png-cases), so every difference is the PNG painter's or the SVG writer's, never the layout's. Mermaid's
// meaning is checked elsewhere (compare.mjs, meaning-corpus.mjs); this check asks whether the two outputs draw the same.
//
// Per case the SVG is drawn by Chromium onto a canvas of the PNG's pixel size, on the theme's background, and compared
// in the page (no pixels cross to Node, and no decoder is needed):
//   size      the PNG's size is the SVG's viewBox, rounded up; the exporter writes both at the raster scale
//   pixels    share of pixels whose largest channel difference is over 48
//   mean      mean absolute channel difference (0-255)
//   geometry  the strict score for lines and edges, outside text: of the drawn pixels outside the SVG's text boxes, the
//             share that differ (over 48) and that anti-aliasing cannot explain: the value is outside the range of the
//             other image's 3x3 neighbourhood. A line a pixel off, a missing shape or a wrong colour count; a soft edge
//             does not. (At least 256 pixels count as drawn, so a picture that is one label is not all geometry.)
//   fills     the strict score for areas: of the 8x8 blocks that are one flat colour in both images, the share whose
//             colour differs by more than 6. No edge or glyph is in such a block, so a pale fill that is missing or a
//             shade off counts, which a threshold of 48 would not see.
//   blocks    the tolerant score, text included: of the 8x8 blocks either image draws in, the share whose mean colour
//             differs by more than 32. Glyph shapes average out; a label that is missing or somewhere else does not.
//   text      text boxes where one side draws ink and the other draws (nearly) none
// Text is the expected difference: the PNG bakes the embedded outline font, Chromium uses the font the SVG names (or
// its fallback on this machine). So text boxes, as Chromium lays them out, are masked for `geometry`, and judged only
// by `blocks` and `text`.
//
// A case is `same` within the limits below, `known` when the baseline lists it, else `different`.
//   node png-check.mjs                       fails when a case is different and not known, or a known case got worse
//   node png-check.mjs --write               records the baseline (review the diff)
//   node png-check.mjs --show TYPE|all [N]   writes the N worst cases (ours | Chromium | difference) into TMPDIR
//   --sample N   at most N cases per type (evenly spaced), for a quick look; the baseline is recorded on the full corpus
//   --json FILE  also writes every case's scores
//   --theme T    the host's theme, such as dark
//   --scale N    the raster scale (default 1), which the 8x8 blocks grow with; --jobs N pages (default 3)
// Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build. The browser is CHROME_PATH (browser.mjs).
import { readFile, writeFile, mkdtemp, mkdir, rm, readdir } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { openBrowser } from './browser.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const fixtures = path.join(here, '../../tests/Diagramma.Tests/Fixtures');
const baselinePath = path.join(here, 'png-check-baseline.json');

/** The limits of `same`, and how much worse than its record a known case may measure (fonts differ between machines). */
export const limits = { threshold: 48, ink: 12, geometry: 0.005, fills: 0.002, fillTolerance: 6, blocks: 0.12, blockTolerance: 32, block: 8 };
export const slack = { geometry: 0.005, fills: 0.002, blocks: 0.06 };

// ---- pixel functions: plain JavaScript over RGBA arrays, run in the page and tested in Node -------------------------

/** The SVG without its animations: a PNG is still, and an animated edge's dashes are wherever the picture catches them. */
export function still(svg) {
  return svg.replace(/<animate\b[^>]*\/>/g, '');
}

/**
 * A mask (1 = text) of the boxes [x, y, w, h], each grown by `pad` pixels, and sideways by `stretch` of its width too:
 * another font sets the same words a little wider or narrower.
 */
export function maskOf(width, height, boxes, pad, stretch = 0) {
  const mask = new Uint8Array(width * height);
  for (const [x, y, w, h] of boxes) {
    const side = pad + w * stretch;
    const x0 = Math.max(0, Math.floor(x - side)), y0 = Math.max(0, Math.floor(y - pad));
    const x1 = Math.min(width, Math.ceil(x + w + side)), y1 = Math.min(height, Math.ceil(y + h + pad));
    for (let row = y0; row < y1; row++) mask.fill(1, row * width + x0, row * width + x1);
  }
  return mask;
}

/** Largest channel difference of pixel `i` (RGB). */
function channelDifference(a, b, i) {
  return Math.max(Math.abs(a[i] - b[i]), Math.abs(a[i + 1] - b[i + 1]), Math.abs(a[i + 2] - b[i + 2]));
}

/** Whether pixel (x, y) of `a` lies outside what `b` shows within `radius` of it, by more than `threshold` in a channel. */
function unexplained(a, b, width, height, x, y, radius, threshold) {
  const i = (y * width + x) * 4;
  for (let c = 0; c < 3; c++) {
    let low = 255, high = 0;
    for (let v = Math.max(0, y - radius); v <= Math.min(height - 1, y + radius); v++)
      for (let u = Math.max(0, x - radius); u <= Math.min(width - 1, x + radius); u++) {
        const value = b[(v * width + u) * 4 + c];
        if (value < low) low = value;
        if (value > high) high = value;
      }
    if (a[i + c] < low - threshold || a[i + c] > high + threshold) return true;
  }
  return false;
}

/**
 * Compares two RGBA images of one size. `background` is [r, g, b]; `mask` marks text pixels; `boxes` are the text boxes.
 * Returns the scores of the header comment, plus `flagged`: a Uint8Array marking the pixels `geometry` counts.
 */
export function compareImages(a, b, width, height, background, mask, boxes, options) {
  const { threshold, blockTolerance, block, fillTolerance } = options, radius = options.radius ?? 1, inkOver = options.ink ?? threshold;
  const total = width * height, flagged = new Uint8Array(total);
  let different = 0, sum = 0, drawn = 0, geometry = 0;
  const ink = (image, i) => Math.max(Math.abs(image[i] - background[0]), Math.abs(image[i + 1] - background[1]), Math.abs(image[i + 2] - background[2])) > inkOver;
  for (let p = 0, i = 0; p < total; p++, i += 4) {
    sum += Math.abs(a[i] - b[i]) + Math.abs(a[i + 1] - b[i + 1]) + Math.abs(a[i + 2] - b[i + 2]);
    const differs = channelDifference(a, b, i) > threshold;
    if (differs) different++;
    if (mask[p]) continue;
    if (ink(a, i) || ink(b, i)) drawn++;
    if (!differs) continue;
    const x = p % width, y = (p - x) / width;
    if (unexplained(a, b, width, height, x, y, radius, threshold) || unexplained(b, a, width, height, x, y, radius, threshold)) {
      flagged[p] = 1;
      geometry++;
    }
  }
  // Block means, text included; and the blocks that are flat in both.
  let blocksDrawn = 0, blocksDifferent = 0, flat = 0, flatDifferent = 0;
  for (let top = 0; top < height; top += block)
    for (let left = 0; left < width; left += block) {
      const sums = [0, 0, 0, 0, 0, 0], low = [255, 255, 255, 255, 255, 255], high = [0, 0, 0, 0, 0, 0];
      let count = 0, any = false;
      for (let y = top; y < Math.min(height, top + block); y++)
        for (let x = left; x < Math.min(width, left + block); x++) {
          const i = (y * width + x) * 4;
          for (let c = 0; c < 6; c++) {
            const value = c < 3 ? a[i + c] : b[i + c - 3];
            sums[c] += value;
            if (value < low[c]) low[c] = value;
            if (value > high[c]) high[c] = value;
          }
          count++;
          any ||= ink(a, i) || ink(b, i);
        }
      const apart = Math.max(Math.abs(sums[0] - sums[3]), Math.abs(sums[1] - sums[4]), Math.abs(sums[2] - sums[5])) / count;
      if (high.every((value, c) => value - low[c] <= 2)) {
        flat++;
        if (apart > fillTolerance) flatDifferent++;
      }
      if (!any) continue;
      blocksDrawn++;
      if (apart > blockTolerance) blocksDifferent++;
    }
  // Text boxes one side leaves (nearly) empty: ink is what differs from the colour at the box's corners.
  let text = 0;
  for (const [bx, by, bw, bh] of boxes) {
    const x0 = Math.max(0, Math.floor(bx)), y0 = Math.max(0, Math.floor(by)), x1 = Math.min(width, Math.ceil(bx + bw)), y1 = Math.min(height, Math.ceil(by + bh));
    if (x1 - x0 < 2 || y1 - y0 < 2) continue;
    const count = image => {
      const corner = (y0 * width + x0) * 4;
      let n = 0;
      for (let y = y0; y < y1; y++)
        for (let x = x0; x < x1; x++) {
          const i = (y * width + x) * 4;
          if (Math.max(Math.abs(image[i] - image[corner]), Math.abs(image[i + 1] - image[corner + 1]), Math.abs(image[i + 2] - image[corner + 2])) > threshold) n++;
        }
      return n;
    };
    const ours = count(a), theirs = count(b);
    if (Math.max(ours, theirs) >= 12 && Math.min(ours, theirs) < 0.2 * Math.max(ours, theirs)) text++;
  }
  const round = value => Math.round(value * 10000) / 10000;
  return {
    pixels: round(different / total), mean: Math.round(sum / (total * 3) * 100) / 100,
    geometry: round(geometry / Math.max(drawn, 256)), fills: flat ? round(flatDifferent / flat) : 0,
    blocks: blocksDrawn ? round(blocksDifferent / blocksDrawn) : 0, text,
    drawn: round(drawn / total), flagged,
  };
}

/** `same` when the sizes agree and every score is within the limits. */
export function isSame(result) {
  return result.size && result.geometry <= limits.geometry && result.fills <= limits.fills && result.blocks <= limits.blocks && result.text === 0;
}

/** One number to rank the worst by. */
export const badness = result => (result.size ? 0 : 2) + result.geometry + result.fills + result.blocks + (result.text ? 0.5 : 0);

/** same / known / different against the baseline's cases (a Map of id to its recorded scores). */
export function classify(result, known) {
  return isSame(result) ? 'same' : known.has(result.id) ? 'known' : 'different';
}

/** Whether a known case measures worse than its record by more than the slack. */
export function worse(result, record) {
  return (record.size ?? true) && !result.size || result.geometry > record.geometry + slack.geometry
    || result.fills > (record.fills ?? 0) + slack.fills || result.blocks > record.blocks + slack.blocks || result.text > record.text;
}

/** The per-type table of a classified run. */
export function summarise(results) {
  const table = {};
  for (const result of results) {
    const row = table[result.module] ??= { cases: 0, same: 0, known: 0, different: 0 };
    row.cases++;
    row[result.state]++;
  }
  return Object.fromEntries(Object.entries(table).sort(([a], [b]) => a.localeCompare(b)));
}

/** At most `count` of `list`, evenly spaced, keeping the first. */
export function sample(list, count) {
  if (!(count > 0) || list.length <= count) return list;
  return Array.from({ length: count }, (_, index) => list[Math.floor(index * list.length / count)]);
}

// ---- the page -------------------------------------------------------------------------------------------------------

// Runs in the page: draws both images of case `entry` and compares them. With `picture`, also returns a PNG data URL of
// ours | Chromium | difference (flagged pixels red on a faded copy of ours, text boxes tinted).
async function compareInPage(entry, options, picture) {
  const { n, width, height, background, scale } = entry;
  const [png, svgText] = await Promise.all([
    fetch(`/${n}.png`).then(response => response.blob()).then(blob => createImageBitmap(blob)),
    fetch(`/${n}.svg`).then(response => response.text()).then(text => pixels.still(text)),
  ]);
  // Text boxes: the SVG inline, measured as Chromium lays it out, in PNG pixels.
  const host = document.getElementById('host');
  host.innerHTML = svgText;
  const svg = host.querySelector('svg');
  svg.setAttribute('width', width);
  svg.setAttribute('height', height);
  svg.style.maxWidth = 'none';
  const frame = svg.getBoundingClientRect(), view = svg.viewBox.baseVal;
  const sx = width / frame.width, sy = height / frame.height, boxes = [];
  for (const element of svg.querySelectorAll('text, foreignObject')) {
    const box = element.getBoundingClientRect();
    if (box.width > 0 && box.height > 0) boxes.push([(box.left - frame.left) * sx, (box.top - frame.top) * sy, box.width * sx, box.height * sy]);
  }
  const size = png.width === Math.max(1, Math.ceil(view.width - 1e-3)) && png.height === Math.max(1, Math.ceil(view.height - 1e-3))
    && png.width === width && png.height === height;
  host.innerHTML = '';
  const url = URL.createObjectURL(new Blob([svgText], { type: 'image/svg+xml' }));
  const image = new Image();
  image.src = url;
  await image.decode();
  const rgb = [background >> 16 & 255, background >> 8 & 255, background & 255], fill = `rgb(${rgb.join(',')})`;
  const draw = source => {
    const canvas = new OffscreenCanvas(width, height), context = canvas.getContext('2d', { willReadFrequently: true });
    context.fillStyle = fill;
    context.fillRect(0, 0, width, height);
    context.drawImage(source, 0, 0, width, height);
    return { canvas, data: context.getImageData(0, 0, width, height).data };
  };
  const ours = draw(png), theirs = draw(image);
  URL.revokeObjectURL(url);
  const pad = Math.max(2, Math.round(2 * scale));
  const mask = pixels.maskOf(width, height, boxes, pad, 0.04);
  const { flagged, ...scores } = pixels.compareImages(ours.data, theirs.data, width, height, rgb, mask, boxes, { ...options, radius: Math.max(1, scale), block: options.block * Math.max(1, scale) });
  const result = { size, pngSize: [png.width, png.height], viewBox: [view.width, view.height], boxes: boxes.length, ...scores };
  if (!picture) return result;
  const gap = 8, shrink = Math.min(1, 1600 / width, 2400 / height), w = Math.max(1, Math.round(width * shrink)), h = Math.max(1, Math.round(height * shrink));
  const difference = new OffscreenCanvas(width, height), dctx = difference.getContext('2d'), out = dctx.createImageData(width, height);
  for (let p = 0, i = 0; p < width * height; p++, i += 4) {
    const fade = value => 255 - (255 - value) * 0.25;
    if (flagged[p]) [out.data[i], out.data[i + 1], out.data[i + 2]] = [255, 0, 0];
    else if (mask[p]) [out.data[i], out.data[i + 1], out.data[i + 2]] = [fade(ours.data[i]) - 30, fade(ours.data[i + 1]) - 10, fade(ours.data[i + 2])];
    else [out.data[i], out.data[i + 1], out.data[i + 2]] = [fade(ours.data[i]), fade(ours.data[i + 1]), fade(ours.data[i + 2])];
    out.data[i + 3] = 255;
  }
  dctx.putImageData(out, 0, 0);
  const sheet = new OffscreenCanvas(w * 3 + gap * 2, h), sctx = sheet.getContext('2d');
  sctx.fillStyle = '#808080';
  sctx.fillRect(0, 0, sheet.width, sheet.height);
  [ours.canvas, theirs.canvas, difference].forEach((canvas, index) => sctx.drawImage(canvas, index * (w + gap), 0, w, h));
  const blob = await sheet.convertToBlob({ type: 'image/png' });
  const bytes = new Uint8Array(await blob.arrayBuffer());
  let binary = '';
  for (let i = 0; i < bytes.length; i += 0x8000) binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return { ...result, picture: btoa(binary) };
}

const pageScript = `window.pixels = (() => { ${[still, maskOf, channelDifference, unexplained, compareImages].map(fn => fn.toString()).join('\n')}
  return { still, maskOf, compareImages }; })();
window.compareInPage = ${compareInPage.toString()};`;

// ---- the corpus and the run -----------------------------------------------------------------------------------------

const fixtureTypes = { entity: 'er', git: 'gitgraph' };
/** A comparison fixture's type: its file-name prefix, under the conformance corpus's name for it. */
export const typeOfFixture = name => { const prefix = name.split(/[-.]/)[0]; return fixtureTypes[prefix] ?? prefix; };

/**
 * The comparison fixtures (typed by file-name prefix), Mermaid's `label-syntax` sources (Fixtures/Labels: every way to write a
 * label of a type, and the same under `markdownAlwaysOn`), and the conformance corpus's accepted, drawn sources.
 */
export async function corpus() {
  const cases = [];
  for (const [folder, prefix] of [['Comparison', 'fixtures'], ['Labels', 'labels']])
    for (const name of (await readdir(path.join(fixtures, folder))).filter(name => name.endsWith('.mmd')).sort())
      cases.push({ id: `${prefix}/${name.slice(0, -4)}`, module: typeOfFixture(name), source: await readFile(path.join(fixtures, folder, name), 'utf8') });
  const conformance = JSON.parse(await readFile(path.join(fixtures, 'Conformance/mermaid13-corpus.json'), 'utf8'));
  const mismatches = new Set(JSON.parse(await readFile(path.join(fixtures, 'Conformance/mermaid13-mismatches.json'), 'utf8')).mismatches.map(entry => entry.id));
  for (const entry of conformance.cases)
    if (entry.accepted && entry.rendered !== false && !mismatches.has(entry.id)) cases.push({ id: entry.id, module: entry.module, source: entry.source });
  return cases;
}

async function exportCases(cases, directory, scale, theme) {
  const input = path.join(directory, 'in.json');
  await writeFile(input, JSON.stringify(cases.map(({ id, source }) => ({ id, source }))));
  let exporter = process.env.DIAGRAMMA_EXPORTER;
  if (!exporter) {
    execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-c', 'Release', '-m:2', '--verbosity', 'quiet'], { stdio: 'inherit' });
    exporter = path.join(here, 'Exporter/bin/Release/net10.0/Diagramma.Exporter.dll');
  }
  execFileSync('dotnet', [exporter, '--png-cases', input, directory, '--scale', String(scale), ...(theme ? ['--theme', theme] : [])], { stdio: 'inherit' });
  return JSON.parse(await readFile(path.join(directory, 'cases.json'), 'utf8'));
}

/** Runs the check; `pictures` is a set of ids to return a side-by-side picture for (a second pass by the caller). */
export async function run({ cases, scale = 1, jobs = 3, pictures, theme } = {}) {
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-png-'));
  const server = createServer(async (request, response) => {
    const name = path.basename(new URL(request.url, 'http://localhost').pathname);
    if (name === 'index.html') return response.writeHead(200, { 'content-type': 'text/html' }).end('<!doctype html><body style="margin:0"><div id="host"></div>');
    try {
      const body = await readFile(path.join(directory, name));
      response.writeHead(200, { 'content-type': name.endsWith('.svg') ? 'image/svg+xml' : 'image/png' }).end(body);
    } catch { response.writeHead(404).end(); }
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  let browser;
  try {
    const exported = await exportCases(cases, directory, scale, theme);
    const drawn = exported.filter(entry => entry.width), skipped = exported.filter(entry => !entry.width);
    browser = await openBrowser();
    const results = [], queue = drawn.map(entry => ({ ...entry, scale, module: cases[entry.n].module }));
    await Promise.all(Array.from({ length: Math.min(jobs, queue.length) }, async () => {
      const page = await browser.newPage();
      await page.goto(`http://127.0.0.1:${server.address().port}/index.html`);
      await page.evaluate(pageScript);
      for (let entry; (entry = queue.shift());) {
        try {
          const scores = await page.evaluate(([e, o, p]) => window.compareInPage(e, o, p), [entry, limits, pictures?.has(entry.id) ?? false]);
          results.push({ id: entry.id, module: entry.module, n: entry.n, pngBytes: entry.pngBytes, ...scores });
        } catch (error) {
          results.push({ id: entry.id, module: entry.module, n: entry.n, size: false, geometry: 1, fills: 1, blocks: 1, text: 0, pixels: 1, mean: 255, failed: String(error.message).split('\n')[0] });
        }
      }
      await page.close();
    }));
    results.sort((a, b) => a.n - b.n);
    return { results, skipped, sources: new Map(cases.map(entry => [entry.id, entry.source])) };
  } finally {
    await browser?.close();
    server.close();
    await rm(directory, { recursive: true, force: true });
  }
}

const scoresOf = ({ size, geometry, fills, blocks, text, pixels, mean }) => ({ size, geometry, fills, blocks, text, pixels, mean });

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const argument = name => { const index = process.argv.indexOf(name); return index < 0 ? undefined : process.argv[index + 1]; };
  const scale = Number(argument('--scale') ?? 1), jobs = Number(argument('--jobs') ?? 3), perType = Number(argument('--sample') ?? 0), theme = argument('--theme');
  const baseline = JSON.parse(await readFile(baselinePath, 'utf8').catch(() => '{"cases":[],"known":{}}'));
  const known = new Map(baseline.cases.map(entry => [entry.id, entry]));
  let cases = await corpus();
  if (perType) cases = [...Map.groupBy(cases, entry => entry.module).values()].flatMap(list => sample(list, perType));
  const show = process.argv.indexOf('--show');
  const started = Date.now();
  if (show >= 0) {
    const type = process.argv[show + 1], count = Number(process.argv[show + 2] ?? 5);
    if (type !== 'all') cases = cases.filter(entry => entry.module === type);
    const first = await run({ cases, scale, jobs, theme });
    const worst = first.results.filter(result => !isSame(result)).sort((a, b) => badness(b) - badness(a)).slice(0, count);
    const ids = new Set(worst.map(result => result.id));
    const second = await run({ cases: cases.filter(entry => ids.has(entry.id)), scale, jobs, theme, pictures: ids });
    const folder = path.join(tmpdir(), 'png-check', type);
    await rm(folder, { recursive: true, force: true });
    await mkdir(folder, { recursive: true });
    const pictured = new Map(second.results.map(result => [result.id, result]));
    for (const [rank, result] of worst.entries()) {
      const stem = path.join(folder, `${String(rank + 1).padStart(2, '0')}-${result.id.replace(/[^A-Za-z0-9._-]+/g, '_').slice(-80)}`);
      const { picture } = pictured.get(result.id) ?? {};
      if (picture) await writeFile(`${stem}.png`, Buffer.from(picture, 'base64'));
      await writeFile(`${stem}.mmd`, first.sources.get(result.id));
      console.log(`${stem}.png  ${result.id}  [${result.module}] ${JSON.stringify(scoresOf(result))}${result.failed ? ` failed: ${result.failed}` : ''}`);
    }
    console.log(`${first.results.filter(result => !isSame(result)).length} of ${first.results.length} cases are not the same; pictures (ours | Chromium | difference) in ${folder}`);
  } else {
    const { results, skipped } = await run({ cases, scale, jobs, theme });
    for (const result of results) result.state = classify(result, known);
    const table = summarise(results);
    for (const [module, row] of Object.entries(table))
      console.log(`${module.padEnd(14)} ${String(row.same).padStart(5)}/${String(row.cases).padEnd(5)} same  known=${row.known} different=${row.different}`);
    const reasons = Map.groupBy(skipped, entry => entry.skipped ?? 'crash');
    console.log(`cases=${cases.length} compared=${results.length} ${[...reasons].map(([reason, list]) => `${reason}=${list.length}`).join(' ')} seconds=${Math.round((Date.now() - started) / 1000)}`);
    const crashed = skipped.filter(entry => entry.crash);
    for (const entry of crashed.slice(0, 10)) console.log(`crash ${entry.id}: ${entry.crash}`);
    const differing = results.filter(result => result.state !== 'same');
    if (argument('--json')) await writeFile(argument('--json'), JSON.stringify(results.map(({ n, ...result }) => result)));
    if (process.argv.includes('--write')) {
      if (perType || theme || scale !== 1) throw new Error('Record the baseline on the full corpus, without --sample, --theme or --scale.');
      const modules = new Set(differing.map(result => result.module));
      const reasonOf = Object.fromEntries(Object.entries(baseline.known ?? {}).filter(([module]) => modules.has(module)));
      for (const module of modules) reasonOf[module] ??= 'unreviewed';
      for (const row of Object.values(table)) { row.known += row.different; delete row.different; }
      await writeFile(baselinePath, `{"policy":${JSON.stringify(
        'Cases whose PNG and Chromium-rasterised SVG differ beyond the limits of png-check.mjs, with their scores when recorded, and the '
        + 'reason recorded for each type. png-check.mjs fails when a case outside this list differs or a listed case gets worse; fixes remove entries.')},
"scale":${scale},"limits":${JSON.stringify(limits)},"crashes":${JSON.stringify(crashed.map(entry => entry.id))},
"summary":${JSON.stringify(table)},
"known":${JSON.stringify(reasonOf, null, 1)},
"cases":[
${differing.map(result => ' ' + JSON.stringify({ id: result.id, module: result.module, ...scoresOf(result) })).join(',\n')}
]}
`);
      console.log(`Recorded ${differing.length} differing cases.`);
    } else {
      const failures = [];
      for (const result of differing) {
        const record = known.get(result.id);
        if (!record) failures.push(`${result.id}: same -> ${JSON.stringify(scoresOf(result))}`);
        else if (worse(result, record)) failures.push(`${result.id}: ${JSON.stringify(scoresOf(record))} -> ${JSON.stringify(scoresOf(result))}`);
      }
      const recordedCrashes = new Set(baseline.crashes ?? []);
      for (const entry of crashed) if (!recordedCrashes.has(entry.id)) failures.push(`${entry.id}: crash ${entry.crash}`);
      const present = new Set(results.map(result => result.id));
      const fixed = baseline.cases.filter(entry => present.has(entry.id) && !differing.some(result => result.id === entry.id));
      if (fixed.length) console.log(`${fixed.length} known cases are now the same (rerun with --write to drop them): ${fixed.slice(0, 10).map(entry => entry.id).join(', ')}`);
      if (failures.length) {
        console.log(failures.slice(0, 40).join('\n'));
        console.error(`${failures.length} cases are worse than the recorded PNG baseline; look with --show, then fix or rerun with --write.`);
        process.exit(1);
      }
      console.log(`${results.length} PNGs compared with their SVG; ${differing.length} known differences, none worse.`);
    }
  }
}
