import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, mkdtemp, readFile, readdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import mermaid from 'mermaid13';
import { openBrowser } from './browser.mjs';
import { compareLabels, compareParts } from './layout-metrics.mjs';
import { inspectSvg } from './svg-inspect.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..', '..');
const fixtures = path.join(root, 'tests', 'Diagramma.Tests', 'Fixtures', 'Comparison');
const outputRoot = path.join(here, 'output');
const exporter = path.join(here, 'Exporter', 'Exporter.csproj');
const dll = path.join(here, 'Exporter', 'bin', 'Debug', 'net10.0', 'Diagramma.Exporter.dll');
const widths = [320, 480, 768, 1200];
const fixtureIndex = process.argv.indexOf('--fixture');
if (fixtureIndex >= 0 && !process.argv[fixtureIndex + 1]) throw new Error('--fixture requires a fixture name.');
const selected = fixtureIndex < 0 ? null : process.argv[fixtureIndex + 1];
if (!process.env.CHROME_PATH) throw new Error('Set CHROME_PATH to a chrome-headless-shell, Chromium or Chrome executable.');
const files = (await readdir(fixtures)).filter(file => file.endsWith('.mmd') && (!selected || file === `${selected}.mmd`)).sort();
if (!files.length) throw new Error('No matching fixtures.');
await mkdir(outputRoot, { recursive: true });
const output = await mkdtemp(path.join(outputRoot, 'layout-'));
execFileSync('dotnet', ['build', exporter, '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
for (const width of widths) {
  try {
    execFileSync('dotnet', [dll, fixtures, path.join(output, String(width)), '--available-width', String(width), '--parts'], { stdio: 'inherit' });
  } catch (error) {
    if (error.status !== 1) throw error;
    console.error(`Exporter reported failures at ${width}px; individual fixtures will be reported below.`);
  }
}
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
const browser = await openBrowser();
const results = [];
const hash = svg => createHash('sha256').update(svg).digest('hex');
try {
  const page = await browser.newPage();
  async function measure(svg, width) {
    await page.setViewport({ width, height: 900, deviceScaleFactor: 1 });
    await page.setContent('<!doctype html><style>html,body{margin:0}svg{display:block;width:100%!important;height:auto!important;max-width:none!important}</style><body></body>');
    await page.evaluate(value => { document.body.innerHTML = value; }, svg);
    await page.evaluate(() => document.fonts.ready);
    return page.evaluate(inspectSvg);
  }
  for (const file of files) {
    const name = path.basename(file, '.mmd');
    const source = await readFile(path.join(fixtures, file), 'utf8');
    for (const width of widths) {
      const row = { name, width };
      try {
        const rendered = await mermaid.render(`layout-${name}`, source, { availableWidth: width });
        const actual = await readFile(path.join(output, String(width), `${name}.svg`), 'utf8');
        row.warnings = rendered.warnings ?? [];
        row.diagnostics = await readFile(path.join(output, String(width), `${name}.diagnostics.txt`), 'utf8');
        row.referenceHash = hash(rendered.svg);
        row.actualHash = hash(actual);
        row.reference = await measure(rendered.svg, width);
        row.actual = await measure(actual, width);
        row.actual.parts = JSON.parse(await readFile(path.join(output, String(width), `${name}.parts.json`), 'utf8'));
        row.comparison = compareLabels(row.reference.labels, row.actual.labels);
        row.partComparison = compareParts(row.reference.parts, row.actual.parts, row.actual.viewBox);
      } catch (error) {
        row.error = String(error);
      }
      results.push(row);
      console.log(`${name} ${width}px: ${row.error ?? (row.comparison.score === null ? 'no unique label matches' : (row.comparison.score * 100).toFixed(1) + '%')}`);
    }
  }
  const escape = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
  const rank = row => {
    if (row.error) return -1;
    const scores = [row.comparison.score, row.partComparison.score].filter(score => score !== null);
    return scores.length ? Math.min(...scores) : -1;
  };
  const ranked = [...results].sort((a, b) => rank(a) - rank(b)
    || a.name.localeCompare(b.name) || a.width - b.width);
  const entries = ranked.map(row => {
    if (row.error) return `<tr><td>${escape(row.name)}</td><td>${row.width}</td><td>unavailable</td><td>unavailable</td><td>${escape(row.error)}</td></tr>`;
    const data = row.comparison;
    const detail = { referenceViewBox: row.reference.viewBox, actualViewBox: row.actual.viewBox,
      referenceDisplayed: row.reference.displayed, actualDisplayed: row.actual.displayed,
      matches: data.matches, unmatched: data.unmatched, ambiguous: data.ambiguous,
      partComparison: row.partComparison,
      referenceStrokeIntersections: row.reference.overlaps, actualStrokeIntersections: row.actual.overlaps,
      actualSceneParts: row.actual.parts,
      warnings: row.warnings, diagnostics: row.diagnostics };
    const parts = row.partComparison;
    return `<tr><td>${escape(row.name)}</td><td>${row.width}</td><td>${data.score === null ? 'unavailable' : (data.score * 100).toFixed(1) + '%'}</td><td>${parts.score === null ? 'unavailable' : (parts.score * 100).toFixed(1) + '%'}</td><td><details><summary>${data.matches.length} unique label matches; ${parts.matches.length} unique part matches; ${data.unmatched.length + parts.unmatched.length} unmatched; ${data.ambiguous.length + parts.ambiguous.length} ambiguous; ${row.actual.overlaps.length} possible Diagramma intersections</summary><pre>${escape(JSON.stringify(detail, null, 2))}</pre></details></td></tr>`;
  });
  await writeFile(path.join(output, 'layout.json'), JSON.stringify({ widths, results }, null, 2));
  const responsive = files.map(file => {
    const name = path.basename(file, '.mmd'), rows = results.filter(row => row.name === name && !row.error);
    const distinct = engine => new Set(rows.map(row => JSON.stringify(row[engine].viewBox))).size;
    return `<tr><td>${escape(name)}</td><td>${rows.length ? distinct('reference') : 'unavailable'}</td><td>${rows.length ? distinct('actual') : 'unavailable'}</td></tr>`;
  });
  await writeFile(path.join(output, 'layout.html'), `<!doctype html><meta charset="utf-8"><title>Layout triage</title><style>body{font:16px system-ui;margin:2rem}table{border-collapse:collapse}td,th{border:1px solid #bbb;padding:.4rem;text-align:left}pre{white-space:pre-wrap}</style><h1>Mermaid v13 multi-width layout triage</h1><p>Widths are passed to both engines before layout. SVG display scaling is separate from intrinsic viewBox geometry. Label and matched part bounds are normalized to each displayed SVG's width and height: [x,y,width,height]; raw scene-part bounds are in Diagramma's intrinsic pixels. Scores average absolute differences across these four normalized coordinates. Labels match by unique exact text; parts match by unique node/group ID where reference groups expose one. Unmatched or repeated items are excluded and reported. Reference group and scene-part bounds may include different decorations. A high score is not compliance and can miss errors, missing content, incorrect connections, aspect ratio and overlaps. Fonts and antialiasing can affect bounds.</p><p>Intersections sample strokes and later-painted fills inside text bounding boxes at one display pixel. They may miss narrow strokes and do not fully account for paint order, opacity, knockout bubbles, clipping or text glyph shapes; they are candidates for inspection, not confirmed unreadable text. Mermaid's Cynefin text overlap and block arrow are intentional reference exceptions.</p><details><summary>Distinct intrinsic viewBox counts across widths (a matching count does not prove identical layouts)</summary><table><thead><tr><th>Fixture</th><th>Mermaid</th><th>Diagramma</th></tr></thead><tbody>${responsive.join('\n')}</tbody></table></details><table><thead><tr><th>Fixture</th><th>Width</th><th>Label geometry score</th><th>Part geometry score</th><th>Diagnostics</th></tr></thead><tbody>${entries.join('\n')}</tbody></table>`);
  console.log(`Layout report: ${path.join(output, 'layout.html')}`);
} finally {
  await browser.close();
}
