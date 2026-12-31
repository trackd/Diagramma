import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, mkdtemp, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { openBrowser } from './browser.mjs';
import { prepareLatestReferences } from './latest-references.mjs';
import { measureTaskRectangles, persistMeasurements, validateGantt } from './acceptance.mjs';
import { recordBrowserVersion, writeRunManifest } from './run-manifest.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const fixtures = path.join(here, 'width-fixtures');
const outputRoot = path.join(here, 'output');
const browserPath = process.env.CHROME_PATH;
if (!browserPath) throw new Error('Set CHROME_PATH to a chrome-headless-shell, Chromium or Chrome executable.');

const widths = [300, 600, 1200];
const cases = {
  flowchart: { nodes: ['A', 'B'], labels: ['Start', 'Validate'] },
  class: { nodes: ['Request', 'Result'], labels: ['Request', 'Result'] },
  usecase: { nodes: ['Customer', 'Browse'], labels: ['Customer', 'Browse'] },
  gantt: { tasks: ['compile', 'test'] },
  mindmap: {},
  c4: {},
  swimlane: {},
};
await mkdir(outputRoot, { recursive: true });
const output = await mkdtemp(path.join(outputRoot, 'width-'));
const references = await prepareLatestReferences(output);
const { default: mermaid } = await import(pathToFileURL(references.mermaid13Entry));
const results = [];
let browser;
try {
  await writeRunManifest(output, fixtures, { command: 'width-sweep', widths, browserPath, referenceVersions: references.versions, referenceCheckedAt: references.checkedAt });
  if (!process.env.DIAGRAMMA_SVG_EXPORTER)
    execFileSync('dotnet', ['build', path.join(here, 'Exporter', 'Exporter.csproj'), '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
  const exporter = process.env.DIAGRAMMA_SVG_EXPORTER ?? path.join(here, 'Exporter', 'bin', 'Debug', 'net10.0', 'Diagramma.Exporter.dll');
  execFileSync('dotnet', [exporter, fixtures, output], { stdio: 'inherit' });
  for (const width of widths)
    execFileSync('dotnet', [exporter, fixtures, path.join(output, `width-${width}`), '--available-width', String(width)], { stdio: 'inherit' });
  mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });

  browser = await openBrowser({ executablePath: browserPath });
  await recordBrowserVersion(output, browser);
  const page = await browser.newPage();
  for (const [name, selectors] of Object.entries(cases)) {
    const source = await readFile(path.join(fixtures, `${name}.mmd`), 'utf8');
    const diagramma = await readFile(path.join(output, `${name}.svg`), 'utf8');
    const diagnostics = await readFile(path.join(output, `${name}.diagnostics.txt`), 'utf8');
    if (diagnostics.trim()) throw new Error(`${name}: unexpected Diagramma diagnostics: ${diagnostics}`);
    const hash = createHash('sha256').update(diagramma).digest('hex');
    for (const width of widths) {
      const adaptivePath = path.join(output, `width-${width}`, `${name}.svg`);
      const adaptive = await readFile(adaptivePath, 'utf8');
      const adaptiveDiagnostics = await readFile(path.join(output, `width-${width}`, `${name}.diagnostics.txt`), 'utf8');
      if (adaptiveDiagnostics.trim()) throw new Error(`${name} ${width}px: unexpected Diagramma diagnostics: ${adaptiveDiagnostics}`);
      const rendered = await mermaid.render(`width-${name}`, source, { availableWidth: width });
      if (rendered.warnings.length) throw new Error(`${name}: Mermaid warnings: ${JSON.stringify(rendered.warnings)}`);
      const mermaidHash = createHash('sha256').update(rendered.svg).digest('hex');
      await writeFile(path.join(output, `${name}.${width}.mermaid13.svg`), rendered.svg);
      const measurements = {};
      for (const [engine, svg] of [['mermaid13', rendered.svg], ['diagramma-baseline', diagramma], ['diagramma-adaptive', adaptive]]) {
        if (!svg) continue;
        await page.setViewport({ width, height: 480, deviceScaleFactor: 1 });
        await page.setContent('<!doctype html><html><head><style>html,body{margin:0;background:white}svg{display:block;width:100%!important;height:auto!important;max-width:none!important}</style></head><body></body></html>');
        await page.evaluate(value => { document.body.innerHTML = value; }, svg);
        await page.evaluate(() => document.fonts.ready);
        const measured = await page.evaluate(({ engine, selectors }) => {
          const svg = document.querySelector('svg');
          const box = svg.getBoundingClientRect();
          const viewBox = svg.viewBox.baseVal;
          const round = n => Math.round(n * 100) / 100;
          const result = {
            viewBox: [viewBox.x, viewBox.y, viewBox.width, viewBox.height],
            displayed: [round(box.width), round(box.height)],
            scale: round(box.width / viewBox.width * 10000) / 10000,
          };
          if (engine === 'mermaid13' && selectors.nodes) {
            result.nodes = Object.fromEntries(selectors.nodes.map(id => {
              const el = Array.from(svg.querySelectorAll('g.node')).find(node => node.getAttribute('data-id') === id);
              if (!el) throw new Error(`Missing node ${id}`);
              const matrix = el.transform.baseVal.consolidate()?.matrix;
              if (!matrix) throw new Error(`Missing node transform ${id}`);
              return [id, [round(matrix.e), round(matrix.f)]];
            }));
          }
          if (engine === 'mermaid13' && selectors.tasks) {
            result.tasks = Object.fromEntries(selectors.tasks.map(id => {
              const el = Array.from(svg.querySelectorAll('rect.task')).find(task => task.getAttribute('data-id') === id);
              if (!el) throw new Error(`Missing task ${id}`);
              return [id, ['x', 'y', 'width', 'height'].map(key => Number(el.getAttribute(key)))];
            }));
          }
          if (engine.startsWith('diagramma') && selectors.labels) {
            result.labels = Object.fromEntries(selectors.labels.map(label => {
              const el = Array.from(svg.querySelectorAll('text')).find(text => text.textContent === label);
              if (!el) throw new Error(`Missing label ${label}`);
              return [label, [Number(el.getAttribute('x')), Number(el.getAttribute('y'))]];
            }));
          }
          return result;
        }, { engine, selectors });
        if (engine.startsWith('diagramma') && selectors.tasks)
          measured.tasks = await page.evaluate(measureTaskRectangles, selectors.tasks);
        const image = await page.screenshot({ type: 'png' });
        await writeFile(path.join(output, `${name}.${width}.${engine}.png`), image);
        measurements[engine] = { ...measured, image: Buffer.from(image).toString('base64') };
      }
      const adaptiveHash = createHash('sha256').update(adaptive).digest('hex');
      results.push({ name, width, mermaid13Sha256: mermaidHash, diagrammaBaselineSha256: hash, diagrammaAdaptiveSha256: adaptiveHash,
        mermaid13: measurements.mermaid13, diagrammaBaseline: measurements['diagramma-baseline'], diagrammaAdaptive: measurements['diagramma-adaptive'] });
      await persistMeasurements(output, results);
      console.log(`${name} ${width}px: v13 ${JSON.stringify(measurements.mermaid13.viewBox)} ${JSON.stringify(measurements.mermaid13.nodes ?? measurements.mermaid13.tasks)}; Diagramma baseline ${JSON.stringify(measurements['diagramma-baseline'].viewBox)}, adaptive ${JSON.stringify(measurements['diagramma-adaptive'].viewBox)} (${adaptiveHash === hash ? 'identical' : 'different'} SVG)`);
    }
  }
  for (const name of ['flowchart', 'class', 'usecase']) {
    const rows = results.filter(row => row.name === name);
    const [a, b] = cases[name].nodes;
    const delta = row => [Math.abs(row.mermaid13.nodes[b][0] - row.mermaid13.nodes[a][0]), Math.abs(row.mermaid13.nodes[b][1] - row.mermaid13.nodes[a][1])];
    const narrow = delta(rows[0]), wide = delta(rows[2]);
    if (!(narrow[1] > narrow[0] && wide[0] > wide[1])) throw new Error(`${name}: expected direction change not observed`);
  }
  for (const name of ['class', 'usecase']) {
    const rows = results.filter(row => row.name === name);
    const [a, b] = cases[name].labels;
    const delta = row => [Math.abs(row.diagrammaAdaptive.labels[b][0] - row.diagrammaAdaptive.labels[a][0]),
      Math.abs(row.diagrammaAdaptive.labels[b][1] - row.diagrammaAdaptive.labels[a][1])];
    const narrow = delta(rows[0]), wide = delta(rows[2]);
    if (!(narrow[1] > narrow[0] && wide[0] > wide[1]))
      throw new Error(`Diagramma ${name}: expected adaptive direction change from narrow to wide`);
  }
  const gantt = results.filter(row => row.name === 'gantt');
  validateGantt(gantt);
  const flow = results.find(row => row.name === 'flowchart' && row.width === widths[0]);
  const delta = metrics => [metrics.labels.Validate[0] - metrics.labels.Start[0], metrics.labels.Validate[1] - metrics.labels.Start[1]];
  const baseline = delta(flow.diagrammaBaseline), adaptive = delta(flow.diagrammaAdaptive);
  if (!(baseline[0] > Math.abs(baseline[1]) && adaptive[1] > Math.abs(adaptive[0]))) throw new Error('Diagramma flowchart did not turn at the narrow width');
  // Hashes describe output changes for inspection; SVG byte equality is not
  // a completion gate. A layout may adapt its appearance to remain readable.

  const escape = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
  const sections = [];
  for (const name of Object.keys(cases)) {
    const source = await readFile(path.join(fixtures, `${name}.mmd`), 'utf8');
    const rows = results.filter(row => row.name === name);
    const entries = rows.map(row => `<section><h3>${row.width}px container</h3><p>Diagramma adaptive SVG ${row.diagrammaAdaptiveSha256 === row.diagrammaBaselineSha256 ? 'matches' : 'differs from'} baseline.</p><div class="pair">${[['mermaid13', 'mermaid13', 'Mermaid '+references.versions.v13], ['diagrammaBaseline', 'diagramma-baseline', 'Diagramma baseline'], ['diagrammaAdaptive', 'diagramma-adaptive', 'Diagramma available width']].map(([key, suffix, title]) => {
      if (row[key]?.error) return `<figure><figcaption>${title}</figcaption><pre>${escape(row[key].error)}</pre></figure>`;
      const { image, ...metrics } = row[key];
      const svgName = key.startsWith('mermaid') ? `${name}.${row.width}.${key}.svg` : key === 'diagrammaBaseline' ? `${name}.svg` : `width-${row.width}/${name}.svg`;
      return `<figure><figcaption>${title} — <a href="${name}.${row.width}.${suffix}.png">PNG</a> | <a href="${svgName}">SVG</a></figcaption><img src="data:image/png;base64,${image}" alt="${name} ${title} at ${row.width}px"><pre>${escape(JSON.stringify(metrics, null, 2))}</pre></figure>`;
    }).join('')}</div></section>`).join('');
    sections.push(`<h2>${name}</h2><details><summary>Source</summary><pre>${escape(source)}</pre></details>${entries}`);
  }
  const html = `<!doctype html><html><head><meta charset="utf-8"><title>Width sweep</title><style>body{font:16px system-ui;margin:2rem}section{border-top:1px solid #ccc}.pair{display:flex;gap:1rem}figure{flex:1;min-width:0;margin:0}img{width:100%;border:1px solid #ddd}pre{white-space:pre-wrap}</style></head><body><h1>Mermaid ${references.versions.v13} and Diagramma: width sweep</h1><p>Version checked ${references.checkedAt}: Mermaid ${references.versions.v13}, the latest stable v13. Mermaid receives availableWidth in pixels at render time. Diagramma baseline is arranged without Width; its adaptive render receives the same budget as Mermaid. All SVGs are displayed at the container width, including upscaling; displayed dimensions and scale are browser output scaling, not layout coordinates. The SVG viewBox and node/task geometry are intrinsic layout evidence. Node coordinates are SVG group translation origins (centers for flowchart/usecase, not necessarily class). Screenshots are 480px tall and may clip taller drawings. The report scales images to fit its own columns; open PNGs for actual captured sizes.</p>${sections.join('')}</body></html>`;
  await writeFile(path.join(output, 'index.html'), html);
  const data = results.map(({ mermaid13, diagrammaBaseline, diagrammaAdaptive, ...row }) => {
    const { image: _mermaidImage, ...mermaidMetrics } = mermaid13;
    const { image: _baselineImage, ...baselineMetrics } = diagrammaBaseline;
    const { image: _adaptiveImage, ...adaptiveMetrics } = diagrammaAdaptive;
    return { ...row, mermaid13: mermaidMetrics, diagrammaBaseline: baselineMetrics, diagrammaAdaptive: adaptiveMetrics };
  });
  await writeFile(path.join(output, 'measurements.json'), JSON.stringify(data, null, 2));
  await page.goto(pathToFileURL(path.join(output, 'index.html')).href, { waitUntil: 'load' });
  const previews = await page.evaluate(() => Array.from(document.querySelectorAll('img'), img => img.complete && img.naturalWidth > 0));
  if (previews.length !== results.length * 3 || previews.some(loaded => !loaded)) throw new Error('Width report has missing previews');
  console.log(`Width report: ${path.join(output, 'index.html')}`);
} catch (error) {
  await persistMeasurements(output, results);
  await writeFile(path.join(output, 'failure.json'), JSON.stringify({ error: String(error), completedCases: results.length }, null, 2));
  console.error(`Width sweep failed; evidence: ${output}`);
  throw error;
} finally {
  await browser?.close();
}
