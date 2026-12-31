// Compares the room the terminal text takes: every corpus, docs and fixture source of the graph types, and a few large graphs, is drawn as text by Mermaid 13
// and by Diagramma at 80 and at 160 columns, and measured without the blank margin round it. Prints per type the drawings compared,
// their columns and rows in all, how many of ours are more than 10 % larger in either, how many more than 1.5 times, the sources only
// one side draws, and the worst drawings.
//   node text-size.mjs [--type a,b] [--worst <count>] [--json <file>]
// The JSON holds both drawings of every source. Set DIAGRAMMA_EXPORTER to a built Diagramma.Exporter.dll to skip the build.
import { execFileSync } from 'node:child_process';
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createMermaid } from 'mermaid13';
import { moduleOf, sources } from './meaning-sources.mjs';
import { withoutIsolates } from './text-meaning.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
export const types = ['flowchart', 'class', 'state', 'er', 'requirement', 'usecase', 'agentflow'];
export const widths = [80, 160];

/** The columns and rows a drawing uses, without the blank rows and columns round it and Mermaid's key of ends below a class diagram. */
export function extent(text) {
  const rows = text.split('\n').map(row => row.trimEnd());
  while (rows.length && !rows.at(-1)) rows.pop();
  while (rows.length && !rows[0]) rows.shift();
  const drawn = rows.filter(Boolean);
  if (!drawn.length) return { columns: 0, rows: 0 };
  const left = Math.min(...drawn.map(row => row.search(/\S/)));
  return { columns: Math.max(...drawn.map(cells)) - left, rows: rows.length };
}

const wide = /\p{Emoji_Presentation}|[\u1100-\u115f\u2e80-\u303e\u3041-\ua4cf\uac00-\ud7a3\uf900-\ufaff\ufe30-\ufe6f\uff00-\uff60\uffe0-\uffe6]/u;
const segments = new Intl.Segmenter('en', { granularity: 'grapheme' });
function cells(row) {
  if (/^[\x20-\x7e\u2500-\u257f]*$/.test(row)) return row.length;
  let width = 0;
  for (const { segment } of segments.segment(row)) width += wide.test(segment) ? 2 : /^[\p{M}\p{Cf}]+$/u.test(segment) ? 0 : 1;
  return width;
}

/** Both write a key of the ends and crossings below a class diagram, after a blank row: it is no part of the drawing. */
export const withoutKey = text => text.replace(/\n\n(?:[^\n]* (?:aggregation \(whole\)|composition \(owner\)|lollipop interface|inheritance|realization|association|dependency|\(\d+,\d+\) [^\n]*)(?:\n|$))+(?:[×x] [^\n]*(?:\n|$))*$/, '');

/** Large graphs no corpus holds, drawn from a fixed sequence of numbers: a star, links back, a chain, and links back inside groups. */
export function large() {
  const cases = [], add = (id, module, lines) => cases.push({ id: `large/${id}`, module, source: lines.join('\n') });
  const link = { flowchart: (a, b, t) => `  ${a} -->${t ? `|${t}|` : ''} ${b}`, state: (a, b, t) => `  ${a} --> ${b}${t ? ` : ${t}` : ''}`,
    class: (a, b, t) => `  ${a} --> ${b}${t ? ` : ${t}` : ''}`, er: (a, b, t) => `  ${a} ||--o{ ${b} : ${t || 'has'}`,
    requirement: (a, b) => `  ${a} - traces -> ${b}`, usecase: (a, b, t) => `  ${a} -->${t ? `|${t}|` : ''} ${b}` };
  const node = { flowchart: n => `  ${n}[Step ${n}]`, state: n => `  ${n}`, class: n => `  class ${n} {\n    +int id\n    +run() bool\n  }`,
    er: n => `  ${n} {\n    int id PK\n    string name\n  }`, requirement: n => `  requirement ${n} {\n    id: ${n}\n    text: must do ${n}\n  }`,
    usecase: n => `  ${n}["Use ${n}"]` };
  const head = { flowchart: 'flowchart TD', state: 'stateDiagram-v2', class: 'classDiagram', er: 'erDiagram', requirement: 'requirementDiagram', usecase: 'usecase' };
  for (const type of Object.keys(link)) {
    const names = count => Array.from({ length: count }, (_, i) => `N${i + 1}`);
    let seed = 7;
    const next = below => (seed = (seed * 48271) % 2147483647) % below;
    const drawn = (id, count, links) => add(`${type}-${id}`, type, [head[type], ...names(count).map(node[type]), ...links]);
    drawn('star', 15, names(15).slice(1).map(n => link[type]('N1', n)));
    drawn('chain', 30, names(30).slice(1).map((n, i) => link[type](`N${i + 1}`, n, i % 3 ? '' : 'next')));
    for (const [id, count, back, labels] of [['back', 10, 8, 0], ['back-labels', 16, 10, 1], ['back-many', 26, 23, 1]]) {
      const links = names(count).slice(1).map((n, i) => link[type](`N${Math.max(1, i + 1 - next(3))}`, n, labels && i % 2 ? `t${i}` : ''));
      for (let i = 0; i < back; i++) {
        const from = 2 + next(count - 1), to = 1 + next(from - 1);
        links.push(link[type](`N${from}`, `N${to}`, labels ? `b${i}` : ''));
      }
      drawn(id, count, links);
      if (type === 'flowchart') add(`${type}-${id}-groups`, type, [head[type], ...names(count).map((n, i) => `  ${i % 6 ? '' : `${i ? 'end\n  ' : ''}subgraph G${i}\n`}${node[type](n)}`), '  end', ...links]);
    }
  }
  return cases;
}

async function run(modules, worst, json) {
  process.env.TZ = 'UTC';
  const mermaid = createMermaid();
  mermaid.initialize({ deterministic: true });
  console.warn = () => {};
  const conformance = path.join(here, '../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json');
  const cases = JSON.parse(await readFile(conformance, 'utf8')).cases.filter(entry => entry.accepted && entry.rendered !== false);
  for (const { cases: more } of Object.values(await sources()))
    for (const entry of more) cases.push({ ...entry, module: entry.module ?? moduleOf(mermaid, entry.source) });
  cases.push(...large());
  const drawings = [];
  for (const { id, module, source } of cases) {
    if (!modules.includes(module)) continue;
    for (const width of widths) {
      let text = null;
      try {
        const call = { format: 'ascii', config: { ascii: { charset: 'unicode', maxWidth: width } } };
        await mermaid.prepare(source, call);
        text = mermaid.renderSync(source, call).text;
      } catch { /* It draws no text for this source. */ }
      if (text !== null) drawings.push({ id: `${width} ${id}`, module, width, source, mermaid: withoutKey(text) });
    }
  }
  const directory = await mkdtemp(path.join(tmpdir(), 'diagramma-text-size-'));
  let ours;
  try {
    const input = path.join(directory, 'in.json'), output = path.join(directory, 'out.json');
    await writeFile(input, JSON.stringify(drawings.map(({ id, source, width }) => ({ id, source, width }))));
    let exporter = process.env.DIAGRAMMA_EXPORTER;
    if (!exporter) {
      execFileSync('dotnet', ['build', path.join(here, 'Exporter/Exporter.csproj'), '-m:4', '--verbosity', 'quiet'], { stdio: 'inherit' });
      exporter = path.join(here, 'Exporter/bin/Debug/net10.0/Diagramma.Exporter.dll');
    }
    execFileSync('dotnet', [exporter, '--text-cases', input, output], { stdio: 'inherit' });
    ours = new Map(JSON.parse(await readFile(output, 'utf8'), withoutIsolates).map(entry => [entry.id, entry.text]));
  } finally { await rm(directory, { recursive: true, force: true }); }
  for (const drawing of drawings) {
    drawing.diagramma = ours.get(drawing.id) ?? null;
    if (drawing.diagramma === null) continue;
    drawing.theirs = extent(drawing.mermaid);
    drawing.ours = extent(withoutKey(drawing.diagramma));
    drawing.ratio = Math.max(drawing.ours.columns / Math.max(1, drawing.theirs.columns), drawing.ours.rows / Math.max(1, drawing.theirs.rows));
  }
  const percent = (a, b) => `${a}/${b} ${a >= b ? '+' : ''}${(100 * (a - b) / Math.max(1, b)).toFixed(1)}%`;
  console.log('type         width compared  columns ours/13          rows ours/13             >10%  >1.5x  refused');
  for (const module of modules) for (const width of widths) {
    const list = drawings.filter(drawing => drawing.module === module && drawing.width === width), drawn = list.filter(drawing => drawing.ours);
    const sum = (side, key) => drawn.reduce((total, drawing) => total + drawing[side][key], 0);
    console.log(`${module.padEnd(12)} ${String(width).padEnd(5)} ${String(drawn.length).padEnd(9)} ${percent(sum('ours', 'columns'), sum('theirs', 'columns')).padEnd(24)} ${
      percent(sum('ours', 'rows'), sum('theirs', 'rows')).padEnd(24)} ${String(drawn.filter(({ ratio }) => ratio > 1.1).length).padEnd(5)} ${
      String(drawn.filter(({ ratio }) => ratio > 1.5).length).padEnd(6)} ${list.length - drawn.length}`);
  }
  for (const module of modules) {
    console.log(`\n${module}: worst`);
    // By the cells it takes over Mermaid's, so that a small drawing a row taller does not lead the list.
    const over = ({ ours: a, theirs: b }) => (a.columns * a.rows) - (b.columns * b.rows);
    for (const drawing of drawings.filter(drawing => drawing.module === module && drawing.ours && drawing.ratio > 1.1).sort((a, b) => over(b) - over(a)).slice(0, worst))
      console.log(`  ${drawing.ours.columns}x${drawing.ours.rows} | ${drawing.theirs.columns}x${drawing.theirs.rows}  ${drawing.id}`);
  }
  if (json) await writeFile(json, JSON.stringify(drawings));
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const option = name => { const at = process.argv.indexOf(name); return at < 0 ? undefined : process.argv[at + 1]; };
  await run(option('--type')?.split(',') ?? types, Number(option('--worst') ?? 10), option('--json'));
}
