// Correctness: every engine's drawing of a source against Mermaid 13's own drawing of it. "Renders" (run.mjs support)
// only says that an SVG came out; this asks whether the SVG says and holds what Mermaid's does.
//   node tools/benchmarks/correctness.mjs [--engines=a,b] [--types=flowchart,er] [--names=a,b]
//   node tools/benchmarks/correctness.mjs --show ENGINE NAME      everything found in one drawing
// Reads results/drawings/<engine>/<source>.svg (written by both support runs) and writes results/correctness.json.
//
// All drawings, Mermaid's and Diagramma's too, open in one headless Chrome, alone in a page 800 px wide, and go through
// the same rules. Nothing here knows an engine's markup but the counters of rule d.
//
// FRAGMENT  a run of visible characters without white space on one line, with the box the browser gives it (as four
//           corners, so turned text stays exact). Text that is hidden, transparent, empty-sized, in a <title>, <desc> or
//           <marker>, or drawn twice in the same place (a halo) is left out or counted once.
// LABEL     one <text> element, or one block of HTML text, of Mermaid's drawing. A legend or table that Mermaid writes as
//           one element is one label per line if its lines stand apart.
// COMPUTED  a label or word made of digits and punctuation alone that is not in the source: an axis tick, a percentage, a
//           date, a message number. Engines may choose other ticks, so these are left out of a and b on both sides. In xychart,
//           radar and gantt, where a tick can happen to equal a value of the source, every label of digits alone is left out.
// a. WHOLE  a label of Mermaid's is whole when fragments of the engine's, joined, spell it (white space and case aside: an engine
//           may set a heading in capitals)
//           and each follows the last: the next in the same text element, or beside it on the line, or at the start of a line
//           just below. Each fragment serves one label. WORDS: the share of the words (letters and digits) of Mermaid's
//           labels found in the drawing; every word of a whole label counts, the rest are looked up among what is left.
// b. ADDED  words of the engine's that no label of Mermaid's accounts for. RAW: drawings with source syntax or character
//           codes in the text (&amp; #quot; <br> ** `` ::: --> @{ %% ...) where Mermaid's drawing has no such thing.
// c. OUTSIDE  fragments with more than a tenth of their box outside the SVG's own canvas, which cuts them off.
//    OVERLAP  fragments that share more than 15% of the smaller box with a fragment of another line. Boxes are first cut by a
//           fifth at top and bottom, where a line of text has no ink.
// d. SHAPES and LINKS  (flowchart, sequence, class, state, er) counted from the engine's own markup, for the engines whose
//           markup names them (`counters`), against Mermaid's. An engine without such marks has no cell, and a class
//           diagram with a note is not counted: some engines mark the note as a class and its line as a link.
import {readFile, writeFile, readdir} from 'node:fs/promises';
import path from 'node:path';
import {getBrowser, closeBrowser, cache} from './js/engines.mjs';

const results = path.join(cache, 'results'), drawings = path.join(results, 'drawings');
export const reference = 'mermaid13-chrome';

// ---- in the page ----------------------------------------------------------------------------------------------------

/** Every fragment of the page's SVG, and the canvas. Runs in the browser. */
function readDrawing() {
  const root = document.querySelector('svg');
  if (!root) return {fragments: [], canvas: null};
  const box = root.getBoundingClientRect();
  const canvas = [box.left, box.top, box.right, box.bottom];
  const hiddenParents = 'title,desc,style,script,defs,metadata,marker,symbol,clipPath,mask,pattern';
  const alpha = colour => { const m = /rgba?\(([^)]+)\)/.exec(colour); if (!m) return colour === 'transparent' || colour === 'none' ? 0 : 1; const p = m[1].split(/[ ,/]+/); return p.length > 3 ? parseFloat(p[3]) : 1; };
  const shown = element => {
    if (element.closest(hiddenParents) && !element.closest('use')) return false;
    const style = getComputedStyle(element);
    if (style.visibility !== 'visible' || style.display === 'none') return false;
    if (element instanceof SVGElement && !(element instanceof SVGSVGElement) && element.closest('text')) {
      const fill = alpha(style.fill) * parseFloat(style.fillOpacity || 1), stroke = style.stroke === 'none' ? 0 : alpha(style.stroke) * parseFloat(style.strokeOpacity || 1);
      if (fill < 0.02 && stroke < 0.02) return false;
    } else if (alpha(style.color) < 0.02) return false;
    for (let e = element; e && e !== root.parentElement; e = e.parentElement) { const s = getComputedStyle(e); if (parseFloat(s.opacity) < 0.02 || s.display === 'none') return false; }
    return true;
  };
  // One entry per character that shows, with its four corners on the screen.
  const owners = [], characters = [];
  const texts = [...root.querySelectorAll('text')];
  for (const text of texts) {
    if (text.parentElement.closest('text')) continue;
    const owner = owners.length; owners.push({svg: true});
    const walker = document.createTreeWalker(text, NodeFilter.SHOW_TEXT);
    // Character numbers of the SVG text interface count the characters that are addressable: collapsed white space is not.
    let any = false;
    for (let node; (node = walker.nextNode());) {
      const parent = node.parentElement;
      if (!node.data.trim() || !shown(parent)) { characters.push({owner, space: true}); continue; }
      const matrix = parent.getScreenCTM?.();
      if (!matrix) continue;
      const range = document.createRange(), inverse = matrix.inverse(), size = parseFloat(getComputedStyle(parent).fontSize);
      const turned = Math.abs(matrix.b) > 1e-3 || Math.abs(matrix.c) > 1e-3;
      // The text interface of the closest <text>/<tspan>: its characters are those of all its text nodes.
      let base = 0;
      if (turned) { const before = document.createTreeWalker(parent, NodeFilter.SHOW_TEXT); for (let n; (n = before.nextNode()) && n !== node;) base += n.data.length; }
      const chars = [...node.data];
      for (let i = 0, at = 0; i < chars.length; at += chars[i].length, i++) {
        if (!chars[i].trim()) { characters.push({owner, space: true}); continue; }
        range.setStart(node, at); range.setEnd(node, at + chars[i].length);
        let quad;
        if (turned) {
          // The range's box of turned text is the box around it; the character's own box is in the text's coordinates.
          try {
            const e = parent.getExtentOfChar(base + at), corner = (x, y) => { const p = new DOMPoint(x, y).matrixTransform(matrix); return [p.x, p.y]; };
            quad = [corner(e.x, e.y), corner(e.x + e.width, e.y), corner(e.x + e.width, e.y + e.height), corner(e.x, e.y + e.height)];
          } catch { /* white space collapsed before it: fall back */ }
        }
        if (!quad) { const r = range.getBoundingClientRect(); quad = [[r.left, r.top], [r.right, r.top], [r.right, r.bottom], [r.left, r.bottom]]; }
        const w = Math.hypot(quad[1][0] - quad[0][0], quad[1][1] - quad[0][1]), h = Math.hypot(quad[3][0] - quad[0][0], quad[3][1] - quad[0][1]);
        if (h < 0.5 || size === 0) continue;
        any = true;
        characters.push({owner, char: chars[i], quad, w, h, position: getComputedStyle(parent).baselineShift});
      }
    }
    if (!any) owners[owner].empty = true;
  }
  for (const foreign of root.querySelectorAll('foreignObject')) {
    const walker = document.createTreeWalker(foreign, NodeFilter.SHOW_TEXT);
    const blocks = new Map();
    for (let node; (node = walker.nextNode());) {
      const parent = node.parentElement;
      if (!node.data.trim() || !shown(parent)) continue;
      let block = parent; while (block !== foreign && /^(inline|contents)/.test(getComputedStyle(block).display) && block.parentElement) block = block.parentElement;
      if (!blocks.has(block)) { blocks.set(block, owners.length); owners.push({svg: false}); }
      const owner = blocks.get(block), range = document.createRange(), chars = [...node.data];
      if (characters.length && characters.at(-1).owner !== owner) characters.push({owner, space: true});
      for (let i = 0, at = 0; i < chars.length; at += chars[i].length, i++) {
        if (!chars[i].trim()) { characters.push({owner, space: true}); continue; }
        range.setStart(node, at); range.setEnd(node, at + chars[i].length);
        const r = range.getBoundingClientRect();
        if (r.height < 0.5) continue;
        characters.push({owner, char: chars[i], quad: [[r.left, r.top], [r.right, r.top], [r.right, r.bottom], [r.left, r.bottom]], w: r.width, h: r.height});
      }
    }
  }
  // Characters to fragments: a space, another owner, a gap or a new line ends one.
  const fragments = [];
  let current = null;
  const along = (q, p) => { const dx = q[1][0] - q[0][0], dy = q[1][1] - q[0][1], n = Math.hypot(dx, dy) || 1; return [((p[0] - q[1][0]) * dx + (p[1] - q[1][1]) * dy) / n, (-(p[0] - q[1][0]) * dy + (p[1] - q[1][1]) * dx) / n]; };
  for (const c of characters) {
    if (c.space) { current = null; continue; }
    if (current && current.owner === c.owner) {
      const [gap, drop] = c.w > 0 && current.w > 0 ? along(current.quad, c.quad[0]) : [0, 0];
      if (gap > 0.25 * c.h || gap < -0.6 * c.h || Math.abs(drop) > 0.45 * c.h) current = null;
    } else current = null;
    if (!current) { current = {owner: c.owner, text: c.char, quad: c.quad.map(p => [...p]), w: c.w, h: c.h}; fragments.push(current); }
    else { current.text += c.char; if (c.w > 0) { current.quad[1] = c.quad[1]; current.quad[2] = c.quad[2]; current.w = Math.hypot(current.quad[1][0] - current.quad[0][0], current.quad[1][1] - current.quad[0][1]); } }
  }
  return {canvas, fragments: fragments.map(f => ({owner: f.owner, text: f.text, h: f.h, quad: f.quad.map(p => p.map(v => Math.round(v * 100) / 100))}))};
}

/** Counts of shapes and links by the engine's selectors. Runs in the browser. */
function countMarks({nodes, links, nodeKey, linkKey}) {
  const root = document.querySelector('svg');
  const find = (selector, key) => {
    if (!selector) return null;
    const found = [...root.querySelectorAll(selector)].filter(e => !e.closest('defs,marker'));
    return new Set(key ? found.map(e => e.getAttribute(key)).filter(Boolean) : found);
  };
  // With a key, a link's label may be a region of its own: it belongs to the link.
  const line = find(links, linkKey), shape = find(nodes, nodeKey);
  return {nodes: shape ? [...shape].filter(e => !line?.has(e)).length : null, links: line ? line.size : null};
}

// ---- rules (pure) ---------------------------------------------------------------------------------------------------

const plain = text => text.normalize('NFC').toLowerCase();
const wordsIn = text => plain(text).match(/[\p{L}\p{N}]+/gu) ?? [];
const numeric = text => !/\p{L}/u.test(text);
/** Direction of a fragment's line, its middle, and its extent along and across that line. */
function frame(f) {
  const [a, b, c, d] = f.quad, dx = b[0] - a[0], dy = b[1] - a[1], n = Math.hypot(dx, dy) || 1, ux = n > 0.01 ? dx / n : 1, uy = n > 0.01 ? dy / n : 0;
  return {ux, uy, mid: [(a[0] + c[0]) / 2, (a[1] + c[1]) / 2], w: n, h: Math.hypot(d[0] - a[0], d[1] - a[1])};
}

/** Whether `next` reads on from `last` (rule a). */
function follows(last, next) {
  if (last.owner === next.owner && next.index === last.index + 1) return true;
  const p = last.frame, q = next.frame, em = Math.max(p.h, q.h);
  if (p.ux * q.ux + p.uy * q.uy < 0.95) return false;
  const dx = q.mid[0] - p.mid[0], dy = q.mid[1] - p.mid[1], along = dx * p.ux + dy * p.uy, across = -dx * p.uy + dy * p.ux;
  const gap = along - (p.w + q.w) / 2;
  if (Math.abs(across) < 0.5 * em) return gap > -0.4 * em && gap < 1.2 * em;
  // A new line, whatever the alignment: just below, starting left of where the last word ends.
  return across >= 0.5 * em && across <= 2.2 * em && gap < 0.5 * em;
}

/** The fragments that spell `target`, each following the last, or null. */
function spell(target, fragments, used) {
  let steps = 0;
  const walk = (rest, last, chain) => {
    if (!rest) return chain;
    if (++steps > 20000) return null;
    // The next of the same element first, then the nearest: two labels that share a word each keep their own.
    const far = f => !last || f.owner === last.owner && f.index === last.index + 1 ? 0 : 1 + Math.hypot(f.frame.mid[0] - last.frame.mid[0], f.frame.mid[1] - last.frame.mid[1]);
    const next = fragments.filter(f => !used.has(f) && !chain.includes(f) && rest.startsWith(plain(f.text)) && (!last || follows(last, f))).sort((a, b) => far(a) - far(b));
    for (const f of next) {
      const found = walk(rest.slice(plain(f.text).length), f, [...chain, f]);
      if (found) return found;
    }
    return null;
  };
  return walk(plain(target), null, []);
}

function prepare(drawing) {
  const seen = [];
  const fragments = [];
  drawing.fragments.forEach((f, index) => {
    const own = {...f, text: f.text.normalize('NFC').replace(/[\u200b-\u200f\u2060-\u2069\ufeff\u00ad]/g, ''), index, frame: frame(f)};
    if (!own.text) return;
    // The same word at the same place again is its halo or shadow.
    if (seen.some(o => o.text === own.text && o.owner !== own.owner && Math.hypot(o.frame.mid[0] - own.frame.mid[0], o.frame.mid[1] - own.frame.mid[1]) < 0.25 * own.frame.h)) return;
    seen.push(own); fragments.push(own);
  });
  return fragments;
}

/** Mermaid's labels: the fragments of one owner, split where two lines are more than 2.2 lines apart or side by side with a wide gap. */
export function labelsOf(fragments) {
  const labels = [];
  let label = null;
  for (const f of fragments) {
    const last = label?.at(-1);
    if (last && last.owner === f.owner) {
      const p = last.frame, q = f.frame, dx = q.mid[0] - p.mid[0], dy = q.mid[1] - p.mid[1], across = Math.abs(-dx * p.uy + dy * p.ux), gap = dx * p.ux + dy * p.uy - (p.w + q.w) / 2, em = Math.max(p.h, q.h);
      if (across < 0.5 * em ? gap < 1.5 * em : across < 2.2 * em) { label.push(f); continue; }
    }
    label = [f]; labels.push(label);
  }
  return labels.map(list => ({text: list.map(f => f.text).join(' '), joined: list.map(f => f.text).join('')}));
}

const rawPatterns = [/&(?:amp|lt|gt|quot|nbsp|#\d+|#x[\da-f]+);/i, /#(?:quot|amp|lt|gt|\d{2,6}|[a-z]{2,8});/i, /<\/?(?:br|b|i|em|strong|span|div|u|sub|sup)\b[^>]*>/i, /\*\*|__\p{L}|`/u, /:::/, /--[->]|-\.->|==>|->>|\|\|--|--\|\||<\|--|--\|>/, /@\{/, /%%/, /~\p{L}+~/u, /\b(?:classDef|linkStyle|accTitle|accDescr)\b/, /\[\*\]/, /<<\w+>>/];

function clip(subject, cutter) {
  let out = subject;
  const sign = Math.sign(area(cutter)) || 1;
  for (let i = 0; i < 4 && out.length; i++) {
    const a = cutter[i], b = cutter[(i + 1) % 4], side = p => sign * ((b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]));
    const next = [];
    for (let j = 0; j < out.length; j++) {
      const p = out[j], q = out[(j + 1) % out.length], sp = side(p), sq = side(q);
      if (sp >= 0) next.push(p);
      if (sp * sq < 0) { const t = sp / (sp - sq); next.push([p[0] + t * (q[0] - p[0]), p[1] + t * (q[1] - p[1])]); }
    }
    out = next;
  }
  return out;
}
const area = polygon => { let sum = 0; for (let i = 0; i < polygon.length; i++) { const p = polygon[i], q = polygon[(i + 1) % polygon.length]; sum += p[0] * q[1] - q[0] * p[1]; } return sum / 2; };
/** The part of a fragment's box that can hold ink: a fifth off at the top and at the bottom. */
const ink = ([a, b, c, d]) => { const mix = (p, q, t) => [p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t]; return [mix(a, d, 0.2), mix(b, c, 0.2), mix(b, c, 0.8), mix(a, d, 0.8)]; };

/** Rule c for one drawing. */
export function places(fragments, canvas) {
  const [l, t, r, b] = canvas, page = [[l, t], [r, t], [r, b], [l, b]];
  const boxes = fragments.map(f => ink(f.quad)), areas = boxes.map(q => Math.abs(area(q)));
  const outside = fragments.filter((f, i) => areas[i] > 0.5 && Math.abs(area(clip(boxes[i], page))) < 0.9 * areas[i]).map(f => f.text);
  const overlap = new Set(), pairs = [];
  for (let i = 0; i < fragments.length; i++) for (let j = i + 1; j < fragments.length; j++) {
    const p = fragments[i], q = fragments[j], reach = p.frame.w + p.frame.h + q.frame.w + q.frame.h;
    if (areas[i] < 0.5 || areas[j] < 0.5 || Math.abs(p.frame.mid[0] - q.frame.mid[0]) + Math.abs(p.frame.mid[1] - q.frame.mid[1]) > reach) continue;
    if (p.owner === q.owner && Math.abs((q.frame.mid[1] - p.frame.mid[1]) * p.frame.ux - (q.frame.mid[0] - p.frame.mid[0]) * p.frame.uy) < 0.3 * p.frame.h && !(p.frame.ux * q.frame.ux + p.frame.uy * q.frame.uy < 0.95) && q.index === p.index + 1) continue;
    if (Math.abs(area(clip(boxes[i], boxes[j]))) > 0.15 * Math.min(areas[i], areas[j])) { overlap.add(i).add(j); if (pairs.length < 8) pairs.push(`${p.text} / ${q.text}`); }
  }
  return {outside, overlap: overlap.size, pairs};
}

const axes = new Set(['xychart', 'radar', 'gantt']);

/** Rules a to c for one drawing against Mermaid's. */
export function compareDrawing(expected, actual, source, type) {
  const known = source.normalize('NFC');
  const computed = text => numeric(text) && (axes.has(type) || !known.includes(text));
  const theirs = prepare(actual), mine = prepare(expected);
  const countable = text => computed(text) ? [] : wordsIn(text);
  const labels = labelsOf(mine).filter(l => l.text.split(' ').some(word => countable(word).length));
  const used = new Set(), missing = [];
  let whole = 0, words = 0, found = 0;
  const left = [];
  for (const label of [...labels].sort((a, b) => b.joined.length - a.joined.length)) {
    const list = label.text.split(' ').flatMap(countable), chain = spell(label.joined, theirs, used);
    words += list.length;
    if (chain) { whole++; found += list.length; for (const f of chain) used.add(f); } else left.push({label, list});
  }
  const rest = new Map();
  for (const f of theirs) if (!used.has(f)) for (const word of countable(f.text)) rest.set(word, (rest.get(word) ?? 0) + 1);
  for (const {label, list} of left) {
    const absent = [];
    for (const word of list) if (rest.get(word) > 0) { rest.set(word, rest.get(word) - 1); found++; } else absent.push(word);
    missing.push({label: label.text, absent});
  }
  const added = [...rest].flatMap(([word, n]) => Array(n).fill(word));
  // Read per element, so syntax that an engine splits over fragments ("<br />") is still seen.
  const text = list => Object.values(Object.groupBy(list, f => f.owner)).map(group => group.map(f => f.text).join(' ')).join('\n');
  const [here, there] = [text(theirs), text(mine)];
  const raw = rawPatterns.filter(p => p.test(here) && !p.test(there)).map(p => { const at = p.exec(here); return here.slice(Math.max(0, at.index - 15), at.index + at[0].length + 15).replace(/\n/g, ' | '); });
  const {outside, overlap, pairs} = actual.canvas ? places(theirs, actual.canvas) : {outside: [], overlap: 0, pairs: []};
  return {labels: labels.length, whole, words, found, added, raw, outside, overlap, pairs, fragments: theirs.length, missing};
}

// ---- tables (report.mjs) --------------------------------------------------------------------------------------------

/** Markdown lines of the correctness tables from the rows of correctness.json. */
export function correctnessTables(rows, corpus, order) {
  const lines = [], table = (head, body) => lines.push('| ' + head.join(' | ') + ' |', '|' + head.map((_, i) => i ? ' ---: |' : ' --- |').join(''), ...body.map(r => '| ' + r.join(' | ') + ' |'), '');
  const engines = order.filter(e => e !== reference && rows.some(r => r.engine === e && r.drawn)), meta = new Map(corpus.map(c => [c.name, c]));
  const sum = (list, key) => list.reduce((n, r) => n + (Array.isArray(r[key]) ? r[key].length : r[key] ?? 0), 0), percent = (a, b) => b ? (100 * a / b).toFixed(a === b ? 0 : 1) + '%' : '–';
  const places = (list, key) => { const n = list.filter(r => sum([r], key)).length; return n ? `${n} (${sum(list, key)})` : '0'; };
  const clean = r => r.whole === r.labels && !r.added.length && !r.raw.length && !r.outside.length && !r.overlap;
  const head = ['Engine', 'Drawn', 'Label words', 'Whole labels', 'Words added per 100', 'Drawings with raw syntax', 'Words off the canvas: drawings (words)', 'Words over each other: drawings (words)', 'Drawings with nothing to note'];
  const summary = (mine, of) => { const words = sum(mine, 'words'); return [`${mine.length}/${of}`, percent(sum(mine, 'found'), words), percent(sum(mine, 'whole'), sum(mine, 'labels')), words ? (100 * sum(mine, 'added') / words).toFixed(1) : '–', mine.filter(r => r.raw.length).length, places(mine, 'outside'), places(mine, 'overlap'), `${mine.filter(clean).length}/${mine.length}`]; };
  const sets = [['Every source Mermaid 13 draws', () => true], ['The independent examples alone (other projects\' documentation, not our fixtures or probes)', name => meta.get(name)?.set === 'independent']];
  const net = ['diagramma', 'mermaider', 'chartforgex', 'meziantou', 'canvasnet-svg'], all = new Set(corpus.map(c => c.name).filter(name => net.every(e => rows.some(r => r.engine === e && r.name === name && r.drawn))));
  sets.push(['The sources all five .NET engines draw', name => all.has(name), net]);
  for (const [title, keep, only] of sets) {
    lines.push(`#### ${title}`, '');
    table(head, engines.filter(e => !only || only.includes(e)).map(e => { const list = rows.filter(r => r.engine === e && keep(r.name)); return [e, ...summary(list.filter(r => r.drawn), list.length)]; }));
  }
  lines.push('#### Label words and whole labels per type', '', 'Each cell: the share of Mermaid 13\'s label words in the drawings / the share of its labels that are whole, over the sources the engine draws. – draws none.', '');
  const types = [...new Set(rows.map(r => r.type))].sort(), short = {'mermaid13-node': 'M13 Node', 'mermaid-cli': 'mmdc (M12)', 'merman-wasi': 'merman WASI', 'beautiful-mermaid': 'beautiful', 'canvasnet-svg': 'canvasnet SVG'};
  const whole = value => value.replace('%', '').replace(/\.\d$/, m => '');
  table(['Type', 'n', ...engines.map(e => short[e] ?? e)], types.map(t => [t, rows.filter(r => r.type === t && r.engine === reference).length, ...engines.map(e => { const l = rows.filter(r => r.engine === e && r.type === t && r.drawn); return l.length ? `${whole(percent(sum(l, 'found'), sum(l, 'words')))} / ${whole(percent(sum(l, 'whole'), sum(l, 'labels')))}` : '–'; })]));
  lines.push('#### Shapes and links', '', 'Drawings whose count equals Mermaid 13\'s / drawings counted, shapes then links. A blank is an engine whose SVG does not mark them.', '');
  const counted = engines.filter(e => counters[e]);
  table(['Type', ...counted.map(e => short[e] ?? e)], countedTypes.map(t => [t, ...counted.map(e => { const l = rows.filter(r => r.engine === e && r.type === t && r.counts), cell = key => { const c = l.filter(r => r.counts.actual[key] != null); return c.length ? `${c.filter(r => r.counts.actual[key] === r.counts.expected[key]).length}/${c.length}` : ''; }; return l.length ? [cell('nodes') || '·', cell('links') || '·'].join(', ') : ''; })]));
  return lines;
}

// ---- d: shapes and links --------------------------------------------------------------------------------------------

/** What marks a shape and a link in each engine's own markup, per type. Only what was checked by eye against the drawing. */
export const counters = JSON.parse(await readFile(path.join(import.meta.dirname, 'counters.json'), 'utf8'));
export const countedTypes = ['flowchart', 'sequence', 'class', 'state', 'er'];

// ---- run ------------------------------------------------------------------------------------------------------------

export async function openReader() {
  const page = await (await getBrowser()).newPage();
  await page.setViewport({width: 800, height: 600, deviceScaleFactor: 1});
  await page.setOfflineMode(true);
  return {
    async read(svg, marks) {
      const markup = svg.replace(/^\s*(?:<\?xml[^>]*>|<!DOCTYPE[^>]*>|<!--[\s\S]*?-->|\s)*/i, '');
      await page.setContent(`<!doctype html><html><body style="margin:0;background:white"><div style="width:800px">${markup}</div></body></html>`, {waitUntil: 'domcontentloaded'});
      const drawing = await page.evaluate(readDrawing);
      if (marks) drawing.counts = await page.evaluate(countMarks, marks);
      return drawing;
    },
    screenshot: async file => { const svg = await page.$('svg'); await svg.screenshot({path: file}); },
    page,
    close: () => page.close(),
  };
}

const option = name => process.argv.find(a => a.startsWith(`--${name}=`))?.slice(name.length + 3).split(',');
if (process.argv[1] && path.resolve(process.argv[1]) === import.meta.filename) {
  const corpus = JSON.parse(await readFile(path.join(cache, 'corpus/support.json'), 'utf8')).filter(s => s.valid !== false && s.type !== 'unknown');
  const reader = await openReader(), show = process.argv.indexOf('--show');
  const load = (engine, name) => readFile(path.join(drawings, engine, name + '.svg'), 'utf8').catch(() => null);
  const sourceOf = name => readFile(path.join(cache, 'corpus/support', name + '.mmd'), 'utf8');
  if (show > 0) {
    const [engine, name] = process.argv.slice(show + 1), type = corpus.find(c => c.name === name).type;
    const expected = await reader.read(await load(reference, name)), actual = await reader.read(await load(engine, name), counters[engine]?.[type]);
    console.log(await sourceOf(name)); console.log(JSON.stringify({...compareDrawing(expected, actual, await sourceOf(name), type), counts: actual.counts}, null, 1));
    console.log('labels of Mermaid:', labelsOf(prepare(expected)).map(l => l.text)); console.log('fragments:', prepare(actual).map(f => f.text).join(' '));
  } else {
    const only = option('engines'), types = option('types'), names = option('names');
    const engines = (await readdir(drawings)).filter(e => !only || only.includes(e)).sort(), out = [];
    for (const entry of corpus) {
      if (types && !types.includes(entry.type) || names && !names.includes(entry.name)) continue;
      const mermaid = await load(reference, entry.name);
      if (mermaid === null) continue; // Mermaid 13 does not draw it: nothing to compare with.
      const source = await sourceOf(entry.name), counted = countedTypes.includes(entry.type) && !(entry.type === 'class' && /^\s*note\b/m.test(source));
      const expected = await reader.read(mermaid, counted ? counters[reference][entry.type] : undefined);
      for (const engine of engines) {
        const svg = await load(engine, entry.name), row = {engine, name: entry.name, type: entry.type};
        out.push(row);
        if (svg === null) { row.drawn = false; continue; }
        const marks = counted ? counters[engine]?.[entry.type] : undefined;
        const actual = await reader.read(svg, marks);
        Object.assign(row, {drawn: true}, compareDrawing(expected, actual, source, entry.type));
        if (marks) row.counts = {expected: expected.counts, actual: actual.counts};
      }
    }
    await writeFile(path.join(results, 'correctness.json'), JSON.stringify(out, null, 1));
    for (const engine of engines) {
      const mine = out.filter(r => r.engine === engine && r.drawn), sum = key => mine.reduce((n, r) => n + (Array.isArray(r[key]) ? r[key].length : r[key]), 0);
      console.log(engine.padEnd(18), `drawn ${mine.length}/${out.filter(r => r.engine === engine).length}`, `words ${(100 * sum('found') / sum('words')).toFixed(1)}%`, `whole ${(100 * sum('whole') / sum('labels')).toFixed(1)}%`, `added ${sum('added')}`, `raw ${mine.filter(r => r.raw.length).length}`, `outside ${sum('outside')}`, `overlap ${sum('overlap')}`);
    }
  }
  await reader.close();
  await closeBrowser();
}
