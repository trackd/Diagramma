# Terminal output review (ASCII / Unicode), 2026-12-20

This answers the release-plan item "Review of the ASCII / Unicode path". It compares
Diagramma's cell path (`MermaidDiagram.Parse`/`Render` → `Scene.Cells`) with
Mermaid 13.0.0's text backend (`render(..., { format: 'ascii' })`). It surveys both,
measures our output against the 142 goldens, defines "same meaning" on a grid, and
proposes a design with an estimate per type. The decision for 1.0 is the owner's. The
recommendation is in [Decision](#decision).

All numbers come from scripts in the scratch folder
`scratchpad/term` (listed in
[Method](#method)). Diagramma was built from `feat` at 06236f45. Mermaid is the
`mermaid13` package in `tools/mermaid-comparison/node_modules` (13.0.0), which ran
`prepare` and `renderSync` with `format: 'ascii'`. The driver reproduces Mermaid's own
reviewed `expected.txt` byte for byte on all 140 goldens Mermaid accepts, so "Mermaid's
output" below means its actual output.

## Summary

- **Upstream draws all 34 types as text, in both character sets.** Every
  `diagram-*/src/plugin.ts` lists `formats: ['svg', 'ascii']`. With `charset: 'ascii'`,
  Mermaid printed no box-drawing or geometric glyph in any of the 322 corpus sources
  (34 of 34 types). Graph types run the same layout engine as SVG, in cell units, and
  then an A* repair router that never merges sibling edges. A drawing is never cropped:
  if it is too wide, Mermaid folds LR to TB and warns `ASCII_TOO_WIDE`.
- **We draw 22 of the 34 types, Unicode only.** There is no ASCII character set. The
  cell path does not reuse the pixel layout. It has its own uniform-grid layout
  (`GraphLayout.Arrange`) with straight Manhattan routes, and it fails (MD306) when the
  diagram does not fit the width.
- **The goldens: 0 of 140 match exactly. 72 have the same meaning; 68 differ in
  meaning.** The 72 differ only in whitespace, alignment, box size or glyph choice.
  Of the 68, 54 have a shared router or label-placement cause: sibling edges merged into
  one trunk, edge labels off their line, lines through frames. The other 14 differ only
  in edge style: `--o`/`--x` drawn as arrows, thick or dotted lines drawn plain. Only 1
  is specific to one type (a broken hexagon). The existing
  `AsciiGoldenStructureTests` baseline of 27 measures us against mermaid-ascii's
  `upstream.txt`, not against Mermaid 13. Against Mermaid 13's own check, 45 goldens
  fail.
- **Allocation is not the problem.** A render allocates 8,032 B at the median
  (p90 18,216 B), about 54 B per output cell. It takes 18 µs at the median (p90 55 µs).
  Our size caps are the binding limit: 512 rows and 65,536 cells. Mermaid draws a
  200-node chain (1,203 rows) that we reject.
- **Recommendation:** keep terminal text out of the 1.0 contract unless phase 1 and
  phase 2 below land. Those two phases address 67 of the 68 meaning failures, because
  they are shared pieces (glyph table, router, label placement) and not per-type work.
  This is an estimate from the cause classification, not measured on an
  implementation.

## 1. Survey

### Upstream (Mermaid 13.0.0)

The shared kit is `packages/core/src/ascii` (1,442 lines without specs):

- `Canvas`: a `string[][]` grid that grows on write, keeps wide graphemes whole and
  trims trailing spaces.
- `glyphs.ts`: one 8-bit "arms" code per line glyph (four arms, each light, heavy or
  double), so junctions merge by lookup in both character sets.
- `snap.ts`: snaps routes onto the grid.
- `repair.ts`, 678 lines: an A* router with a turn penalty and a bounded search window.
  Boxes, labels and titles are walls. Frames may only be crossed straight. Siblings are
  never merged (D140).
- `measurer.ts`: grapheme widths from UAX #29 clusters and its own width table.
- `options.ts`: the options `charset` (`unicode` | `ascii`), `padding` (`compact` |
  `roomy`) and `maxWidth`.

Text output can be styled: `StyledTextRenderResult.styledRows` carries runs with
foreground, background, bold and italic (`styled: true`). There is no deadline. A
work budget, `maxLayoutWork`, allows 1,500,000 cells or route steps (`CellBudget`).
Warnings: `ASCII_DROPPED` (43 uses: something has no text form), `ASCII_SHAPE` (10),
`ASCII_ROUTE` (3) and `ASCII_TOO_WIDE`.

Per type, from each `src/ascii.ts` header and imports. Line counts are the text renderer
including its fixtures files, measured with `wc -l`:

| Type | How upstream lays it out | Routing | Label text | Lines |
|---|---|---|---|---:|
| flowchart | layered engine in cell units (same layout as SVG, cell measurer and profile) | snap + `repairRoutes` | core label layout in cells, word wrap, centred | 525 |
| class, state, ER, requirement | same as flowchart | snap + `repairRoutes` | wrap; requirement cuts with `…` | 349, 301, 420, 370 |
| usecase, agentflow | same; text never uses another engine (D179) | `repairRoutes` | wrap | 912, 519 |
| architecture | compass layout in cells | `repairRoutes` | own labels | 612 |
| json | layered engine on the grid | own `route.ts` (rows to rows) | aligned rows | 626 |
| C4 | SVG grid layout ÷ cell size | own router (heap) | wrap, `…` with warning | 1,451 |
| block | own grid, not the px layout (D449) | own stepped router (heap) | cut with `…` | 1,575 |
| sequence, kanban, railroad, zenuml | the SVG layout computed with cell metrics | layout's own | cell measurer | 729, 288, 456, 257 |
| packet, treeview, ishikawa | from the model only, own text geometry | none | wrap or outline | 361, 366, 152 |
| pie, radar, xychart, venn | `ChartGrid` (`shared/src/ascii/chart.ts`) from model and layout | none | fitted | 68, 120, 355, 217 |
| gantt, gitgraph, journey, mindmap, quadrant, sankey, timeline, treemap, wardley, cynefin, eventmodeling | the type's layout run in cell units, own drawing | type's own (gitgraph rails, sankey ports, wardley crossings) | fitted or wrapped | 118–416 |
| info | one line `v<version>` | none | none | 18 |

Divergences Mermaid declares for the 142 flowchart goldens
(`ascii-divergences.json`, 13 entries): 2 rejected inputs, 2 reinterpreted (an empty
subgraph is drawn, among others), and 9 structural. In those 9, mermaid-ascii merges
sibling edges into one arrowhead, drops a self-loop or breaks a line under a title,
where v13 draws every edge on its own. The sequence goldens declare 37 lines of
divergences. Mermaid's other text goldens are sequence (96 inputs), ER (96) and its own
v13 cases (15).

### Ours (Diagramma, feat 06236f45)

- **Entry points:** `MermaidDiagram.Parse(source, width = 80)`, `TryParse` and
  `Render(document, width)` return a `Scene`. `Scene.Cells` is one `string`, Unicode
  only. `Scene.AppendTo<TSink>(sink, fallback)` writes styled runs (RGB, decorations,
  hyperlinks) to an `ITextSink`. `MermaidBuilder.ToTerminal` is the image path
  (sixel/kitty), not text.
- **Drawing:** `CellCanvas` (673 lines) holds a `char[]` and a `byte[]` arm mask per
  cell. Labels are drawn as strings and stitched in by `TryBuild` through a
  `StringBuilder`. Glyphs are chosen from the 4-bit arm mask in a `switch`. Light and
  dotted strokes are the only line styles.
- **Graph layout:** `GraphLayout.Arrange` and `ArrangeCompound`. These are
  rank-by-longest-path in `LayeredLayout`, slots in authored order, one uniform node
  width (capped at 28), and fixed Manhattan routes: a midpoint jog for neighbouring
  ranks and a side corridor for long edges. Labels go at the first free row near the
  jog. There is no crossing reduction and no collision repair. Siblings share a trunk.
- **Pixel layout:** none of the 22 cell lowerings uses `Layout/Pixels` (checked by
  grep). The only references are an edge-marker constant and a type.
- **Text:** `TerminalCells` measures and fits grapheme clusters (wide, ZWJ and combining
  marks handled; all CJK, ZWJ and combining goldens pass). Wrapping splits at the cell
  count, mid-word ("layout en|gine"), and a label that cannot fit fails the whole
  diagram.
- **Glyphs:** 169 drawing-glyph literals in 11 of 40 cell-path files, 103 of them in
  `CellCanvas` (counted by `glyphcount.cjs`). An ASCII fallback is therefore mostly one
  table in one file.
- **Limits:** each layout checks its own caps: 512 rows, 65,536 cells, source 32,768
  code units, flowchart 512 nodes, 1,024 edges and 8 subgraph levels, sequence 16
  participants and 128 events. There is no work budget and no deadline.

Per type: how many corpus sources each side draws as text. The corpus is Mermaid's docs
corpus (299 sources, `mermaid13-docs-corpus.json`), plus `Fixtures/mermaid.md` (22) and
`info`. Ours ran at width 200. "Recall" is the share of Mermaid's words that also
appear in our text, as a rough signal for dropped or split labels (`words.mjs`).

| Type | Ours draws? | Our layout | Mermaid draws | Ours draws | Recall | Main gap seen |
|---|---|---|---:|---:|---:|---|
| flowchart | yes | GraphLayout | 57 | 50 | 95% | merged trunks, labels off line, styles; 5 MD300 (grid-layout attributes), 2 MD205 (embedded) |
| state | yes | GraphLayout + NoteLayout | 20 | 19 | 91% | same router issues |
| class | yes | GraphLayout + NoteLayout | 3 | 3 | 91% | relation names dropped |
| ER | yes | GraphLayout (compound) | 4 | 4 | 100% | ER goldens: 90 of 96 drawn, 6 MD306 (width) |
| requirement | yes | GraphLayout | 2 | 2 | 93% | |
| C4 | yes | GraphLayout | 1 | 1 | 86% | |
| architecture | yes | GraphLayout | 7 | 4 | 42% | 2 MD306, 1 MD307; groups and services lose text |
| mindmap | yes | GraphLayout | 5 | 4 | 100% | 1 MD307 |
| sequence | yes | own (CellCanvas) | 8 | 6 | 98% | sequence goldens: 63 of 95 drawn; 28 MD307 (boxes, async and bidirectional arrows) |
| block | yes | own | 1 | 1 | 100% | fills the full width (199 vs 28 columns) |
| gantt | yes | own | 3 | 1 | 35% | 2 MD307; statuses and milestone not shown |
| gitGraph | yes | own | 9 | 9 | 94% | |
| journey, kanban, packet, pie, quadrant, sankey, timeline, treemap | yes | own | 1–9 each | all | 95–100% | charts take the full width given, not their content width |
| radar, xychart | yes | own (radar is a table, xychart Mermaid 13's plot of marks) | 4, 2 | 4, 2 | 91%, 52% | axis values |
| agentflow, cynefin, eventmodeling, info, ishikawa, json, railroad, treeview, usecase, venn, wardley, zenuml | **no** (pixels only) | — | 160 | 0 | — | no cell lowering |

## 2. The 142 goldens

All 142 inputs were rendered by Mermaid 13 (in the fixture's charset) and by Diagramma
(`Render(document, 160)`). Both reject the same 2 (`shaped_node_boundary_labels`,
`shaped_node_unmatched_quote`), which leaves 140.

Two checks were run on each drawing:

- **Mermaid's own structural check** (`conformance/src/ascii/structure.ts`, copied
  unchanged except one TypeScript parameter property). It checks every node label
  inside a box, every edge label present, no line with a free end, and the same number
  of arrowheads. It reads Mermaid's own output with 0 failures out of 140. Our `▶ ◀`
  were mapped to `► ◄` before reading.
- **A model check.** The repo's reader (`AsciiGoldenStructure.Read`) read the text back,
  and the result was compared with Mermaid's model, taken from its cell layout: nodes,
  edges with their direction, edge labels and group titles. This check sees which edge
  a label belongs to and whether an edge reaches the right box.

Results:

| Result | Goldens |
|---|---:|
| byte-identical to Mermaid 13 | 0 |
| identical after trimming lines | 0 |
| identical ignoring all whitespace (and `▶`/`►`) | 6 |
| **same meaning** (both checks clean) | **72** |
| **different meaning** | **68** (42 of 90 `ascii/`, 23 of 47 `extended-chars/`, 3 of 3 `multibyte/`) |

The 72 differ only in:

- left-aligned labels (Mermaid centres them);
- uniform box widths;
- leading blank rows (46 of 140) and trailing blank rows (70 of 140);
- `▶` against `►`;
- Unicode in the 92 ASCII-charset goldens: we have no ASCII output, so every
  `ascii/` and `multibyte/` golden differs in character set.

The 68 by cause. A golden can have several causes:

| Cause | Goldens | Example | Where the fix goes |
|---|---:|---|---|
| Sibling edges merged into one trunk: fewer heads, so edges cannot be told apart | 33 | `A & B --> C`: ours `│A │──┬─▶│C │` with B joining the trunk, so one head for two edges | shared: router |
| Edge label not on its own line: floats above the box or sits inside a shared trunk | 18 | `A-->\|résumé\|B`: ours prints `résumé` on the box's top-border row | shared: label placement |
| Thick stroke drawn as a plain line | 16 | `A ==> B`: Mermaid `┝━━━━━►`, ours `────▶` | shared: glyph table |
| Edge missing or unreadable: merged, run along a frame, or under a label | 14 | `A -->\|miss\| B` and `A -->\|hit\| B`: ours draws one line with both labels stacked | shared: router |
| Line with a free end: frame crossing, or a turn with no corner glyph | 11 | `subgraph_td_multiple`: `▼┘` and `▶│Cache` turn without a corner | shared: router |
| `--o` / `--x` drawn as an arrowhead | 8 | `A --o B`: Mermaid `─────●`, ours `────▶` | shared: glyph table + `Link` end kind |
| Subgraph title overwritten by a line or label | 4 | `cjk_td`: edge label `配送` printed over the frame's bottom border | shared: router (titles are walls) |
| Dotted stroke drawn plain | 2 | `A -.-> B` in a merged trunk | shared: router (trunk merging) |
| Node shape not a closed box | 1 | hexagon: `╱  Hexagon  ╱` with an open right side | flowchart only: shape drawing |

54 of the 68 have a router or label cause. The 14 others differ only in edge style or
end markers. A shared glyph table plus an end kind on `Link` fixes those 14.

On width (`maxWidth`): 4 goldens set it. Run at their width (8, 20, 100, 12), ours fails
3 with MD306. Mermaid folds LR to TB (`compact_fit` becomes 5 columns wide) or draws
anyway and warns `ASCII_TOO_WIDE` (`cannot_fit`).

The repo's own test, `AsciiGoldenStructureTests`, has 27 known mismatches. This review
reproduced the 27. They are measured against mermaid-ascii's `upstream.txt`, and the
repo's reader misreads Mermaid 13's own drawings: it fails 48 of 140, mostly titles in
the frame border and labels inline in the line. So the 27 understate the gap to
Mermaid 13. Mermaid 13 itself has 13 declared divergences from mermaid-ascii.

## 3. "Same meaning" on a grid

This applies the release plan's acceptance contract to text. Read the facts back from
the characters alone, never from our `Scene` records: the check is about what a reader
sees.

**Must survive:**

1. **Nodes.** Every node is one closed box (or its shape's closed outline). Its label is
   inside, uncut: every grapheme, in order. Breaks happen only at spaces, or inside a
   word longer than the box. An ellipsis is allowed only together with a warning, as
   Mermaid does for block, C4 and requirement.
2. **Edges.** Each edge is its own connected line from the source box border to the
   target box border.
   - Two edges never share a run of cells. They may cross at a right angle (D140).
   - The end glyph matches the end kind: none, arrow, circle, cross, ER cardinality or
     class marker.
   - The stroke class (solid, dotted, thick) is distinguishable.
   - Direction is read from the end glyphs.
3. **Edge labels** touch their own edge's line and no other line.
4. **Nesting.** Box containment equals group membership. Each group title is readable on
   or inside its frame, and no line or label overwrites it.
5. **Order.** Where order carries meaning (sequence messages, gantt tasks, timeline,
   packet, kanban columns, gitGraph commits), reading order (top to bottom, left to
   right) equals authored order. For graphs, the flow direction holds: LR ranks run left
   to right. One exception: a fold to TB for width, with a warning, as Mermaid does.
6. **Values and text** follow the same rules as the pixel contract, after Mermaid's
   decoding.
7. **Nothing is lost silently.** Anything without a text form gives a warning, as
   Mermaid's `ASCII_DROPPED` does.

**May differ:** positions and box sizes; padding and alignment; route shapes and which
side an edge enters; glyph choice within a class (`▶`/`►`, `┄`/`.`); blank margins;
Unicode against ASCII.

**How to compare automatically:**

1. A grid reader turns text into fact lists:
   - boxes and frames;
   - line components with their end cells and end glyphs;
   - the label cells joined to each component;
   - titles.

   Mermaid's `structure.ts` already reads both its own output and mermaid-ascii's. The
   repo's `AsciiGoldenStructure` adds edges and ranks. The reader should merge the two,
   and is calibrated when it reads Mermaid 13's own output of every corpus source with
   0 differences. Mermaid's reader does that today (0 of 140). Ours does not (48 of 140).
2. Emit the facts under the names and canonical strings `projection.mjs` uses (`nodes`,
   `edges` as `from>to`, `groups`, labels), plus `ends` and `strokes`, which the pixel
   projection does not have yet ("arrow and line kinds" are listed there as not
   projected).
3. Compare with `projection.mjs`'s `compare(expected, actual)`. `expected` is the
   existing `adapters[type].mermaid(model)` output. The grid reader becomes a third
   producer next to the Mermaid model and Diagramma's scene parts. Graph types need the
   reader. Ordered and chart types can mostly reuse text-order facts.

## 4. Design

### Both character sets, one glyph table

- **Arms as data.** Replace `CellCanvas`'s 4-bit mask and `switch` with an 8-bit arms
  code per cell: 2 bits per direction for none, light, heavy or double, plus a dotted
  flag. This is Mermaid's packing. A `static ReadOnlySpan<char>` table of 256 entries
  per character set maps arms to a glyph. Unicode uses the box-drawing set. ASCII uses
  `- | + . : = I` (heavy is `=` and `I`, any junction is `+`), as Mermaid does.
  Junctions merge by OR-ing arms, with no glyph lookup back.
- **Marks.** Ends, shape marks and chart fills get one enum (`CellMark`) with a Unicode
  and an ASCII column: `▶ > ● o ✕ x ◇ * █ #`. The 169 literals outside `CellCanvas`
  move to it.
- **Charset at write time.** The scene keeps arms and marks. The character set is chosen
  when the text is written, so one layout serves both and `Scene.Cells` keeps its
  current Unicode content.
- **Wide and combining text.** Keep `TerminalCells`; its cluster and width handling
  passes every CJK, ZWJ and combining golden. A wide cluster takes a cell plus a
  continuation cell, as Mermaid's `CONTINUATION`. Lines never overwrite a continuation
  cell.
- **Label wrapping.** Wrap at spaces through one shared `CellText.Wrap`, splitting a
  word only when it is longer than the box. Never fail a diagram because a label is
  long: grow the box up to a per-type cap, then wrap. An ellipsis only comes with a
  warning.
- **Colour and emphasis.** Keep `AppendTo<TSink>` and `TextStyle`. Add a per-cell style
  index (`ushort` into a style table) instead of the `CellStyle` geometry search per
  cell. Bold and italic runs from markdown labels are then possible, as in Mermaid's
  `styledRows`.

### Shared grid router

This is the main work: it fixes 54 of the 68 goldens. Replace the fixed routes in
`GraphLayout.Arrange` with Mermaid's two steps:

1. Lay out first. Either keep the cell layered layout and add crossing reduction, or
   run the pixel `LayeredGraph` with a cell measurer and integer snapping, as Mermaid
   does. **Unverified:** whether `LayeredGraph` can take integer cell metrics without
   changes.
2. Repair routes. Run an A* over cells with a turn penalty, in model order so the output
   is deterministic:
   - boxes, labels and titles are walls;
   - frames may only be crossed straight;
   - no two edges share an arm;
   - edge labels are reserved as patches on their own edge;
   - the search window is bounded, with a total expansion budget.

   When the router cannot place a route, keep the straight route and report a warning
   (`ASCII_ROUTE` in Mermaid).

`GraphLayout.Arrange` serves flowchart, class, state, ER, requirement, C4, architecture
and mindmap, so all eight get the fix at once. Later, usecase, agentflow and json use
the same router.

### Allocation budget

Measured over the 140 goldens, Release build, fifth of five runs on one thread:

- allocation: median 8,032 B, p90 18,216 B, max 37,280 B (`subgraph_complex_mixed`,
  1,173 cells);
- per output cell: median 54 B, p90 135 B;
- time: median 18 µs, p90 55 µs.

Today each cell costs at least:

- 3 B for the `char[]` and `byte[]`;
- about 4 B for the `StringBuilder` with growth;
- 2 B for the final `string`.

On top of that come the list-to-array copies for `Scene` and one string per label.
There are no per-cell strings. Mermaid uses a `string[][]` with one string per cell.

**Budget:** one pooled cell buffer per render: `ArrayPool<CellSlot>`, where `CellSlot`
is 8 B (char or cluster index, arms, mark, style index). Wide and combining clusters
live in one side table per render. Writing goes straight to an `IBufferWriter<char>` or
an `ITextSink`. The target is the output text plus O(nodes + edges): no allocation that
grows with cell count, apart from the output itself. Measure it with the repo's
`Allocations.cs` helper on 3 to 5 goldens, as the existing zero-allocation tests do.
Building the cell text has no such test today. `CollectionAllocationTests` only covers
rasterizing an already-built cell scene.

### Public API

The smallest change, in STRUCTURE.md's style:

```csharp
public enum CellCharset { Unicode, Ascii }                 // a Scene qualifier is not needed: no BCL clash
public readonly record struct CellOptions {                 // next to RasterOptions and PixelLayoutOptions
    public int? Width { get; init; }                        // columns to fit; null = natural size
    public CellCharset Charset { get; init; }               // Unicode by default
}
public static Scene? MermaidDiagram.Render(MermaidDocument document, in CellOptions options);
public string Scene.ToText(CellCharset charset = CellCharset.Unicode);
public void Scene.AppendTo<TSink>(TSink sink, TextStyle fallback, CellCharset charset) where TSink : ITextSink;
```

Two behaviour changes for callers:

- `width` changes from "fail when wider" to "fit, then draw anyway with a warning".
  This needs a new warning code (`CellsTooWide`, 3xx, severity Warning), in line with
  Mermaid's `ASCII_TOO_WIDE`.
- Coordinates in the public `SceneShape`, `SceneStroke` and `Arrow` records change once
  the router lands.

The existing `Parse(source, width)` and `Render(document, width)` overloads stay and
map onto `CellOptions`. `padding` (`compact`/`roomy`) is not worth exposing in 1.0.

**As built (phase 1).** Smaller than the sketch: no `CellOptions`, the charset is chosen
when text is written, not at layout.

```csharp
public enum CellCharset : byte { Unicode, Ascii }
public CellCharset Scene.Charset { get; }                  // from the source's ascii.charset, else Unicode
public string Scene.Cells { get; }                         // the drawing in Scene.Charset
public string Scene.ToText(CellCharset charset);           // the drawing in a chosen charset
public void Scene.AppendTo<TSink>(TSink builder, TextStyle fallback, CellCharset charset);
public string MermaidBuilder.ToText(int width = 80, CellCharset? charset = null); // fluent
```

A caller picks the charset in one of three ways: write `ascii: { charset: ascii }` in
the diagram's front-matter `config:` or an `%%{init}%%` directive (as Mermaid 13), then
read `Scene.Cells`; or call `scene.ToText(CellCharset.Ascii)`; or, fluently,
`builder.ToText(width, CellCharset.Ascii)`. An explicit charset wins over the source.

The cell records `SceneShape`, `SceneStroke`, `Arrow` and `Link` are unchanged. Their
cell coordinates (and `Link`'s stroke range and ports) are layout output, documented on
the types as not a stable contract: they will move when the shared router lands.

### Limits for untrusted input

These replace the per-layout caps with one shared set:

- **Size:** total cells at most 4,194,304, rows at most 65,536 (the output stays under
  about 8 MB of UTF-16).
- **Router work:** at most 1,500,000 cells or route steps, Mermaid's `maxLayoutWork`. It
  is deterministic, so the same input always gives the same output.
- **Nesting:** at most 100 levels, as Mermaid's `maxDepth`, walked iteratively. Today it
  is 8, and a 9-level subgraph fails with MD304; Mermaid draws it.
- **Deadline:** a wall-clock deadline would make output depend on machine load, so keep
  the work budget and let hosts cancel through an optional `CancellationToken`, checked
  between router searches.

For scale: Mermaid took 214 ms (prepare and render) for a 200-node chain, 1,203 rows.
Ours rejected it (512-row cap) after 0.18 ms. A 10×10 grid graph took ours 0.4 ms and
359 KB, and Mermaid 25 ms.

### Tests

1. **The 142 goldens, three ways:**
   - the meaning check of section 3 against the model, with a known-difference baseline
     like today's;
   - Mermaid's structural check;
   - an exact check against `expected.txt` and `expected.ascii.txt`, for information
     only, not a gate.

   `ascii-goldens.mjs --record` should also copy Mermaid 13's `expected*.txt` files,
   not only `upstream.txt`.
2. **Upstream text output for the other types as a corpus.** Record Mermaid 13's text
   (both character sets) for:
   - the 299 docs-corpus sources;
   - the 96 sequence, 96 ER and 15 v13 goldens;
   - one sample per type from `mermaid.md`.

   Store them next to `mermaid13-docs-corpus.json`. The meaning check runs per type
   through `projection.mjs` adapters. Today our cell path draws 165 of the 207 other
   goldens (63 of 95 sequence, 90 of 96 ER, 12 of 15 v13).
3. **Reader calibration:** the grid reader must read every recorded Mermaid output with
   0 differences, or the corpus check means nothing.
4. **Character-set purity:** with `Ascii`, no character in U+2190–21FF or U+2500–25FF
   outside label text. Mermaid passes this on 322 of 322 sources.
5. **Allocation and limit tests:** 3 to 5 goldens under the allocation budget, plus
   hostile inputs (deep nesting, 5,000 edges, 50,000-character labels) that must finish
   within the work budget.

## 5. Estimate and phases

Sizes:

- **S:** a glyph or table change and tests, under about 300 changed lines.
- **M:** a drawing or layout change in one type, 300 to 1,000 lines.
- **L:** a new algorithm, or a type drawn for the first time with its own geometry,
  over 1,000 lines.

The upstream renderer's line count is given as a reference for the work involved, not
as a target.

| Type | Today | After shared phases 1–2 | Remaining per-type work | Size | Upstream lines |
|---|---|---|---|---|---:|
| flowchart | 72/140 goldens same meaning | about 139/140 (1 left: hexagon); 3 of the 4 `maxWidth` goldens need phase 3 | shape outlines (hexagon, decision marks), fold LR→TB for width | M | 525 |
| state | drawn | router fixes | composites, notes, fork/join; concurrency dividers | M | 301 |
| class | drawn | router fixes | relation labels and multiplicity on the line, compartments | M | 349 |
| ER | drawn, 90/96 goldens | router fixes | crow's-foot marks in ASCII; 6 width failures | S | 420 |
| requirement | drawn | router fixes | | S | 370 |
| C4 | drawn | router fixes | boundary titles on the frame, wrap with `…` warning | M | 1,451 |
| architecture | drawn, recall 42% | router fixes | group and service text, junctions, 3 failures | M | 612 |
| mindmap | drawn | — | tree shapes, 1 MD307 | S | 118 |
| sequence | drawn, 63/95 goldens | — | boxes, async and bidirectional arrows, activations (28 MD307) | M | 729 |
| gantt | drawn, 1/3 | — | statuses, milestones, excludes, 2 MD307 | M | 276 |
| block | drawn | router (optional) | content width instead of full width | S | 1,575 |
| gitGraph, journey, kanban, packet, pie, quadrant, radar, sankey, timeline, treemap, xychart | drawn | ASCII via the table | content width; chart fills in ASCII (`#`) | S each | 68–355 |
| info, treeview, ishikawa | not drawn | — | text tree or one line | S each | 18, 366, 152 |
| cynefin, venn, eventmodeling | not drawn | — | own grid drawing | M each | 193, 217, 172 |
| usecase, agentflow, json | not drawn | router | shapes or rows on the shared router | M each | 912, 519, 626 |
| zenuml | not drawn | — | reuse the sequence drawing | M | 257 |
| wardley | not drawn | — | map, crossings, legend | M | 416 |
| railroad | not drawn | — | track geometry for 4 grammars | L | 456 |

### What was built (phase 2)

`GraphLayout.Router` (`src/Diagramma/Layout/GraphLayout.Router.cs`) is the repair step
above, without a new layered layout: the cell layered placement is kept, and every edge
is routed after it.

- A* over (cell, heading) states with a turn penalty, in model order. Boxes are walls
  with a costly ring around them; labels and arrowheads are walls; a line already
  placed is crossed only straight, never run along or turned in, and a turn keeps a
  cell away from another route's corner.
- Each edge end gets a port of its own on its side, two cells apart when the box is
  long enough; boxes grow to fit their ports. The port cell and the cell in front of it
  belong to that edge.
- The label goes in a gap on the edge's own route, with two line cells on each side
  that no other route crosses; when no gap fits it goes beside the route.
- The search keeps to a window around the ends, then the whole grid, and all searches
  share an expansion budget of about four grid sweeps per edge (capped); past it an
  edge keeps its straight route. `CellCanvas.RouteBoundary` uses the same router with
  every side pair in one search, and git merges keep the open search because they
  join their branch line by design.

Result: 50 → 10 differing goldens; then 7 after lane terminal-3, which also:

- refuses a too-large drawing before routing (the router grid's margin never takes a drawing
  past the size limit) and places the last-resort label inside the router, so a label with
  no room refuses at once;
- warns with `StraightRoutes` (MD331, Mermaid's `ASCII_ROUTE`) when edges keep the straight
  route;
- turns a compound LR graph TB as a whole when it is too wide;
- gives labelled edges in variable layouts Mermaid's gaps, titles an empty subgraph on its
  frame, and keeps boundary arrowheads off subgraph frames.

Lane terminal-4 then:

- made the router about twice as fast with the same routes. A drawing's boundary edges share one
  router, marked once and then only where each edge drew; each cell notes the lines beside it, so
  the search does not look round; the open set is a four-way heap that keeps PriorityQueue's
  order without its comparer; the search states are kept for the thread with a running stamp
  instead of being cleared per router; a boundary search that fails in its window tries a wider
  one before the whole grid. Over the 140 goldens the p90 went from 470 to about 200 µs and the
  median from 50 to 33 µs; every corpus, golden and hostile drawing is the same text. The
  hostile inputs are bound by the budget: their edges that find no route at all spend it on
  whole-grid sweeps (LR 12×12: 131 of 144 edges miss their window, 113 find nothing);
- draws hexagons and cylinders in Mermaid 13's text forms: a box with `<` and `>` at the
  middle of its sides, and a box with double top and bottom (caps). The old slanted hexagon and
  the cylinder's lid row had no corners a box is read by (`shaped_nodes_reconnect`);
- wraps edge labels at 25 cells (Mermaid's `edgeWrap` in its text profile), between words and
  inside a word only when it alone is too wide, and places labels of several rows: in a gap
  across with the middle row on the line, in as many rows of a run down, or beside the route.
  A label with a line break is drawn instead of refused;
- centres each rank under its parents (half slots, pushed apart, runs moved back toward their
  means) and gives each edge a preferred row to run across the flow on, as Mermaid's tracks:
  two rows past its port, staggered a row per sibling going the same way. It is a tie-break
  below the cost, so no route gets dearer. The golden p90 rose to about 230 µs.

Lane terminal-5 then:

- lines up an edge end that is alone on its side with the other end when they are a cell apart,
  so the edge runs straight instead of jogging a cell (a jog leaves no run for its label); a
  state's start, end and fork marks keep their middle port;
- gives an edge across several ranks a half slot in each rank it passes, as Mermaid's dummy
  nodes: under its place in the rank before, beside the nodes that want the same place in the
  order of their edges. Nodes centre under those places too (halfway, toward their parents in
  the rank before), and a long edge's ports are ordered by where it passes the next rank;
- widens an LR graph's gap between ranks to the edges that cross it, plus three, up to 24
  columns: each runs down the gap on a column of its own, as Mermaid's tracks.

All 140 goldens now say what Mermaid 13 says, and the meaning test fails on any difference (the
mismatch baseline is gone). In the corpus, 4 drawings keep some straight routes (MD331): 8 before,
`repo-layout.md` #1 and `grid-layout.md` #4 now route. The hostile inputs draw the same text.

Lane terminal-6 then:

- keeps the layered layout's working numbers (places, port keys, ranks, turn rows) in one int
  array kept for the thread, sliced per drawing, instead of a dozen arrays, lists and a sort
  delegate per drawing. Output is the same text; over the goldens the allocated bytes are
  7,768 / 16,680 / 31,544 (median / p90 / max), from 8,360 / 17,144 / 32,520;
- keeps a label placed beside its route off the cells kept for other edges' ports, in graphs of
  32 edges or fewer. The three corpus drawings that kept straight routes had one cause: a label
  beside the first of two edges from one node (`flow-edges.spec.js` #12's two labelled A–B
  edges, `classDiagram.md` #13's and `requirementDiagram.md` #5's neighbouring labels at 80
  columns) covered the port the next edge leaves by, so that edge found no route. Now every
  corpus drawing routes all its edges. In denser graphs the check only spent the search budget
  (the hostile inputs slowed by 10–20 %), so they keep the old placement.

What is left: `flow-edges.spec.js` #12 routes, but its second edge goes round A, as the first
edge's label sits beside its run; Mermaid spreads the two edges apart. `classDiagram.md` #13 at
80 columns now draws its full names at 98 columns, with `CellsTooWide` (MD329), where the
narrower drawing had cut them.

Lane terminal-er then draws ER diagrams on the cell path as Mermaid 13's text output does
(`packages/diagram-er/src/ascii`):

- an entity with attributes is a table (`GraphLayout.Table.cs`, `CellCanvas.Table`): its name
  centred over a rule, then a row per attribute in four columns (type, name, keys, comment), each
  as wide as its widest cell and a blank each side, `┬`/`│`/`┴` dividers, a keys or comment
  column no row fills left out, a name wider than the columns spreading the difference over them.
  Columns never wrap: a table lifts the 28-cell box cap. A box taller than its table, as every box
  of a rank is as tall as the tallest, keeps the room in the name's band, as Mermaid's taller
  entities do. Class boxes in Mermaid's text output are compartments, not columns, so they keep
  their drawing;
- a relationship leaves its box at a tee and ends in Mermaid's marks, read outwards: a bar or
  crow's foot on the end cell, a bar or ring before it, `◇` for the `u` end (the new public
  `EdgeCardinality.Parent`; pixels draw no mark, as before). The ASCII charset maps `╪` to `=`
  and `Λ` to `^`. The label goes across its line with one line cell between it and the marks,
  as Mermaid writes it, or beside the line (a self-relationship's loop, either side) with two
  blanks clear past it and the rows above and below free, so that it reads as no other line's;
  two relationships' labels never sit on neighbouring rows. Relationships across subgraph frames
  carry their cardinalities;
- the ASCII meaning set gains Mermaid 13's 96 ER goldens (`er`, `er-ascii`, `er-v13`) in
  `mermaid-ascii-er-goldens.json`. `GridFacts` reads, in ER mode, a table as `node` and `row`
  facts (an ASCII table, which reads as a box over its rule and a box per column, as one box) and
  a relationship as `rel A ||--o{ B |label|`, its ends possibly on a group's frame. The reader
  reads all 236 Mermaid drawings, in both charsets, as their models; 235 goldens say what Mermaid
  says. `er/dense_five_entities` does not: Mermaid orders its second rank so that each
  relationship has a run long enough for its label, while Diagramma's order puts three lines in
  one gap and `receives` finds no room on or beside its line. The test lists it as crowded and
  fails once it stops differing.

The flowchart goldens draw the same text; their allocated bytes are 7,776 / 16,704 / 31,664
(median / p90 / max), from 7,768 / 16,680 / 31,544: one more field per canvas, and two
cardinalities on each edge that crosses a subgraph frame.

What is left: `er/dense_five_entities` (rank order). The scene's vector output (`Scene.Geometry`)
draws an entity's rule but not its column dividers.

Lane rank-order then orders the ranks as Mermaid 13 does. Its text output runs the same layered
engine as its SVG, in cell units (`packages/diagram-er/src/layout/layout.ts` calls `layered`), so the
order is `layOut` and `reduceCrossings` in `packages/core/src/layout/layered/layered.ts`:

- every edge is cut into rank-to-rank segments through dummy nodes; when any edge has a label, or
  two edges join the same pair of nodes, every edge gets a middle rank of its own (`step = 2`), its
  label node there;
- the first order is depth-first from the top (`byRank`, children in edge order), so subtrees start
  together; a flat graph has no keys, pins or group ports to sort by;
- `reduceCrossings`: barycenter sweeps (the mean of the neighbours' places, not the median),
  alternately down and up, ties kept in their order on the first two sweeps of four and turned on the
  other two (`sortByBary`, `biasRight = i % 4 >= 2`), at most 24 sweeps and stopping after four that
  find no fewer crossings; a node with no neighbours on the swept side keeps its slot. The crossings
  are counted pair by pair up to 16 ends and with an accumulator tree above. Graphs of up to 600
  nodes and dummies run twice, going down first and going up first, each followed by adjacent swaps
  (`transpose`, eight passes), and of two orders with as few crossings the one with fewer node pairs
  out of their given order wins; then the mirror image, when it keeps more. The order is not aware
  of labels: their room comes from the positioning (Brandes–Köpf, with each label node as wide as
  its label), which Diagramma does not port.

`GraphLayout.Order.cs` ports this for the cell path's flat graphs (no groups, pins or offsets), on
the thread's scratch array, and `Centred` now places each rank's items in that order instead of the
authored order with passing edges slotted in by place. Two placement rules make the order's room
show:

- a source (a node with no parents) whose children all lie to one side of it, one of them under
  another parent too, moves over the mean of its children once they are placed. This is the case of
  a node pushed aside by another parent's children, which Mermaid's positioning centres from both
  sides; elsewhere the children are already centred under it, and nothing moves;
- in a TB ER graph, two labelled relationships into one entity from the rank above come down side by
  side, with no room across either run down. When one comes from an entity half a slot away, its run
  across is about half a slot: the gap between entities grows to fit its label there
  (label + 10 cells per half slot), if the drawing still fits the width.

Result: `er/dense_five_entities` orders its second rank ORDER, DELIVERY_ADDRESS, REVIEW, then the
`appears_in` pass, as Mermaid does, and gives `receives` a run across. The `Crowded` list and its
test are gone: all 236 goldens with a model say what Mermaid 13 says. Two flowchart goldens change
text, `backlink_from_bottom` in both charsets: A→C now passes below B and B→D above C, as in
Mermaid's drawing, with no crossing. In the corpus (8,321 sources at 160 and 80 columns), 14 of
16,642 blocks change: the class `v12-specs#346`/`#347` and docs `new-diagram.md#1`,
`testing.md#1`, `grid-layout.md#4` drawings lose crossings; two ER examples (`#7`, `#8` of the v12
ER docs, CAR and PERSON into NAMED-DRIVER) are wider, with both labels across their lines. No
drawing gains straight routes (MD331): none before or after.

The scene's vector output now strokes an entity table's column dividers, from the rule to the
bottom, where the cells have a `┬` on the rule; only `fixture-04` (the ER example) changes its
high-resolution hashes.

The ordering works in the layout's thread-static array, sliced per drawing, and allocates nothing
per drawing. Over the 140 flowchart goldens (best of 5, before = e32d46ee): allocated bytes 7,808 /
16,704 / 31,904 (median / p90 / max) before and after; time median 34 → 35 µs, p90 244 → 239 µs.
The hostile inputs draw the same text and allocate the same when run alone; time LR8 57.6 → 45.5 ms,
LR12 227 → 238 ms, TD8 21.7 → 22.6 ms, TD12 69.7 → 73.6 ms.

What is left: the cell path still places nodes by its own half-slot centring, not Mermaid's
Brandes–Köpf positioning with label nodes, so a label's room depends on the two rules above; the
ER gap rule makes some drawings wider than Mermaid's (`dense_five_entities` is 110 columns, Mermaid
50), as the cell path gives all boxes one width. The 1-bit cell raster (`Scene.Rasterize(int, int)`)
still draws the rule without the dividers.

Lane cell-place then sizes ER boxes to their own content and ports Mermaid 13's positioning:

- **What Mermaid does.** Each entity is measured once in `entityView`
  (`packages/diagram-er/src/layout/prepare.ts`): a table is as wide as its columns (each its widest cell
  plus `2 · pad.x`, a name wider than the columns spread over them, a rule between), an entity with no
  attributes is `label + 2 · (pad.x + rule)` wide. In the cell profile (`packages/core/src/layout/units.ts`,
  `CELL_COMPACT`) `pad.x` is 1 and the rule 1, so a name box is label + 4; the node spacing is 2, the edge
  spacing 1, and a label node is its label plus `labelPatch.x` (2) wide (`labelledEdge`,
  `packages/shared/src/layout/graph.ts`). `layOut` (`packages/core/src/layout/layered/layered.ts`) gives a
  labelled edge's label a node of its own in the rank between (`labelRank`), and `position` places every
  rank by Brandes and Köpf: inner segments (dummy to dummy) mark the segments that cross them; four
  vertical alignments (up/down × left/right), each joining a node to the median of its neighbours where
  that keeps the order and crosses no marked segment; each packed by a longest path over the block
  graph, a node `W/2 + sep/2` from each neighbour (`halfRoom`: `nodeSep` for a node, `edgeSep` for a bend
  or label), then pulled back toward the right; the narrowest of the four kept, the others moved to line
  up with it on their own side, and each node at the mean of its two middle places. After that, grid mode
  aligns labels, settles ends and snaps (`alignLabels`, `settle`, `snap`); those are not ported.
- **What changed.** `Ordering.Place` (`GraphLayout.Order.cs`) is `position` on the cell path's ordering
  graph, in half cells, with no end offsets: every bend and label node of the order takes part, a label
  node as wide as its label + 2 (in an LR graph, as tall as its rows). `Sized` gives each box its own
  width, as Mermaid does (a table its columns, an entity's name label + 4, other boxes their label and
  shape padding, at most 28 before wrapping), widened so its ports stay two cells apart; every box keeps
  one height, the tallest (as the rank heights were). `Placed` turns the middles into cells: a TB box's
  left, an LR box's top, each long edge's cell next to its ends (the ports' order), and each label node's
  place. An edge whose label node is in line with neither end runs through it (`Through`): from its port to
  the middle of the gap at the label node's place, then on to the other port, so the label goes on the run
  between, where the placement kept it room; a label node in line with the from end turns the edge late,
  by the other end. Box sizes live in the thread's scratch array (`boxes`, 2 × nodes), not on the nodes.
  This path is taken for every graph with an entity relationship; a drawing that does not come out that
  way (too wide for the columns, or a label with no room) is drawn on the uniform grid as before. Over the
  96 ER goldens none falls back; in the corpus, 2 of 16,642 blocks do.
- **Result.** `er/dense_five_entities` is 65 columns (Mermaid 50; 108 before at 160 columns): each box as
  wide as its name, `writes` and `receives` each down a run of its own into REVIEW, as in Mermaid's
  drawing. All 236 goldens with a model still say what Mermaid says. The 142 flowchart goldens draw the
  same text (byte for byte): flowcharts keep the uniform grid and `Centred`. In the corpus (8,321 sources at
  160 and 80 columns), 130 of 16,642 blocks change, all ER (entity diagrams, the ER parser specs, the ER
  docs, `syntax-reference.md#1`, `grid-layout.md#5`): boxes as wide as their names, the drawings narrower
  (3,510 → 3,078 columns over the changed blocks; 46 narrower, 64 wider by their widest line, mostly by a
  few columns where two labels now each have a run of their own, as in the v12 `CAR`/`PERSON` example). No
  drawing gains straight routes (MD331): none before or after; none becomes undrawable.
- The 1-bit cell raster (`Scene.Rasterize(int, int)`) now draws an entity table's column dividers, from
  the rule to the bottom where the cells have a `┬`, as `Scene.Draw` does. Only `fixture-04` (the ER
  example) changes its high-resolution hashes: its Customer table is now as wide as its own columns
  (22 cells, not the Order table's 23), so the drawing is 23 cells wide, not 29.

Timing and bytes, best of 5 per drawing, run alone, before = 8ef0974e (the raster commit, same layout as
c50dbb90), each side measured three times and the best kept:

| | before | after |
|---|---:|---:|
| flowchart goldens, time median / p90 | 35 / 235 µs | 35 / 236 µs |
| flowchart goldens, bytes median / p90 / max | 7,816 / 16,712 / 31,912 | 7,816 / 16,712 / 31,912 |
| ER goldens (83 drawn), time median / p90 | 23 / 82 µs | 23 / 88 µs |
| ER goldens, bytes median / p90 / max | 6,920 / 15,184 / 40,944 | 6,960 / 15,208 / 39,240 |
| hostile LR 8×8 | 59.8 ms | 59.2 ms |
| hostile LR 12×12 | 214.9 ms | 220.0 ms |
| hostile TD 8×8 | 20.6 ms | 21.1 ms |
| hostile TD 12×12 | 66.5 ms | 67.4 ms |

The hostile inputs draw the same text and allocate the same; their times move within the run-to-run
spread (LR12 215–245 ms before). The placement works in the thread's scratch array and a few stack
words, and allocates nothing per drawing; an ER drawing that falls back lays out twice.

What is left:

- Flowcharts still use the uniform grid and the half-slot centring with rule (a). Turned on for every graph,
  the same placement keeps 138 of 140 flowchart goldens' meaning; `cjk_matrix` and `mixed_operators_td`
  (both charsets) lose a label, put beside a line that runs close by. Flowcharts would need Mermaid's box
  padding (label + 4 for a rectangle), its spacing (node 2, edge 1) against the router's need for a free
  cell beside each line, and `alignLabels`/`snap`; and every flowchart golden would change its text, so each
  change has to be checked against Mermaid's drawing.
- Rule (b), the ER gap, now applies only to an ER drawing that falls back to the uniform grid.
- Box heights are one per drawing, not one per rank as Mermaid's ranks are as tall as their tallest box.
- Mermaid's grid steps after `position` (`alignLabels`, `settle`, `snap`, `straighten`) are not ported; an
  edge runs through its label node with at most four turns, where Mermaid straightens it.

Lane cell-place then fixes two cell-output bugs that `samples/TerminalDemo.cs` showed. Flowcharts stay on the
uniform grid and `Centred`: per-box widths for them would change every flowchart golden's text and break
`cjk_matrix` and `mixed_operators_td`, and a centring fix with a word floor is enough for both bugs.

- **Box labels at the left edge.** `CellCanvas.NodeLabels` centred only circles, stadiums, decisions and
  entities; every other box put its label at `ShapePadding / 2`, against its left border, and on the uniform
  grid a box is as wide as the drawing's widest, so `Start` sat at the left of a 15-cell box. Mermaid 13
  centres each line of a box's label, the odd cell of what is left on the right (`BOOK` in 17 cells is
  6 + 4 + 7 in `er/attributes_closing_brace_inline`; `literal %% and` / `::: text` in `quoted_label_markers`).
  Now every box centres each line as `(width − line) / 2`; class members, frame titles and text nodes still
  start at the left. Over the 140 flowchart goldens, the label runs centred as Mermaid centres them go from
  70 to 421 of 460 (the rest are frame titles, edge labels and wide CJK, which the count misreads), and the
  text changes only by labels moving along their lines.
- **`Green?` broken into `Green` and `?`.** On the uniform grid a box is as wide as the room per column (80
  columns less gaps and margins over three ranks: 14) when that is less than its content wants; a decision's
  line is `(width − 3) / 2` cells, 5 here, and `TerminalCells.WrapLength` breaks a word wider than its line
  where the line is full. Neither the 15-cell flowchart node wrap nor the 28-cell box cap was the cause. Now
  every box is at least as wide as its longest word (`WordWidth`; a decision twice that and 3), in the
  uniform grid, in `Sized` and in `LayoutVariable`. A node with a wrap width keeps Mermaid's split of a word
  longer than that: diagram-flowchart wraps cells with `keepWords` off, so a 42-cell word still wraps at 15.
  A drawing the floor makes too wide turns TB or is drawn wider with `CellsTooWide`; only when no width fits
  every word whole (`t_wordsWidened` after both attempts) does the scene parser lay it out again with
  `t_breakWords`, breaking words as before (`classDiagram.spec.ts#31`, thirteen classes in a rank).
- **Reader.** `GridFacts` read a self-loop along a box's label row, `┌▶│ A │─┐`, as a frame titled `A` once
  the label was centred (`self_reference`, `preserve_order_of_definition`): a top border now never holds a line
  that runs only up and down. It still reads all 236 of Mermaid's drawings as their models.
- **Result.** All 236 goldens with a model say what Mermaid says. The 142 flowchart goldens change text in
  130 (labels centred), nothing else. In the corpus (8,321 sources at 160 and 80 columns) 2,675 of 16,642
  blocks change: 2,602 only by labels moving along their lines (flowchart, state, sequence, C4, block,
  packet, kanban, timeline, journey, architecture); 73 by the word floor (C4 28, timeline 12, docs 13,
  flowchart 6, others 14), 64 wider and 9 narrower by their widest line (4,496 → 5,994 columns over them),
  30 of them now wider than the columns asked for (`CellsTooWide`). None becomes undrawable, and no drawing
  gains straight routes (MD331): none before or after. Twelve high-resolution hashes change, each a baked or
  reserved label moving to its box's middle (fixtures 00, 01, 02, 06, 10, 11, 13, 15, 19 and `flowchart-200`);
  no raster changes size.
- **Bytes and time** (best of 3 runs of best-of-5, before = e2df3677): flowchart goldens allocate 7,816 /
  16,712 / 31,912 bytes (median / p90 / max) before and after; time median 35 → 36 µs, p90 238 → 235 µs.
  The hostile inputs allocate the same and draw the same but for label positions; LR8 60.2 → 48.5 ms, LR12
  216.8 → 224.1 ms, TD8 21.0 → 21.4 ms, TD12 67.3 → 68.9 ms, within the run-to-run spread. The word floor
  measures each word once per node and allocates nothing.
- **Left.** On the uniform grid every box takes the widest word of the drawing, so one long word widens them
  all (`flowchart.md#7` of the v12 docs, at 80 columns, is now 115 wide, from 74: its boxes keep
  `API gateway` whole); per-box widths for flowcharts would fix that, with the two goldens above.

Lane cell-flow then lays self-loops as Mermaid 13 does and moves flowcharts to per-box widths and Brandes–Köpf.

- **Self-loops.** Mermaid's text output reserves room for a node's loops (`reserveLoop`, `loopRoom` and
  `sideways` in core/src/layout/layered/index.ts) and draws each with `gridLoop` (layered/grid-model.ts): below
  the box in LR/RL, right of it in TB/BT, leaving the side and coming back two cells along, three cells out,
  the label under or beside the run. The box grows to `4 · loops + 1` along that side. `SelfLoop` now lays
  them the same way before the other routes, and the router's ports skip loops. The `GridFacts` special case
  for a loop on a label row goes again. An ER self-relationship (`er/cjk_feature_matrix`) needed per-box
  heights so that the loop does not end on a table's rule row.
- **Per-box widths.** `measureCells` in diagram-flowchart's render/prepare.ts makes every node a text-form box,
  the label and `nodePad.x` (1) and a border each side: label + 4 wide and lines + 2 high, whatever the shape
  (`CELL_COMPACT` in core/src/layout/units.ts). A decision is such a box with `◇` corners, no longer twice its
  label and 3. Flowcharts now take the placing path that ER already took (`Ordering.Place`, Brandes–Köpf);
  `BoxPadding` and `Diamond` keep other diagrams' shapes as they were.
- **`mixed_operators_td`.** Brandes–Köpf keeps a column free for a long edge's dummies, but the router took its
  own shortest run, not that column, and the drawing no longer read as Mermaid's. Each long edge now goes
  through its bend beside its from end (`via`, from the placement's `near`), as Mermaid runs an edge through
  its dummies.
- **`cjk_matrix`.** In LR every rank gap took the widest label of the drawing + 6, so a wide CJK label pushed
  every rank apart and the drawing fell back. Mermaid's label node sits in the rank between the edge's ends
  and the gap is that rank's own: now each gap is the widest label in it + 10 (patch and rank spacing each
  side). `Placed` also spans each label node, so a label never lacks room.
- **Crossed subgraphs.** Mermaid keeps room inside a frame where an edge from outside crosses it; a scope
  laid out under `t_crossed` keeps two cells clear all round (`ascii/subgraph_multiple_edges`).
- **Rules (a) and (b).** The ER gap rule on the uniform grid (b) goes: placing never reaches it but for
  drawings too wide to place. `Centred`'s `Over` (a) stays for the other diagram types on the uniform grid.
  The uniform grid stays as the fallback when a placed drawing is wider than the columns: 26 of 16,642 corpus
  blocks (24 flowchart, 2 ER), 43 fallbacks counting nested scopes.
- **Result.** All 236 goldens with a model still say what Mermaid says. Against Mermaid's text (exact / same
  box shapes / same box widths): flowchart 6 / 36 / 59 → 8 / 40 / 78 of 140, ER 8 / 14 / 85 → 11 / 16 / 87
  of 96. In the corpus 451 of 16,642 blocks change (flowchart 419, ER 26, requirement 4, state 2: a
  flowchart inside a state), 264 wider and 116 narrower by their widest line; `CellsTooWide` 66 → 60, none
  new; no straight routes before or after, none undrawable. Of the 30 blocks the word floor made too wide,
  7 now fit; 7 flowcharts stay wide, 6 of which Mermaid also draws wider than 80 columns; the other 16 are
  class, journey, mindmap, requirement and timeline drawings, still on the uniform grid. High-resolution
  hashes change for fixture 00 and `flowchart-200`.
- **Bytes and time** (best of 3 runs of best-of-5, before = b42dc2f5): flowchart goldens allocate 7,816 /
  16,712 / 31,912 → 7,752 / 16,712 / 33,048 bytes (median / p90 / max), per cell 46.8 → 44.8; the changes
  follow the canvas size, nothing new is allocated per drawing. Time median 36 → 32 µs, p90 240 → 199 µs.
  Hostile: LR8 56.5 → 276.6 ms and 172,848 → 275,760 bytes, now 306 rows as Mermaid's 279 (it was 161) with
  its 64 labels each on a run of its own; LR12 227.7 → 235.1 ms; TD8 21.9 → 22.9 ms; TD12 71.2 → 74.4 ms,
  748,312 → 586,184 bytes.
- **Left.** `alignLabels`, settle and straighten are not ported; ranks keep one height. The hostile LR8
  is five times slower on its taller canvas.

Lane cell-types then moves the other graph drawings off the uniform grid.

- **What Mermaid does.** Two of the five types are layered graphs in Mermaid's text output, three are not graphs:
  - *Class*: `prepare` in diagram-class's layout/prepare.ts measures each box with the cell profile (`measureBox`, a border and
    `nodePad.x` each side, label + 4) and lays the graph out layered with `routing: 'stepped'` on the grid; ascii.ts draws that
    layout, the name centred (`anchor: 'middle'`), the members at the box's left plus border and pad.
  - *Requirement*: `cellBoxView` in diagram-requirement's layout/prepare.ts makes a box `widest + 2 · (pad.x + border)` wide, the kind
    and the name centred above the divider, the body lines a blank in from the left, each value cut at 40 cells (`value` in
    layout/metrics.ts); `cellGraph` lays it out layered and stepped on the grid.
  - *Mindmap*: ascii.ts draws an outline, one row per node under its parent (`outlineRows`, shared/ascii/outline); the tree layout
    in `layoutCells` is kept only for `postLayout`, not drawn.
  - *Journey*: ascii.ts `taskRow` writes a row per task: its label, score, `●` marks and actor names, under its section's name.
  - *Timeline*: ascii.ts `lr` and `td` write the periods as columns (or rows), each with its events under it on `├─`/`└─` branches.
- **What changed.** Every graph now takes the placing path first (`Sized`, `Ordering.Place`), not only flowcharts and ER
  relationships; the gate and its two helpers go. Besides the five, state, C4, architecture and entity-only ER drawings (no
  relationship) were also on the uniform grid and move too. A class or requirement box is Mermaid's: its rows and a blank and a border
  each side (`ShapePadding` 4 for `ShapeKind.Class`), the name (annotations; a requirement's kind and name) centred over the rule, the
  members a blank in from the left. The header keeps the source lines its lowering counted (`HeaderSource`), so a requirement's name is
  above the rule, as Mermaid draws it, not below. A class box grows to 30 cells before its rows wrap, so they keep the room they had.
  Mindmap, journey and timeline keep their graph drawings, now placed per box: Mermaid's outline, rows and columns have no boxes or
  lines to read as a graph, and drawing them would be a new lowering to a text-only scene, whose shapes and links callers read today.
  Journey and timeline sections keep their frames tight (`ArrangeCompound(…, frameRoom: false)`): the layered layout's room inside a
  crossed frame comes from Mermaid's subgraphs, and Mermaid draws no frames for these.
- **Rule (a).** With no type on the uniform grid but by falling back, `Over` and `Parented` go; `Centred` keeps its half-slot
  centring and takes the extremes over every rank. No corpus block changes by it. The fallback is still needed: 72 of 16,642 blocks
  (106 layouts counting nested scopes): flowchart 24, timeline 13, class 7, journey 7, state 6, mindmap 5, ER 4, requirement 4, C4 2.
- **Goldens.** All 236 goldens with a model still say what Mermaid says, and their text is the same. Mermaid 13 pins text for these
  types in three places only: class `cardinality-past-markers` (packages/conformance/ascii/class, both charsets), journey `legend`
  and timeline `leading-periods` (conformance/src/{journey,timeline}/fixtures, both charsets); mindmap and requirement have property
  checks only. None goes into the meaning set: Diagramma rejects the class source (its `()--` lollipop relation), and the journey and
  timeline drawings are not graphs, so `GridFacts` has nothing to compare.
- **Corpus.** 1,955 of 16,642 blocks change: ER 831 (entity-only graphs, each name label + 4), class 530, requirement 236, state 140,
  mindmap 82, timeline 76, architecture 36, journey 14, C4 10; 1,540 wider and 239 narrower by their widest line (45,334 → 47,176
  columns over them), mostly by the blank each side of a class or requirement box. `CellsTooWide` 60 → 59 (the v12 ER docs' `#22` at 80
  columns now fits), none new; no straight routes (MD331) before or after; none becomes undrawable, and the v12 and v13 architecture
  docs' `#4` now draw at both widths. Viewed side by side: class `classDiagram.spec.ts#8`, state `stateDiagram-v2.spec.js#14` and `#29`,
  C4 `rel-index`, timeline `td-sections` and `leading-periods`, journey `edge case 11` and `legend`, mindmap `mindmap.spec.ts#2`,
  requirement `comment-after-close`, ER `erDiagram.spec.js#1` and `#220`, architecture `text-icons`, `ids-digits` and `architecture.md#4`.
- **Hashes.** Fixtures 01 (state), 03 (class), 05 (mindmap), 09 (requirement), 10 (journey) and 19 (C4) change their high-resolution
  hashes and sizes, each by its boxes taking their own widths and heights.
- **Bytes and time** (best of 3 rounds of best-of-5, same session, before = d4d80bfa): flowchart goldens draw the same text and allocate
  7,752 / 16,712 / 33,048 bytes before and after; time median 38 → 39 µs, p90 282 → 223 µs. The hostile inputs draw the same text and
  allocate the same; LR8 280.6 → 298.6 ms, LR12 266.5 → 257.5 ms, TD8 21.3 → 22.7 ms, TD12 68.1 → 80.7 ms, within the run-to-run spread.
- **Hostile LR8, not done.** Its time is the shared search budget (`Budget`: 4M expansions plus 16 per cell): it spends 2.2M, 2.0M of
  them in 81 whole-grid searches, 33 of which find a route. Bounding the last search to the ends' box plus 18 cells, plus half its
  span, or plus its span, gave 334, 313 and 283 ms against 356 ms in the same run, and changed the hostile drawings: LR8's edges span
  its 306 rows themselves, so a window round their ends is most of the canvas. A per-search budget by window, or fewer searches that
  cannot connect, would be the next step.
- **Left.** Mermaid's mindmap outline, journey rows and timeline columns; the class annotation on its own line above the name.

Lane cell-text draws Mermaid's three text-only outputs as text, and the class annotation on its own line.

- **What Mermaid does.**
  - *Mindmap*: diagram-mindmap's ascii.ts draws `outlineRows` (shared/ascii/outline): each node under its parent behind `├── `,
    `└── ` or `│   `, in ASCII `|-- `, `` `-- `` and `|`. When that is wider than `maxWidth`, the connectors lose their dashes. Labels
    wrap at round(clamp(`maxNodeWidth` 200, 120, 1200) / 8) = 25 cells, and a longer word is split. A front matter title is centred over
    the outline. Shapes, icons and classes are dropped with a warning, not drawn (its `droppedFeatures` list).
  - *Journey*: ascii.ts `taskRow` writes one row per task. The score column comes after the widest task name plus 2. The score is
    clamped to 0..5 (NaN is 3) and drawn as ceil(score) `●` marks, or one `○` for 0; in ASCII these are `*` and `o`. Then come the
    actors joined by `, `. A section's name goes over its tasks, with a blank row above unless it is the first row. Bands are keyed by the
    section statement as written, so a section repeated under the same name goes on without a new header.
  - *Timeline*: ascii.ts `lr` and `td` write periods as columns or rows, each with its events on `├─`/`└─` branches. A column is
    max(label, widest event + 3) cells wide, with 2 between columns, and a new band starts when the next column does not fit.
  - Journey and timeline use `maxWidth ?? 80`. All three collapse blanks in labels and wrap nothing else. A drawing wider than
    `maxWidth` is kept whole, with ASCII_TOO_WIDE.
  - *Class*: ascii.ts draws the first annotation centred on its own line above the name: `«x»` in Unicode, `<<x>>` in ASCII.
- **What changed.**
  - `CellText` collects labels, glyph runs, shapes and links, then builds a text-only scene. A lowering that draws the front matter
    title itself implements `ICaptionedSceneLowering`. Diagramma's `width` plays the part of `maxWidth`.
  - Each node, task, period and section is a `ShapeKind.Text` shape with the same links as before.
  - Connector glyphs keep their text and get strokes under them, so a raster draws lines. Score marks are one-glyph labels.
  - `Scene.OutlineGlyphs` writes the ASCII `|`, `` ` `` and `*` that Mermaid uses here.
  - `TextOnly` stops a raster from stretching strokes into the labels.
  - A text drawing wider than asked warns `CellsTooWide`, and one wider than 240 columns is `DrawingTooLarge`.
  - Mindmap shapes, icons and classes no longer refuse the cell drawing. The pixel branch is unchanged.
  - A class annotation is a header line of its own: `«x»` in both charsets, because one layout serves both.
- **Exactness.** Compared as text with mermaid@13.0.0 at 80 and 160 columns, on every corpus case both draw:
  - mindmap: 176 the same, 2 different;
  - journey: 118 the same, 4 different;
  - timeline: 198 the same, 0 different.
  The differences:
  - mindmap `edge case 42`: a lone `\r` inside a label is a line break in Mermaid.
  - journey `parser case 1`: `E: 5 %% c` scores NaN in Mermaid's model.
  - journey `line separators 3`: the actor spacing.
  Some sources that Mermaid draws empty are still `EmptyDiagram` here: an empty mindmap, a journey or timeline with nothing but
  accessibility lines.
- **Goldens.** Journey `legend` and timeline `leading-periods` join the meaning set in both charsets, from
  `mermaid-ascii-text-goldens.json`. `ascii-goldens.mjs` records them and checks them against Mermaid's fixture files. They are
  compared as exact text, not through `GridFacts`, because they are rows that Mermaid writes with no layout to choose. They are drawn at
  80 columns, Mermaid's default. The meaning set is 240 goldens, all exact: 142 flowchart (140 with a model), 96 ER and 2 text. Mindmap
  has no golden; `MindmapOutlineTests` takes Mermaid's cases from conformance/src/mindmap/ascii.spec.ts.
- **Corpus** (11,518 renders of the accepted cases at 160 and 80 columns):
  - 502 drawings change: mindmap 182, timeline 198, journey 122; 374 are narrower and 120 wider.
  - The annotation commit changes 36 class drawings, 32 of them narrower.
  - 92 renders that were refused now draw: mindmap shapes, icons and classes; titles with no tasks or periods.
  - None becomes undrawable, and there are no straight routes (MD331) before or after.
  - The uniform-grid fallback goes from 72 blocks (106 layouts) to 47 blocks (75 layouts): flowchart 24, class 7, state 6, ER 4,
    requirement 4, C4 2. The 13 timeline, 7 journey and 5 mindmap blocks are gone because these types no longer lay out a graph.
  - `CellsTooWide` goes from 59 to 46. The 15 graph warnings of these types are gone. Two are new: `timeline.md#4` (v12 docs and
    docs/syntax) at 80 columns, which Mermaid also draws wider than 80, with ASCII_TOO_WIDE.
  - Viewed side by side with Mermaid: mindmap `mindmap.md#1` and `#11`, `repeated-cost`, `deep-edges`; journey `legend`, `parser case 5`
    and `6`; timeline `leading-periods`, `timeline.md#4`.
- **Hashes.** Fixtures 05 (mindmap), 06 (timeline) and 10 (journey) change their high-resolution hashes and sizes. They now show
  labels and connector strokes instead of boxes and edges.
- **Bytes and time** (best of 3 rounds of best-of-5, before = 5d697247, same session):
  - Flowchart goldens: the same text and the same bytes (7,752 / 16,712 / 33,048); time median 31 → 32 µs, p90 197 → 197 µs.
  - Hostile inputs: the same text and the same bytes; LR8 244.9 → 245.0 ms, LR12 220.7 → 214.9 ms, TD8 21.1 → 20.9 ms,
    TD12 69.4 → 66.7 ms.
  - Text types draw with fewer bytes and in less time:
    - journey `legend`: 33,088 → 17,544 bytes, 0.25 → 0.05 ms;
    - timeline `leading-periods`: 25,672 → 10,776 bytes, 0.27 → 0.03 ms;
    - mindmap `mindmap.md#1`: 57,608 → 31,864 bytes, 0.49 → 0.07 ms.
- **Left.**
  - Class lollipop and two-way relations on the cell path (`Port "1" ()-- "1..*" Plug`). This needs:
    - markers at both ends, past which Mermaid puts the cardinalities;
    - the interface as bare text;
    - Mermaid's legend key;
    - a class mode in `ascii-goldens.mjs` and `GridFacts` for `cardinality-past-markers`.
  - The remaining 47 fallback blocks.
  - The four text differences above.

Lane cell-class draws class relations on the cell path as Mermaid 13's text output does, and reads relation markers as its lexer does.

- **What Mermaid does.**
  - *Ends* (diagram-class's ascii/edges.ts, `endpoints`): on the cell next to each box, that end's marker: aggregation `◇`, composition
    `◆`, extension an open triangle pointing into the box, dependency the arrowhead, lollipop `○`; in ASCII `O * T ^v<> o`. Every end but
    a lollipop's has a tee on the box border.
  - *Multiplicities* (`endLabels` in core/src/layout/layered/index.ts, with the cell engine's `endLabelAlong` 0 and `endLabelAcross` 1):
    one cell along the line past a start that has a marker, always one past the end, and one blank across the line. The side is the
    one away from the route's first turn. A taken cell pushes the label further out, a box makes that side unusable, and the side with
    the smaller push wins. When an edge has both, the layout keeps its ranks at least 6 apart (`graphSpacing`'s `minRank`).
  - *Lollipop*: `A ()-- B` with no other marker makes `A` an interface (parser.ts, model.ts `addRelation`). It is a borderless node: its
    name, with a blank between it and the circle.
  - *Key* (ascii.ts, `markerKey` and `crossingKey`): the drawing, a blank row, then one line per marker kind drawn, in the order the
    relations draw them: `─◇ aggregation (whole)`, `─◆ composition (owner)`, `─○ lollipop interface`, `─▷ inheritance` or `realization`,
    `─► association` or `dependency`, on `┄` when dashed (`-O`, `.T` in ASCII). Then, for each cell two relations share, `× (row,col) A to
    B (label)`, numbered from one in the whole text, title included; the cell itself is drawn `×`. The `maxWidth` warning counts the
    drawing only.
  - *Lexer* (parser/rules.ts): each marker is a token of its own that takes the blanks before it: `<|` or `|>` (extension), `()`, `*`,
    `<` or `>` (dependency), and `o\b`. So `A () -- B`, `A -- o B` and `A >-- B` are relations, `Ao-- B` relates `Ao`, and
    `Port "1" ()-- "1..*" Plug` is accepted.
- **What changed.**
  - Class lowering on cells keeps both ends (`Edge.FromMarker`, `ToMarker`) and both multiplicities. The `NotRendered` refusal for
    two-way and lollipop relations and the `1 → *: label` fold are gone. A relation is ranked from its first class to its second, as
    Mermaid does; the pixel branch is unchanged.
  - `GraphLayout.PlaceMultiplicities` (GraphLayout.EndLabels.cs) ports `endLabelAt` onto the router once the routes are final. Line cells
    also count as taken, so a multiplicity never breaks a line. The positions sit in the layout's scratch, and the bounds include them.
    A relation across a namespace frame keeps its ends through a side table, so no other graph's boundary edge grows.
  - `CellCanvas.ClassEnds` draws the markers and tees. A tee that meets a compartment rule joins it (`┼`).
  - `ClassKey` writes the key under the drawing, after the title, and turns each shared cell into `×`. `Scene.ClassGlyphs` writes
    `◇` as `O` and the triangles as `T` in ASCII. Trailing blank rows of the drawing are dropped before the key, as Mermaid does.
  - `ClassSyntaxParser.RelationOperator` follows the lexer rules above.
- **Goldens.** Class `cardinality-past-markers` joins the meaning set in both charsets, from `mermaid-ascii-class-goldens.json`.
  `ascii-goldens.mjs` records it from Mermaid's prepared class view and checks it against Mermaid's fixture files. It is compared through
  a class mode of `GridFacts` (`Read(drawing, cls: true)`), not as exact text: Mermaid draws every class with its two empty
  compartments and places by its own layered layout. The class mode reads:
  - the key lines and crossings;
  - each box with its annotation and members, an ASCII compartment rule as one box;
  - interfaces;
  - each relation with each end's mark and multiplicity, its stroke and its label.
  The meaning set is 242 goldens, all exact: 142 flowchart (140 with a model), 96 ER, 2 text and 2 class. The other class specs in
  conformance/src/class/ascii.spec.ts were viewed side by side: `two-way-and-lollipop`, `order` and `handdrawn/default` (crossings).
- **Corpus** (16,642 renders of 8,321 sources at 160 and 80 columns):
  - 96 class drawings change and nothing else. 26 are wider and 10 narrower; 86 are taller (the key and the multiplicities' room). 94
    have a key.
  - 10 renders that were refused now draw: `classDiagram.spec.ts#351` and `#355`, `classDiagram.md#15`, `#16` and `#17`.
  - None becomes undrawable, `CellsTooWide` stays 46, and there are no straight routes (MD331) before or after.
  - The uniform-grid fallback stays at 47 blocks: flowchart 24, class 7, state 6, ER 4, requirement 4, C4 2.
  - Viewed: `classDiagram.md#2`, `#17`, `classDiagram.spec.ts#290`, `#355`, `grid-layout.md#4`.
  - Conformance: 4/1/3 mismatches and error positions 2561 / 1957, unchanged.
- **Hashes.** Fixture 03 (class) changes its high-resolution hashes and height: the key's names are below the drawing. The raster font
  has no `─` or marker glyph, so a raster shows the key's names only.
- **Bytes and time** (best of 3 rounds of best-of-5, before = 9a1ddbce, same session):
  - Flowchart goldens: the same text and the same bytes (7,752 / 16,712 / 33,048); time median 30 → 32 µs, p90 198 → 205 µs.
  - ER and text goldens: the same text and the same bytes.
  - Hostile inputs: the same text and the same bytes; LR8 252.8 → 252.8 ms, LR12 224.4 → 224.5 ms, TD8 21.2 → 21.2 ms,
    TD12 67.8 → 67.6 ms.
  - Class: `order` 6,824 → 12,640 bytes, 0.03 → 0.05 ms, for the multiplicities, the tees and the key. `cardinality-past-markers` (75,016
    bytes, 0.24 ms) and `two-way-and-lollipop` (55,848 bytes, 0.17 ms) were refused before. `handdrawn/default` was `DrawingTooLarge`
    after 13.8 ms; it now draws in 1.6 ms with 63,392 bytes.
- **Left.**
  - Mermaid draws a class's attribute and method compartments even when empty; Diagramma leaves them out.
  - A namespace drawing has blank rows above it, and a member row can be drawn over the bottom border of a box whose relations cross a
    namespace frame (`handdrawn/default`'s `+eat()*`); both predate this lane.
  - A note's edge is not counted in crossings; Mermaid counts it.
  - Mermaid's horizontal arrowheads are `◄ ►`; the drawing keeps Diagramma's `◀ ▶` (the key writes `►`).
  - The 47 fallback blocks.

Lane class-cells draws a class box with Mermaid 13's compartments and fixes what cell-class left.

- **What Mermaid does.**
  - *Compartments* (`measureBox` in diagram-class's layout/box.ts, with the cell profile's border 1 and `nodePad.y` 0): the header
    (the first annotation, then the name), then an attributes and a methods compartment, each under a rule. A compartment with no member
    is `border + 1 + 2P` = 2 rows, its rule and one blank row; with members it is its rule and a row per member. A class with no member
    at all is 7 rows. `model.ts` `addMember` puts a method (its kind) in the methods list whatever its order in the source.
    `class.hideEmptyMembersBox` leaves each empty compartment out, so a class with no member is a 3-row box.
  - *Heads* (`endGlyph` in ascii/edges.ts): a dependency or association end is `sideOf(glyphs.head, into)`, and core/src/ascii/glyphs.ts
    has `head: '▲▼◄►'` in Unicode and `'^v<>'` in ASCII.
  - *Trimming* (`finish` and `trimmed` in shared/ascii/diagram.ts): the drawing starts at its first drawn row and its leftmost drawn
    column, and ends at its last drawn row.
  - *Note edges* (`noteViews` in layout/prepare.ts puts each note's edge, `note>:<id>`, before the relations; `drawEdges` runs
    `trackCrossings` over all of them): a cell a note's edge shares with a relation is a crossing, keyed `note0 to Class`, the note
    edge's source first.
- **What changed.**
  - The cell lowering keeps a class's methods apart from its attributes and builds the label as header, attributes, methods, an empty
    compartment a blank line. `Node.MethodSource` says where the methods start among the source lines; the layout wraps the lines and
    records where they start among the wrapped ones (`MethodLines`), each rule takes a row (`RuleRows`), and `CellCanvas` draws the
    second rule. The raster strokes it too, read from the drawing's left border.
  - An edge end on a class box's side moves off a compartment rule onto the row under it, where the ends are two apart; the end that
    moves in line with the other end does not move onto a rule. One requirement drawing changes by this (`requirementDiagram.md#6`,
    whose edge left on its rule).
  - *`+eat()*` over the bottom border.* A class diagram with namespaces lays its top level out in `LayoutVariable`, which wrapped a
    class's lines but never placed its rule nor gave it a row: the box was its lines + 2 rows high while the drawing put a rule in it, so
    the last member landed on the bottom border. `ClassRules` now places the rules as the layered layout does and the box takes their
    rows.
  - *Blank rows above a namespace drawing.* `LayoutVariable` keeps a two-cell margin round its canvas to route in, and `NoteLayout`
    two more above the drawing it puts notes beside: four blank rows in `handdrawn/default`. A class drawing is now cropped as Mermaid
    trims it (`CellCanvas.Cropped`), after the notes and before the key; the margin stays where a route uses it. Flowchart, state and
    ER drawings with subgraphs keep their margin, so their golden text is unchanged.
  - A class end's arrowhead across the flow is `◄ ►`; `Put`, a raster and the ASCII charset read them as heads. Flowchart, ER and
    sequence heads stay `◀ ▶`.
  - `ClassKey` tracks note edges first, then relations, names a note edge `note<i> to <class>`, and keys a drawing whose relations and
    notes together could cross.
  - `HeaderSource` and `WrapWidth` of a graph node are shorts, so the two new fields leave a node the size it was.
- **Goldens.** Both `cardinality-past-markers` goldens still say what Mermaid says. `ClassGolden_DrawsMermaid13sBoxes` now also
  compares their boxes cell for cell, as a set with the tees taken off the borders: all ten are Mermaid's. As text they still differ by
  the layout: Mermaid packs the top row 2–3 columns apart where Diagramma keeps 4–5, sets `Port` two rows lower so its `○` sits on the
  boxes' bottom row, puts every relation label on one row (Diagramma's `holds`, `has` and `is` are a row lower than `fits`), runs `waits
  in` two rows below `Ticket` (three here), and puts a tee left of a box's middle where Diagramma puts it right of it (`Pond`, `Queue`).
  The meaning set is 242 goldens, all exact. `GridFacts` is unchanged and reads Mermaid's drawings as before.
- **Corpus** (17,936 renders of 8,968 distinct accepted sources at 160 and 80 columns, this lane's corpus: mermaid13-corpus.json, the docs
  and the fixtures of `meaning-sources.mjs`):
  - 692 renders change: class 690 and requirement 2. None is wider, 264 are narrower (the crop), 438 taller (the compartments) and 220
    shorter (the crop).
  - None becomes undrawable, none draws that did not, `CellsTooWide` stays 50 (none new, none gone), no straight routes (MD331) before
    or after.
  - No corpus note edge crosses a relation; `ClassCellCompartmentTests` has one that does.
  - Viewed before and after: `classDiagram.md#2`, `classDiagram.spec.ts#355`, `grid-layout.md#4`, `requirementDiagram.md#6`,
    `namespace-compatibility.json#long-name` at 80, `handdrawn/default` and `cardinality-past-markers` beside Mermaid's.
- **Uniform-grid fallback, not changed.** 55 blocks of this corpus (90 layouts) fall back: flowchart 29 (14 `flowchart`, 15 swimlane),
  class 9, state 6, ER 4, requirement 4, C4 3. Every one falls back for one cause: the placed drawing is wider than its columns.
  By where: 23 top-level drawings, 4 more that are too wide at 240 columns as well (C4 `every-macro`, class `classDiagram.spec.ts#31`),
  and 28 nested scopes, a namespace, subgraph or swimlane laid out in the narrower width `ArrangeCompound` gives it. Mermaid's own
  drawing is wider than the columns too in 37 of the 55, and fits in 18. Placing those 18 would mean drawing wider than asked (as
  Mermaid does, with `CellsTooWide`) instead of shrinking, or a nested scope's width that is not a share of its parent's: neither is
  done here.
- **Hashes.** Fixture 03 (class) changes its high-resolution hashes and height (280 → 380 rows at the default cell size): both
  compartments, each under a stroked rule.
- **Bytes and time** (best of 3 alternating rounds of best-of-5, same session, no other load, before = 18aa91cd; ledger
  `ours-lane-classcells.json`):

  | Inputs | Bytes before → after | Time before → after |
  | --- | --- | --- |
  | 142 flowchart goldens | 7,752 / 16,712 / 33,048 (median / p90 / max), the same; same text | median 33 → 33 µs, p90 218 → 217 µs |
  | 96 ER and 2 text goldens | 7,264 / 16,472 / 40,000, the same; same text | median 27 → 27 µs, p90 102 → 92 µs |
  | hostile LR8 | 275,760 → 275,760; same text | 243.4 → 246.6 ms |
  | hostile LR12 | 579,856 → 579,856; same text | 216.5 → 220.7 ms |
  | hostile TD8 | 199,320 → 199,320; same text | 20.9 → 21.3 ms |
  | hostile TD12 | 586,184 → 586,184; same text | 67.2 → 68.9 ms |
  | class `cardinality-past-markers` | 75,016 → 101,632 | 0.24 → 0.46 ms |
  | class `two-way-and-lollipop` | 55,848 → 86,928 | 0.18 → 0.38 ms |
  | class `order` | 12,640 → 17,040 | 0.05 → 0.07 ms |
  | class `handdrawn/default` | 63,392 → 89,448 | 1.58 → 2.19 ms |

  The hostile times are within the run-to-run spread. Class drawings grow with their canvas: every box is 2 to 4 rows taller, so the
  router searches a larger grid and the scene holds more cells; nothing new is allocated per drawing but the cropped scene of a drawing
  that has a margin to drop.
- **Left.**
  - The class goldens' layout differences above (column gaps, the interface's row, the label row, a tee's side of the middle).
  - Mermaid draws `+eat()*` as `+eat()` in italics, an abstract method's marker read as a style; the cell drawing keeps the `*`, which
    plain text could not show otherwise.
  - A note stands beside the drawing, not in Mermaid's layered layout, so its edge crosses relations where Mermaid's would not.
  - The fallback blocks above.

Lane scope-width fits drawings that fell back to the uniform grid the way Mermaid 13's text layout fits them.

- **What Mermaid does.**
  - *Groups* (`compoundLayout` in core/src/layout/layered/compound.ts): each group is laid out on its own, in its own direction, at
    its own size, and placed in its parent as one box. A group gets no share of its parent's width.
  - *Width* (`layered`, `tighten` and `grown` in core/src/layout/layered/index.ts): `ascii.maxWidth` becomes the layout's
    `availableWidth`. A layout wider than that is laid out again tightly: node spacing × 0.5 (`TIGHT_NODE`), rank spacing × 0.75
    (`TIGHT_RANK`) and group padding × 0.6 (`TIGHT_PAD`). On the grid each length stays a whole cell (`scale` in grid.ts), so the cell
    profile's node spacing 2 and rank spacing 4 (core/src/layout/units.ts) become 1 and 3. The tight layout is kept when it is narrower.
    Under the turn breakpoint an LR or RL layout is then also laid out TB. The output is never cropped: `ASCII_TOO_WIDE` says when it
    still does not fit.
  - *Margin* (`finish` and `trimmed` in shared/src/ascii/diagram.ts): the blank margin is trimmed off the text, so it never keeps a
    drawing from fitting.
- **What changed** (all in GraphLayout.cs and GraphLayout.CompoundLayout.cs; nothing outside the cell layout files).
  - *Tight placement.* `ArrangeIn` places a drawing that does not fit a second time with tight gaps before it falls back to the uniform
    grid. Two boxes of a rank are a cell closer (`TightNode`, in half cells). An LR graph's ranks are a cell closer, and so are both
    sides of a label (`TightRank`). The edge spacing is unchanged, as in Mermaid. When the loose placement is wider, taller or larger than
    a tight one could save, the tight attempt is skipped (`t_tightShort`). So a drawing that ends on the uniform grid allocates what it
    did before.
  - *A scope's own width.* `ArrangeCompound`'s `Scope` lays a subgraph out at its share of the scope, as before. If that subgraph falls
    back to the uniform grid, or does not draw at all, it is laid out again with the most it could take: the scope's columns less five
    for each plain column and nine for each other group. It keeps that drawing when the drawing is placed and wider than its share. If the
    scope then does not fit round its widened subgraphs, every subgraph takes its share again, recursively with no widening
    (`widen: false`), so the drawing is the one it was before.
  - *Margin.* `LayoutVariable` keeps its two-cell margin across unless the drawing fits only without it. Then the margin narrows, down
    to none. A drawing that fits with the margin is unchanged.
- **Fallbacks** (the corpus of lane class-cells, built again from mermaid13-corpus.json and `meaning-sources.mjs`: 9,090 accepted
  sources, 18,180 renders at 160 and 80 columns). Before, 55 renders (90 layouts) fell back, as lane class-cells found; after, 44
  renders (71 layouts):

  | Type | Before | After |
  | --- | --- | --- |
  | flowchart | 14 | 13 |
  | swimlane | 15 | 9 |
  | class | 9 | 7 |
  | state | 6 | 6 |
  | ER | 4 | 3 |
  | requirement | 4 | 4 |
  | C4 | 3 | 2 |

  | Cause | Before | After |
  | --- | --- | --- |
  | top-level drawing too wide | 23 | 21 |
  | still too wide at 240 columns (C4 `every-macro`, class `classDiagram.spec.ts#31`) | 4 | 4 |
  | nested scope too wide for its share | 28 | 19 |

- **The renders Mermaid fits.** Mermaid's own drawing (format `ascii`, `maxWidth` the same columns) fits 19 of the 55 by this count; lane
  class-cells counted 18, and `swimlanes.md#1` and `#8` at 160 are exactly 160 wide. Ten now fit:
  - nested: `classDiagram.spec.ts#344`@160, `entityRelationshipDiagram.md#15`@80 (it drew at 78 before, with a `CellsTooWide` it no
    longer has), `swimlanes.md#6`@80, `#7`@160, `#10`@80 (by the margin), `#11`@160, `swimlane-expanded.mmd`@160 and its copy in
    `mermaid13-headers.json`@160;
  - top level, by the tight placement: `classDiagram.spec.ts#30`@80 (79 columns, now Mermaid's drawing cell for cell) and
    `new-diagram-parser.md#1`@160 (163 with `CellsTooWide` → 159; Mermaid's is 158).

  One that Mermaid does not fit now fits too: `c4-boundaries.mmd`@80 is the same drawing, 75 wide, without its `CellsTooWide`.
  Nine still fall back:
  - `stateDiagram.md#17` and the docs copy `#14`@160: Mermaid draws the three concurrent regions between dashed dividers. Diagramma
    frames each region, so each frame and the gaps between them take 4 cells more than Mermaid's dividers do.
  - `swimlanes.md#1` and `#8`@160: the compound top level gives every gap between lanes the room of the widest edge label in it (23
    columns for `Needs code change`). Mermaid gives each gap only its own labels' room.
  - `layout-makers-guide.md#1`@160, `repo-layout.md#1`@80, `requirementDiagram.md#5`@80, `erDiagram.spec.js#523`@80 and C4
    `every-macro`@160: top-level layouts still too wide when placed tightly. Mermaid's boxes are narrower here (it wraps the long
    entity name of `#523`, and its C4 and requirement boxes are smaller); these are layout differences, not width allocation.
- **Diagnostics.** `CellsTooWide`: 51 → 50 renders. Three lose it (`new-diagram-parser.md#1`@160, `entityRelationshipDiagram.md#15`@80,
  `c4-boundaries.mmd`@80). `architecture.spec.ts#7` at 160 and 80 gains it: it was undrawable and now draws at 168. Straight routes
  (MD331): 0 before and after. Nothing becomes undrawable; drawn renders go from 8,272 to 8,274.
- **Corpus.** 11 renders change text and 2 more lose their warning only:
  - swimlane 6: `swimlanes.md#6`, `#7`, `#10`, `#11`, `swimlane-expanded.mmd`, `mermaid13-headers.json#swimlane`;
  - class 2: `classDiagram.spec.ts#30`, `#344`;
  - architecture 2: `architecture.spec.ts#7` at both widths;
  - flowchart 1: `new-diagram-parser.md#1`.

  9 are wider (the widened subgraphs, still within their columns) and 2 are narrower (the tight placements).
  Viewed side by side with Mermaid's: `swimlanes.md#6`@80, `classDiagram.spec.ts#30`@80 and `#344`@160, `new-diagram-parser.md#1`@160,
  `swimlane-expanded.mmd`@160 (Fulfillment now runs LR in one row, as Mermaid's does) and `stateDiagram.md#17`@160. Also viewed:
  `architecture.spec.ts#7`@80.
- **Goldens and gates.** Flowchart, ER, class and text goldens have the same text and bytes. The meaning set is 242, all exact.
  Conformance: 4/1/3 mismatches, 0 statuses changed, error positions 2561 / 2372. Meaning corpus: 23 known and 35 acceptance
  differences, unchanged. No raster hash changes.
- **Bytes and time** (best of 3 alternating rounds of best-of-5, hostile 6 rounds, same session, other agent idle, before = 24255127;
  ledger `ours-lane-scope.json`):

  | Inputs | Bytes before → after | Time before → after |
  | --- | --- | --- |
  | 142 flowchart goldens | 8,096 / 17,280 / 33,048 (median / p90 / max), the same; same text | median 17 → 18 µs, p90 172 → 173 µs |
  | 96 ER and 2 text goldens | 7,264 / 16,472 / 40,000, the same; same text | median 27 → 27 µs, p90 89 → 90 µs |
  | hostile LR8 | 275,760 → 275,760; same text | 250.5 → 247.2 ms |
  | hostile LR12 | 579,856 → 579,856; same text | 222.2 → 226.5 ms |
  | hostile TD8 | 199,320 → 199,320; same text | 21.3 → 21.0 ms |
  | hostile TD12 | 586,184 → 586,184; same text | 67.8 → 68.1 ms |
  | class `cardinality-past-markers`, `two-way-and-lollipop`, `order`, `handdrawn/default` | the same; same text | 0.46 / 0.38 / 0.07 / 2.21 ms, the same |

  The hostile times are within the run-to-run spread. Nothing new is allocated for a drawing that does not take a new path. A drawing
  that now fits by the tight placement or by widening pays for the layouts it tries, as each attempt already did.
- **Left.**
  - The nine renders above that Mermaid fits.
  - Group padding × 0.6 (`TIGHT_PAD`) is not ported: a scope's frame keeps its room.
  - Only the scope that does not fit is tightened; Mermaid tightens the whole layout.
  - The 35 fallback renders that Mermaid's own drawing does not fit either keep the uniform grid, as ruled.

Lane scope-width-2 then tightens a graph with subgraphs as a whole, gives each top-level gap its own labels' room, and draws
concurrent state regions as Mermaid 13's text output does.

- **What Mermaid does.**
  - *Tightening* (`layered`, `tighten` and `grown` in core/src/layout/layered/index.ts): `tighten` lays the whole graph out loose and,
    when that is wider than `availableWidth`, again with `tight` set, keeping the tight model when it is narrower. `tight` reaches every
    group of the one compound run: `compoundNodes` scales each group's padding by `TIGHT_PAD` (0.6) and `layeredOptions` the node and
    rank spacing by 0.5 and 0.75. On the grid `scaled` is the grid's `scale` (grid.ts): `max(cell, edgeOn(v × by))`, so the cell
    profile's group padding of 1 (`groupPad`, core/src/layout/units.ts) stays 1. When the tight layout is still too wide and the budget
    is under `turnBreakpoint` (80 cells in the cell profile), `layered` tightens the graph TB too and keeps the narrower; this is the
    text path, as `ascii.maxWidth` is the `availableWidth`.
  - *Labels between groups*: an edge label is a node in the rank between its ends, so each gap is as wide as its own labels.
  - *Regions* (diagram-state's layout/prepare.ts `groupPadding`, layout/layout.ts `stretchRegions`, ascii.ts `dividers` and
    `frameGroups`): a composite split into regions has no padding (its title on the grid's border row); each region has the group
    padding and a frame cell that is never drawn; regions sit the node spacing apart, across the composite's flow; a divider runs half
    way between two (`Math.round`), from under the composite's top border to above its bottom one, in `glyphs.dotted` (`┆`/`┄`, `:`/`.`).
- **What changed** (GraphLayout.cs, GraphLayout.CompoundLayout.cs, CellCanvas.cs, StateLowering.cs).
  - *The whole layout tight.* `ArrangeCompound` lays the graph out loose; when it does not draw, or a scope of it draws on the uniform
    grid, it is laid out again with every scope tight from the start (`t_tight`): `ArrangeIn` places tightly at once, and
    `LayoutVariable` takes a cell off each gap and row gap (two round a label), as `TightNode` and `TightRank` do. The tight drawing is
    kept when it draws with fewer scopes on the uniform grid, else the loose one is laid out again. A scope with content or ports that
    does not fit is tried tightly too (`TightVariable`). The LR→TB turn under 80 columns goes through the same loose-then-tight step, as
    `layered` does.
  - *Group padding.* `TightPad` is `TIGHT_PAD` in whole cells, at least one: the one cell of padding inside a frame stays one, as on
    Mermaid's grid. Mermaid's tight pass also lifts a titled group's top padding from 0 to 1 cell (`scale` never gives less than a
    cell); Diagramma's titles are on a row of their own inside the frame, so that is not copied.
  - *Label room per gap.* At the top level of a graph with subgraphs each gap between LR columns is as wide as the labels in it
    (`GapRoom`: a label goes in the gap in the middle of its edge's, as Mermaid's label node), and the subgraphs' shares are
    reckoned from the same gaps. When the routes do not fit that, every gap takes the widest label's room, as before.
  - *Regions.* Concurrent regions (all of a scope's nodes, with no edge between them at that level) are laid out with no frame and no
    margin across, a cell of padding, 4 cells apart, and a dashed divider half way; the composite drops its top padding row
    (`Node.Split`) so the dividers run from under its title to its bottom border. Regions that do not fit so are framed as before.
  - The node's six flags share one byte (`NodeFlags`), so the two new ones add nothing to a drawing's allocation.
- **Fallbacks** (the same corpus: 18,176 renders of mermaid13-corpus.json and `meaning-sources.mjs` at 160 and 80; the probe counts
  `t_uniformGrid` over every attempt of a render, as before). 44 renders (71 layouts) → 42 renders (72 layouts):

  | Type | Before | After |
  | --- | --- | --- |
  | flowchart | 13 | 13 |
  | swimlane | 9 | 9 |
  | class | 7 | 7 |
  | state | 6 | 4 |
  | ER | 3 | 3 |
  | requirement | 4 | 4 |
  | C4 | 2 | 2 |

  | Cause | Before | After |
  | --- | --- | --- |
  | top-level drawing too wide | 21 | 21 |
  | still too wide at 240 columns | 4 | 4 |
  | nested scope too wide for its share | 19 | 17 |

  Out: `stateDiagram.md#17`@160 and its docs copy `#14`@160 (regions), `swimlanes.md#1`@160 and `#8`@160 (both need the whole layout
  tight and the gaps per label; with only the gaps they still fall back). In: `swimlanes.md#1`@80, whose two layouts are its failed
  80-column attempt (the drawing kept is placed, at 169 columns rather than 187, `CellsTooWide` as before), and `swimlanes.md#8`@80,
  which now fits in 79 columns on the uniform grid with its words broken, as the last attempt breaks them (`t_breakWords`), instead of
  a placed drawing 180 wide with `CellsTooWide`. Mermaid draws `#8`@80 158 wide with `ASCII_TOO_WIDE`.
- **The renders Mermaid fits.** Of the nine scope-width left, four now fit: `stateDiagram.md#17` and `#14`@160 (104 columns; Mermaid
  138), `swimlanes.md#1`@160 (159; Mermaid 160) and `#8`@160 (160; Mermaid 160). Five do not, for the reasons scope-width gave: their
  top-level layouts are not compound, so they were already tightened as a whole, and Mermaid's boxes are narrower
  (`layout-makers-guide.md#1`@160, `repo-layout.md#1`@80, `requirementDiagram.md#5`@80, `erDiagram.spec.js#523`@80, C4
  `every-macro`@160).
- **Diagnostics.** `CellsTooWide` 50 → 49 renders (`swimlanes.md#8`@80 loses it). Straight routes (MD331): 0 before and after. Drawn
  renders 8,274 before and after; nothing becomes undrawable.
- **Corpus.** 34 renders change text, none only its diagnostics:
  - state 22: all 11 sources with concurrent regions, at both widths (`stateDiagram-colorIndex.spec.ts#3`, `#5`, `#6`, `#7`,
    `stateDiagram-v2.spec.js#22`, `#23`, `stateDiagram.spec.js#22`, `#23`, `stateDiagram.md#17`, docs `#14`, and
    `fixtures/Completion/state.json#concurrent`), each 8–16 columns narrower;
  - swimlane 8: `swimlanes.md#1`, `#4`, `#8`, `#11` at both widths;
  - flowchart 4: `flowchart.md#7` and `#8` at both widths (133 → 127: the gap before `Storage` holds no label and is 5 wide, Mermaid's 6).

  Viewed beside Mermaid's: `flowchart.md#7`@160, `swimlanes.md#1`@160 and @80, `#4`@160, `#8`@160 and @80, `#11`@160,
  `stateDiagram.md#17`@160, `stateDiagram-colorIndex.spec.ts#3`@160 and `state.json#concurrent`@160 in Unicode and ASCII (its regions
  and dividers now fall in Mermaid's columns, cell for cell), and two made-up sources: regions under `direction LR` (stacked, with a
  `┄` divider) and an edge from outside into a region.
- **Goldens and gates.** No golden changes: the 142 flowchart, 96 ER, 15 text and 2 class goldens have the same text, and the same bytes.
  The meaning set is 242, all exact. Conformance: 4/1/3 mismatches, 0 statuses changed, error positions 2561 / 2472. Meaning corpus: 23
  known and 35 acceptance differences, unchanged. No raster hash changes. Full suite 28,308 passed; node tests 208 passed, 3 skipped;
  `support-matrix.mjs` current.
- **Bytes and time** (best of 3 alternating rounds of best-of-5, hostile 6 rounds, same session, machine idle; before = 88c9b37f; ledger
  `ours-lane-scope2.json`):

  | Inputs | Bytes before → after | Time before → after |
  | --- | --- | --- |
  | 142 flowchart goldens | 8,168 / 16,712 / 33,048 (median / p90 / max), the same; same text | median 50 → 51 µs, p90 296 → 301 µs |
  | 96 ER and 15 text goldens | 7,304 / 18,232 / 46,712, the same; same text | median 42 → 42 µs, p90 168 → 164 µs |
  | 2 class goldens (`cardinality-past-markers`) | 101,632, the same; same text | 0.61 / 0.55 ms, the same |
  | hostile LR8 | 275,760 → 275,760; same text | 201.3 → 203.2 ms |
  | hostile LR12 | 579,856 → 579,856; same text | 176.9 → 179.6 ms |
  | hostile TD8 | 199,320 → 199,320; same text | 17.2 → 17.1 ms |
  | hostile TD12 | 586,184 → 586,184; same text | 54.6 → 54.6 ms |

  The times are within the run-to-run spread. The gaps' room is kept for the thread (`t_gaps`); a drawing that does not take a new path
  allocates what it did, and one that now tries the whole layout tightly pays for that attempt.
- **Left.**
  - The five renders above that Mermaid fits and Diagramma does not.
  - A split composite's title is on its own row inside the frame, not on the border, so its dividers start a row lower than Mermaid's;
    a horizontal divider (regions stacked where a transition crosses into the composite under `direction LR`) stops a cell short of each side.

Lane break-last then keeps a word whole when breaking it is the only way a graph with subgraphs fits, as ruled: Mermaid 13 draws such
a graph too wide (`ASCII_TOO_WIDE`), so Diagramma draws it wider, placed, with `CellsTooWide`.

- **Cause.** `swimlanes.md#8`@80 did not reach the last attempt (`t_breakWords`) at all. With the whole layout tight, each lane drew on
  the uniform grid at its share, narrower than `application`, and `ArrangeGrid` caps a box's word room at the width it is given
  (`Math.Min(words, width)`), so `application` broke inside the lane and the first attempt fitted in 79 columns.
- **What changed** (GraphLayout.cs). The uniform grid fails when its longest word is wider than its width but no wider than the
  columns of the outermost graph with subgraphs (`t_columns`, set by `ArrangeCompound`), unless `t_breakWords` is set; it sets
  `t_wordsWidened`. The render then goes on as for any drawing too wide: `DrawWider` places it at its own width with `CellsTooWide`,
  and only when that fails too does the last attempt break words. A word wider than all the columns still breaks where it did, as
  Mermaid wraps such a word, and a graph without subgraphs is unchanged: `erDiagram.spec.js#523`@80 keeps its 80 columns with its
  long entity name broken (Mermaid draws it 56 wide, the name wrapped inside words).
- **Corpus** (the same 18,178 renders; two more than scope-width-2 counted). One render changes: `swimlanes.md#8`@80, 79 → 168
  columns, placed, every word whole, with `CellsTooWide` (Mermaid: 158, `ASCII_TOO_WIDE`). It is 168 rather than the 180 it was before
  scope-width-2 because that lane's per-gap label room narrowed the placed drawing itself; at 168 columns and more it was 168 before
  this lane as well. Fallback renders 42 → 42 (layouts 72 → 69: `#8`@80 keeps the two of its failed 80-column attempt), `CellsTooWide`
  49 → 50 renders, MD331 0 → 0, drawn 8,274 → 8,274.
- **Goldens and gates.** No golden changes: the 142 flowchart, 96 ER, 15 text and 2 class goldens have the same text and the same
  bytes; the meaning set is 242, all exact. Conformance: accepts-invalid 1, rejects-valid 1, no-scene 3, 0 statuses changed, error
  positions 2564 / 2564. Meaning corpus: 23 known and 35 acceptance differences, unchanged. Full suite 28,443 passed; node tests 210
  passed, 3 skipped; `support-matrix.mjs` current.

### Phases

1. **Foundation** (shared, S–M):
   - the arms glyph table with Unicode and ASCII;
   - `CellCharset` and `CellOptions`;
   - end kinds and strokes on `Link` (thick, dotted, circle, cross);
   - word wrap without mid-word splits or failures;
   - the pooled cell buffer;
   - the grid reader with the meaning check on the 142 goldens.

   *Users get* ASCII output for all 22 drawn types. The 14 style-only goldens are
   fixed, and labels stop breaking mid-word.
2. **Router** (shared, L): the A* repair router with no sibling merging, labels on their
   own line, and frames and titles as walls. This goes into `GraphLayout`.
   *Users get* flowchart, class, state, ER, requirement, C4, architecture and mindmap
   drawings that keep every edge distinct. From the classification: 54 of the 68
   failing goldens need the router. With phase 1, 67 of the 68 have only causes these
   two phases address.
3. **Width and limits** (S–M):
   - never fail for width: fold LR→TB, then warn;
   - shared size caps, work budget and nesting depth;
   - content-width charts.

   *Users get* large and nested diagrams that draw instead of failing.
4. **Per-type completeness** (M each): sequence, gantt, class and state details,
   architecture text.
5. **The 12 pixel-only types** (S to L): the tree-like types first (info, treeview,
   ishikawa), then the router users (usecase, agentflow, json), then the rest. Railroad
   is last.

**Minimum for 1.0, if terminal text goes in:** phases 1 and 2, plus the width part of
phase 3. Without the router, a third of flowchart drawings say something different from
the source (33 of 140 goldens merge edges). The rest can wait. The 12 undrawn types can
stay "pixels only", as STRUCTURE.md already marks them.

### Risks

**Real:**

- The router is a new algorithm with a quality tail. Upstream needed 678 lines plus a
  grid-aware layout, and still reports `ASCII_ROUTE` on 5 of 20 state docs sources.
- Public coordinates change: `SceneShape`, `SceneStroke`, `Arrow` and `Link` are public
  records. Any host that reads cell geometry sees new numbers. Decide before 1.0 whether
  those records are part of the contract.
- Changing width from failure to warning changes what `Render` returns for existing
  callers.
- Reusing `LayeredGraph` in cell units is unverified.

**Not real (measured):**

- wide and combining characters: all such goldens pass;
- allocation: no per-cell strings, about 8 KB per render;
- speed: 18 µs median;
- an ASCII charset: one table, because 103 of the 169 glyph literals sit in one file.

## Decision

Two options, with the measured cost of each:

- **A. Not in 1.0 (current plan).** Keep "Cell/ASCII rendering changes" under "Not in
  1.0" and say in the docs that cell text is a preview. Today it changes meaning on 68
  of 140 goldens, and it has no ASCII character set.
- **B. In 1.0.** Phases 1 and 2 plus width handling. Most of the work is the router (L).
  The rest is S–M shared work. On the 140 accepted goldens this moves "same meaning"
  from 72 to about 139. The estimate assumes the phase 1–2 fixes remove the causes as
  classified above; it is not measured on an implementation.

## Method

Scripts in `scratchpad/term`:

| Script | What it does |
|---|---|
| `goldens.mjs` | collects the 142 goldens with Mermaid's `expected*.txt` |
| `up.mjs` | Mermaid 13 text output for a JSON list of sources, any charset |
| `check-driver.mjs` | proves `up.mjs` reproduces the 140 `expected.txt` exactly |
| `ours/` (`Program.cs`, `Compare.cs`, `Meaning.cs`, `Reader.cs`) | Diagramma cell text, allocation and time per source; structure comparisons; model check. `Reader.cs` is the repo's reader with `◇` read as a line glyph |
| `mstruct/check.mjs` | Mermaid's `structure.ts` over three drawings per golden, plus model dump |
| `classify.mjs` | the 72/68 split and the cause buckets |
| `types.mjs`, `words.mjs`, `charset.mjs` | per-type coverage, word recall, ASCII purity |
| `othergoldens.mjs` | the sequence, ER and v13 goldens as a corpus |
| `glyphcount.cjs` | glyph literals in the cell path |
| `show.mjs`, `showx.mjs` | side-by-side drawings |

Not verified:

- whether `LayeredGraph` runs in integer cell units;
- the claim that phases 1–2 bring flowchart to about 139/140 (an estimate from the
  cause classification);
- the cause heuristics in `classify.mjs`: each bucket was checked by eye on its first
  examples, not on every member;
- timings: single machine, shared with other work. The allocation numbers are
  deterministic.
