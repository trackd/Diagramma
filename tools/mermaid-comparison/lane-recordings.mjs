/**
 * Records what each step of Mermaid 13's swimlane routing does to a drawing, for `LaneRouteTests`, which holds our port of the
 * steps to it, coordinate for coordinate:
 *   node lane-recordings.mjs --source-root <mermaid 13 checkout> --out <folder> [--generated 500] [--write]
 * Takes the swimlanes of the checkout, which have no link at a lane itself, some with such links, and as many generated ones as
 * asked for; the same ones each time. Test the lot with
 *   DIAGRAMMA_LANE_RECORDINGS=<folder> dotnet test --filter LaneRouteTests
 * --write also replaces the small set the tests come with: the smallest drawings in which every step that changes anything
 * does so, in every direction, and the lane links named in `kept`.
 *
 * A recording has the spacing of nodes and ranks, the lanes in order, whether edges between lanes rank nodes too, the nodes and
 * edges as the router gets them, parents and ends by their place in the list, and one entry per step, [name, routes, boxes]: the
 * routes ({ edge: [[x, y], …] }) and boxes ({ node: [x, y, width, height, title] }) that differ from the step before, 0 for none.
 */
import { registerHooks } from 'node:module';
import { readFileSync } from 'node:fs';
import { mkdir, readdir, rm, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { laneSources } from './lane-routes.mjs';

const fixtures = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', '..', 'tests', 'Diagramma.Tests', 'Fixtures', 'SwimlaneRoutes');

/** Has Mermaid's own files call `__lanes.step` after each step. */
function hook() {
  const call = (indent, name) => `\n${indent}globalThis.__lanes?.step('${name}');`;
  registerHooks({
    load(url, context, next) {
      const core = url.endsWith('/layout/swimlane/layoutCore.js'), post = url.endsWith('/layout/swimlane/postProcessing.js');
      if (!core && !post) return next(url, context);
      let source = readFileSync(fileURLToPath(url), 'utf8').replaceAll('\r\n', '\n');
      const route = '    routeForDirection(data4Layout, direction);', first = '    simplifyDetouredEdges(edges, nodes);';
      if (!source.includes(core ? route : first)) throw new Error(`${url} is not as in Mermaid 13.0.0.`);
      source = core
        ? source.replace(route, `    globalThis.__lanes?.start(data4Layout, direction);\n${route}${call('    ', 'router')}`)
          .replace(/^( {4})(postProcessSwimlaneLayout|reattachTerminals|fitLanesToRoutes|routeSelfLoops|fitLanesToTitles|placeNestedTitles)\((.*)\);$/gm, (line, indent, name) => line + call(indent, name))
        : source.replace(/^( +)(\w+)\((edges|edges, .*)\);$/gm, (line, indent, name) => line + call(indent, name))
          .replace(first, `${call('    ', 'orthogonalize').slice(1)}\n${first}`);
      return { format: 'module', source, shortCircuit: true };
    },
  });
}

/** What `__lanes` is told, as a recording. */
class Recorder {
  start(data, direction) {
    const place = new Map(data.nodes.map((node, i) => [node.id, i]));
    this.data = data;
    this.drawing = {
      direction, spacing: [data.config.flowchart.nodeSpacing, data.config.flowchart.rankSpacing], lanes: data.laneOrder?.map(id => place.get(id)),
      ...(data.config.swimlane?.ignoreCrossLaneEdges === false ? { crossLanes: true } : {}),
      nodes: data.nodes.map(node => ({
        group: node.isGroup || undefined, label: node.isEdgeLabel || undefined, parent: place.get(node.parentId), shape: node.shape,
        box: box(node), padding: node.padding, titleSize: node.titleSize, paddingBox: node.paddingBox, contentTop: node.swimlaneContentTop,
      })),
      edges: data.edges.map(edge => ({ from: place.get(edge.start), to: place.get(edge.end), label: place.get(edge.labelNodeId), layoutOnly: edge.isLayoutOnly || undefined })),
      steps: [],
    };
    [this.routes, this.boxes] = [[], data.nodes.map(node => JSON.stringify(box(node)))];
  }

  step(name) {
    const changed = (items, before, read) => {
      const found = {};
      items.forEach((item, i) => {
        const now = JSON.stringify(read(item));
        if (now !== before[i]) found[i] = JSON.parse(before[i] = now);
      });
      return Object.keys(found).length ? found : 0;
    };
    this.drawing.steps.push([name, changed(this.data.edges, this.routes, edge => edge.points?.map(({ x, y }) => [x, y]) ?? []), changed(this.data.nodes, this.boxes, box)]);
  }
}

const box = ({ x, y, width, height, groupTitleRect: title }) => [x ?? null, y ?? null, width ?? null, height ?? null, ...title ? [[title.left, title.top, title.right, title.bottom]] : []];

/** Swimlanes of 2 to 6 lanes with groups, labels, loops, links back and twins, from one seed. */
function* generated(count) {
  let seed = 20261224;
  const next = () => {
    seed = (seed + 0x6D2B79F5) | 0;
    let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
    t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
    return ((t ^ t >>> 14) >>> 0) / 4294967296;
  }, pick = n => Math.floor(next() * n);
  for (let k = 0; k < count; k++) {
    const lanes = 2 + pick(5), nodes = lanes + 2 + pick(lanes * 3), lines = [`swimlane-beta ${['TB', 'LR', 'TB', 'RL', 'BT'][pick(5)]}`];
    const members = Array.from({ length: lanes }, () => []);
    for (let i = 0; i < nodes; i++) members[i < lanes ? i : pick(lanes)].push(i);
    members.forEach((lane, l) => {
      lines.push(`  subgraph L${l}[Lane ${l}]`);
      const nested = lane.length >= 3 && next() < 0.3;
      lane.forEach((i, j) => {
        if (nested && j === 1) lines.push(`    subgraph G${l}[Group ${l}]`);
        const shape = next();
        lines.push(`    n${i}` + (shape < .18 ? `{Ask ${i}?}` : shape < .25 ? `((c${i}))` : shape < .3 ? `{{h ${i}}}` : shape < .45 ? `[A longer step ${i}]` : `[n${i}]`));
        if (nested && j === lane.length - 1) lines.push('    end');
      });
      lines.push('  end');
    });
    for (let e = 0, edges = nodes - 1 + pick(Math.ceil(nodes * .7)); e < edges; e++) {
      const tree = e < nodes - 1;
      let to = tree ? e + 1 : 0, from = tree ? Math.max(0, to - 1 - pick(3)) : pick(nodes);
      if (!tree && from === (to = pick(nodes)) && next() < .8) to = (from + 1) % nodes;
      if (tree && next() < .06) [from, to] = [to, from];
      lines.push(`  n${from} -->${next() < .2 ? `|${['yes', 'no', 'a longer label'][pick(3)]}| ` : ' '}n${to}`);
    }
    yield { name: `generated-${k}`, source: `${lines.join('\n')}\n` };
  }
}

/** Links to, from and between lanes, to a nested group and to a lane's own box, with a label and without, and a lane in a circle. */
function* laneLinks() {
  const kinds = {
    'through': label => [`A --> ${label}Work`, `Work --> ${label}Q`], 'between': label => [`Work --> ${label}Rest`], 'own': label => [`Work --> ${label}C`],
    'nested': label => [`A --> ${label}Inner`, `Inner --> ${label}G`], 'circle': label => [`Z --> ${label}Work`, `Work --> ${label}start`],
    'chain': label => [`Work --> ${label}Q`, `Q --> ${label}Rest`, `Rest --> ${label}P`, `P --> ${label}B`], 'loops': label => [`Work --> ${label}Work`, `Inner --> ${label}Inner`],
  };
  for (const direction of ['TB', 'LR', 'BT', 'RL']) for (const [kind, links] of Object.entries(kinds)) for (const label of ['', '|yes| '])
    yield {
      name: `lane-links-${kind}${label && '-labelled'}-${direction.toLowerCase()}`,
      source: `swimlane-beta ${direction}\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n`
        + `  subgraph Rest\n    F --> G\n  end\n  A --> Z\n${links(label).map(link => `  ${link}\n`).join('')}`,
    };
}

/** The lane links the tests come with. */
const kept = ['through-tb', 'through-labelled-lr', 'between-labelled-bt', 'nested-rl', 'chain-tb', 'loops-labelled-lr'].map(name => `lane-links-${name}`);

/** The smallest recordings that together have every step at work, in every direction. */
function smallSet(recordings) {
  const wanted = new Map(), set = recordings.filter(({ name }) => kept.includes(name));
  const uses = ({ drawing }) => new Set(drawing.steps.flatMap(([name, routes, boxes]) => routes || boxes ? [name, `${name} ${drawing.direction}`] : []));
  for (const recording of recordings) for (const use of uses(recording)) wanted.set(use, 1);
  for (;;) {
    let best = null, most = 0;
    for (const recording of recordings) {
      const worth = [...uses(recording)].filter(use => wanted.get(use) > 0).length / recording.text.length;
      if (worth > most && !set.includes(recording)) [best, most] = [recording, worth];
    }
    if (!best) return set;
    set.push(best);
    for (const use of uses(best)) wanted.set(use, wanted.get(use) - 1);
  }
}

const args = process.argv.slice(2), option = name => { const i = args.indexOf(name); return i < 0 ? null : args.splice(i, 2)[1]; };
const root = option('--source-root'), out = option('--out'), count = Number(option('--generated') ?? 500), write = args.includes('--write');
if (!root || !out) throw new Error('Usage: node lane-recordings.mjs --source-root <mermaid 13 checkout> --out <folder> [--generated 500] [--write]');
hook();
const { default: mermaid } = await import('mermaid13');
mermaid.initialize({ startOnLoad: false, fontFamily: 'Arial' });
await mkdir(out, { recursive: true });
const recordings = [], recorder = globalThis.__lanes = new Recorder();
let refused = 0;
for (const { name, source } of [...await laneSources(root), ...laneLinks(), ...generated(count)]) {
  recorder.drawing = null;
  try { await mermaid.render(`lanes-${recordings.length + refused}`, source); } catch { refused++; continue; }
  if (!recorder.drawing) continue; // Lanes without the flowchart's engine.
  const text = JSON.stringify(recorder.drawing);
  recordings.push({ name, text, drawing: recorder.drawing });
  await writeFile(path.join(out, `${name}.json`), text);
}
console.log(`${recordings.length} drawings recorded, ${refused} refused by Mermaid.`);
if (write) {
  await mkdir(fixtures, { recursive: true });
  for (const file of await readdir(fixtures)) if (file.endsWith('.json')) await rm(path.join(fixtures, file));
  const set = smallSet(recordings);
  for (const { name, text } of set) await writeFile(path.join(fixtures, `${name}.json`), text);
  console.log(`${set.length} of them written to the tests, ${set.reduce((sum, { text }) => sum + text.length, 0)} bytes.`);
}
