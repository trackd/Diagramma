// Where the diagrams of a document are, and how places in them and in the document belong together.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { it } from 'node:test';

const { fileDiagram, markdownDiagrams, matchDiagrams } = createRequire(import.meta.url)('../diagrams.cjs');
const sources = text => markdownDiagrams(text).map(diagram => diagram.source);

it('finds the mermaid blocks of Markdown and no others', () => {
    assert.deepEqual(sources('# Hi\n```mermaid\npie\n"a" : 1\n```\ntext\n~~~~ Mermaid title=x\ninfo\n~~~\n~~~~\n'), ['pie\n"a" : 1', 'info\n~~~']);
    assert.deepEqual(sources('```js\n```mermaid\npie\n```\n'), [], 'a fence with words does not close a block');
    assert.deepEqual(sources('````md\n```mermaid\npie\n```\n````\n```mermaid\ninfo\n```'), ['info']);
    assert.deepEqual(sources('```mermaid-js\npie\n```\n```{mermaid}\ninfo\n```\n`mermaid`'), ['info']);
    assert.deepEqual(sources('```mermaid\npie'), ['pie'], 'an open block goes on to the end');
    assert.deepEqual(sources('```mermaid\n```\n'), ['']);
    assert.deepEqual(sources(''), []);
});

it('takes away what stands before the lines in lists and quotes', () => {
    assert.deepEqual(sources('1. ```mermaid\n   flowchart LR\n     A --> B\n   ```\n'), ['flowchart LR\n  A --> B']);
    assert.deepEqual(sources('> > ```mermaid\n> > pie\n> > ```\n> ```mermaid\n> info\nafter'), ['pie', 'info']);
});

it('moves places between a diagram and its document, both ways', () => {
    for (const [text, diagram] of [
        ['flowchart LR\r\n  A --> B\r\n  B --> C', fileDiagram('flowchart LR\r\n  A --> B\r\n  B --> C')],
        ...['Text\r\n\r\n- ```mermaid\r\n  flowchart LR\r\n    A --> B\r\n  ```\r\n', '> ```mermaid\n> pie\n>\n> "Long name" : 1\n> ```\n'].map(text => [text, markdownDiagrams(text)[0]]),
    ]) {
        const lines = text.split(/\r?\n/);
        for (let offset = 0; offset <= diagram.source.length; offset++) {
            const place = diagram.placeOf(offset), wanted = diagram.source[offset];
            assert.equal(lines[place.line][place.character], wanted === '\n' ? undefined : wanted, `${offset}`);
            assert.equal(diagram.offsetOf(place), offset);
        }
    }
    const [block] = markdownDiagrams('a\n> ```mermaid\n> pie\n> ```\n');
    assert.deepEqual([0, 1, 2, 3, 4].map(line => block.holds(line)), [false, true, true, true, false]);
    assert.deepEqual([{ line: 1, character: 5 }, { line: 2, character: 0 }, { line: 2, character: 99 }, { line: 3, character: 2 }].map(place => block.offsetOf(place)), [0, 0, 3, 3]);
});

it('knows a ::: container, but not what is Markdown again in another one', () => {
    assert.deepEqual(sources('::: mermaid\npie\n:::\n\n:::note\n```mermaid\ninfo\n```\n:::\n'), ['pie', 'info']);
});

it('knows which diagram is which after one place changed', () => {
    for (const [old, now, wanted] of [
        ['abc', 'abc', [0, 1, 2]], ['abc', 'axc', [0, 1, 2]], ['abc', 'xabc', [-1, 0, 1, 2]], ['abc', 'axxbc', [0, -1, -1, 1, 2]], ['abc', 'abcx', [0, 1, 2, -1]],
        ['abc', 'bc', [1, 2]], ['abc', 'ac', [0, 2]], ['abc', '', []], ['', 'a', [-1]], ['aab', 'aaab', [0, 1, -1, 2]],
    ]) assert.deepEqual(matchDiagrams([...old], [...now]), wanted, `${old} ${now}`);
});

it('gives new lines what the lines of a block start with', () => {
    const [quoted, listed, empty] = markdownDiagrams('> ```mermaid\n> pie\n> ```\n\n1. - ```mermaid\n     pie\n     ```\n\n```mermaid\n```\n');
    assert.deepEqual([quoted.write('a\nb'), listed.write('a\nb'), empty.write('a\nb')], ['a\n> b', 'a\n     b', 'a\nb\n']);
});

it('reads a line of many blanks in one pass', () => {
    const line = '```' + ' '.repeat(40_000) + '\u2028', start = performance.now();
    assert.deepEqual(sources(line + '\n'), []);
    assert.ok(performance.now() - start < 200, 'the time grew with the square of the line');
});
