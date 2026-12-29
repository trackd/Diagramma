/**
 * Graphs that grow, for refusals.mjs: twelve shapes in each type that lays out boxes and links, so that a size
 * limit is met by what drives it (long links, many links, groups, depth). `node growing-graphs.mjs <type> <engine> <shape> <nodes>`
 * prints one.
 */
import path from 'node:path';
import { pathToFileURL } from 'node:url';

export const growingTypes = ['flowchart', 'class', 'state', 'er', 'requirement', 'usecase', 'agentflow', 'swimlane'];

const chain = n => Array.from({ length: n - 1 }, (_, i) => [i, i + 1]);
/** 32-bit arithmetic only, so that the links are the same everywhere. */
function random(seed) {
  return n => {
    seed = seed + 0x6D2B79F5 | 0;
    let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
    t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
    return ((t ^ t >>> 14) >>> 0) % n;
  };
}

/** Each shape's links for `n` nodes; `labels` writes a label on each, `groups` puts the nodes in that many groups, one in another. */
export const growingShapes = {
  chain: { links: chain },
  row: { row: true, links: chain },
  star: { links: n => Array.from({ length: n - 1 }, (_, i) => [0, i + 1]) },
  back: { links: n => [...chain(n), ...Array.from({ length: Math.max(0, n - 2) }, (_, i) => [i + 2, 0])] },
  'back-label': { labels: true, links: n => growingShapes.back.links(n) },
  'back-groups': { groups: () => 3, links: n => growingShapes.back.links(n) },
  ladder: { links: n => [...chain(n), ...Array.from({ length: Math.floor(n / 2) }, (_, i) => [i, n - 1 - i]).filter(([a, b]) => b - a > 1)] },
  skip: { links: n => [...chain(n), ...Array.from({ length: Math.max(0, n - 10) }, (_, i) => [i, i + 10])] },
  random: { links: n => { const below = random(7); return [...chain(n), ...Array.from({ length: n }, () => [below(n), below(n)]).filter(([a, b]) => a !== b)]; } },
  layers: { links: n => { const w = Math.max(2, Math.floor(Math.sqrt(n))); return Array.from({ length: Math.max(0, n - w) }, (_, i) => Array.from({ length: w }, (_, j) => [Math.floor(i / w) * w + j, i + w])).flat(); } },
  dense: { links: n => Array.from({ length: n }, (_, a) => Array.from({ length: n - 1 - a }, (_, b) => [a, a + 1 + b])).flat() },
  deep: { groups: n => Math.min(90, Math.ceil(n / 2)), links: chain },
};

/** The nodes in nested groups: each group opens in the one before, holds its share of the nodes, and all close at the end. */
function nested(n, groups, open, member, close) {
  const each = Math.max(1, Math.floor(n / groups)), lines = [];
  for (let g = 0; g < groups; g++) {
    lines.push(open(g));
    for (let i = g * each; i < (g === groups - 1 ? n : Math.min(n, (g + 1) * each)); i++) lines.push(member(i));
  }
  return [...lines, ...Array(groups).fill(close)];
}

const written = {
  flowchart: (n, links, groups, labels, direction) => [`flowchart ${direction}`, ...groups ? nested(n, groups, g => `subgraph g${g}`, i => `a${i}`, 'end') : [], ...links.map(([a, b]) => `a${a}-->${labels ? '|x|' : ''}a${b}`)],
  agentflow: (n, links, groups, labels, direction) => [`agentflow-beta ${direction}`, ...groups ? nested(n, groups, g => `flow g${g}`, i => `a${i}`, 'end') : [], ...links.map(([a, b]) => `a${a}-->${labels ? '|x|' : ''}a${b}`)],
  state: (n, links, groups, labels, direction) => ['stateDiagram-v2', `direction ${direction}`, ...groups ? nested(n, groups, g => `state g${g} {`, i => `a${i}`, '}') : [], ...links.map(([a, b]) => `a${a}-->a${b}${labels ? ':x' : ''}`)],
  // A namespace of a namespace is one level: 13 joins their names.
  class: (n, links, groups, labels, direction) => ['classDiagram', `direction ${direction}`, ...groups ? ['namespace g {', ...Array.from({ length: n }, (_, i) => `class a${i}`), '}'] : [], ...links.map(([a, b]) => `a${a}-->a${b}${labels ? ':x' : ''}`)],
  er: (n, links, groups, labels, direction) => ['erDiagram', `direction ${direction}`, ...links.map(([a, b]) => `a${a}||--||a${b}:x`)],
  requirement: (n, links, groups, labels, direction) => ['requirementDiagram', `direction ${direction}`, ...Array.from({ length: n }, (_, i) => `element a${i}{\n}`), ...links.map(([a, b]) => `a${a}-traces->a${b}`)],
  // Six lanes, the steps dealt out in turn.
  swimlane: (n, links, groups, labels, direction) => [`swimlane-beta ${direction}`, ...Array.from({ length: Math.min(6, n) }, (_, lane) => [`subgraph L${lane}`, ...Array.from({ length: Math.ceil((n - lane) / 6) }, (_, i) => `a${lane + i * 6}[a]`), 'end']).flat(), ...links.map(([a, b]) => `a${a}-->${labels ? '|x|' : ''}a${b}`)],
  usecase: (n, links, groups, labels, direction) => ['usecase', `direction ${direction}`, ...Array.from({ length: n }, (_, i) => `a${i}(a)`), ...links.map(([a, b]) => `a${a}-->a${b}`)],
};
const grouped = new Set(['flowchart', 'agentflow', 'state', 'class']), labelled = new Set(['flowchart', 'agentflow', 'state', 'class', 'swimlane']);

/** Whether a type has the shape: links with a label or groups only where a shape without them would not draw the same. */
export const hasShape = (type, shape) => (!growingShapes[shape].groups || grouped.has(type) && !(shape === 'deep' && type === 'class')) && (!growingShapes[shape].labels || labelled.has(type));

/** One graph: `{ source, links }`. */
export function growingGraph(type, engine, shape, n) {
  const { links, groups, labels, row } = growingShapes[shape], edges = links(n);
  const lines = written[type](n, edges, groups?.(n) ?? 0, labels, row ? 'LR' : 'TB');
  return { source: `${engine === 'default' ? '' : `---\nconfig:\n  layout: ${engine}\n---\n`}${lines.join('\n')}\n`, links: edges.length };
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  const [type, engine, shape, nodes] = process.argv.slice(2);
  if (!growingTypes.includes(type) || !(shape in growingShapes) || !(Number(nodes) > 0)) throw new Error(`Usage: node growing-graphs.mjs <${growingTypes.join('|')}> <default|grid|tidy-tree> <${Object.keys(growingShapes).join('|')}> <nodes>`);
  process.stdout.write(growingGraph(type, engine, shape, Number(nodes)).source);
}
