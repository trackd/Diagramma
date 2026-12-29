// What reads a stranger's text without a page around it.
import assert from 'node:assert/strict';
import { it } from 'node:test';
import { fenced } from '../wwwroot/element/export.mjs';
import { configured } from '../wwwroot/element/highlight.mjs';

it('reads a plain key of the block at the top', () => {
    assert.equal(configured('---\ntitle: x\nconfig:\n  look: classic\n\n  theme: "dark"\n---\npie\n', 'theme'), 'dark');
    assert.equal(configured('\n---\r\nconfig:\r\n  layout: elk\r\n---\r\npie', 'layout'), 'elk');
    assert.equal(configured('---\nconfig:\n  look: neo\nother:\n  theme: dark\n---\npie\n', 'theme'), '');
    assert.equal(configured('---\ntitle: x\n---\nconfig:\n  theme: dark\n', 'theme'), '');
    assert.equal(configured('flowchart LR\n---\nconfig:\n  theme: dark\n---', 'theme'), '');
    assert.equal(configured('', 'theme'), '');
});

// An expression with a repeat inside a repeat took four times as long for every two words more: 40 words stopped the page for good.
it('reads it at once whatever the text is', () => {
    const start = performance.now();
    for (const line of [' a'.repeat(40), ' '.repeat(200_000), ' a'.repeat(100_000), ' theme'.repeat(50_000), ' a\n'.repeat(100_000)])
        assert.equal(configured(`---\nconfig:\n${line}\n---\npie\n`, 'theme'), '');
    assert.ok(performance.now() - start < 2000);
});

it('gives a block of Markdown that its text cannot end', () => {
    assert.equal(fenced('pie\n'), '```mermaid\npie\n```\n');
    const fence = '`'.repeat(5);
    assert.equal(fenced('pie\n%% ````\n```\n# out\n'), `${fence}mermaid\npie\n%% \`\`\`\`\n\`\`\`\n# out\n${fence}\n`);
});
