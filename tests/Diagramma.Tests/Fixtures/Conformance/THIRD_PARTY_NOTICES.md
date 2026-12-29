# Third-party notices

`mermaid13-corpus.json` holds Mermaid source text copied from the
[mermaid-js/mermaid](https://github.com/mermaid-js/mermaid) repository at tag
`mermaid@13.0.0` (commit `4a8460282dc6802e8c818d04d4be116b79d7d48a`):
`packages/conformance/corpus/*-{cases,v12-specs,recovery}.json` and
`packages/diagram-*/grammar/*.{sample,agree}.mmd`. Each case id names its file.
The `accepted` and `error` fields are Mermaid 13's own results,
recorded by `tools/mermaid-comparison/conformance-corpus.mjs`.

`mermaid13-docs-corpus.json` holds examples copied from the documentation in the
same repository, at the same tag: the `mermaid` code blocks of
`packages/docs/**/*.md` that its site draws. Each case id names its page. It is
recorded by `tools/mermaid-comparison/meaning-corpus.mjs --record-docs`.

`mermaid13-treemap-value-formats.json` holds the specifiers and values of
`packages/conformance/corpus/treemap-value-format.json` from the same repository,
at the same tag, with Mermaid 13's formatted string for each pair, recorded by
`tools/mermaid-comparison/treemap-value-format.mjs`.

The licence below covers these files.

```
The MIT License (MIT)

Copyright (c) 2014 - 2026 Knut Sveidqvist

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## mermaid-ascii

`mermaid-ascii-flowchart-goldens.json` holds the 142 flowchart golden files of
[mermaid-ascii](https://github.com/AlexanderGrooff/mermaid-ascii)
(`pkg/graph/testdata/{ascii,extended-chars,multibyte}` at commit `5a9df15`) as
the mermaid-js/mermaid repository above ships them at `mermaid@13.0.0`
(`packages/conformance/ascii/{ascii,extended-chars,multibyte}`: each file's
`input.mmd`, `upstream.txt` and charset), with that repository's divergence
notes from `ascii-divergences.json` (covered by the Mermaid licence above).
`mermaid-ascii-er-goldens.json` holds the 96 ER goldens of the same folder:
`packages/conformance/ascii/{er,er-ascii}`, ported there from mermaid-ascii's
`cmd/testdata/er`, and `er-v13`, which is Mermaid's own (covered by the Mermaid
licence above). Both files are recorded by
`tools/mermaid-comparison/ascii-goldens.mjs`, with the `mermaid@13.0.0` text
drawings and models (covered by the Mermaid licence above).
`mermaid-ascii-text-goldens.json`, recorded by the same script, holds Mermaid's own
text goldens of a journey and a timeline (`packages/conformance/src/{journey,timeline}/fixtures`,
with their sources from `e2e/diagrams`), the mindmap outlines `packages/conformance/src/mindmap/ascii.spec.ts`
pins, and the `mermaid@13.0.0` text drawings of label fixtures from `e2e/diagrams` and
`packages/conformance`, covered by the Mermaid licence above. The golden inputs
and drawings ported from mermaid-ascii are used under its licence:

```
MIT License

Copyright (c) 2023 Alexander Grooff

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
