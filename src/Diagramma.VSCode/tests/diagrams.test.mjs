// Where the diagrams of a document are, and how places in them and in the document belong together.
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { it } from 'node:test';

const { fileDiagram, markdownDiagrams } = createRequire(import.meta.url)('../diagrams.cjs');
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
