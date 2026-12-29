// Where a text drawing puts the labels of its edges and messages, read from the cells. text-meaning.mjs runs it over the corpus: the
// letters, heads and lines alone pass a label twelve rows from its line, or one written over a lifeline.
// A label is misplaced when it is
//   - away: more than two blank cells from its own line (`away 5`);
//   - over: written over something else: a line, a lifeline or a box's side that goes on past it (`over 1`, how many), or
//     over the end or corner of one;
//   - beside another label with nothing between, so that two read as one (`touching`).
// Both drawings are read the same way. Whose a line is, only our scene says: in Mermaid 13's a label is measured to the nearest
// line, and the one line it stands on is taken for its own. A label is found by its letters, which are the same on both sides.
import { arms, cellsOf, DOWN, LEFT, markOf, pathOf, RIGHT, UP } from './text-marks.mjs';

/** The most blank cells between a label and its line. */
export const NEAR = 2;

/** The types whose links carry labels on the lines a text drawing draws; an architecture's are numbered there, and listed below it. */
export const labelled = new Set(['agentflow', 'architecture', 'block', 'c4', 'class', 'er', 'flowchart', 'json', 'requirement', 'sequence', 'state', 'usecase', 'zenuml']);
const timelines = new Set(['sequence', 'zenuml']);

const alnum = /[\p{L}\p{N}]/gu;
/** What a label is found by: its letters and digits, or without any, what it writes. */
const keyOf = text => text.match(alnum)?.join('') || text.replace(/\s/g, '');

/** One drawing's cells: what stands at each, whether it is a label's, and the labels' runs along each row. */
function gridOf(rows, isLabel, runs) {
  return { rows, at: (x, y) => rows[y]?.[x] ?? ' ', isLabel, runs };
}

/** Mermaid 13's drawing, from who owns each cell (`mermaidGrid`). */
export function mermaidPlaces({ rows, at, role, rects }) {
  const runs = [];
  rows.forEach((row, y) => {
    for (let x = 0; x < row.length; x++) {
      if (role(x, y) !== 'L' || at(x, y) === ' ') continue;
      let end = x;
      while (role(end + 1, y) === 'L') end++;
      let right = end;
      while (at(right, y) === ' ') right--;
      runs.push({ x, y, right, text: row.slice(x, right + 1).join('') });
      x = end;
    }
  });
  return { ...gridOf(rows, (x, y) => role(x, y) === 'L', runs), rects, connector: (x, y) => role(x, y) === 'c' };
}

/** Our drawing, from the cells of its scene's labels and shapes. A mark at a line's end is a label of the scene, not of the diagram. */
export function diagrammaPlaces(text, { shapes, labels }) {
  const rows = cellsOf(text), cells = new Set(), runs = [];
  for (const [column, y, label] of labels) {
    const value = label.trim();
    if (!value || markOf(value) !== undefined || value === 'o' || value === '◉') continue;
    const x = column + label.length - label.trimStart().length, right = x + cellsOf(value)[0].length - 1;
    for (let i = x; i <= right; i++) cells.add(y * 4096 + i);
    runs.push({ x, y, right, text: value });
  }
  const rects = shapes.map(([x, y, width, height, kind]) => ({ x, y, right: x + width - 1, bottom: y + height - 1, frame: kind === 'Cluster' }));
  // A box with a diagram of its own inside is a frame too.
  for (const rect of rects) rect.frame ||= rects.some(other => other !== rect && other.x > rect.x && other.right < rect.right && other.y > rect.y && other.bottom < rect.bottom);
  return { ...gridOf(rows, (x, y) => cells.has(y * 4096 + x), runs), rects };
}

/** Every place `label` is written, the runs of its rows one under the other: outside a node's box, or anywhere in a `timeline`, whose boxes are sections too. */
function writings(grid, label, timeline) {
  const key = keyOf(label), found = [];
  const below = (run, rest, taken) => {
    // A last row without a letter or digit (`+-!`) belongs to the label too, when the label ends in it.
    if (!rest) {
      const marks = grid.runs.find(next => next.y === run.y + 1 && next.x <= run.right + 1 && next.right >= run.x - 1 && !next.text.match(alnum)
        && label.replace(/\s/g, '').endsWith(next.text.replace(/\s/g, '')));
      return marks ? [...taken, marks] : taken;
    }
    for (const next of grid.runs) {
      if (next.y !== run.y + 1 || next.x > run.right + 1 || next.right < run.x - 1) continue;
      const part = keyOf(next.text);
      if (!part || !rest.startsWith(part)) continue;
      const whole = below(next, rest.slice(part.length), [...taken, next]);
      if (whole) return whole;
    }
    return undefined;
  };
  for (const run of grid.runs) {
    const part = keyOf(run.text);
    if (!part || !key.startsWith(part)) continue;
    if (!timeline && grid.rects.some(rect => !rect.frame && run.x > rect.x && run.right < rect.right && run.y > rect.y && run.y < rect.bottom)) continue;
    const whole = below(run, key.slice(part.length), [run]);
    if (whole) found.push(whole);
  }
  return found;
}

/** The blank cells between a label's rows and a cell. */
const gapTo = (block, x, y) => Math.min(...block.map(run => Math.max(run.x - x, x - run.right, Math.abs(run.y - y)) - 1));

/**
 * How many lines a label is written over, but for those of `own`: one that goes on past it counts once, and so does an end or a corner
 * under it. A blank may stand between the label and a line across.
 */
function covered(grid, block, own) {
  const open = (x, y, arm) => !grid.isLabel(x, y) && ((arms.get(grid.at(x, y)) ?? 0) & arm) !== 0 && !own(x, y);
  const columns = new Map();
  for (const run of block) for (let x = run.x; x <= run.right; x++) columns.set(x, [Math.min(columns.get(x)?.[0] ?? run.y, run.y), run.y]);
  let count = 0;
  for (const [x, [top, bottom]] of columns) if (open(x, top - 1, DOWN) || open(x, bottom + 1, UP)) count++;
  for (const { x, y, right } of block) {
    const beside = (at, step) => grid.at(at, y) === ' ' ? at + step : at;
    if (open(beside(x - 1, -1), y, RIGHT) || open(beside(right + 1, 1), y, LEFT)) count++;
  }
  return count;
}

/** Whether another label stands right beside a label or in the row over or under it, with nothing between. */
const touches = (grid, block, skip) => block.some(run => grid.runs.some(other => !block.includes(other) && !skip(other)
  && (other.y === run.y ? other.x === run.right + 1 || other.right === run.x - 1 : Math.abs(other.y - run.y) === 1 && other.x <= run.right && other.right >= run.x)));

const inNode = (grid, run) => grid.rects.some(rect => !rect.frame && run.x >= rect.x && run.right <= rect.right && run.y >= rect.y && run.y <= rect.bottom);
/** What is wrong with where one label stands: `away 5`, `over 2`, `touching`, or '' when nothing is. */
const faultOf = (away, over, touching) => [away > NEAR && `away ${away}`, over > 0 && `over ${over}`, touching && 'touching'].filter(Boolean).join(', ');

/** Our labels: each link's writing nearest to its line, each writing one link's. */
export function diagrammaFaults(module, text, marks) {
  const grid = diagrammaPlaces(text, marks), pairs = [], faults = [], links = marks.links.filter(link => link.label && link.points.length);
  const paths = links.map(({ points }) => pathOf(points));
  links.forEach((link, i) => {
    for (const block of writings(grid, link.label, timelines.has(module))) pairs.push({ i, block, away: Math.min(...paths[i].map(([x, y]) => gapTo(block, x, y))) });
  });
  const taken = new Set(), placed = new Map();
  for (const pair of pairs.sort((a, b) => a.away - b.away)) {
    if (placed.has(pair.i) || pair.block.some(run => taken.has(run))) continue;
    placed.set(pair.i, pair);
    for (const run of pair.block) taken.add(run);
  }
  let read = 0;
  links.forEach((link, i) => {
    const pair = placed.get(i);
    if (!pair) return;
    read++;
    const own = new Set(paths[i].map(([x, y]) => y * 4096 + x));
    const fault = faultOf(pair.away, covered(grid, pair.block, (x, y) => own.has(y * 4096 + x)), touches(grid, pair.block, run => inNode(grid, run)));
    if (fault) faults.push(`${link.label.replace(/\s+/g, ' ')}: ${fault}`);
  });
  return { read, faults: faults.sort() };
}

/** Mermaid 13's: `labels` are the texts of the links, as our scene names them. */
export function mermaidFaults(module, mermaid, labels) {
  const grid = mermaidPlaces(mermaid), faults = [], lines = [], timeline = timelines.has(module);
  grid.rows.forEach((row, y) => row.forEach((glyph, x) => {
    const arm = arms.get(glyph) ?? 0;
    if (grid.connector(x, y) && (!timeline || arm && !(arm & (UP | DOWN)))) lines.push([x, y]);
  }));
  let read = 0;
  for (const [key, same] of Map.groupBy(labels, keyOf)) {
    const found = writings(grid, key, timeline).map(block => ({ block, away: Math.min(...lines.map(([x, y]) => gapTo(block, x, y))) }));
    for (const { block, away } of found.sort((a, b) => a.away - b.away).slice(0, same.length)) {
      read++;
      const over = covered(grid, block, () => false);
      const fault = faultOf(away, timeline ? over : Math.max(0, over - 1), touches(grid, block, run => inNode(grid, run)));
      if (fault) faults.push(`${same[0].replace(/\s+/g, ' ')}: ${fault}`);
    }
  }
  return { read, faults: faults.sort() };
}

/** The labels that do not stand in the same cells in our ASCII drawing, whose wider marks (`|>`, `(+)`) could cover one. */
export function movedInAscii(text, ascii, marks) {
  const rows = cellsOf(ascii);
  return diagrammaPlaces(text, marks).runs.filter(({ x, y, right, text }) => rows[y]?.slice(x, right + 1).join('') !== text).map(run => run.text);
}

/**
 * An architecture drawing's edge labels, `[1] label` in a list below it, with their numbers on the lines: a number that is not on a
 * line, with the line going on from it both ways, is misplaced.
 */
export function numberFaults(text) {
  const rows = cellsOf(text), first = rows.findIndex(row => /^\[1\] /.test(row.join(''))), faults = [];
  if (first < 0) return { read: 0, faults };
  const line = (x, y) => y < first && /^v$|[^\p{L}\p{N}\s_]/u.test(rows[y]?.[x] ?? ' ');
  let count = 0;
  for (let y = first; y < rows.length; y++) {
    const number = /^\[(\d+)\] /.exec(rows[y].join(''))?.[1];
    if (!number) continue;
    count++;
    const on = rows.slice(0, first).some((row, at) => row.some((_, x) => row.slice(x, x + number.length).join('') === number
      && (line(x - 1, at) && line(x + number.length, at) || line(x, at - 1) && line(x, at + 1))));
    if (!on) faults.push(`${number}: not on a line`);
  }
  return { read: count, faults };
}

/**
 * One case's labels: how many there are and how many each side's were found, and `faults`, ours and Mermaid 13's (`Aborted: away 4`), or null
 * for a drawing without any. `diagramma` is `{ text, ascii, marks }`, `grid` Mermaid 13's (`mermaidGrid`).
 */
export function comparePlaces(module, grid, diagramma) {
  if (module === 'architecture') {
    const ours = numberFaults(diagramma.text), ascii = numberFaults(diagramma.ascii), theirs = numberFaults(grid.rows.map(row => row.join('')).join('\n'));
    return ours.read || theirs.read ? { labels: ours.read, read: ours.read, mermaidRead: theirs.read, faults: [...ours.faults, ...ascii.faults.map(fault => `${fault} in ASCII`)], mermaid: theirs.faults } : null;
  }
  const { text, ascii, marks } = diagramma, labels = marks.links.filter(link => link.label && link.points.length).map(link => link.label);
  if (!labels.length) return null;
  const ours = diagrammaFaults(module, text, marks), theirs = mermaidFaults(module, grid, labels);
  const moved = movedInAscii(text, ascii, marks).map(label => `${label}: moved in ASCII`);
  return { labels: labels.length, read: ours.read, mermaidRead: theirs.read, faults: [...ours.faults, ...moved], mermaid: theirs.faults };
}
