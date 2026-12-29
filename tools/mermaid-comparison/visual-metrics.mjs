// Pure helpers of visual-review.mjs: corpus extraction from upstream e2e specs, the first-pass metrics of a
// Mermaid 13 / Diagramma pair and the worst-first ranking. Kept free of browsers and files so they can be tested alone.
import pixelmatch from 'pixelmatch';

/**
 * Static template literals of a JavaScript/TypeScript source: the text between backticks, unescaped. Literals with a
 * `${...}` substitution are generated per test and are counted, not returned. Backticks inside comments and quoted
 * strings are skipped.
 */
export function templateLiterals(code) {
  const found = [];
  let dynamic = 0;
  for (let index = 0; index < code.length; index++) {
    const char = code[index];
    if (char === '/' && code[index + 1] === '/') { index = code.indexOf('\n', index); if (index < 0) break; continue; }
    if (char === '/' && code[index + 1] === '*') { index = code.indexOf('*/', index + 2); if (index < 0) break; index++; continue; }
    if (char === '"' || char === "'") {
      for (index++; index < code.length && code[index] !== char && code[index] !== '\n'; index++) if (code[index] === '\\') index++;
      continue;
    }
    if (char !== '`') continue;
    let text = '', substituted = false, depth = 0;
    for (index++; index < code.length; index++) {
      const c = code[index];
      if (depth) { if (c === '{') depth++; else if (c === '}') depth--; continue; }
      if (c === '\\') {
        const next = code[++index];
        text += next === 'n' ? '\n' : next === 't' ? '\t' : next;
        continue;
      }
      if (c === '$' && code[index + 1] === '{') { substituted = true; depth = 1; index++; continue; }
      if (c === '`') break;
      text += c;
    }
    if (substituted) dynamic++;
    else found.push(text);
  }
  return { literals: found, dynamic };
}

const entities = { lt: '<', gt: '>', amp: '&', quot: '"', apos: "'", nbsp: '\u00a0' };

/**
 * The text an upstream e2e fixture stands for: the e2e runner entity-decodes it before rendering (packages/dev
 * host-text.ts), so `&lt;&lt;interface&gt;&gt;` means `<<interface>>`. Unknown names stay as written.
 */
export const hostText = source => source.replace(/&(#x[\da-f]+|#\d+|[a-z]+);/gi, (whole, ref) => {
  if (ref.startsWith('#')) {
    const code = ref[1] === 'x' || ref[1] === 'X' ? parseInt(ref.slice(2), 16) : Number(ref.slice(1));
    return code > 0 && code <= 0x10ffff ? String.fromCodePoint(code) : whole;
  }
  return entities[ref.toLowerCase()] ?? whole;
});

/** Lowercased letter/digit words of rendered texts; markup and punctuation do not count. */
export function words(texts) {
  const out = [];
  for (const text of texts) for (const word of String(text).normalize('NFKC').toLowerCase().matchAll(/[\p{L}\p{N}]+/gu)) out.push(word[0]);
  return out;
}

/**
 * The texts a drawing shows, each once: a stroked copy of a text (a halo behind an outlined label, as Mermaid's
 * `sankey-label-bg`) is dropped where the same text is also drawn unstroked. Entries are strings or `{ text, stroked }`.
 */
export function withoutHalos(entries) {
  const plain = new Map();
  for (const entry of entries) if (typeof entry === 'string' || !entry.stroked) plain.set(textOf(entry), (plain.get(textOf(entry)) ?? 0) + 1);
  const out = [];
  for (const entry of entries) {
    if (typeof entry === 'string' || !entry.stroked) { out.push(textOf(entry)); continue; }
    const left = plain.get(entry.text) ?? 0;
    if (left) plain.set(entry.text, left - 1);
    else out.push(entry.text);
  }
  return out;
}
const textOf = entry => typeof entry === 'string' ? entry : entry.text;

/**
 * Diagramma's packet legend: a field too narrow for its label shows a key (`G`) and the legend `G: 106-106 URG` names
 * it. For the word count the legend is its label alone and the key is not a word of its own.
 */
export function foldLegend(texts) {
  const legend = /^\s*([A-Z]{1,2}): \d+(?:-\d+)? (.+)$/s, keys = new Set();
  for (const text of texts) { const match = legend.exec(text); if (match) keys.add(match[1]); }
  if (!keys.size) return texts;
  return texts.flatMap(text => {
    const match = legend.exec(text);
    if (match) return [match[2]];
    return keys.has(text.trim()) ? [] : [text];
  });
}

/**
 * Which of Mermaid's words Diagramma draws, as multisets: `recall` is the share of Mermaid's words Diagramma draws,
 * `precision` the share of Diagramma's words Mermaid draws. Wrapping and line breaks do not matter.
 */
export function textPresence(mermaidTexts, diagrammaTexts) {
  const expected = words(mermaidTexts), actual = words(diagrammaTexts), pool = new Map();
  for (const word of actual) pool.set(word, (pool.get(word) ?? 0) + 1);
  const missing = [];
  for (const word of expected) {
    const left = pool.get(word) ?? 0;
    if (left) pool.set(word, left - 1);
    else missing.push(word);
  }
  const extra = [...pool].flatMap(([word, count]) => Array(count).fill(word));
  return {
    expected: expected.length, actual: actual.length, missing, extra,
    recall: expected.length ? 1 - missing.length / expected.length : 1,
    precision: actual.length ? 1 - extra.length / actual.length : 1,
  };
}

/** |ln| of the ratio of two width/height aspects: 0 when the boxes have the same shape, ln 2 when one is twice as wide. */
export function aspectDelta(first, second) {
  if (!(first?.width > 0 && first?.height > 0 && second?.width > 0 && second?.height > 0)) return null;
  return Math.abs(Math.log((first.width / first.height) / (second.width / second.height)));
}

/**
 * Mermaid 13's node and edge counts. It marks drawn model elements with `data-ast`: `n:` nodes, `i:` class lollipop
 * interfaces (drawn as nodes) and `e:` edges. Marks that are there are the whole count, so a class note's anchor line,
 * a `g.edge` with no mark, is not an edge. Without them (older renderers, or families with marks of their own) the
 * `g.node` and `g.edge` elements are counted.
 */
export function mermaidCounts({ marks = [], nodeElements = 0, edgeElements = 0 }) {
  const distinct = new Set(marks);
  const count = prefix => [...distinct].filter(mark => mark.startsWith(prefix)).length;
  const nodes = count('n:'), edges = count('e:');
  if (nodes || edges) return { nodes: nodes + (nodes ? count('i:') : 0), edges };
  return { nodes: nodeElements, edges: edgeElements };
}

// Containers and notes that Mermaid 13's own count takes in: kanban columns are `n:` marks, block composites and use
// case notes are `g.node` elements. Elsewhere a group (`s:`) or note is not counted on either side.
const GROUPS_COUNTED = new Set(['block', 'kanban']);
const NOTES_COUNTED = new Set(['usecase']);

/**
 * Diagramma's node and edge counts from its scene parts, counted as Mermaid's are for the same family. A node part
 * that belongs to another (`From`, a detail field such as a kanban ticket link) is not a node of its own.
 */
export function sceneCounts(parts, type) {
  let nodes = 0, edges = 0;
  for (const part of parts) {
    if (part.Kind === 'Edge') edges++;
    else if (part.Kind === 'Node' ? !(part.From >= 0) : part.Kind === 'Group' ? GROUPS_COUNTED.has(type) : part.Kind === 'Note' && NOTES_COUNTED.has(type)) nodes++;
  }
  return { nodes, edges };
}

/** Relative difference of two counts, 0 when equal, null when the reference has nothing to count. */
export function countDelta(expected, actual) {
  if (!(expected > 0) || actual == null) return null;
  return Math.abs(expected - actual) / Math.max(expected, actual);
}

/**
 * RGBA image area-averaged into a width × height box (stretched, not fitted: the aspect is measured on its own),
 * composited on `page` (white unless given).
 */
export function resample({ data, width, height }, boxWidth, boxHeight, page = [255, 255, 255]) {
  const out = new Uint8Array(boxWidth * boxHeight * 4), sx = width / boxWidth, sy = height / boxHeight;
  for (let y = 0; y < boxHeight; y++) {
    const y0 = y * sy, y1 = y0 + sy;
    for (let x = 0; x < boxWidth; x++) {
      const x0 = x * sx, x1 = x0 + sx;
      let r = 0, g = 0, b = 0, area = 0;
      for (let yy = Math.floor(y0); yy < Math.min(height, Math.ceil(y1)); yy++) {
        const wy = Math.min(y1, yy + 1) - Math.max(y0, yy);
        for (let xx = Math.floor(x0); xx < Math.min(width, Math.ceil(x1)); xx++) {
          const w = wy * (Math.min(x1, xx + 1) - Math.max(x0, xx)), i = (yy * width + xx) * 4, alpha = data[i + 3] / 255;
          r += w * (data[i] * alpha + page[0] * (1 - alpha));
          g += w * (data[i + 1] * alpha + page[1] * (1 - alpha));
          b += w * (data[i + 2] * alpha + page[2] * (1 - alpha));
          area += w;
        }
      }
      const o = (y * boxWidth + x) * 4;
      out[o] = Math.round(r / area); out[o + 1] = Math.round(g / area); out[o + 2] = Math.round(b / area); out[o + 3] = 255;
    }
  }
  return out;
}

/** Whether a pixel differs from the page colour (white: anything darker than 240 in some channel). */
const ink = (data, i, page) =>
  Math.max(Math.abs(data[i] - page[0]), Math.abs(data[i + 1] - page[1]), Math.abs(data[i + 2] - page[2])) > 15;

/**
 * The page colour an image paints itself: the opaque colour of at least three of its four corners, else white.
 * Diagramma paints the page of a dark or base theme; Mermaid's SVG leaves it transparent, so its picture is laid on
 * Diagramma's page to compare.
 */
export function pageColour({ data, width, height }) {
  const corners = [0, width - 1, (height - 1) * width, height * width - 1].map(p => p * 4);
  for (const i of corners) {
    if (data[i + 3] !== 255) continue;
    const same = corners.filter(j => data[j + 3] === 255 && data[j] === data[i] && data[j + 1] === data[i + 1] && data[j + 2] === data[i + 2]);
    if (same.length >= 3) return [data[i], data[i + 1], data[i + 2]];
  }
  return [255, 255, 255];
}

/**
 * Perceptual distance of two images: both are stretched into the same box, on the second image's page colour, and
 * compared with pixelmatch; the share of pixels drawn by either image that pixelmatch calls different. 0 is the same
 * picture, 1 nothing in common.
 */
export function perceptualDistance(first, second, box = 160) {
  const page = pageColour(second);
  const a = resample(first, box, box, page), b = resample(second, box, box, page);
  let drawn = 0;
  for (let i = 0; i < a.length; i += 4) if (ink(a, i, page) || ink(b, i, page)) drawn++;
  if (!drawn) return 0;
  const different = pixelmatch(a, b, null, box, box, { threshold: 0.2, includeAA: false });
  return Math.min(1, different / drawn);
}

/** Statuses of a pair and the badness a status alone gives (above every metric score). */
export const statusBadness = { 'diagramma-crashed': 3, 'diagramma-failed': 2.5, 'raster-failed': 2, ok: 0 };

/**
 * One number per pair, higher is worse: a failed status ranks above any drawn pair; otherwise a weighted sum in
 * [0, 1] of missing text (most weight: meaning), extra text, shape, node/edge counts and perceptual distance.
 */
export function badness({ status = 'ok', text, aspect, nodes, edges, distance }) {
  if (status !== 'ok') return statusBadness[status] ?? 2;
  const parts = [
    [0.35, text ? 1 - text.recall : null],
    [0.1, text ? 1 - text.precision : null],
    [0.15, aspect == null ? null : Math.min(1, aspect / Math.log(3))],
    [0.1, nodes],
    [0.05, edges],
    [0.25, distance],
  ].filter(([, value]) => value != null);
  const weight = parts.reduce((sum, [w]) => sum + w, 0);
  return weight ? parts.reduce((sum, [w, value]) => sum + w * value, 0) / weight : 0;
}

/**
 * Whether a pair needs a person to look at it: Diagramma failed, Mermaid draws words Diagramma does not (text recall
 * below 1), or the node or edge counts differ (`countDelta` above 0). visual-reviewed.json records the flagged pairs
 * looked at.
 */
export function flagged({ status = 'ok', text, nodes, edges }) {
  if (status !== 'ok') return true;
  return (text != null && text.recall < 1) || nodes > 0 || edges > 0;
}

/** Pairs grouped by diagram type, each group worst first (ties by id, so the order is stable). */
export function rank(pairs) {
  const groups = {};
  for (const pair of pairs) (groups[pair.type] ??= []).push(pair);
  for (const list of Object.values(groups)) list.sort((a, b) => b.badness - a.badness || (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));
  return Object.fromEntries(Object.entries(groups).sort(([a], [b]) => a.localeCompare(b)));
}

/**
 * How an engine drew its edges: `edges`, each a list of polylines (flat [x, y, x, y, …] arrays, an edge split by its
 * label being several), in one coordinate space. Returns the edge count, `crossings` (points where two different edges
 * cross, not counting where they touch near either's ends, where edges meet at a node or part at a label, nor where
 * they run along each other as a merged trunk does) and `straight` (edges whose every point lies within `tolerance` of
 * the line between its first and last point). `pairs` lists the crossing edges' indexes.
 */
export function edgeRoutes(edges, tolerance = 1, endReach = 4) {
  const lines = edges.map(edge => edge.filter(line => line.length >= 4));
  const ends = lines.map(edge => edge.flatMap(line => [[line[0], line[1]], [line.at(-2), line.at(-1)]]));
  const boxes = lines.map(edge => {
    let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
    for (const line of edge) for (let i = 0; i < line.length; i += 2) {
      x0 = Math.min(x0, line[i]); x1 = Math.max(x1, line[i]); y0 = Math.min(y0, line[i + 1]); y1 = Math.max(y1, line[i + 1]);
    }
    return [x0, y0, x1, y1];
  });
  // Two edges that run along each other near (x, y): where a trunk they share forks, they touch but do not cross.
  const sharedRun = (first, second, x, y) => {
    const near = (line, i) => segmentDistance(x, y, line[i], line[i + 1], line[i + 2], line[i + 3]) <= endReach;
    for (const p of first) for (let i = 0; i + 3 < p.length; i += 2) {
      if (!near(p, i)) continue;
      for (const q of second) for (let j = 0; j + 3 < q.length; j += 2)
        if (near(q, j) && collinear(p, i, q, j)) return true;
    }
    return false;
  };
  const nearEnd = (edge, x, y) => ends[edge].some(([ex, ey]) => Math.hypot(x - ex, y - ey) <= endReach);
  let crossings = 0;
  const pairs = [];
  for (let a = 0; a < lines.length; a++) {
    for (let b = a + 1; b < lines.length; b++) {
      const [ax0, ay0, ax1, ay1] = boxes[a], [bx0, by0, bx1, by1] = boxes[b];
      if (ax0 > bx1 || bx0 > ax1 || ay0 > by1 || by0 > ay1) continue;
      const found = [];
      for (const p of lines[a]) for (let i = 0; i + 3 < p.length; i += 2) {
        const px = p[i], py = p[i + 1], rx = p[i + 2] - px, ry = p[i + 3] - py;
        for (const q of lines[b]) for (let j = 0; j + 3 < q.length; j += 2) {
          const qx = q[j], qy = q[j + 1], sx = q[j + 2] - qx, sy = q[j + 3] - qy;
          const denominator = rx * sy - ry * sx;
          // Parallel or nearly so: lines running along each other (a merged trunk) do not cross.
          if (Math.abs(denominator) < 1e-9 * Math.max(1, Math.hypot(rx, ry) * Math.hypot(sx, sy))) continue;
          const t = ((qx - px) * sy - (qy - py) * sx) / denominator, u = ((qx - px) * ry - (qy - py) * rx) / denominator;
          if (t < 0 || t > 1 || u < 0 || u > 1) continue;
          const x = px + t * rx, y = py + t * ry;
          if (nearEnd(a, x, y) || nearEnd(b, x, y) || sharedRun(lines[a], lines[b], x, y)) continue;
          // A crossing at a joint of either polyline is found by two segment pairs: count it once.
          if (found.some(([fx, fy]) => Math.hypot(fx - x, fy - y) <= endReach)) continue;
          found.push([x, y]);
        }
      }
      if (found.length) { crossings += found.length; pairs.push([a, b]); }
    }
  }
  let straight = 0;
  for (const edge of lines) {
    if (!edge.length) continue;
    const first = edge[0], last = edge.at(-1);
    const x0 = first[0], y0 = first[1], dx = last.at(-2) - x0, dy = last.at(-1) - y0, length = Math.hypot(dx, dy);
    if (!length) continue;
    let ok = true;
    for (const line of edge) for (let i = 0; i < line.length && ok; i += 2)
      ok = Math.abs((line[i] - x0) * dy - (line[i + 1] - y0) * dx) / length <= tolerance;
    if (ok) straight++;
  }
  return { edges: lines.length, crossings, straight, pairs };
}

function segmentDistance(x, y, x0, y0, x1, y1) {
  const dx = x1 - x0, dy = y1 - y0, length = dx * dx + dy * dy;
  const t = length ? Math.max(0, Math.min(1, ((x - x0) * dx + (y - y0) * dy) / length)) : 0;
  return Math.hypot(x - x0 - t * dx, y - y0 - t * dy);
}

/** Whether two segments lie on one line (within half a pixel) and overlap. */
function collinear(p, i, q, j) {
  const [ax, ay, bx, by] = [p[i], p[i + 1], p[i + 2], p[i + 3]], [cx, cy, dx, dy] = [q[j], q[j + 1], q[j + 2], q[j + 3]];
  const length = Math.hypot(bx - ax, by - ay);
  if (!length || !Math.hypot(dx - cx, dy - cy)) return false;
  const off = (x, y) => Math.abs((x - ax) * (by - ay) - (y - ay) * (bx - ax)) / length;
  if (off(cx, cy) > 0.5 || off(dx, dy) > 0.5) return false;
  const along = (x, y) => ((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / length;
  const c = along(cx, cy), d = along(dx, dy);
  return Math.max(c, d) > 0.5 && Math.min(c, d) < length - 0.5;
}
