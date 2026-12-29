import { readFile, writeFile } from 'node:fs/promises';

const sources = {
  quadrant: {
    basic: 'quadrantChart\ntitle Priorities\nx-axis Low --> High\ny-axis Weak --> Strong\nquadrant-1 Expand\nquadrant-2 Promote\nquadrant-3 Revisit\nquadrant-4 Improve\nNorth: [0.8, 0.9]\nSouth: [0.2, 0.1]',
    bounds: 'quadrantChart\nOrigin: [0.0,0.0]\nMiddle: [0.5,0.5]\nCorner: [1,1]',
    repeated: 'quadrantChart\nA: [0.2,0.3]\nA: [0.8,0.9]',
    labels: 'quadrantChart\nx-axis "Low effort" --> "High effort"\ny-axis Value\n"A: B": [0.2,0.3]',
    negative: 'quadrantChart\nWrong: [-.01,.5]\nRecovered: [0.5,0.5]',
    above: 'quadrantChart\nWrong: [.5,1.01]\nRecovered: [0.5,0.5]',
    malformed: 'quadrantChart\nWrong: [.5]\nRecovered: [0.5,0.5]',
  },
  radar: {
    basic: 'radar-beta\ntitle Product\naxis a["Speed"], b["Quality"], c["Cost"]\ncurve x["Current"]{3,4,5}\ncurve y["Target"]{5,5,4}',
    keyed: 'radar-beta\naxis a, b, c\ncurve x{b:4,a:3,c:5}',
    forward: 'radar-beta\ncurve x{3,4,5}\naxis a,b,c',
    multiline: 'radar-beta\naxis a,b,c\ncurve x{\n3,\n4,\n5\n}',
    options: 'radar-beta\naxis a,b,c\ncurve x{1,2,3}\nmin 0, max 5, ticks 4, graticule polygon, showLegend false',
    repeated: 'radar-beta\naxis a,b,c\naxis a["Again"]\ncurve x{1,2,3}',
    repeatedCurves: 'radar-beta\naxis a,b,c\ncurve x["First"]{1,2,3}\ncurve x["Second"]{3,2,1}',
    malformed: 'radar-beta\naxis a,b,c\ncurve bad{1,nope,3}\ncurve recovered{1,2,3}',
    missing: 'radar-beta\naxis a,b,c\ncurve x{1,2}',
    mixed: 'radar-beta\naxis a,b,c\ncurve bad{1,2}\ncurve good["Visible"]{3,4,5}',
    badKey: 'radar-beta\naxis a,b,c\ncurve bad{a:1,b:2,missing:3}',
    duplicateKey: 'radar-beta\naxis a,b,c\ncurve bad{a:1,a:2,c:3}',
  },
  sankey: {
    basic: 'sankey-beta\nSource,Build,10\nBuild,Ship,7\nBuild,Waste,3',
    quoted: 'sankey-beta\n"A, B","Says ""hello""",2.5',
    multiline: 'sankey-beta\n"A\nB",C,3',
    multilineStatements: 'sankey-beta\n"A\n\naccTitle: literal",B,3',
    repeated: 'sankey-beta\nA,B,2\nA,B,3',
    zero: 'sankey-beta\nA,B,0', negative: 'sankey-beta\nA,B,-2',
    cycle: 'sankey-beta\nA,B,2\nB,A,1',
    exponent: 'sankey-beta\nA,B,1e2',
    malformed: 'sankey-beta\nWrong,B,nope\nRecovered,C,3',
    missing: 'sankey-beta\nA,B\nRecovered,C,3',
  },
  packet: {
    legacy: 'packet\n0-7: "Header"',
    basic: 'packet-beta\ntitle Message\n0-7: "Header"\n8-15: "Flags"\n16-47: "Payload"',
    relative: 'packet-beta\n+8: "Header"\n+16: "Payload"',
    single: 'packet-beta\n0: "Flag"\n1-7: "Rest"',
    gap: 'packet-beta\n0-7: "First"\n16-23: "Last"',
    overlap: 'packet-beta\n0-7: "First"\n4-10: "Overlap"',
    reverse: 'packet-beta\n7-0: "Wrong"\n8-15: "Recovered"',
    zero: 'packet-beta\n+0: "Wrong"\n+8: "Recovered"',
    escape: 'packet-beta\n0-7: "A \\"quote\\""',
    malformed: 'packet-beta\n0-7: Missing\n8-15: "Recovered"',
  },
  treemap: {
    basic: 'treemap-beta\n"Products"\n  "Hardware": 30\n  "Software"\n    "Desktop": 20\n    "Mobile": 10',
    roots: 'treemap-beta\n"A": 10\n"B": 20',
    decimal: 'treemap-beta\n"A": 1.5\n"B": .5',
    repeated: 'treemap-beta\n"Root"\n  "A": 10\n  "A": 20',
    zero: 'treemap-beta\n"A": 0\n"B": 2',
    negative: 'treemap-beta\n"Wrong": -1\n"Recovered": 2',
    malformed: 'treemap-beta\n"Wrong": nope\n"Recovered": 2',
    tabs: 'treemap-beta\n"Root"\n\t"A": 2\n\t"B": 3',
  },
  mindmap: {
    basic: 'mindmap\n  root((Project))\n    a[Design]\n      detail[Research]\n    b[Delivery]',
    bare: 'mindmap\nRoot\n  Alpha\n  Beta',
    repeated: 'mindmap\nroot[Root]\n  a[First]\n  a[Second]',
    repeatedAncestor: 'mindmap\n a[One]\n   a[Two]',
    tabs: 'mindmap\nroot[Root]\n\ta[Alpha]\n\tb[Beta]',
    inconsistent: 'mindmap\nroot[Root]\n   a[Alpha]\n b[Beta]',
    multipleRoots: 'mindmap\nA\nB',
    decorations: 'mindmap\nroot[Root]\n  a[Alpha]\n  ::icon(fa:fa-check)\n  :::important',
    malformed: 'mindmap\nroot[Root]\n  a[Unclosed\n  b[Recovered]',
    unclosed: 'mindmap\nroot[Root]\n  a[Unclosed',
  },
  ishikawa: {
    basic: 'ishikawa-beta\nSlow delivery\n  People\n    Training\n    Capacity\n  Process\n    Review',
    plain: 'ishikawa\nEffect\n  Cause',
    uppercase: 'ISHIKAWA-BETA\nEffect\n  Cause',
    sameIndent: 'ishikawa-beta\nEffect\nCause\nOther',
    tabs: 'ishikawa-beta\nEffect\n\tCause\n\t\tDetail',
    headerLine: 'ishikawa-beta Effect\n  Cause',
    comments: 'ishikawa-beta\nEffect\n%% Comment\n  A %% literal',
    quoted: 'ishikawa-beta\n"Effect"\n  "Cause"',
  },
  cynefin: {
    basic: 'cynefin-beta\ntitle Decisions\nclear "Routine"\ncomplicated "Analyze"\ncomplex "Experiment"\nchaotic "Act"\nconfusion "Investigate"',
    repeated: 'cynefin-beta\nclear "First"\nclear "Second"',
    continuation: 'cynefin-beta\nclear "First"\n"Second"',
    multiple: 'cynefin-beta\nclear "First" "Second"',
    transition: 'cynefin-beta\nclear "Routine"\ncomplex "Explore"\nclear --> complex: "Change"',
    unlabelledTransition: 'cynefin-beta\nclear --> complex',
    malformed: 'cynefin-beta\nunknown "Wrong"\nclear "Recovered"',
    unclosed: 'cynefin-beta\nclear "Wrong\ncomplex "Recovered"',
  },
  venn: {
    basic: 'venn-beta\ntitle Interests\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B: 3',
    triple: 'venn-beta\nset A: 10\nset B: 10\nset C: 10\nunion A,B: 3\nunion A,C: 3\nunion B,C: 3\nunion A,B,C: 1',
    text: 'venn-beta\nset A[Alpha]: 10\n  text "Inside"\nset B[Beta]: 8\ntext A,B "Together"',
    repeated: 'venn-beta\nset A[First]: 10\nset A[Second]: 20',
    forward: 'venn-beta\nunion A,B: 3\nset A: 10\nset B: 8',
    zero: 'venn-beta\nset A: 0\nset B: 10',
    allZero: 'venn-beta\nset A: 0\nset B: 0',
    negative: 'venn-beta\nset A: -1\nset B: 10',
    malformed: 'venn-beta\nset A: nope\nset B: 10',
  },
  treeview: {
    basic: 'treeView-beta\ntitle Project\nProject/\n  src/\n    app.cs\n  README.md',
    roots: 'treeView-beta\nOne\nTwo',
    tabs: 'treeView-beta\nRoot/\n\tFolder/\n\t\tFile',
    boxes: 'treeView-beta\nRoot/\n├── Folder/\n│   └── File\n└── Other',
    descriptions: 'treeView-beta\nRoot/\n  app.cs ## Entry point',
    icon: 'treeView-beta\nRoot/\n  app.cs icon(fa:fa-file) ## Entry point',
    headerLine: 'treeView-beta Root\n  Child',
    inconsistent: 'treeView-beta\nRoot\n    Deep\n  Shallow',
    comments: 'treeView-beta\nRoot\n  %% comment\n  Child',
  },
};
for (const shape of ['[Label]','(Label)','((Label))',')Label(','{{Label}}','))Label(('])
  sources.mindmap['shape'+shape] = `mindmap\nroot[Root]\n  child${shape}`;
for (const type of ['quadrant','radar','packet','treemap','cynefin','treeview']) {
  const header = sources[type].basic.split('\n')[0];
  sources[type].access = header + '\naccTitle: Access\naccDescr: Description\n' + sources[type].basic.split('\n').slice(1).join('\n');
}
for (const [type, cases] of Object.entries(sources)) {
  cases.empty = cases.basic.split('\n')[0];
  const language = await import(`./node_modules/mermaid13/dist/chunks/diagram-${type}-language.mjs`);
  const parse = language[Object.keys(language).find(name => /^parse[A-Z]/.test(name) && !name.endsWith('Service'))];
  const entries = Object.entries(cases).map(([id, source]) => {
    const parsed = parse(source);
    return { id, source, error: parsed.diagnostics.some(item => item.severity === 'error'), model: parsed.model };
  });
  const file = new URL(`../../tests/Diagramma.Tests/Fixtures/Completion/${type}.json`, import.meta.url);
  const content = JSON.stringify({ reference: '13.0.0', cases: entries }, null, 2) + '\n';
  if (process.argv.includes('--write')) await writeFile(file, content);
  else if (await readFile(file, 'utf8') !== content) throw new Error(`${type} corpus drift.`);
  console.log(`${type}: ${entries.length} pinned cases; errors: ${entries.filter(item => item.error).map(item => item.id).join(', ')}`);
}
