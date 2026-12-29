// Records Mermaid 13's config warnings (CONFIG_UNKNOWN_KEY, CONFIG_REMOVED_KEY, CONFIG_SECURE_KEY, LOOK_REMOVED,
// CONFIG_UNSAFE_VALUE, THEME_VARIABLE_DROPPED and architecture's ARCHITECTURE_SETTINGS_IGNORED) for
// the probes below and for every case of the two conformance corpora that sets config, into
// tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-config-key-warnings.json. ConfigKeyWarningTests compares them.
//
//   node config-key-warnings.mjs
import { readFile, writeFile } from 'node:fs/promises';
import mermaid from 'mermaid13';

const reference = JSON.parse(await readFile(new URL('node_modules/mermaid13/package.json', import.meta.url))).version;
const CODES = ['CONFIG_UNKNOWN_KEY', 'CONFIG_REMOVED_KEY', 'CONFIG_SECURE_KEY', 'LOOK_REMOVED', 'CONFIG_UNSAFE_VALUE', 'THEME_VARIABLE_DROPPED',
  'ARCHITECTURE_SETTINGS_IGNORED'];
const architecture = 'architecture-beta\n  service a(server)[A]';
const front = (yaml, body = 'flowchart LR\n  a --> b') => `---\nconfig:\n${yaml}\n---\n${body}`;
const probes = [
  ['front-unknown', front('  foo: 1\n  flowchart:\n    bogus: 2\n    curve: basis')],
  ['front-removed', front('  themeCSS: ".a { fill: red }"\n  htmlLabels: true\n  flowchart:\n    htmlLabels: false\n  dompurifyConfig:\n    ALLOWED_TAGS: [b]')],
  ['front-secure', front('  securityLevel: loose\n  maxEdges: 5\n  secure: [theme]\n  idPrefix: a\n  imageLabels: true\n  maxTextSize: 9')],
  ['front-look', front('  look: handDrawn\n  flowchart:\n    look: neo')],
  ['front-section-look', front('  flowchart:\n    look: classic')],
  ['front-order', front('  zeta: 1\n  look: neo\n  securityLevel: strict\n  themeCSS: x')],
  ['front-theme-variables', front('  themeVariables:\n    madeUpVariable: red\n    primaryColor: "#ffcc00"\n    look: x')],
  ['front-nested', front('  xyChart:\n    xAxis:\n      bad: 1\n      labelFontSize: 12\n  gitGraph:\n    nodeLabel:\n      z: 1\n  sequence:\n    messageFont:\n      anything: 1', 'flowchart LR\n  a --> b')],
  ['front-null', front('  foo: null\n  bar:\n  baz: ~\n  journey:\n    sectionFills: null')],
  ['front-object', front('  foo:\n    a: 1\n  bar:\n    - 1\n    - 2')],
  ['front-known', front('  theme: forest\n  fontFamily: Arial\n  flowchart:\n    curve: basis\n    nodeSpacing: 40\n  themeVariables:\n    primaryColor: "#ffcc00"')],
  ['front-json', front('  {"foo": 1, "look": "neo", "flowchart": {"x": 2}}')],
  ['front-plugins', front('  grid:\n    columns: 2\n  tidyTree:\n    orientation: vertical\n  elk:\n    mergeEdges: true\n  handDrawn: true\n  handDrawnSeed: 1\n  html:\n    labels: true')],
  ['front-unknown-look', front('  foo:\n    look: neo')],
  ['front-removed-section', front('  journey:\n    sectionFills: ["#fff"]\n  timeline:\n    sectionFills: ["#fff"]')],
  ['front-secure-section', front('  flowchart:\n    securityLevel: loose')],
  ['directive-unknown', '%%{init: {"foo": 1, "sequence": {"x": 1}}}%%\nflowchart LR\n  a --> b'],
  ['directive-config', '%%{init: {"config": {"y": 2, "curve": "basis"}}}%%\nflowchart LR\n  a --> b'],
  ['directive-secure', '%%{init: {"securityLevel": "loose", "maxEdges": 5, "look": "neo"}}%%\nflowchart LR\n  a --> b'],
  ['directive-initialize', '%%{initialize: {"dompurifyConfig": {}, "journey": {"sectionFills": []}, "class": {"htmlLabels": true}}}%%\nflowchart LR\n  a --> b'],
  ['directive-twice', '%%{init: {"foo": 1, "look": "neo"}}%%\n%%{init: {"foo": 2, "look": "classic"}}%%\nflowchart LR\n  a --> b'],
  ['directive-duplicate', '%%{init: {"foo": 1, "foo": 2}}%%\nflowchart LR\n  a --> b'],
  ['front-and-directive', `${front('  foo: 1\n  look: neo', '')}%%{init: {"foo": 2, "look": "neo", "securityLevel": "loose"}}%%\nflowchart LR\n  a --> b`],
  ['directive-sequence-config', '%%{init: {"config": {"mirrorActors": false, "bogus": 1}}}%%\nsequenceDiagram\n  a ->> b: hi'],
  ['directive-theme-variables', '%%{init: {"theme": "base", "themeVariables": {"anything": "#fff", "nested": {"x": 1}}}}%%\nflowchart LR\n  a --> b'],
  // resolveConfig.spec.ts: "drops strings containing markup or data URLs", "drops unsafe values inside arrays",
  // "warns THEME_VARIABLE_DROPPED when diagram text blanks a colour function (#1442)", "sanitises themeVariables".
  ['unsafe-front', front('  fontFamily: "<script>alert(1)</script>"\n  altFontFamily: "url(data:text/html,x)"\n  flowchart:\n    curve: "a>b"')],
  ['unsafe-directive', '%%{init: {"fontFamily": "<b>", "gantt": {"axisFormat": "url(data:x)"}, "themeVariables": {"primaryColor": "<red>"}}}%%\nflowchart LR\n  a --> b'],
  ['unsafe-unknown-key', front('  foo: "<b>"\n  themeCSS: "<i>"\n  securityLevel: "<u>"\n  look: "<s>"\n  flowchart:\n    bogus: "<b>"\n    htmlLabels: "<b>"')],
  ['unsafe-list', front('  journey: { actorColours: ["#fff", "<b>", "url(data:x)"] }\n  themeVariables: { list: ["x<y"], nested: { a: "<" } }')],
  ['unsafe-not-strings', front('  fontSize: 14\n  wrap: true\n  fontFamily: "a < b"\n  flowchart:\n    nodeSpacing: 40')],
  ['list-keys', front('  flowchart: [{ bogus: 1, curve: "a<b", htmlLabels: true }, { nodeSpacing: 3, zz: 2 }]')],
  ['block-list-keys', front('  flowchart:\n    - bogus: 1\n      curve: linear\n    - other: 2')],
  ['block-list-at-key', front('  flowchart:\n  - bogus: 1\n  - curve: "a<b"\n  foo: 1')],
  ['block-list-nested', front('  flowchart:\n    - - bogus: 1\n      - other: 2\n    -\n      bogus: 3')],
  ['block-list-flow', front('  flowchart:\n    - {bogus: 1}\n    - "x: y"\n    - https://x')],
  ['block-list-open', front('  bogus:\n    - a: 1\n  themeVariables:\n    x:\n      - "<b>"')],
  ['block-list-deeper', front('  flowchart:\n    - elk:\n        nope: 1\n      htmlLabels: true\n  look: neo\n  foo: 1')],
  ['list-keys-directive', '%%{init: {"xyChart": {"xAxis": [{"bad": 1, "labelFontSize": 12}, [{"worse": "<"}]]}, "sequence": {"messageFont": [{"anything": 1}]}}}%%\nflowchart LR\n  a --> b'],
  ['list-top', front('  { "foo": [{ "a": 1 }], "themeVariables": [{ "b": "<" }] }')],
  ['theme-dropped-front', front('  themeVariables:\n    primaryColor: "color-mix(in srgb, red, blue)"\n    lineColor: "light-dark(red, blue)"\n    secondaryColor: "rgb(255, 0, 0)"\n  foo: 1')],
  ['theme-dropped-directive', '%%{init: {"themeVariables": {"primaryColor": "light-dark(red, blue)"}}}%%\nflowchart LR\n  a --> b'],
  ['theme-dropped-forms', front('  themeVariables:\n    a: "color(display-p3 1 0 0)"\n    b: "rgb(255 0 0 / 50%)"\n    c: "lab(50% -20 30)"\n    d: "#111, color-mix(in srgb, red, blue)"\n    e: "RGB(1 2 3 / 4)"')],
  ['theme-blanked-silently', front('  themeVariables:\n    a: "a$b"\n    b: "expression(alert-1)"\n    c: "rgb(1 2 3 / 4) x"\n    d: "color-mix(in srgb, red, blue); x: y"\n    e: "rgb(1 2 3 / 4"\n    f: "Fira-Code"')],
  ['theme-dropped-long', front('  themeVariables:\n    primaryColor: "color-mix(in srgb, rgb(255 0 0 / 50%) 10%, rgb(0 0 255 / 50%) 90%, \\"x\\")"')],
  ['theme-dropped-order', front('  themeVariables:\n    primaryColor: "light-dark(red, blue)"\n    nested: { x: "<" }\n  zeta: 1')],
  ['architecture-ignored', front('  architecture:\n    randomize: true\n    seed: 3\n    fontSize: 12\n    iconSize: 40', architecture)],
  ['architecture-one', front('  architecture:\n    numIter: 5', architecture)],
  ['architecture-use-width', front('  architecture:\n    useWidth: 300\n    padding: 20', architecture)],
  ['architecture-all', `%%{init: {"architecture": {"useWidth": 1, "fontSize": 2, "seed": 3, "numIter": 4, "edgeElasticity": 5, "idealEdgeLengthMultiplier": 6, "nodeSeparation": 7, "randomize": false}}}%%\n${architecture}`],
  ['architecture-merged', `${front('  architecture:\n    seed: 3\n    randomize: null', '')}%%{init: {"architecture": {"nodeSeparation": 9, "seed": null}}}%%\n${architecture}`],
  ['architecture-other-type', front('  architecture:\n    randomize: true\n    seed: 3')],
  ['architecture-none', front('  architecture:\n    iconSize: 40\n    padding: 20', architecture)],
  ['directive-known', '%%{init: {"theme": "dark", "flowchart": {"curve": "linear"}, "wrap": true, "fontSize": 14}}%%\nflowchart LR\n  a --> b'],
];

const cases = [];
const record = async (id, source) => {
  let result;
  try {
    result = await mermaid.render('config-key-reference', source);
  }
  catch {
    return;
  }
  // The theme layer (core/src/theme/theme.ts) gives THEME_VARIABLE_DROPPED too, with no path, for a known variable whose
  // value its kind does not take: that one belongs to the theme readers, not to the config resolver.
  const warnings = result.warnings.filter(w => CODES.includes(w.code) && (w.code !== 'THEME_VARIABLE_DROPPED' || w.path !== undefined)).map(w => ({ code: w.code, path: w.path, message: w.message }));
  cases.push({ id, source, warnings });
};
for (const [id, source] of probes) await record(id, source);
const corpus = async file => JSON.parse(await readFile(new URL(`../../tests/Diagramma.Tests/Fixtures/Conformance/${file}`, import.meta.url))).cases;
for (const file of ['mermaid13-docs-corpus.json', 'mermaid13-corpus.json'])
  for (const item of await corpus(file))
    if (item.accepted !== false && /config\s*:|%%\{\s*init/.test(item.source))
      await record(`${file.replace('.json', '')}:${item.id}`, item.source);

const output = new URL('../../tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-config-key-warnings.json', import.meta.url);
await writeFile(output, `${JSON.stringify({ reference: `mermaid@${reference}`, cases }, null, 1)}\n`);
console.log(`${cases.length} cases, ${cases.filter(c => c.warnings.length > 0).length} with warnings`);
