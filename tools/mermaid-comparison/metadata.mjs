import { readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import pixelmatch from 'pixelmatch';
import { PNG } from 'pngjs';
import { openBrowser } from './browser.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));

// SVG primitive counts and inferred labels are triage hints, not semantic AST counts.
export async function writeMetadata(output, browser, results = [], widthPath = process.env.WIDTH_REPORT) {
  const files = await readdir(output);
  const names = files.filter(file => file.endsWith('.mmd')).map(file => file.slice(0, -4)).sort();
  const byName = new Map(results.map(result => [result.name, result]));
  const previous = files.includes('metadata.json') ? JSON.parse(await readFile(path.join(output, 'metadata.json'), 'utf8')) : null;
  const manifest = files.includes('manifest.json') ? JSON.parse(await readFile(path.join(output, 'manifest.json'), 'utf8')) : null;
  const priorByName = new Map((previous?.fixtures ?? []).map(result => [result.name, result]));
  const widthRows = widthPath ? JSON.parse(await readFile(path.resolve(widthPath), 'utf8')) : [];
  const page = await browser.newPage();
  const records = [];
  try {
    for (const name of names) {
      const result = byName.get(name);
      const engines = {};
      for (const [engine, suffix] of [['v13', 'mermaid.svg'], ['diagramma', 'svg']]) {
        const file = `${name}.${suffix}`;
        if (!files.includes(file) || result?.engines?.[engine]?.error) {
          engines[engine] = null;
          continue;
        }
        const svg = await readFile(path.join(output, file), 'utf8');
        await page.setContent(`<!doctype html><html><body>${svg}</body></html>`);
        engines[engine] = await page.evaluate(() => {
          const svg = document.querySelector('svg');
          const box = svg.viewBox.baseVal;
          const primitives = {};
          const fills = {}, strokes = {}, opacities = {}, strokeWidths = {};
          const add = (map, key) => { map[key] = (map[key] ?? 0) + 1; };
          const elements = [...svg.querySelectorAll('rect,circle,ellipse,polygon,polyline,line,path')]
            .filter(el => !el.closest('defs,marker,mask,clipPath,pattern'));
          let edgeLike = 0;
          for (const el of elements) {
            add(primitives, el.localName);
            const style = getComputedStyle(el);
            if (style.fill !== 'none') add(fills, style.fill);
            if (style.stroke !== 'none') {
              add(strokes, style.stroke);
              add(strokeWidths, style.strokeWidth);
              if (style.fill === 'none') edgeLike++;
            }
            add(opacities, `fill:${style.fillOpacity};stroke:${style.strokeOpacity};element:${style.opacity}`);
          }
          const labels = [...svg.querySelectorAll('text,foreignObject')]
            .filter(el => !el.closest('defs,marker,mask,clipPath,pattern') && !el.closest('foreignObject text'))
            .map(el => el.textContent.replace(/\s+/g, ' ').trim()).filter(Boolean);
          const nodes = [...svg.querySelectorAll('g.node[data-id],g.node[id]')].length;
          return {
            viewBox: [box.x, box.y, box.width, box.height],
            width: svg.getAttribute('width'), height: svg.getAttribute('height'),
            counts: { primitives, shapes: elements.length, edgeLike, labels: labels.length,
              nodeGroups: nodes || null, gradients: svg.querySelectorAll('linearGradient,radialGradient').length },
            labels, fills, strokes, opacities, strokeWidths,
          };
        });
      }
      const ours = engines.diagramma;
      const reference = engines.v13;
      // Join adjacent label fragments: renderers split wrapped lines and number prefixes differently.
      const normalized = value => value.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, '');
      const have = (ours?.labels ?? []).map(normalized).join('');
      const missingLabels = [...new Set((reference?.labels ?? []).filter(label => {
        const text = normalized(label);
        return text.length > 0 && !have.includes(text);
      }))];
      const diff = {};
      for (const [engine, suffix] of [['v13', 'mermaid.png']]) {
        const referenceFile = `${name}.${suffix}`, oursFile = `${name}.diagramma.png`;
        if (files.includes(referenceFile) && files.includes(oursFile)) {
          const a = PNG.sync.read(await readFile(path.join(output, referenceFile)));
          const b = PNG.sync.read(await readFile(path.join(output, oursFile)));
          if (a.width === b.width && a.height === b.height)
            diff[engine] = pixelmatch(a.data, b.data, null, a.width, a.height, { threshold: 0.1 });
        }
      }
      const diagnostics = files.includes(`${name}.diagnostics.txt`)
        ? (await readFile(path.join(output, `${name}.diagnostics.txt`), 'utf8')).trim() : null;
      records.push({
        name, diagnostics, warnings: result?.warnings ?? priorByName.get(name)?.warnings ?? null,
        error: result?.error ?? priorByName.get(name)?.error ?? null,
        baselineError: result?.baselineError ?? priorByName.get(name)?.baselineError ?? null,
        compositingBackground: result?.compositingBackground ?? priorByName.get(name)?.compositingBackground ?? null, engines,
        triage: {
          possiblyMissingLabels: missingLabels,
          primitiveDelta: ours && reference ? ours.counts.shapes - reference.counts.shapes : null,
          edgeLikeDelta: ours && reference ? ours.counts.edgeLike - reference.counts.edgeLike : null,
          noisyPixelDiff: diff,
          blockArrowException: name === 'block',
          cynefinTextException: name === 'cynefin',
        },
        widthSweep: widthRows.filter(row => row.name === name),
      });
    }
  } finally {
    await page.close();
  }
  const payload = {
    schemaVersion: 1,
    referenceVersions: manifest?.referenceVersions ?? previous?.referenceVersions ?? { v13: manifest?.dependencies?.mermaid13 ?? null },
    caveats: 'Text, node groups, edge-like paths and SVG primitives are heuristics, not semantic counts. CSS and labels differ between renderers. Reference previews may be composited over the Diagramma background; original SVGs are unchanged. Pixel differences are noisy, not parity scores. Reference layout defects are not parity targets; inspect the v13 model and source together.',
    widthSource: widthPath ? path.resolve(widthPath) : null,
    fixtures: records,
  };
  await writeFile(path.join(output, 'metadata.json'), JSON.stringify(payload, null, 2));
  const sorted = [...records].sort((a, b) => b.triage.possiblyMissingLabels.length - a.triage.possiblyMissingLabels.length || a.name.localeCompare(b.name));
  const lines = ['fixture\tpossibly_missing_labels\tprimitive_delta\tedge_like_delta\tv13_noisy_pixel_diff\tdiagnostics'];
  for (const row of sorted)
    lines.push([row.name, row.triage.possiblyMissingLabels.length, row.triage.primitiveDelta ?? '', row.triage.edgeLikeDelta ?? '',
      row.triage.noisyPixelDiff.v13 ?? '', (row.diagnostics ?? '').replace(/\s+/g, ' ')].join('\t'));
  await writeFile(path.join(output, 'triage.tsv'), lines.join('\n') + '\n');
  console.log(`Metadata: ${path.join(output, 'metadata.json')}; ranked hints: ${path.join(output, 'triage.tsv')}`);
  return payload;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const output = process.argv[2];
  if (!output || !process.env.CHROME_PATH)
    throw new Error('Usage: set CHROME_PATH, optionally WIDTH_REPORT, then npm run metadata -- output\\run-...');
  const browser = await openBrowser();
  try {
    await writeMetadata(path.resolve(output), browser);
  } finally {
    await browser.close();
  }
}
