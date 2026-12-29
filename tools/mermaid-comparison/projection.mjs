// Semantic projection: the facts of a diagram that must mean the same in Mermaid 13 and Diagramma
// (docs/internal/release-plan.md, "Same meaning"). Each side is reduced to named fact lists of canonical strings:
// Mermaid from `prepare(source).parse.model`, Diagramma from the exporter's `--project` output (scene parts with
// boxes, and the chart model for charts). Lists are compared as multisets, except lists named in ORDERED, which
// must also agree in order. Coordinates, sizes, colors and fonts are never facts.
//
// Not yet projected (no public Diagramma surface): arrow and line kinds, node shapes, authored styling and classes,
// and diagram direction. Those need a projection over Diagramma's syntax tree.

import { emojiGlyph, resolveEmoji } from './zenuml-emoji.mjs';

export const ORDERED = new Set(['messages', 'tasks', 'periods', 'columns', 'fields', 'commits', 'rules', 'causes', 'rows']);

// Mermaid 13's named references (core/text/entities.ts); others stay as written.
const named = { amp: '&', lt: '<', gt: '>', quot: '"', nbsp: '\u00a0', shy: '\u00ad', copy: '©', reg: '®', deg: '°', plusmn: '±', times: '×',
  divide: '÷', middot: '·', sect: '§', para: '¶', pound: '£', yen: '¥', cent: '¢', laquo: '«', raquo: '»', apos: "'", trade: '™', bull: '•',
  hellip: '…', ndash: '–', mdash: '—', lsquo: '‘', rsquo: '’', ldquo: '“', rdquo: '”', euro: '€', larr: '←', rarr: '→', uarr: '↑',
  darr: '↓', harr: '↔', rArr: '⇒', lArr: '⇐', hArr: '⇔', ne: '≠', le: '≤', ge: '≥', infin: '∞', check: '✓', hearts: '♥', colon: ':',
  semi: ';', vert: '|', verbar: '|', lpar: '(', rpar: ')', lsqb: '[', rsqb: ']', lcub: '{', rcub: '}', num: '#', excl: '!', quest: '?',
  commat: '@', equals: '=', plus: '+', comma: ',', period: '.', sol: '/', bsol: '\\', grave: '`', lowbar: '_', percnt: '%', dollar: '$',
  ast: '*' };
// The legacy names count without `;` too, unless a letter, digit or `=` follows, as in a link's `&copy=1`.
export const decode = value => String(value ?? '').replace(/&(amp|lt|gt|quot|nbsp|shy|copy|reg|deg|plusmn|times|divide|middot|sect|para|pound|yen|cent|laquo|raquo)(?!\w*;|=)/g, '&$1;').replace(/&#x([0-9a-f]+);|&#(\d+);|&([a-z]+);/gi,
  (all, hex, decimal, name) => hex ? String.fromCodePoint(parseInt(hex, 16)) : decimal ? String.fromCodePoint(Number(decimal)) : (Object.hasOwn(named, name) ? named[name] : all));
/**
 * Decoded, whitespace-normalized text: `<br>` and newlines become spaces, the tags Mermaid 13 draws (core text/label.ts) and
 * invisible control characters are dropped (NEL is laid out as a space); any other tag, such as `<span>`, is shown as written.
 */
export const text = value => decode(String(value ?? '').replace(/(?<!&)#(\d+);/g, (all, code) => String.fromCodePoint(Number(code))).replace(/(?<!&)#([a-z]\w*);/gi, '&$1;').replace(/<br\s*\/?>/gi, ' ').replace(/<(?!\/?(?:br|b|strong|i|em|u|ins|s|strike|del|sub|sup|a)[\s/>])/gi, '&lt;').replace(/<\/?[a-z][^>]*>/gi, '')).replace(/\x85/g, ' ').replace(/[\0-\x08\x0e-\x1f\x7f-\x9f]/g, '').replace(/\s+/g, ' ').trim();
const number = value => {
  const n = Number(value);
  return Number.isFinite(n) ? String(Math.round(n * 1e6) / 1e6) : String(value);
};

// ---------- Diagramma: generic graph facts from scene parts ----------

const area = box => Math.max(0, box[2] - box[0]) * Math.max(0, box[3] - box[1]);
const inside = (outer, inner) => {
  const cx = (inner[0] + inner[2]) / 2, cy = (inner[1] + inner[3]) / 2;
  return outer[0] <= cx && cx <= outer[2] && outer[1] <= cy && cy <= outer[3];
};

/** Parts with a stable key (authored id, else text), and each part's innermost enclosing group. */
export function graph(raw) {
  // An untitled embedded diagram's block is named by its id, as Mermaid 13 labels it.
  const untitled = new Set((raw.embeds ?? []).filter(block => !block.title).map(block => block.id));
  const parts = (raw.parts ?? []).map((part, index) => ({ ...part, index, key: part.id || text(part.text) || `#${index}` }))
    .map(part => part.kind === 'Node' && !part.text && untitled.has(part.id) ? { ...part, text: part.id } : part);
  const groups = parts.filter(part => part.kind === 'Group');
  for (const part of parts) {
    if (part.kind !== 'Node' && part.kind !== 'Group') continue;
    let best;
    for (const group of groups) {
      if (group === part || !inside(group.box, part.box) || area(group.box) <= area(part.box)) continue;
      if (!best || area(group.box) < area(best.box)) best = group;
    }
    part.parent = best;
  }
  return parts;
}

const endpoint = (parts, index) => parts[index]?.key ?? '?';

// ---------- facts per type ----------

const nested = (statements, visit) => {
  for (const statement of statements ?? []) {
    visit(statement);
    for (const section of statement.sections ?? []) nested(section.statements, visit);
    if (statement.statements) nested(statement.statements, visit);
  }
};

// Mermaid's model holds labels as written. How one is drawn (core text/label-source.ts, label.ts): a quoted markdown
// string, one its parser marked, or any label under `markdownAlwaysOn` (the default of er, requirement, kanban,
// architecture, mindmap and state) is markdown, of which only the text is a fact; a written `\n` breaks the line in
// every label, outside `$$` math.
const escapable = /[!-/:-@[-`{-~]/;
const drawnTag = /<\/?(?:br|b|strong|i|em|u|ins|s|strike|del|sub|sup|a)(?:\s[^<>]*)?\/?>/iy;
const mdLink = /\[((?:[^[\]\\`]|\\.|`[^`]+`)+)\]\([ \t]*(?:<[^<>\n]+>|(?:[^\s()\\]|\\.|\([^\s()]*\))+)(?:[ \t]+(?:"[^"\n]*"|'[^'\n]*'))?[ \t]*\)/y;
/** Escapes drawn text, so that `text` reads it back as it is. */
const literal = value => value.replace(/&/g, '&amp;').replace(/</g, '&lt;');
const at = (pattern, source, index) => { pattern.lastIndex = index; return pattern.exec(source); };

/** One line of markdown without its marks; text from code spans, escapes and tags Mermaid does not draw is escaped, so that `text` keeps it. */
function markdownLine(source) {
  let result = '', bold = false, italic = false;
  for (let index = 0; index < source.length;) {
    const character = source[index], next = source[index + 1] ?? '';
    if (character === '\\' && escapable.test(next)) { result += literal(next); index += 2; continue; }
    if (character === '`') {
      const end = source.indexOf('`', index + 1);
      if (end > index + 1) { result += literal(source.slice(index + 1, end)); index = end + 1; continue; }
    }
    if (character === '!' && next === '[') { result += '!['; index += 2; continue; }
    if (character === '[') {
      const link = at(mdLink, source, index);
      if (link) { result += markdownLine(link[1]); index += link[0].length; continue; }
    }
    if (character === '<') {
      const tag = at(drawnTag, source, index);
      if (tag) { result += tag[0]; index += tag[0].length; continue; }
      // Any other `<`, such as `<br//>` or a tag cut by a line break, is drawn as written.
      result += '&lt;'; index++; continue;
    }
    if (character === '*' || character === '_') {
      const double = next === character, length = double ? 2 : 1, before = source[index - 1] ?? ' ', after = source[index + length] ?? ' ';
      const opening = double ? !bold : !italic;
      const mark = opening ? after.trim() !== '' && source.includes(character.repeat(length), index + length + 1) : before.trim() !== '';
      if (mark && !(character === '_' && /\w/.test(before) && /\w/.test(after))) {
        if (double) bold = !bold; else italic = !italic;
        index += length;
        continue;
      }
    }
    result += character;
    index++;
  }
  return result;
}

/** Markdown lines as drawn: blank lines go, and `- ` or `* ` starts a bullet, `•` or, indented more than the item before, `◦`. */
function markdownLines(source) {
  const lines = source.split(/<br\s*\/?>|\r\n?|\n/i).filter(line => line.trim() !== '');
  const common = Math.min(...lines.map(line => line.length - line.trimStart().length));
  let top;
  return lines.map(line => {
    const bullet = /^([ \t]*)[-*] +(?=\S)/.exec(line = line.slice(common));
    if (!bullet) return markdownLine(line);
    const nested = top !== undefined && bullet[1].length > top;
    if (!nested) top = bullet[1].length;
    return (nested ? '◦ ' : '• ') + markdownLine(line.slice(bullet[0].length));
  }).join('<br>');
}

/** The text of a label as Mermaid 13 draws it under the source's resolved configuration, still with its tags and references. */
export const labels = (config = {}) => (value, marked = false) => {
  let source = String(value ?? '');
  const quoted = marked ? /^\s*`([\s\S]*)`\s*$/.exec(source) : /^"`([^`]*)`"$/.exec(source.trim());
  if (quoted) source = quoted[1];
  source = source.replace(/\$\$[\s\S]*?\$\$|\\n/gi, match => match.length > 2 ? match : '<br>');
  return marked || quoted || config.markdownAlwaysOn ? markdownLines(source) : source;
};
/** A label's drawn text as a fact: `labels`, then `text`. */
const reader = config => { const label = labels(config); return (value, marked) => text(label(value, marked)); };
// Font Awesome references (`fa:fa-camera`) in a mindmap are icons, not text. Flowchart shows them as written, as Mermaid 13 does.
const icons = value => String(value ?? '').replace(/fa[bdklrs]?:fa-[\w-]+/g, '');
// Shapes Mermaid draws without their label.
const unlabeled = new Set(['sm-circ', 'small-circle', 'start', 'framed-circle', 'stop', 'fr-circ', 'f-circ', 'filled-circle', 'junction', 'fork', 'join']);

const flowchart = {
  mermaid(model, config) {
    const read = reader(config), label = (value, type) => read(value, type === 'markdown');
    let subgraphs = model.subgraphs ?? [];
    let vertices = model.vertices, edges = model.edges.filter(edge => edge.stroke !== 'invisible' || edge.text);
    // A collapsed subgraph is drawn as one node; edges to its contents end at it.
    for (const group of subgraphs.filter(group => group.metadata?.view === 'collapsed')) {
      const inside = new Set(group.nodes);
      vertices = vertices.filter(vertex => !inside.has(vertex.id) && vertex.id !== group.id)
        .concat({ id: group.id, text: group.title, labelType: group.labelType });
      edges = edges.map(edge => ({ ...edge, start: inside.has(edge.start) ? group.id : edge.start, end: inside.has(edge.end) ? group.id : edge.end }))
        .filter(edge => !(edge.start === group.id && edge.end === group.id));
      subgraphs = subgraphs.filter(other => other !== group).map(other => ({ ...other, nodes: other.nodes.filter(node => !inside.has(node)) }));
    }
    const ids = new Set(subgraphs.map(group => group.id)), drawn = new Set(vertices.map(vertex => vertex.id));
    const title = new Map(subgraphs.map(group => [group.id, label(group.title, group.labelType)]));
    // Innermost subgraph of each member: Mermaid lists every descendant in an enclosing subgraph.
    const parent = new Map();
    for (const group of [...subgraphs].sort((a, b) => b.nodes.length - a.nodes.length))
      for (const node of group.nodes) parent.set(node, group.id);
    const endpoint = id => ids.has(id) ? title.get(id) : id;
    return {
      nodes: vertices.filter(vertex => !ids.has(vertex.id))
        .map(vertex => `${vertex.id}=${unlabeled.has(vertex.type) ? '' : label(vertex.text, vertex.labelType)}`),
      groups: subgraphs.map(group => title.get(group.id)),
      // The words behind an `accTitle:` in a subgraph are listed as its node, though none is made or drawn.
      members: [...parent].filter(([node]) => ids.has(node) || drawn.has(node)).map(([node, group]) => `${title.get(group)}∋${endpoint(node)}`),
      edges: edges.map(edge => edge.stroke === 'invisible' || /^(arrow_open|double)/.test(edge.type ?? '')
        ? `${[endpoint(edge.start), endpoint(edge.end)].sort().join('---')}:${label(edge.text, edge.labelType)}`
        : `${endpoint(edge.start)}->${endpoint(edge.end)}:${label(edge.text, edge.labelType)}`),
      // A `click` on a name that nothing has stays in the model, though nothing is drawn that it could be on.
      links: (model.links ?? []).filter(link => ids.has(link.id) || drawn.has(link.id)).map(link => `${link.id}=${link.url ?? link.href}`),
      tooltips: (model.tooltips ?? []).filter(([id]) => ids.has(id) || drawn.has(id)).map(([id, tip]) => `${id}=${text(tip)}`),
      ...embeds(model.embeds, value => label(value)),
    };
  },
  diagramma(raw) {
    const parts = graph(raw);
    // Part text is display text: escaped so `text` keeps a literal `<b>`.
    const shown = part => text(literal(String(part.text ?? '')));
    const key = part => part?.kind === 'Group' ? shown(part) : part?.key ?? '?';
    return {
      nodes: parts.filter(part => part.kind === 'Node').map(part => `${part.key}=${shown(part)}`),
      groups: parts.filter(part => part.kind === 'Group').map(shown),
      members: parts.filter(part => (part.kind === 'Node' || part.kind === 'Group') && part.parent).map(part => `${shown(part.parent)}∋${key(part)}`),
      // Double-headed arrows are not distinguishable from plain lines in the scene; both count as undirected.
      edges: parts.filter(part => part.kind === 'Edge').map(part => part.directed
        ? `${key(parts[part.from])}->${key(parts[part.to])}:${shown(part)}`
        : `${[key(parts[part.from]), key(parts[part.to])].sort().join('---')}:${shown(part)}`),
      links: parts.filter(part => part.link).map(part => `${part.key}=${part.link}`),
      tooltips: parts.filter(part => part.tooltip).map(part => `${part.key}=${text(part.tooltip)}`),
      ...embeds(raw.embeds, text),
    };
  },
};

const sequence = {
  mermaid(model, config) {
    const label = reader(config);
    const messages = [], notes = [], fragments = [];
    nested(model.statements, statement => {
      if (statement.kind === 'message') {
        const reverse = /_reverse(_dotted)?$/.test(statement.arrow ?? '');
        const [from, to] = reverse ? [statement.to, statement.from] : [statement.from, statement.to];
        messages.push(`${from}->${to}:${label(statement.text)}`);
      } else if (statement.kind === 'note') notes.push(label(statement.text));
      else if (statement.kind === 'fragment')
        // Mermaid draws `par_over` with the `par` tab (diagram-sequence layout/rows.ts TAB).
        fragments.push(`${statement.fragment === 'par_over' ? 'par' : statement.fragment} ${label(statement.sections?.[0]?.label)}`.trim());
      else if (statement.kind === 'rect') fragments.push('rect');
    });
    return {
      participants: model.participants.map(participant => `${participant.id}=${label(participant.label)}`),
      messages, notes, fragments,
      // A box with no participants is not drawn (diagram-sequence layout/columns.ts shownBoxes).
      boxes: (model.boxes ?? []).filter(box => box.participants.length).map(box => label(box.label ?? box.title)),
    };
  },
  diagramma(raw) {
    const parts = graph(raw);
    const fragment = part => /^(loop|alt|opt|par|par_over|critical|break|rect)(\s|$)/.test(text(part.text));
    return {
      participants: parts.filter(part => part.kind === 'Node').map(part => `${part.key}=${text(part.text)}`),
      // autonumber is drawn as a "1. " prefix rather than Mermaid's numbered badge.
      messages: parts.filter(part => part.kind === 'Edge')
        .map(part => `${endpoint(parts, part.from)}->${endpoint(parts, part.to)}:${text(part.text).replace(/^\d+(?:\.\d+)*\.(?:\s|$)/, '')}`),
      notes: parts.filter(part => part.kind === 'Note').map(part => text(part.text)),
      fragments: parts.filter(part => part.kind === 'Group' && fragment(part)).map(part => text(part.text)),
      boxes: parts.filter(part => part.kind === 'Group' && !fragment(part)).map(part => text(part.text)),
    };
  },
};

const pseudo = { start: '[*]', end: '[*]' };
const bare = new Set(['fork', 'join', 'choice']);
// One description is the state's label; several are drawn under its id.
const stateLabel = (item, label) => bare.has(item.kind) ? ''
  : item.descriptions?.length === 1 ? label(item.descriptions[0], item.markdown?.includes(0))
    // Several descriptions: the first titles the box and the rest are listed below it; the id is not drawn
    // (diagram-state layout/prepare.ts, `described` shape).
    : item.descriptions?.length > 1 ? item.descriptions.map((value, index) => label(value, item.markdown?.includes(index))).join(' ').trim()
    // An embedded diagram's block is drawn under its title (ADR-15).
    : item.kind === 'embed' && item.title ? label(item.title) : label(item.label ?? item.id);
// Embedded diagram blocks (ADR-15), when there are any: id, title, folded. Their inner diagrams are not the host's facts.
const embeds = (list, label) => list?.length ? { embeds: list.map(block => `${block.id}=${label(block.title ?? '')}${block.folded ? ' folded' : ''}`) } : {};
const state = {
  mermaid(model, config) {
    const label = reader(config);
    const kinds = new Map(model.states.map(item => [item.id, item.kind]));
    const key = id => pseudo[kinds.get(id)] ?? id;
    const composite = new Set(model.states.filter(item => item.kind === 'composite').map(item => item.id));
    const regionOf = new Map((model.regions ?? []).map(region => [region.id, region.parent]));
    const parentOf = item => regionOf.get(item.parent) ?? item.parent;
    return {
      states: model.states.filter(item => !composite.has(item.id) && !pseudo[item.kind]).map(item => `${item.id}=${stateLabel(item, label)}`),
      composites: model.states.filter(item => composite.has(item.id)).map(item => `${item.id}=${label(item.descriptions?.[0] ?? item.id, item.markdown?.includes(0))}`),
      members: model.states.filter(item => item.parent && !pseudo[item.kind]).map(item => `${parentOf(item)}∋${item.id}`),
      transitions: model.transitions.map(edge => `${key(edge.from)}->${key(edge.to)}:${label(edge.label)}`),
      notes: (model.notes ?? []).map(note => label(note.text)),
      ...embeds(model.embeds, label),
    };
  },
  diagramma(raw) {
    const parts = graph(raw);
    const key = part => part && !part.id && ['start', 'end'].includes(part.text) ? '[*]' : part?.key ?? '?';
    const named = parts.filter(part => part.kind === 'Group' && part.id);
    return {
      states: parts.filter(part => part.kind === 'Node' && part.id).map(part => `${part.key}=${text(part.text)}`),
      composites: named.map(part => `${part.key}=${text(part.text)}`),
      members: parts.filter(part => (part.kind === 'Node' || part.kind === 'Group') && part.id && part.parent).map(part => {
        let group = part.parent;
        while (group && !group.id) group = group.parent;
        return group ? `${group.key}∋${part.key}` : null;
      }).filter(Boolean),
      transitions: parts.filter(part => part.kind === 'Edge').map(part => `${key(parts[part.from])}->${key(parts[part.to])}:${text(part.text)}`),
      notes: parts.filter(part => part.kind === 'Note').map(part => text(part.text)),
      ...embeds(raw.embeds, text),
    };
  },
};

// Mermaid draws `~T~` as `<T>`; the `*`/`$` classifiers are emphasis (italic, underline), not text.
const generic = value => {
  const source = String(value ?? '');
  let result = '', depth = 0;
  for (let index = 0; index < source.length; index++) {
    const character = source[index];
    if (character !== '~') { result += character; continue; }
    // A leading `~` is the package-visibility marker, not a generic.
    const opens = index > 0 && /\w/.test(source[index + 1] ?? '') && source[index - 1] !== '~' && (depth === 0 || /\w/.test(source[index - 1] ?? ''));
    if (opens) { result += '<'; depth++; } else if (depth > 0) { result += '>'; depth--; } else result += '~';
  }
  return result;
};
const member = (item, label) => {
  if (item.kind === 'method')
    return label(`${item.visibility ?? ''}${genericType(item.name)}(${genericType(item.parameters ?? '')})${item.returnType ? ' : ' + genericType(item.returnType) : ''}`);
  // A member's own markdown string stands behind its visibility.
  return /^"`[^`]*`"$/.test(item.name) ? (item.visibility ?? '') + label(item.name) : label(`${item.visibility ?? ''}${genericType(item.name)}`);
};
/** How many of a box's lines are its name: as many as make the name Mermaid's model holds (`expected`, as `id=name`), else one. */
const nameLines = (key, lines, expected) => {
  const name = expected?.find(value => value.startsWith(`${key}=`))?.slice(key.length + 1);
  for (let count = 2; name && count <= lines.length; count++) if (lines.slice(0, count).join(' ') === name) return count;
  return 1;
};
const classDiagram = {
  mermaid(model, config) {
    const label = reader(config);
    // Each lollipop has its own interface, beside the class it is on. A class may have the id of one (`interface0`).
    const interfaces = new Map((model.interfaces ?? []).map(item => [item.id, `()${label(item.label)}`]));
    const end = side => (side.type === 'lollipop' ? interfaces.get(side.id) : undefined) ?? side.id;
    const holder = id => parents.get(id) ?? parents.get(id.replace(/~.*~$/, ''));
    const parents = new Map(model.classes.filter(item => item.parent !== undefined).map(item => [item.id, item.parent]));
    // Mermaid 13's namespaceGroups (diagram-class parser/model.ts): with `class.hierarchicalNamespaces: false` only the
    // written namespaces are drawn, flat, titled with their id, each class in its nearest written one.
    const flat = config?.class?.hierarchicalNamespaces === false, byId = new Map((model.namespaces ?? []).map(space => [space.id, space]));
    const drawn = flat ? (model.namespaces ?? []).filter(space => space.explicit) : model.namespaces ?? [];
    const spaces = new Map(drawn.map(space => [space.id, flat ? text(space.id) : label(space.label ?? space.id, space.markdown)]));
    const group = id => {
      if (!flat) return id;
      for (let at = id; at !== undefined;) {
        const space = byId.get(at);
        if (!space) return undefined;
        if (space.explicit) return at;
        at = space.parent;
      }
      return undefined;
    };
    return {
      classes: [...model.classes.map(item => `${item.id}=${label(generic(item.label), item.markdown)}${item.type ? text(`<${generic(item.type)}>`) : ''}`),
        ...interfaces.values()],
      annotations: model.classes.flatMap(item => (item.annotations ?? []).map(annotation => `${item.id}«${text(annotation)}»`)),
      members: model.classes.flatMap(item => [...(item.attributes ?? []), ...(item.methods ?? [])].map(entry => `${item.id}.${member(entry, label)}`)),
      relations: model.relations.map(relation => `${[end(relation.start), end(relation.end)].sort().join('---')}:${label(relation.label)}`),
      namespaces: [...spaces.values()],
      // A class listed in several namespaces is drawn once, in the namespace its `parent` names (the last one).
      contained: [...(model.namespaces ?? []).flatMap(space => (space.classes ?? [])
        .filter(id => (parents.get(id) ?? space.id) === space.id && group(space.id) !== undefined).map(id => `${spaces.get(group(space.id))}∋${id}`)),
        ...(model.interfaces ?? []).filter(item => holder(item.classId) !== undefined).map(item => `${spaces.get(holder(item.classId))}∋${interfaces.get(item.id)}`)],
      notes: (model.notes ?? []).map(note => label(note.text, note.markdown)),
    };
  },
  diagramma(raw, source, expected) {
    const parts = graph(raw);
    const all = parts.filter(part => part.kind === 'Node');
    // The interface of a lollipop has an id no class can have, and is only its name.
    const interfaces = all.filter(part => /^`interface\d+$/.test(part.id)), nodes = all.filter(part => !interfaces.includes(part));
    for (const part of interfaces) part.key = `()${text(part.text)}`;
    const lines = part => String(part.text).split('\n').map(text).filter(Boolean), own = part => lines(part).filter(line => !/^«.*»$/.test(line));
    const named = part => nameLines(part.key, own(part), expected?.classes);
    return {
      classes: [...nodes.map(part => `${part.key}=${own(part).slice(0, named(part)).join(' ')}`), ...interfaces.map(part => part.key)],
      annotations: nodes.flatMap(part => lines(part).filter(line => /^«.*»$/.test(line)).map(line => `${part.key}${line}`)),
      members: nodes.flatMap(part => own(part).slice(named(part)).map(line => `${part.key}.${line}`)),
      relations: parts.filter(part => part.kind === 'Edge').map(part => `${[endpoint(parts, part.from), endpoint(parts, part.to)].sort().join('---')}:${text(part.text)}`),
      namespaces: parts.filter(part => part.kind === 'Group').map(part => text(part.text)),
      contained: all.filter(part => part.parent).map(part => `${text(part.parent.text)}∋${part.key}`),
      notes: parts.filter(part => part.kind === 'Note').map(part => text(part.text)),
    };
  },
};

// v12's parseGenericTypes, which Mermaid 13 runs over each attribute type before drawing it (`List~T~` is `List<T>`): in
// each comma-separated set the `~`s paired from both ends inwards become `<` and `>`, an odd middle one (and the leading one
// of an odd count) stays, and two sets with one `~` each on both sides of a comma pair as one.
export function genericType(input) {
  const tildes = text => [...text].filter(c => c === '~').length;
  const processSet = input => {
    const count = tildes(input);
    if (count <= 1) return input;
    let text = input, lead = false;
    if (count % 2 !== 0 && text.startsWith('~')) { text = text.slice(1); lead = true; }
    const at = [];
    for (let i = 0; i < text.length; i++) if (text[i] === '~') at.push(i);
    const chars = text.split('');
    for (let k = 0; k < at.length - 1 - k; k++) { chars[at[k]] = '<'; chars[at[at.length - 1 - k]] = '>'; }
    return (lead ? '~' : '') + chars.join('');
  };
  const sets = [];
  let from = 0;
  for (let at = input.indexOf(','); at !== -1; at = input.indexOf(',', from)) { sets.push(input.slice(from, at), ','); from = at + 1; }
  sets.push(input.slice(from));
  const out = [];
  for (let i = 0; i < sets.length; i++) {
    const prev = sets[i - 1] ?? '', next = sets[i + 1] ?? '';
    if (sets[i] === ',' && i > 0 && i + 1 < sets.length && tildes(prev) === 1 && tildes(next) === 1) {
      out.pop();
      out.push(processSet(prev + ',' + next));
      i++;
    } else out.push(processSet(sets[i]));
  }
  return out.join('');
}

const er = {
  mermaid(model, config) {
    const read = reader(config), label = entity => read(entity.alias || entity.name, entity.alias ? entity.aliasMarkdown : entity.nameMarkdown);
    // Names keep their character references in the model (`A&#35;B`); Diagramma's ids are decoded (`A#B`).
    const id = entity => decode(entity.name);
    return {
      entities: model.entities.map(entity => `${id(entity)}=${label(entity)}`),
      attributes: model.entities.flatMap(entity => entity.attributes.map(attribute =>
        `${id(entity)}.${[genericType(attribute.type), attribute.name, ...(attribute.keys ?? []), attribute.comment ? `"${read(attribute.comment).trim()}"` : ''].map(cell => read(cell)).join(' ').trim()}`)),
      relationships: model.relationships.map(relation => `${[id(relation.from), id(relation.to)].sort().join('---')}:${read(relation.label, relation.labelMarkdown)}`),
    };
  },
  diagramma(raw, source, expected) {
    const parts = graph(raw);
    const nodes = parts.filter(part => part.kind === 'Node');
    const lines = part => String(part.text).split('\n').map(text).filter(Boolean), named = part => nameLines(part.key, lines(part), expected?.entities);
    return {
      entities: nodes.map(part => `${part.key}=${lines(part).slice(0, named(part)).join(' ')}`),
      // Keys are drawn as one comma-separated cell.
      attributes: nodes.flatMap(part => lines(part).slice(named(part)).map(line => `${part.key}.${line.replace(/\b(PK|FK|UK)\s*,\s*(?=PK|FK|UK)/gi, '$1 ')}`)),
      relationships: parts.filter(part => part.kind === 'Edge').map(part => `${[endpoint(parts, part.from), endpoint(parts, part.to)].sort().join('---')}:${text(part.text)}`),
    };
  },
};

// A chart's drawn heading (its title, else the front matter's), falling back to the chart model's title.
const heading = raw => { const value = raw?.heading ?? raw?.chart?.title; return value ? [text(value)] : []; };

const pie = {
  mermaid: (model, config, label = reader(config)) => ({ title: model.title ? [label(model.title)] : [], slices: model.sections.map(slice => `${label(slice.label, slice.markdown)}=${number(slice.value)}`) }),
  diagramma(raw) {
    const chart = raw.chart ?? {}, series = chart.series?.[0];
    return { title: heading(raw),
      slices: (chart.x?.categories ?? []).map((label, index) => `${text(label)}=${number(series?.y?.[index])}`) };
  },
};

const status = { 1: 'done', 2: 'active', 4: 'crit', 8: 'milestone', 16: 'vert' };
const gantt = {
  mermaid(model, config) {
    const label = reader(config);
    return {
      title: model.title ? [label(model.title)] : [],
      // Mermaid draws bands only for sections that hold tasks, and one band, with one label, for such sections in a
      // row that share a name.
      sections: model.sections.filter((_, index) => model.tasks.some(task => task.section === index))
        .map(section => label(section.text)).filter((section, index, all) => section !== all[index - 1]),
      tasks: model.tasks.map(task => `${label(model.sections[task.section]?.text)}/${label(task.text)}`),
      flags: model.tasks.flatMap(task => (task.tags ?? []).filter(tag => Object.values(status).includes(tag)).map(tag => `${label(task.text)}:${tag}`)),
      // A link reaches a task only when the id names one (Mermaid 13 also needs it written before the click).
      links: [...new Map((model.clicks ?? []).filter(click => click.href).flatMap(click => click.ids
        .filter(id => model.tasks.some(task => task.id === id)).map(id => [id, `${id}=${click.href}`]))).values()],
    };
  },
  diagramma(raw) {
    const items = raw.chart?.content?.Items ?? [];
    const parts = graph(raw);
    return {
      title: heading(raw),
      // A section starts wherever the section changes from one task to the next.
      sections: items.map(item => text(item.Section)).filter((section, index, all) => section && section !== all[index - 1]),
      tasks: items.map(item => `${text(item.Section)}/${text(item.Name)}`),
      flags: items.flatMap(item => Object.entries(status).filter(([bit]) => item.Status & Number(bit)).map(([, tag]) => `${text(item.Name)}:${tag}`)),
      links: parts.filter(part => part.link).map(part => `${part.key}=${part.link}`),
    };
  },
};

const edges = (parts, map = (from, to) => `${from}>${to}`) =>
  parts.filter(part => part.kind === 'Edge').map(part => map(endpoint(parts, part.from), endpoint(parts, part.to), part));
const undirected = (a, b) => [a, b].sort().join('---');
const lines = part => String(part.text ?? '').split('\n').map(text).filter(Boolean);

// Section headers that are drawn above (not around) their items: an item belongs to the last group before it.
// A section heads the columns of its periods or tasks: a node belongs to the section whose header spans its centre
// across the page (LR), or to the last header band above it (TD); with no boxes, to the last section before it.
const sectioned = parts => {
  const groups = parts.filter(part => part.kind === 'Group');
  // Headers side by side (LR) split the page by x; stacked headers (TD), whose middles all lie over each other, split it by y.
  // A single header, or none above the first entries, is told by an entry that lies above it, which only TD has.
  const top = Math.min(...groups.map(group => group.box?.[1] ?? -Infinity));
  const axis = groups.length > 1 && groups.every(group => group.box && Math.abs(group.box[0] + group.box[2] - groups[0].box[0] - groups[0].box[2]) < groups[0].box[2] - groups[0].box[0])
    || groups.length && parts.some(part => part.kind === 'Node' && part.box && part.box[3] <= top) ? 1 : 0;
  let section;
  for (const part of parts) {
    if (part.kind === 'Group') section = part;
    else if (part.kind === 'Node') {
      const centre = part.box ? (part.box[axis] + part.box[axis + 2]) / 2 : undefined;
      part.section = centre === undefined ? section
        : axis === 0 ? groups.find(group => group.box && group.box[0] <= centre && centre <= group.box[2])
          : groups.findLast(group => group.box[1] <= centre);
    }
  }
  return parts;
};

// Tree diagrams: labels, and parent>child by label (ids are optional in Mermaid's syntax).
const mindmap = {
  mermaid(model, config) {
    const read = labels(config);
    const label = node => text(icons(read(node.label, node.markdown)));
    return { nodes: model.nodes.map(label),
      tree: model.nodes.flatMap(node => node.children.map(child => `${label(node)}>${label(model.nodes[child])}`)) };
  },
  diagramma(raw) {
    const parts = graph(raw), label = index => text(parts[index]?.text);
    return { nodes: parts.filter(part => part.kind === 'Node').map(part => text(part.text)),
      tree: parts.filter(part => part.kind === 'Edge').map(part => `${label(part.from)}>${label(part.to)}`) };
  },
};

// Periods and their events are one flat sequence of entries; sections hold entries.
const timeline = {
  mermaid(model, config) {
    const label = reader(config);
    const section = period => period.section === undefined ? '' : label(model.sections[period.section]?.text);
    return {
      sections: model.sections.map(item => label(item.text)),
      entries: model.periods.flatMap(period => [period, ...period.events].map(item => label(item.text))),
      contained: model.periods.flatMap(period => section(period) ? [period, ...period.events].map(item => `${section(period)}∋${label(item.text)}`) : []),
    };
  },
  // Part text is display text: escaped so `text` keeps a literal `<S>`.
  diagramma(raw) {
    const parts = graph(raw), shown = value => text(String(value ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;'));
    return {
      sections: parts.filter(part => part.kind === 'Group').map(part => shown(part.text)),
      entries: parts.filter(part => part.kind === 'Node').map(part => shown(part.text)),
      contained: sectioned(parts).filter(part => part.kind === 'Node' && part.section).map(part => `${shown(part.section.text)}∋${shown(part.text)}`),
    };
  },
};

const journey = {
  mermaid(model, config) {
    const label = reader(config);
    const used = [...new Set(model.tasks.map(task => label(task.section)).filter(Boolean))];
    return {
      sections: used,
      tasks: model.tasks.map(task => `${label(task.section)}/${label(task.name)}:${task.score}`),
      people: model.tasks.flatMap(task => task.people.map(person => label(person)).filter(Boolean).map(person => `${label(task.name)}:${person}`)),
    };
  },
  // A task is drawn as `name: score (people)`, its score a JavaScript number (`NaN` and `Infinity` too), in display text: escaped so `text` keeps a literal `<b>`.
  diagramma(raw) {
    const parts = sectioned(graph(raw));
    const shown = value => String(value ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;');
    const tasks = parts.filter(part => part.kind === 'Node').map(part => ({ part, match: /^(.*?):\s*(-?(?:\d+(?:\.\d+)?|Infinity)|NaN)\s*(?:\((.*)\))?$/s.exec(text(shown(part.text))) }))
      .filter(task => task.match);
    return {
      sections: [...new Set(parts.filter(part => part.kind === 'Group').map(part => text(shown(part.text))))],
      tasks: tasks.map(({ part, match }) => `${part.section ? text(shown(part.section.text)) : ''}/${match[1].trim()}:${Number(match[2])}`),
      people: tasks.flatMap(({ match }) => (match[3] ?? '').split(',').map(person => person.trim()).filter(Boolean).map(person => `${match[1].trim()}:${person}`)),
    };
  },
};

// A card's label, and its ticket, assignee and priority (drawn as `key: value` lines below the label).
const kanban = {
  mermaid(model, config) {
    const read = reader(config), label = item => read(item.label, item.markdown);
    const details = item => ['ticket', 'assigned', 'priority'].filter(key => item[key] !== undefined && text(item[key]) !== '')
      .map(key => `${label(item)}|${key}=${read(item[key])}`);
    return {
      columns: model.columns.map(column => label(model.items[column.item])),
      cards: model.columns.flatMap(column => column.cards.map(card => `${label(model.items[column.item])}/${label(model.items[card])}`)),
      details: model.columns.flatMap(column => column.cards.flatMap(card => details(model.items[card]))),
    };
  },
  diagramma(raw) {
    const parts = graph(raw);
    const card = part => {
      const all = String(part.text).split('\n'), fields = [];
      // A value can have lines of its own; the last run of `key: value` lines and what follows each is the card's data.
      let from = all.findIndex((line, i) => i && /^(ticket|assigned|priority): /.test(line));
      if (from > 0) for (const line of all.splice(from)) if (/^(ticket|assigned|priority): /.test(line)) fields.push(line); else fields.push(`${fields.pop()}\n${line}`);
      return { label: text(all.join('\n')), fields: fields.map(line => /^(\w+): (.*)$/s.exec(line)).map(([, key, value]) => [key, text(value)]) };
    };
    // A ticket link is a part of its own, owned (`from`) by its card.
    const cards = parts.filter(part => part.kind === 'Node' && part.from === undefined).map(part => ({ part, ...card(part) }));
    return {
      columns: parts.filter(part => part.kind === 'Group').map(part => text(part.text)),
      cards: cards.map(({ part, label }) => `${part.parent ? text(part.parent.text) : ''}/${label}`),
      details: cards.flatMap(({ label, fields }) => fields.map(([key, value]) => `${label}|${key}=${value}`)),
    };
  },
};

const sankey = {
  mermaid(model, config) {
    const label = reader(config), marked = new Map(model.nodes.map(node => [node.id, node.markdown])), name = id => label(id, marked.get(id));
    return { nodes: model.nodes.map(node => label(node.id, node.markdown)),
    links: model.links.map(link => `${name(link.source)}>${name(link.target)}=${number(link.value)}`) };
  },
  diagramma(raw) {
    const content = raw.chart?.content ?? {}, places = content.Places ?? [];
    return { nodes: places.map(text), links: (content.Flows ?? []).map(flow => `${text(places[flow.From])}>${text(places[flow.To])}=${number(flow.Value)}`) };
  },
};

const axisText = (axis, label) => [axis?.start, axis?.end].filter(item => item?.text).map(item => label(item?.text, item?.markdown)).join(' --> ');
const quadrant = {
  mermaid: (model, config, label = reader(config)) => ({
    title: model.title ? [label(model.title)] : [],
    quadrants: (model.quadrants ?? []).map(item => label(item?.text, item?.markdown)),
    axes: [axisText(model.xAxis, label), axisText(model.yAxis, label)].map((value, index) => `${'xy'[index]}=${value}`),
    // A point whose coordinates are not numbers from 0 to 1 (`0x5`, `0a5`) is left out (diagram-quadrant layout.ts, D226).
    points: (model.points ?? []).filter(point => [point.x, point.y].every(value => String(value).trim() !== '' && Number(value) >= 0 && Number(value) <= 1))
      .map(point => `${label(point.label?.text, point.label?.markdown)}=(${number(point.x)},${number(point.y)})`),
  }),
  diagramma(raw) {
    const content = raw.chart?.content ?? {}, axis = value => [value?.Item1, value?.Item2].filter(Boolean).map(text).join(' --> ');
    return {
      title: heading(raw),
      quadrants: (content.Quarters ?? []).map(text),
      axes: [axis(content.XAxis), axis(content.YAxis)].map((value, index) => `${'xy'[index]}=${value}`),
      points: (content.Items ?? []).map(item => `${text(item.Name)}=(${number(item.X)},${number(item.Y)})`),
    };
  },
};

const packet = {
  mermaid: (model, config, label = reader(config)) => ({ fields: model.fields.map(field => `${field.start}-${field.end}:${label(field.label, field.markdown)}`) }),
  diagramma: raw => ({ fields: graph(raw).filter(part => part.kind === 'Node')
    .map(part => text(part.text).replace(/^(\d+)-(\d+):\s*/, '$1-$2:')) }),
};

const treemap = {
  mermaid(model, config) {
    const label = reader(config);
    const items = [];
    const walk = (node, path) => {
      const here = [...path, label(node.name, node.markdown)];
      // A value that is not a number takes no area (d3 sums `+value || 0`): it means what 0 means.
      items.push(node.type === 'Leaf' ? `${here.join('/')}=${number(Number.isNaN(node.value) ? 0 : node.value)}` : here.join('/'));
      for (const child of node.children ?? []) walk(child, here);
    };
    for (const root of model.roots ?? []) walk(root, []);
    return { items };
  },
  diagramma(raw) {
    const items = raw.chart?.content?.Items ?? [];
    // Item names are display text (references decoded): escape them so `text` keeps a literal `<b>`, as Mermaid shows it.
    const shown = value => text(String(value ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;'));
    const path = index => index < 0 ? [] : [...path(items[index].Parent), shown(items[index].Name)];
    // Each item is a part, in order; a section is a Group part, even one with nothing in it.
    const drawn = (raw.parts ?? []).filter(part => part.kind === 'Group' || part.kind === 'Node');
    const parents = new Set(items.map(item => item.Parent));
    if (drawn.length === items.length) drawn.forEach((part, index) => part.kind === 'Group' && parents.add(index));
    return { items: items.map((item, index) => parents.has(index) ? path(index).join('/') : `${path(index).join('/')}=${number(item.Value)}`) };
  },
};

const radar = {
  mermaid: (model, config, label = reader(config)) => ({
    title: model.title ? [label(model.title)] : [],
    axes: model.axes.map(axis => label(axis.label ?? axis.name, axis.markdown)),
    // Mermaid's layout leaves out a curve whose value count is not the axis count (RADAR_CURVE_SKIPPED).
    curves: model.curves.filter(curve => curve.entries.length === model.axes.length).map(curve => `${label(curve.label ?? curve.name, curve.markdown)}=${curve.entries.map(entry => number(entry.value)).join(',')}`),
  }),
  diagramma(raw) {
    const chart = raw.chart ?? {};
    return {
      title: heading(raw),
      // With no curves there is no chart content: the axes are the drawn axis groups.
      axes: (chart.x?.categories ?? (raw.parts ?? []).filter(part => part.kind === 'Group' && part.id).map(part => part.text)).map(text),
      curves: (chart.series ?? []).map(series => `${text(series.name)}=${(series.y ?? []).map(number).join(',')}`),
    };
  },
};

// Commits in creation order, by custom id (generated ids are not text), and their parent links by position.
const gitgraph = {
  mermaid(model) {
    const commits = [...model.commits].sort((a, b) => a.seq - b.seq), position = new Map(commits.map((commit, index) => [commit.id, index]));
    return {
      branches: model.branches.map(branch => text(branch.name)),
      commits: commits.map(commit => commit.customId ? text(commit.id) : ''),
      parents: commits.flatMap((commit, index) => commit.parents
        // A repeated id makes a commit its own parent in the model; no arrow is drawn for that. A repeated parent (a cherry-pick
        // onto the branch whose head is its source) has one arrow (diagram-gitgraph layout/arrows.ts).
        .filter((parent, k) => position.get(parent) !== index && commit.parents.indexOf(parent) === k).map(parent => `${position.get(parent)}>${index}`)),
    };
  },
  diagramma(raw) {
    const parts = graph(raw), nodes = parts.filter(part => part.kind === 'Node'), position = new Map(nodes.map((node, index) => [node.index, index]));
    return {
      branches: parts.filter(part => part.kind === 'Group').map(part => text(part.text)),
      commits: nodes.map(node => node.id ? text(node.id) : ''),
      parents: parts.filter(part => part.kind === 'Edge').map(part => `${position.get(part.from)}>${position.get(part.to)}`),
    };
  },
};

const fields = entries => entries.filter(([, value]) => value !== undefined && value !== null && text(value) !== '').map(([key, value]) => `${key}:${text(value)}`).join('|');
const kind = value => String(value ?? '').toLowerCase().replace(/[\s_-]/g, '');
const requirement = {
  mermaid(model, config) {
    const label = reader(config), read = (item, name) => label(item[name], item.markdown?.includes(name));
    // A relation is drawn only when both ends name a box (diagram-requirement layout/prepare.ts, D434).
    const names = new Set([...model.requirements, ...model.elements].map(item => item.name));
    return {
      requirements: model.requirements.map(item => `${read(item, 'name')}=${kind(item.kind)}|${fields([['id', read(item, 'requirementId')], ['text', read(item, 'text')], ['risk', item.risk], ['verify', item.verifyMethod]])}`),
      elements: model.elements.map(item => `${read(item, 'name')}=${fields([['type', read(item, 'type')], ['doc', read(item, 'docRef')]])}`),
      relations: model.relations.filter(relation => names.has(relation.src) && names.has(relation.dst))
        .map(relation => `${text(relation.src)}>${text(relation.dst)}:${kind(relation.kind)}`),
    };
  },
  diagramma(raw) {
    const parts = graph(raw), keys = { id: 'id', text: 'text', risk: 'risk', verification: 'verify', type: 'type', docref: 'doc', 'doc ref': 'doc' };
    const describe = part => {
      const all = String(part.text ?? '').split('\n').map(line => line.trim()), stereotype = kind(all[0]?.replace(/^<<|>>$/g, ''));
      for (let index = 1; index < all.length; index++) all[index] = text(all[index]);
      // A line break written in a quoted name or value is drawn as one; markdown reads it as a blank, so lines join with one.
      const field = line => /^(id|text|risk|verification|type|doc ?ref):\s*(.*)$/i.exec(line);
      let name = all[1] ?? '', index = 2;
      for (; index < all.length && !field(all[index]); index++) name += ` ${all[index]}`;
      const values = [];
      for (; index < all.length; index++) {
        const match = field(all[index]);
        if (match) values.push([keys[match[1].toLowerCase()] ?? match[1].toLowerCase(), match[2]]);
        else if (values.length) values[values.length - 1][1] += ` ${all[index]}`;
      }
      return { stereotype, name, values };
    };
    const nodes = parts.filter(part => part.kind === 'Node').map(part => ({ part, ...describe(part) }));
    return {
      requirements: nodes.filter(node => node.stereotype !== 'element').map(node => `${node.name}=${node.stereotype}|${fields(node.values)}`),
      elements: nodes.filter(node => node.stereotype === 'element').map(node => `${node.name}=${fields(node.values)}`),
      relations: edges(parts, (from, to, edge) => `${text(from)}>${text(to)}:${kind(String(edge.text ?? '').trim().replace(/^<<|>>$/g, ''))}`),
    };
  },
};

// c4-beta: each element's name, its type line as drawn (diagram-c4 beta/prepare.ts stereotypeOf, headerType) and its description, the
// boundaries and what they hold, and the relations with their heads, step, description and technology.
const c4betaKinds = { person: 'Person', softwareSystem: 'Software System', container: 'Container', component: 'Component', infrastructureNode: 'Infrastructure Node', group: 'Group', deploymentNode: 'Deployment Node' };
function c4beta(model, read) {
  const field = (item, name) => read(item[name] ?? '', item.markdown?.includes(name === 'name' ? 'label' : name)), id = item => text(item.id);
  const type = item => {
    const technology = field(item, 'technology'), instances = field(item, 'instances');
    return item.boundary ? [technology && `[${technology}]`, instances && `x${instances}`].filter(Boolean).join(' ') : `[${c4betaKinds[item.kind]}${technology && `: ${technology}`}]`;
  };
  return {
    elements: model.elements.map(item => `${id(item)}=${[field(item, 'name'), type(item), field(item, 'description')].filter(Boolean).join(' ')}`),
    boundaries: model.elements.filter(item => item.boundary).map(id),
    contained: model.elements.filter(item => item.parent !== undefined).map(item => `${text(item.parent)}∋${id(item)}`),
    relations: model.relations.map(item => {
      const both = item.start === 'arrow' && item.end === 'arrow', none = item.start !== 'arrow' && item.end !== 'arrow', technology = field(item, 'technology');
      const ends = [text(item.from), text(item.to)], back = item.start === 'arrow' && !both;
      // A scene part says one direction or none, so two heads and no head read alike.
      return `${both || none ? undirected(...ends) : (back ? ends.toReversed() : ends).join('>')}:${[item.step !== undefined && `${item.step}.`, field(item, 'description'), technology && `[${technology}]`].filter(Boolean).join(' ')}`;
    }),
  };
}
const c4betaParts = (parts, nodes, groups) => ({
  elements: [...nodes, ...groups].map(part => `${part.key}=${text(part.text).replace('[ ', '[')}`),
  boundaries: groups.map(part => part.key),
  contained: [...nodes, ...groups].filter(part => part.parent).map(part => `${part.parent.key}∋${part.key}`),
  relations: edges(parts, (from, to, edge) => `${edge.directed ? `${from}>${to}` : undirected(from, to)}:${text(edge.text).replace('[ ', '[')}`),
});

const c4 = {
  mermaid(model, config) {
    const read = reader(config);
    if (!model.boundaries) return c4beta(model, read);
    // A field written as a markdown string keeps its backticks in the model and is listed in `markdown`; it is drawn
    // without them (diagram-c4 label-text.ts fieldText).
    const field = (item, name) => read(item[name], item.markdown?.includes(name));
    const label = item => field(item, 'label') + (field(item, 'techn') ? ` [${field(item, 'techn')}]` : '');
    const reversed = new Set(['rel_b', 'rel_back']);
    // An alias is a reference, never drawn: `a#amp;b` (Diagramma) and `a&amp;b` (the model) name the same element.
    const alias = item => text(item.alias);
    return {
      elements: model.elements.map(item => `${alias(item)}=${field(item, 'label')}`),
      details: model.elements.map(item => `${alias(item)}:${field(item, 'techn')}|${field(item, 'descr')}`),
      boundaries: model.boundaries.map(item => `${alias(item)}=${field(item, 'label')}`),
      contained: [...model.elements, ...model.boundaries].filter(item => item.parent >= 0).map(item => `${alias(model.boundaries[item.parent])}∋${alias(item)}`),
      // C4Dynamic numbers every relation by its order (diagram-c4 layout/labels.ts relationLabelText).
      relations: model.relations.map((relation, index) => {
        const ends = reversed.has(relation.kind) ? [relation.to, relation.from] : [relation.from, relation.to];
        const number = model.c4Type === 'C4Dynamic' ? `${index + 1}: ` : '';
        return `${relation.kind === 'birel' ? undirected(...ends.map(text)) : ends.map(text).join('>')}:${number}${label(relation)}`;
      }),
    };
  },
  diagramma(raw, source = '') {
    // An element with an empty alias (`Person(, "A")`) is keyed by it, as in the model, not by its text.
    const parts = graph(raw).map(part => part.kind === 'Node' || part.kind === 'Group' ? { ...part, key: text(part.id ?? part.key) } : part);
    const nodes = parts.filter(part => part.kind === 'Node'), groups = parts.filter(part => part.kind === 'Group');
    // The label, which a `<br>` may break over several lines, then the `[type: technology]` line, then the description.
    const read = part => {
      const all = String(part.text).split('\n'), type = /^\[[^\]:]*(?::\s*(.*))?\]$/;
      // The type line itself may break, as its technology does.
      for (let at = 1; at < all.length; at++) for (let end = at + 1; end <= Math.min(all.length, at + 6); end++) {
        const line = type.exec(text(all.slice(at, end).join(' ')));
        if (line) return { name: text(all.slice(0, at).join(' ')), detail: `${text(line[1])}|${text(all.slice(end).join(' '))}` };
      }
      return { name: text(all[0]), detail: `|${text(all.slice(1).join(' '))}` };
    };
    // A c4-beta header writes its technology and its instances (`[Java] x4`) where a leaf has its type.
    if (/^c4-beta(?![\w-])/m.test(source)) return c4betaParts(parts, nodes, groups);
    return {
      elements: nodes.map(part => `${part.key}=${read(part).name}`),
      details: nodes.map(part => `${part.key}:${read(part).detail}`),
      boundaries: groups.map(part => `${part.key}=${read(part).name}`),
      contained: [...nodes, ...groups].filter(part => part.parent).map(part => `${part.parent.key}∋${part.key}`),
      relations: edges(parts, (from, to, edge) => `${!edge.directed ? undirected(from, to) : `${from}>${to}`}:${text(edge.text).replace('[ ', '[')}`),
    };
  },
};

const xychart = {
  // The model keeps a markdown string's backticks and lists it (diagram-xychart model.ts markdownStrings).
  mermaid: (model, config, read = reader(config), marked = new Set(model.markdownStrings), label = value => marked.has(value) ? read(value.slice(1, -1), true) : read(value)) => ({
    title: model.title ? [label(model.title)] : [],
    // The header's orientation, else the configured one (diagram-xychart layout/layout.ts).
    horizontal: [String((model.orientation ?? config?.xyChart?.chartOrientation) === 'horizontal')],
    axes: [`x=${label(model.xAxis?.title)}`, `y=${label(model.yAxis?.title)}`],
    categories: (model.xAxis?.categories ?? []).map(value => label(value)),
    // Values past the last category are not plotted (diagram-xychart parser/build.ts transform).
    series: (model.plots ?? []).map(plot => `${plot.kind}:${plot.values.slice(0, plot.data?.length ?? plot.values.length).map(number).join(',')}`),
  }),
  diagramma(raw) {
    const chart = raw.chart ?? {};
    return {
      title: heading(raw),
      horizontal: [String(Boolean(chart.horizontal))],
      axes: [`x=${text(chart.x?.title)}`, `y=${text(chart.y?.title)}`],
      categories: (chart.x?.categories ?? []).map(text),
      series: (chart.series ?? []).map(series => `${/^bar/i.test(series.kind) ? 'bar' : 'line'}:${(series.y ?? []).map(number).join(',')}`),
    };
  },
};

const block = {
  mermaid(model, config) {
    const label = reader(config);
    const blocks = [], contained = [];
    const key = item => item.anonymous ? '' : text(item.id);
    const walk = (items, parent) => {
      for (const item of items ?? []) {
        if (item.type === 'space') continue;
        blocks.push(`${key(item)}=${label(item.label, item.markdown)}`);
        if (parent) contained.push(`${key(parent)}∋${key(item)}`);
        walk(item.children, item);
      }
    };
    walk(model.blocks);
    return { blocks, contained, edges: model.edges.map(edge => `${edge.start}>${edge.end}:${label(edge.label, edge.markdown)}`) };
  },
  diagramma(raw) {
    const parts = graph(raw), shapes = parts.filter(part => part.kind === 'Node' || part.kind === 'Group');
    return {
      blocks: shapes.map(part => `${part.id}=${text(part.text)}`),
      contained: shapes.filter(part => part.parent).map(part => `${part.parent.id}∋${part.id}`),
      edges: edges(parts, (from, to, edge) => `${from}>${to}:${text(edge.text)}`),
    };
  },
};

const architecture = {
  mermaid: (model, config, label = reader(config)) => ({
    // An item with no title is drawn bare by Mermaid and with its id by Diagramma: the id, as written, counts for both.
    groups: model.groups.map(item => `${item.id}=${item.title === undefined ? text(item.id) : label(item.title, item.titleMarkdown)}`),
    // An icon written as text is drawn in the box, with the title below it.
    services: model.services.map(item => `${item.id}=${item.title === undefined && item.iconText === undefined ? text(item.id)
      : `${label(item.iconText, item.iconTextMarkdown)} ${label(item.title, item.titleMarkdown)}`.trim()}`),
    junctions: model.junctions.map(item => item.id),
    contained: [...model.groups, ...model.services, ...model.junctions].filter(item => item.in).map(item => `${item.in}∋${item.id}`),
    edges: model.edges.map(edge => `${undirected(edge.lhsId, edge.rhsId)}:${label(edge.title, edge.titleMarkdown)}`),
  }),
  diagramma(raw) {
    const parts = graph(raw), nodes = parts.filter(part => part.kind === 'Node');
    // A junction is a small square with no text; a service with a blank title (`service d[ ]`) is an 80 px one with none.
    const junction = part => !text(part.text) && part.box[2] - part.box[0] < 40 && Math.abs((part.box[2] - part.box[0]) - (part.box[3] - part.box[1])) < 0.5;
    return {
      groups: parts.filter(part => part.kind === 'Group').map(part => `${part.key}=${text(part.text) || part.key}`),
      services: nodes.filter(part => !junction(part)).map(part => `${part.key}=${text(part.text)}`),
      junctions: nodes.filter(junction).map(part => part.key),
      contained: [...nodes, ...parts.filter(part => part.kind === 'Group')].filter(part => part.parent).map(part => `${part.parent.key}∋${part.key}`),
      edges: edges(parts, (from, to, edge) => `${undirected(from, to)}:${text(edge.text)}`),
    };
  },
};

// A rule's expression in one form for the four notations, written out. A sequence in a sequence is one sequence, since it is
// drawn as one, and how often something comes is one range where one says the same: `(a+)?` is `a*`.
const sequenceOf = items => {
  const all = items.flatMap(item => item.sequence ?? [item]);
  return all.length === 1 ? all[0] : { sequence: all };
};
const choiceOf = items => items.length === 1 ? items[0] : { choice: items };
const repeated = (item, min, max) => {
  const simple = value => value === 0 || value === 1 || value === Infinity;
  if (item.repeat && (item.min === 0 && item.max === 1 && max > 0 || [min, max, item.min, item.max].every(simple) && max > 0 && item.max > 0))
    return repeated(item.repeat, min * item.min, item.max === 1 ? max : Infinity);
  return min === 1 && max === 1 ? item : { repeat: item, min, max };
};
const written = item => item.sequence ? `(${item.sequence.map(written).join(' ')})` : item.choice ? `(${item.choice.map(written).join(' | ')})`
  : item.repeat ? `${written(item.repeat)}{${item.min},${item.max === Infinity ? '' : item.max}}` : item.text;
// A terminal's blanks are part of it; tabs and line breaks are drawn as blanks (diagram-railroad layout/text.ts).
const station = { terminal: value => JSON.stringify(String(value ?? '').replace(/[\t\n\r]/g, ' ')), nonterminal: value => `<${text(literal(String(value ?? '')))}>`, special: value => text(value) };

const railroad = {
  mermaid(model, config) {
    const label = reader(config);
    const read = node => {
      switch (node.type) {
        case 'terminal': return { text: station.terminal(node.value) };
        case 'nonterminal': return { text: station.nonterminal(node.name) };
        // A PEG predicate and `.` are drawn as written, any other special as a label.
        case 'special': return { text: station.special(literal(`? ${node.literal ? node.text : label(node.text)} ?`)) };
        case 'sequence': return sequenceOf(node.elements.map(read));
        case 'choice': return choiceOf(node.alternatives.map(read));
        case 'optional': return repeated(read(node.element), 0, 1);
        default: return repeated(read(node.element), node.min, node.max ?? Infinity);
      }
    };
    return { rules: model.rules.map(rule => `${rule.name} = ${written(read(rule.definition))}`) };
  },
  // A rule is a Group part; its stations are the Node parts after it, in source order. An exception's `-` is one of them.
  diagramma(raw) {
    const parts = raw.parts ?? [], names = parts.filter(part => part.kind === 'Group'), stations = parts.filter(part => part.kind === 'Node');
    let at = 0;
    const next = kind => {
      const shown = String(stations[at++]?.text ?? '');
      return { text: station[kind.toLowerCase()](kind === 'Special' ? literal(shown) : shown) };
    };
    const alternatives = list => choiceOf(list.map(elements => sequenceOf(elements.flatMap(element => {
      const before = element.exception ? [next('Terminal')] : [];
      // A predicate is one station, whatever it looks at.
      const item = element.lookahead ? next('Special') : element.kind === 'Group' ? alternatives(element.alternatives) : next(element.kind);
      return [...before, element.lookahead ? item : repeated(item, element.min, element.max ?? Infinity)];
    }))));
    const rules = (raw.rules ?? []).map((rule, index) => `${names[index]?.text} = ${written(alternatives(rule))}`);
    if (at !== stations.length) throw new Error(`${stations.length} stations drawn, ${at} in the rules`);
    return { rules };
  },
};

// The effect and its causes, each with what it causes before it, in source order.
const ishikawa = {
  mermaid(model, config) {
    const label = reader(config), causes = [];
    const walk = (cause, path) => {
      const here = [...path, label(cause.text)];
      causes.push(here.join(' < '));
      for (const inner of cause.causes ?? []) walk(inner, here);
    };
    if (model.effect) for (const cause of model.causes) walk(cause, [label(model.effect.text)]);
    return { effect: model.effect ? [label(model.effect.text)] : [], causes };
  },
  diagramma(raw) {
    const parts = raw.parts ?? [], shown = part => text(literal(String(part.text ?? '')));
    const path = part => parts[part.from] ? [...path(parts[part.from]), shown(part)] : [shown(part)];
    const nodes = parts.filter(part => part.kind === 'Node');
    return { effect: nodes.filter(part => part.from === undefined).map(shown), causes: nodes.filter(part => part.from !== undefined).map(part => path(part).join(' < ')) };
  },
};

/// Actors, use cases and JSON tables by id, with their labels as drawn (a stereotype `«s»` above the name, a table's id as
// its title row), boundaries and what they hold, relationships (`«include»`, `«extend»` as drawn; a backward operator
// points at its source, `--` points nowhere), and notes.
const usecase = {
  mermaid(model, config) {
    const read = reader(config), label = item => read(item.label, item.labelType === 'markdown');
    const named = item => `${item.id}=${item.stereotype !== undefined ? `«${text(item.stereotype)}» ` : ''}${label(item)}`;
    const boundary = new Map(model.boundaries.map(item => [item.id, label(item)]));
    const nodes = [...model.actors, ...model.useCases];
    const relation = edge => edge.type === 'include' || edge.type === 'extend' ? `«${edge.type}»`
      : edge.type === 'association' ? read(edge.label ?? '', edge.labelType === 'markdown') : '';
    return {
      nodes: [...nodes.map(named), ...model.jsonTables.map(table => `${table.id}=${text(table.id)}`)],
      groups: model.boundaries.map(label),
      members: [...nodes, ...model.boundaries].filter(item => boundary.has(item.parentId)).map(item => `${boundary.get(item.parentId)}∋${item.id}`),
      edges: model.relationships.map(edge => edge.arrowType === 'line' ? `${[edge.source, edge.target].sort().join('---')}:${relation(edge)}`
        : edge.arrowType.startsWith('reversed') ? `${edge.target}->${edge.source}:${relation(edge)}` : `${edge.source}->${edge.target}:${relation(edge)}`),
      notes: model.notes.map(note => `${note.target}:${read(note.label, note.labelType === 'markdown')}`),
    };
  },
  diagramma(raw) {
    const parts = graph(raw), shown = part => text(literal(String(part.text ?? '')));
    return {
      nodes: parts.filter(part => part.kind === 'Node').map(part => `${part.key}=${shown(part)}`),
      groups: parts.filter(part => part.kind === 'Group').map(shown),
      members: parts.filter(part => (part.kind === 'Node' || part.kind === 'Group') && part.parent).map(part => `${shown(part.parent)}∋${part.key}`),
      edges: parts.filter(part => part.kind === 'Edge').map(part => part.directed ? `${parts[part.from]?.key}->${parts[part.to]?.key}:${shown(part)}`
        : `${[parts[part.from]?.key, parts[part.to]?.key].sort().join('---')}:${shown(part)}`),
      notes: parts.filter(part => part.kind === 'Note').map(part => `${parts[part.from]?.key ?? ''}:${shown(part)}`),
    };
  },
};

// Components and anchors with their labels, the pipelines and their components, the links drawn with their labels, and
// the texts on the map: notes, numbered annotations (`1. text`) and (de)accelerators. Ids are read as drawn text, as
// Diagramma decodes references in them; positions are not facts.
const wardley = {
  mermaid(model, config) {
    const read = reader(config), drawn = item => read(item?.text ?? '', item?.markdown);
    const byId = new Map(model.nodes.map(node => [node.id, node]));
    const children = new Map(model.pipelines.map(pipeline => [pipeline.nodeId, new Set(pipeline.componentIds)]));
    // Links Mermaid does not draw (diagram-wardley layout.ts `linksOf`): an end that is no component, a self-link, a
    // pipeline component's link to its parent, and ends at the same place.
    const links = model.links.filter(link => {
      const source = byId.get(link.source), target = byId.get(link.target);
      return source && target && link.source !== link.target && !children.get(link.target)?.has(link.source)
        && !(source.x === target.x && source.y === target.y);
    });
    return {
      title: model.drawnTitle ? [drawn(model.drawnTitle)] : [],
      nodes: model.nodes.map(node => `${text(node.id)}=${drawn(node.drawn)}`),
      pipelines: model.pipelines.flatMap(pipeline => pipeline.componentIds.map(id => `${drawn(byId.get(pipeline.nodeId)?.drawn)}∋${text(id)}`)),
      edges: links.map(link => `${text(link.flow === 'backward' ? link.target : link.source)}->${text(link.flow === 'backward' ? link.source : link.target)}:${drawn(link.drawn)}`),
      notes: [...model.notes.map(note => drawn(note.drawn)), ...model.annotations.map(item => text(`${item.number}. ${read(item.drawn.text, item.drawn.markdown)}`)),
        ...model.accelerators.map(item => drawn(item.drawn)), ...model.deaccelerators.map(item => drawn(item.drawn))],
    };
  },
  // An anchor is a Group part with its id. A pipeline is a Group part without one, named by its parent's label; its
  // components are the components whose id is the parent's, an underscore and their name.
  diagramma(raw) {
    const parts = raw.parts ?? [], shown = part => text(literal(String(part.text ?? '')));
    const nodes = parts.filter(part => part.kind === 'Node' || part.kind === 'Group' && part.id);
    // An id keeps the marks, tags and breaks that its label draws.
    const unmarked = value => String(value).replace(/<[^<>]*>|\\n|[\s`*_]/g, '');
    return {
      title: heading(raw),
      nodes: nodes.map(part => `${text(part.id)}=${shown(part)}`),
      pipelines: parts.filter(part => part.kind === 'Group' && !part.id).flatMap(pipeline => {
        const parent = nodes.find(part => shown(part) === shown(pipeline));
        return parent ? nodes.filter(part => part.kind === 'Node' && unmarked(part.id) === unmarked(`${parent.id}_${part.text}`)).map(part => `${shown(pipeline)}∋${text(part.id)}`) : [];
      }),
      edges: parts.filter(part => part.kind === 'Edge').map(part => `${text(parts[part.from]?.id)}->${text(parts[part.to]?.id)}:${shown(part)}`),
      notes: parts.filter(part => part.kind === 'Note').map(shown),
    };
  },
};

// The version line: Mermaid 13 draws `v<version>` of the package that renders it, Diagramma its own. The title is drawn nowhere.
const info = {
  mermaid: () => ({ version: ['v<version>'] }),
  diagramma: raw => ({ version: (raw.parts ?? []).map(part => /^v\d+\.\d+\.\d+(?:[-+][\w.+-]*)?$/.test(String(part.text)) ? 'v<version>' : text(part.text)) }),
};

// Each drawn area (a set, or an overlap written with `union`) by its sets, with what is drawn in it: its label (the last
// non-empty one written for it, else a set's id, none on an overlap), then its text nodes. A label may span lines, so an
// area's texts are one fact. Set names are read as drawn text, as Diagramma decodes references in them.
const vennKey = sets => [...new Set(sets.map(set => text(set)))].sort().join(',');
const venn = {
  mermaid(model, config) {
    const read = reader(config), labels = new Map(), texts = new Map();
    // An area of no size is not drawn, nor any overlap of it (diagram-venn sizes.ts, layout.ts).
    const empty = new Set(model.subsets.filter(subset => subset.sets.length === 1 && !(subset.size > 0)).map(subset => subset.sets[0]));
    const drawn = model.subsets.filter(subset => subset.size > 0 && !subset.sets.some(set => empty.has(set)));
    for (const subset of drawn) if (subset.label) labels.set(vennKey(subset.sets), read(subset.label, subset.markdown));
    for (const node of model.textNodes) texts.set(vennKey(node.sets), [...texts.get(vennKey(node.sets)) ?? [], read(node.label ?? node.id, node.markdown)]);
    const keys = new Set(drawn.map(subset => vennKey(subset.sets)));
    return {
      title: model.title ? [read(model.title, model.titleMarkdown)] : [],
      areas: [...keys].map(key => `${key}=${text([labels.get(key) ?? (key.includes(',') ? '' : key), ...texts.get(key) ?? []].join(' '))}`),
    };
  },
  // An area is a Group part whose text is its label, then its texts, a line each; an overlap without a label is named `A ∩ B`, not drawn.
  diagramma(raw) {
    const areas = (raw.parts ?? []).filter(part => part.kind === 'Group').map(part => {
      const id = String(part.id), all = String(part.text ?? ''), unnamed = id.replaceAll(',', ' ∩ ');
      const shown = id.includes(',') && (all === unnamed || all.startsWith(unnamed + '\n')) ? all.slice(unnamed.length) : all;
      return `${vennKey(id.split(','))}=${text(literal(shown))}`;
    });
    return { title: heading(raw), areas };
  },
};

// The items in each domain, and the transitions between domains with their labels. The five domains and their titles are
// always drawn. Confusion draws its first three items and a `+N more` badge for the rest (diagram-cynefin layout.ts).
const cynefin = {
  mermaid(model, config) {
    const read = reader(config);
    const items = domain => domain.name === 'confusion' && domain.items.length > 3
      ? [...domain.items.slice(0, 3).map(item => read(item.label, item.markdown)), `+${domain.items.length - 3} more`]
      : domain.items.map(item => read(item.label, item.markdown));
    return {
      title: model.title ? [read(model.title)] : [],
      items: model.domains.flatMap(domain => items(domain).map(item => `${domain.name}∋${item}`)),
      transitions: model.transitions.map(transition => `${transition.from}->${transition.to}:${read(transition.label ?? '', transition.markdown)}`),
    };
  },
  diagramma(raw) {
    const parts = graph(raw), shown = part => text(literal(String(part.text ?? '')));
    // Badges are centred on their domain and step down, out of it when there are many: a badge's domain is the one centred
    // above or below it that holds it, else the nearest. The overflow badge's text names the items it stands for after its first line.
    const middle = (box, axis = 0) => (box[axis] + box[axis + 2]) / 2, groups = parts.filter(part => part.kind === 'Group');
    const domain = part => {
      const column = groups.filter(group => Math.abs(middle(group.box) - middle(part.box)) < 2);
      return column.find(group => inside(group.box, part.box))
        ?? column.sort((a, b) => Math.abs(middle(a.box, 1) - middle(part.box, 1)) - Math.abs(middle(b.box, 1) - middle(part.box, 1)))[0] ?? part.parent;
    };
    const label = part => /^\+\d+ more\n/.test(part.text) ? part.text.split('\n')[0] : shown(part);
    return {
      title: heading(raw),
      items: parts.filter(part => part.kind === 'Node').map(part => `${domain(part)?.id ?? ''}∋${label(part)}`),
      transitions: parts.filter(part => part.kind === 'Edge').map(part => `${parts[part.from]?.id}->${parts[part.to]?.id}:${shown(part)}`),
    };
  },
};

// Every row in order under the root `/`: its path, with the description drawn beside it. A name may span lines, so a
// row's name and description are one fact. Whether a row is a folder is an icon, not a fact.
const treeview = {
  mermaid(model, config) {
    const read = reader(config), rows = ['/'];
    const walk = (node, path) => {
      const here = `${path}/${read(node.name, node.markdown)}`;
      // An empty name is an empty text beside its description, not a blank before it.
      rows.push(text(`${here}${read(node.name, node.markdown) ? ' ' : ''}${node.description ? read(node.description) : ''}`));
      // A row lies below the first line of each name above it.
      for (const child of node.children) walk(child, `${path}/${read(String(node.name).split(/<br\s*\/?>|\\n|\n/i)[0], node.markdown)}`);
    };
    for (const root of model.roots) walk(root, '');
    return { title: model.title ? [read(model.title)] : [], rows };
  },
  // A directory is a Group part and a file a Node part, each owned (`from`) by its directory; a description follows the name's lines.
  diagramma(raw) {
    const parts = raw.parts ?? [], shown = value => text(literal(String(value ?? '')));
    const path = part => part.from === undefined ? '' : `${path(parts[part.from])}/${shown(String(part.text ?? '').split('\n')[0])}`;
    return {
      title: heading(raw),
      rows: parts.filter(part => part.kind === 'Group' || part.kind === 'Node')
        .map(part => part.from === undefined ? shown(part.text) : text(`${path(parts[part.from])}/${shown(part.text)}`)),
    };
  },
};

// A JSON or YAML document is drawn as boxes of rows (diagram-json layout/boxes.ts, ported here): an object, or an array
// of scalars or mixed items, is a box; an array of non-empty objects or arrays fans out to a box per item; a non-empty
// nested value is a summary in its row, linked to its box. A box deeper than `json.collapseDepth`, or one a
// `path@{ view: collapsed }` names, is left out with all under it, and its row shows the collapsed marker (` …`) instead.
// A YAML alias to a nested value links to the boxes drawn for it. Boxes are named by their path, as Diagramma's parts
// are; a box's header is its key or `name[i]` on both sides, and the root's is the title.
const jsonCount = (n, one) => `${n} ${n === 1 ? one : `${one}s`}`;
const jsonDrawn = value => String(value).replace(/[\0-\x1f\x7f]|[\ud800-\udbff](?![\udc00-\udfff])|(?<![\ud800-\udbff])[\udc00-\udfff]/g,
  c => c === '\x7f' ? '\\u007f' : JSON.stringify(c).slice(1, -1));
const jsonNested = value => value.type === 'object' && value.members.length > 0 || value.type === 'array' && value.items.length > 0;
const jsonFans = value => value.type === 'array' && value.items.length > 0 && value.items.every(jsonNested);
function jsonCell(value, byAst) {
  switch (value.type) {
    case 'string': return !value.multiline && /^$|^ | $/.test(value.value) ? `"${jsonDrawn(value.value)}"` : value.multiline ? (value.value.endsWith('\n') ? value.value.slice(0, -1) : value.value).split('\n').map(jsonDrawn).join('\n') : jsonDrawn(value.value);
    case 'number': return value.text;
    case 'boolean': return String(value.value);
    case 'null': return 'null';
    case 'object': return value.members.length ? `{${jsonCount(value.members.length, 'key')}}` : '{ }';
    case 'array': return value.items.length ? `[${jsonCount(value.items.length, 'item')}]` : '[ ]';
    default: {
      const target = value.scalar ?? byAst.get(value.target);
      return target && target.type !== 'alias' && !jsonNested(target) ? `${jsonCell(target, byAst)} (*${value.name})`.trimStart() : `*${value.name}`;
    }
  }
}
function jsonBoxes(model, depthLimit = Infinity) {
  if (!model.root) return [];
  const byAst = new Map(), visit = value => {
    byAst.set(value.ast, value);
    for (const member of value.members ?? []) visit(member.value);
    for (const item of value.items ?? []) visit(item);
  };
  visit(model.root);
  const folded = new Set(model.folded), expanded = new Set(model.expanded);
  const boxesOf = (value, depth, name, header) => !jsonNested(value) ? []
    : jsonFans(value) ? value.items.map((item, i) => ({ value: item, depth, name: String(i), header: `${name}[${i}]` })) : [{ value, depth, name, header }];
  const deep = box => box.depth > depthLimit && !box.open;
  const out = [], todo = [{ value: model.root, depth: 0, name: '$', open: expanded.has(model.root.ast), header: model.title || undefined }];
  while (todo.length) {
    const box = todo.pop(), next = [], rows = [];
    const join = (key, of, all) => {
      const children = all.map(child => box.open || expanded.has(of.ast) || expanded.has(child.value.ast) ? { ...child, open: true } : child)
        .map(child => child.value !== of && folded.has(child.value.ast) && !folded.has(of.ast) && !deep(child) ? { ...child, stub: true } : child)
        .filter(child => child.stub || !(folded.has(of.ast) || folded.has(child.value.ast) || deep(child)));
      next.push(...children);
      const target = of.type === 'alias' && !of.scalar ? byAst.get(of.target) : undefined;
      rows.push({ key, text: jsonCell(of, byAst), folded: !children.length && all.length > 0, children: children.map(child => child.value.path),
        alias: target && target.type !== 'alias' && jsonNested(target) ? target : undefined });
    };
    if (!box.stub) {
      if (box.value.type === 'object') for (const member of box.value.members) join(jsonDrawn(member.key), member.value, boxesOf(member.value, box.depth + 1, jsonDrawn(member.key), jsonDrawn(member.key)));
      else if (box.value.type === 'array') box.value.items.forEach((item, i) => join(String(i), item, boxesOf(item, box.depth + 1, String(i), `${box.name}[${i}]`)));
      else rows.push({ text: jsonCell(box.value, byAst), children: [] });
    }
    out.push({ path: box.value.path, stub: box.stub, rows });
    todo.push(...next.reverse());
  }
  // An alias links to its target's box, or to the boxes of the items it fans out to, those that are drawn (D870).
  const drawn = new Set(out.map(box => box.path));
  for (const box of out) for (const item of box.rows) if (item.alias)
    item.children = drawn.has(item.alias.path) ? [item.alias.path] : jsonFans(item.alias) ? item.alias.items.map(child => child.path).filter(path => drawn.has(path)) : [];
  return out;
}
const json = {
  mermaid(model, config) {
    const boxes = jsonBoxes(model, config?.json?.collapseDepth ?? Infinity);
    const row = item => `${item.key === undefined ? '' : `${item.key}: `}${item.text}${item.folded ? ' …' : ''}`;
    return {
      title: model.title ? [text(literal(model.title))] : [],
      boxes: boxes.map(box => box.path),
      // An empty document is drawn as its brackets.
      rows: boxes.length === 1 && !boxes[0].rows.length && !boxes[0].stub ? [`${boxes[0].path}|${model.root.type === 'array' ? '[ ]' : '{ }'}`]
        : boxes.flatMap(box => box.rows.map(item => `${box.path}|${row(item)}`)),
      links: boxes.flatMap(box => box.rows.flatMap(item => item.children.map(child => `${box.path}|${item.key}>${child}`))),
    };
  },
  // A box is a Node part without an owner (its header); its rows are the Node parts it owns (`from`), each `key: value`,
  // and an Edge part runs from a row to the box it leads to.
  diagramma(raw) {
    const parts = raw.parts ?? [], nodes = parts.filter(part => part.kind === 'Node');
    const header = part => String(part.text ?? '');
    const key = part => /^(.*?): /s.exec(String(part.text ?? ''))?.[1];
    return {
      title: heading(raw),
      boxes: nodes.filter(part => part.from === undefined).map(header),
      rows: nodes.filter(part => part.from !== undefined).map(part => `${header(parts[part.from])}|${part.text}`),
      links: parts.filter(part => part.kind === 'Edge').map(part => `${header(parts[parts[part.from]?.from] ?? {})}|${key(parts[part.from] ?? {})}>${header(parts[part.to] ?? {})}`),
    };
  },
};

// Each frame's box by its id, with the name drawn on it (after the dot of a two-part name), and the relations between
// frames as Mermaid 13 decides them (diagram-eventmodeling structure.ts, ported here): a frame's `->>` sources placed
// already, each once, in frame order; a frame with none from the nearest earlier box in another lane, except the first
// frame and reset frames. The band and namespace of a two-part name give the lane.
const emBand = { ui: 'trigger', pcr: 'trigger', cmd: 'state', rmo: 'state', evt: 'stream' };
const eventmodeling = {
  mermaid(model, config) {
    const read = reader(config), frames = model.frames;
    const lane = frames.map(frame => { const parts = frame.name.split('.'); return parts.length === 2 ? `${emBand[frame.kind]} ${parts[0]}` : emBand[frame.kind]; });
    const first = new Map();
    frames.forEach((frame, index) => { if (!first.has(frame.id)) first.set(frame.id, index); });
    const relations = [], runStart = [];
    frames.forEach((frame, target) => {
      runStart.push(target > 0 && lane[target - 1] === lane[target] ? runStart[target - 1] : target);
      if (frame.sources.length) {
        for (const source of [...new Set(frame.sources)].map(id => first.get(id)).filter(k => k !== undefined && k <= target).sort((a, b) => a - b))
          relations.push([source, target]);
        return;
      }
      if (target === 0 || frame.reset) return;
      const source = lane[target - 1] === lane[target] ? runStart[target - 1] - 1 : target - 1;
      if (source >= 0) relations.push([source, target]);
    });
    const name = frame => { const parts = frame.name.split('.'); return read(parts.length === 2 ? parts[1] : frame.name); };
    return {
      boxes: frames.map(frame => `${frame.id}=${name(frame)}`),
      relations: relations.map(([source, target]) => `${frames[source].id}->${frames[target].id}`),
    };
  },
  diagramma(raw) {
    const parts = raw.parts ?? [], shown = part => text(literal(String(part.text ?? '').split('\n')[0]));
    return {
      boxes: parts.filter(part => part.kind === 'Node').map(part => `${part.id}=${shown(part)}`),
      relations: parts.filter(part => part.kind === 'Edge').map(part => `${parts[part.from]?.id}->${parts[part.to]?.id}`),
    };
  },
};

// ZenUML: the participants with their labels, every message in order as drawn in pixels (diagram-zenuml
// message-rows.ts): a call `method(args)`, a creation `«args»`, an assigned call's return labelled `name:Type`, and
// a self call's assignment drawn before it (`name:Type = read()`) instead of a return; and the comments drawn above statements, as
// markdown. Emoji shortcodes are drawn as glyphs, a participant's own before its label; a comment keeps them as written.
const ZEN_STARTER = '_STARTER_';
const zenuml = {
  mermaid(model, config) {
    const read = reader(config), messages = [], notes = [];
    const walk = statements => {
      for (const statement of statements ?? []) {
        if (statement.comment?.trim()) notes.push(read(statement.comment, true));
        switch (statement.kind) {
          case 'sync':
          case 'create': {
            const label = statement.kind === 'sync' ? statement.args === undefined ? statement.method : `${statement.method}(${statement.args})` : `«${statement.args || 'create'}»`;
            const assigned = [statement.assignee, statement.assigneeType].filter(Boolean).join(':'), self = statement.from === statement.to;
            messages.push(`${statement.from}->${statement.to}:${text(resolveEmoji(statement.assignee && self ? `${assigned} = ${label}` : label))}`);
            walk(statement.statements);
            if (statement.assignee && !self) messages.push(`${statement.to}->${statement.from}:${text(assigned)}`);
            break;
          }
          case 'async': case 'return': messages.push(`${statement.from}->${statement.to}:${read(resolveEmoji(statement.label))}`); break;
          case 'fragment': for (const section of statement.sections) walk(section.statements); break;
        }
      }
    };
    walk(model.statements);
    return {
      participants: model.participants.map(participant => `${participant.id}=${text((participant.emoji === undefined ? '' : `${emojiGlyph(participant.emoji)} `) + read(resolveEmoji(participant.label)))}`),
      messages, notes,
    };
  },
  diagramma(raw) {
    const parts = raw.parts ?? [], shown = part => text(literal(String(part.text ?? '').replaceAll('\\n', ' ')));
    const end = part => part?.kind === 'Group' && !part.id ? ZEN_STARTER : part?.id;
    return {
      participants: parts.filter(part => part.kind === 'Node').map(part => `${part.id}=${shown(part)}`),
      messages: parts.filter(part => part.kind === 'Edge').map(part => `${end(parts[part.from])}->${end(parts[part.to])}:${shown(part)}`),
      notes: parts.filter(part => part.kind === 'Note').map(shown).filter(Boolean),
    };
  },
};

// Agent flows: drawn as a flowchart, with Mermaid 13's own view rules (diagram-agentflow layout/prepare.ts): a flow is
// a frame, a collapsed one a card standing for everything folded into it; an edge to something folded ends at its
// card, one whose two distinct ends fold into the same card is dropped, and one with an end drawn nowhere is left out.
// A link is the drawn vertex's own (`vertex.link`: a click before the vertex or before a connector replaced it binds
// nothing), and a tooltip is drawn on a node or card only, not on a frame (render/render.ts `drawNode`).
const agentflow = {
  mermaid(model, config) {
    // A `labelType: markdown` label has no delimiters: backticks in it are code spans, not flowchart's "`…`" quotes.
    const read = reader(config), label = (value, type) => type === 'markdown'
      ? text(markdownLines(String(value ?? '').replace(/\$\$[\s\S]*?\$\$|\\n/gi, match => match.length > 2 ? match : '<br>')))
      : read(value);
    const shown = model.flows.filter(flow => flow.collapsedInto === undefined);
    const frames = shown.filter(flow => !flow.collapsed), cards = shown.filter(flow => flow.collapsed);
    const frameIds = new Set(frames.map(flow => flow.id)), title = new Map(frames.map(flow => [flow.id, label(flow.title, flow.labelType)]));
    const nodes = [...cards.map(flow => ({ id: flow.id, text: flow.title, labelType: flow.labelType, parent: flow.parent })),
      ...model.vertices.filter(vertex => vertex.collapsedInto === undefined && !frameIds.has(vertex.id) && !cards.some(flow => flow.id === vertex.id))];
    const into = new Map([...model.vertices, ...model.flows].filter(item => item.collapsedInto !== undefined).map(item => [item.id, item.collapsedInto]));
    const drawn = new Set([...nodes.map(node => node.id), ...frameIds]);
    const endpoint = id => frameIds.has(id) ? title.get(id) : id;
    const edges = [];
    for (const edge of model.edges) {
      const start = into.get(edge.start) ?? edge.start, end = into.get(edge.end) ?? edge.end;
      if (!drawn.has(start) || !drawn.has(end) || (start === end && edge.start !== edge.end)) continue;
      edges.push(/^(arrow_open|double)/.test(edge.type ?? '')
        ? `${[endpoint(start), endpoint(end)].sort().join('---')}:${label(edge.text, edge.labelType)}`
        : `${endpoint(start)}->${endpoint(end)}:${label(edge.text, edge.labelType)}`);
    }
    const parentOf = id => frameIds.has(id) ? id : undefined;
    return {
      nodes: nodes.map(node => `${node.id}=${label(node.text, node.labelType)}`),
      groups: frames.map(flow => title.get(flow.id)),
      members: [...nodes, ...frames].filter(item => parentOf(item.parent)).map(item => `${title.get(item.parent)}∋${endpoint(item.id)}`),
      edges,
      links: nodes.filter(node => node.link).map(node => `${node.id}=${node.link}`),
      tooltips: (model.tooltips ?? []).filter(([id]) => nodes.some(node => node.id === id)).map(([id, tip]) => `${id}=${text(tip)}`),
    };
  },
  diagramma(raw) {
    const { embeds, ...drawn } = flowchart.diagramma(raw);
    return { ...drawn, tooltips: (raw.parts ?? []).filter(part => part.kind === 'Node' && part.tooltip).map(part => `${part.id}=${text(part.tooltip)}`) };
  },
};

/**
 * Adapters by Mermaid diagram type (prepare().diagramType) and by corpus module. An adapter's `mermaid(model, config)` takes the source's resolved
 * configuration too, and returns null for a model it does not project.
 */
export const adapters = {
  flowchart, 'flowchart-v2': flowchart, sequence, state, stateDiagram: state, 'stateDiagram-v2': state,
  class: classDiagram, classDiagram, er, pie, gantt,
  mindmap, timeline, journey, kanban, sankey, 'sankey-beta': sankey, quadrant, quadrantChart: quadrant, packet, 'packet-beta': packet,
  treemap, 'treemap-beta': treemap, radar, 'radar-beta': radar, gitgraph, gitGraph: gitgraph, requirement, requirementDiagram: requirement,
  c4, xychart, 'xychart-beta': xychart, block, 'block-beta': block, architecture, 'architecture-beta': architecture,
  railroad, railroadEbnf: railroad, railroadAbnf: railroad, railroadPeg: railroad, ishikawa, 'ishikawa-beta': ishikawa,
  usecase, 'usecase-beta': usecase,
  wardley, 'wardley-beta': wardley,
  info, venn, 'venn-beta': venn, cynefin, 'cynefin-beta': cynefin,
  treeview, treeView: treeview, 'treeView-beta': treeview,
  json, yaml: json,
  eventmodeling,
  zenuml,
  agentflow, 'agentflow-beta': agentflow,
};

/**
 * Per corpus module, the syntax tokens (coverage row names, `T.<name>`) whose facts the adapter above projects: the
 * elements, containers, texts, links and edge ends a token writes. Agreement on the cases using any other token says
 * nothing about it, so agreement.mjs moves only these rows. Left out everywhere: the facts this file does not project
 * (arrow and line kinds, shapes, styling and classes, direction), accessibility text, callbacks and tooltips (except
 * where a list below holds them), axis and date formats, layout hints, and c4-beta, which has no adapter yet.
 */
export const projectedTokens = {
  agentflow: ['Flow', 'Global', 'Connector', 'End', 'Amp', 'Href'],
  architecture: ['Architecture'],
  block: ['Block', 'IdBlock', 'End'],
  c4: ['Boundary', 'EnterpriseBoundary', 'ContainerBoundary', 'NodeL', 'NodeR'],
  class: ['Namespace', 'NoteFor', 'Note'],
  cynefin: ['HeaderColon', 'String'],
  eventmodeling: ['Header'],
  flowchart: ['Href', 'Subgraph', 'End', 'Amp'],
  gantt: ['Gantt', 'Title', 'Section', 'HrefKeyword'],
  info: ['ShowInfo', 'Info'],
  packet: ['String'],
  radar: ['RadarBetaColon', 'Radar'],
  sequence: ['ParOver'],
  usecase: ['JsonDeclarationStart', 'Actor', 'SystemBoundary', 'End', 'Note', 'For', 'Include', 'Extend'],
  wardley: ['Anchor', 'Annotation', 'Accelerator', 'Deaccelerator', 'Note', 'Title'],
  xychart: ['XyChart', 'ChartOrientation', 'Title', 'XAxis', 'YAxis', 'Line', 'Bar'],
};

/** Multiset differences per fact list; ORDERED lists also compare order once their contents agree. */
export function compare(expected, actual) {
  const differences = {};
  for (const name of new Set([...Object.keys(expected), ...Object.keys(actual)])) {
    const a = (expected[name] ?? []).filter(value => value !== null), b = (actual[name] ?? []).filter(value => value !== null);
    const counts = new Map();
    for (const value of a) counts.set(value, (counts.get(value) ?? 0) + 1);
    const extra = [];
    for (const value of b) {
      const count = counts.get(value) ?? 0;
      if (count) counts.set(value, count - 1); else extra.push(value);
    }
    const missing = [...counts].flatMap(([value, count]) => Array(count).fill(value));
    if (missing.length || extra.length) differences[name] = { missing, extra };
    else if (ORDERED.has(name) && a.some((value, index) => value !== b[index])) differences[name] = { order: true };
  }
  return differences;
}
