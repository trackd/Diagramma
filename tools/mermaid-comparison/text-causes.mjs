// Which ruling (deliberate-differences.json) explains a text drawing that differs from Mermaid 13's, decided case by case from the two
// drawings and never by type: what the ruling is about is taken out of both, and what is left must say the same (text-meaning.mjs). A
// difference no rule explains needs a reason written by hand, and one with neither fails the check.

const letters = text => [...text.matchAll(/[\p{L}\p{N}]/gu)].map(([c]) => c);
const same = (a, b) => letters(a).sort().join('') === letters(b).sort().join('');
/** Whether `b` writes every letter `a` does, as often. */
function within(a, b) {
  const counts = new Map();
  for (const c of letters(b)) counts.set(c, (counts.get(c) ?? 0) + 1);
  return letters(a).every(c => { const n = counts.get(c) ?? 0; counts.set(c, n - 1); return n > 0; });
}
const rows = text => text.split('\n');

/** The version line: `v` and the version of who drew it, and nothing else. */
const info = (mermaid, ours) => /\bv\d+\.\d+\.\d+\b/.test(mermaid) && /\bv\d+\.\d+\.\d+\b/.test(ours)
  && same(mermaid.replace(/\bv\d+\.\d+\.\d+\b/, ''), ours.replace(/\bv\d+\.\d+\.\d+\b/, ''));

/**
 * Both draw the same boxes, with a number in one too small for its name and a row `1  A / b  5` for it under the drawing: the path is taken
 * out of the row and the number out of the box, since what follows can change which boxes are numbered. Mermaid 13 numbers the second item
 * of a name (`a@2`), also one without a name, and writes no 0, which ours writes where the source does.
 */
function treemap(mermaid, ours, { source }) {
  const read = text => {
    const drawn = rows(text), bottom = drawn.findLastIndex(row => /[┘╯]/.test(row));
    let drawing = drawn.slice(0, bottom + 1).join('\n'), written = '';
    for (const row of drawn.slice(bottom + 1)) {
      const key = /^\s*(\d+)  (.*)$/.exec(row);
      if (key) drawing = drawing.replace(new RegExp(`(?<=│ *)${key[1]}(?= *│)`), '');
      written += '\n' + (key ? key[2].split(' / ').at(-1) : row).trimEnd();
    }
    return drawing + written;
  };
  const own = text => text.replace(/@\d+(?=\s|$)/gm, '');
  let zeros = 0;
  const listed = read(ours).replace(/  0$/gm, () => { zeros++; return ''; });
  return zeros <= [...source.matchAll(/["']\s*[:,]\s*[0._]+(?![\d,])/g)].length && same(own(read(mermaid)), listed);
}

/**
 * A card's data is written `key: value`; Mermaid 13 writes a ticket and an assignee bare, draws a priority as the card's side and leaves
 * one it does not know out.
 */
const kanban = (mermaid, ours) => {
  const values = rows(ours).map(row => row.replace(/(?<=│\s*)(ticket|assigned):/g, '').replace(/(?<=│\s*)priority: [^│]*?(?=\s*│)/g, '')).join('\n');
  return same(mermaid, values);
};

/**
 * A field whose label does not fit is lettered, and its bits and its label written under the packet; Mermaid 13 cuts the label (`…`). Both
 * write the first and the last bit of a field, over the row or in the box.
 */
function packet(mermaid, ours) {
  const bits = text => new Set([...text.matchAll(/\d+/g)].map(([n]) => n));
  const drawn = rows(mermaid), over = drawn.filter((row, y) => /[┌]/.test(drawn[y + 1] ?? '')).join('\n');
  const labels = drawn.filter((row, y) => !/[┌]/.test(drawn[y + 1] ?? '')).join('\n');
  const legend = new Set([...ours.matchAll(/^([A-Z]+): \d+-\d+ /gm)].map(([, key]) => key));
  // The letters of a box that stands for a label below, and the bits of every field, are not labels.
  const ranges = rows(ours).filter(row => /│\s*\d+(-\d+)?\s*│/.test(row) && !/\p{L}/u.test(row)).join('\n') + '\n' + [...ours.matchAll(/^[A-Z]+: (\d+-\d+) /gm)].map(([, range]) => range).join('\n');
  const named = rows(ours).filter(row => !ranges.includes(row) || !row.trim())
    .map(row => row.replace(/^([A-Z]+): \d+-\d+ /, '').replace(/(?<=│\s*)([A-Z]+)(?=\s*│)/g, key => legend.has(key) ? '' : key)).join('\n');
  const [theirs, own] = [bits(over), bits(ranges)];
  return [...theirs].every(n => own.has(n)) && within(labels, named) && (labels.includes('…') || same(labels, named));
}

/** Mermaid 13 cuts a relation's label where its grid has no room for it (`2: Calls…`): the rest of ours is the same. */
function c4(mermaid, ours) {
  const text = ours.replace(/[│┆┄─▲▼◀▶]/g, ' ').replace(/\s+/g, ' ');
  const cut = [...mermaid.matchAll(/((?:\S+ )*\S+?) ?…/g)].map(([, start]) => start.replace(/^.*[│◄►▲▼─] ?/, '').trim());
  let rest = ours;
  for (const start of cut) {
    const at = text.indexOf(start);
    if (at < 0) return false;
  }
  return cut.length > 0 && within(mermaid, rest);
}

/** A fragment's guard of more than one line stands inside the frame, not on its border: without the guards the order is the same. */
const zenuml = (mermaid, ours, { differences }) => {
  const guard = /\[[^\]]*\n[^\]]*\]/g, words = text => (text.match(/[\p{L}\p{N}]+/gu) ?? []);
  const guards = new Set((ours.match(guard) ?? []).flatMap(words));
  // Below the participants' names, which each side writes over as many rows as it likes.
  const order = text => words(text.slice(text.search(/[└╰]/))).filter(word => !guards.has(word) && !/^(alt|loop|opt|par|critical)$/.test(word)).join(' ');
  return differences.order === true && guards.size > 0 && order(mermaid) === order(ours);
};

/** The front matter's title stands over the drawing, once, where Mermaid 13's text has none. */
function title(mermaid, ours, { source }) {
  const written = /^---\r?\n(?:[\s\S]*?\n)?title: *(.*?)\r?\n(?:[\s\S]*?\n)?---/.exec(source)?.[1];
  return !!written && ours.split(written).length === 2 && ours.startsWith(written) && !mermaid.includes(written) && same(mermaid, ours.slice(written.length));
}

const titled = ['front-matter title in text', title];
const rules = {
  info: [['info text', info]], treemap: [['treemap text', treemap]], kanban: [['kanban `key: value`', kanban], titled], block: [titled], sankey: [titled],
  packet: [['narrow packet field', packet]], c4: [['labels Mermaid 13\'s text cuts', c4]], zenuml: [['ZenUML text guards of more than one line', zenuml]],
};

const escaped = text => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
/** The types and names of the assignments `Type name =`, with comments and line ends between them. */
const typed = source => [...source.replace(/\/\/.*|\/\*[\s\S]*?\*\//g, ' ').matchAll(/([\p{L}\w]+|"(?:[^"\\\n]|\\.)*")\s+([\p{L}\w]+|"(?:[^"\\\n]|\\.)*")\s*=/gu)]
  .map(([, ...names]) => names.map(name => name.replace(/^"|"$/g, '').replace(/\\(.)/g, '$1')));
const named = { amp: '&', lt: '<', gt: '>', quot: '"' };
const decoded = text => text.replace(/<br\s*\/?>|\\n/gi, ' ').replace(/#(\d+);/g, (_, code) => String.fromCodePoint(+code)).replace(/[#&](amp|lt|gt|quot);/g, (_, name) => named[name]);
/**
 * What each ruling that holds for several types takes out of the two drawings, in turn. Together they must explain the whole difference; the
 * ones that changed something name it.
 */
const general = [
  ['front-matter title in text', (mermaid, ours, source) => {
    const written = /^---\r?\n(?:[\s\S]*?\n)?title: *(.*?)\r?\n(?:[\s\S]*?\n)?---/.exec(source)?.[1], first = rows(ours)[0].trim();
    return [mermaid, written && same(written, first) && !rows(mermaid)[0].includes(first) ? ours.slice(ours.indexOf('\n')) : ours];
  }],
  ['character codes and breaks in text', (mermaid, ours) => [decoded(mermaid), ours]],
  ['ZenUML type of an assigned result', (mermaid, ours, source) => [mermaid, /^\s*zenuml/m.test(source) ? typed(source).reduce((text, [type, name]) =>
    text.replace(new RegExp(`(?<=[┄\\s])${escaped(name)}:${escaped(type)}(?=[┄\\s])`, 'u'), name), ours) : ours]],
  ['ZenUML assignment to its own participant', (mermaid, ours, source) => [mermaid, /^\s*zenuml/m.test(source) ? ours.replace(/(\d+\. )\w+(:\w+)? = /g, '$1') : ours]],
  ['`autonumber 0`', (mermaid, ours, source) => /^\s*autonumber 0/m.test(source) ? [mermaid, ours].map(text => text.replace(/\b\d+\. /g, '')) : [mermaid, ours]],
];

/** The ruling that explains a case's difference, or undefined. */
export function causeOf(result) {
  const own = rules[result.module]?.find(([, holds]) => holds(result.mermaid, result.diagramma, result))?.[0];
  if (own) return own;
  let drawn = [result.mermaid, result.diagramma];
  const names = [];
  for (const [name, take] of general) {
    const next = take(...drawn, result.source);
    if (!same(next[0], drawn[0]) || !same(next[1], drawn[1])) names.push(name);
    drawn = next;
  }
  // Mermaid 13 cuts a label at the width of its box; ours has every letter of it, and more.
  if (drawn[0].includes('…') && !result.source.includes('…') && within(...drawn)) return ['labels Mermaid 13\'s text cuts', ...names].join(', ');
  return names.length && same(...drawn) ? names.join(', ') : undefined;
}
