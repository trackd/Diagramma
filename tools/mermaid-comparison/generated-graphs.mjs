/**
 * Graphs for the layered engine that no corpus holds: sizes, groups and links by chance, from a fixed seed, so that every machine
 * draws the same ones. The comparison is `node layered-routes.mjs --generated <count> …`; `node generated-graphs.mjs <index>` prints one.
 */
import path from 'node:path';
import { pathToFileURL } from 'node:url';

/** The types the graphs take turns in. */
export const generatedTypes = ['flowchart', 'state', 'class', 'er'];

/** A mulberry32 generator: whole 32-bit arithmetic only, the same everywhere. */
export function random(seed) {
  return () => {
    seed = seed + 0x6D2B79F5 | 0;
    let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
    t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
    return ((t ^ t >>> 14) >>> 0) / 4294967296;
  };
}

const words = ['Orders', 'Users', 'Cache', 'Billing', 'API gateway', 'SQL', 'Queue', 'Mail', 'Search index', 'Audit', 'Report', 'Login', 'Stock', 'Web', 'Payment provider', 'Log', 'Sync', 'Export', 'Rules', 'Notifier', 'Archive', 'Import job', 'Session', 'Price list', 'Router'];

/** One graph: 5 to 25 boxes, 0 to 4 groups, some in another group, links over one or more ranks and some back up them. */
function graph(seed) {
  const next = random(seed), below = n => Math.floor(next() * n);
  const count = 5 + below(21), groups = below(5);
  const parents = Array.from({ length: groups }, (_, g) => g > 0 && next() < 0.3 ? below(g) : -1);
  // Neighbours are likely to be in one group, as in drawings people write.
  const nodes = Array.from({ length: count }, (_, i) => ({ id: `N${i}`, label: words[i], group: groups && next() < 0.75 ? Math.min(groups - 1, Math.floor(i * groups / count)) : -1 }));
  const links = [], seen = new Set();
  const add = (from, to) => { if (from !== to && !seen.has(`${from},${to}`)) { seen.add(`${from},${to}`); links.push({ from, to, label: next() < 0.2 ? ['uses', 'sends to', 'yes', 'no'][below(4)] : '' }); } };
  for (let i = 1; i < count; i++) if (next() < 0.9) add(Math.max(0, i - 1 - below(4)), i);
  for (let extra = below(Math.ceil(count * 0.6) + 1); extra > 0; extra--) {
    const a = below(count), b = below(count);
    add(Math.min(a, b), Math.max(a, b));
  }
  for (let back = next() < 0.35 ? 1 + below(2) : 0; back > 0; back--) {
    const a = below(count), b = below(count);
    add(Math.max(a, b), Math.min(a, b));
  }
  return { direction: next() < 0.5 ? 'LR' : 'TD', parents, nodes, links, next };
}

/** A block per group with its members, groups in their parents. */
function blocks({ parents, nodes }, open, member, close) {
  const lines = [];
  const write = (group, indent) => {
    for (const node of nodes) if (node.group === group) lines.push(indent + member(node));
    parents.forEach((parent, g) => {
      if (parent !== group) return;
      // An empty group is a box or nothing, by type.
      if (!nodes.some(node => { let at = node.group; while (at >= 0 && at !== g) at = parents[at]; return at === g; })) return;
      lines.push(indent + open(g));
      write(g, `${indent}  `);
      lines.push(indent + close);
    });
  };
  write(-1, '  ');
  return lines;
}

const written = {
  flowchart(graph) {
    const shapes = [['[', ']'], ['[', ']'], ['[', ']'], ['(', ')'], ['{', '}'], ['[(', ')]'], ['((', '))']];
    const shape = new Map(graph.nodes.map(node => [node.id, shapes[Math.floor(graph.next() * shapes.length)]]));
    return [`flowchart ${graph.direction}`, ...blocks(graph, g => `subgraph G${g}[Group ${g}]`, ({ id, label }) => `${id}${shape.get(id)[0]}${label}${shape.get(id)[1]}`, 'end'),
      ...graph.links.map(({ from, to, label }) => `  N${from} -->${label && `|${label}|`} N${to}`)];
  },
  state(graph) {
    return ['stateDiagram-v2', `  direction ${graph.direction === 'TD' ? 'TB' : 'LR'}`, ...blocks(graph, g => `state "Group ${g}" as G${g} {`, ({ id, label }) => `state "${label}" as ${id}`, '}'),
      ...graph.links.map(({ from, to, label }) => `  N${from} --> N${to}${label && ` : ${label}`}`)];
  },
  // Classes nest in no namespace of a namespace here: 13 joins their names.
  class(graph) {
    const flat = { ...graph, parents: graph.parents.map(() => -1) }, heads = ['-->', '--|>', '--*', '..>', '--'];
    return ['classDiagram', `  direction ${graph.direction === 'TD' ? 'TB' : 'LR'}`, ...blocks(flat, g => `namespace Group${g} {`, ({ id, label }) => `class ${id}["${label}"]`, '}'),
      ...graph.links.map(({ from, to, label }) => `  N${from} ${heads[(from + to) % heads.length]} N${to}${label && ` : ${label}`}`)];
  },
  er(graph) {
    const ends = ['||--o{', '}o--||', '||--||', '}|..|{'];
    return ['erDiagram', `  direction ${graph.direction === 'TD' ? 'TB' : 'LR'}`, ...blocks(graph, g => `subgraph G${g} ["Group ${g}"]`, ({ id, label }) => `${id}["${label}"]`, 'end'),
      ...graph.links.map(({ from, to, label }) => `  N${from} ${ends[(from + to) % ends.length]} N${to} : "${label}"`)];
  },
};

/** The first `count` graphs, `{ module, id, source }` as a case of the conformance corpus. */
export function generatedCases(count, seed = 13) {
  return Array.from({ length: count }, (_, i) => {
    const module = generatedTypes[i % generatedTypes.length];
    return { module, id: `generated/${module} ${i}`, source: `${written[module](graph(seed * 100_003 + i)).join('\n')}\n` };
  });
}

/**
 * Small flowcharts for `layout: compass`: 4 to 12 boxes, up to two groups whose members lie anywhere, every fourth link with a label. Dense
 * enough for lines to meet on one track, which is what `node layered-routes.mjs --compass 100 …` counts.
 */
export function compassCases(count, seed = 7) {
  const next = n => { seed = Math.imul(seed, 1103515245) + 12345 >>> 0; return (seed >>> 16) % n; };
  return Array.from({ length: count }, (_, i) => {
    const boxes = 4 + next(9), groups = next(3);
    const lines = ['---', 'config:', '  layout: compass', '---', `flowchart ${next(2) ? 'TD' : 'LR'}`], members = Array.from({ length: groups }, () => []);
    for (let box = 0; box < boxes; box++) {
      lines.push(`  n${box}[Node ${box}]`);
      if (groups && next(2)) members[next(groups)].push(box);
    }
    members.forEach((mine, g) => { if (mine.length) lines.push(`  subgraph g${g}[Group ${g}]`, ...mine.map(box => `    n${box}`), '  end'); });
    for (let link = 0; link < boxes - 1 + next(4); link++) {
      const to = link + 1 < boxes ? link + 1 : next(boxes);
      let from = link + 1 < boxes ? next(to) : next(boxes);
      if (from === to) from = (from + 1) % boxes;
      lines.push(`  n${from} -->${next(4) ? '' : `|lab ${link}|`} n${to}`);
    }
    return { module: 'flowchart', id: `generated/compass ${i}`, source: `${lines.join('\n')}\n` };
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  const index = Number(process.argv[2]);
  if (!Number.isInteger(index) || index < 0) throw new Error('Usage: node generated-graphs.mjs <index>');
  process.stdout.write(generatedCases(index + 1)[index].source);
}
