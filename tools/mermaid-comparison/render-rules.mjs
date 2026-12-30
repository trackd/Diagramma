// The readability rules of render-faults.mjs, over one drawing as a flat list of what it paints. Pure functions, which
// render-faults.mjs also runs in the browser: nothing here may import or read a global.
//
// A drawing: { width, height, page: [r, g, b], items }, in px of the drawing, items in paint order:
//   text   { kind: 'text', text, owner, x, y, ux, uy, length, up, down, size, fill, alpha, halo?, clip? }
//          x, y is the start of the baseline, ux, uy its direction, up and down the ink above and below it, owner the
//          <text> the run belongs to, halo the colour of an outline behind the glyphs.
//   shape  { kind: 'shape', lines: [{ points: [x, y, ...], closed }], evenodd, fill?, fillAlpha, stroke?, strokeAlpha, strokeWidth, multiply }
//          multiply: painted with mix-blend-mode: multiply.

/** WCAG 2's contrast of large text and of graphics needed to understand the content. */
export const TEXT_CONTRAST = 3;
/** A line fainter than this is hard to see at all. Axis and grid lines are meant to be faint. */
export const LINE_CONTRAST = 1.5;
/** A line fainter than this does not disturb the text over it: rings and grid lines behind a chart's labels. */
const SEEN = 1.5;
/** docs/internal/limits.md, Readability. */
export const LEAST_SIZE = 8;

export function contrast(first, second) {
  const light = colour => {
    const [r, g, b] = colour.map(value => value / 255 <= 0.04045 ? value / 255 / 12.92 : ((value / 255 + 0.055) / 1.055) ** 2.4);
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  };
  const a = light(first), b = light(second);
  return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
}

const over = (top, alpha, under, multiply) => top.map((value, i) => (multiply ? value * under[i] / 255 : value) * alpha + under[i] * (1 - alpha));

function boundsOf(item) {
  if (item.box) return item.box;
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  const add = (x, y) => { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; };
  if (item.kind === 'text') for (const [x, y] of corners(item)) add(x, y);
  else for (const { points } of item.lines) for (let i = 0; i < points.length; i += 2) add(points[i], points[i + 1]);
  return item.box = [x0, y0, x1, y1];
}

/** A point of a text's own frame (along the baseline, below it) in the drawing. */
const at = (text, along, below) => [text.x + along * text.ux - below * text.uy, text.y + along * text.uy + below * text.ux];
const corners = text => [at(text, 0, -text.up), at(text, text.length, -text.up), at(text, text.length, text.down), at(text, 0, text.down)];
const local = (text, x, y) => [(x - text.x) * text.ux + (y - text.y) * text.uy, (y - text.y) * text.ux - (x - text.x) * text.uy];

export function inside(shape, x, y) {
  const [x0, y0, x1, y1] = boundsOf(shape);
  if (x < x0 || x > x1 || y < y0 || y > y1) return false;
  let winding = 0, crossings = 0;
  for (const { points } of shape.lines)
    for (let i = 0, j = points.length - 2; i < points.length; j = i, i += 2) {
      const ax = points[j], ay = points[j + 1], bx = points[i], by = points[i + 1];
      if (ay > y === by > y || x >= ax + (y - ay) / (by - ay) * (bx - ax)) continue;
      winding += by > ay ? 1 : -1;
      crossings++;
    }
  return shape.evenodd ? crossings % 2 === 1 : winding !== 0;
}

/** Whether a stroke as wide as a band (a ribbon, a thick link) lies under a point. */
function onBand(shape, x, y) {
  const half = shape.strokeWidth / 2, [x0, y0, x1, y1] = boundsOf(shape);
  if (x < x0 - half || x > x1 + half || y < y0 - half || y > y1 + half) return false;
  for (const { points } of shape.lines)
    for (let i = 2; i < points.length; i += 2) {
      const ax = points[i - 2], ay = points[i - 1], dx = points[i] - ax, dy = points[i + 1] - ay, square = dx * dx + dy * dy;
      const t = square ? Math.min(1, Math.max(0, ((x - ax) * dx + (y - ay) * dy) / square)) : 0;
      if ((x - ax - t * dx) ** 2 + (y - ay - t * dy) ** 2 <= half * half) return true;
    }
  return false;
}
const BAND = 10;

/** The colour under a point, of the items painted before `before`; null where an image lies there. */
function backdrop(drawing, before, x, y, except) {
  let colour = drawing.page;
  for (let i = 0; i < before; i++) {
    const item = drawing.items[i];
    if (item.kind !== 'shape' || item === except) continue;
    if (item.fillAlpha > 0 && inside(item, x, y)) colour = item.image ? null : over(item.fill, item.fillAlpha, colour ?? drawing.page, item.multiply);
    if (item.strokeAlpha > 0 && item.strokeWidth >= BAND && onBand(item, x, y)) colour = over(item.stroke, item.strokeAlpha, colour ?? drawing.page, item.multiply);
  }
  return colour;
}

/** Whether an opaque fill painted after `first` and before `last` lies on a point. */
function hidden(drawing, first, last, x, y) {
  for (let i = first + 1; i < last; i++) {
    const item = drawing.items[i];
    if (item.kind === 'shape' && item.fillAlpha > 0.9 && !item.multiply && inside(item, x, y)) return true;
  }
  return false;
}

/** The part of a segment inside a rectangle as two parameters, or null. */
export function clipSegment(ax, ay, bx, by, x0, y0, x1, y1) {
  let from = 0, to = 1;
  for (const [delta, low, high] of [[bx - ax, x0 - ax, x1 - ax], [by - ay, y0 - ay, y1 - ay]]) {
    if (Math.abs(delta) < 1e-9) { if (low > 0 || high < 0) return null; continue; }
    const a = low / delta, b = high / delta;
    from = Math.max(from, Math.min(a, b));
    to = Math.min(to, Math.max(a, b));
    if (from > to) return null;
  }
  return [from, to];
}

/** How far a text's ink reaches past a rectangle. */
const beyond = (text, [x0, y0, x1, y1]) => {
  const [a, b, c, d] = boundsOf(text);
  return Math.max(x0 - a, y0 - b, c - x1, d - y1);
};

/** How deep two texts' ink overlaps, 0 when apart: the least overlap along the axes of both. */
export function overlap(first, second) {
  let least = Infinity;
  for (const [a, b] of [[first, second], [second, first]]) {
    const spots = corners(b).map(([x, y]) => local(a, x, y)), along = spots.map(spot => spot[0]), below = spots.map(spot => spot[1]);
    least = Math.min(least, Math.min(a.length, Math.max(...along)) - Math.max(0, Math.min(...along)),
      Math.min(a.down, Math.max(...below)) - Math.max(-a.up, Math.min(...below)));
  }
  return Math.max(0, least);
}

const round = value => Math.round(value * 10) / 10;
const hex = colour => '#' + colour.map(value => Math.round(value).toString(16).padStart(2, '0')).join('');

/**
 * Every fault of a drawing: { kind, text, by, ... } with `by` in px or as a ratio. `near` also counts what only just is
 * none, to find a fault of one drawing in another whose text is a pixel away.
 */
export function faults(drawing, near = false) {
  const slack = near ? 0 : 1, half = near ? 0.5 : 1.5, ratios = near ? 1.1 : 1;
  const { items } = drawing, found = [];
  const texts = [], strokes = [];
  items.forEach((item, index) => {
    item.index = index;
    if (item.kind === 'text') { if (item.alpha > 0.05 && item.length > 0) texts.push(item); }
    else if (item.strokeAlpha > 0.05 && item.strokeWidth > 0 && item.strokeWidth < BAND) strokes.push(item);
  });
  const page = item => { const [x0, y0, x1, y1] = boundsOf(item); return x0 <= 1 && y0 <= 1 && x1 >= drawing.width - 1 && y1 >= drawing.height - 1; };
  for (const text of texts) {
    const middle = (text.down - text.up) / 2;
    // What a machine's own emoji or symbol adds to the width may lie past either end.
    const canvas = [0, 0, drawing.width, drawing.height], fixed = text.loose ? { ...text, box: undefined, length: text.length - text.loose } : text;
    let past = Math.min(beyond(fixed, canvas), text.loose ? beyond({ ...fixed, box: undefined, x: text.x + text.ux * text.loose, y: text.y + text.uy * text.loose }, canvas) : Infinity);
    if (past > slack) found.push({ kind: 'outside', text: text.text, by: round(past) });
    if (text.clip && (past = beyond(text, text.clip)) > slack) found.push({ kind: 'cut', text: text.text, by: round(past) });
    if (text.size < LEAST_SIZE - 0.01) found.push({ kind: 'small', text: text.text, by: round(text.size) });

    // Its own box: the smallest area painted under the middle of the text that is as high as the text.
    const [cx, cy] = at(text, text.length / 2, middle);
    let own = null, least = Infinity;
    for (let i = 0; i < text.index; i++) {
      const item = items[i];
      if (item.kind !== 'shape' || item.image || !(item.fillAlpha > 0.05 || item.strokeAlpha > 0.05 && item.lines.some(line => line.closed)) || item.multiply || !inside(item, cx, cy) || page(item)) continue;
      const [x0, y0, x1, y1] = boundsOf(item), size = (x1 - x0) * (y1 - y0);
      const deep = Math.abs(text.uy) * (x1 - x0) + Math.abs(text.ux) * (y1 - y0);
      // An area without a border and far higher than the text is a band behind the drawing.
      if (!(item.strokeAlpha > 0.05) && deep > 6 * text.size) continue;
      // Nor is a see-through one with a long curved outline, a sankey's band: a label beside its bar starts on one.
      if (!(item.strokeAlpha > 0.05) && item.fillAlpha < 0.6 && item.lines[0].points.length > 100) continue;
      // A smaller shape under a later one is not its box: a number's disc covers the activation bar it stands on.
      if (size < least && deep >= text.up + text.down && !hidden(drawing, i, text.index, cx, cy)) { own = item; least = size; }
    }
    let wide = false;
    if (own) {
      let left = -Infinity, right = Infinity;
      for (const { points } of own.lines)
        for (let i = 0, j = points.length - 2; i < points.length; j = i, i += 2) {
          const [ax, ay] = local(text, points[j], points[j + 1]), [bx, by] = local(text, points[i], points[i + 1]);
          if (ay > middle === by > middle) continue;
          const cross = ax + (middle - ay) / (by - ay) * (bx - ax);
          if (cross <= text.length / 2) left = Math.max(left, cross); else right = Math.min(right, cross);
        }
      past = Math.max(left, text.length - right);
      // What a machine's own emoji adds may lie at the end, at the start, or half at each: that is no fault, nor is the line it reaches.
      const drawn = Math.min(...(text.loose ? [0, 0.5, 1] : [0]).map(share => Math.max(left - (text.loose || 0) * share, text.length - (text.loose || 0) * (1 - share) - right)));
      // A label beside a bar can have its middle over a band or an area that is not its own: its own box is centred on it, or holds its start.
      const fits = Math.abs((left + right - text.length) / 2) <= 3 || left <= 0 && left >= -20;
      if (past > half && fits) { wide = true; if (drawn > half) found.push({ kind: 'wide', text: text.text, by: round(past) }); }
    }

    for (const other of texts) {
      if (other.index <= text.index || other.owner === text.owner) continue;
      const a = boundsOf(text), b = boundsOf(other);
      if (a[2] <= b[0] || b[2] <= a[0] || a[3] <= b[1] || b[3] <= a[1]) continue;
      if (text.text === other.text && Math.hypot(text.x - other.x, text.y - other.y) < 2) continue;
      const deep = overlap(text, other);
      if (deep > half) found.push({ kind: 'over-text', text: [text.text, other.text].sort().join(' | '), by: round(deep) });
    }

    // A fill and an outline of the same bounds are one box, whether a drawing writes them as one element or as two.
    const box = boundsOf(text), frame = wide ? boundsOf(own) : null;
    for (const shape of strokes) {
      const reach = shape.strokeWidth / 2 - slack, before = shape.index < text.index;
      if (before && text.halo) continue;
      const spread = boundsOf(shape);
      if (frame && spread.every((edge, i) => Math.abs(edge - frame[i]) < 0.01)) continue;
      if (spread[2] + reach < box[0] || spread[0] - reach > box[2] || spread[3] + reach < box[1] || spread[1] - reach > box[3]) continue;
      let spot = null;
      for (const { points, closed } of shape.lines) {
        for (let i = closed ? 0 : 2; i < points.length && !spot; i += 2) {
          const j = i ? i - 2 : points.length - 2;
          const [ax, ay] = local(text, points[j], points[j + 1]), [bx, by] = local(text, points[i], points[i + 1]);
          // A rule under or through the text, no wider than it, is its own decoration.
          if (Math.abs(ay - by) < 0.1 && Math.min(ax, bx) > -2 && Math.max(ax, bx) < text.length + 2 && (Math.abs(ay) < 0.3 * text.size || Math.abs(ay + 0.3 * text.size) < 0.12 * text.size)) continue;
          const part = clipSegment(ax, ay, bx, by, -reach, -text.up - reach, text.length + reach, text.down + reach);
          if (!part) continue;
          for (const t of [part[0], (part[0] + part[1]) / 2, part[1]]) {
            const x = points[j] + t * (points[i] - points[j]), y = points[j + 1] + t * (points[i + 1] - points[j + 1]);
            if (hidden(drawing, shape.index, before ? text.index : items.length, x, y)) continue;
            const under = backdrop(drawing, shape.index, x, y);
            if (!under || contrast(over(shape.stroke, shape.strokeAlpha, under, shape.multiply), under) * ratios < SEEN) continue;
            spot = [round(x), round(y)];
            break;
          }
        }
        if (spot) break;
      }
      if (spot) found.push({ kind: 'over-line', text: text.text, at: spot, shape: shape.lines.some(line => line.closed) ? 'border' : 'line', stroke: hex(shape.stroke) });
    }

    let worst = Infinity, pair = null, covered = 0;
    for (const share of [0.1, 0.3, 0.5, 0.7, 0.9]) {
      const [x, y] = at(text, text.length * share, middle);
      if (hidden(drawing, text.index, items.length, x, y)) { covered++; continue; }
      const under = text.halo ?? backdrop(drawing, text.index, x, y);
      if (!under) continue;
      const ratio = contrast(over(text.fill, text.alpha, under), under);
      if (ratio < worst) { worst = ratio; pair = [hex(over(text.fill, text.alpha, under)), hex(under)]; }
    }
    if (covered) found.push({ kind: 'covered', text: text.text, by: covered });
    if (worst < TEXT_CONTRAST * ratios) found.push({ kind: 'contrast', text: text.text, by: round(worst), colours: pair });
  }
  const faint = new Set();
  const add = (best, pair, border) => {
    const key = `${border} ${pair}`;
    // A line over a mark of its own colour carries that mark on.
    if (!pair || best >= LINE_CONTRAST * ratios || !border && best <= 1.005 || faint.has(key)) return;
    faint.add(key);
    found.push({ kind: 'faint', text: '', by: round(best), colours: pair, border });
  };
  for (const shape of strokes)
    for (const { points, closed: border } of shape.lines) {
      // An area is seen by its fill, and a tick or a mark's stem is too short to matter.
      if (!border && shape.fillAlpha > 0.05) continue;
      let best = 0, pair = null, length = 0;
      for (let i = 2; i < points.length; i += 2) length += Math.hypot(points[i] - points[i - 2], points[i + 1] - points[i - 1]);
      if (length < 12) continue;
      const step = Math.max(8, length / 24);
      for (let i = 2, along = step / 2, from = 0; i < points.length && best < Infinity; i += 2) {
        const dx = points[i] - points[i - 2], dy = points[i + 1] - points[i - 1], size = Math.hypot(dx, dy);
        for (; along < from + size; along += step) {
          const t = (along - from) / size, x = points[i - 2] + t * dx, y = points[i - 1] + t * dy, under = backdrop(drawing, shape.index, x, y);
          if (!under) { best = Infinity; break; }
          // A line between two areas is seen by them.
          const far = (shape.strokeWidth / 2 + 1) / size;
          const one = backdrop(drawing, shape.index, x - dy * far, y + dx * far), two = backdrop(drawing, shape.index, x + dy * far, y - dx * far);
          if (!border && one && two && one.some((value, at) => Math.abs(value - two[at]) > 20)) { best = Infinity; break; }
          const seen = over(shape.stroke, shape.strokeAlpha, under, shape.multiply), ratio = contrast(seen, under);
          if (ratio > best) { best = ratio; pair = [hex(seen), hex(under)]; }
        }
        from += size;
      }
      add(best, pair, border);
      // Diagramma draws a fill and its border apart, and a dashed border as lines: a border counts only to know the lines of one again.
      if (border && shape.fillAlpha > 0.9) add(contrast(shape.stroke, shape.fill), [hex(shape.stroke), hex(shape.fill)], true);
    }
  return found;
}
