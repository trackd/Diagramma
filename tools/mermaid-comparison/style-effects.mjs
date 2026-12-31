/**
 * What a style does: small sources of every Mermaid 13 type that takes styles, with one element styled by one property at a time, on each kind
 * of element and in each form (`style`, `classDef`, `:::`, `linkStyle`, the macros of c4). Mermaid 13 and Diagramma draw each source and the
 * same one with a declaration that does nothing, and what the property changes is compared: colours with their opacity, line widths, dashes, caps and
 * joins, the corners of boxes, and the look of words. Places and sizes are not compared; neither is what differs without the style.
 *   node style-effects.mjs [--type a,b] [--on <element regex>] [--style <regex>] [--short] [--list <n>] [--causes] [--table <file>] [--json <file>]
 *   node style-effects.mjs --print <id>
 * `--short` takes one or two values a property. `--table` writes, per type and element, what each property does on both sides.
 * Needs CHROME_PATH; DIAGRAMMA_EXPORTER names a built Diagramma.Exporter.dll, else it is built.
 */
import path from 'node:path';
import { readFileSync } from 'node:fs';
import { writeFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';

/** The values of each property; the first are the short list, up to the `null`. The last group has no property Mermaid knows. */
const values = {
  fill: ['#f96', 'none', null, 'transparent', 'rgb(20 200 90 / 50%)', 'rgb(20\\,200\\,90)', 'rgb(20,200,90)', 'gold !important', '#f968', 'hsl(200 60% 50%)', 'currentColor', 'notacolour'],
  stroke: ['#c0f', 'none', null, 'transparent', 'rgb(20 200 90 / 50%)', 'teal !important', 'notacolour'],
  color: ['#083', null, 'none', 'transparent', 'rgb(20 100 90 / 50%)', 'navy !important', 'notacolour'],
  'stroke-width': ['6px', '0', null, '3', '2.5px', '0.2em', '3pt', '1mm', '-2', 'abc', '5px !important'],
  rx: ['12', '0', null, '9px', '0.5em', '6pt', '10%', '900', '-5', 'abc'],
  ry: ['7', null, '0', '12px'],
  'stroke-dasharray': ['6 3', null, '2', 'none', '1em 4px', '0', 'abc'],
  'stroke-opacity': ['0.4', null, '25%', '0', '3', '-1'],
  'fill-opacity': ['0.3', null, '60%', '0', '3', 'abc'],
  opacity: ['0.5', null, '20%', '0', '2'],
  'stroke-linecap': ['round', null, 'square', 'butt', 'pointed'],
  'stroke-linejoin': ['round', null, 'bevel', 'miter', 'sharp'],
  'font-size': ['22px', null, '150%', '1.5em', '15pt', 'x-large', 'larger', '20', '0', '-3px', 'huge'],
  'font-weight': ['bold', '300', null, '600', '500', '700', '900', 'bolder', 'lighter', 'normal', '450'],
  'font-style': ['italic', null, 'oblique', 'normal', 'slanted'],
  'font-family': ['Georgia', null, 'monospace', "'Courier New'", 'NoSuchFont', 'a;b'],
  'text-decoration': ['underline', 'line-through', null, 'overline', 'underline line-through', 'none', 'wavy'],
  'letter-spacing': ['3px', null, '0.2em', '-1px', 'normal', '10%'],
  'mix-blend-mode': ['multiply', null, 'normal', 'screen'],
  // Two at once: one alone does nothing, or another thing.
  both: ['rx:12,ry:4', 'fill:#f96,fill-opacity:0.3', null, 'fill:#f96,opacity:0.5,fill-opacity:0.5', 'stroke:#c0f,stroke-opacity:0.4', 'stroke-dasharray:6 3,stroke-dashoffset:4', 'stroke-dasharray:6 3,stroke-linecap:round', 'stroke-dasharray:6 3,stroke-width:4px',
    'stroke:#c0f,stroke-width:4px', 'fill:#f96,fill:#69f', 'fill:#f96 !important,fill:#69f', 'fill:none,stroke:none', 'fill:#222', 'color:#083,fill:#222', 'FILL:#f96', 'font-weight:bold,font-style:italic'],
  none: ['text-align:right', 'padding:20px', null, 'border-radius:9px', 'width:300px', 'background:red', 'background-color:red', 'display:none', 'text-transform:uppercase', 'line-height:3', 'filter:blur(3px)', 'font:bold 20px serif', 'fill', 'min-width:200px', 'cursor:pointer'],
};

const flow = head => ({
  'box, style': `${head} LR\nA[Orders] --> B[Users]\nstyle A STYLE\n`,
  'round box': `${head} LR\nA(Orders) --> B[Users]\nstyle A STYLE\n`,
  'other shapes': `${head} LR\nA{Paid?} --> B[(Store)]\nB --> C{{Six}}\nC --> D([Pill])\nD --> E[[Sub]]\nstyle A STYLE\nstyle B STYLE\nstyle C STYLE\nstyle D STYLE\nstyle E STYLE\n`,
  'metadata shapes': `${head} LR\nA@{ shape: doc, label: "Doc" } --> B@{ shape: st-rect, label: "Many" }\nB --> C@{ shape: lin-rect, label: "Lined" }\nstyle A STYLE\nstyle B STYLE\nstyle C STYLE\n`,
  'classDef and :::': `${head} LR\nA[Orders]:::hot --> B[Users]\nclassDef hot STYLE\n`,
  'classDef default': `${head} LR\nA[Orders] --> B[Users]\nclassDef default STYLE\n`,
  'group': `${head} LR\nsubgraph G [Group]\nA[Orders]\nend\nA --> B[Users]\nstyle G STYLE\n`,
  'line, linkStyle': `${head} LR\nA[Orders] -->|yes| B[Users]\nB --> C[Mail]\nlinkStyle 0 STYLE\n`,
  'line, default': `${head} LR\nA[Orders] -->|yes| B[Users]\nlinkStyle default STYLE\n`,
  'dotted line': `${head} LR\nA[Orders] -.-> B[Users]\nlinkStyle 0 STYLE\n`,
  'line, class': `${head} LR\nA[Orders] e1@-->|yes| B[Users]\nclassDef hot STYLE\nclass e1 hot\n`,
});
/** Per type: the module name of the corpora, and its elements as sources with `STYLE` where the declarations go. */
const types = {
  flowchart: ['flowchart', flow('flowchart')],
  swimlane: ['flowchart', (({ box, ...rest }) => ({ ...rest, lane: 'swimlane-beta LR\nsubgraph L1 [Sales]\nA[Order]\nend\nsubgraph L2 [Stock]\nB[Pick]\nend\nA -->|sends| B\nstyle L1 STYLE\n' }))(flow('swimlane-beta'))],
  agentflow: ['agentflow', { ...flow('agentflow-beta'), 'dotted line': 'agentflow-beta LR\nA[Orders] -.- B[Users]\nlinkStyle 0 STYLE\n', group: 'agentflow-beta LR\nflow G [Group]\nA[Plan]\nend\nA --> B[Search]\nstyle G STYLE\n' }],
  class: ['class', {
    'box, style': 'classDiagram\nclass A {\n+int id\n+go() bool\n}\nA --> B\nstyle A STYLE\n', 'classDef and :::': 'classDiagram\nclass A:::hot {\n+int id\n}\nA --> B\nclassDef hot STYLE\n',
    'classDef default': 'classDiagram\nclass A {\n+int id\n}\nA --> B\nclassDef default STYLE\n', 'annotation': 'classDiagram\nclass A {\n<<interface>>\n+int id\n}\ncssClass "A" hot\nclassDef hot STYLE\n',
    'namespace': 'classDiagram\nnamespace N {\nclass A\n}\nA --> B\nstyle N STYLE\n',
  }],
  state: ['state', {
    'box, style': 'stateDiagram-v2\nA --> B\nstyle A STYLE\n', 'classDef and class': 'stateDiagram-v2\nA --> B\nclassDef hot STYLE\nclass A hot\n', 'described': 'stateDiagram-v2\nA : Idle\nA : waits here\nA --> B\nstyle A STYLE\n',
    'composite': 'stateDiagram-v2\nstate G {\nA --> B\n}\nG --> C\nclassDef hot STYLE\nclass G hot\n', 'choice and fork': 'stateDiagram-v2\nstate D <<choice>>\nstate F <<fork>>\nA --> D\nD --> F\nF --> B\nclassDef hot STYLE\nclass D hot\nclass F hot\n',
    'start and end': 'stateDiagram-v2\nclassDef hot STYLE\n[*]:::hot --> A\n', 'note': 'stateDiagram-v2\nA --> B\nnote right of A : Look\nstyle A STYLE\n',
  }],
  er: ['er', {
    'table, style': 'erDiagram\nA {\nint id PK "key"\nstring name\n}\nA ||--o{ B : has\nstyle A STYLE\n', 'empty table': 'erDiagram\nA ||--o{ B : has\nstyle A STYLE\n', 'classDef and :::': 'erDiagram\nA:::hot {\nint id\n}\nA ||--o{ B : has\nclassDef hot STYLE\n',
    'classDef default': 'erDiagram\nA {\nint id\n}\nA ||--o{ B : has\nclassDef default STYLE\n', 'group': 'erDiagram\nsubgraph G [Group]\nA\nend\nA ||--o{ B : has\nstyle G STYLE\n',
  }],
  requirement: ['requirement', {
    'box, style': 'requirementDiagram\nrequirement a {\nid: 1\ntext: Be fast\n}\nelement b {\ntype: part\n}\nb - satisfies -> a\nstyle a STYLE\n', 'classDef and :::': 'requirementDiagram\nrequirement a:::hot {\nid: 1\n}\nelement b {\ntype: part\n}\nb - satisfies -> a\nclassDef hot STYLE\n',
    'classDef default': 'requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\ntype: part\n}\nb - satisfies -> a\nclassDef default STYLE\n', 'element': 'requirementDiagram\nelement b {\ntype: part\n}\nclass b hot\nclassDef hot STYLE\n',
  }],
  usecase: ['usecase', {
    'use case, style': 'usecase\nactor User\nLogin(Sign in)\nUser --> Login\nstyle Login STYLE\n', 'actor': 'usecase\nactor User\nLogin(Sign in)\nUser --> Login\nstyle User STYLE\n', 'classDef and :::': 'usecase\nactor User\nLogin(Sign in):::hot\nUser --> Login\nclassDef hot STYLE\n',
    'classDef default': 'usecase\nactor User\nLogin(Sign in)\nUser --> Login\nclassDef default STYLE\n', 'boundary': 'usecase\nactor User\nsystemBoundary Shop\nLogin(Sign in)\nend\nUser --> Login\nstyle Shop STYLE\n',
    'line': 'usecase\nactor User\nLogin(Sign in)\nUser e1@-- uses --> Login\nstyle e1 STYLE\n',
  }],
  block: ['block', {
    'box, style': 'block\ncolumns 2\nA["Orders"] B["Users"]\nstyle A STYLE\n', 'round box': 'block\ncolumns 2\nA("Orders") B["Users"]\nstyle A STYLE\n', 'other shapes': 'block\ncolumns 3\nA{"Paid?"} B[("Store")] C{{"Six"}}\nstyle A STYLE\nstyle B STYLE\nstyle C STYLE\n',
    'classDef and class': 'block\ncolumns 2\nA["Orders"] B["Users"]\nclassDef hot STYLE\nclass A hot\n', 'classDef default': 'block\ncolumns 2\nA["Orders"] B["Users"]\nclassDef default STYLE\n', 'composite': 'block\ncolumns 2\nblock:G\nA["Orders"]\nend\nB["Users"]\nstyle G STYLE\n',
  }],
  treemap: ['treemap', { 'section': 'treemap-beta\n"Root"\n  "Part":::hot\n    "Leaf": 30\n    "Other": 20\nclassDef hot STYLE;\n', 'leaf': 'treemap-beta\n"Root"\n  "Leaf": 30:::hot\n  "Other": 20\nclassDef hot STYLE;\n' }],
  json: ['json', { 'row': 'json-beta\nclassDef hot STYLE\nclass b.c hot\n{ "a": 1, "b": { "c": "text", "d": 2 } }\n', 'box': 'json-beta\nstyle b STYLE\n{ "a": 1, "b": { "c": "text", "d": 2 } }\n' }],
  yaml: ['yaml', { 'row': 'yaml-beta\nclassDef hot STYLE\nclass b.c hot\n---\na: 1\nb:\n  c: text\n' }],
  venn: ['venn', { 'set': 'venn-beta\nset A["One"]\nset B["Two"]\nunion A,B["Both"]\nstyle A STYLE\n', 'overlap': 'venn-beta\nset A["One"]\nset B["Two"]\nunion A,B["Both"]\nstyle A,B STYLE\n', 'text': 'venn-beta\nset A["One"]\n  text t1["Inside"]\nset B["Two"]\nstyle t1 STYLE\n' }],
};
/** Mindmap, kanban and architecture have no style statement: a class name there gives nothing (`classDef` is a node of the text).
 * The types whose styles have words of their own: the elements, then the declarations each takes. */
const c4Colours = ['"#f96"', '"red"', '"transparent"', '"rgb(20 200 90 / 50%)"', '"none"', '"notacolour"'], quadrantStyles = ['radius: 12', 'radius: 0', 'color: #ff3300', 'color: ff3300', 'color: #f30', 'color: red', 'stroke-color: #00ff0f', 'stroke-width: 5px', 'stroke-width: 5', 'stroke-color: #00ff0f, stroke-width: 5px', 'opacity: 0.5', 'fill: #f96'];
const own = {
  c4: ['c4', { 'element': ['C4Context\nPerson(a, "Ann", "Buys")\nSystem(b, "Shop")\nRel(a, b, "Uses", "HTTPS")\nUpdateElementStyle(a, STYLE)\n', ['bgColor', 'fontColor', 'borderColor'].flatMap(name => c4Colours.map(value => `$${name}=${value}`)).concat('$shadowing="true"', '$shape="RoundedBoxShape()"', '$legendText="x"', '$sprite="x"')],
    'boundary': ['C4Context\nBoundary(g, "Zone") {\nSystem(b, "Shop")\n}\nUpdateElementStyle(g, STYLE)\n', ['bgColor', 'fontColor', 'borderColor'].flatMap(name => c4Colours.slice(0, 2).map(value => `$${name}=${value}`))],
    'relation': ['C4Context\nPerson(a, "Ann")\nSystem(b, "Shop")\nRel(a, b, "Uses", "HTTPS")\nUpdateRelStyle(a, b, STYLE)\n', ['textColor', 'lineColor'].flatMap(name => c4Colours.map(value => `$${name}=${value}`))] }],
  'c4-beta': ['c4', Object.fromEntries([['element', 'store', 'c4-beta container\nperson ann "Ann"\ncontainer db "Ledger" "Keeps it" :::store\nann --> db : "Reads"\nstyle store STYLE\n'], ['kind', 'person', 'c4-beta\nperson ann "Ann"\nsoftwareSystem b "Shop"\nstyle person STYLE\n'],
    ['group', 'g', 'c4-beta\nsoftwareSystem b "Shop" :::zone {\ncontainer c "Web"\n}\nstyle zone STYLE\n'], ['relation', 'r', 'c4-beta\nperson ann "Ann"\nsoftwareSystem b "Shop"\nann --> b : "Uses" :::slow\nstyle slow STYLE\n']]
    .map(([name, , source]) => [name, [source, ['fill', 'stroke', 'color'].flatMap(key => ['#f96', 'red', 'transparent', 'rgb(20 200 90 / 50%)', 'notacolour'].map(value => `${key}:${value}`)).concat('shape:cylinder', 'shape:rounded', 'line:dashed', 'line:dotted', 'border:dashed', 'opacity:0', 'stroke-width:4', 'rx:8')]]))],
  quadrant: ['quadrant', { 'point': ['quadrantChart\nx-axis Low --> High\nA: [0.3, 0.6] STYLE\nB: [0.7, 0.2]\n', quadrantStyles], 'classDef and :::': ['quadrantChart\nx-axis Low --> High\nA:::hot: [0.3, 0.6]\nB: [0.7, 0.2]\nclassDef hot STYLE\n', quadrantStyles] }],
};
/** Several classes and `style` on one element, whose order counts: each is one source, drawn beside the same with no style at all. */
const orders = {
  flowchart: ['flowchart LR\nA[Orders]:::hot --> B[Users]\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A cold', 'classDef cold fill:#69f\nclassDef hot fill:#f96\nclass A cold', 'classDef hot fill:#f96\nstyle A fill:#69f', 'style A fill:#69f\nclassDef hot fill:#f96', 'classDef default fill:#69f\nclassDef hot fill:#f96',
    'classDef hot fill:#f96 !important\nstyle A fill:#69f', 'classDef hot,cold fill:#f96\nclass B cold', 'classDef hot fill:#f96\nclassDef hot stroke:#c0f', 'classDef hot fill:#f96,stroke-width:4px\nstyle A stroke-width:1px', 'classDef hot font-weight:bold\nstyle A font-weight:normal', 'classDef hot rx:12\nstyle A rx:0', 'linkStyle default stroke:#f96\nlinkStyle 0 stroke:#69f', 'linkStyle 0 stroke:#69f\nlinkStyle default stroke:#f96']],
  class: ['classDiagram\nclass A:::hot\nA --> B\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\ncssClass "A" cold', 'classDef hot fill:#f96\nstyle A fill:#69f', 'classDef default fill:#69f\nclassDef hot fill:#f96', 'classDef hot font-weight:bold\nstyle A font-weight:normal']],
  state: ['stateDiagram-v2\nA --> B\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A hot\nclass A cold', 'classDef hot fill:#f96\nclass A hot\nstyle A fill:#69f', 'classDef hot fill:#f96\nclassDef hot stroke:#c0f\nclass A hot']],
  er: ['erDiagram\nA:::hot ||--o{ B : has\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A cold', 'classDef hot fill:#f96\nstyle A fill:#69f', 'classDef default fill:#69f\nclassDef hot fill:#f96']],
  requirement: ['requirementDiagram\nelement A:::hot {\ntype: part\n}\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A cold', 'classDef hot fill:#f96\nstyle A fill:#69f', 'classDef default fill:#69f\nclassDef hot fill:#f96']],
  usecase: ['usecase\nA(Sign in):::hot\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A cold', 'classDef hot fill:#f96\nstyle A fill:#69f', 'classDef default fill:#69f\nclassDef hot fill:#f96']],
  block: ['block\nA["Orders"] B["Users"]\n', ['classDef hot fill:#f96\nclassDef cold fill:#69f\nclass A hot\nclass A cold', 'classDef hot fill:#f96\nclass A hot\nstyle A fill:#69f', 'classDef default fill:#69f\nclassDef hot fill:#f96\nclass A hot']],
};
export const styledTypeNames = [...Object.keys(types), ...Object.keys(own)];

/** Every element of every type with every value of every property; `base` is the same source with a declaration that does nothing. */
export const styleCases = (only = styledTypeNames, short = false) => {
  const cases = [], put = (type, module, element, style, source, base) => cases.push({ type, module, element, style, id: `${type}/${element}/${style}`.replaceAll('\n', ' ; '), source, base });
  const declarations = Object.entries(values).flatMap(([key, list]) => (short ? list.slice(0, list.indexOf(null)) : list.filter(value => value !== null)).map(value => key === 'both' || key === 'none' ? value : `${key}:${value}`));
  for (const type of only) {
    for (const [element, source] of Object.entries(types[type]?.[1] ?? {})) for (const style of declarations) put(type, types[type][0], element, style, source.replaceAll('STYLE', style), source.replaceAll('STYLE', type === 'venn' ? 'nothing:1' : 'opacity:1'));
    for (const [element, [source, list]] of Object.entries(own[type]?.[1] ?? {})) for (const style of list) put(type, own[type][0], element, style, source.replace('STYLE', style), source.replace(/^.*Update.*STYLE.*\n|^(?:style|classDef) .*STYLE\n|:::\w+(?=:)| STYLE/gm, ''));
    for (const style of orders[type]?.[1] ?? []) put(type, types[type][0], 'order', style, `${orders[type][0]}${style}\n`, orders[type][0]);
  }
  return cases;
};

/** Runs in the page: per kind of look the values a drawing has, each once. */
function facets(list) {
  const canvas = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true }), known = new Map(), round = (value, step = 100) => Math.round(value * step) / step;
  const rgba = colour => { if (!known.has(colour)) { canvas.clearRect(0, 0, 1, 1); canvas.fillStyle = '#000'; canvas.fillStyle = colour; const srgb = /^color\(srgb ([\d.e-]+) ([\d.e-]+) ([\d.e-]+)(?: \/ ([\d.]+))?\)/.exec(colour), hex = /^#(..)(..)(..)$/.exec(canvas.fillStyle), parts = srgb ? [...srgb.slice(1, 4).map(part => Math.round(part * 255)), Number(srgb[4] ?? 1)] : hex ? hex.slice(1).map(part => parseInt(part, 16)).concat(1) : canvas.fillStyle.match(/[\d.]+/g).map(Number); known.set(colour, parts); } return known.get(colour); };
  return list.map(svg => {
    document.body.innerHTML = svg;
    const root = document.querySelector('svg'), frame = root.getScreenCTM(), found = { fill: {}, stroke: {}, width: {}, dash: {}, cap: {}, join: {}, corner: {}, blend: {}, text: {}, size: {}, weight: {}, slant: {}, family: {}, decoration: {}, spacing: {} };
    const put = (kind, value, of = 1) => { found[kind][value] = (found[kind][value] ?? 0) + of; };
    const scaleOf = element => { const at = element.getScreenCTM(); return at && frame ? Math.hypot(at.a, at.b) / Math.hypot(frame.a, frame.b) : 1; };
    const shown = element => { let alpha = 1; for (let at = element; at && at !== document.body; at = at.parentElement) alpha *= parseFloat(getComputedStyle(at).opacity); return alpha; };
    // A path that ends where it starts is closed, written so or not.
    const meets = path => { const length = path.getTotalLength(), a = path.getPointAtLength(0), b = path.getPointAtLength(length); return length > 40 && Math.hypot(a.x - b.x, a.y - b.y) < 0.1; };
    const seen = (colour, alpha) => { if (colour === 'none') return null; if (colour.startsWith('url')) return 'gradient'; const [r, g, b, a] = rgba(colour); return a * alpha < 0.004 ? null : [r, g, b, round(a * alpha, 50)].join(); };
    for (const element of root.querySelectorAll('path,rect,circle,ellipse,polygon,polyline,line')) {
      const style = getComputedStyle(element);
      if (element.closest('defs,marker,clipPath,mask,pattern') || style.display === 'none' || element.localName === 'rect' && element.getAttribute('width') === '100%') continue;
      const alpha = shown(element), box = element.getBBox(), scale = scaleOf(element), width = round(parseFloat(style.strokeWidth) * scale), open = element.localName === 'line' || element.localName === 'polyline' || element.localName === 'path' && !/z\s*$/i.test(element.getAttribute('d') ?? '') && !meets(element);
      const fill = element.localName === 'line' || open && !box.height || !open && !(box.width * box.height) ? null : seen(style.fill, alpha * parseFloat(style.fillOpacity)), stroke = width ? seen(style.stroke, alpha * parseFloat(style.strokeOpacity)) : null;
      if (fill) put('fill', fill);
      if (stroke) {
        const dash = style.strokeDasharray === 'none' ? [] : style.strokeDasharray.split(/[\s,]+/).map(value => round(parseFloat(value) * scale, 10));
        put('stroke', stroke); put('width', width);
        const total = dash.reduce((sum, value) => sum + value, 0);
        if (total) put('dash', `${(dash.length % 2 ? [...dash, ...dash] : dash).join(' ')}${parseFloat(style.strokeDashoffset) ? ` from ${round(parseFloat(style.strokeDashoffset) * scale, 10)}` : ''}`);
        if (total || open) put('cap', style.strokeLinecap);
        if (element.localName !== 'line') put('join', style.strokeLinejoin);
      }
      if (style.mixBlendMode !== 'normal') put('blend', style.mixBlendMode);
      if (!(fill || stroke) || open || box.width < 14 || box.height < 10 || /circle|ellipse/.test(element.localName)) continue;
      // How far from its corner a side of the outline starts, as the outline's own bend: 0 for a rectangle.
      if (element.localName === 'rect') {
        // One below nothing is as none given, and a corner without one of its two radii is square.
        const set = value => value === 'auto' || parseFloat(value) < 0 ? null : value.endsWith('%') ? value : parseFloat(value), across = set(style.rx) ?? set(style.ry) ?? 0, down = set(style.ry) ?? set(style.rx) ?? 0;
        const x = round(Math.min(parseFloat(across), box.width / 2), 2), y = round(Math.min(parseFloat(down), box.height / 2), 2); put('corner', x && y ? `${x}x${y}` : '0x0'); continue;
      }
      const length = element.getTotalLength(), points = Array.from({ length: Math.ceil(length * 2) }, (_, i) => element.getPointAtLength(i / 2));
      const top = Math.min(...points.filter(point => point.y - box.y < 0.02).map(point => point.x)) - box.x, left = Math.min(...points.filter(point => point.x - box.x < 0.02).map(point => point.y)) - box.y;
      put('corner', `${round(Math.max(0, top), 2)}x${round(Math.max(0, left), 2)}`);
    }
    const walk = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    for (let node; node = walk.nextNode();) {
      const holder = node.parentElement, style = getComputedStyle(holder), letters = node.data.replace(/\s/g, '').length;
      if (!letters || holder.closest('title,desc,style,defs') || style.display === 'none') continue;
      const ink = seen(holder.closest('foreignObject') ? style.color : style.fill, shown(holder) * parseFloat(style.fillOpacity));
      if (!ink) continue;
      const lines = new Set(); for (let at = holder; at && at !== root; at = at.parentElement) for (const line of getComputedStyle(at).textDecorationLine.split(' ')) if (line !== 'none') lines.add(line);
      put('text', ink, letters); put('size', round(parseFloat(style.fontSize) * scaleOf(holder), 10), letters); put('weight', style.fontWeight, letters); put('slant', style.fontStyle.startsWith('oblique') ? 'italic' : style.fontStyle, letters);
      put('family', style.fontFamily.split(',')[0].replace(/["']/g, '').trim().toLowerCase().replace(/^ui-monospace$/, 'monospace'), letters); if (lines.size) put('decoration', [...lines].sort().join(' '), letters);
      const spacing = style.letterSpacing === 'normal' ? 0 : round((style.letterSpacing.endsWith('%') ? parseFloat(style.letterSpacing) / 100 * parseFloat(style.fontSize) : parseFloat(style.letterSpacing)) * scaleOf(holder), 10); if (spacing) put('spacing', spacing, letters);
    }
    return { found };
  });
}

/** What a style adds to a drawing by kind, or what goes where it adds nothing. */
export function effect(styled, base) {
  const changes = {};
  for (const [kind, looks] of Object.entries(styled)) {
    const more = Object.keys(looks).filter(look => kind === 'corner' ? !base[kind][look] : looks[look] > (base[kind][look] ?? 0)), less = Object.keys(base[kind]).filter(look => (looks[look] ?? 0) < base[kind][look]);
    // An outline drawn beside its fill is counted twice: a corner is gone when none is left.
    if (kind === 'corner') less.splice(0, less.length, ...less.filter(look => !looks[look]));
    if (more.length) changes[kind] = more.sort().join(' | '); else if (less.length) changes[kind] = `without ${less.sort().join(' | ')}`;
  }
  return changes;
}

/** Whether two values of a kind read alike: colours within 3 of 255 and 2 % opacity, lengths within a tenth and corners within a pixel. */
function alike(kind, first, second) {
  if (first === second) return true;
  // The faces there are: regular, and bold from 600.
  if (kind === 'weight' && first >= 600 && second >= 600) return true;
  const parts = value => value.split(/([\s|x,]+)/), [a, b] = [parts(first ?? ''), parts(second ?? '')], by = { fill: 3, stroke: 3, text: 3, corner: 1.1, width: 0.02, dash: 0.11, size: 0.11, spacing: 0.11 }[kind] ?? 0;
  return a.length === b.length && a.every((part, i) => part === b[i] || kind === 'corner' && (/Infinity/.test(part + b[i]) || Math.min(part, b[i]) > 8 && Math.abs(part - b[i]) <= 0.02 * Math.max(part, b[i])) || by && part && b[i] && Math.abs(part - b[i]) <= (Math.max(part, b[i]) <= 1 && by === 3 ? 0.021 : by));
}

/** Joins, and the caps of a line without dashes, differ from the start where neither shows: they count for a style that names them. */
const asked = { join: /linejoin/i, cap: /linecap/i };
/** Where the corners say nothing: a Venn diagram's are circles, words set the size of a shape and so its bends, and nothing is left at an opacity of 0. */
const cornerless = ({ type, style }) => type === 'venn' || /^(font|letter)-|^opacity:0$/.test(style);
/** Whether a drawing already has what a style adds on the other side, and lacks what goes there: the two then look alike in that. */
const satisfied = (kind, change, looks) => {
  if (!change) return true;
  const gone = change.startsWith('without '), has = part => part.includes('Infinity') || Object.keys(looks[kind]).some(other => alike(kind, part, other));
  return change.slice(gone ? 8 : 0).split(' | ').every(part => gone ? !has(part) || part.includes('Infinity') : has(part));
};
const colourOf = text => text?.split(',').map(Number), luminance = colour => { const [r, g, b] = colour.map(part => { const s = part / 255; return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4; }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
const contrast = (a, b) => { const [x, y] = [luminance(a), luminance(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05); };
/** Black or white in place of the theme's ink on an author's fill, where that ink reads below 4.5:1 on it. */
const unreadable = ({ theirs, ours, styled, base }) => {
  const fills = (ours.fill ?? '').split(' | ').map(colourOf).filter(fill => fill?.length === 4).map(([r, g, b, a]) => [r, g, b].map(part => part * a + 255 * (1 - a)));
  const gone = Object.keys(base.text).filter(ink => (styled.text[ink] ?? 0) < base.text[ink]).map(colourOf);
  // Mermaid 13's white under 4.5:1 is black here.
  if (/^255,255,255,1( |$)/.test(theirs.text ?? '')) return /^0,0,0,1/.test(ours.text ?? '') && fills.some(fill => contrast([255, 255, 255], fill) < 4.5);
  return !theirs.text && /^(0,0,0|255,255,255),[\d.]+$/.test(ours.text ?? '') && gone.length > 0 && gone.every(ink => fills.some(fill => contrast(ink.slice(0, 3), fill) < 4.5));
};
/** Where Diagramma does another thing on purpose: the output named in deliberate-differences.json, and which sources and kinds of look it explains. */
export const rulings = [
  ['text on an author\'s fill', (entry, sides) => Object.keys(entry.found).join() === 'text' && unreadable(sides)],
  ['the title of a translucent group', ({ element, style, found }) => /^(group|boundary|composite)$/.test(element) && /opacity/.test(style) && Object.keys(found).join() === 'fill' && /,1 here$/.test(found.fill)],
  ['one corner radius of a JSON box', ({ type, element, style, found }) => type === 'json' && element === 'box' && /^rx:/.test(style) && Object.keys(found).join() === 'corner'],
  ['`mix-blend-mode`', ({ style, found, noticed }) => /^mix-blend-mode/.test(style) && noticed && Object.keys(found).join() === 'blend'],
  ['`classDef default` in a block diagram', ({ type, element, style }) => type === 'block' && (element === 'classDef default' || style.startsWith('classDef default'))],
  ['a corner radius below 0', ({ style }) => /^r[xy]:-/.test(style)],
  ['a corner radius past half the box', ({ style, found }) => /^r[xy]:900/.test(style) && Object.keys(found).join() === 'corner'],
  ['a text colour that paints nothing', ({ style }) => /^(color:|\$(font|text)Color=")(none|transparent)"?$/.test(style)],
  ['`font-size` in em or per cent on a use case', ({ type, style, found }) => type === 'usecase' && /^font-size:(150%|1.5em|larger)$/.test(style) && Object.keys(found).join() === 'size'],
  ['a length in em in a treemap', ({ type, style }) => type === 'treemap' && /^stroke-(width|dasharray):[\d.]+em/.test(style)],
  ['`opacity` of a JSON box', ({ type, element, style }) => type === 'json' && element === 'box' && /(^|,)opacity:/.test(style)],
  ['the colour of a C4 boundary\'s words', ({ type, element, style }) => type === 'c4' && element === 'boundary' && /^\$fontColor/.test(style)],
  ['the outline of a fork', ({ type, element, found }) => type === 'state' && element === 'choice and fork' && Object.keys(found).every(kind => /stroke|width|corner/.test(kind)) && !/31,34,64/.test(found.stroke?.split(' there')[1] ?? '')],
  ['a colour with escaped commas', ({ style, theirs }) => /^fill:rgb\(20\\,/.test(style) && !theirs.fill],
  ['the header of a JSON box with a wide outline', ({ type, element, style, found }) => type === 'json' && element === 'box' && /^stroke-width/.test(style) && Object.keys(found).join() === 'corner'],
  ['text on an author\'s fill', ({ type, style, found }) => type === 'venn' && style === 'fill:currentColor' && Object.keys(found).join() === 'text'],
  ['a boundary filled with the page\'s colour', ({ type, element, found }) => type === 'c4-beta' && element === 'group' && found.fill === 'nothing there, without 255,255,255,1 here'],
  ['`rx` or `ry` on a composite state', ({ type, element, style }) => type === 'state' && element === 'composite' && /^r[xy]:/.test(style)],
  ['a `;` in a style\'s font family', ({ style }) => style === 'font-family:a;b'],
  ['a set of a Venn diagram without a fill', ({ type, element, style }) => type === 'venn' && element === 'set' && /^fill:(none|transparent)$/.test(style)],
  ['`opacity` on a Venn set', ({ type, element, style }) => type === 'venn' && element === 'set' && /(^|,)opacity:/.test(style)],
  ['the unit of a Venn set\'s `stroke-width`', ({ type, style }) => type === 'venn' && /^stroke-width:[\d.]+(em|pt|mm)$/.test(style)],
  ['classes given in several ways', ({ type, element, style }) => type === 'class' && element === 'order' && /cssClass/.test(style)],
  ['`rx` or `ry` in per cent', ({ style }) => /^r[xy]:\d+%$/.test(style)],
  ['`font-size` of 0 or below', ({ style }) => /^font-size:(0|-)/.test(style)],
  ['`stroke-width` below 0', ({ style }) => /^stroke-width:-/.test(style)],
  ['dashes on an ER table and a requirement', ({ type, style }) => /^(er|requirement)$/.test(type) && /^stroke-dasharray/.test(style)],
  ['two lines of `text-decoration` on an ER table and a requirement', ({ type, style }) => /^(er|requirement)$/.test(type) && style === 'text-decoration:underline line-through'],
  ['`rx:0` or `ry:0` on a use case', ({ type, style }) => type === 'usecase' && /^r[xy]:0$/.test(style)],
  ['`stroke-opacity` on a use case\'s relation', ({ type, style, found }) => type === 'usecase' && /stroke-opacity/.test(style) && Object.keys(found).join() === 'fill'],
  ['`stroke-opacity` on an outline of two parts', ({ style, found }) => /stroke-opacity/.test(style) && Object.keys(found).join() === 'stroke' && /,1 there/.test(found.stroke)],
];
const ruled = (entry, sides) => rulings.find(([, explains]) => explains(entry, sides))?.[0];

/** How many lines Diagramma says about a source. */
const noticesOf = diagnostics => (diagnostics ?? '').split('\n').filter(line => line.trim()).length;

/** Each case with `theirs` and `ours` (what the style changes), `found` (the kinds that differ) and the warnings of both. */
export async function compareStyles(cases) {
  const { measureEach } = await import('./size-corpus.mjs'), { default: mermaid } = await import('mermaid13'), fonts = new URL('fonts/', import.meta.resolve('mermaid13'));
  mermaid.initialize({ fontTables: ['recursive', 'trebuchet-ms', 'verdana'].map(name => JSON.parse(readFileSync(new URL(`${name}.json`, fonts), 'utf8'))) });
  const bases = [...new Map(cases.map(entry => [entry.base, { id: `base ${entry.type} ${entry.base}`, module: entry.module, source: entry.base }])).values()], drawn = new Map();
  const all = [...bases, ...cases];
  for (const entry of await measureEach(all, facets, { sizes: false })) drawn.set(entry.id, entry);
  return cases.map(entry => {
    const styled = drawn.get(entry.id), base = drawn.get(`base ${entry.type} ${entry.base}`), read = side => !!styled[side].svg, does = side => read(side) && base[side].svg ? effect(styled[side].found, base[side].found) : {};
    const theirs = does('theirs'), ours = does('ours'), found = {}, warns = { theirs: /WARN|STYLE|warn/i.test(JSON.stringify(styled.theirs.warnings ?? [])), ours: /Style\w*Dropped|Warning/i.test(styled.diagnostics ?? '') };
    // A source that only Diagramma reads is not a wrong effect.
    if (!read('theirs') || !read('ours')) { if (read('theirs')) found.accept = 'read there, refused here'; }
    else for (const kind of new Set([...Object.keys(theirs), ...Object.keys(ours)])) if (!alike(kind, theirs[kind], ours[kind]) && (asked[kind]?.test(entry.style) ?? true) && !(kind === 'corner' && cornerless(entry)) && !(satisfied(kind, theirs[kind], styled.ours.found) && satisfied(kind, ours[kind], styled.theirs.found))) found[kind] = `${theirs[kind] ?? 'nothing'} there, ${ours[kind] ?? 'nothing'} here`;
    const result = { ...entry, theirs, ours, read: read('theirs'), warns, found, diagnostics: styled.diagnostics };
    // A style with a notice says that it is ignored; one ignored in silence is the worse fault.
    if (Object.keys(found).length) { result.noticed = noticesOf(styled.diagnostics) > noticesOf(base.diagnostics); result.ruled = ruled(result, { theirs, ours, styled: styled.ours.found ?? {}, base: base.ours.found ?? {} }); }
    return result;
  });
}

/** Whether a source does another thing here than in Mermaid 13, but on purpose. */
export const differs = entry => !entry.ruled && Object.keys(entry.found).length > 0;

/** Per type: the sources, those that change something in Mermaid 13, those that do another thing here, those that do so by a ruling, and how many of the first Diagramma has a notice for. */
export const styleTable = results => [...Map.groupBy(results, entry => entry.type)].map(([type, all]) => ({ type, sources: all.length, drawn: all.filter(entry => Object.keys(entry.theirs).length).length, differ: all.filter(differs).length, ruled: all.filter(entry => entry.ruled).length, noticed: all.filter(entry => differs(entry) && entry.noticed).length }));

const propertyOf = ({ element, style }) => element === 'order' ? 'order' : /^(\$?[\w-]+)/.exec(style)?.[1].toLowerCase() ?? style;
if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  const has = name => process.argv.includes(name), option = (name, other) => has(name) ? process.argv[process.argv.indexOf(name) + 1] : other;
  let cases = styleCases(option('--type')?.split(','), has('--short'));
  if (has('--print')) { console.log(cases.find(entry => entry.id === option('--print'))?.source); process.exit(); }
  for (const [name, key] of [['--on', 'element'], ['--style', 'style']]) if (has(name)) { const wanted = new RegExp(option(name)); cases = cases.filter(entry => wanted.test(entry[key])); }
  const results = await compareStyles(cases), rows = styleTable(results), failing = results.filter(differs);
  console.log('| type | sources | drawn by Mermaid 13 | differ | by a ruling | differ, with a notice |\n|---|---|---|---|---|---|');
  for (const row of [...rows, { type: 'all', ...Object.fromEntries(['sources', 'drawn', 'differ', 'ruled', 'noticed'].map(key => [key, rows.reduce((sum, row) => sum + row[key], 0)])) }]) console.log(`| ${Object.values(row).join(' | ')} |`);
  const say = entry => `${entry.id}: ${Object.entries(entry.found).map(([kind, detail]) => `${kind} ${detail}`).join('; ').slice(0, 260)}`;
  if (has('--causes')) for (const [cause, entries] of [...Map.groupBy(failing, entry => `${propertyOf(entry)} [${Object.keys(entry.found).join('+')}]`)].sort((a, b) => b[1].length - a[1].length).slice(0, Number(option('--list', 60)))) console.log(`${entries.length} ${cause} ${Object.entries(Object.groupBy(entries, entry => entry.type)).map(([type, list]) => `${type} ${list.length}`).join(', ')} | ${say(entries[0])}`);
  else for (const entry of failing.slice(0, Number(option('--list', 30)))) console.log(say(entry));
  if (option('--json')) await writeFile(option('--json'), JSON.stringify(results));
  process.exit();
}
