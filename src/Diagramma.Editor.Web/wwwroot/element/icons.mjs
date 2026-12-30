// The page's own icons, drawn on a 16 by 16 grid with one line width, and small pictures of shapes and lines.
const ns = 'http://www.w3.org/2000/svg';
const icons = {
    plus: 'M8 3v10M3 8h10', inside: 'M3 2.500v8h4M9 10.500h5M11.500 8v5', minus: 'M3 8h10', down: 'M4 6l4 4 4-4', up: 'M4 10l4-4 4 4', left: 'M10 4L6 8l4 4', right: 'M6 4l4 4-4 4', close: 'M4 4l8 8M12 4l-8 8',
    grid: 'M2.5 2.5h4.5v4.5H2.5zM9 2.5h4.5v4.5H9zM2.5 9h4.5v4.5H2.5zM9 9h4.5v4.5H9z',
    view: 'M2.500 3h11v10h-11zM6.500 3v10M6.500 9h7', sliders: 'M2.500 5h6M12 5h1.500M2.500 11h1.500M7.500 11h6M10.250 3.250v3.500M5.750 9.250v3.500',
    palette: 'M8 2a6 6 0 1 0 0 12c1.4 0 1.6-1 1.1-1.8-.6-1 .1-2.2 1.3-2.2H12a2 2 0 0 0 2-2.200C13.700 4.500 11.200 2 8 2zM5 8h.01M6.500 5h.01M10 5h.01',
    link: 'M6.500 9.500l3-3M7 4.500l1.500-1.500a3 3 0 0 1 4.500 4.500L11.500 9M9 11.500L7.500 13A3 3 0 0 1 3 8.500L4.500 7',
    download: 'M8 2.500v7.500M4.800 7L8 10.200 11.200 7M3 13.500h10', keyboard: 'M1.500 4h13v8.500h-13zM4 6.700h.01M6.700 6.700h.01M9.400 6.700h.01M12 6.700h.01M5 9.800h6',
    undo: 'M5.500 3L2.500 6l3 3M2.500 6h7a3.500 3.500 0 0 1 0 7H6', redo: 'M10.500 3l3 3-3 3M13.500 6h-7a3.500 3.500 0 0 0 0 7H10',
    search: 'M7 2.500a4.500 4.500 0 1 0 0 9 4.500 4.500 0 0 0 0-9zM10.300 10.300l3.200 3.200', fit: 'M2.500 6V2.500H6M10 2.500h3.500V6M13.500 10v3.500H10M6 13.500H2.500V10',
    trash: 'M3 4.500h10M6 4.500V2.800h4v1.700M4.200 4.500l.6 8.700h6.400l.6-8.700M6.800 7v4M9.200 7v4', pen: 'M3 13l.6-2.800L10.800 3l2.200 2.200-7.200 7.200zM9.300 4.500l2.200 2.200',
    swap: 'M3 5.500h9.500M10 3l2.500 2.500L10 8M13 10.500H3.500M6 8l-2.500 2.500L6 13', group: 'M2.500 4V2.500H4M6.500 2.500h3M12 2.500h1.500V4M13.500 6.500v3M13.500 12v1.500H12M9.500 13.500h-3M4 13.500H2.500V12M2.500 9.500v-3M5.500 6h5v4h-5z',
    connect: 'M2 5.500h4.500v5H2zM6.500 8h5M9.500 5.500L12 8l-2.500 2.500M14 4v8', text: 'M3 4V3h10v1M8 3v10M6 13h4', more: 'M3.500 8h.01M8 8h.01M12.500 8h.01', copy: 'M5.500 5.500h8v8h-8zM10.500 5.500v-3h-8v8h3', check: 'M3 8.500l3.300 3.300L13 4.800', code: 'M5.500 4L2 8l3.500 4M10.500 4L14 8l-3.500 4',
    open: 'M7 3H3v10h10V9M9.500 2.500h4v4M13.500 2.500L7.500 8.500',
    folder: 'M2 12.800V3.500h4l1.500 1.800H13v2M2 12.800l2-5.500h10.500l-2 5.500z',
    expand: 'M9.500 2.500h4v4M13.500 2.500L9 7M6.500 13.500h-4v-4M2.500 13.500L7 9', actual: 'M3 5.500L5 4v8M11 5.500L13 4v8M8 6.500h.01M8 10h.01',
    drop: 'M8 2.200C10.500 5 12 7.200 12 9.300a4 4 0 0 1-8 0C4 7.200 5.500 5 8 2.200z',
};

function svg(width, height) {
    const node = document.createElementNS(ns, 'svg');
    node.setAttribute('viewBox', `0 0 ${width} ${height}`);
    node.setAttribute('width', width);
    node.setAttribute('height', height);
    node.setAttribute('aria-hidden', 'true');
    node.classList.add('icon');
    return node;
}

function path(d, more = {}) {
    const node = document.createElementNS(ns, 'path');
    node.setAttribute('d', d);
    for (const [name, value] of Object.entries({ fill: 'none', stroke: 'currentColor', 'stroke-width': 1.4, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', ...more }))
        node.setAttribute(name, value);
    return node;
}

export function icon(name) {
    const node = svg(16, 16);
    node.append(path(icons[name] ?? icons.grid, name === 'more' ? { 'stroke-width': 2.4 } : {}));
    return node;
}

export function fillIcons(root) {
    for (const node of root.querySelectorAll('svg[data-icon]')) node.replaceWith(icon(node.dataset.icon));
}

// Pictures of the kinds, 28 by 18. A kind without one gets a plain box with its name beside it.
const round = 'M8 3h12a6 6 0 0 1 0 12H8A6 6 0 0 1 8 3z', box = 'M3 3h22v12H3z';
const shapes = {
    rect: box, rounded: 'M6 3h16a3 3 0 0 1 3 3v6a3 3 0 0 1-3 3H6a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z', stadium: round,
    subroutine: `${box}M7 3v12M21 3v12`, cylinder: 'M6 5c0-3 16-3 16 0v8c0 3-16 3-16 0zM6 5c0 3 16 3 16 0', circle: 'M14 2a7 7 0 1 0 0 14 7 7 0 0 0 0-14z',
    doublecircle: 'M14 2a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM14 4.500a4.500 4.500 0 1 0 0 9 4.500 4.500 0 0 0 0-9z', diamond: 'M14 1.500L25 9l-11 7.500L3 9z',
    hexagon: 'M8 3h12l5 6-5 6H8L3 9z', flag: 'M3 3h22v12H3l4-6z', leanright: 'M8 3h18l-5 12H3z', leanleft: 'M3 3h17l5 12H8z', trapezoid: 'M8 3h12l5 12H3z',
    invtrapezoid: 'M3 3h22l-5 12H8z', triangle: 'M14 2l10 14H4z', document: 'M4 3h20v10c-4-2-6-1-10 1s-7 1-10 0z', note: 'M4 3h15l5 5v7H4zM19 3v5h5', brace: 'M10 2c-4 0-1 7-5 7 4 0 1 7 5 7', bar: 'M2 7h24v4H2z',
    cloud: 'M8 14a4 4 0 0 1 0-8 6 6 0 0 1 11-1 4.500 4.500 0 0 1 1 9z', text: 'M8 4h12M14 4v10', start: 'M14 4a5 5 0 1 0 0 10 5 5 0 0 0 0-10z', end: 'M14 3a6 6 0 1 0 0 12 6 6 0 0 0 0-12zM14 6.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5z',
    actor: 'M14 2.500a2.200 2.200 0 1 0 0 4.400 2.200 2.200 0 0 0 0-4.400zM14 7v5M9.500 9h9M14 12l-3.500 4M14 12l3.500 4', participant: 'M5 2h18v7H5zM14 9v7', boundary: 'M6 4v10M6 9h5M16 4a5 5 0 1 0 0 10 5 5 0 0 0 0-10z',
    control: 'M14 4a5.500 5.500 0 1 0 0 11 5.500 5.500 0 0 0 0-11zM15 2l-2 2 2 2', entity: 'M14 3a5 5 0 1 0 0 10 5 5 0 0 0 0-10zM9 15.500h10', collections: 'M4 5h16v11H4zM8 5V2h16v11h-4', queue: 'M7 3h14c4 0 4 12 0 12H7C3 15 3 3 7 3zM21 3c-4 0-4 12 0 12',
    ellipse: 'M14 3c14 0 14 12 0 12S0 3 14 3z', docs: 'M7 2h18v9M4 4.500h18v9c-4-2-6-1-9 0.800s-6 1-9 0z', 'lin-doc': 'M4 3h20v10c-4-2-6-1-10 1s-7 1-10 0zM8 3v11.500', 'tag-doc': 'M4 3h20v10c-4-2-6-1-10 1s-7 1-10 0zM19 12.500l5-3.500',
    'st-rect': 'M7 5V2h18v10h-3M3 5h19v11H3z', 'lin-rect': `${box}M7 3v12`, 'div-rect': `${box}M3 6.500h22`, 'tag-rect': `${box}M20 15l5-5`, 'win-pane': `${box}M3 6.500h22M7.500 3v12`, 'sl-rect': 'M3 7l22-4v12H3z', 'flip-tri': 'M4 3h20L14 16z',
    'notch-pent': 'M7 3h14l4 4v8H3V7z', delay: 'M4 3h13a6 6 0 0 1 0 12H4z', 'curv-trap': 'M8 3h12c5 2 5 10 0 12H8L3 9z', 'lin-cyl': 'M6 5c0-3 16-3 16 0v8c0 3-16 3-16 0zM6 5c0 3 16 3 16 0M6 7.500c0 3 16 3 16 0', 'bow-rect': 'M6 3h19c-4 3-4 9 0 12H6C2 12 2 6 6 3z',
    datastore: 'M3 3h22M3 15h22M3 3v12', flagpaper: 'M3 5c5-4 8 3 12 1s7-2 10-1v9c-5-3-7 0-11 1s-7-2-11-1z', bang: 'M14 2l2.500 3 4-2 .5 3.500 4 .5-2 3 2 3-4 .5-.5 2-4-1.500L14 16.500l-2.500-2.500-4 1.500-.5-2-4-.5 2-3-2-3 4-.5.5-3.500 4 2z', bolt: 'M17 1.500L8 10h5l-2 6.500L20 8h-5z',
    hourglass: 'M7 2h14L7 16h14z', bracer: 'M18 2c4 0 1 7 5 7-4 0-1 7-5 7', braces: 'M9 2C5 2 8 9 4 9c4 0 1 7 5 7M19 2c4 0 1 7 5 7-4 0-1 7-5 7', folder: 'M4 4h7l2 2h11v9H4z', bucket: 'M5 4c0-2 18-2 18 0l-3 10c-2 2-10 2-12 0zM5 4c0 2 18 2 18 0',
    console: `${box}M7 6.500L9.500 9 7 11.500M12 11.500h5`, browser: `${box}M3 6.500h22M5.500 4.800h.01M8 4.800h.01`, person: 'M14 2a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM7 16c0-8 14-8 14 0z', crosscirc: 'M14 2a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM9 4l10 10M19 4L9 14', anchor: 'M14 7a2 2 0 1 0 0 4 2 2 0 0 0 0-4z',
    choicesmall: 'M14 3l6 6-6 6-6-6z',
    class: 'M5 1.500h18v15H5zM5 6h18M5 11h18', table: 'M4 2h20v14H4zM4 6.500h20M12 6.500V16', group: 'M3 2h22v14H3zM8 6.500h12v6H8z',
};
const other = {
    rectangle: 'rect', square: 'rect', process: 'rect', round: 'rounded', event: 'rounded', stadium: 'stadium', terminal: 'stadium', pill: 'stadium', subprocess: 'subroutine', 'fr-rect': 'subroutine', database: 'cylinder', cyl: 'cylinder', db: 'cylinder', circ: 'circle',
    'double-circle': 'doublecircle', 'dbl-circ': 'doublecircle', diam: 'diamond', decision: 'diamond', rhombus: 'diamond', question: 'diamond', choice: 'choicesmall', hex: 'hexagon', prepare: 'hexagon', odd: 'flag', asymmetric: 'flag', 'lean-r': 'leanright', 'lean-right': 'leanright',
    'lean-l': 'leanleft', 'lean-left': 'leanleft', parallelogram: 'leanright', trap: 'trapezoid', 'trap-b': 'trapezoid', 'trap-t': 'invtrapezoid', 'inv-trapezoid': 'invtrapezoid', tri: 'triangle', doc: 'document', 'notch-rect': 'note', fork: 'bar', join: 'bar', 'h-cyl': 'queue', flag: 'flagpaper', 'brace-r': 'bracer', 'sm-circ': 'start', 'fr-circ': 'end', 'cross-circ': 'crosscirc', state: 'rounded', composite: 'group', subgraph: 'group',
    interface: 'class', enumeration: 'class', abstract: 'class', service: 'class', annotation: 'class', namespace: 'group', history: 'circle',
};

// What the bar offers for the other types: the name of a shape above, or a picture of its own.
const requirement = 'M4 2h20v14H4zM4 6h20M7 9.500h14M7 12.500h9', frame = 'M3 2h22v14H3zM3 6h22', branch = 'M3 13h22', domains = `${box}M14 3v12M3 9h22`, section = 'M3 3h22M3 7h12v3.500H3zM3 13h18';
const things = {
    architecture: { server: 'M6 2h16v14H6zM6 9h16M9 5.500h.01M9 12.500h.01M12 5.500h7M12 12.500h7', service: 'M6 2h16v14H6zM6 9h16M9 5.500h.01M9 12.500h.01M12 5.500h7M12 12.500h7', disk: 'M5 3h18v12H5zM14 5.500a3.500 3.500 0 1 0 0 7 3.500 3.500 0 0 0 0-7zM14 9h.01', internet: 'M14 2a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM7 9h14M14 2c-4.500 4-4.500 10 0 14M14 2c4.500 4 4.500 10 0 14', junction: 'M4 9h20M14 3v12M14 7a2 2 0 1 0 0 4 2 2 0 0 0 0-4z' },
    block: { block: 'rect', space: 'M3 6V3h4M21 3h4v3M25 12v3h-4M7 15H3v-3' },
    requirement: Object.fromEntries(['requirement', 'functionalRequirement', 'interfaceRequirement', 'performanceRequirement', 'physicalRequirement', 'designConstraint'].map(kind => [kind, requirement])),
    c4: { System: 'rounded', System_Ext: 'rounded', SystemDb: 'cylinder', ContainerDb: 'cylinder', SystemQueue: 'queue', ContainerQueue: 'queue', Container: frame, Component: 'M7 3h18v12H7zM4 5.500h6V8H4zM4 10h6v2.500H4z', Person_Ext: 'person', Boundary: 'group', System_Boundary: 'group', Enterprise_Boundary: 'group', Container_Boundary: 'group', Deployment_Node: 'group', Node: 'group', Node_L: 'group', Node_R: 'group', ComponentDb: 'cylinder', ComponentQueue: 'queue' },
    usecase: { usecase: 'ellipse', boundary: 'group' },
    agentflow: { task: 'rounded', refdoc: 'lin-doc', input: 'leanright', action: 'hexagon', tool: 'subroutine', decision: 'diamond', flow: 'group' },
    eventmodeling: { ui: 'browser', cmd: 'rect', evt: 'rounded', rmo: 'document', pcr: 'hexagon' },
    wardley: { component: 'M14 5.500a3.500 3.500 0 1 0 0 7 3.500 3.500 0 0 0 0-7z', anchor: 'text' },
    sankey: { node: 'M3 2h4v14H3zM7 4c9 0 9 6 18 6M7 13c9 0 9 1.500 18 1.500' },
    cynefin: { item: 'text', complex: domains, complicated: domains, clear: domains, chaotic: domains, confusion: domains },
    git: { NORMAL: 'circle', REVERSE: 'crosscirc', HIGHLIGHT: 'rect', commit: 'M2 9h8M18 9h8M14 5a4 4 0 1 0 0 8 4 4 0 0 0 0-8z', branch: `${branch}M7 13c5 0 4-8 9-8h9`, checkout: 'M4 9h18M17 4l5 5-5 5', merge: `${branch}M3 5h8c6 0 5 8 10 8` },
    gantt: { task: 'M4 6h20v6H4z', active: 'M4 6h20v6H4zM8 12l6-6M14 12l6-6', done: 'M4 6h20v6H4zM10 9l3 2 5-4', crit: 'M4 6h20v6H4zM14 7v2.500M14 11h.01', vert: 'M14 2v14', milestone: 'choicesmall', section },
    mindmap: { topic: 'rect', root: 'doublecircle' },
    kanban: { card: 'rounded', column: 'M8 2h12v14H8zM10.500 5h7M10.500 8.500h7' },
    timeline: { period: 'M3 12h22M14 12v3M9 3h10v6H9z', event: 'rounded', section }, journey: { task: 'rect', section },
    ishikawa: { cause: 'M3 13h22M9 4l6 9', problem: 'M3 9h13M16 4h9v10h-9z' },
    treeview: { entry: 'folder' }, treemap: { part: 'rect', section: `${frame}M14 6v10` },
    pie: { slice: 'M14 9V2a7 7 0 1 0 7 7zM16.500 6.500V1.500a6 6 0 0 1 5 5z' }, quadrant: { point: 'M4 2v14h21M15 6a2 2 0 1 0 0 4 2 2 0 0 0 0-4z' },
    xychart: { bar: 'M4 2v14h21M8 16v-6h3v6M14 16V5h3v11M20 16V8h3v8', line: 'M4 2v14h21M7 12l5-5 4 3 7-6' }, radar: { curve: 'M14 2l9 6-3.500 8h-11L5 8z' },
    packet: { field: 'M2 5h24v8H2zM8 5v8M20 5v8' }, venn: { set: 'circle', union: 'M10.500 3a6 6 0 1 0 0 12 6 6 0 0 0 0-12zM17.500 3a6 6 0 1 0 0 12 6 6 0 0 0 0-12z' },
    railroad: { rule: 'M2 9h5M7 5h14v8H7zM21 9h5' }, json: { member: 'braces' },
};

export function shapePicture(kind, type = '') {
    const key = String(kind).toLowerCase(), node = svg(28, 18), own = things[type]?.[kind] ?? things[type]?.[String(kind).replace('_Ext', '')];
    node.append(path(shapes[own] ?? own ?? shapes[other[key]] ?? shapes[key] ?? shapes.rect, { 'stroke-width': 1.3, ...(key === 'start' || key === 'sm-circ' || key === 'fork' || key === 'join' ? { fill: 'currentColor' } : {}) }));
    return node;
}

/** A line as its Mermaid sign shows it: `-->`, `-.->`, `==>`, `--x`, `<|--`, `||--o{` and so on. */
export function linePicture(sign, type = 'flowchart') {
    // A word, such as `satisfies` or `Rel`, is an arrow.
    const word = /^[A-Za-z_]+$/.test(sign), node = svg(44, 14), text = !word ? String(sign) : sign === 'BiRel' ? '<-->' : sign === 'include' || sign === 'extend' ? '-.->' : '-->';
    const dotted = type === 'sequence' ? /--/.test(text) : /\./.test(text), thick = /==/.test(text), hidden = /~~~/.test(text);
    const dash = dotted ? '3 3' : hidden ? '1 4' : null;
    node.append(path('M8 7h28', { 'stroke-width': thick ? 2.600 : 1.400, ...(dash ? { 'stroke-dasharray': dash } : {}) }));
    const [, left, right] = /^([^-.=~]*)[-.=~]+([^-.=~]*)$/.exec(text) ?? [null, '', text.slice(-1) === '>' ? '>' : ''];
    const heads = {
        '>': ['M31 3l6 4-6 4', 0], '>>': ['M30 3l7 4-7 4z', 1], '<|': ['M37 7l-8-4.500v9z', 2], '*': ['M37 7l-5-3-5 3 5 3z', 1], o: ['M34 4a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 2],
        x: ['M31 4l6 6M37 4l-6 6', 0], ')': ['M32 3c4 1 5 3 5 4', 0], '||': ['M31 3v8M35 3v8', 0], '|o': ['M35 3v8M29 4.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5z', 2], '}|': ['M37 3l-6 4 6 4M29 3v8', 0], '}o': ['M37 3l-6 4 6 4M28 4.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5z', 2], '()': ['M34 4a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 2],
    };
    const same = { '|>': '<|', '<': '>', '<<': '>>', 'o|': '|o', '|{': '}|', 'o{': '}o' };
    const add = (name, flip) => {
        const head = type === 'class' && name === 'o' ? ['M37 7l-5-3-5 3 5 3z', 2] : heads[same[name] ?? name];
        if (!head) return;
        const part = path(head[0], head[1] === 1 ? { fill: 'currentColor' } : head[1] === 2 ? { class: 'open-head' } : {});
        if (flip) part.setAttribute('transform', 'translate(44 0) scale(-1 1)');
        node.append(part);
    };
    add(left, true);
    add(right, false);
    return node;
}
