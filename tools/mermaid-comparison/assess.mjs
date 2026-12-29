import { readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { PNG } from 'pngjs';
import { comparePixels } from './similarity.mjs';

const output = process.argv[2];
if (!output) throw new Error('Usage: node assess.mjs output\\run-...');
const root = path.resolve(output);
const metadata = JSON.parse(await readFile(path.join(root, 'metadata.json'), 'utf8'));
const threshold = 0.90;
const escape = text => String(text).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const rows = [];
for (const fixture of metadata.fixtures) {
  let metric = null;
  let previewError = null;
  if (fixture.engines.v13 && fixture.engines.diagramma) {
    try {
      const ref = PNG.sync.read(await readFile(path.join(root, `${fixture.name}.mermaid.png`)));
      const actual = PNG.sync.read(await readFile(path.join(root, `${fixture.name}.diagramma.png`)));
      if (ref.width !== actual.width || ref.height !== actual.height) throw new Error(`${fixture.name}: mismatched image dimensions`);
      metric = comparePixels(ref.data, actual.data, ref.width, ref.height);
    } catch (error) {
      if (error.code !== 'ENOENT') throw error;
      previewError = `Missing preview: ${path.basename(error.path)}`;
    }
  }
  const flags = [];
  if (!metric || fixture.error) flags.push('render error');
  if (fixture.triage.possiblyMissingLabels.length) flags.push('possible missing text');
  if (fixture.diagnostics) flags.push('diagnostics');
  if (fixture.triage.blockArrowException) flags.push('known reference arrow exception');
  if (fixture.triage.cynefinTextException) flags.push('reference transition crosses domain text; do not copy');
  rows.push({ name: fixture.name, score: metric?.score ?? null, metric, flags, missingLabels: fixture.triage.possiblyMissingLabels,
    diagnostics: fixture.diagnostics, error: fixture.error ?? previewError, noisyPixelDiff: fixture.triage.noisyPixelDiff.v13 ?? null });
}
rows.sort((a, b) => (a.score ?? -1) - (b.score ?? -1));
const assessment = { threshold, method: 'Bidirectional foreground color matching within 2 pixels; RGB channel tolerance 36; white threshold 245. Score weights each engine foreground pixel equally.', rows };
await writeFile(path.join(root, 'assessment.json'), JSON.stringify(assessment, null, 2));
await writeFile(path.join(root, 'assessment.tsv'), ['fixture\tscore_percent\tstatus\tflags\tnoisy_pixel_diff', ...rows.map(row =>
  [row.name, row.score === null ? '' : (row.score * 100).toFixed(1), row.score === null ? 'unavailable' : row.score < threshold ? 'review' : 'not flagged by score',
    row.flags.join('; '), row.noisyPixelDiff ?? ''].join('\t'))].join('\n') + '\n');
const tr = rows.map(row => `<tr><td>${row.score === null ? escape(row.name) : `<a href="#${encodeURIComponent(row.name)}">${escape(row.name)}</a>`}</td><td>${row.score === null ? 'unavailable' : (row.score * 100).toFixed(1) + '%'}</td><td>${row.score === null ? 'unavailable' : row.score < threshold ? 'review' : 'not flagged by score'}</td><td>${escape([...row.flags, row.error].filter(Boolean).join('; '))}</td><td>${row.noisyPixelDiff ?? ''}</td></tr>`).join('\n');
async function embedded(name, suffix, mime) {
  try {
    const bytes = await readFile(path.join(root, `${name}${suffix}`));
    return `data:${mime};base64,${bytes.toString('base64')}`;
  } catch (error) {
    if (error.code !== 'ENOENT') throw error;
    return null;
  }
}
async function link(name, suffix, mime, title) {
  const data = await embedded(name, suffix, mime);
  return data ? `<a href="${data}" download="${escape(name + suffix)}">${title}</a>` : `${title} unavailable`;
}
const details = (await Promise.all(rows.filter(row => row.score !== null).map(async row => {
  const [reference, actual, source, diff, referenceSvg, actualSvg] = await Promise.all([
    embedded(row.name, '.mermaid.png', 'image/png'), embedded(row.name, '.diagramma.png', 'image/png'),
    link(row.name, '.mmd', 'text/plain', 'Source'), link(row.name, '.diff.png', 'image/png', 'Noisy diff'),
    link(row.name, '.mermaid.svg', 'image/svg+xml', 'Reference SVG'), link(row.name, '.svg', 'image/svg+xml', 'Diagramma SVG'),
  ]);
  return `<details id="${escape(row.name)}"><summary>${escape(row.name)}: ${(row.score * 100).toFixed(1)}%</summary><div class="images"><figure><img src="${reference}" alt="Mermaid reference"><figcaption>Mermaid v13</figcaption></figure><figure><img src="${actual}" alt="Diagramma"><figcaption>Diagramma</figcaption></figure></div><p>${source} | ${diff} | ${referenceSvg} | ${actualSvg}</p></details>`;
}))).join('\n');
await writeFile(path.join(root, 'assessment.html'), `<!doctype html><meta charset="utf-8"><title>Visual triage</title><style>body{font:16px system-ui;margin:2rem}table{border-collapse:collapse}td,th{border:1px solid #bbb;padding:.4rem;text-align:left}tr:nth-child(even){background:#eee}.images{display:flex}figure{width:50%;margin:0}img{width:100%}figcaption{text-align:center}</style><h1>Mermaid v13 visual triage</h1><p>Provisional review threshold: 90%. Scores are foreground color matches within two pixels in independently fitted 960 × 640 images, not semantic parity. Large fills and dark backgrounds can dominate; fonts, layout, antialiasing and viewBox fitting affect results. High scores do not prove correct labels, connections or overlap-free output. Inspect flagged cases and all known defects independently. Block's reference arrow is a known exception.</p><table><thead><tr><th>Fixture</th><th>Score</th><th>Status</th><th>Independent flags</th><th>Noisy raw pixel diff</th></tr></thead><tbody>${tr}</tbody></table>${details}`);
console.log(`Assessment: ${path.join(root, 'assessment.html')} (${rows.filter(row => row.score !== null && row.score < threshold).length}/${rows.length} below 90%)`);
