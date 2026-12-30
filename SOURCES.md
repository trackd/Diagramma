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
| `src/Diagramma/Rendering/OutlineFont.bin`, `LICENSE.Liberation.txt` | Liberation fonts 2.1.5 (glyph outlines and license) |

`src/Diagramma/Layout/Pixels/PixelText.cs` adapts Eventmodeling data-label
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
`EventModelingLowering.Swimlanes.cs` follows `packages/diagram-eventmodeling/src/layout/swimlane.ts` of Mermaid 13.0.0 (columns
and gaps), under `LICENSE.Mermaid.txt`; it names no other origin.
`tests/Diagramma.Tests/Fixtures/SwimlaneRoutes` holds what Mermaid 13.0.0 computes for sources of its own tests and for
generated ones, written by `tools/mermaid-comparison/lane-recordings.mjs`.

`src/Diagramma/Mermaid/Diagrams/Usecase/UsecaseNotes.cs` follows
`@mermaid-js/diagram-usecase` 13.0.0 (`src/layout/notes.ts`), distributed under
`LICENSE.Mermaid.txt`; that source names no other origin.
The actor figures and business marks in `src/Diagramma/Layout/Pixels/PixelShapes.cs` (`Figure`, `Slash`) have the coordinates of
`src/render/glyphs.ts`, `assets.ts` and `nodes.ts` of the same package, which name no other origin either.

The layered and compass engines follow `@mermaid-js/core` 13.0.0, which ported them
from [Pele](https://github.com/obsidianmd/pele) (MIT, (c) 2026 kepano; named in the
header of `src/layout/layered/index.ts`). Both notices travel with the package in
`LICENSE.Mermaid.txt` and `LICENSE.Pele.txt`:

| Here | Follows |
|---|---|
| `src/Diagramma/Layout/Pixels/LayeredGraph*.cs`, `OrthogonalRoutes.cs` | `src/layout/layered/layered.ts`, `compound*.ts`, `crossings.ts` |
| `src/Diagramma/Layout/LayeredLayout.cs`, `GraphLayout.Order.cs`, `GraphLayout.Tracks.cs` | `src/layout/layered/layered.ts`, `grid-layout.ts` |
| `src/Diagramma/Layout/Pixels/CompassEngine.cs`, `CompassPlacer.cs`, `CompassRoutes.cs` | `src/layout/compass/compass.ts`, `grid.ts`, `route.ts` |

The boxes and references of JSON and YAML (`src/Diagramma/Mermaid/Diagrams/Json/JsonLowering.Rows.cs`, `ReferenceGrid.cs`,
`src/Diagramma/Layout/Pixels/LayeredGraph.Align.cs`) follow `packages/diagram-json/src/layout/` of Mermaid 13.0.0:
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
| `src/Diagramma/Charts/D3SankeyLayout.cs`, `FlowContent.cs` | `diagram-sankey/src/layout/d3-sankey.ts` | d3-sankey (BSD 3-Clause) |
| `src/Diagramma/Charts/TreemapTiling.cs` | `diagram-treemap/src/layout/tiles.ts` | d3-hierarchy (ISC) |
| `src/Diagramma/Charts/TreemapValueFormat.cs` | `diagram-treemap/src/format/d3-format.ts` | d3-format (ISC) |
| `src/Diagramma/Charts/TimeTicks.cs` | `diagram-gantt/src/dates/axis.ts` | d3-time, d3-time-format (ISC) |
| `src/Diagramma/Layout/Pixels/TidyTree*.cs` | `layout-tidy-tree` | non-layered-tidy-tree-layout (MIT) |
| `src/Diagramma/Rendering/CellSketch.cs`, `CellGlyphs.cs`, and `DrawCardinality` in `CellCanvas.cs` | `core/src/ascii/canvas.ts`, `glyphs.ts`, `draw.ts` | mermaid-ascii (MIT) |
| `src/Diagramma/Mermaid/Diagrams/ZenUml/ZenUmlPixelLowering*.cs`, `ZenUmlColumnSpacing.cs` | `diagram-zenuml/src/layout`, `src/render` and its fragment icons (`render/icons/fragment.ts`) | ZenUML Core (MIT) |
| `src/Diagramma/Mermaid/Diagrams/ZenUml/ZenUmlShortcodes.cs`, `tools/mermaid-comparison/zenuml-emoji.mjs` | `diagram-zenuml/src/emoji.ts` | ZenUML Core (MIT) |
| `src/Diagramma/Mermaid/Diagrams/Venn/VennSolver.cs` | `diagram-venn/src/solver` | venn.js (MIT) and fmin (BSD 3-Clause) |

`src/Diagramma/Text/LabelFontTables.Generated.cs` holds the Trebuchet MS,
Verdana and Recursive advance tables of `mermaid` 13.0.0
(`dist/fonts/trebuchet-ms.json`, `verdana.json`, `recursive.json`), written
by `tools/mermaid-comparison/font-tables.mjs` and distributed under
`LICENSE.Mermaid.txt`.

`src/Diagramma/Imaging/SvgLinks.cs` adapts the bounded URL checks in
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
| `LICENSE.Liberation.txt` | the glyph outlines in `src/Diagramma/Rendering/OutlineFont.bin` (Liberation fonts 2.1.5, SIL OFL 1.1) |
| `LICENSE.Mermaid.txt` | code adapted from `@mermaid-js/core` (MIT): `PixelText.cs`, `AgentflowRichLabel.cs` and `SvgLinks.cs`, above |
| `LICENSE.Pele.txt` | the layered and compass layouts, above, which Mermaid ported from Pele (MIT) |
| `LICENSE.SvgLinks.txt` | the URL checks in `src/Diagramma/Imaging/SvgLinks.cs`, with the Braintree sanitize-url credit Mermaid gives |
| `LICENSE.ThirdParty.txt` | the parts, above, that Mermaid ported from d3, non-layered-tidy-tree-layout, mermaid-ascii, ZenUML Core, venn.js and fmin (BSD 3-Clause, ISC, MIT) |
| `LICENSE.Unicode.txt` | the grapheme rules and Unicode 17.0.0 tables in `src/Diagramma/Text/Unicode/`: Statusline (MIT), Windows Terminal (MIT) and the Unicode Character Database (Unicode License v3), above |

## Changes needed to build
- `DiagramScene.AppendTo` takes an `ITextSink` instead of TextMate's `PresentedTextBuilder`.
- `DiagramScene.ToSixel` calls `Sixel.DiagramSixel` instead of `VT`.

## Sixel merge (2026-11-27)
`SixelEncoder` is now the only encoder. `DiagramSixel` is a thin adapter for `DiagramRaster`: palette entries of `-1` become the foreground, and a raster with no palette is encoded with `SixelPixels.Mask`. Where the two originals differed:
- **Channel rounding:** rounds to the nearest percent, as fullscreen did. TextMate truncated, so some palette values come out one percent higher than before.
- **Register definitions:** each register is defined at its first painted pixel, and unused entries are never sent. TextMate defined every entry up front.
- **Band starts:** no `$` right after a `-`. TextMate emitted a redundant one.
- **Long runs:** repeat counts above 99,999 are correct. TextMate's digit count stopped at 5.
- **Bad indices:** a pixel index outside the palette is transparent, as in TextMate. fullscreen threw.
- **Output:** writes straight to any `IBufferWriter<char>`. `SixelPayload` is one, so a reused payload encodes with zero allocations. fullscreen built a StringBuilder and then copied it.
- **Plane clearing:** only the planes painted in a band are cleared, instead of every color's plane on every band.
- **Removed:** `SixelBuilderExtensions` (StringBuilder helpers) and fullscreen's chart-only `EncodePlot`.

Byte-for-byte output differs from both originals; the decoded image is identical (see `tests/Diagramma.Tests`).

## Tests (2026-11-27)
| Here | Copied from |
|---|---|
| `tests/Diagramma.Tests/Mermaid/Mermaid*Tests.cs`, `DiagramPolygonTests.cs` | TextMate `tests/PSTextMate.CoreTests/` |
| `tests/Diagramma.Tests/Mermaid/DiagramSceneTests.cs`, `MermaidTests.cs` | TextMate `tests/PSTextMate.InteractiveTests/` |
| `tests/Diagramma.Tests/Mermaid/DiagramSixelTests.cs` | the diagram tests from TextMate `VTTests.cs` and `AllocationTests.cs` |
| `tests/Diagramma.Tests/Fixtures/mermaid.md` | TextMate `examples/mermaid.md` |

Changes:
- `DocumentPresentation.ParseMermaid(...)` → `MermaidDiagram.Parse(...)`, the new public entry point with the same checks.
- `VT.WriteSixel` → `DiagramSixel.WriteSixel`.
- The test sixel decoder now starts after the raster attributes instead of at the first `#`. With lazy register definitions, `-` for leading blank bands can come first.
- `IndexedSixel_PreservesCanonicalPaletteOrder…` was renamed `…DefinesRegistersAtFirstUse…` and its expected string updated.
- `PreparedFractionalCharts_WriteWithoutAllocating` now checks `AppendTo` through an `ITextSink`.

Left in TextMate because they test its markdown, pager or renderer pipeline:
- `MermaidTests.Markdown_RendersMermaidAndRetainsSourceOrFallback`
- `DiagramSceneTests`: `Markdown_PreservesSceneAnchors…`, `Sixel_UsesCellFallback…`, `Sixel_OutputFormatsRetainTheSameScene…`, `StyledDiagrams_PreserveBaseBackground…`, `PublishedExamples_RenderEveryFamily…`. `PublishedExampleTests` covers the last one at library level.
- `PagerTests` sixel tests.

## Upstream test data (2026-12-20)

`tests/Diagramma.Tests/Fixtures/Conformance/` holds test data copied from other
projects, with its own `THIRD_PARTY_NOTICES.md`; none of it ships in the package.

| Here | Copied from | Licence |
|---|---|---|
| `mermaid13-corpus.json`, `mermaid13-docs-corpus.json`, `mermaid13-treemap-value-formats.json` | mermaid-js/mermaid `mermaid@13.0.0`: `packages/conformance/corpus`, grammar samples, docs examples | MIT, Knut Sveidqvist |
| `mermaid-ascii-flowchart-goldens.json` | mermaid-ascii `pkg/graph/testdata` at `5a9df15`, as mermaid-js/mermaid ships it in `packages/conformance/ascii` | MIT, Alexander Grooff (goldens); MIT, Knut Sveidqvist (divergence notes) |
| `mermaid-ascii-er-goldens.json` | mermaid-ascii `cmd/testdata/er` (`er`, `er-ascii`) and Mermaid's own `er-v13`, as mermaid-js/mermaid ships them in `packages/conformance/ascii` | MIT, Alexander Grooff (`er`, `er-ascii`); MIT, Knut Sveidqvist (`er-v13`, drawings and models) |
| `../Labels/*.mmd` | mermaid-js/mermaid `mermaid@13.0.0`: `e2e/diagrams/<type>/nightly-check/label-syntax*.mmd`, as they are | MIT, Knut Sveidqvist |

## Syntax trees (2026-11-27, flowchart pilot)
Parsing now ends in a syntax tree, and a separate lowering step builds the scene from it. Flowchart is the first family moved. Every other family follows the same layout.

**Storage (`src/Diagramma/Mermaid/Syntax`, namespace `Diagramma.Mermaid.Syntax`), modelled on `JsonDocument`:**
- `MermaidDocument : IDisposable` owns one flat table of `SyntaxRow`s for every node of every diagram type. Each row has `Kind`, a `SourceSpan` into `Source`, parent, first child, last child, next sibling, flags and a `Payload` index. Row 0 is the `Document` root, and diagrams are its children.
- Type-specific data goes in side tables. A side table is a `PooledBuffer<T>` keyed by its row type through `SideTableSlot<T>`. A parser creates one on first use with `document.Table<T>()`, and it then survives resets. The document never names a family's types.
- Text is stored as spans and never as substrings. Ids are resolved through a span-keyed hash table (`SpanIdTable`) with pooled buckets.
- Every table is rented from `ArrayPool`. `Dispose` returns them all. `MermaidParserContext` keeps one document and resets it on each parse, so steady-state parses allocate 0 bytes.
- `Diagnostic(Severity, Span, Code)` lives in a pooled list on the document. `DiagnosticCode` is one enum shared by all families: 1xx lexical, 2xx statements, 3xx lowering and renderer limits. Messages are static. Bad input never throws and never returns a silent null: each malformed statement reports once and parsing resumes at the next statement.

**API, modelled on Markdig and implemented as struct handles over rows:**
- `SyntaxNode` holds a document and a row index, like `JsonElement`. It exposes `Kind`, `Span`, `Text`, `Line`/`Column` (from a line table built on first use), `Parent`, `Children`, `Descendants<T>()` and `Is<T>`/`As<T>`. A host keeps data of its own in a dictionary keyed by `SyntaxNode`.
- Typed handles implement `ISyntaxNode<TSelf>` with static `Accepts(kind)`/`Create(node)` and are thin views over a row plus its side-table entry. `Descendants<T>()` walks pre-order through parent links, needing no stack. Child and descendant enumerators are structs, so `foreach` allocates nothing.
- In Debug builds, a handle carries the document version and throws `ObjectDisposedException` when used after `Dispose` or a reparse.
- `MermaidPipeline` (internal) registers one `IDiagramParser` per type, chosen by the header line. `MermaidPipeline.Default` registers every built-in type. (Until the last batch, the scene path `SceneParser.TryCreateScene` used its own switch for families without a tree; it now dispatches through the pipeline, see "Legacy retirement".)

**Adding a diagram type** needs only:
- new `SyntaxKind` values in the type's own 0x100 block,
- internal side-table structs,
- public handles,
- a `ref struct` parser over `ReadOnlySpan<char>` (span `switch` for keywords, `FrozenDictionary` alternate lookups for name tables, `SearchValues` for character classes) and an `IDiagramParser` registered in the pipeline,
- a lowering that loops over rows and switches on `Kind`, one handler per kind.

The document, enumeration, data, diagnostics and line-lookup code does not change. Lowering is the only step that decodes labels, creates strings and enforces renderer limits, and it reports those limits as 3xx diagnostics.

**Flowchart tree:**
- `FlowchartDiagram` holds the keyword and direction, plus `TryFindNode(id)`.
- `FlowchartNode` is unique by id, and its label and shape keep the last declaration. Label spans exclude quotes, and `FlowchartLabelForm.Quoted` records that quotes were present. Its children are `FlowchartNodeProperty` (`@{}` pairs) and `FlowchartClassRef` (`:::`).
- `FlowchartSubgraph` is also a `FlowchartNode`, because edges can target it. Its span runs from `subgraph` to `end`, and its children are the statements inside.
- `FlowchartEdge` holds from and to, stroke, head, the operator span, the label, and `Chain` (the first edge of a chained statement).
- `FlowchartStyle` (`classDef`/`class`/`cssClass`/`style`), `FlowchartLinkStyle` and `FlowchartClick` are children of the diagram.

**Behaviour changes from the old flowchart parser:**
- The 64-node parse cap is gone. Layout limits are lowering diagnostics: 512 nodes, 1024 edges (was 128) and subgraph depth 8.
- `linkStyle` and `click` used to reject the whole diagram. They now parse and render, with a `NotRendered` warning (linkStyle) or info (click).
- `@{}` keys other than `shape`/`label` stay in the tree, and lowering reports `UnsupportedAttribute`.
- Everything else matches. 110 flowchart sources (every flowchart in the tests plus extra cases), each at widths 40, 80 and 160, produce identical cells, shapes, labels, links and pixel hashes to eef1bc4.
- `SyntaxReader.ReadNode` still existed for the block parser, with its 64-node cap, until the block tree replaced it.
- `SceneParser.ParseFlowchart` expects flowchart text. `SceneParser.TryCreateScene` still strips front matter, `accTitle` and `%%{init}` before parsing.

## Sequence syntax tree (2026-11-27, second family)
Sequence diagrams are the test of the "adding a diagram type" recipe above. `MermaidDiagram.Parse` for `sequenceDiagram` now goes source → `MermaidDocument` → `SequenceLowering` → `Scene`, and `Mermaid/Legacy/SequenceParser.cs` is deleted.

**Design check.** `MermaidDocument`, `SyntaxRow`, side tables, `SyntaxNode`, `Children`, `Descendants<T>()`, line/column lookup and the id table needed no changes. Sequence reuses `AddRow`, `Reparent` (a declaration after a first mention moves the participant row), `FindId`/`AddId` (participants by id) and a side-table scope stack, as flowchart does. Three general additions, none specific to sequence:
- `MermaidParserContext.Parse(source, IDiagramParser)` parses with a given type, so each lowering uses its own parser without a per-type `ParseX` method. It is internal. Without it, sequence would have needed a `ParseSequence`, and every later type another one.
- `DiagnosticCode` gained appended codes, as the enum intends: 219–225 (`InvalidMessage`, `InvalidNote`, `InvalidParticipant`, `MisplacedBranch`, `UnclosedBlock`, `InvalidAutonumber`, `InvalidBox`) and 310–312 (`TooManyStatements`, `NestingTooDeep`, `InactiveParticipant`).
- `UnmatchedEnd`'s message now says "subgraph or block".

**Sequence tree.**
- `SequenceDiagram` (keyword, `TryFindParticipant(id)`). Its children are statements in source order.
- `SequenceParticipant` is unique by id. It is created where it is first declared, or, when a message, note or activation names it first, as an `IsImplicit` child of the diagram spanning that mention. A later declaration takes over the row's span and position. Kind keeps the last declaration and the alias the last one written. Row order is first-mention order. It also records `IsCreated` (`create participant|actor`).
- `SequenceBox` (color: `#hex`, `rgb[a](…)`, `hsl[a](…)` or `transparent`, then label) contains its participant declarations.
- `SequenceMessage` holds from/to (handles and the spans written in that message), line style (solid/dotted), head (none `->`, filled `->>`, cross `-x`, async `-)`), bidirectional (`<<->>`), the `+`/`-` activation suffix, the operator span and the trimmed text span.
- `SequenceActivation` (`activate`/`deactivate`), `SequenceDestroy`, `SequenceAutonumber` (start, step, off).
- `SequenceNote` holds placement (left of, right of, over), first/second (equal for one participant) and text.
- `SequenceBlock` (loop, alt, opt, par, critical, break, rect) spans from its keyword to `end`. Its children are the first section's statements, then one `SequenceBranch` (else, and, option) per divider, each holding its own section's statements. Branch kinds are checked against the block (else→alt, and→par, option→critical).

**Lowering** takes participants in row order and walks statements in tree order, because a block's `end` is a timeline event of its own. It recurses only into blocks, guarded at depth 8. The layout code is the old parser's, unchanged.

**Behaviour changes from the old sequence parser:**
- Before the old parser was deleted, 77 sources (every sequence diagram in the tests, the fixture and edge cases: comments, quotes, entities, `<br>`, wrapping, every limit, nesting 8/9, activation stacks, invalid input) were each lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths. Every scene the old parser produced is identical: cells, shapes, labels, links, arrows and 4×8 pixels.
- Newly rendered: `autonumber start [step]`, `autonumber off`, and a tab instead of a space after `participant`/`actor`.
- Still not rendered, now with a `NotRendered` error on the statement instead of a silent null: `box`, `rect`, `create`, `destroy`, and cross, async and bidirectional arrows. They are all fully in the tree.
- Limits (16 participants, 128 events, 32 notes, 32 frames, nesting 8, 32 activations, 8 per participant, 64 elements) are unchanged and reported as 3xx diagnostics.

## State syntax tree (2026-11-27)
`stateDiagram` and `stateDiagram-v2` go source → `MermaidDocument` → `StateLowering` → `GraphLayout` (+ `NoteLayout`) → `Scene`. `Mermaid/Legacy/StateParser.cs` is deleted.

**Design check.** No change to the document, rows, side tables, handles, enumeration or id table. `Reparent` again does the work a first mention needs (a top-level state adopted by a composite; a composite header moving its row to the header's position; the statements before a composite's first `--` moving into its first region). General additions: appended codes 226 `InvalidState` and 227 `InvalidRegion`; `UnmatchedEnd`'s message now names `}` too, and `InvalidNote`'s message covers state notes.

**State tree.**
- `StateDiagram` (keyword, `IsVersion2`, `TryFindState(id)`). Children: states at first mention and statements in source order.
- `StateNode` is unique by id (`[*]` markers are unique per scope: a source marker is `Initial`, a target one `Final`). It is created where it is first mentioned, as a child of the open scope. A state first mentioned at the top level moves into the first composite or region that mentions it. `Kind` (state, initial, final, choice, fork, join) and `Label` keep the last declaration; a stereotype clears the label.
- `StateComposite` is also a `StateNode`. Its span runs from `state` to `}`, and its children are its statements or, after a `--`, one `StateRegion` per concurrent region.
- `StateTransition` (from, to, spans, operator, trimmed label). `StateDeclaration` (`state Id`, `state "label" as Id`, `state Id <<choice|fork|join>>`, bare `Id`). `StateDescription` (`Id : text`).
- `StateNote` (left/right, target span resolved by id on demand, single line or `end note` block). `StateDirection` (value and the scope it applies to). `StateStyle` (`classDef`/`class`/`cssClass`/`style`). `StateClassRef` (`:::name`, a child of the statement that wrote it).

**Behaviour changes from the old state parser:**
- Before the old parser was deleted, 60 sources (every state diagram in the tests and the fixture, plus edge cases: comments, CRLF, tabs, quoted labels, entities, `<br>`, icons, nested and concurrent composites, direction in composites and regions, every stereotype, block and side notes, styles, every limit, invalid input) were each lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths. Every scene the old parser produced is identical: cells, shapes, labels, links, arrows, strokes and 4×8 pixels.
- `:::class` on a state now applies the class. The old parser drew `A --> B:::hot` with an edge label `::hot`, and rejected `A:::hot` on its own line.
- Limits are lowering diagnostics: 512 nodes (was 64) and 1024 transitions (was 128), as flowchart. Composite depth 8, 16 notes and 512 characters per note are unchanged.
- A bad line no longer rejects the whole diagram silently: each reports one diagnostic and parsing resumes. A rejected `state X {` header still swallows its `}`.
- `note` is case-insensitive. `[*]` is only valid in transitions (the old parser also accepted `state [*]` and `[*] : text`).
- Every construct in the tree is rendered; nothing needed `NotRendered`.

## Class syntax tree (2026-11-27)

**Parallel layouts and endpoint reserve (2026-12-11).** Overflowing vertical Class
layouts try a narrower horizontal candidate; fitting layouts keep geometry and
allocation cost. Endpoint reservation follows segment orientation. Crossing
namespace captions reserve side room and reflow, preserving straight routes and
source ownership. Dense crossing constraints can still require readable overflow.

**Available-width and captions (2026-12-11).** Class labels use available inner
canvas budgets after padding/namespace insets; responsive candidates retain those
budgets. Explicit narrower wrapping wins, with no font shrinking or semantic/source
changes. Compound captions use clear header space beside existing routes. Wide
layouts retain their allocation cost; impossible widths allow readable overflow.

**Inherited font context (2026-12-11).** Class source family/size settings now
reach host resolution and every label role, with fresh per-render answers and
retained scene faces. Rich oversized words use contextual host fragment metrics;
plain note/relation words wrap as well. The local font-style extension supports
`initial` and decoration `unset`; unmodeled inheritance/revert values diagnose
their source spans without discarding the drawing. No browser DOM is assumed.

**Font/reset and plain-width follow-through (2026-12-11).** Class pixel CSS opts
into typed decoration clear flags with per-property set/reset precedence.
Normal header weight reaches both measurement and paint; explicit rich/UML
member styles remain intact. This is a local compatibility extension: current
v12/v13 reject the recorded Class font-property sources. Other registry consumers
keep their existing policy. Plain Class fields now wrap at host width below the
old character threshold, preserving semantic rows, compartments and source spans.

**Rich-width follow-through (2026-12-11).** Class rich headers, namespace captions,
relationship and endpoint labels opt into grapheme-safe oversized-word wrapping.
Run styles, semantic text and source spans remain intact; other rich consumers
keep their existing default policy. Span measurement avoids temporary strings per
grapheme, and single-run logical/measured lines reuse their strings. Four-direction
straight and cross-namespace obstacle routing have direct checks with wrapped
labels. This is a bounded presentation checkpoint, not full style conformance.

**Namespace grammar follow-through (2026-12-11).** Namespace bodies accept class
declarations, notes and nested namespaces. Empty bodies and root-only statements
receive source-precise diagnostics, with recovery and no cascading empty-body
error. Canonical containers may still become empty after valid class reparenting.
Plain namespace captions wrap at the host width while scene text and source spans
remain intact. A 31-source current-v12/v13 corpus records acceptance and canonical
containment; full family conformance remains open.

**Pixel interaction follow-through (2026-12-11).** Shared `Click` rows now retain
declaration-time Class target identity, including backtick names with spaces.
`ClassInteractions` attaches the last link, ordered inert callbacks and last
nonempty tooltip after graph drawing. Scene metadata keeps action/tooltip source
ranges, SVG export uses the shared link policy/opt-out, and CPU paint is unchanged.
Current v12/v13 agree on 15 recorded interaction projections. Empty action values
retain explicit local fields instead of the native empty-token shift. Cells keep
their existing informational diagnostics.

`classDiagram` and `classDiagram-v2` go source → `MermaidDocument` → `ClassLowering` → `GraphLayout` (notes are boxes in it) → `Scene`. `Mermaid/Legacy/ClassParser.cs` is deleted. The folder and namespace are `Classes`, not `Class`: CA1716 rejects a namespace that is a language keyword, and the naming rules forbid the alternative `ClassDiagram` because that is a type. Members that point at the owning class are called `Owner` for the same reason.

**Design check.** No change to the shared syntax code beyond appended `SyntaxKind` values. Classes use `FindId`/`AddId` and `Reparent` (a class first mentioned outside a namespace moves into the namespace that mentions it). Namespaces use an `int` side table as their scope stack.

**Class tree.**
- `ClassDiagram` (keyword, `TryFindClass(id)`). `ClassNode` is unique by id, created at its first mention in the open namespace.
- `ClassDeclaration`: `class Id[~T~]["label"] [{ … }]` or a bare `Id`. With a body, its span runs to `}` and its children are `ClassMember` and `ClassAnnotation` rows.
- `ClassMember`: in a body or `Class : member`. It records the whole text, visibility (`+ - # ~`), attribute or method, name, parameters, return type and classifier (`$` static, `*` abstract).
- `ClassAnnotation`: `<<name>>` in a body, `<<name>> Class` or `Class : <<name>>`.
- `ClassRelation`: from/to (with any `~generics~` written there), the operator, a marker per end (inheritance, composition, aggregation, arrow, lollipop), solid or dashed, both cardinalities (spans without quotes) and the label.
- `ClassNote` (`note for X "…"`, possibly multi-line, or a floating `note "…"`), `ClassNamespace`, `ClassDirection`, `ClassStyle` (`classDef`, `cssClass "A,B" name`, `style`), `ClassClassRef` (`:::name`), `ClassInteraction` (`click`, `callback`, `link`).

**Lowering** replays statements in row order, because the old label rules depend on order: a `~T~` mention sets `Id<T>`, a `["label"]` replaces the label, and an annotation prepends `«name» `. Members are appended last.

**Behaviour changes from the old class parser:**
- Before the old parser was deleted, 60 sources (every class diagram in the tests and the fixture, plus edge cases: every relation operator, cardinalities, generics on declarations, members and relations, annotations in all three forms, multi-line notes with comments and blank lines, styles, every limit, invalid input) were each lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths. Every scene the old parser produced is identical.
- Newly rendered: namespaces (as clusters, with the compound layout), cardinalities with letters (`many`), `classDiagram-v2`, `cssClass "A,B" name` with quotes, and `:::name` on `class` and bare ids (the old parser read `A:::x` as the member `::x`).
- Not rendered, now with a `NotRendered` error instead of a silent null: two-way relations (`<|--|>`, `*--*`, `o--o`, `<-->`, `<..>`), lollipop interfaces (`()--`, `--()`) and floating notes. `click`, `callback` and `link` render with a `NotRendered` info.
- Limits are lowering diagnostics: 512 classes (was 64) and 1024 relations (was 128). 128 members per class, 16 notes and 512 characters per note are unchanged.

## Entity relationship syntax tree (2026-11-27)
`erDiagram` goes source → `MermaidDocument` → `EntityLowering` → `GraphLayout` → `Scene`. `Mermaid/Legacy/EntityParser.cs` is deleted. The namespace is `Entities`: `Entity` would share a name with `ShapeKind.Entity`. An attribute row is `EntityField`, because CA1711 reserves the `Attribute` suffix.

**Design check.** No change to the shared syntax code beyond appended `SyntaxKind` values and diagnostic code 228 `InvalidAttribute`. Entities are keyed in the id table by their name without quotes, so `A` and `"A"` are one entity.

**ER tree.**
- `EntityDiagram` (keyword, `TryFindEntity(name)`). `EntityNode` is unique by name, created at its first mention; `NameSpan` keeps the quotes as written.
- `EntityDeclaration`: `Name[alias] [:::class] [{ … }]`. With a body, its span runs to `}` and its children are `EntityField` rows: type, name, keys (`PK`, `FK`, `UK` as flags plus the written span) and comment.
- `EntityRelationship`: from/to (with any `[alias]` written there), both cardinalities, identifying (`--`) or non-identifying (`..`), the operator span (cardinalities and line) and the label.
- `EntityDirection`, `EntityStyle` (`classDef`/`class`/`cssClass`/`style`), `EntityClassRef`.

**Lowering** replays aliases in row order (a later `[alias]` replaces the label) and appends attributes last, as the old parser did.

**Behaviour changes from the old ER parser:**
- Before the old parser was deleted, 56 sources (every ER diagram in the tests and the fixture, plus edge cases: every cardinality pair on both line styles, aliases on declarations and relationships, quoted names, attribute keys and comments, entities, `<br>`, styles, every limit, invalid input) were each lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths. Every scene the old parser produced is identical, and no source rendered only on one side.
- Newly accepted: `:::class` on entity declarations. Limits are lowering diagnostics: 512 entities (was 64) and 1024 relationships (was 128); 128 attributes per entity is unchanged.
- Not covered: Mermaid's word forms for cardinality (`one or more`, `zero or many`, `only one`, …) and `to`/`optionally to`. They report `InvalidEdge`, as before.

## Chart-like syntax trees (2026-11-27)
Ten chart-like types move onto the syntax tree, one commit each. They are mostly data, so values are spans plus parsed numbers in side tables, and nothing is a string until lowering. For each type, before its legacy parser was deleted, every source of that type that the test suite and the fixture pass to `MermaidDiagram.Parse` (recorded by running the suite), plus edge cases, was lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths, and the scenes were compared: cells, strokes, shapes, labels, arrows, links, sectors, cartesian plot, schedule, areas, paths, radar and a 4×8 raster.

**Design check.** The shared `Mermaid/Syntax/` code needs only appended `SyntaxKind` blocks and appended diagnostic codes (229 `InvalidTask`, 230 `InvalidValue`, 231 `InvalidSection`, then the ones listed per type). One general addition outside it: `Parsing/SourceLines`, an allocation-free line cursor that strips unquoted `%%` comments and trims exactly as `SyntaxReader.WithoutComment(...).Trim()` did, so every line-oriented parser shares the legacy line rules instead of copying the loop.

### Journey
`journey` goes source → `MermaidDocument` → `JourneyLowering` → `GraphLayout` → `Scene`. `Mermaid/Legacy/JourneyParser.cs` is deleted.
- **Tree:** `JourneyDiagram` (keyword). Children: `Title` (text), tasks before the first section, and `JourneySection` (name; span runs to its last task; children are its tasks). `JourneyTask` holds the name, the score span and parsed `double`, and the actors span; its children are one `JourneyActor` per comma-separated name.
- **Diagnostics:** a line without `name:` is `InvalidTask`; a score that is not a finite number is `InvalidValue`. Lowering reports `InvalidLabelText`, `InvalidSection` (a name that decodes to empty, such as `""`), `TooManyNodes` (64 sections and tasks, unchanged), `EmptyDiagram` (no task) and `LayoutFailed`.
- **Behaviour:** 37 sources (11 recorded, 26 edge cases: limits 63/64, CRLF, comments, quoting, entities, icons, invalid scores, labels over 512) × 8 widths are identical. Nothing changed; everything in the tree renders.

### Timeline
`timeline` goes source → `MermaidDocument` → `TimelineLowering` → `GraphLayout` → `Scene`. `Mermaid/Legacy/TimelineParser.cs` is deleted.
- **Tree:** `TimelineDiagram` (keyword). Children: `Title`, periods before the first section, and `TimelineSection` (name; span runs to its last period; children are its periods). `TimelinePeriod` (text) spans its own line and any `: event` continuation lines that follow it, and its children are one `TimelineEvent` per colon-separated event of all those lines (quotes kept, so `"a: b"` is one event).
- **Diagnostics:** `InvalidEvent` (232) for a line without a colon, a blank or trailing event, and a continuation with no open period (a `section` closes the period). Lowering: `InvalidLabelText`, `InvalidEvent` (an event that decodes to empty), `TooManyNodes` (64 sections and periods), `TooManyEdges` (128), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 37 sources (9 recorded, 28 edge cases) × 8 widths are identical. Nothing changed; everything in the tree renders.

### Packet
`packet` and `packet-beta` go source → `MermaidDocument` → `PacketLowering` → `CellCanvas` → `Scene`. `Mermaid/Legacy/PacketParser.cs` is deleted.
- **Tree:** `PacketDiagram` (keyword, `IsBeta`). Children: `Title` and `PacketField` in source order. A field holds the bounds span as written (`0-15`, `16`, `+8`), `IsRelative`, the resolved inclusive `Start`/`End` (a `+count` field starts after the previous valid field) and the label span inside the quotes.
- **Diagnostics:** `InvalidField` (233: no `bounds:` or an unquoted label), `InvalidValue` (bounds that are not digits, `+0`, `+4097`), `InvalidRange` (234: overlapping, descending or past bit 4095; reported on the later field, which is left out). Lowering: `InvalidLabelText`, `TooManyNodes` (64 fields), `EmptyDiagram`, `LayoutFailed` (narrower than 12 columns, a label that cannot wrap, or a canvas over the cell limits).
- **Behaviour:** 36 sources (10 recorded, 29 edge cases) × 8 widths are identical. Nothing changed; everything in the tree renders.

### Pie
`pie` goes source → `MermaidDocument` → `PieLowering` → `CellCanvas` (sectors) → `Scene`. `Mermaid/Legacy/PieParser.cs` is deleted.
- **Tree:** `PieDiagram` (keyword, `ShowData` with its span). Children: `Title` (a `title` on the header line is a child too, spanning from `title`) and `PieSlice` (label span inside the quotes, value span and parsed `double`) in source order.
- **Diagnostics:** `InvalidSlice` (235) for a line that is not `"label" : value`; `InvalidValue` for a negative, non-finite or missing value; `UnexpectedToken` for header text other than `showData` and `title …`. Lowering: `InvalidLabelText`, `TooManyNodes` (32 slices), `EmptyDiagram` (no slice, or every value zero), `LayoutFailed`.
- **Behaviour:** 47 sources (21 recorded, 30 edge cases) × 8 widths are identical. Nothing changed; everything in the tree renders. `FlowchartSyntaxTests` now uses `mindmap` as its example of a type without a tree.

### Quadrant
`quadrantChart` goes source → `MermaidDocument` → `QuadrantLowering` → `CellCanvas` → `Scene`. `Mermaid/Legacy/QuadrantParser.cs` is deleted.
- **Tree:** `QuadrantDiagram` (keyword). Children in source order: `Title`; `QuadrantAxis` (x or y, low span, `-->` span and high span, empty when absent); `QuadrantLabel` (`Index` 1–4, text); `QuadrantPoint` (name, `:::class` span, x and y spans and parsed values in 0..1); `QuadrantClassDef` (name). Points and classes have one `QuadrantStyle` child (key and value spans) per `radius`/`color`/`stroke-color`/`stroke-width` entry.
- **Diagnostics:** `InvalidPoint` (236) for a malformed point or style list, `InvalidValue` for a coordinate outside 0..1 or not a number, `InvalidStyle` for a `classDef` without a name or with a malformed style; `InvalidAxis` (237) is reserved for the xychart axes. Lowering: `InvalidLabelText`, `TooManyNodes` (60 points), `LayoutFailed` (narrower than 20 columns or too tall).
- **Not rendered:** point styles, `:::class` and `classDef` are fully in the tree but lowering reports a `NotRendered` error, so the host keeps the source fallback that `BoardTests.UnsupportedBoardConstructs_RetainSourceFallback` requires. The old parser rejected the same sources without saying why.
- **Behaviour:** 41 sources (10 recorded, 31 edge cases) × 8 widths are identical, and no source renders on one side only.

### Sankey
`sankey-beta` and `sankey` go source → `MermaidDocument` → `SankeyLowering` → `LayeredLayout.Rank` → `CellCanvas` (areas and paths) → `Scene`. `Mermaid/Legacy/SankeyParser.cs` is deleted.
- **Tree:** `SankeyDiagram` (keyword, `TryFindNode(name)`). Children: `SankeyNode` rows, unique by name and created at first mention (name span without quotes, `IsQuoted`, `Ordinal`), and `SankeyLink` rows (source and target with the spans written there, value span and parsed `double`), in source order. Doubled quotes stay doubled in spans; lowering unescapes them.
- **Lines:** only a line that starts with `%%` is a comment, as before; `SourceLines` takes `inlineComments: false` for this, because a CSV field may contain `%%`.
- **Diagnostics:** `InvalidLink` (238) for a row that is not three fields with two different non-empty names, `InvalidValue` for a negative, non-finite or missing value. Lowering: `InvalidLabelText` (control characters; names are literal, so `<` is allowed), `TooManyNodes` (64), `TooManyEdges` (128), `InvalidValue` (a node total that overflows), `EmptyDiagram`, `LayoutFailed` (cycles, more layers than columns / 5, narrower than 20 columns).
- **Behaviour:** 46 sources (19 recorded, 31 edge cases) × 8 widths are identical. Newly accepted: the `sankey` header (Mermaid 11), which the dispatcher now routes here too.

### Treemap
`treemap-beta` and `treemap` go source → `MermaidDocument` → `TreemapLowering` → `CellCanvas` (areas) → `Scene`. `Mermaid/Legacy/TreemapParser.cs` is deleted.
- **Tree:** `TreemapDiagram` (keyword). `TreemapItem` rows nest by indentation (tabs to the next multiple of 4): a section is `"label"` and its children are the more indented items below it (its span runs to its last descendant); a leaf is `"label": value`. Each records the label span inside the quotes, the value span and parsed `double`, the `:::class` span and the indent. `TreemapClassDef` (name; the span is the statement) is a child of the diagram. The indentation stack is a pooled side table.
- **Diagnostics:** `InvalidItem` (239) for a line that is not a quoted label with an optional `: value`, a blank label, or an item under a leaf; `InvalidValue` for a negative or non-numeric value; `InvalidIdentifier` for a bad class name. Lowering: `InvalidLabelText`, `InvalidStyle` (a `classDef` the style parser rejects), `InvalidItem` (a section with no items), `NestingTooDeep` (depth 8), `TooManyNodes` (64), `InvalidValue` (a total that overflows), `EmptyDiagram` (no items, or every total zero), `LayoutFailed`.
- **Behaviour:** 46 sources (17 recorded, 29 edge cases) × 8 widths are identical. Nothing changed; everything in the tree renders.

### Radar
`radar-beta` goes source → `MermaidDocument` → `RadarLowering` → `CellSketch` (Mermaid 13's table) → `Scene`. `Mermaid/Legacy/RadarParser.cs` is deleted.
- **Tree:** `RadarDiagram` (keyword, `TryFindAxis(id)`). Children in source order: `Title`; `RadarAxis` (id, optional `["label"]`), one row per axis of an `axis` list; `RadarCurve` (id, optional label), one row per curve of a `curve` list, with one `RadarValue` child per value (positional, or `axis: value` with the key span); `RadarOption` (`min`, `max`, `ticks`, `graticule`, `showLegend` with the value span and parsed number).
- **Parsing:** an `axis` or `curve` list is checked whole before any row is added, so a bad line leaves nothing behind. Keys are resolved in lowering, since axes may come after the curves that name them.
- **Diagnostics:** `InvalidIdentifier` (a bad id or list separator), `DuplicateIdentifier` (240: an axis or curve id used twice), `InvalidCurve` (241: no braces, `{}`, mixed keyed and positional values), `InvalidValue` (a value or option that is not a finite number; ticks outside 1–16), `UnexpectedToken` (any other statement). Lowering: `InvalidLabelText`, `TooManyNodes` (32 axes, 8 curves), `EmptyDiagram` (fewer than 3 axes or no curve), `InvalidCurve` (an unknown or repeated key, or a value count that does not match the axes), `InvalidValue` (max not above min), `LayoutFailed` (narrower than 24 columns or too tall).
- **Behaviour:** 61 sources (19 recorded, 42 edge cases) × 8 widths are identical. `ticks` is now parsed with the invariant culture (the old parser used the current one). Everything in the tree renders.

### Gantt
`gantt` goes source → `MermaidDocument` → `GanttLowering` → `CellSketch` (Mermaid 13's drawing; `ScheduleTask`s on the scene) → `Scene`. `Mermaid/Legacy/GanttParser.cs` is deleted.
- **Tree:** `GanttDiagram` (keyword, `TryFindTask(id)`). Children: `Title`, `GanttSetting` rows, tasks before the first section, and `GanttSection` (name; span runs to its last task; children are its tasks). A setting has a kind and value span: `dateFormat`, `axisFormat`, `todayMarker`, `excludes` (children: one `GanttExclusion` per entry, parsed as weekends, a day or a date), and the parsed-but-unrendered `includes`, `tickInterval`, `weekday`, `weekend`, `inclusiveEndDates`, `topAxis`, `displayMode` and `click`. `GanttTask` holds the label, tags (`done`, `active`, `crit`, `milestone`, anywhere in the list), the explicit id, the start (previous task, a date parsed with the `dateFormat` in force, or `after`), and the end (a date, a duration in ticks, or `until`). Each `after` and `until` id is a `GanttReference` child, resolved in lowering because it may name a later task.
- **Parsing:** the unrendered settings are recognised only on lines without an unquoted colon, so a task such as `weekday task: 2020-01-01, 1d` keeps its meaning.
- **Diagnostics:** `InvalidTask` (no label or colon, no value, more than three values, an empty value), `InvalidIdentifier`, `DuplicateIdentifier`, `InvalidDate` (242: a start or end that is not a date in the `dateFormat`, `after`/`until` with no id, or an unknown duration unit), `InvalidValue` (a zero duration on a non-milestone; an unknown `excludes` entry), `InvalidSetting` (243: an unknown `dateFormat` or `axisFormat`, or `dateFormat` after a task). Lowering: `InvalidLabelText`, `NotRendered` (error) for the unrendered settings and for `todayMarker` other than `off`, `TooManyNodes` (64 tasks), `InvalidValue` (every day excluded), `InvalidDate` (an unknown or cyclic reference, a first task without a start, an end before the start, or a date pushed past `DateTime.MaxValue`), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 89 sources (21 recorded, 68 edge cases: every date and axis format, every duration unit, excludes by name, number and date, milestones, `after` with several ids, `until`, cycles, the generated `$taskN` ids, limits, unrendered settings, invalid input) × 8 widths are identical. The unrendered settings were rejected before as well, without a reason.

### Cartesian
`xychart` and `xychart-beta` go source → `MermaidDocument` → `CartesianLowering` → `CellSketch` (Mermaid 13's drawing, each mark in its series colour) → `Scene`. `Mermaid/Legacy/CartesianParser.cs` is deleted. The folder and namespace are `Cartesians`: it was named apart from the former `Scene.Cartesian` (naming rule 5).
- **Tree:** `CartesianDiagram` (keyword, `IsHorizontal` with the `horizontal` span). Children in source order: `Title`; `CartesianAxis` (x or y; an optional title, quoted or one bare word; then nothing, categories or a `min --> max` range with spans and parsed values), whose `CartesianCategory` children are the categories (commas inside quotes do not split); `CartesianSeries` (bar or line, optional name span), whose `CartesianValue` children hold the parsed values.
- **Lowering** merges the axis statements in order: a later statement for an axis replaces only the title, categories or range it gives, as before.
- **Diagnostics:** `InvalidAxis` (237: an unterminated quoted title, empty `[]`, categories on the y axis, a range without `-->`), `InvalidValue` (a range or value that is not a finite number, max not above min), `InvalidSeries` (244: no `[…]`), `UnexpectedToken` (any other statement or header text). Lowering: `InvalidLabelText`, `TooManyNodes` (8 series, 64 values or categories, in text), `EmptyDiagram`. Series of different lengths, or shorter than the categories, are drawn as Mermaid draws them.
- **Behaviour:** 77 sources (19 recorded, 58 edge cases) × 8 widths are identical. Nothing changed; everything in the tree renders.

## Remaining syntax trees (2026-11-27, last batch)
The last seven types move onto the syntax tree, one commit each, smallest first. The proof is the same as for the chart-like types: every source of the type that the suite and the fixture pass to `MermaidDiagram.Parse` (recorded by running the suite), plus edge cases, lowered at widths 8, 20, 30, 40, 60, 80, 160 and 240 by both paths, comparing every public `Scene` property and a 4×8 raster, before the legacy parser was deleted.

### Requirement
`requirementDiagram` goes source → `MermaidDocument` → `RequirementLowering` → `GraphLayout` → `Scene`. `Mermaid/Legacy/RequirementParser.cs` is deleted.
- **Tree:** `RequirementDiagram` (keyword, `TryFindDefinition(name)`). Children in source order: `RequirementDirection` (value), `RequirementDefinition` (`RequirementKind`: the six requirement kinds or `element`; name span without quotes, `IsQuoted`, `:::class` span, `IsClosed`; the span runs from the keyword to `}`), whose children are `RequirementField`s (`RequirementFieldKind` id, text, risk, verifymethod, type or docref; key span and value span with quotes kept), `RequirementRelationship` (`RequirementRelation` contains, copies, derives, satisfies, verifies, refines or traces; source and target spans follow the arrow, `IsReversed` for `<-`) and `RequirementStyle` (`classDef`/`class`/`cssClass`/`style`; the span is the statement).
- **Diagnostics:** `InvalidAttribute` (no colon, a key that does not belong to the kind, a repeated key), `InvalidValue` (a risk or verifymethod outside Mermaid's values), `UnexpectedToken` (an unknown block keyword, a statement that is not a relationship), `InvalidIdentifier` (an empty name or a bad class), `DuplicateIdentifier`, `InvalidDirection`, `InvalidEdge` (no dash, an unknown relation, an empty end), `UnclosedBlock` (at the keyword of a definition the source never closes). A rejected definition header skips its body, so it reports once. Lowering: `InvalidLabelText`, `InvalidStyle`, `InvalidEdge` (an unknown name), `TooManyNodes` (64), `TooManyEdges` (128), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 55 sources (19 recorded, 36 edge cases) × 8 widths are identical. Newly accepted, as in Mermaid: keywords, field keys and the risk and verifymethod values in any case (the label keeps the key as written and the canonical kind name), and `name:::class` on a definition, which applies the class (the old parser kept `:::class` as part of the name). `docref` and `docRef` in one definition are now a repeated key. Everything in the tree renders.

### Mindmap
`mindmap` goes source → `MermaidDocument` → `MindmapLowering` → `GraphLayout` (left to right) → `Scene`. `Mermaid/Legacy/MindmapParser.cs` is deleted.
- **Tree:** `MindmapDiagram` (keyword, `TryFindNode(id)`), whose one child is the root `MindmapNode`. A node holds the id span (empty for bare text), the label span inside the delimiters (quotes kept), `MindmapNodeShape` (default, square, rounded, circle, bang, cloud, hexagon, and `[[ ]]` as subroutine) and the indent (each tab counts 4, as before). Its children are its decorations, `MindmapIcon` (value and glyph-name spans of `::icon(…)`) and `MindmapClass` (`:::names` on its own line or after a label), then the more indented nodes below it; its span runs to its last descendant. The indentation stack is a pooled side table.
- **Diagnostics:** `InvalidIdentifier` (an id that is not an identifier; a shape with neither an id nor a label; `:::` with no names), `UnterminatedShape`, `DuplicateIdentifier`, `UnexpectedToken` (another `::` line, a decoration before the root), `InvalidItem` (a second root; the lines after it still nest under the first). Lowering: `InvalidLabelText` (as before, also brackets and braces in a label), `NotRendered` (error) for bang and cloud shapes, an icon the glyph table does not know and every class, `TooManyNodes` (64), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 45 sources (9 recorded, 36 edge cases) × 8 widths are identical. Bang, cloud and `:::class` were rejected before as well, without a reason; they are in the tree now. `FlowchartSyntaxTests.Pipeline_DispatchesOnTheHeader` uses `unknownDiagram` as its example of a header no parser claims.

### Kanban
`kanban` goes source → `MermaidDocument` → `KanbanLowering` → `CellCanvas` → `Scene`. `Mermaid/Legacy/KanbanParser.cs` is deleted.
- **Tree:** `KanbanDiagram` (keyword, `TryFindItem(id)`). Its children are `KanbanColumn`s (items at the first item's indentation; the span runs to the last card), whose children are `KanbanCard`s (items at the first card's indentation). Both hold the id span (written before `[`, or the whole text of a bare item that is an identifier), the label span, `HasBrackets` and the indent (tabs to the next multiple of 4). An `@{ … }` block becomes one `KanbanMetadata` child per entry (`KanbanMetadataKind` assigned, ticket, priority or unknown; key span and value span without single quotes; commas inside quotes do not split).
- **Diagnostics:** `InvalidItem` (less indented than the columns, or a card at another indentation than the first card), `UnterminatedShape`, `InvalidIdentifier`, `DuplicateIdentifier`, `InvalidAttributes` (no closing brace, no colon, a repeated key), `UnterminatedString`. Lowering: `InvalidLabelText` (empty or invalid labels and values), `InvalidValue` (a priority other than Very High, High, Low or Very Low), `UnsupportedAttribute` (error) for an unknown key, `NotRendered` (error) for metadata on a column, `TooManyNodes` (64 items), `EmptyDiagram`, `LayoutFailed` (narrower than 12 columns, or a canvas over the cell limits).
- **Behaviour:** 47 sources (8 recorded, 39 edge cases) × 8 widths are identical. Unknown keys and column metadata were rejected before as well, without a reason; they are in the tree now. Generated ids stay `$kanban<n>` (1-based among all items), so scene shape ids are unchanged.

### Architecture
`architecture-beta` goes source → `MermaidDocument` → `ArchitectureLowering` → `GraphLayout` (compound when there are groups) → `Scene`. `Mermaid/Legacy/ArchitectureParser.cs` is deleted.
- **Tree:** `ArchitectureDiagram` (keyword, `TryFindItem(id)`). `ArchitectureGroup`, `ArchitectureService` and `ArchitectureJunction` hold the id, icon (inside the parentheses: a built-in name or an iconify name such as `logos:aws-s3`), title (inside the brackets) and `in` parent spans; an item declared `in` a group is that group's child, and the group's span runs to its last member. `ArchitectureEdge` (a child of the diagram) holds both ids, both `ArchitecturePort`s (L, R, T, B), both arrow heads, the operator span and the `{group}` modifier on either end.
- **Parsing:** the `in` group must be declared earlier, as before. Edges are resolved in lowering, so an edge may now name a service declared after it (newly rendered).
- **Diagnostics:** `InvalidIdentifier` (a bad id, or an `in` that names no earlier group), `DuplicateIdentifier`, `UnterminatedShape` (no `)` or `]`), `UnexpectedToken` (an icon or title on a junction, text after the declaration, any other statement), `InvalidEdge` (not `id:P -- P:id`, a bad port, an empty id). Lowering: `InvalidLabelText`, `NotRendered` (error) for an icon outside cloud, server, database, disk and internet and for `{group}` edges, `InvalidEdge` (an unknown id, or a group as an end), `NestingTooDeep` (8), `TooManyNodes` (64), `TooManyEdges` (128), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 66 sources (26 recorded, 40 edge cases) × 8 widths are identical, apart from the forward-reference case above. Iconify icons and `{group}` edges were rejected before as well, without a reason.

### C4
`C4Context`, `C4Container`, `C4Component`, `C4Dynamic` and `C4Deployment` go source → `MermaidDocument` → `C4Lowering` → `GraphLayout` (compound when there are boundaries) → caption → `Scene`. `Mermaid/Legacy/C4Parser.cs` is deleted.
- **Tree:** `C4Diagram` (keyword, `C4DiagramKind`, `TryFindElement(alias)`). Children in source order: `Title`; `C4Element` (`C4ElementKind`: Person, System, Container and Component with their Db, Queue and `_Ext` forms; alias span without quotes); `C4Boundary` (`C4BoundaryKind`: Boundary, Enterprise, System and Container boundaries, Deployment_Node, Node, Node_L, Node_R; `IsClosed`; the span runs to `}`), whose children are its arguments and then the statements inside its braces; `C4Relationship` (`C4RelationKind`: Rel, BiRel, Rel_Back, the four directions with both spellings; `HasIndex` for RelIndex); `C4Style` (`C4StyleKind`: UpdateElementStyle, UpdateRelStyle, UpdateBoundaryStyle, UpdateLayoutConfig, AddElementTag, AddRelTag, AddBoundaryTag). Each call's arguments are `C4Argument` children (commas inside quotes do not split): positional, or `$name=value` with name and value spans.
- **Diagnostics:** `InvalidArguments` (245: fewer arguments than the macro needs, or more than 12), `UnterminatedString`, `InvalidIdentifier` (an alias that is not an identifier), `DuplicateIdentifier`, `UnexpectedToken` (an unknown macro, a line that is not a call, a boundary without `{`, a `{` after anything else; it still opens a block so the `}` matches), `UnmatchedEnd`, `UnclosedBlock` (at the macro of each boundary left open). Lowering: `InvalidLabelText` (arguments are literal, so only control characters and labels over 512), `NotRendered` (error) for arguments past the drawn ones (sprite, tags, link), named arguments, every style macro other than UpdateElementStyle and its keys other than bgColor, fontColor and borderColor, `InvalidIdentifier` (UpdateElementStyle of an unknown alias), `InvalidStyle`, `InvalidEdge` (a relationship to an unknown alias), `NestingTooDeep` (8 boundaries), `TooManyNodes` (64), `TooManyEdges` (128), `EmptyDiagram`, `LayoutFailed`.
- **Behaviour:** 75 sources (16 recorded, 59 edge cases) × 8 widths are identical, with two deliberate exceptions. Relationships are resolved in lowering, so one may name an element declared after it (newly rendered). A named argument after a relationship's label, such as `$tags="v1"`, is now `NotRendered`; the old parser drew it as the technology (`[$tags=v1]`). UpdateRelStyle, UpdateLayoutConfig and the tag macros were rejected before as well, without a reason.

### Git
`gitGraph` goes source → `MermaidDocument` → `GitLowering` (replays the commands) → `CellCanvas` → `Scene`. `Mermaid/Legacy/GitParser.cs` is deleted.
- **Tree:** `GitDiagram` (keyword, orientation span and `GitOrientation`: LR, RL, TB, BT; the trailing `:` is optional). Children in source order: `GitCommit` (id, tag, `GitCommitType`), `GitBranch` (name, `order`), `GitCheckout` (`checkout` or `switch`, name), `GitMerge` (branch, id, tag, type), `GitCherryPick` (id, `parent`, tag) and `GitOptions` (the old `options` … `end` block). A value is one word, or a double-quoted string whose span excludes the quotes; lowering decodes quoted values only, as before.
- **Parsing** checks only syntax. Which branch is current, its head, and whether a merge or cherry-pick is possible depend on the order of commands, so lowering replays them.
- **Diagnostics:** `InvalidDirection`, `UnexpectedToken` (an unknown command, text after a checkout), `InvalidArguments` (a branch command without a name, a cherry-pick without `id`), `InvalidAttribute` (no colon, an unterminated or missing value, a repeated key, a key the command does not take: `order` only on branch, `parent` only on cherry-pick), `InvalidValue` (a type other than NORMAL, REVERSE or HIGHLIGHT; an order that is not digits), `UnclosedBlock` (options without end). Lowering: `InvalidLabelText` (an empty value, a line break, control characters), `DuplicateIdentifier` (a commit id or branch name used twice), `InvalidIdentifier` (an unknown branch or commit), `InvalidOperation` (246: merging the current branch, an empty branch or nothing new; cherry-picking from the current branch or onto an empty one; a merge commit without `parent`, or a `parent` that is not one of its parents), `NotRendered` (error) for `options`, `TooManyNodes` (16 branches, 64 commits), `EmptyDiagram`, `LayoutFailed` (narrower than 16 columns, or too many commits for the width).
- **Behaviour:** 74 sources (18 recorded, 56 edge cases) × 8 widths are identical. `options` was rejected before as well, without a reason.

### Block
`block-beta` and `block` go source → `MermaidDocument` → `BlockLowering` (replays the mentions, then measures the column grid) → `CellCanvas` → `Scene`. `Mermaid/Legacy/BlockParser.cs` is deleted, and so is `SyntaxReader.ReadNode` (`Parsing/SyntaxReader.Nodes.cs`), whose last caller it was. The folder and namespace are `Blocks`: `SequenceBranch.Block` would share the name `Block` (naming rule 5).
- **Tree:** `BlockDiagram` (keyword, `TryFindBlock(id)`). Children in source order: `BlockColumns` (count), `BlockComposite` (`block:id:span` or anonymous `block`; the span runs to `end`; children are the statements inside), `BlockNode`, `BlockSpace` (width), `BlockEdge` and `BlockStyle`. A `BlockNode` is one mention of a node: id, `BlockShape` (the fourteen flowchart delimiters, or none) with the label span inside them, the block arrow (`BlockArrowDirection` and label span of `id<["label"]>(dir)`) and its width (`:n`); its children are `BlockProperty` (`@{ key: value }`) and `BlockClass` (`:::name`). A `BlockEdge` (`--> `, `-- "label" -->`, `-->|label|`) holds both ids and the label span; the target's own mention follows it, as in the old parser, which read the target twice.
- **Lowering** replays the mentions: a node is placed in the block where it is first mentioned (as an item or as an edge target), and later mentions update its label, shape and width.
- **Diagnostics:** `InvalidIdentifier`, `ReservedIdentifier`, `DuplicateIdentifier` (a composite reusing an id), `UnexpectedToken` (a shape on a composite's id), `InvalidValue` (columns, spans and widths outside 1–64), `UnterminatedShape`, `LabelTooLong`, `InvalidShapeLabel` (unquoted brackets in a label), `InvalidAttributes`, `InvalidDirection` (an unknown arrow direction), `InvalidEdge` (no `-->`, no target, `space` as a target), `InvalidEdgeLabel` (two labels, an unclosed pipe), `UnmatchedEnd`, `UnclosedBlock`. A rejected composite header still owns its `end`. Lowering: `InvalidLabelText`, `UnknownShape` and `UnsupportedAttribute` (error) for `@{}` shape names and keys, `LabelTooLong`, `InvalidStyle`, `TooManyClasses` (8 per node), `TooManyNodes` (64 nodes, 64 spaces), `TooManyEdges` (128), `NestingTooDeep` (8), `EmptyDiagram`, `LayoutFailed` (cells narrower than 5 columns, a span wider than its grid, a canvas over the cell limits, an edge that cannot be routed).
- **Behaviour:** 75 sources (14 recorded, 61 edge cases) × 8 widths are identical. Newly accepted: Mermaid's `x` and `y` arrow directions (both ways, horizontal and vertical). A target's `:::class`es are now counted once; the old parser added them twice because it read the target twice, which only mattered for the limit of 8.

### Legacy retirement
With block, `Mermaid/Legacy/` is empty: the folder, the `Diagramma.Mermaid.Legacy` namespace and its global using are gone (the tests never had one), and so is `SyntaxReader.ReadNode`.
- **Dispatch:** `SceneParser.TryCreateScene` no longer has a per-type switch. After stripping front matter and metadata it asks `MermaidPipeline.Default.Find` for the parser, parses with one thread-static `MermaidParserContext`, and lowers through the parser's `ISceneLowering`, an internal interface each built-in parser implements explicitly in one line. The 22 per-type `TryCreateScene` wrappers and their thread-static contexts are deleted; `FlowchartLowering.TryRender` (a test helper) calls `Lower` directly.
- **Routing check:** every header in the recorded corpus, plus each type keyword with the suffixes `""`, ` x`, `-v2`, `-beta`, `X`, `:`, ` TD`, `;` and a tab, was routed by the old prefix switch and by the pipeline. They pick the same parser whenever either parse succeeds; they differ only for headers both reject (`pieX`, `stateDiagram:`, `graph-v2`, unknown types, which the old switch sent to the flowchart parser).
- **`SceneParser` is internal.** Nothing public needed it: `MermaidDiagram.Parse` is the scene entry point and `MermaidParserContext` the tree entry point. Its `Parse` and `ParseFlowchart` helpers remain for the tests.

## Diagram-type folders (2026-11-27)
All 22 diagram types moved from `Mermaid/<Type>/` to `Mermaid/Diagrams/<Type>/`, namespace `Diagramma.Mermaid.Diagrams.<Type>`, each with its singular Mermaid name. The sections above that describe `Classes`, `Entities`, `Radars`, `Cartesians` and `Blocks` give the old names, which are now `Class`, `Entity`, `Radar`, `Cartesian` and `Block`. Nesting them under `Diagrams` removed the member clashes that forced the plurals. `Class` keeps a documented CA1716 suppression (see STRUCTURE.md, naming rule 6). The tests moved to `tests/Diagramma.Tests/Mermaid/Diagrams/<Type>/` the same way. There are no code changes beyond namespaces.

## Preamble in the document (2026-11-27, audit batch 1)
Front matter, directives and accessibility statements are now part of `MermaidDocument` on both paths. `docs/internal/ast-audit.md` (Part 2, batch 1) is the spec.
- **Kinds:** a shared block at `0x0010`: `FrontMatter`, `FrontMatterEntry`, `Directive`, `AccessibleTitle`, `AccessibleDescription` and `Title`. They share one side-table row (`PreambleData`: key, value, raw value, flags). Every value is a `SourceSpan` over `Source`.
- **Handles (public, `Diagramma.Mermaid.Syntax`):**
  - `MermaidFrontMatter` (span over both fences): `ContentSpan`, `Entries`, `TryGetEntry(key)`, and `Title`/`TitleSpan`/`HasTitle`, `DisplayModeSpan`/`HasDisplayMode`, and `ConfigSpan`/`HasConfig`.
  - `MermaidFrontMatterEntry`: `KeySpan`/`Key`, `ValueSpan`/`Value` (quotes excluded, or the raw indented YAML), `RawValueSpan`, `IsQuoted` and `IsBlock`.
  - `MermaidDirective`: `NameSpan`/`Name`, `Kind` (`MermaidDirectiveKind { Unknown, Init, Wrap }`, where `init` and `initialize` are both `Init`), `ArgumentsSpan`/`Arguments` (the raw JSON-like text, trimmed) and `HasArguments`.
  - `MermaidAccessibleTitle` (`TextSpan`) and `MermaidAccessibleDescription` (`TextSpan` and `IsMultiline`; the brace form's span is the trimmed inside of the braces).
  - `MermaidTitle` matches the shared `Title` (new in sequence and requirement) and all nine per-type title kinds, which are kept.
  - `MermaidDocument.TryGetFrontMatter` and `TryGetTitle` (the last body title, else the front matter's `title:`).
- **Placement:** front matter and anything before the header are children of the root, before the diagram. Statements in the body are children of the diagram. A host that took the root's first child as the diagram should look for the diagram kind instead.
- **Front matter subset:** top-level `key: value` lines, `#` comment lines, and indented lines that continue the key above as one raw block (`config:`, lists and `|` scalars). A trailing ` # comment` on an unquoted value is dropped. No YAML library is used. Diagnostics: `InvalidFrontMatter` for a line that is none of these, an indented first line, an empty key or a repeated key, and `UnclosedFrontMatter`.
- **Directives:** `%%{name[:] arguments}%%`, which may span lines, before the header or anywhere a statement can start. Diagnostics: `InvalidDirective` (no `}%%`, no name) and `UnexpectedToken` (text after `}%%`).
- **Accessibility:** `accTitle\s*:`, `accDescr\s*:` and `accDescr\s*{ … }`. Each value runs to the end of the line, or to the first `}`. Diagnostics: `UnclosedDescription`, and `UnexpectedToken` for text after the `}`.
- **Parsing (`Parsing/Preamble.cs`):** `Preamble.Parse` reads the preamble in place right after `Reset`, on `MermaidParserContext.Parse` (both overloads) and `SceneParser.Parse`/`ParseFlowchart`, and records `MermaidDocument.BodyStart`. `MermaidPipeline.Find` uses `Preamble.HeaderStart`, so `---` is no longer taken as the header. Every type parser starts at `BodyStart`. `SourceLines` takes the document and hands body lines to `Preamble.TryStatement`. So do the five hand-written line loops (flowchart at each statement start, and sequence, state, class and ER per line). Class bodies, class and state note blocks, and ER bodies are excluded, so a member named `accTitle` stays a member.
- **`#` comments:** whole lines starting with `#` are skipped in sequence, state, journey, timeline and requirement (`SourceLines(hashComments: true)`, or each loop's `Shared` check). An inline `#` is still text, because `#` also starts entity codes.
- **Scene path:** `SceneParser.FrontMatter` and `SceneParser.Metadata` are deleted. These were the string copies that stripped the preamble, and they rejected every front-matter key but `title` as well as any `%%{`. `TryCreateScene` parses the original source once and reads the caption (front matter `title`, decoded as before), the last `accTitle` and the last `accDescr` from the tree. Brace descriptions keep the old joining: non-blank lines, trimmed, joined with `\n`. The old limits are now lowering diagnostics on the document: front matter over 64 non-blank lines (closing fence included) or text over 4096 characters gives `MetadataTooLong`, and control characters or an invalid caption give `InvalidLabelText`. The tree path no longer fails for them. The lowerings draw a sequence or requirement `title` as a caption. Sequence lowering and git lowering skip the shared rows instead of reporting `NotRendered` or reading the wrong side table.
- **Behaviour:** every existing test source gives the same scene. Newly accepted, as in Mermaid:
  - front-matter keys other than `title` (`config`, `displayMode` and unknown keys), kept in the tree; pixel layout reads `config`'s theme
  - `%%{init}`, `%%{initialize}`, `%%{wrap}` and other directives
  - spaces before `accTitle`/`accDescr`'s `:` or `{`
  - accessibility statements inside state composites, C4 boundaries and requirement bodies
  - sequence and requirement `title`
  - `#` comment lines in the five types above

  Visible changes for sources that were accepted before: a front-matter title written `title: x # note` now shows `x`, because YAML drops the comment. Before, the comment was part of the caption.
- **Deferred:** `%%` comments as `Comment` rows (the audit makes them optional behind a parse option, and none exists yet).

## Shared style statements (2026-11-27, audit batch 2)
`classDef`, `class`/`cssClass`, `style`, `:::name`, `linkStyle` and `click` share one parser, `Parsing/StyleStatements.cs`, and one set of kinds, which continue the shared `0x0010` block: `StyleClassDefinition`, `StyleClassAssignment`, `StyleStatement`, `StyleClassReference`, `StyleDeclaration`, `LinkStyle`, `LinkStyleTarget` and `Click`.
- **Handles (public, `Diagramma.Mermaid.Syntax`):**
  - `MermaidClassDef`: `Names` (a `MermaidNameList`, a struct enumerator of trimmed comma-separated spans), `IsDefault`, `ValueSpan` and `Declarations`.
  - `MermaidClassAssignment`: `Targets`, `Classes` and `IsCssClass`. A quoted `cssClass` target list excludes the quotes.
  - `MermaidStyle`: `Targets`, `ValueSpan` and `Declarations`.
  - `MermaidStyleDeclaration`: `Property`, `Value` and `IsImportant` (a trailing `!important` is removed from the value). Items are split at commas outside parentheses, so `rgb(1, 2, 3)` stays one value.
  - `MermaidClassRef`: `Name` and `Owner`, the styled element. The row's parent is the statement it was written in.
  - `MermaidLinkStyle`: one `MermaidLinkStyleTarget` child per target (`IsDefault`, or `Index`), `Interpolate`/`HasInterpolate`, then the declarations.
  - `MermaidClick`: `Target`, `TryGetTarget`, `Action` (`ClickAction.Link` or `Callback`), `Value` (the URL or the function name), `ArgumentsSpan`/`HasArguments`, `Tooltip`/`HasTooltip`, and `Window` (`LinkTarget { None, Unknown, Self, Blank, Parent, Top }`, with the written spelling in `WindowSpan`). Class diagrams' `link id "url"` and `callback id "fn"` are clicks too.
- **Moved onto them:**
  - Flowchart, state, class and ER styles and `:::`.
  - Flowchart `linkStyle` and `click`, and class `click`/`link`/`callback`.
  - Requirement and block styles, and block `:::`.
  - Quadrant `classDef` and point styles. Point styles become `StyleDeclaration` children, and a point's `:::class` also gets a `StyleClassReference` child.
  - Treemap `classDef`.
  - Gantt `click`, which was a `GanttSetting` span. `GanttSettingKind.Click` is no longer stored.
- **Removed kinds and handles:** `FlowchartClassRef`, `FlowchartStyle`, `FlowchartLinkStyle`, `FlowchartClick`, `StateStyle`, `StateClassRef`, `ClassStyle`, `ClassClassRef`, `ClassInteraction`, `EntityStyle`, `EntityClassRef`, `QuadrantClassDef`, `QuadrantStyle`, `TreemapClassDef`, `RequirementStyle`, `BlockClass` and `BlockStyle`, with their `*StyleKind`, `FlowchartClickKind` and `ClassInteractionKind` enums. Each was at the end of its type's block, so no other kind changed number.
- **Lowering** still reads the statement text through `StyleRegistry`, so every existing styled source draws the same scene.
- **New in the grammar:** state `click` (kept in the tree, `NotRendered` info) and block `linkStyle` (`NotRendered` warning, drawn without it).
- **Diagnostics:**
  - A declaration without a property (`classDef a nope`) is an `InvalidStyle` warning on the tree. The scene path already rejected these.
  - Requirement and block style statements without a value are now `InvalidStyle` at parse time rather than in lowering.
  - A malformed class `click`, `link` or `callback` (an unquoted URL, an unclosed call) is now `InvalidClick`. Before, only the id was checked and the statement rendered with an info. This is the one visible change for previously accepted input, and Mermaid rejects these too.
- **Deferred:** requirement definitions, treemap items and quadrant points still keep their `:::class` as a data span (a quadrant point also gets a row). C4 `UpdateElementStyle` and its relatives are macro calls and stay C4 rows.

## API pass: text and limits (2026-11-28, audit batch 3a)
`docs/internal/ast-audit.md` (Part 3 items 1–3, Leaks 1, 2, 4 and 5, and "Public versus internal") is the spec.
- **Span and text pairs:** every text value on a handle is `XSpan` (a `SourceSpan`) plus `X` (a `ReadOnlySpan<char>` over `Source`, raw and undecoded). 74 text accessors were added where only a span existed, and spans were added to `CartesianCategory.Text`, `GanttReference.Id`, `JourneyActor.Name`, `SequenceParticipant.Label` and `TimelineEvent.Text`. The span properties that had no `Span` suffix were renamed: every diagram's `Keyword` is now `KeywordSpan` plus `Keyword`, and the edge, message, transition and relation `Operator` is now `OperatorSpan` plus `Operator`. Numbers and flags keep `XSpan` plus a typed `X` (`PieSlice.Value` is a `double`).
- **Delimiters (`TextForm`):** spans exclude delimiters everywhere, and a `TextForm` flags value (`Plain`, `Quoted`, `SingleQuoted`, `Backtick`, `Markdown`) says which were written. Markdown strings (`"`text`"`) are `Quoted | Markdown` and their span excludes the backticks too.
  - Flowchart: `FlowchartLabelForm` is gone (now internal storage). `FlowchartNode`/`FlowchartEdge` have `HasLabel` and `LabelForm` (a `TextForm`).
  - Entity `NameSpan` (node and declaration), requirement field `ValueSpan`, mindmap `LabelSpan` and every timeline text now exclude the quotes (before, they kept them), with `NameForm`, `ValueForm`, `LabelForm` or `TextForm` beside them.
  - `IsQuoted` became a form: `EntityNode.NameForm`, `RequirementDefinition.NameForm`, `SankeyNode.NameForm` and `MermaidFrontMatterEntry.ValueForm` (which tells single from double quotes).
  - Storage is unchanged: the handles compute the inner span from the stored one, so lowering reads exactly what it read before.
- **`MermaidText` (public, `Diagramma.Mermaid`):** `Decode(text)` (entity codes `#35;`/`#quot;`/HTML entities, and the three `<br>` spellings to `\n`), `Decode(text, IBufferWriter<char>)` (no allocation for text without `&`, `#` or `<`), `Unquote(text, out TextForm)` and `TryGetIcon(text, out prefix, out name, out rest)` for `fa:`, `fab:`, `fak:`, `fal:`, `far:` and `fas:`. It never maps icons to glyphs: `SyntaxReader.Decode` (lowering) still trims, unquotes and maps a leading `fa:fa-` through `Icons`, then calls `MermaidText.Decode`, so labels draw as before. It keeps the `Mermaid` prefix because a bare `Text` would clash with the `Diagramma.Text` namespace (naming rule 5).
- **Limits moved to lowering (3xx):** the parsers no longer reject long or large values; lowering reports new renderer-limit codes and fails the scene as before.
  - `IdentifierTooLong` (314): flowchart and block ids and `:::` class names over 512.
  - `TextTooLong` (315): flowchart node and edge labels (including `@{ label }`) and block labels over 512, measured without quotes.
  - `ValueOutOfRange` (316): block `columns`, `:n` spans and `space:n` over 64; radar `ticks` outside 1–16; packet bits over 4095.
  - `TooManyArguments` (317): C4 macro calls with more than 12 arguments.

  Sanity guards stay in the parser: block columns and spans must be at least 1, radar `ticks` must be an integer, and a packet `+count` cannot overflow. The 3xx block in `DiagnosticCode` is documented as Diagramma renderer limits that a host drawing the tree itself can ignore. `InvalidRange` and `InvalidArguments` no longer mention 4095 or 12.
- **Headers:** `CanParse` matches whole words for every type. Architecture, block, C4, git, kanban, mindmap and requirement used `StartsWith`, so `blockquote` or `C4Other` was claimed and then failed inside the type's parser; now no parser claims them and the document gets `ExpectedHeader`. Git also splits at `:` (`gitGraph:` and `gitGraph LR:`).
- **`MermaidDiagram.Render(MermaidDocument document, int width = 80)`:** lowers a document from `MermaidParserContext` without parsing again, adding the caption and accessibility metadata as `MermaidDiagram.Parse` does. The document remembers its parser (`MermaidDocument.Parser`, internal). Renderer limits are added to the document's diagnostics.
- **`IDiagramParser`:** `Parse` is now an internal interface member (each built-in parser implements it explicitly). The interface, `MermaidPipeline` and the overloads that take a parser are internal too: nobody outside could implement one.
- **Block `Width`:** renamed `Columns` on `BlockNode`, `BlockComposite` and `BlockSpace`, with `ColumnsSpan` for the written `:n`.
- **Behaviour:** every existing source draws the same scene. Changes: sources over a limit now parse without errors (the scene still fails, with a 3xx code instead of `LabelTooLong`, `InvalidIdentifier`, `InvalidValue`, `InvalidRange` or `InvalidArguments`); label limits count the text without quotes, so the boundary moves by up to two characters; `InvalidEdgeLabel` is no longer reported for an inline edge label over the limit; headers that only started with a type name now get `ExpectedHeader`.
- **Tests:** 18 parse allocation tests now use `Allocations.Measure`. (Resolved later: gantt really allocated 624 B after each garbage collection, in `Enum.TryParse`; see `CollectionAllocationTests`.) Gantt's runs in the non-parallel `SerialAllocations` collection (added in 3b): under the full parallel run, 32 measured gantt parses sometimes saw 624 bytes, apparently from `DateTime.TryParseExact` while other threads collect. Main showed no failures in 8 runs with its old single-parse test, so the gantt steady state still needs a look.

## API pass: handle shape (2026-11-28, audit batch 3b)
`docs/internal/ast-audit.md` (Part 3 items 4 and 6–12, and "Public versus internal") is the spec. The conventions are naming rules 10–15 in `STRUCTURE.md`.
- **Renames (naming rule 1):** the shared handles in `Diagramma.Mermaid.Syntax` lose the `Mermaid` prefix: `FrontMatter`, `FrontMatterEntry`, `Directive`, `DirectiveKind`, `AccessibleTitle`, `AccessibleDescription`, `Title`, `StyleClassDefinition`, `StyleClassAssignment`, `StyleClassReference`, `StyleDeclaration`, `LinkStyle`, `LinkStyleTarget`, `Click` and `NameList`. `MermaidStyle` becomes `StyleStatement`, because a bare `Style` clashes with WPF's `Style` (rule 4). Their files are now `Syntax/PreambleSyntax.cs` and `Syntax/StyleSyntax.cs`. `MermaidText` keeps its prefix (rule 5: `Diagramma.Text`). Other renames: `RequirementRelation` → `RequirementRelationKind`, `GitDiagram.Orientation` → `Direction`, `StateRegion.Composite`, `KanbanCard.Column`, `SequenceBranch.Block`, `TimelineEvent.Period` and `EntityField.Entity` → `Owner`, `StateNode.TryGetContainer(out SyntaxNode)` → `TryGetComposite(out StateComposite)` plus `TryGetRegion`, and `SyntaxNode.Children` (a property) → `Children()`.
- **`DiagramDirection`:** one shared enum `{ TopToBottom, BottomToTop, LeftToRight, RightToLeft }` replaces `FlowchartDirection`, `ClassLayoutDirection`, `EntityLayoutDirection`, `StateLayoutDirection` and `GitOrientation`. `TB` and `TD` are both `TopToBottom`; `DirectionSpan` keeps the spelling. `RequirementDirection.Direction` is new.
- **Optional values:** `GitBranch.HasOrder`/`Order` → `int? Order`. New `HasX` beside spans that were empty when absent: `ClassDeclaration.HasGenerics`, `ClassRelation.HasFromCardinality`/`HasToCardinality`, `EntityField.HasComment`, `GanttTask.HasId`, `GitCommit.HasId`, `JourneyTask.HasActors`, `QuadrantPoint.HasClass`, `RequirementDefinition.HasClass`, `TreemapItem.HasClass`, `C4Argument.HasName`, block `HasLabel`/`HasColumns`.
- **Typed children:** `SyntaxNode.Children<T>()` returns a `SyntaxChildren<T>` struct enumerator (0 bytes). Named enumerators: `ClassDeclaration.Members`/`Annotations`, `EntityDeclaration.Fields`, `CartesianSeries.Values`, `RadarCurve.Values`, `TimelinePeriod.Events`, `TimelineSection.Periods`, `KanbanColumn.Cards`, `JourneySection.Tasks` and `GanttSection.Tasks`.
- **Block nodes:** the first mention of an id is a `SyntaxKind.BlockNode` row and later mentions are the new `SyntaxKind.BlockMention` (appended to the block kinds, so no other kind changed number). `BlockNode` (unique per id: `Id`, `FirstMention`) and `BlockMention` (every mention: label, shape, columns, arrow, `IsFirst`, `TryGetTarget`). Lowering treats both kinds as before.
- **Remaining quoted spans:** block labels, class labels, C4 arguments, and cartesian categories and series names now exclude their quotes, with a `TextForm` beside them (rule 8, missed in 3a). Journey titles and sections keep quotes, because Mermaid treats them as plain text.
- **Internal:** the 22 `*Parser` classes (`FlowchartParser` and the rest) are internal. `MermaidPipeline` is internal as well: a context knows every type.
- **Doc comments:** `GenerateDocumentationFile` is on, so CS1591 (and the other doc warnings) are errors. Every public member under `Mermaid/` is documented; one-line enums are now one documented member per line. Rendering, Text, Sixel and Layout are excluded in `.editorconfig` (about 250 members) until a later pass documents them.
- **Behaviour:** every scene is unchanged. Only the public API changed (names, the spans above, and the new block kind).
- **Deferred:** `Unknown` members for flowchart shapes, `@{}` keys and ER word cardinalities go with their grammar batches (4 and 6), which first produce them. Rendering, Text, Sixel and Layout doc comments are not written yet.

## Image output and high-resolution rasterizer (2026-11-29)
Everything is BCL only: `System.IO.Compression.ZLibStream` for deflate, nothing else. There is no general image codec; each encoder writes only what Diagramma's rasters need.

### Rasterizer modes
`Scene.Rasterize(in RasterOptions, RgbaRaster)` picks the mode explicitly:
- **`RasterMode.Cells`:** the existing cell rasterizer, unchanged. `Rasterize(int, int, Raster)` is untouched and stays byte-identical. The RGBA overload runs it into a scratch `Raster` and expands the palette (index 0 is the background, `-1` the foreground).
- **`RasterMode.HighResolution`:** real pixel geometry in `PixelPainter`, drawn through the geometry layer (`Scene.Draw` into `PixelSink`; see "Geometry layer and SVG" below). Strokes are round-capped capsules with distance-based coverage at fractional positions. Dotted strokes dash along their length, and the pattern continues across a polyline's vertices. Fills are even-odd polygons with four sub-scanlines per row and exact horizontal span coverage. Shapes get real outlines: rounded rectangles and stadiums with arc corners, ellipses for circles (double circles get an inset ring), diamonds, cylinders with a front rim, the `Polygons` hexagon, parallelogram and trapezoid vertices, fork and join bars, and the actor figure. Sectors, areas, `ScenePath`s (radar and sankey), cartesian bars, lines and points, and arrow heads (filled triangles, hollow for ▷◁▽△) are drawn the same way. Cell centers land on pixel centers (the cell rasterizer's `X`/`Y` plus half a pixel), so axis-aligned lines stay crisp. The draw order is the cell rasterizer's.
- **Options:** `CellWidth`/`CellHeight` (pixels per cell, default 10×20), integer `Scale` 1–8, `LineWidth` (default 1.25 px before scale; `SceneStyle.StrokeWidth` multiplies it), `Foreground` (default ink, 0xd4d4d4) and `Background` (-1 for transparent, or an opaque RGB).

### Output target: RGBA plus a quantizer
High resolution renders into straight-alpha RGBA bytes (`RgbaRaster`), not into the indexed `Raster` with palette ramps as fullscreen's `SixelPlot` does. Ramps work for fullscreen because a chart has one ink over one background. Diagram scenes have many inks over many fills: pie slices touch each other, strokes cross styled shapes, and labels sit on fills. Their edge colors blend arbitrary pairs, so a ramp per pair would not fit in 256 entries, and the background would have to be known up front. With RGBA, blending is exact and local, kitty takes the bytes as they are (`f=32`), and PNG writes them as color type 6. Sixel and indexed PNG go through `ColorQuantizer`:
- **Exact first:** a 1024-slot open-addressing table of distinct colors. A flat diagram (and the cell mode's expansion) has far fewer than 255, so that sixel output is lossless.
- **Fallback:** a popularity palette over a 4-bit-per-channel histogram (4096 bins, averaged), with each occupied bin mapped to its nearest palette color (weighted RGB distance).
- **Alpha:** sixel pixels are only transparent or opaque. With a matte (`RasterOptions.Background`, else `RasterOptions.Matte`, the terminal background under a transparent image), partial alpha is composited onto it. Without one, alpha below 128 is transparent. Pass a background for the best sixel edges.
- All scratch, including the returned `Raster`, is owned by the quantizer and reused.

### Labels
`RasterLabels` keeps host-drawn text as the default:
- **`Reserve`** (default): label cells are cleared to the background, as the cell rasterizer does, so terminal text reads over the image.
- **`Overlay`:** geometry under labels is kept, for a host that draws text above the image (kitty with a negative `z`). In cell mode it behaves like `Reserve`, because the cell rasterizer always clears.
- **`Bake`:** labels are drawn into the pixels, in either mode, so a PNG is self-contained. Each label's cells are first filled with the label's `Fill` (else the background), the way a terminal paints a text cell's background, and then the glyphs are drawn in the label's `Color` (else the foreground).
- **The font (`OutlineFont`):** Liberation Sans and Liberation Mono 2.1.5 regular outlines (SIL OFL 1.1) for Latin, Greek, Cyrillic and common symbols, about 630 glyphs each, embedded as `OutlineFont.bin` (118 KB) and written by `tools/GenerateOutlineFont.cs`. Glyphs are flattened per draw and filled with exact area coverage (`PixelPainter.FillEdges`), unhinted, on a whole-pixel baseline, with 0 B. Cell labels use the monospace face, one cluster centered in its cells at `min(0.8 × cell height, cell width / 0.6)`; pixel labels use the sans face. Bold and italic are synthesized; underline and strikethrough are drawn. ● ◉ ○ • ■ □ draw as shapes, and a letter with combining marks uses its composed glyph. Limits: no kerning, and a cluster the font lacks (CJK, emoji) draws a hollow box.

### Encoders (`Diagramma.Imaging`)
- **PNG (`PngEncoder`):** signature, IHDR (8-bit, color type 3, 6, or 2 for an opaque raster, no interlace), PLTE (indexed only; `-1` entries become `PngOptions.Foreground`), tRNS (one byte that makes index 0 transparent, omitted when `PngOptions.Background` is set), IDAT and IEND. CRC-32 uses hand-rolled slicing-by-8 tables. `PngFilter.Adaptive` (the default) takes Up for a row of colors identical to the one above and None for one where at least half the bytes are those of the pixel before; for the rest it picks None, Sub or Up by the smallest sum of absolute signed residuals, vectorized with `Vector<T>`. Average and Paeth are not tried, because scoring them per byte cost about ten times the deflate time. Indexed rows and stored output stay unfiltered. `PngCompression.Optimal`, `Fastest` and `SmallestSize` go through `ZLibStream` at level 4 (6 when indexed), 1 and 9 (each write from the compressor becomes an IDAT chunk), which allocates the compressor's state per image. `PngCompression.Stored` writes one IDAT holding a zlib stream of stored deflate blocks (header `78 01`, blocks of at most 65,535 bytes, running Adler-32) and allocates nothing into a reused `ByteBuffer`.
- **Kitty (`KittyEncoder`):** `a=T` transmit-and-display with `f=32` (RGBA) or `f=24` (RGB, alpha dropped), `s`/`v` pixel size, optional `o=z` (zlib through `ZLibStream`; allocates), `i` image id, `p` placement id, `c`/`r` size in cells, `z` z-index (negative puts text above the image), `C=1` to keep the cursor, and `q=2` unless `Responses` is set. Base64 goes in chunks of exactly 4096 characters (3072 raw bytes) with `m=1`, and the last chunk has `m=0`. Continuation chunks carry only `m` and `q`, and a single chunk has no `m`. `Transmit` sends `a=t` (store under a required image id, show nothing), and `Place` sends `a=p` with the id and the placement fields, so a host can show, move or resize a stored image without resending pixels. Placing an existing placement id again moves it. `Delete` writes `a=d,d=I` (or `d=i` to keep the data) by image id and optional placement id. Not implemented: frame editing (`a=f`), animation, tile-based incremental updates, shared memory and file transmission.
- **iTerm2 (`ITerm2Encoder`):** `ESC ] 1337 ; File=inline=1;size=<bytes>;width=<cells|auto>;height=<cells|auto>;preserveAspectRatio=<0|1> : <base64> ESC \` around PNG bytes, with the base64 in one continuous run. Width and height are `ITerm2Size` values: `auto`, cells, pixels (`Npx`) or percent (`N%`). A positive `PartLength` switches to the multipart form: `MultipartFile=` with the same arguments, `FilePart=` sequences of at most that many base64 characters, then `FileEnd`. No `name` argument.
- **Sixel:** the cell path is unchanged (`SixelRenderer.WriteSixel(Raster)`). `SixelRenderer.WriteSixel(output, RgbaRaster, ColorQuantizer, matte)` quantizes and encodes high-resolution output.
- **`ImageRenderer`:** one instance per output owns the cell raster, the RGBA raster, the quantizer and the PNG buffer. `Render(scene, ImageOptions, IBufferWriter<char>)` writes sixel, kitty or iTerm2, and `Render(…, IBufferWriter<byte>)` writes PNG or SVG. Cell-mode sixel (without baked labels) is the existing path byte for byte. Cell-mode PNG is indexed (color type 3); high-resolution PNG is RGBA unless `IndexedPng` quantizes it. Kitty and iTerm2 default `c`/`r` (or `width`/`height`) to the scene's size in cells, so the image covers exactly the cells the host's labels use.

### Allocations
`ImagingAllocationTests` measure 0 B in steady state with the shared `Allocations.Measure` for high-resolution rasterizing with baked labels into a reused `RgbaRaster`, and for `ImageRenderer` into reused writers: sixel (quantized), kitty (uncompressed), iTerm2 (stored PNG), stored RGBA PNG, stored indexed PNG and cell-mode PNG. The scenes are flowchart, a 200-node flowchart, pie, xychart, radar, sankey and sequence. Compressed PNG and kitty `o=z` allocate a `ZLibStream` and its native deflate state per image. `bench/imaging.md` has the timings.

## Geometry layer and SVG (2026-11-29)
Every backend that draws a `Scene` as real geometry plugs in at one place: `Scene.Draw<TSink>(in RasterOptions, ref TSink)` and the `IGeometrySink` interface (`Diagramma.Rendering`). The high-resolution rasterizer and SVG are its two sinks. The layer is internal: opening it to a host's canvas needs line joins, caps and shadows in its public shape first. The cell rasterizer stays separate, because it snaps to cells rather than drawing geometry.

### The walk
`Scene.Draw` walks the scene once and decides all real geometry: rounded rectangles and stadiums, ellipses and double circles, diamonds, cylinders (flattened into two half ellipses, plus a front-rim arc), the `Polygons` shapes, fork and join bars, the actor figure, sectors, areas, `ScenePath`s, cartesian bars, lines and points, the stroke extensions into shape borders, arrowheads, and label cells. It keeps the cell rasterizer's paint order (paths, areas, sectors, shape fills, the cartesian chart, strokes, shape outlines, arrowheads, labels) and puts cell centers on pixel centers. `RasterOptions` supplies the cell size, scale, line width, colors and label mode; `Mode` is ignored.

### Commands
Coordinates are `float` pixels with y down, already scaled, so pixel layout (see "Pixel layout" below) can emit the same commands without cells. Colors are `RgbaColor` (RGB and alpha); strokes are `GeometryStroke` (ink, width, dotted, with `DashLength = max(2, 3w)` and `GapLength = max(2, 2.5w)` measured along the center line).
- `BeginFrame(GeometryFrame)` and `EndFrame()`: size, background, and whether transparent clears will follow.
- Fills: `FillRectangle` (exact coverage at fractional edges), `FillPolygon` (even-odd), `FillEllipse`, `FillRoundedRectangle` (radius 0 for square corners), `FillSector` (center plus arc; a sweep of τ is the whole ellipse).
- Strokes: `StrokeLine` (round caps; a dash pattern starts at the first point), `StrokePolyline` (open or closed; the pattern continues across vertices), `StrokeEllipse`, `StrokeRoundedRectangle`, `StrokeArc`.
- Labels: `ClearRectangle` (erase whole pixels to the background, for `RasterLabels.Reserve`) and `DrawText` (`GeometryText`: the label's cell rectangle, columns, text, resolved color, fill and `TextDecoration`). Under `Reserve`, every label is cleared before any text is drawn.

Curves are commands rather than points, so SVG keeps true ellipses and arcs while the rasterizer flattens them exactly as before. Point spans are `scoped` and valid only during the call. The walk is generic with `allows ref struct`, so a struct sink gets direct calls and the ref-struct `PixelSink` can hold spans; nothing in it allocates (paths over 512 points rent from `ArrayPool`).

### The rasterizer as a sink
`PixelSink` wraps `PixelPainter`. It flattens ellipses, rounded rectangles, sectors and arcs with the same `PixelPainter.Arc` calls and the same 512-point scratch (whose length decides the step count) that the inline code used, and draws `DrawText` only when baking. `HighResolutionHashTests` pins a SHA-256 of the pixels for every fixture diagram and the 200-node flowchart under four option sets (reserved, overlay with an opaque background, baked at scale 2, wide cells with a 2.5 px line); the hashes were recorded before the split and still match, so the output is pixel-identical. `RgbaColor.Alpha` scales coverage in `PixelPainter.Blend` (a multiply by exactly 1 for opaque ink, so it changes no pixel).

### SVG (`SvgEncoder`, `SvgWriter`)
- **Output:** UTF-8 straight into an `IBufferWriter<byte>` (`SvgEncoder.Encode`), or a string (`EncodeToString`, `ImageRenderer.RenderSvg`). `ImageRenderer.WriteSvg` and `WritePng` write into the host's writer. No XML declaration, no BOM, one element per line.
- **Numbers:** `float.TryFormat` into UTF-8 with `"F2"` and the invariant culture, trailing zeros trimmed, so at most two decimals; non-finite values and magnitudes under 0.005 write `0`.
- **Document:** `<svg>` with `width`, `height` and `viewBox` in pixels, an optional background `<rect>`, one geometry `<g>` with `fill-rule="evenodd"` and round caps and joins (the rasterizer's capsule strokes), then one label `<g>`.
- **Runs (`SvgRuns`):** fill, stroke, dashes, font and anchor are written where they change. A part's `<g>` says its first element's colors, width, font and anchor; one more `<g>` opens inside it for a run of elements with another paint, decided as they come; an element says only what differs. Geometry between labels stays inside the open label `<g>`. A text in a link says all itself, since a page may style its links. `filter` does not inherit and is written per element.
- **Shapes:** `<rect>` (with `rx` for rounded corners), `<circle>`/`<ellipse>`, `<polygon>`, `<polyline>`, `<line>`, and `<path>` with an `A` arc for sectors and open arcs. Fill and stroke colors are `#rrggbb`; `fill-opacity`/`stroke-opacity` appear only for translucent ink.
- **Dashes:** `stroke-dasharray="dash−w gap+w"`. Round caps add half the width at each end of a dash, so this makes the visible ink match the rasterizer's dash and gap lengths.
- **Arrowheads** are the walk's polygons, not `<marker>`s, so they match the pixels exactly.
- **Labels:** `<text>` at the rasterizer's label cell (x at the left edge, y at the row's middle with `dominant-baseline="central"`), `textLength` set to columns × cell width so the text spans exactly its cells, in a configurable font family (`SvgOptions.FontFamily`, default `ui-monospace, Consolas, monospace`) at `min(0.8 × cell height, cell width / 0.6)`. The label's color (else the foreground), a `<rect>` behind it for its fill, `font-weight="bold"`, `font-style="italic"` and `text-decoration` follow its style. Text is XML-escaped (`& < > " '`); characters XML 1.0 forbids and lone surrogates become U+FFFD. `xml:space="preserve"` is written only on labels with leading, trailing or repeated spaces.
- **Label modes:** all three write `<text>`, since the viewer draws the text. `Reserve` also clears the label cells as the rasterizer does: a background-colored `<rect>` over the geometry when the background is opaque, or, when it is transparent, a `<mask>` over the geometry group with a black hole per label (SVG cannot erase pixels). `Overlay` and `Bake` clear nothing.
- **Allocations:** `ImagingAllocationTests.Svg_IntoReusedBuffer_AllocatesNothing` measures 0 B for every sample scene (reserved, overlay, opaque background, and through `ImageRenderer`). `SvgEncoderTests` parse every fixture's SVG with `XmlReader` (DTD processing prohibited) under each label mode and check the root attributes, compare coordinates against a recording sink, and cover escaping, dashes, colors, label styles and the reserve mask.
- **Not done:** no `<marker>`s, gradients, CSS classes, `<title>`/`<desc>` from accessibility metadata, links from `click` statements, or font embedding. Text width depends on the viewer's font, which `textLength` corrects.

## Pixel layout (2026-11-30, flowchart pilot)
Image outputs can be laid out in pixels instead of on the terminal's cell grid. `MermaidDiagram.Arrange(source or document, PixelLayoutOptions)` returns a `PixelScene`; `ImageRenderer` (sixel, kitty, iTerm2, PNG, SVG), `SvgEncoder` and `PixelScene.Draw` take it wherever they take a `Scene`. `PixelLayoutOptions.Mode` is the choice: `LayoutMode.Pixels` (default) or `Cells`. It lives on the arranging step, not on `ImageOptions`, because pixel layout reads the AST, which an `ImageRenderer` never sees. `MermaidDiagram.Parse`/`Render` and everything a text terminal uses are unchanged.

**Cells:** under `LayoutMode.Cells` every type gets a `PixelScene` that wraps its cell `Scene` (`PixelScene.Cells`), drawn byte for byte as before. A flowchart that exceeds a limit returns null with a diagnostic; it does not fall back.

### Text metrics
`LabelFont` (`Diagramma.Text`) measures without font files: Arial's advances in 1/1000 em for U+0000–U+00FF (every printable entry checked against Windows' `arial.ttf`), the embedded font's advances for other one-cell grapheme clusters it has and 556 for the rest, 1000 for two-cell ones, 0 for combining ones; or 0.6 em per cell for `Monospace`. Default 16 px, line height 1.5 em. `Family` is the CSS list with the same advances (Arial, Helvetica, Liberation Sans), which SVG writes on each label. Measuring allocates nothing. **Limits:** no kerning, and bold is the regular width × 1.1.

### The layout (`Diagramma.Layout.Pixels.LayeredGraph`)
It knows boxes, nested clusters and edges with optional label boxes, and nothing of Mermaid. The pipeline is dagre's, with simpler algorithms:
1. **Levels.** Each cluster is its own level, laid out first and placed in its parent as one box, so members cannot leave it. An edge that crosses a border gets a port on it: at the end of the ranks if it runs forward, at the start if it was reversed. Direction is decided at the level where both ends meet, parents first. A cluster's own `direction` applies only when no edge crosses its border (Mermaid's rule).
2. **Cycle removal:** depth-first in source order; edges back into the open path are turned around.
3. **Ranks:** longest path, then boxes with more edges below than above move down to their children. Boxes take odd ranks; the even ones between hold bends and labels, so every edge has a place for its label (dagre's doubled ranks and halved spacing).
4. **Bends:** one per rank passed. The edge label is a bend with a size, so labels cannot overlap boxes or each other.
5. **Ordering:** depth-first start, up to 24 barycenter sweeps with neighbor swaps, best kept. Crossings are counted with a Fenwick tree and include where edges attach on a cluster's border.
6. **Sides:** edges sharing a side spread over its middle, at most 20 px apart, in the order of their other ends.
7. **Coordinates:** 40 rounds in which each layer moves as near as it can to the weighted mean of its neighbors. Keeping order and separation makes that an isotonic regression, solved exactly by pooling adjacent violators. Then one-to-one runs (and long edges) are straightened together: pushing runs apart only rightward and only leftward gives two valid placements, and their average is valid too. Runs that cross have no common order; then this step is skipped for the level.
8. **Routes:** straight out to an approach point, through both edges of every row passed, and straight in.

`PixelEdges` clips routes to the true outline (`PixelShapes.Outline`), smooths them with d3's `curveBasis` (B-spline as Bézier), and puts the arrowhead's tip on the outline. Everything is computed in (cross, rank) coordinates and turned at the end, so the four directions share one path.

### Drawing
`PixelScene` is a retained list of drawing commands in pixels at scale 1. `Draw` scales them, multiplies stroke widths by `LineWidth`, and resolves two symbolic colors: the foreground, and the backdrop behind text (the background; on a transparent image the box is erased instead, after the geometry and before the text). `RasterOptions.Labels`, `Mode` and the cell size do not apply to a pixel layout: rasters are always anti-aliased with labels baked, since there are no label cells for host text. The geometry layer gained `StrokeBezier` and `DrawLabel` (`GeometryLabel`: anchored at start, middle or end; vertical middle). The rasterizer draws `DrawLabel` with the embedded sans outlines (`OutlineFont`), stretched to exactly the measured width.

### Flowchart
All shapes of the cell lowering, sized so the whole label rectangle lies inside the outline; labels wrap at `WrapWidth`. Nested subgraphs with titles; solid, dotted and thick lines; heads or none; labels; parallel edges, loops, edges to subgraphs; `classDef`, `class`, `:::` and `style` (fill, stroke, width, color, decoration); the front matter title. `NotRendered` is reported for `linkStyle`, `click`, unknown `@{}` properties, and an edge between a subgraph and its own content. `MaxNodes`, `MaxEdges`, `MaxVertices` and `MaxDepth` replace the cell path's limits. The shared style registry still allows 32 classes and 64 styled ids.

### State, class, entity, requirement and mindmap
These lowerings already produce `GraphLayout` nodes, edges and notes, so one class, `PixelGraph`, lays all five out in pixels: the lowering's row walk and limits are shared (`Read`, then `Finish`), and only the last step differs (`Layout` for cells, `Arrange` for pixels). `PixelEdges` draws the markers (arrow, hollow triangle, filled and hollow diamond, four crow's feet); the line stops where a marker begins. A class has its attributes and operations (lines with parentheses) in separate compartments, an entity has type, name and the rest in columns. Class multiplicities are drawn at their ends instead of inside the label, and the class written first is ranked first, as in Mermaid. Notes are boxes joined by a dashed line; a left note ranks before its state and a right note after it. Concurrent regions are dashed. A requirement is one compartment under its kind and name. A mindmap is a tree from left to right, not Mermaid's radial layout, and its icons are left out (reported as `NotRendered`, info) because the embedded font lacks them. **Limits:** still the cell path's (512 nodes, 16 notes and so on); lollipop and two-way relations and floating notes are still rejected; a multiplicity can cover another edge's line.

### Sequence
`SequencePixelLowering` walks the tree once into items (messages, notes, block starts, dividers and ends). Columns: each lifeline is as far left as the boxes, message texts and notes to its left allow. Rows: a cursor runs down the items. Lifelines and group sides leave gaps where they would run through text, notes or bars, so no text needs a box behind it. It draws what the cell path rejects: `rect`, `box` (hex, `rgb()`, `rgba()` and named colors; a leading name is a color, as in Mermaid), `create`, `destroy`, and cross, async and bidirectional arrows. Participants are repeated at the bottom. **Limits:** `MaxNodes` participants, `MaxEdges` items, `MaxDepth` blocks. **Not done:** `hsl()` colors (a warning), numbers in circles (the number is a text prefix), participant links, and a note over a bar on a transparent image also erases what else is behind it.

### Charts
Pie, xychart, quadrant, radar, gantt, timeline, journey, sankey, treemap and packet each have a `<Type>Lowering.Pixels.cs` with one `Draw` that gets the same checked data as the cell drawing, under the same limits; `<Type>Lowering.Read` takes a `PixelChart` or draws cells. `PixelChart` holds the text until the end (sinks take text after all geometry), the title, legends, black-or-white contrast, quiet grid lines (the foreground, mostly transparent) and round ticks. Sizes are in multiples of the font size. `FillSector` is a scene command, so pies stay arcs in SVG.
- **Gantt:** the label goes in its bar, else beside it. Ticks are at round times; weekly ticks are Mondays.
- **xychart:** bars of several series stand side by side (Mermaid draws them over each other). Axis titles are horizontal, because labels cannot be rotated. Category labels that do not fit are thinned out.
- **Quadrant:** a point's label moves above or a line away when another label is in its place; with many close points they can still collide.
- **Sankey:** a node takes at least its label's height. **Treemap:** a leaf shows its label only if it fits. **Packet:** a label its field has no room for goes to a legend.
- **Not done:** gantt's today marker, excluded-day shading and tick interval setting; Mermaid's themes and colors.

### Kanban, git, block, architecture and C4
Every type has a pixel layout now, so `PixelScene.Cells` is only set under `LayoutMode.Cells`. Kanban, git, block and architecture have a `<Type>Lowering.Pixels.cs` on `PixelChart`; C4 uses `PixelGraph`.
- **Git:** a lane per branch. Links turn only at commits, and text is beside its commit, so they never meet. Vertical graphs have the text in a column of its own, as `git log --graph` has.
- **Block:** the column grid, measured from the inside out; circles and diamonds keep their proportions, other shapes fill their cells. Block arrows are drawn as thick arrows.
- **Architecture:** siblings go on a grid where an edge's ports say on which side of its source its target is. A group is laid out on its own and is one unit among its siblings. Icons are drawn.
- **`PixelRouter`** routes block and architecture edges at right angles around boxes: a shortest path over the lines beside every box, where bends, running along an earlier route, and crossing a group that holds neither end cost extra. Two edges can still share a stretch, and a walled-in edge is a straight line.
- **Not done:** edges to architecture groups (`{group}`), C4 sprites, tags and layout settings (rejected, as in cells); kanban columns do not wrap to more rows.

### Flowchart grammar (audit batch 4)
Links of any length with any heads (`FlowchartEdge.FromEnd`, `ToEnd`, `Length`; `FlowchartEdgeStroke.Invisible` for `~~~`), `&` groups, edge ids with properties, `flowchart-elk`, a header without a direction, the directions `<`, `>`, `^` and `v`, subgraph titles with spaces, `>text]`, ids with `.`, `/` and `$`, and every v11 shape name. Every Mermaid 13 shape has its own `FlowchartNodeShape` member; names Mermaid itself draws as another shape (`note`, `composite`, `icon` and `bpmn-*` as rectangles, `state` rounded) read as that shape, and the written name stays in its property. Cells draw the newer shapes as the nearest classic one. Labels: HTML tags and markdown's `*` and `_` marks are removed (runs are not styled), `<` and `>` are text, and pixels leave icon names out. Cells draw circle and cross heads as arrows, ignore lengths, and leave `~~~` out. Mindmap ids are any text, and timeline periods need no events.

### Grammar, part two (from audit batches 5 and 6)
- **Labels (every type):** `SyntaxReader.Decode` removes the HTML tags browsers know and markdown's marks, before entities are decoded. Other angle brackets are text. `ValidDiagramLabel` rejects only control characters and labels over 512.
- **Entity:** word and numeric cardinalities, `to` and `optionally to`, `.-` and `-.`. A line counts as a relationship only with a cardinality on both sides of the connector, so entities may be called `one` or `many`.
- **Git:** `msg:` and a string without a key (`GitCommit.Message`, shown when the commit has no id), and several tags (the first is `Tag`, the others `GitTag` rows).
- **Sequence:** participant settings with `type` and `alias` (`SequenceParticipantKind`; pixels draw each kind, cells a box), names with spaces and punctuation, `wrap:`/`nowrap:` (dropped), `par_over` (as `par`), and participant menus (skipped with a `NotRendered` info; not in the tree).
- **Gantt:** `GanttFormats` reads any day.js `dateFormat` of dates and times of day and any d3 `axisFormat`. Axis dates use the current culture's names and separators; source dates are read invariantly.

### Grammar, part three (audit batches 5 to 7)
- **Scope:** what was left of sequence, state, class, ER, architecture and gantt, and all of batch 7. The list is in `docs/internal/ast-audit.md`; the grammars are Mermaid's at `6374e52`.
- **`Setting`:** one shared row for statements that are kept and not drawn (state `scale`, C4 `direction`, kanban icons, sequence menus), as a name and a value. Architecture's `align` is also a `Setting`, and pixel layout does place by it.
- **Differences from Mermaid:** a treemap number may be grouped with `_` as well as `,` (Mermaid reads `1_000` as 1). Block's `a x--x b` is a two-way edge (Mermaid's lexer makes `x` a block). An unclosed radar curve or kanban `@{` ends at the next statement.
- **Also in the grammars, missed by the audit:** `title` in treemap and architecture, comma-separated radar options, kanban `label` metadata and `Medium` priority.

### Rendering gaps (audit R1 and R2, pixel layout)
- **Rule:** pixel layout draws what it can of a diagram and reports the rest as an info or a warning. Cell layout still rejects such a diagram, so its hosts show the source as before.
- **CSS:** properties and values there is no way to draw (`rx`, `fill:none`, `stroke-dasharray` on a node) are skipped without a diagnostic; stroke widths are rounded and kept in 1 to 8. Cell layout still rejects them.
- **Drawn now:** class two-way relations, lollipops (a name without a box unless something else describes the class) and floating notes; quadrant point styles and classes; gantt `includes`, `inclusiveEndDates`, `weekend`, `weekday`, `tickInterval`, `topAxis` and compact mode; architecture `{group}` edges, and a question mark for an icon of a pack; C4 named arguments, `UpdateRelStyle` and `UpdateBoundaryStyle`; mindmap clouds and bangs; block's flowchart shapes and `>flag]`; flowchart `linkStyle`.
- **Left out with an info:** C4 sprites, tags, links and layout macros; kanban metadata that is not drawn; mindmap classes and icons without a glyph; git `options`; gantt's `click` and today marker, which would make a drawing depend on when it is made; `linkStyle`'s curve and properties other than stroke, width, dashes and label color.
- **Weeks** of gantt ticks start on Monday unless `weekday` says otherwise (Mermaid's default is Sunday).
- **Memory pressure:** `ArrayPool` drops its arrays at every collection when the machine's memory is about 81% full, so drawing allocates them again then. The tests move that threshold (`System.GC.HighMemoryPercent`), or they would fail on a full machine.

### Themes (audit R6, pixel layout)
- **`DiagramTheme`:** colors by role. `default`, `dark`, `forest`, `neutral` and `base` are calculated as Mermaid's `themes/theme-*.js` at `6374e52` calculate them, with khroma's color arithmetic rewritten in `ThemeVariables`.
- **Source:** `theme` and `themeVariables` of `%%{init}%%` (lenient JSON) and front matter `config` (nested YAML or a flow mapping). Directives win over front matter, later ones over earlier ones.
- **Host:** `PixelLayoutOptions.Theme` sets a theme and ignores the source's; `DefaultTheme` gives way to it. With `DiagramTheme.Terminal` drawings are in the host's colors as before.
- **Background:** a themed drawing paints its own, whatever `RasterOptions.Background` is: its lines and text are only readable on it. Mermaid leaves it to the page.
- **Roles:** `PixelScene.Foreground` becomes the theme's line color for geometry and its text color for labels, so only fills, borders and palettes are set where things are drawn.
- **Differences:** text on palette colors is black or white, whichever reads, instead of Mermaid's label variables; radar uses the xychart palette (Mermaid's scale is nearly black in `dark`); edge label boxes take the color behind them; sankey keeps Tableau's colors, as in Mermaid. Variables of one diagram type (`quadrant1Fill`, `personBkg`, `fillType0`, …), fonts, `themeCSS` and `look` are not read. `neo` and `redux` themes are drawn as `default` or `dark`, with a warning. Cell layout has no themes.

### One chart engine (`Diagramma.Charts`)
- **Why:** TextMate draws Mermaid's charts and fullscreen draws its own, with two sets of axes, scales, bars and lines to maintain. Both become front ends of one engine here. It is internal in the first release: what apps draw with it is Mermaid. Mermaid's xychart is the first: its lowering builds a `ChartModel`, and nothing of its drawing is its own any more.
- **Parts:** `ChartModel` (series, axes, stacking, thresholds, bands, annotations), `ChartData` (arrays, or a `TimeSeries`), `ChartView` (the drawing, and where everything in it is). `PixelScene.Chart` is the view of a Mermaid chart; a host points at it through `DescribeAt` and `MarkAt`.
- **From fullscreen** (`Charts/` at 2026-11-30, read only): the kinds and their meaning, quartiles and whiskers (`ChartStatistics`), seconds since year 1 UTC as time coordinates, a bounded history with a window where the newest timestamp replaces its sample (`TimeSeries`, `LiveChartAdapter`), thresholds, bands, annotations, crosshair and selection. Rewritten rather than copied: fullscreen draws pixels of a palette raster, and this records geometry that every output draws.
- **Different from fullscreen:** kinds are per series, so a column and line chart needs no kind of its own; `Horizontal` and `Stacking` apply to a whole chart instead of being kinds; axis ends are rounded to ticks; dates and times are in the current culture and the axis's zone; a histogram's number of ranges does not depend on the image; a box plot stands upright unless it is turned; negative values are values in a `TimeSeries`, not gaps.
- **Hovering:** `HitTest` (pixels), `HitTestCell` (terminal cells), `NearestAt` (every series at an X) and `ToData`, all allocating nothing. `ChartOptions.Crosshair` and `Highlight` draw what is hovered; `ChartView.Mark` moves them afterwards.
- **Live charts:** see below. Series with more than four points per pixel are thinned to the first, lowest, highest and last of each column. A `TimeSeries` may be added to from any thread.

### Round charts
- **On the engine:** `Pie` (with a hole), `Gauge`, `RadialBars` and `Radar`. Mermaid's pie and radar build a `ChartModel`; the fixture's pie is byte-identical to before and its radar differs by 0.01 px of rounding.
- **From fullscreen:** lanes from the edge inward over 80% of the radius, loads of 0 to 100 by default, a mark for values beyond the axis, and a share of the largest value so totals stay finite. Different: a gauge is colored whole, by the model's bands or green, yellow and red at 60 and 85 percent (fullscreen paints a gradient along the arc); gauges can show negative ranges; a radar with fewer than three spokes is empty instead of an error, since a live chart may start that way.

### The other charts
- **Kinds:** waterfall, heatmap, Marimekko and Kagi, from fullscreen's `ChartGrid` and `ChartMarket` (the Kagi algorithm is copied, except that the first point has the color of the line it starts; the others are rewritten). Different: a heatmap mixes its colors instead of having five, and a Marimekko or Kagi chart may have a time axis.
- **Content:** `ChartModel.Content` is a hierarchy (`TreeContent`: treemap, flame graph, icicle), flows (`FlowContent`: sankey), a schedule (`ScheduleContent`: gantt) or a quadrant. Mermaid's treemap, sankey, gantt and quadrant build these; all 22 fixtures are byte-identical to before. At a size of their own they are drawn as before, and at a size that is set they fit it.
- **From fullscreen's flame graph and gantt:** frames of one name in one place are merged, siblings are in order of name, colors follow from names, focus and search; progress and scrolling by task. Different: hierarchies are by index with parents first, so there are no ids to resolve and no cycles; task times have no zone.
- **Hovering:** these charts keep the shapes they drew, and the innermost one under the pointer is found.

### Graphs from data
- **`GraphContent`:** nodes and edges without a source text, as fullscreen's flowchart (on `LayeredGraph`, like Mermaid's) or network. Both draw with `PixelShapes` and `PixelEdges`.
- **From fullscreen's `ChartDiagram`:** the shapes and what `Auto` is in each style, parallel edges and loops that stay distinct, and the network's method: a circle, then rounds of pull, push and springs, then moving overlaps apart. The forces are rewritten for pixels (the push falls by distance, a step is capped by a falling heat), so its pictures differ. Nodes are placed in their order instead of by id; edges are by index, so there are no ids to resolve; up to 500 nodes (fullscreen: 256), or 2000 in layers; layered edges need not be directed.
- **At a set size** the text gets smaller down to 6 pixels, and below that the drawing shrinks and has no text.
- **Found on the way:** several loops on one node lay on each other, in Mermaid's flowcharts too; `LayeredGraph` now puts each around the ones before it. One loop is as before.
- **Time:** placing 500 nodes takes 0.12 s, or 0.24 s at a set size, on the development machine.

### Live charts
- **`ChartView.Update`** arranges a chart again in the buffers of the one before, and keeps its `Scene`. Texts and tick labels of the last drawing are used again. Charts with axes (line, area, bars, step, scatter, stem, error bars, histogram, waterfall) allocate only labels they did not have; box plots, round charts, heatmaps, Marimekko, Kagi and content still allocate while they are laid out. An update that fails leaves the chart empty until one succeeds.
- **`ChartView.Mark`** moves the crosshair and highlight. They are commands of their own, drawn at the place among the others where arranging would have put them, so the image is the same byte for byte. Works on Mermaid's charts too. A highlight of content is now under the text instead of over it.
- **Snapshots:** a view keeps what hovering needs of the model, so hovering between a change of the model and the update cannot mix the two. Neither call is safe while another thread draws the view.
- **Time**, two series of 240 points at 600 × 240 on the development machine: arranging 228 µs and 55 KB, updating 51 µs and next to nothing, moving marks 0.2 µs (24 µs on a 500-node network). Drawing and encoding sixel takes 2.1 ms after any of them and allocates nothing: the whole image is drawn each time.
- **Checked** against the commit before: 12,240 charts of every kind, stacking, scale and size, with marks, have identical SVG.

### Pointing at diagrams
- **`PixelScene.Parts`:** every pixel lowering names what it draws (nodes, groups, edges, notes; an edge knows what it joins) and where, in drawing order. `HitTest` and `HitTestCell` find the last one at a point, or the nearest line within reach; `PartBounds` is for tooltips and scrolling. Not from a source: Mermaid leaves this to the browser.
- **`MarkPart`** outlines a part, and puts a halo on a line, without arranging. Marks are under the text and the boxes behind edge labels.
- **`MarkAt` and `DescribeAt`** do the same for diagrams and charts, so a host needs no case for either. Pointing and marking allocate nothing; describing allocates the text.
- **Left out:** cell scenes have no parts. Parts have ids but no source spans, since most lowerings work on rows that do not keep them. Parts of a class or entity (its members) are not parts of their own. Multiplicities and arrowheads are not areas. The `$` ids that lowerings make up are not told.

### Partial redraw
- **`FrameRenderer`** keeps one image on a terminal up to date. It compares the drawing commands with those of the last frame, draws again only the cells they touch (`PixelPainter.Clip`, with the same pixels as drawing everything), compares the pixels of those, and sends as sixel only the cells that changed. Kitty and iTerm2 get the whole image when any pixel changed; their own ways of editing an image are not used.
- **A moved point** of a long line or outline only touches what is between its neighbors.
- **Colors:** an image of at most 255 colors is exact, and so are its pieces. One with more has a palette that is kept: a color always becomes the same one, so pieces do not show where they meet, and new colors get entries while there are any. A piece with too many colors for an exact image sends all of it once more.
- **Transparent images** have only those cells erased (ECH) that lose pixels, since sixel paints nothing there and has no way to delete; an image whose place is not known to be its own is erased whole. Attributes are reset first, or a background the host has set would be left behind. Half of the cells or more are sent as the whole image.
- **Not covered:** scrolling the terminal, other output over the image (`Invalidate`), a smaller image in place of a larger one, and terminals whose cells are not the size in the options. Not tried on real terminals: the tests have a small one of their own.
- **Faster painting**, for everything: long lines and outlines are looked through in parts of 16 segments, and wholly covered runs over one color are blended once. The pixels are the same (7,344 charts compared), but for outlines that cross a row more than 256 times, as a noisy area chart of thousands of points does: the rest used to be left out, and no longer is. A 1600 x 800 area chart takes about half as long.
- **Time** on the development machine, against the whole image: at 600 x 240 1.6 ms and 33 KB, a crosshair that moves 0.5 ms and 3.6 KB, one value 1.2 ms and 2.3 KB, all of it scrolling 1.7 ms and 28 KB; at 1600 x 800 14 ms and 159 KB, 2.6 ms and 8 KB, 4.8 ms and 7 KB, 14 ms and 146 KB; hovering a flowchart 1.9 ms and 53 KB, 0.4 ms and 9 KB. (Characters, and including the update.)

### Parity types, part one
- **Tree view, ishikawa, venn and cynefin**, from Mermaid's grammars at `6374e52` (`treeView.langium`, `ishikawa.jison`, `venn.jison`, `cynefin.langium`). The drawing of cynefin is our own; venn follows Mermaid 13.0.0's layout; tree view and ishikawa follow Mermaid's renderers since part two.
- **Pixels only:** these have no `ISceneLowering`, so `MermaidDiagram.Parse` and cell mode return null for them and hosts show the source.
- **Tree view:** `title` is a title only before the nodes. A tree may be written with box drawing characters. Below a root `/`, as Mermaid has it, folders (names that end in `/`) are bold, descriptions are italic and start in one column, and `highlight` fills the row; `icon(file)` and `icon(folder)` are drawn, and others, from packs, are not. `showIcons` and the other settings are not read.
- **Ishikawa:** laid out as Mermaid's renderer does, with the first causes nearest the effect and bones on bones. Rows are as high as the highest text of any cause and pairs are as far apart as their widest label, so no texts meet (in Mermaid's drawing they can); causes have colors, unless there is a theme. A bone can run through a text of another row.
- **Venn:** circles have areas to scale and stand where the solver of Mermaid 13.0.0 (venn.js, with its fixed seed) puts them, and labels and text nodes where its layout does. Sizes default as venn.js has them: 10, and 10/n² for n sets. An indented `text` with names in front of it is read as the one with names, where Mermaid fails. `fill`, `stroke`, `color`, `stroke-width`, `fill-opacity` and `opacity` are drawn.
- **Cynefin:** the way to act in each domain is written under its name. A transition of a domain to itself is not drawn (warning). Transitions between opposite domains go around the circle, and several of them may share a side of it.

### Parity types, part two
- **Railroad and Wardley**, from Mermaid's grammars, parsers and renderers at `6374e52`, read in a local checkout. The layout rules are theirs (rewritten); the sizes and colors are ours. All 58 examples of the six new types in Mermaid's docs are drawn.
- **Railroad:** the four syntaxes have one tree: a rule has alternatives of elements, and an element has how often it comes, so `a?`, `[a]` and `optional(a)` are the same. Postfixes that follow each other are combined (`a+?` is none or more), where Mermaid nests loops. A loop says how often when a grammar does (`1*8`), which Mermaid's does not. An empty terminal is shown as ε. ABNF's semicolon ends a rule, and between rules starts a comment. Nesting beyond 128 is refused.
- **Wardley:** everything is where it says on a map of 900 x 600 or its `size`. Visibility is written over its axis and link labels are level and on the line, since our text does not turn. Whole numbers are coordinates too. A label that would leave the map goes to the other side. Links and evolutions of what is not there are left out, as in Mermaid, but with a warning. Accelerators read their coordinates as `[visibility, evolution]`, as Mermaid does. Custom colors (`themeVariables.wardley`) and the grid are not read.
- **Cynefin** now has the practice of each domain under how one acts in it, as Mermaid's has.

### Parity types, part three
- **Swimlanes and use case**, from Mermaid's parsers, renderers and docs at `6374e52`, read in a local checkout. The layouts are ours. All 37 examples in Mermaid's docs draw.
- **Swimlanes** are flowcharts with another layout. Top-level subgraphs are lanes, as long as each other and touching; what is in no lane has a strip without a frame. Ranks go along the lanes (longest path, cycles broken), and ranks that nothing uses are closed up. Edges are orthogonal and go around boxes, with their ends spread over a side; beyond 160 boxes they are straight. An edge to or from a subgraph is not drawn (warning).
- **Use case:** on the layered graph layout. A relation has its two ends as elements of the tree; what an element is (actor, use case, object, JSON) is known once the whole diagram is read. JSON is a table of paths and values, and a key that comes twice has its last value in its first place. Relations that UML does not have (`include` from an actor) are errors. An actor's icon from a pack is drawn as a dashed placeholder. Not read: the `usecase` config and its theme variables.
- A relation with a mark only at its start (`A <-- B`) is told from the other end: "B → A".

### Deferred
CJK and emoji in baked text (a host-supplied font), network simplex ranks, Brandes–Köpf, orthogonal routing, and pooling of the layout's own allocations. Connected components share ranks instead of being packed. An edge entering a cluster can pass under its title, which has a box behind it. An edge to or from a subgraph itself attaches at the middle of its side whatever ports are there, so it can cross its members' edges needlessly (seen with the "clusters" sample in LR and RL).
