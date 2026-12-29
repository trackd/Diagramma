// Diagram sources of Mermaid's Playwright visual suite (`e2e/rendering/**/*.spec.{ts,js}`): the graph argument of every
// `imgSnapshotTest(page, testInfo, graph, …)`, `renderGraph(…)` and `renderForDom(…)` call. The argument may be a
// template or quoted literal, a `dedent` tagged template, an array of those (one diagram each), a `+` concatenation,
// or a name bound by `const` to one of them in the same file (the nearest declaration before the use, else the first
// after it); `${name}` substitutions resolve the same way. `let` bindings are built up by `+=` and are not followed.
// Anything else (loops over shapes, function results) is counted as dynamic and skipped. Pure, so it can be tested.

/** The calls whose third argument is the diagram source, as `e2e/helpers/util.ts` and the usecase spec declare them. */
export const renderingCalls = ['imgSnapshotTest', 'renderGraph', 'renderForDom'];

/**
 * Removes the indentation every non-blank line shares, a leading blank line and trailing blank lines — the common
 * `dedent` the specs' indented template literals are written for. A first line written right after the backtick
 * (`` `flowchart LR ``) has no indentation of its own, so it does not count towards the shared indentation.
 */
export function dedent(text) {
  const lines = text.replace(/\r\n?/g, '\n').split('\n');
  while (lines.length && lines[0].trim() === '') lines.shift();
  while (lines.length && lines[lines.length - 1].trim() === '') lines.pop();
  if (!lines.length) return '';
  const counted = lines.length > 1 && !/^\s/.test(lines[0]) ? lines.slice(1) : lines;
  let shared = Infinity;
  for (const line of counted) if (line.trim() !== '') shared = Math.min(shared, /^[ \t]*/.exec(line)[0].length);
  if (!Number.isFinite(shared) || shared === 0) return lines.join('\n');
  return lines.map((line, index) => (counted !== lines && index === 0) ? line : line.slice(Math.min(shared, /^[ \t]*/.exec(line)[0].length))).join('\n');
}

const isIdentStart = c => /[A-Za-z_$]/.test(c);
const isIdent = c => /[\w$]/.test(c);

/** A cursor over one source file that skips whitespace and comments. */
class Reader {
  constructor(code) { this.code = code; this.at = 0; }
  peek() { this.space(); return this.code[this.at]; }
  space() {
    const code = this.code;
    for (;;) {
      while (this.at < code.length && /\s/.test(code[this.at])) this.at++;
      if (code[this.at] === '/' && code[this.at + 1] === '/') { const end = code.indexOf('\n', this.at); this.at = end < 0 ? code.length : end; continue; }
      if (code[this.at] === '/' && code[this.at + 1] === '*') { const end = code.indexOf('*/', this.at + 2); this.at = end < 0 ? code.length : end + 2; continue; }
      return;
    }
  }
  ident() {
    this.space();
    if (!isIdentStart(this.code[this.at] ?? '')) return null;
    const start = this.at;
    while (this.at < this.code.length && isIdent(this.code[this.at])) this.at++;
    return this.code.slice(start, this.at);
  }
  /** Skips a quoted string, template literal (with nested substitutions) or bracketed group starting at the cursor. */
  skipToken() {
    const code = this.code, c = code[this.at];
    if (c === '"' || c === "'") { for (this.at++; this.at < code.length && code[this.at] !== c && code[this.at] !== '\n'; this.at++) if (code[this.at] === '\\') this.at++; this.at++; return; }
    if (c === '`') { this.template(); return; }
    if (c === '(' || c === '[' || c === '{') { this.skipGroup(); return; }
    this.at++;
  }
  skipGroup() {
    const close = { '(': ')', '[': ']', '{': '}' }[this.code[this.at]];
    this.at++;
    while (this.at < this.code.length) {
      this.space();
      if (this.code[this.at] === close) { this.at++; return; }
      this.skipToken();
    }
  }
  /** Skips one argument: to the next top-level `,` or the closing `)` (not consumed). */
  skipArgument() {
    while (this.at < this.code.length) {
      this.space();
      const c = this.code[this.at];
      if (c === ',' || c === ')' || c === ']') return;
      this.skipToken();
    }
  }
  /** Reads a template literal at the cursor into text and substitution parts. */
  template() {
    const code = this.code, parts = [];
    let text = '';
    for (this.at++; this.at < code.length; this.at++) {
      const c = code[this.at];
      if (c === '\\') { const next = code[++this.at]; text += next === 'n' ? '\n' : next === 't' ? '\t' : next; continue; }
      if (c === '`') { this.at++; break; }
      if (c === '$' && code[this.at + 1] === '{') {
        parts.push(text); text = '';
        this.at += 2;
        const start = this.at;
        let depth = 1;
        while (this.at < code.length && depth) {
          const d = code[this.at];
          if (d === '{') depth++;
          else if (d === '}') { if (--depth === 0) break; }
          else if (d === '`' || d === '"' || d === "'") { this.skipToken(); continue; }
          this.at++;
        }
        parts.push({ expression: code.slice(start, this.at).trim() });
        continue;
      }
      text += c;
    }
    parts.push(text);
    return parts;
  }
  quoted() {
    const code = this.code, quote = code[this.at];
    let text = '';
    for (this.at++; this.at < code.length && code[this.at] !== quote; this.at++) {
      const c = code[this.at];
      if (c === '\\') { const next = code[++this.at]; text += next === 'n' ? '\n' : next === 't' ? '\t' : next; continue; }
      text += c;
    }
    this.at++;
    return text;
  }
}

const DYNAMIC = Symbol('dynamic');

/**
 * Reads one value at the cursor: a list of strings (an array gives several), or DYNAMIC. `bindings` maps a name to
 * its declarations; names are resolved lazily so a call may refer to a `const` declared further down.
 */
function value(reader, bindings) {
  const atom = () => {
    const c = reader.peek();
    if (c === '"' || c === "'") return [reader.quoted()];
    if (c === '`') { const at = reader.at; return resolveTemplate(reader.template(), bindings, at); }
    if (c === '[') {
      reader.at++;
      const items = [];
      while (reader.peek() !== ']' && reader.at < reader.code.length) {
        const item = value(reader, bindings);
        if (item === DYNAMIC) { reader.skipArgument(); return DYNAMIC; }
        items.push(...item);
        if (reader.peek() === ',') reader.at++;
      }
      reader.at++;
      return items;
    }
    const name = reader.ident();
    if (!name) return DYNAMIC;
    if (name === 'dedent' && reader.peek() === '`') { const at = reader.at; return resolveTemplate(reader.template(), bindings, at); }
    if (name === 'dedent' && reader.peek() === '(') {
      reader.at++;
      const inner = value(reader, bindings);
      if (reader.peek() !== ')') return DYNAMIC;
      reader.at++;
      return inner;
    }
    const next = reader.peek();
    if (next === '(' || next === '.' || next === '[' || next === '`') return DYNAMIC;
    return resolve(name, bindings, reader.at);
  };
  let result = atom();
  while (result !== DYNAMIC && reader.peek() === '+') {
    reader.at++;
    const right = atom();
    if (right === DYNAMIC || right.length !== 1 || result.length !== 1) return DYNAMIC;
    result = [result[0] + right[0]];
  }
  if (result === DYNAMIC) return DYNAMIC;
  const after = reader.peek();
  return after === ',' || after === ')' || after === ']' || after === ';' || after === undefined ? result : DYNAMIC;
}

function resolve(name, bindings, at) {
  const declarations = bindings.get(name);
  if (declarations === undefined) return DYNAMIC;
  let bound = declarations[0];
  for (const declaration of declarations) if (declaration.at < at) bound = declaration;
  if (bound.resolving) return DYNAMIC;
  if (bound.value === undefined) {
    bound.resolving = true;
    const reader = new Reader(bound.code);
    reader.at = bound.at;
    bound.value = value(reader, bindings);
    bound.resolving = false;
  }
  return bound.value;
}

function resolveTemplate(parts, bindings, at) {
  let text = '';
  for (const part of parts) {
    if (typeof part === 'string') { text += part; continue; }
    if (!/^[A-Za-z_$][\w$]*$/.test(part.expression)) return DYNAMIC;
    const bound = resolve(part.expression, bindings, at);
    if (bound === DYNAMIC || bound.length !== 1) return DYNAMIC;
    text += bound[0];
  }
  return [text];
}

/**
 * The diagram sources of one spec file, in call order and dedented: `{ sources: [{ source, line }], dynamic }`, where
 * `dynamic` counts graph arguments that could not be resolved statically.
 */
export function renderingSources(code) {
  const bindings = new Map(), calls = [];
  const reader = new Reader(code);
  // One pass: note bindings and calls, skipping strings and comments so names inside them are not mistaken for code.
  while (reader.at < code.length) {
    reader.space();
    const c = code[reader.at];
    if (c === undefined) break;
    if (c === '"' || c === "'" || c === '`') { reader.skipToken(); continue; }
    if (!isIdentStart(c) || (reader.at > 0 && isIdent(code[reader.at - 1]))) { reader.at++; continue; }
    const name = reader.ident();
    if (name === 'const') {
      const bound = reader.ident();
      if (bound && reader.peek() === '=' && code[reader.at + 1] !== '=') {
        reader.at++;
        reader.space();
        if (!bindings.has(bound)) bindings.set(bound, []);
        bindings.get(bound).push({ code, at: reader.at });
      }
      continue;
    }
    if (renderingCalls.includes(name) && reader.peek() === '(') {
      const line = code.slice(0, reader.at).split('\n').length;
      calls.push({ at: reader.at + 1, line });
    }
  }
  const sources = [];
  let dynamic = 0;
  for (const call of calls) {
    const args = new Reader(code);
    args.at = call.at;
    let ok = true;
    for (let skip = 0; skip < 2 && ok; skip++) {
      args.skipArgument();
      if (args.peek() !== ',') ok = false;
      else args.at++;
    }
    const found = ok ? value(args, bindings) : DYNAMIC;
    if (found === DYNAMIC) { dynamic++; continue; }
    for (const text of found) sources.push({ source: dedent(text), line: call.line });
  }
  return { sources, dynamic };
}
