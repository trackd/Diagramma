// The ends and the line of every edge a text drawing draws, read from the characters. text-meaning.mjs compares them between
// Mermaid 13 and Diagramma, since the letters alone pass a wrong or a missing arrowhead.
//   - Mermaid 13: its own cell ownership (`styled: true`) says which cells are a box's border, a connector or a label. Each
//     connector is followed from the box it leaves to the box it reaches, straight through crossings and across its label.
//   - Diagramma: the scene says which cells each link runs through and which shapes it joins; what stands in them is read
//     from the text.
// An edge is `{ from, to, start, end, line }`: the letters and digits of the box at each end (`*` for none), the mark there
// (`markOf`, or '' for none) and the line, `-` solid, `.` dotted, `=` thick, `?` where only corners show. Where Mermaid 13
// merges edges on one line the drawing does not say which ends belong together: such an edge is only `possible`.

// Mermaid 13's box-drawing table (core/src/ascii/glyphs.ts): index = up·64 + right·16 + down·4 + left, 1 light, 2 heavy, 3 double.
const box = ' ╴╸ ╷┐┑╕╻┒┓  ╖ ╗╶─╾ ┌┬┭ ┎┰┱ ╓╥  ╺╼━ ┍┮┯ ┏┲┳        ═╒  ╤    ╔  ╦'
  + '╵┘┙╛│┤┥╡╽┧┪     └┴┵ ├┼┽ ┟╁╅     ┕┶┷ ┝┾┿ ┢╆╈     ╘  ╧╞  ╪        '
  + '╹┚┛ ╿┦┩ ┃┨┫     ┖┸┹ ┞╀╃ ┠╂╉     ┗┺┻ ┡╄╇ ┣╊╋                     '
  + ' ╜ ╝        ║╢ ╣╙╨          ╟╫                  ╚  ╩        ╠  ╬';
export const UP = 1, RIGHT = 2, DOWN = 4, LEFT = 8, ALL = 15;
const directions = [UP, RIGHT, DOWN, LEFT];
const dx = { [UP]: 0, [RIGHT]: 1, [DOWN]: 0, [LEFT]: -1 }, dy = { [UP]: -1, [RIGHT]: 0, [DOWN]: 1, [LEFT]: 0 };
const back = { [UP]: DOWN, [RIGHT]: LEFT, [DOWN]: UP, [LEFT]: RIGHT };
export const arms = new Map();
const thick = new Set('┅┉╍┇┋╏'), dotted = new Set('┄┈╌┅┉╍┆┊╎┇┋╏'), straight = new Set('─│━┃═║');
for (let code = 1; code < 256; code++) {
  if (box[code] === ' ') continue;
  let value = 0;
  for (const [shift, arm] of [[6, UP], [4, RIGHT], [2, DOWN], [0, LEFT]]) {
    const weight = code >> shift & 3;
    if (weight) value |= arm;
    if (weight === 2) thick.add(box[code]);
  }
  arms.set(box[code], value);
}
for (const [glyphs, value] of [['╭', RIGHT | DOWN], ['╮', LEFT | DOWN], ['╰', UP | RIGHT], ['╯', UP | LEFT], ['┄┈╌┅┉╍', LEFT | RIGHT], ['┆┊╎┇┋╏', UP | DOWN]])
  for (const glyph of glyphs) arms.set(glyph, value);

// An end's glyph: an arrow `>`, a hollow triangle `T`, a filled or hollow diamond `D` `d`, a ring `o`, a disc `O`, a cross `x`,
// a containment `+`, the async bracket `)`, a half head by its barb, and a crow's foot's marks.
const marks = new Map([['►▶◄◀▲▼', '>'], ['▷◁△▽', 'T'], ['◆', 'D'], ['◇', 'd'], ['○', 'o'], ['●', 'O'], ['✕×', 'x'], ['⊕', '+'],
  ['()', ')'], ['↼⇀', 'barb-up '], ['↽⇁', 'barb-down '], ['ΛV}{', 'm'], ['╪|', '1']].flatMap(([glyphs, name]) => [...glyphs].map(glyph => [glyph, name])));
const pointing = new Map([['►▶▷⇀⇁', RIGHT], ['◄◀◁↼↽', LEFT], ['▲△', UP], ['▼▽', DOWN]].flatMap(([glyphs, way]) => [...glyphs].map(glyph => [glyph, way])));

/** The mark an end's glyph is, or undefined; with `er`, a crow's foot's `o` is its ring (`0`). */
export const markOf = (glyph, er = false) => er && glyph === 'o' ? '0' : marks.get(glyph);

const segmenter = new Intl.Segmenter(undefined, { granularity: 'grapheme' });
const isWide = cluster => {
  const c = cluster.codePointAt(0);
  return /^\p{Emoji_Presentation}/u.test(cluster) || c >= 0x1100 && (c <= 0x115f || c >= 0x2e80 && c <= 0xa4cf || c >= 0xac00 && c <= 0xd7a3 || c >= 0xf900 && c <= 0xfaff
    || c >= 0xfe30 && c <= 0xfe6f || c >= 0xff00 && c <= 0xff60 || c >= 0xffe0 && c <= 0xffe6 || c >= 0x1f300 && c <= 0x1faff || c >= 0x20000)
    || cluster.includes('\ufe0f');
};
/** The drawing as rows of cells: a wide character takes two, the second empty. */
export function cellsOf(text) {
  return text.split('\n').map(row => {
    const cells = [];
    for (const { segment } of segmenter.segment(row)) {
      cells.push(segment);
      if (isWide(segment)) cells.push('');
    }
    return cells;
  });
}
const digit = /\p{N}/u, alnum = /[\p{L}\p{N}]/gu;
const lettersOf = (rows, y, x, right) => (rows[y]?.slice(x, right + 1).join('') ?? '').match(alnum)?.join('') ?? '';
const holds = (rect, other) => other !== rect && other.x > rect.x && other.right < rect.right && other.y > rect.y && other.bottom < rect.bottom;
/** Names each box: what is written in it, or for a frame round others its title, on its top side or in the row below. */
function nameAll(rows, rects) {
  for (const rect of rects) {
    const inner = rects.filter(other => holds(rect, other));
    rect.frame = inner.length > 0;
    rect.name ??= '';
    if (rect.frame) {
      rect.name = lettersOf(rows, rect.y, rect.x, rect.right);
      if (!rect.name && !inner.some(other => other.y === rect.y + 1)) rect.name = lettersOf(rows, rect.y + 1, rect.x + 1, rect.right - 1);
    } else if (!rect.name) {
      let figure = false;
      for (let y = rect.y; y <= rect.bottom; y++) {
        rect.name += lettersOf(rows, y, rect.x, rect.right);
        figure ||= rows[y]?.slice(rect.x, rect.right + 1).join('').includes('/|\\') ?? false;
      }
      // An actor's figure, whose head is an O, stands over its name.
      if (figure) rect.name = rect.name.replace(/^O/, '');
      if (figure && !rect.name) {
        const row = rows[rect.bottom + 1] ?? [], blank = i => (row[i] ?? ' ') === ' ' && (row[i + 1] ?? ' ') === ' ' || i < 0;
        let left = (rect.x + rect.right) >> 1, right = left;
        while (!blank(left - 2)) left--;
        while (!blank(right + 1)) right++;
        rect.name = lettersOf(rows, rect.bottom + 1, left, right);
      }
    }
    rect.name ||= '*';
  }
  return rects;
}
/** A line's kind, from the cells it has to itself: a crossing also shows the weight of the other line, so it counts only where there is nothing else. */
const lineOf = all => {
  const own = all.filter(g => arms.get(g) !== ALL), glyphs = own.some(g => dotted.has(g) || thick.has(g) || straight.has(g)) ? own : all;
  return glyphs.some(g => dotted.has(g)) ? '.' : glyphs.some(g => thick.has(g)) ? '=' : glyphs.some(g => straight.has(g)) ? '-' : '?';
};

/** One grid of Mermaid 13's drawing: its cells, and who owns each (`c` connector, `b` border, `L` label, or ' '). */
export function mermaidGrid(text, styledRows) {
  const rows = cellsOf(text), roles = rows.map(row => row.map(() => ' '));
  const letter = { connector: 'c', border: 'b', label: 'L' };
  styledRows?.forEach((runs, y) => {
    let x = 0;
    for (const run of runs) {
      const width = cellsOf(run.text)[0].length;
      for (let i = 0; i < width; i++) if (roles[y]) roles[y][x + i] = letter[run.role] ?? ' ';
      x += width;
    }
  });
  const at = (x, y) => rows[y]?.[x] ?? ' ', role = (x, y) => roles[y]?.[x] ?? ' ';
  return { rows, at, role, rects: rectangles(rows, at, role) };
}

/** The boxes: from each top left corner, the smallest frame whose sides are drawn (a title may stand on the top one). */
function rectangles(rows, at, role) {
  const found = [], arm = (x, y) => arms.get(at(x, y)) ?? 0;
  const drawn = (x, y) => role(x, y) === 'b' || role(x, y) === 'c';
  const corner = (x, y, want) => drawn(x, y) && ((arm(x, y) & want) === want || '╱╲'.includes(at(x, y)));
  const side = (x, y, want) => drawn(x, y) && ((arm(x, y) & want) !== 0 || marks.has(at(x, y)) || at(x, y) === '+') || role(x, y) === 'L' || at(x, y) === ' ' && (role(x - 1, y) === 'L' || role(x + 1, y) === 'L');
  for (let y = 0; y < rows.length; y++) {
    for (let x = 0; x < rows[y].length; x++) {
      // A rule across a box starts on its side, and a column's divider on the rule, not at a corner.
      if (role(x, y) !== 'b' || !corner(x, y, RIGHT | DOWN) || (arm(x, y) & UP) && drawn(x, y - 1) && arm(x, y - 1) & DOWN || (arm(x, y) & LEFT) && role(x - 1, y) === 'b') continue;
      scan: for (let right = x + 1; right < rows[y].length && (side(right, y, LEFT | RIGHT) || at(right, y) === '╲'); right++) {
        if (!corner(right, y, LEFT | DOWN)) continue;
        for (let bottom = y + 1; bottom < rows.length && drawn(x, bottom) && drawn(right, bottom); bottom++) {
          if (!(corner(x, bottom, UP | RIGHT) && corner(right, bottom, UP | LEFT))) continue;
          // A rule across an entity or a class (`├───┤`) is a side of its box, not its foot.
          if ((arm(x, bottom) & DOWN) && drawn(x, bottom + 1) && arm(x, bottom + 1) & UP) continue;
          let whole = true;
          for (let i = x + 1; i < right && whole; i++) whole = side(i, bottom, LEFT | RIGHT);
          if (!whole) continue;
          found.push({ x, y, right, bottom });
          break scan;
        }
      }
    }
  }
  return nameAll(rows, [...found, ...figures(rows, role, found)]);
}

/** The stick figures, each named by the label under it. */
function figures(rows, role, rects) {
  const seen = new Set(), found = [];
  const loose = (x, y) => role(x, y) === 'b' && !seen.has(y * 4096 + x) && !rects.some(rect => x >= rect.x && x <= rect.right && y >= rect.y && y <= rect.bottom && !(x > rect.x && x < rect.right && y > rect.y && y < rect.bottom));
  for (let y = 0; y < rows.length; y++) {
    for (let x = 0; x < rows[y].length; x++) {
      if (!loose(x, y)) continue;
      if (rows[y][x] !== 'O') continue;
      const rect = { x, y, right: x, bottom: y, cells: [] }, stack = [[x, y]];
      while (stack.length) {
        const [cx, cy] = stack.pop();
        if (!loose(cx, cy)) continue;
        seen.add(cy * 4096 + cx);
        rect.cells.push([cx, cy]);
        rect.x = Math.min(rect.x, cx); rect.right = Math.max(rect.right, cx); rect.bottom = Math.max(rect.bottom, cy);
        for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) stack.push([cx + i, cy + j]);
      }
      const label = i => role(i, rect.bottom + 1) === 'L' || role(i - 1, rect.bottom + 1) === 'L' && role(i + 1, rect.bottom + 1) === 'L';
      const middle = (rect.x + rect.right) >> 1;
      rect.name = '';
      while (label(middle)) {
        let left = middle, right = middle;
        while (label(left - 1)) left--;
        while (label(right + 1)) right++;
        rect.name += lettersOf(rows, ++rect.bottom, left, right);
        rect.x = Math.min(rect.x, left); rect.right = Math.max(rect.right, right);
      }
      // Its box has a blank row under the name, where a line may leave it.
      rect.bottom++;
      found.push(rect);
    }
  }
  return found;
}

/** Mermaid 13's edges, read by following each connector from its box. `possible` holds the pairs of merged lines. */
export function mermaidEdges({ rows, at, role, rects }, { er = false } = {}) {
  // A number on an architecture's line is a label.
  const line = (x, y) => role(x, y) === 'c' && !digit.test(at(x, y));
  const onSide = new Map();
  for (const rect of rects) {
    for (let x = rect.x; x <= rect.right; x++) for (const y of [rect.y, rect.bottom]) add(x, y, rect);
    for (let y = rect.y + 1; y < rect.bottom; y++) for (const x of [rect.x, rect.right]) add(x, y, rect);
  }
  // A line may also reach a figure itself, inside the box its name widens.
  for (const rect of rects) for (const [x, y] of rect.cells ?? []) add(x, y, rect);
  function add(x, y, rect) {
    const key = y * 4096 + x, before = onSide.get(key);
    if (!before || (rect.right - rect.x) * (rect.bottom - rect.y) < (before.right - before.x) * (before.bottom - before.y)) onSide.set(key, rect);
  }
  const sideAt = (x, y) => onSide.get(y * 4096 + x);
  const isMark = (x, y) => line(x, y) && markOf(at(x, y), er) !== undefined;
  // The box a step from (x, y) in direction d arrives at: a node always, a frame unless the line runs on through its side.
  const arrives = (x, y, d) => {
    const rect = sideAt(x + dx[d], y + dy[d]);
    if (!rect) return undefined;
    if (rect.cells?.some(([cx, cy]) => cx === x + dx[d] && cy === y + dy[d])) return rect;
    if (rect.cells && line(x + dx[d], y + dy[d])) return undefined;
    const outside = { [UP]: y > rect.bottom, [DOWN]: y < rect.y, [LEFT]: x > rect.right, [RIGHT]: x < rect.x }[d];
    if (!outside) return rect.frame && !((arms.get(at(x + dx[d], y + dy[d])) ?? 0) & d) ? rect : undefined;
    return !rect.frame || !((arms.get(at(x + dx[d], y + dy[d])) ?? 0) & d) ? rect : undefined;
  };
  const joins = (x, y, d) => line(x + dx[d], y + dy[d]) && ((arms.get(at(x + dx[d], y + dy[d])) ?? 0) & back[d]) !== 0;
  const endMark = (x, y, d) => {
    // A line from inside a group has its head in the group's side.
    const inSide = pointing.get(at(x + dx[d], y + dy[d]));
    if (isMark(x + dx[d], y + dy[d]) && (inSide === d || inSide === undefined)) return markOf(at(x + dx[d], y + dy[d]), er);
    // Read from the box outwards: a crow's foot has two marks, any other end one.
    let text = '';
    for (let i = 0; i < (er ? 2 : 1); i++) {
      const [cx, cy] = [x - dx[d] * i, y - dy[d] * i], mark = isMark(cx, cy) ? markOf(at(cx, cy), er) : undefined;
      if (mark === undefined) break;
      const way = pointing.get(at(cx, cy));
      // A line of one cell is the head of the end it points to.
      if (way === back[d] && arrives(cx, cy, back[d])) break;
      text += way === undefined || way === d ? mark : mark + '!';
    }
    return text;
  };
  const ends = [];
  rows.forEach((row, y) => row.forEach((glyph, x) => {
    const own = sideAt(x, y);
    if (!line(x, y) || own && !own.frame && !own.cells) return;
    for (const d of directions) {
      const rect = arrives(x, y, d);
      const open = arms.get(glyph) ?? 0;
      if (!rect || !(isMark(x, y) ? pointing.get(glyph) === d || pointing.get(glyph) === back[d] || pointing.get(glyph) === undefined && line(x - dx[d], y - dy[d]) : open & d)) continue;
      ends.push({ x, y, d, rect, mark: endMark(x, y, d) });
    }
  }));
  // A lollipop's ring stands by a name without a box.
  if (!er) rows.forEach((row, y) => row.forEach((glyph, x) => {
    if (glyph !== '○' || !line(x, y)) return;
    const d = directions.find(way => line(x - dx[way], y - dy[way]) && !line(x + dx[way], y + dy[way]));
    if (!d || arrives(x, y, d)) return;
    const [nx, ny] = [x + 2 * dx[d], y + 2 * dy[d]];
    let left = nx, right = nx;
    while (role(left - 1, ny) === 'L') left--;
    while (role(right + 1, ny) === 'L') right++;
    ends.push({ x, y, d, rect: { name: lettersOf(rows, ny, left, right) || '*' }, mark: 'o' });
  }));
  const key = (x, y, d) => (y * 4096 + x) * 16 + d, endAt = new Map(ends.map(end => [key(end.x, end.y, end.d), end]));
  const edges = [], possible = [];
  for (const end of ends) {
    // Leave the box: walk against the end's direction, both ways where a line joins another.
    const reached = new Map(), seen = new Set(), glyphs = [], stack = [[end.x, end.y, back[end.d], [], 0]];
    let steps = 0;
    while (stack.length && steps++ < 20000) {
      const [x, y, d, path, gap] = stack.pop();
      const state = key(x, y, d);
      if (seen.has(state)) continue;
      seen.add(state);
      if (!line(x, y)) {
        // A label on the line, with a blank before and after it, or a box's side the line runs through.
        if (role(x, y) === 'L' || role(x, y) === 'c' || at(x, y) === ' ' && gap < 3) { stack.push([x + dx[d], y + dy[d], d, path, at(x, y) === ' ' ? gap + 1 : 0]); }
        else if (sideAt(x, y)?.frame) stack.push([x + dx[d], y + dy[d], d, path, 0]);
        continue;
      }
      const glyph = at(x, y), mark = isMark(x, y);
      let open = mark ? d | back[d] : arms.get(glyph) ?? 0;
      // A line may turn at a crow's foot's ring or bar.
      if (mark && !joins(x, y, d)) open = directions.reduce((sum, way) => way !== back[d] && joins(x, y, way) ? sum | way : sum, d | back[d]);
      if (!(open & back[d]) && path.length) continue;
      const next = [...path, glyph];
      const ways = open === ALL ? [d] : directions.filter(way => open & way && (way !== back[d]));
      for (const way of ways) {
        const other = endAt.get(key(x, y, way));
        if (other && other !== end) { if (!reached.has(other)) reached.set(other, next); }
        else if (!other) stack.push([x + dx[way], y + dy[way], way, next, 0]);
      }
    }
    for (const [other, path] of reached) {
      if (ends.indexOf(other) < ends.indexOf(end)) continue;
      const edge = { from: end.rect.name, to: other.rect.name, start: end.mark, end: other.mark, line: lineOf(path) };
      (reached.size === 1 && !end.merged ? edges : possible).push(edge);
      if (reached.size > 1) other.merged = true;
    }
    if (reached.size > 1) end.merged = true;
  }
  return { edges, possible, ends: ends.length };
}

const shapeNames = (rows, shapes) => nameAll(rows, shapes.map(([x, y, width, height]) => ({ x, y, right: x + width - 1, bottom: y + height - 1 }))).map(rect => rect.name);

/** Diagramma's edges: `marks` is what the Exporter says of the scene, `{ shapes: [[x, y, width, height]], links: [{ from, to, points }] }`. */
export function diagrammaEdges(text, { shapes, links }, { er = false } = {}) {
  const rows = cellsOf(text), at = (x, y) => rows[y]?.[x] ?? ' ';
  const names = shapeNames(rows, shapes);
  return links.map(({ from, to, points }) => {
    const path = pathOf(points);
    const read = (cells, ahead) => {
      // The mark stands on the end's cell or beside it, in the box's side or just outside; a crow's foot's second mark after it.
      for (let i = 0; i < Math.min(3, cells.length) && i * 2 < cells.length; i++) {
        const glyph = at(...cells[i]), mark = markOf(glyph, er);
        if (mark === undefined) continue;
        const way = pointing.get(glyph);
        // The middle cell of a short line is the head of the end it points to.
        if (i * 2 === cells.length - 1 && way !== undefined && way !== ahead(cells, i)) continue;
        const second = er && cells[i + 1] ? markOf(at(...cells[i + 1]), er) ?? '' : '';
        return { mark: (way === undefined || way === ahead(cells, i) ? mark : mark + '!') + second, cell: cells[i] };
      }
      return { mark: '' };
    };
    const toward = (cells, i) => {
      const [a, b] = i + 1 < cells.length ? [cells[i + 1], cells[i]] : [cells[i], cells[i - 1] ?? cells[i]];
      const [sx, sy] = [Math.sign(b[0] - a[0]), Math.sign(b[1] - a[1])];
      return sx > 0 ? RIGHT : sx < 0 ? LEFT : sy > 0 ? DOWN : UP;
    };
    const start = read(path, toward), end = read([...path].reverse(), toward);
    // A loop so small that both ends see its one head has it at its end.
    if (start.cell && start.cell[0] === end.cell?.[0] && start.cell[1] === end.cell[1]) start.mark = '';
    return { from: names[from] ?? '*', to: names[to] ?? '*', start: start.mark, end: end.mark, line: lineOf(path.map(([x, y]) => at(x, y))) };
  });
}

/** The cells along a link's strokes. */
export function pathOf(points) {
  const path = [];
  for (let i = 0; i < points.length; i += 4) {
    let [x, y, x2, y2] = points.slice(i, i + 4);
    if (path.at(-1)?.[0] !== x || path.at(-1)?.[1] !== y) path.push([x, y]);
    while (x !== x2 || y !== y2) { x += Math.sign(x2 - x); y += Math.sign(y2 - y); path.push([x, y]); }
  }
  return path;
}

// Every glyph that could stand as a message's head, whether or not either side draws it: a wrong head must be read too.
const messageHeads = new Set('►◄▶◀▷◁✕×()↼⇀↽⇁');

/** Mermaid 13's messages (sequence, ZenUML), row by row: each run between two lifelines, a loop's two rows as one. */
export function mermaidMessages({ rows, at, role, rects }) {
  const column = new Map(), headers = new Set();
  for (const rect of [...rects].sort((a, b) => a.y - b.y)) {
    // A header: its lifeline hangs from the middle of its foot. The first box of a column names it.
    for (let x = rect.x + 1; x < rect.right; x++) {
      if (role(x, rect.bottom + 1) !== 'c' || !((arms.get(at(x, rect.bottom + 1)) ?? 0) & UP) || Math.abs(x - (rect.x + rect.right) / 2) > 1 || column.has(x)) continue;
      column.set(x, rect.name);
      headers.add(rect);
    }
  }
  rows.forEach((row, y) => row.forEach((glyph, x) => {
    // ZenUML's starter is a dot over its lifeline.
    if (glyph === '●' && role(x, y) === 'c' && !column.has(x) && role(x, y + 1) === 'c' && dotted.has(at(x, y + 1))) column.set(x, '*');
  }));
  const messages = [], heads = messageHeads;
  let loop;
  for (let y = 0; y < rows.length; y++) {
    for (let x = 0; x < rows[y].length; x++) {
      const flat = i => role(i, y) === 'c' && ((arms.get(at(i, y)) ?? 0) & (LEFT | RIGHT)) === (LEFT | RIGHT) && at(i, y) !== '┴' && at(i, y) !== '┬';
      const head = i => role(i, y) === 'c' && heads.has(at(i, y));
      if (!flat(x) && !(head(x) && (flat(x + 1) || (arms.get(at(x + 1, y)) ?? 0) & LEFT))) continue;
      const first = x;
      while (flat(x + 1) || head(x + 1)) x++;
      const [left, right] = [first - 1, x + 1], cells = rows[y].slice(first, x + 1);
      // An activation's heavy lifeline may stand a few cells beside its own.
      const lifeline = i => [0, 1, -1, 2, -2, 3, -3, 4, -4].map(offset => column.get(i + offset)).find(name => name !== undefined);
      const name = i => lifeline(i) ?? rects.find(rect => y >= rect.y && y <= rect.bottom && (i === rect.x || i === rect.right))?.name;
      const mark = i => heads.has(at(i, y)) ? markOf(at(i, y)) : '', disc = i => at(i, y) === '●' ? 'O' : '';
      const corner = role(right, y) === 'c' ? at(right, y) : '';
      if (corner === '┐' && name(left) !== undefined) loop = { from: name(left), to: name(left), start: disc(left) + mark(first), line: lineOf(cells) };
      else if (corner === '┘' && loop) { messages.push({ ...loop, end: disc(left) + mark(first) }); loop = undefined; }
      else if (name(left) !== undefined && name(right) !== undefined)
        messages.push({ from: name(left), to: name(right), start: disc(left) + mark(first), end: disc(right) + (x > first || !mark(first) ? mark(x) : ''), line: lineOf(cells) });
    }
  }
  return messages;
}

/** Diagramma's messages, in order, their ends from left to right as Mermaid 13's are read. */
export function diagrammaMessages(text, { shapes, links }) {
  const rows = cellsOf(text), at = (x, y) => rows[y]?.[x] ?? ' ';
  const names = shapeNames(rows, shapes);
  const heads = messageHeads;
  return links.map(({ from, to, points }) => {
    const [x1, y] = points, x2 = points[2], self = from === to;
    const end = (x, inward, row) => {
      let mark = '', disc = '';
      for (const i of [x - inward, x, x + inward]) if (!mark && heads.has(at(i, row))) mark = markOf(at(i, row));
      for (const i of [x - inward, x]) if (at(i, row) === '●') disc = 'O';
      return disc + mark;
    };
    const cells = [];
    for (let x = Math.min(x1, x2) + 1; x < Math.max(x1, x2); x++) cells.push(at(x, y));
    if (self) {
      const inward = Math.sign(x2 - x1) || 1;
      return { from: names[from], to: names[from], start: end(x1, inward, y), end: end(x1, inward, points.at(-1)), line: lineOf(cells) };
    }
    const ltr = x1 < x2, [left, right] = ltr ? [from, to] : [to, from];
    return { from: names[left] ?? '*', to: names[right] ?? '*', start: end(Math.min(x1, x2), 1, y), end: end(Math.max(x1, x2), -1, y), line: lineOf(cells) };
  });
}

const flip = edge => ({ from: edge.to, to: edge.from, start: edge.end, end: edge.start, line: edge.line });
const pairOf = edge => edge.from < edge.to || edge.from === edge.to && edge.start <= edge.end ? edge : flip(edge);
/** An edge as text: `A O>- -O B`. */
export const factOf = ({ from, to, start, end, line }) => `${from} ${start}${line}${end} ${to}`;
const ending = ({ start, end }) => `${start}|${end}`;
const same = (a, b) => ending(a) === ending(b) && (a.line === b.line || a.line === '?' || b.line === '?');

/** What differs between the edges read from the two drawings: `heads` and `lines` (Mermaid 13's -> ours), and how many could not be compared. */
export function compareEdges(expected, actual, possible = []) {
  const groups = list => Map.groupBy(list.map(pairOf), edge => edge.from + '\n' + edge.to);
  const [a, b, c] = [groups(expected), groups(actual), groups(possible)], heads = [], lines = [];
  let compared = 0, unread = 0;
  for (const pair of new Set([...a.keys(), ...b.keys()])) {
    const left = [...(a.get(pair) ?? [])], right = [...(b.get(pair) ?? [])], maybe = c.get(pair) ?? [];
    for (let i = right.length - 1; i >= 0; i--) {
      const match = left.findIndex(edge => same(edge, right[i]));
      if (match >= 0) { left.splice(match, 1); right.splice(i, 1); compared++; }
      else if (maybe.some(edge => same(edge, right[i]))) { right.splice(i, 1); compared++; }
    }
    // What is left over on both sides is one edge drawn two ways; on one side, an edge that could not be read on the other.
    while (left.length && right.length) {
      const edge = left.shift(), at = right.findIndex(other => ending(other) === ending(edge)), [other] = right.splice(Math.max(at, 0), 1);
      (at >= 0 ? lines : heads).push(`${factOf(edge)} -> ${factOf(other)}`);
      compared++;
    }
    unread += left.length + right.length;
  }
  return { compared, unread, heads, lines };
}

/** The same for messages, which come in order. */
export function compareMessages(expected, actual) {
  if (expected.length !== actual.length) return { compared: 0, unread: Math.max(expected.length, actual.length), heads: [], lines: [] };
  const heads = [], lines = [];
  let unread = 0;
  expected.forEach((edge, i) => {
    const other = actual[i];
    if (edge.from !== other.from || edge.to !== other.to) unread++;
    else if (ending(edge) !== ending(other)) heads.push(`${factOf(edge)} -> ${factOf(other)}`);
    else if (!same(edge, other)) lines.push(`${factOf(edge)} -> ${factOf(other)}`);
  });
  return { compared: expected.length - unread, unread, heads, lines };
}

// ---- one case -------------------------------------------------------------------------------------------------------

/** The types whose drawing joins things with lines. */
export const connected = new Set(['agentflow', 'architecture', 'block', 'c4', 'class', 'er', 'flowchart', 'requirement', 'sequence', 'state', 'usecase', 'zenuml']);
const timelines = new Set(['sequence', 'zenuml']);

/** Counts as `>2 O1`, in order. */
const listed = counts => [...counts].filter(([, n]) => n).sort(([a], [b]) => a < b ? -1 : 1).map(([name, n]) => name + n).join(' ');
const tally = names => { const counts = new Map(); for (const name of names) counts.set(name, (counts.get(name) ?? 0) + 1); return counts; };

/** Every mark on Mermaid 13's connectors, but for a class diagram's key under it (`─▷ inheritance`), and every line style they are drawn in. */
function mermaidGlyphs({ rows, at, role }, er) {
  const heads = [], lines = new Set();
  rows.forEach((row, y) => row.forEach((glyph, x) => {
    if (role(x, y) !== 'c' || /^[─┄][▷◆◇►○] /.test(row.slice(0, 3).join(''))) return;
    const mark = markOf(glyph, er), line = lineOf([glyph]);
    if (mark !== undefined) heads.push(mark);
    else if (line !== '?') lines.add(line);
  }));
  return { heads: listed(tally(heads)), lines: [...lines].sort().join('') };
}

/** The same of edges or messages as they were read: the marks at their ends and their line styles. */
const edgeGlyphs = edges => ({
  heads: listed(tally(edges.flatMap(edge => [edge.start, edge.end]).flatMap(end => end.replaceAll('!', '').startsWith('barb') ? [end] : [...end.replaceAll('!', '')]))),
  lines: [...new Set(edges.map(edge => edge.line).filter(line => line !== '?'))].sort().join(''),
});

/** The line and arrow glyphs of a whole drawing in reading order, for a type whose scene names no links (architecture). */
const drawnGlyphs = text => [...text.replace(/[▶►]/g, '►').replace(/[◀◄]/g, '◄').matchAll(/[─│┼├┤┬┴┌┐└┘►◄▲▼┄┆]/g)].map(([glyph]) => glyph).join('');

/**
 * What the ends and lines of one case differ in: `compared` and `unread` edges and `differences`, empty when they mean the same.
 * Where an edge could be read on one side only, the counts of every mark drawn and the line styles are compared too (`glyphs`).
 * `mermaid` is `{ text, styledRows }`, `diagramma` `{ text, marks }`.
 */
export function compareMarks(module, mermaid, diagramma) {
  if (module === 'architecture') {
    const [a, b] = [drawnGlyphs(mermaid.text), drawnGlyphs(diagramma.text)];
    return { compared: 0, unread: 0, differences: a === b ? {} : { drawn: true } };
  }
  const er = module === 'er', grid = mermaidGrid(mermaid.text, mermaid.styledRows);
  let result, ours, theirs;
  if (timelines.has(module)) {
    ours = diagrammaMessages(diagramma.text, diagramma.marks);
    result = compareMessages(theirs = mermaidMessages(grid), ours);
  } else {
    const { edges, possible } = mermaidEdges(grid, { er });
    ours = diagrammaEdges(diagramma.text, diagramma.marks, { er });
    result = compareEdges(edges, ours, possible);
  }
  const differences = {};
  if (result.heads.length) differences.heads = result.heads;
  if (result.lines.length) differences.lines = result.lines;
  if (result.unread) {
    const a = theirs ? edgeGlyphs(theirs) : mermaidGlyphs(grid, er), b = edgeGlyphs(ours);
    if (a.heads !== b.heads || a.lines !== b.lines) differences.glyphs = `${a.heads} ${a.lines} -> ${b.heads} ${b.lines}`;
  }
  return { compared: result.compared, unread: result.unread, differences };
}

// ---- the ASCII charset ----------------------------------------------------------------------------------------------

const wayNames = { [UP]: ' up', [RIGHT]: ' right', [DOWN]: ' down', [LEFT]: ' left' };
/**
 * Adds to `into` how the ASCII drawing writes each mark and each straight line of the Unicode one, cell for cell: `{ '> right': { '>': 3 } }`.
 * `connector` says which cells are connectors. A drawing laid out differently in ASCII, where a mark may take more cells, is left out.
 */
export function asciiMarks(into, text, ascii, connector, er = false) {
  const rows = cellsOf(text), plain = cellsOf(ascii);
  const at = (x, y) => plain[y]?.[x] ?? ' ', blank = (rows, x, y) => (rows[y]?.[x] ?? ' ') === ' ';
  if (rows.length !== plain.length) return false;
  // Only a mark of more than one cell may stand in a blank one.
  for (let y = 0; y < rows.length; y++)
    for (let x = Math.max(rows[y].length, plain[y].length) - 1; x >= 0; x--)
      if (blank(rows, x, y) !== blank(plain, x, y) && !'()'.includes(at(x, y))) return false;
  rows.forEach((row, y) => row.forEach((glyph, x) => {
    if (!connector(x, y)) return;
    const mark = markOf(glyph, er), line = lineOf([glyph]);
    if (mark === undefined && (line === '?' || !((arms.get(glyph) & (LEFT | RIGHT)) === 0 || (arms.get(glyph) & (UP | DOWN)) === 0))) return;
    const way = pointing.get(glyph);
    let written = at(x, y);
    // A mark of more than one cell: `|>`, `(+)`.
    if (mark === 'T') {
      const before = at(x - dx[way], y - dy[way]);
      if (before === (way === LEFT || way === RIGHT ? '|' : '-')) written = before + written;
    } else if (mark === '+') {
      const row = [-2, -1, 0, 1, 2].map(i => at(x + i, y)).join('');
      if (row.includes('(+)')) written = '(+)';
    }
    const name = mark !== undefined ? mark + (wayNames[way] ?? (mark === 'm' ? ' ' + glyph : '')) : `${line} ${arms.get(glyph) & (LEFT | RIGHT) ? 'across' : 'down'}`;
    const counts = into[name] ??= {};
    counts[written] = (counts[written] ?? 0) + 1;
  }));
  return true;
}

/**
 * The marks and lines the two write differently in ASCII, by the way each writes one most: `{ 'T right': '|> -> >' }`. A way only ours
 * has, now and then, counts too: `{ '+': '(+) -> +' }`.
 */
export function compareAscii(mermaid, diagramma) {
  const most = counts => Object.entries(counts).sort((a, b) => b[1] - a[1])[0][0], differences = {};
  for (const name of Object.keys(mermaid).sort()) {
    if (!diagramma[name]) continue;
    const other = most(mermaid[name]) !== most(diagramma[name]) ? most(diagramma[name]) : Object.keys(diagramma[name]).filter(way => !(way in mermaid[name])).sort().join(' ');
    if (other) differences[name] = `${most(mermaid[name])} -> ${other}`;
  }
  return differences;
}

/** The cells our links' lines and ends stand in. */
export function linkCells({ links }) {
  const cells = new Set();
  for (const { points } of links) for (const [x, y] of pathOf(points)) cells.add(y * 4096 + x);
  return (x, y) => cells.has(y * 4096 + x);
}
