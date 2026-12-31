# Provenance

Copied on 2026-11-27. The originals are unchanged.

Names below are as they were when each file was copied. The 2026-11-27 restructure moved and renamed them; see `STRUCTURE.md` for the current layout and naming rules.

| Here | Copied from |
|---|---|
| `src/Diagramma/Mermaid/*` | TextMate `src/PSTextMate/Diagrams/*` (namespace `PSTextMate.Core` → `Diagramma.Mermaid`) |
| `src/Diagramma/Text/TextColor.cs`, `TextStyle.cs` | TextMate `src/PSTextMate/Composition/` |
| `src/Diagramma/Text/TerminalCells.cs`, `Unicode/*` | TextMate `src/PSTextMate/Terminal/` |
| `src/Diagramma/Text/TextBufferWriter.cs` | TextMate `src/PSTextMate/Rendering/` (removed `WriteStyle` and `MoveTo`, which are host-only) |
| `src/Diagramma/Sixel/DiagramSixel*.cs` | TextMate `src/PSTextMate/Terminal/VT.Sixel*.cs` (class `VT` → `DiagramSixel`) |
| `src/Diagramma/Sixel/SixelEncoder.cs`, `SixelPayload.cs`, `SixelBuilderExtensions.cs` | fullscreen `src/fullscreen/Charts/Presentation/Sixel/` (XenoAtom `Color` → `SixelColor`; `EncodePlot` removed until the charts move) |
| `LICENSE.Unicode.txt` | TextMate `src/PSTextMate/` (rewritten 2026-12-21 with a section per source; see Licenses) |
| `src/Diagramma/Rendering/Painting/OutlineFont.bin`, `LICENSE.Liberation.txt` | Liberation fonts 2.1.5 (glyph outlines and license) |

`src/Diagramma/Layout/Pixels/Drawing/PixelText.cs` adapts Eventmodeling data-label
wrapping behavior from `@mermaid-js/core` 13.0.0-alpha.4
(`dist/text/label.js`), distributed under `LICENSE.Mermaid.txt`.
`src/Diagramma/Mermaid/Diagrams/Agentflow/AgentflowRichLabel.cs` adapts its inline
emphasis, HTML-label and bullet-list rules from the same package's `src/text/label.ts`.

`src/Diagramma/Layout/Pixels/LaneRouter*.cs` port the router of the swimlane layout of `@mermaid-js/core` 13.0.0
(`src/layout/swimlane/orthogonalRouter/router.ts`), and `LaneSort.cs` the sort order and rounding of JavaScript it
relies on, distributed under `LICENSE.Mermaid.txt`. The file names its own origin: Mermaid 12, `swimlanes/` at upstream `c9b12739f`.
Its comments cite M. Wybrow, K. Marriott and P. J. Stuckey, "Orthogonal Connector Routing" (GD 2009), as literature;
the port was made from Mermaid's file alone.
`LaneRoutes*.cs` and `LaneGeometry.cs` beside them port the passes that follow it (`src/layout/swimlane/postProcessing.ts`
and `src/layout/swimlane/direction/`), also from Mermaid 12, but for `edgeEndCrop.ts` (mermaid-js/mermaid#8695) and
`laneContainment.ts` (after mermaid-js/mermaid#8407 and #8698).
`LanePlacer.cs` ports where that layout puts nodes, labels, groups and lanes (`phase4.coordinates.ts`, `helpers.ts` and
`direction/lrTransform.ts` of `src/layout/swimlane/`), from Mermaid 12 with Mermaid 13's changes for titles, labels and loops.
`LaneFinish*.cs` port what Mermaid 13 adds after those: `terminalReattach.ts`, `laneFit.ts`, `selfLoops.ts` and
`nestedTitles.ts` (mermaid-js/mermaid#9277) of `src/layout/swimlane/`, under the same license; they name no other origin.
`LaneRanks.cs` follows its ranks (`phase1.cycles.ts`, `phase2.laneAwareCompact.ts`, `phase2.gravity.ts`,
`phase2.longestPath.ts`, `phase0.helpers.ts` and `compare.ts`), and `LaneLayout.Graph.cs` what goes in and out of it
(`adapter.ts` and `placeholderRoutes.ts`), from Mermaid 12 with Mermaid 13's changes. The rounded corners of the drawn lines
(`PixelRouter.Draw`) follow `shared/src/svg/route.ts` of the same release; it names no other origin.
Besides the paper above, those files cite as literature, not as a source of code: Hegemann and Wolff, "On the smoothing of
orthogonal connector layouts", and the dissertations of Siebenhaller and of Helmers.
Two short recipes come from Mermaid's files and go back to work in the public domain. `SvgWriter`'s hash of an id is FNV-1a:
its authors dedicate the hash algorithms and their source code to it (CC0, isthe.com/chongo/tech/comp/fnv), and present
FNV-1a as a variant, with its source files. `LaneOrdering` shuffles with mulberry32: the algorithm is Tommy Ettinger's, whose
original in C is CC0 (gist.github.com/tommyettinger/46a874533244883189143505d203312c); Mermaid's file names no source for its form.
`EventModelingLayout.Swimlanes.cs` follows `packages/diagram-eventmodeling/src/layout/swimlane.ts` of Mermaid 13.0.0 (columns
and gaps), under `LICENSE.Mermaid.txt`; it names no other origin.
`tests/Diagramma.Tests/Fixtures/SwimlaneRoutes` holds what Mermaid 13.0.0 computes for sources of its own tests and for
generated ones, written by `tools/mermaid-comparison/lane-recordings.mjs`.

`src/Diagramma/Mermaid/Diagrams/Usecase/UsecaseNotes.cs` follows
`@mermaid-js/diagram-usecase` 13.0.0 (`src/layout/notes.ts`), distributed under
`LICENSE.Mermaid.txt`; that source names no other origin.
The actor figures and business marks in `src/Diagramma/Layout/Pixels/Drawing/PixelShapes.cs` (`Figure`, `Slash`) have the coordinates of
`src/render/glyphs.ts`, `assets.ts` and `nodes.ts` of the same package, which name no other origin either.

The layered and compass engines follow `@mermaid-js/core` 13.0.0, which ported them
from [Pele](https://github.com/obsidianmd/pele) (MIT, (c) 2026 kepano; named in the
header of `src/layout/layered/index.ts`). Both notices travel with the package in
`LICENSE.Mermaid.txt` and `LICENSE.Pele.txt`:

| Here | Follows |
|---|---|
| `src/Diagramma/Layout/Pixels/LayeredGraph*.cs`, `OrthogonalRoutes.cs` | `src/layout/layered/layered.ts`, `compound*.ts`, `crossings.ts` |
| `src/Diagramma/Layout/Cells/LayeredLayout.cs`, `GraphLayout.Order.cs`, `GraphLayout.Tracks.cs` | `src/layout/layered/layered.ts`, `grid-layout.ts` |
| `src/Diagramma/Layout/Pixels/Compass/CompassEngine.cs`, `CompassPlacer.cs`, `CompassRoutes.cs` | `src/layout/compass/compass.ts`, `grid.ts`, `route.ts` |

The boxes and references of JSON and YAML (`src/Diagramma/Mermaid/Diagrams/Json/JsonLayout.Rows.cs`, `ReferenceGrid.cs`,
`src/Diagramma/Layout/Pixels/Layered/LayeredGraph.Align.cs`) follow `packages/diagram-json/src/layout/` of Mermaid 13.0.0:
`layout.ts`, `align.ts`, `alias-ports.ts` and `alias-route.ts`, distributed under `LICENSE.Mermaid.txt`. None of them
names another origin; the last two cite only Mermaid's own issues (#1626 and #1632) and decision D870, and the
package has no notices of its own.

The placement of boxes within their ranks (`LayeredGraph.Position.cs`) is the published
method of U. Brandes and B. Köpf, "Fast and Simple Horizontal Coordinate Assignment",
Graph Drawing 2001, in the form `layered.ts` gives it.

Other parts follow code that Mermaid 13.0.0 itself ported from another project. Those
projects' notices travel with the package in `LICENSE.ThirdParty.txt`, beside
`LICENSE.Mermaid.txt`:

| Here | Follows | Origin |
|---|---|---|
| `src/Diagramma/Charts/Content/D3SankeyLayout.cs`, `FlowContent.cs` | `diagram-sankey/src/layout/d3-sankey.ts` | d3-sankey (BSD 3-Clause) |
| `src/Diagramma/Charts/Content/TreemapTiling.cs` | `diagram-treemap/src/layout/tiles.ts` | d3-hierarchy (ISC) |
| `src/Diagramma/Charts/Drawing/TreemapValueFormat.cs` | `diagram-treemap/src/format/d3-format.ts` | d3-format (ISC) |
| `src/Diagramma/Charts/Scales/TimeTicks.cs` | `diagram-gantt/src/dates/axis.ts` | d3-time, d3-time-format (ISC) |
| `src/Diagramma/Layout/Pixels/TidyTree*.cs` | `layout-tidy-tree` | non-layered-tidy-tree-layout (MIT) |
| `src/Diagramma/Rendering/Cells/CellSketch.cs`, `CellGlyphs.cs`, and `DrawCardinality` in `CellCanvas.cs` | `core/src/ascii/canvas.ts`, `glyphs.ts`, `draw.ts` | mermaid-ascii (MIT) |
| `src/Diagramma/Mermaid/Diagrams/ZenUml/ZenUmlPixelLayout*.cs`, `ZenUmlColumnSpacing.cs` | `diagram-zenuml/src/layout`, `src/render` and its fragment icons (`render/icons/fragment.ts`) | ZenUML Core (MIT) |
| `src/Diagramma/Mermaid/Diagrams/ZenUml/ZenUmlShortcodes.cs`, `tools/mermaid-comparison/zenuml-emoji.mjs` | `diagram-zenuml/src/emoji.ts` | ZenUML Core (MIT) |
| `src/Diagramma/Mermaid/Diagrams/Venn/VennSolver.cs` | `diagram-venn/src/solver` | venn.js (MIT) and fmin (BSD 3-Clause) |

`src/Diagramma/Text/LabelFontTables.Generated.cs` holds the Trebuchet MS,
Verdana and Recursive advance tables of `mermaid` 13.0.0
(`dist/fonts/trebuchet-ms.json`, `verdana.json`, `recursive.json`), written
by `tools/mermaid-comparison/font-tables.mjs` and distributed under
`LICENSE.Mermaid.txt`.

`src/Diagramma/Imaging/Svg/SvgLinks.cs` adapts the bounded URL checks in
`@mermaid-js/core` 13.0.0 (`src/svg/url.ts`). That source credits
[Braintree sanitize-url](https://github.com/braintree/sanitize-url), which it
reimplements. Attribution travels with the package
in `LICENSE.SvgLinks.txt`; the original Mermaid license is also retained in
`LICENSE.Mermaid.txt`. The checks still run on every link the SVG writer emits
(`SvgWriter`) and on every URL the Mermaid generator writes
(`MermaidLinkTarget`), so the notice stays.

The Unicode 17.0.0 tables in `src/Diagramma/Text/Unicode/UnicodeGraphemes.Generated.cs`
are generator output, copied from Statusline
(`src/Core/Rendering/Unicode/Unicode.Generated.cs`, generated 2026-10-12).
Statusline's `tools/UnicodeGenerator` is a C# port of Windows Terminal's
`src/tools/GraphemeTableGen/Program.cs` at commit
`7d06b26f73ef4bcb78b56647c395251eeee4c2bc`; it reads the Unicode Character
Database file `ucd.nounihan.grouped.xml` (Unicode 17.0.0, from
`https://www.unicode.org/Public/17.0.0/ucdxml/ucd.nounihan.grouped.zip`,
SHA-256 pinned in Statusline's `tools/UnicodeGenerator/upstream.json`). The
tables therefore encode Unicode data, and `LICENSE.Unicode.txt` carries the
Unicode License v3 beside the Statusline and Windows Terminal MIT notices. The
Unicode License v3 text was taken from `unicode-org/cldr` (`LICENSE`, the
general notice up to its SPDX line). The generator is not in this repository;
regenerate in Statusline and copy the output.

Code taken from fullscreen (`LayeredLayout.cs`, `SixelEncoder.cs`, the charts)
and from TextMate (`PSTextMate`) needs no separate notice: both projects are MIT
with the same copyright holder as Diagramma, so `LICENSE` covers them.

## Licenses

Diagramma is MIT licensed (`LICENSE`). The NuGet package carries `LICENSE` and
every third-party notice below at its root.

| File | Covers |
|---|---|
| `LICENSE.Liberation.txt` | the glyph outlines in `src/Diagramma/Rendering/Painting/OutlineFont.bin` (Liberation fonts 2.1.5, SIL OFL 1.1) |
| `LICENSE.Mermaid.txt` | code adapted from `@mermaid-js/core` (MIT): `PixelText.cs`, `AgentflowRichLabel.cs` and `SvgLinks.cs`, above |
| `LICENSE.Pele.txt` | the layered and compass layouts, above, which Mermaid ported from Pele (MIT) |
| `LICENSE.SvgLinks.txt` | the URL checks in `src/Diagramma/Imaging/Svg/SvgLinks.cs`, with the Braintree sanitize-url credit Mermaid gives |
| `LICENSE.ThirdParty.txt` | the parts, above, that Mermaid ported from d3, non-layered-tidy-tree-layout, mermaid-ascii, ZenUML Core, venn.js and fmin (BSD 3-Clause, ISC, MIT) |
| `LICENSE.Unicode.txt` | the grapheme rules and Unicode 17.0.0 tables in `src/Diagramma/Text/Unicode/`: Statusline (MIT), Windows Terminal (MIT) and the Unicode Character Database (Unicode License v3), above |

## Upstream test data

`tests/Diagramma.Tests/Fixtures/Conformance/` holds test data copied from other
projects, with its own `THIRD_PARTY_NOTICES.md`; none of it ships in the package.

| Here | Copied from | Licence |
|---|---|---|
| `mermaid13-corpus.json`, `mermaid13-docs-corpus.json`, `mermaid13-treemap-value-formats.json` | mermaid-js/mermaid `mermaid@13.0.0`: `packages/conformance/corpus`, grammar samples, docs examples | MIT, Knut Sveidqvist |
| `mermaid-ascii-flowchart-goldens.json` | mermaid-ascii `pkg/graph/testdata` at `5a9df15`, as mermaid-js/mermaid ships it in `packages/conformance/ascii` | MIT, Alexander Grooff (goldens); MIT, Knut Sveidqvist (divergence notes) |
| `mermaid-ascii-er-goldens.json` | mermaid-ascii `cmd/testdata/er` (`er`, `er-ascii`) and Mermaid's own `er-v13`, as mermaid-js/mermaid ships them in `packages/conformance/ascii` | MIT, Alexander Grooff (`er`, `er-ascii`); MIT, Knut Sveidqvist (`er-v13`, drawings and models) |
| `../Labels/*.mmd` | mermaid-js/mermaid `mermaid@13.0.0`: `e2e/diagrams/<type>/nightly-check/label-syntax*.mmd`, as they are | MIT, Knut Sveidqvist |
