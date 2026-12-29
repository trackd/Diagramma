// Mermaid 13 diagnostic code names for Diagramma's DiagnosticCode.
//   node diagnostic-codes.mjs --source-root DIR
//        reads every diagnostic and warning code Mermaid 13 raises from a mermaid checkout at the inventory tag (with the
//        codes the recorded conformance corpus reports as `errorAt`), writes them to mermaid13-diagnostic-codes.json, and
//        regenerates DiagnosticCodeNames.g.cs.
//   node diagnostic-codes.mjs
//        regenerates DiagnosticCodeNames.g.cs against the recorded list.
// The map comes from the "(Mermaid 13's <c>CODE</c>)" note in each DiagnosticCode member's doc comment in Diagnostic.cs:
// a member without one has no Mermaid counterpart. Every named code must be one Mermaid 13 raises. The script prints the
// counts, the members without a counterpart and Mermaid's codes that no member names.
import { readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..');
const fixtures = path.join(repo, 'tests', 'Diagramma.Tests', 'Fixtures', 'Conformance');
const recorded = path.join(fixtures, 'mermaid13-diagnostic-codes.json');
const enumFile = path.join(repo, 'src', 'Diagramma', 'Mermaid', 'Syntax', 'Diagnostic.cs');
const generated = path.join(repo, 'src', 'Diagramma', 'Mermaid', 'Syntax', 'DiagnosticCodeNames.g.cs');

const CODE = String.raw`'([A-Z][A-Z0-9]*(?:_[A-Z0-9]+)*)'`;
/** Codes are words joined by `_`; these two stand alone. Other one-word literals are token kinds, directions and the like. */
const WORDS = new Set(['UNEXPECTED', 'UNCLOSED']);
const isCode = c => c.includes('_') || WORDS.has(c);
/** Calls whose first argument is an all-caps literal that is no diagnostic code (positions, token tables, lookups). */
const NOT_CODES = new Set(['set', 'p', 'positions', 'positionFromString', 'indexOf', 'includes', 'has', 'get', 'startsWith']);

/** Every `.ts` source of a package, without specs, declarations, test helpers and the conformance package. */
function sources(root) {
  const files = [];
  const walk = dir => {
    for (const name of readdirSync(dir)) {
      if (name === 'node_modules' || name === 'dist' || name === '__snapshots__' || name === 'testing') continue;
      const file = path.join(dir, name);
      if (statSync(file).isDirectory()) walk(file);
      else if (name.endsWith('.ts') && !/\.(spec|test|d)\.ts$/.test(name) && !/^(testing|harness|fixtures)\.ts$/.test(name))
        files.push(file);
    }
  };
  for (const pkg of readdirSync(root)) {
    if (pkg === 'conformance' || pkg === 'docs' || pkg === 'bench' || pkg === 'examples' || pkg === 'dev') continue;
    const src = path.join(root, pkg, 'src');
    try { if (statSync(src).isDirectory()) walk(src); } catch { /* a package without src */ }
  }
  return files;
}

/** The codes Mermaid raises: diagnostic and warning calls, `code:` fields, code constants and code unions. */
function scan(root) {
  const codes = new Set();
  const errorCodes = new Set();
  for (const file of sources(path.join(root, 'packages'))) {
    const text = readFileSync(file, 'utf8');
    for (const m of text.matchAll(new RegExp(String.raw`(\w+)\(\s*(?:'(?:error|warning|info)',\s*)?` + CODE, 'g')))
      if (!NOT_CODES.has(m[1])) codes.add(m[2]);
    for (const m of text.matchAll(new RegExp(String.raw`(\w+)\(\s*\w+(?:\.\w+)*\s*\?\s*` + CODE + String.raw`\s*:\s*` + CODE, 'g')))
      if (!NOT_CODES.has(m[1])) { codes.add(m[2]); codes.add(m[3]); }
    for (const m of text.matchAll(new RegExp(String.raw`\bcode:\s*(?:[\w.]+\s*\?\s*` + CODE + String.raw`\s*:\s*)?` + CODE, 'g')))
      for (const c of [m[1], m[2]]) if (c) codes.add(c);
    for (const m of text.matchAll(/const ([A-Z][A-Z0-9_]+)\s*=\s*'([A-Z][A-Z0-9_]+)'/g))
      if (m[1] === m[2] || /[/\\](codes|warnings)\.ts$/.test(file)) codes.add(m[2]);
    for (const m of text.matchAll(/'(UNCLOSED_[A-Z0-9_]+)'/g)) codes.add(m[1]);
    // Codes built in a template literal (`${state}_NOT_INSTALLED`) are named where their warning is described.
    for (const m of text.matchAll(/\bwarns? `([A-Z][A-Z0-9]*_[A-Z0-9_]+)`/g)) codes.add(m[1]);
    for (const m of text.matchAll(/type \w*Code\w* =([^;]+);/g))
      for (const c of m[1].matchAll(/'([A-Z][A-Z0-9_]+)'/g)) (/MermaidErrorCode/.test(m[0]) ? errorCodes : codes).add(c[1]);
    if (/[/\\]limits[/\\]index\.ts$/.test(file)) {
      const table = /LIMIT_CODES[^{]*\{([^}]*)\}/.exec(text);
      for (const c of table[1].matchAll(/'([A-Z][A-Z0-9_]+)'/g)) codes.add(c[1]);
    }
  }
  // Codes the recorded corpus saw Mermaid report, in case a parser builds one the scan does not see.
  for (const name of ['mermaid13-corpus.json', 'mermaid13-source-error-positions.json']) {
    const data = JSON.parse(readFileSync(path.join(fixtures, name), 'utf8'));
    for (const entry of data.cases ?? []) if (entry.errorAt) codes.add(entry.errorAt[0]);
  }
  for (const c of codes) if (!isCode(c)) codes.delete(c);
  for (const c of errorCodes) codes.delete(c);
  // The error classes double as codes where a diagnostic carries one (UNSUPPORTED_DIAGRAM in the language service).
  codes.add('UNSUPPORTED_DIAGRAM');
  return { codes: [...codes].sort(), errorCodes: [...errorCodes].sort() };
}

/** Each DiagnosticCode member with the Mermaid code its doc comment names, or null. */
function members() {
  const out = [];
  let doc = [];
  for (const line of readFileSync(enumFile, 'utf8').split('\n')) {
    const trimmed = line.trim();
    if (trimmed.startsWith('///')) { doc.push(trimmed); continue; }
    const member = /^([A-Z]\w+) = (\d+),/.exec(trimmed);
    if (member) {
      const named = /Mermaid 13's <c>([A-Z][A-Z0-9_]+)<\/c>/.exec(doc.map(d => d.slice(3).trim()).join(' '));
      out.push({ name: member[1], value: Number(member[2]), code: named ? named[1] : null });
    }
    if (trimmed === '}' && out.length) break;
    doc = [];
  }
  return out;
}

const args = process.argv.slice(2);
const at = args.indexOf('--source-root');
const list = at >= 0 ? scan(args[at + 1]) : JSON.parse(readFileSync(recorded, 'utf8'));
if (at >= 0) {
  writeFileSync(recorded, JSON.stringify({
    description: 'Every diagnostic and warning code Mermaid 13.0.0 raises (codes), and the codes of its MermaidError (errorCodes), '
      + 'read by tools/mermaid-comparison/diagnostic-codes.mjs --source-root from the mermaid checkout and the recorded corpus.',
    codes: list.codes,
    errorCodes: list.errorCodes,
  }, null, 2) + '\n');
}

const known = new Set(list.codes);
const all = members().filter(m => m.name !== 'None');
const unknown = all.filter(m => m.code && !known.has(m.code));
if (unknown.length) {
  console.error(`Not a Mermaid 13 code: ${unknown.map(m => `${m.name} -> ${m.code}`).join(', ')}`);
  process.exit(1);
}
const mapped = all.filter(m => m.code);
const arms = mapped.map(m => `        DiagnosticCode.${m.name} => "${m.code}",`).join('\n');
writeFileSync(generated, `// <auto-generated>
// Generated by tools/mermaid-comparison/diagnostic-codes.mjs from the "(Mermaid 13's <c>CODE</c>)" notes in Diagnostic.cs.
// Edit a note and run the script again; do not edit this file.
// </auto-generated>
#nullable enable
namespace Diagramma.Mermaid.Syntax;

public static partial class DiagnosticCodeExtensions {
    /// <summary>
    /// The code Mermaid 13 gives the same problem in <c>diagnostics[].code</c> or a warning's <c>code</c>, such as
    /// <c>UNCLOSED_STRING</c>, <c>EDGE_LIMIT</c>, <c>GRID_ROUTE_NOT_FOUND</c> or <c>ASCII_TOO_WIDE</c>; null when Mermaid has
    /// no counterpart.
    /// </summary>
    public static string? ToMermaidCode(this DiagnosticCode code) => code switch {
${arms}
        _ => null,
    };
}
`);
const named = new Set(mapped.map(m => m.code));
const unmatched = list.codes.filter(c => !named.has(c));
console.log(`Mermaid 13 codes: ${list.codes.length}; error codes: ${list.errorCodes.join(', ')}.`);
console.log(`DiagnosticCode members: ${all.length}; mapped: ${mapped.length} (to ${named.size} codes); without a counterpart: ${all.length - mapped.length}.`);
console.log(`Without a counterpart: ${all.filter(m => !m.code).map(m => m.name).join(', ')}.`);
console.log(`Mermaid codes no member names (${unmatched.length}): ${unmatched.join(', ')}.`);
