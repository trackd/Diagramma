// Mermaid 13's code frames, for DiagnosticFormatterTests.
//   node code-frames.mjs
//        writes mermaid13-code-frames.json: for each synthetic diagnostic, the frame Mermaid's formatDiagnostic writes
//        (core/src/parser-kit/format.ts, as installed with mermaid13); and for each source Mermaid rejects, the
//        MermaidError's code, message, shortMessage, line, column and diagnostics, with the message Mermaid would write
//        for the same diagnostics without their `expected` lists (Diagramma's diagnostics carry none).
// The synthetic cases cover the layout: the gutter, carets, tabs, CRLF and lone CR, spans over several lines, spans
// past the line end, zero-width spans at the end of the text, related notes on longer line numbers, and UTF-16 columns.
import { writeFileSync } from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';
import mermaid from 'mermaid13';

const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(import.meta.url);
const core = path.join(path.dirname(require.resolve('mermaid13/package.json')), 'node_modules', '@mermaid-js', 'core');
const { formatDiagnostic } = await import(pathToFileURL(path.join(core, 'dist', 'parser-kit', 'format.js')).href);
const out = path.resolve(here, '..', '..', 'tests', 'Diagramma.Tests', 'Fixtures', 'Conformance', 'mermaid13-code-frames.json');

const r = (start, end) => ({ start, end });
const long = 'flowchart LR\n' + Array.from({ length: 11 }, (_, i) => `  N${i} --> N${i + 1}`).join('\n') + '\n';
const synthetic = [
  ['single line', 'pie\n"A": x', 'error', 'Expected a number, got `x`.', r(9, 10)],
  ['first column', 'flowchart TD\nA-->B', 'error', 'Bad.', r(0, 9)],
  ['tabs', 'flowchart TD\n\tA[one\t two\n', 'error', 'Unclosed node label.', r(15, 18)],
  ['crlf', 'flowchart TD\r\n  A --> B\r\n  C ==> \r\n', 'error', 'Expected a node.', r(32, 33)],
  ['lone cr', 'graph TD\rA-->B\rB-->', 'warning', 'Dangling edge.', r(17, 20)],
  ['span to next line', 'sequenceDiagram\nAlice->>Bob: hi\nBob-->>Alice: yo', 'error', 'Span over two lines.', r(20, 40)],
  ['span past text end', 'abc', 'error', 'Past the end.', r(1, 9)],
  ['zero width mid line', 'flowchart TD\nA --> ', 'error', 'Expected a node id, got the end of the text.', r(19, 19)],
  ['end of text after break', 'flowchart TD\n  A --> B\n\n', 'error', 'Expected `end`, got the end of the text.', r(25, 25)],
  ['end of text spaces after break', 'flowchart TD\n  A\n  \t \n', 'info', 'The text ends here.', r(21, 21)],
  ['end of text without break', 'flowchart TD\n  A -->', 'error', 'Expected a node.', r(20, 20)],
  ['whitespace only', '  \n \n', 'error', 'Nothing to draw.', r(5, 5)],
  ['empty source', '', 'error', 'Nothing to draw.', r(0, 0)],
  ['empty line', 'flowchart TD\n\nA', 'warning', 'Blank.', r(13, 13)],
  ['surrogates', 'pie\n"😀😀": x', 'error', 'UTF-16 columns.', r(10, 11)],
  ['crlf at lf', 'a\r\nb', 'error', 'At the LF of a CRLF.', r(2, 3)],
  ['related', long, 'error', 'Edge repeats.', r(long.indexOf('N9 -->'), long.indexOf('N9 -->') + 2),
    [{ message: '`N0` first appears here', range: r(15, 17) }, { message: 'and here', range: r(long.length, long.length) }]],
  ['related nine to ten', long, 'warning', 'Two-digit gutter.', r(long.indexOf('N7 -->'), long.indexOf('N7 -->') + 2),
    [{ message: 'later', range: r(long.indexOf('N8 -->'), long.indexOf('N8 -->') + 2) }]],
  ['expected', 'pie\n"A" x', 'error', 'Expected `:`, got `x`.', r(8, 9), undefined, ['`:`', 'a number']],
].map(([id, source, severity, message, range, related, expected]) => {
  const diagnostic = { severity, code: 'TEST', message, range, ...(related ? { related } : {}), ...(expected ? { expected } : {}) };
  return { id, source, diagnostic, frame: formatDiagnostic(source, diagnostic) };
});

const sources = [
  ['flowchart unclosed label', 'flowchart TD\n  A[one --> B\n'],
  ['pie value', 'pie\n"A": x\n"B": 2'],
  ['two errors', 'pie\n"A": x\n"B": y\n'],
  ['three errors', 'pie\n"A": x\n"B": y\n"C": z\n'],
  ['sequence crlf', 'sequenceDiagram\r\n  Alice->>Bob: hi\r\n  Bob-->>\r\n'],
  ['unclosed subgraph', 'flowchart TD\n  subgraph one\n    A --> B\n'],
  ['tabbed state', 'stateDiagram-v2\n\t[*] --> A\n\tA --> \n'],
  ['unknown diagram', 'notADiagram\n  A --> B'],
  ['edge limit', 'flowchart TD\n' + 'A --> B\n'.repeat(5001)],
];
const real = [];
for (const [id, source] of sources) {
  try {
    await mermaid.parse(source);
    throw new Error(`${id}: Mermaid accepts it`);
  } catch (error) {
    if (!error?.diagnostics) throw error;
    const diagnostics = error.diagnostics.map(d => ({ severity: d.severity, code: d.code, message: d.message, range: d.range,
      ...(d.related ? { related: d.related } : {}), ...(d.expected ? { expected: d.expected } : {}) }));
    let plain = diagnostics.length ? formatDiagnostic(source, { ...diagnostics[0], expected: undefined }) : error.message;
    if (diagnostics.length > 1) plain += `\n(${diagnostics.length - 1} more error${diagnostics.length > 2 ? 's' : ''})`;
    real.push({ id, source, code: error.code, message: error.message, shortMessage: error.shortMessage, line: error.line,
      column: error.column, diagnostics, messageWithoutExpected: plain });
  }
}

writeFileSync(out, JSON.stringify({
  description: 'Code frames from Mermaid 13.0.0 (parser-kit formatDiagnostic and MermaidError), recorded by '
    + 'tools/mermaid-comparison/code-frames.mjs.',
  synthetic,
  real,
}, null, 2) + '\n');
console.log(`Code frames: ${synthetic.length} synthetic, ${real.length} Mermaid errors.`);
