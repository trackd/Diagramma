# Limits and host-only behaviour

Diagramma parses untrusted source in-process, so every path is bounded. When a
limit is hit, the source still parses, the limit is reported as a diagnostic
on `MermaidDocument.Diagnostics`, and `Arrange` or `Render` returns null
(`ArrangeText` throws, `TryArrangeText` returns false). The three warnings below, MD329,
MD331 and MD332, still draw. Each layout or render of a document replaces what
the one before it reported; what the parse found stays.
Limits are reported by lowering, never by the parser: a parser rejects only
what Mermaid 13 rejects, plus sanity guards such as number overflow.

## Diagnostics

Limits use the `MD3xx` codes in `DiagnosticCode`. The message of one names the
limit in force, the option that raises it where a host can, and how many the
diagram has where Diagramma knows that without counting on:

- `At most 1,000 boxes are drawn (MaxNodes); this diagram has 1,204.`: the host's `PixelLayoutOptions.MaxNodes`.
- `At most 2,000 entities are drawn.`: the type's own limit, which no option raises.
- `Subgraphs nest at most 100 levels deep (MaxDepth).`
- `A label has at most 16,384 characters (MaxLabelLength); this one has 17,000.`

The common codes:

| Code | Name | Meaning |
|---|---|---|
| MD302 | `TooManyEdges` | more edges than the budget |
| MD306 | `LayoutFailed` | no limit: a link finds no way past the boxes, or the drawing has a size no image can have, for a block diagram one over 8,388,608 pixels wide or high, past which positions are no longer exact (the message names it); on the cell path never for width |
| MD308 | `SourceTooLarge` | source too long for the cell scene path |
| MD359 | `TooManyVertices` | the layout needs more boxes, border crossings and bends than `MaxVertices`: the boxes alone in the layered engine, boxes and routes in every other |
| MD309 | `TooManyNodes` | more nodes, groups or chart items than the budget |
| MD304 / MD311 | `SubgraphTooDeep` / `NestingTooDeep` | groups nested deeper than the budget; MD311 also where they nest deeper than the thread's stack holds ([below](#the-threads-stack)) |
| MD310 | `TooManyStatements` | too many statements of one kind (for example class members) |
| MD313 | `MetadataTooLong` | front matter or title/accessibility text too long |
| MD314 / MD315 | `IdentifierTooLong` / `TextTooLong` | an id or label longer than the budget |
| MD361 | `LabelTooLong` | a label or note too long for the cell scene path |
| MD322 | `StyleLimitExceeded` | too many style-table or assigned-class entries |
| MD329 | `CellsTooWide` | warning: the cell drawing is wider than the width asked for and is drawn at its own width (Mermaid's `ASCII_TOO_WIDE`) |
| MD330 | `DrawingTooLarge` | the cell drawing would be past the cell path's size limit: 240 columns, 512 rows or 65,536 cells (graphs: 512 columns, 2,048 rows, 262,144 cells; sequence and ZenUML: 2,048 rows, 262,144 cells) |
| MD331 | `StraightRoutes` | warning: the cell router, or the router of an architecture or block diagram or of YAML references and of JSON and YAML links under `tidy-tree`, `compass` and `grid` (named by line), found no route for some edges within its search budget, and they are drawn on a plain route (Mermaid's `ASCII_ROUTE`), in text behind the boxes and labels in the way; or a swimlane took all the steps it has for its size, and the links the message counts are on plain routes, or not tidied to the end; in SVG and PNG, a layered graph is past `MaxVertices` and its longest edges are drawn straight |
| MD332 | `BlockTruncated` | warning: a block span over 1,000 columns or a `space` over 100,000 cells is cut to that, once per diagram (Mermaid's `BLOCK_TRUNCATED`); the pixel and cell layouts then draw spans and spaces of at most 64 columns, cutting wider ones with a `ValueOutOfRange` warning |

## The thread's stack

A stack overflow ends the process and no host can catch it, so what calls itself
on nesting first asks .NET whether the thread has room. .NET says no while
128 KB are left (measured on 64-bit Windows), and the source is then refused with
`NestingTooDeep` (ZenUML: `ZenUmlNestingLimit`), at the innermost statement where that is known. The chart API's
treemap throws an `ArgumentException`. The document and its context stay usable.

A thread with a small stack therefore refuses deep nesting sooner than the
budgets here say: with 256 KB, half of it is the reserve. 20 levels draw there in
every type, but 30 nested ZenUML blocks do not, nor 99 nested `alt` blocks or
subgraphs under `layout: compass`, which a larger stack draws. A thread
with a larger stack avoids that: `new Thread(work, maxStackSize)`. The usual
1.5 MB hold the default budgets; give more when you raise `MaxDepth`.

## Pixel layout (images and SVG)

`MermaidDiagram.Arrange` has no source-length limit. Its budgets are
properties of `PixelLayoutOptions`, which a host can raise or lower:

| Option | Default | Counts |
|---|--:|---|
| `MaxNodes` | 2,000 (10,000) | what Mermaid 13 counts of the type: see below |
| `MaxEdges` | 4,000 (5,000) | graph edges; a use case or requirement note's attachment is one, a class or state note's is not |
| `MaxLabelLength` | 16,384 | decoded UTF-16 code units per label |
| `MaxStyleEntries` | 4,096 | entries per style table or assigned-class list |
| `MaxVertices` | 200,000 | boxes, border crossings and edge bends in the graph layout; past it the layered layout draws the longest edges straight, and another engine reports `TooManyVertices`; the swimlane type has a work budget instead. JSON and YAML with more than 50,000 are placed at most twice, not up to five times, so in some a row leaves on the side away from its box. YAML references go round any number of boxes; the ones the search has no steps left for keep a plain route, and a warning names them |
| `MaxDepth` | 32 (100) | nested group levels |

The defaults in brackets are Mermaid 13's limits: a type takes them for each of
these three budgets the host does not set, where its largest diagrams draw
within about 1.6 s and 410 MB on one core. That is every type and engine but C4,
ZenUML, the swimlane type, the `swimlane` and `grid` engines on graph
types, architecture under its own compass engine, and agentflow under compass;
agentflow, ER and requirement take 4,000 edges. ER, requirement and
architecture keep caps of their own per engine, which a host cannot raise
(`tools/mermaid-comparison/deliberate-differences.json`, "Size limits"). A
budget the host sets applies to every type.

`MaxNodes` counts what Mermaid 13's `maxNodes` counts: in a flowchart and
agentflow the nodes, in a class diagram the classes, in a state diagram the
states with composites and start and end states, in an ER diagram the entities.
What Mermaid leaves uncounted has the same number again, each kind apart:
subgraphs and flows, namespaces, class notes, a composite's regions, state
notes, ER subgraphs. Mermaid bounds those by the source length alone. A class
lollipop's interface is bounded by `MaxEdges`, as each comes with a relation.
The other graph types count all of their boxes together, groups and notes among them.

Measured on one core after lane hot-paths-9 (2026-12-23), with the caps raised
only for the measurement: grid at 10,000 nodes and 5,000 random edges arranges
in 0.6 to 1.3 s, architecture under compass with 10,000 services and 5,000
random edges in 0.9 s, and C4 with 5,000 relations among 10,000 elements in
2.9 s (random) to 5 s (a column; its router, not the labels). The caps stay
as they are until the remaining shapes fit too.

State at Mermaid 13's caps, parse to SVG, warm, after lane state-model
(2026-12-23, BenchmarkDotNet, load 23–31%): 10,000 states with 5,000 random
transitions in 0.18 to 0.21 s and 30.6 MB, 5,000 transitions among 2,000
states in 33 to 36 ms and 10.1 MB, a chain of 1,000 in 5 to 6 ms and 3.5 MB,
100 nested composites in 0.5 ms, and 8,515 bare states in 19 to 23 ms and
16.3 MB (5.6 MB of it the SVG string). After lane state-model-2 (same day,
noisier machine): the random caps in 0.12 s and 27.3 MB, the 5,000
transitions in 39 ms and 9.0 MB, the chain of 1,000 in 3.0 MB, and the bare
states in 15.5 MB.

Past `MaxVertices` a layered graph is drawn as Mermaid 13 draws a large one: each
level keeps at most 20,000 bends, the longest edges (of equal ones the first
written) losing theirs, and at most 40,000 border crossings are routed; edges past
that end at the groups around them. Mermaid does so from those numbers on, Diagramma
from 200,000 vertices. At 190,000 vertices a flowchart arranges in 0.1 to 0.6 s and
10 to 84 MB, warm, on one core.

Not every type applies every budget; the XML docs on each property list the
types that do. Some pixel lowerings also keep smaller internal limits and
report them with one of the codes above.

Other bounds on pixel output:

- Front matter: at most 64 non-empty lines outside `config`; a title or
  accessible title/description of at most 4,096 characters (`MetadataTooLong`).
  This also applies to cell scenes.
- `%%{init: …}%%` directive JSON: nesting of at most 512 levels. Theme
  configuration reads at most 256 entries per table and 16 levels deep.
- `GeometryImage` (host images): at most 16,384 pixels per side and 16
  megapixels.
- Embedded diagrams (`mermaid id { … }` in flowcharts and state diagrams):
  nested at most 4 levels, as in Mermaid 13 (`EmbeddedDiagramTooDeep`); at
  most 1,000 blocks in a source (`TooManyEmbeddedDiagrams`). Each inner
  diagram is held to its own type's budgets, and a source is read at most
  once per level, so parsing stays linear. This also applies to cell scenes.
- Layouts in lanes (the swimlane type, and `layout: swimlane` on any graph
  type) have a work budget besides the node and edge budgets: 500,000,000
  steps of the loops that grow faster than the diagram (ordering, spreading
  and crossing the edges, line hops, label anchoring), about three seconds
  on one core. It is over 2.7 times what any graph type at Mermaid's limits
  takes under the engine, so it only stops a diagram whose host raised the
  edge budget far past them; that render reports `TooManyEdges`.
- Gantt rounds `AvailableWidth` up to a whole pixel and caps it at 16,384.
- Gantt excludes: as in Mermaid 13, a task whose end excluded days push more
  than 10,000 days fails (`InvalidValue`), and a chart walks at most
  1,500,000 days for excluded days (Mermaid's default `maxLayoutWork`;
  `GanttScheduleUnresolved`, MD327, past it). Excluded days are not shaded on a chart
  of 72 months or more (`NotRendered`).
- Sixel output has at most 256 colours; high-resolution output is quantized.
- `RasterOptions.Scale` is 1–8. A raster holds at most 16 megapixels
  (`PixelScene.MaxRasterPixels`); otherwise the output image size follows the
  layout, and configuration from the diagram text can ask for more. Arrange
  reports `RasterTooLarge` (a warning; the SVG is still drawn) when the raster
  at scale 1 is over it. `PixelScene.CanRasterize` and
  `ImageRenderer.TryRenderPng` refuse such a raster without throwing; a host
  rasterizing untrusted text calls them. `Rasterize` and `RenderPng` still
  throw `InvalidOperationException`, as `RenderSvg` does for a too long SVG.
- An image is refused in the same way, under every profile, when painting it would take more than 2^32 filled pixels (about two
  seconds; up to four where wide dashed lines bend), a pixel under several shapes counted for each. A solid line's pixel counts as 6, one in a
  group with its own opacity as 24, a dashed line's as 8 for each length in its pattern, or 24 from 47 image pixels wide. Text isn't
  counted. Boxes nested 75 deep, the most the largest image holds, need a third of it; 40 dashed links with `stroke-width: 1000px` at
  scale 2 are over it.
- A document keeps at most 1,000 diagnostics, then one `TooManyDiagnostics`
  warning at the end of the text.
- A very large SVG is cheapest written as bytes. `ImageRenderer.RenderSvg`
  returns a string: about 2 bytes a character in
  UTF-16, on top of the UTF-8 the writer produces, so a 100 MB drawing needs
  about 300 MB at its peak for the SVG alone. `ImageRenderer.WriteSvg(PixelScene,
  IBufferWriter<byte>, ImageOptions)` writes the UTF-8 straight into the host's writer; one that passes each chunk on to a stream or
  socket keeps no copy of the whole document. A host drawing huge diagrams
  should use them. Measured on requirement under the swimlane engine, 2,000
  nodes and 2,000 random edges (an SVG of 113 M characters), parse, arrange and
  SVG in one process: peak working set 566 MB through `RenderSvg`, 405 MB into an
  `ArrayBufferWriter<byte>`, 242 to 247 MB written through to a file.

## Cell scenes (terminal grid)

`MermaidDiagram.ArrangeText`, and `TryArrangeText` (cell scenes) accept at most
50,000 UTF-16 code units of source (`SourceTooLarge`), and a drawing has at most
240 columns, 512 rows and 65,536 cells (`DrawingTooLarge`). A sequence or ZenUML
drawing, which grows by a few rows for each message, has at most 2,048 rows and
262,144 cells. A graph (flowchart, agentflow, class, state, ER, requirement, use case,
C4 and JSON) that does not fit the first limit is laid out again within 512 columns, 2,048 rows
and 262,144 cells, unless a `SecurityProfile` with a `Deadline` draws it: that keeps the first limit. The limit
is asked of the drawing, not of the larger canvas it is planned on. An `LR` or `RL` graph wider than
512 columns is laid out `TB` instead. The key under a class drawing past the first limit lists 2,048
crossings and then how many are left (`× 99339 more`). These limits are not configurable, and a `SecurityProfile` does not
raise them; use `Arrange` for larger diagrams.

A breached limit is reported as a limit code (`TooManyNodes`, `TooManyEdges`,
`NestingTooDeep`, `TextTooLong` and the rest; `DiagnosticCode.IsLimit()`), and
`MermaidDiagram.ArrangeText` throws it as a `MermaidException` with the code `LIMIT`,
as Mermaid 13 rejects with `code: 'LIMIT'`. `Diagnostic.MermaidCode` gives
Mermaid's `EDGE_LIMIT`, `NODE_LIMIT`, `DEPTH_LIMIT`, `SOURCE_LIMIT` or
`OUTPUT_LIMIT` where it has the same limit.

The `width` argument is the columns to fit. A drawing that cannot fit is drawn
at its own width, never cropped, with a `CellsTooWide` (MD329) warning; one
that would need more columns than its type may have at any width fails with
`DrawingTooLarge` (MD330); a graph's message says how large it is and which limit it is past. Subgraphs, composite
states and the like nested in each other are each laid out in every width the others may leave them, and all of one
render's layouts together may take 200,000,000 cells, each layout counted with something for its boxes; past that the message says so. No corpus drawing takes more than
1,193,620, and 17 composite states in each other, each with two regions, are drawn. Such a render may allocate up to about
700 MB in all, and the process took at most 386 MB at once (24 to 32 levels with regions, one render in a new process, .NET 10
on Windows); 17 levels at 80 columns allocate 25 MB. Edges the cell router cannot place within its search
budget are drawn straight, with a `StraightRoutes` (MD331) warning. The budget is
13,000,000 steps for one render, over every layout it tries; no corpus drawing takes
more than 72,184. One link's search takes at most eight times its even share of the steps left, and the layouts at the
width asked for at most three quarters of them, as a wider one may have room for every link. When no
layout draws within the budget, or a link is shut in, the graph is laid
out once more. For that at least 520,000 of those steps are held back, and as many as the longest failed layout took, up to
a third of the budget. Each link that finds no way then takes
a plain route behind what is in its way, counted in the same warning.

## Readability

Diagramma's own floor, beyond Mermaid's meaning: no clipped text, no
overlapping labels, and text of at least 8 px in the default layout.

- **The default (intrinsic) layout meets the floor.** With
  `AvailableWidth` unset, every diagram is laid out at its natural size.
- **Fitting a narrow host is best effort.** With `AvailableWidth` set, some
  types tighten spacing, wrap text or turn a horizontal layout downward; the
  XML docs on `AvailableWidth` list what each type does. Types with a
  narrow-host policy today: flowchart, agentflow, class, state, requirement,
  ER, JSON, use case, swimlane, mindmap, C4 (classic grid and c4-beta), sankey, sequence titles, eventmodeling,
  xychart, packet, wardley, cynefin, treemap, timeline, ZenUML and gantt.
  Other types keep their intrinsic size. A fit is not guaranteed: dense
  diagrams and authored sizes can still overflow, and a host that scales the
  image down to fit may shrink text below 8 px. Mermaid shrinks text in the
  same cases; it does not change the diagram's meaning.

More narrow-host policies are planned after 1.0, unless a stock example fails
the floor at the default width.

## Host-only behaviour

Diagramma does no I/O and executes nothing from the source:

- **Links and callbacks.** `click` statements, links and tooltips are kept as
  metadata on the scene; callbacks are never run. SVG links pass the same URL
  checks as Mermaid's. `ScenePart.Link.Url` and `SceneCallback` are kept as
  written and can hold `javascript:…`: a host that builds HTML, an OSC 8
  hyperlink (`TextStyle.WithHyperlink`) or a click handler from them takes
  `SceneLink.TryGetSafeUrl(relativeOnly, out url)`, the SVG export's check.
  Resolvers receive references as written too; allowlist what they fetch.
- **Fonts.** Text is measured and drawn with an embedded outline font
  (Liberation 2.1.5 sans and monospace glyphs for Latin, Greek, Cyrillic and
  common symbols; a missing glyph draws as a hollow box). Other families need an `ILabelFontResolver`;
  `Diagramma.Fonts.Windows` provides one for Windows Desktop (WPF, not AOT
  compatible). SVG asks for the selected family, so viewers need it installed.
- **Icons, images and classes.** Icon packs (`IDiagramIconResolver`), images
  (`IDiagramImageResolver`), external CSS classes (`IDiagramClassResolver`)
  and CSS theme values (`IThemeValueResolver`) come from the host. Unresolved
  references keep the diagram and report `NotRendered` or `IconNotRendered`.
  Nothing is fetched.
- **Clock.** Gantt's today marker, and the year, month and day a `dateFormat`
  leaves out, use `PixelLayoutOptions.Now` (pixels) or `TextLayoutOptions.Now`
  (text), or the local clock when it is null. Nothing else reads the clock.
- **Threads.** `MermaidParserContext` and `ImageRenderer` reuse their buffers
  and are not thread-safe; use one per thread. Several threads may lay out and
  render one `MermaidDocument` at the same time. Each call collects its own
  diagnostics, and `Diagnostics` is the list of the call that ended last, so a
  thread that needs its own parses its own document.

## Security profiles

A host that draws untrusted diagram text can set a `SecurityProfile` on `PixelLayoutOptions.Security` (what arrange reads),
on `TextLayoutOptions.Security`, and on `ImageOptions.Security` (what is written). The three levels follow Mermaid 13's `securityLevel`
names; null is `Standard`, which draws exactly what no profile draws.

| Setting | Standard (default) | Strict | Stricter |
|---|---|---|---|
| `Links` (output) | Mermaid 13: http, https, mailto, relative | Mermaid 13 | relative only |
| `KeepUncheckedLinks`, `KeepCallbacks` (input) | true, true | false, false | false, false |
| `Bidi` (input) | Default: Isolate in text, as written in SVG | Isolate | Strip |
| `MaxSourceLength` (input) | none | 50,000 (Mermaid's `maxTextSize`) | 50,000 |
| `MaxOutputLength` (output, SVG UTF-8 bytes) | none | 10 M | 2 M |
| `MaxRasterPixels` (output) | 16 MP | 16 MP | 4 MP |
| `References` (input) | Any | Checked | None |
| `HonourDiagramConfig` (input) | true | true | false |
| `Deadline` (input) | none | 2 s | 1 s |
| Search steps of text and other cell layouts (input), set by `Deadline` | 13,000,000 | 4,000,000 | 4,000,000 |
| Columns, rows and cells of a graph's text (input), set by `Deadline` | 512, 2,048 and 262,144 | 240, 512 and 65,536 | 240, 512 and 65,536 |
| Route steps of an architecture diagram in SVG and PNG (input), set by `Deadline` | 6,500,000 | 2,000,000 | 2,000,000 |
| Route steps of a block diagram in SVG and PNG (input), set by `Deadline` | 13,000,000 | 4,000,000 | 4,000,000 |
| Route steps of a swimlane (input), set by `Deadline` | up to 130,000,000 | up to 40,000,000 | up to 40,000,000 |

- A profile only narrows. `MaxRasterPixels` lowers `PixelScene.MaxRasterPixels` and never raises it; the options' own `Max*`
  budgets still apply. `SvgOptions.RelativeLinksOnly` and `DisableInteractions` stay shortcuts that apply on top of `Links`.
- `KeepUncheckedLinks = false` drops a `ScenePart.Link` that `SceneLink.TryGetSafeUrl` refuses under the profile's `Links`;
  `KeepCallbacks = false` empties `ScenePart.Callbacks`. The SVG writer checks every link whatever the profile.
- `Bidi` applies to SVG text and attributes, and to `ScenePart.Text` and `Tooltip`: `Isolate` wraps a text that holds a control
  in FSI … PDI and drops a pop that would close the wrapper; `Strip` drops U+202A-202E, U+2066-2069, LRM, RLM and ALM. PNG draws
  no BiDi reordering either way.
- Text isolates without a profile (`Default`): each line of a label that holds a control is wrapped in FSI … PDI, which take no
  column, so it cannot reorder its row, and every row closes what it opens. Arabic and Hebrew without such controls stay as they
  are. A cell scene written as SVG has its labels as text has them; the SVG and the parts of a pixel layout keep controls as
  written. `Keep` is the policy that passes controls through on purpose, in text too; it is looser than `Default`.
- No profile turns this off: control characters of the source (C0, DEL, C1) reach neither text output, the escape sequences of an
  image, nor `AccessibleTitle` and `AccessibleDescription` (an SVG keeps those that XML may hold in `<title>` and `<desc>`), and
  a diagnostic, a code frame or an exception shows each as a visible character, along with line breaks in a quoted name, U+2028,
  U+2029, BiDi controls and blanks of no width. The syntax tree (`SyntaxNode.Text`, `MermaidDocument.Source`) is the source as
  written: untrusted text, not to be printed as it is.
- The search steps follow `Deadline`: a profile with one gets 4,000,000, and a profile of your own without one gets the normal
  13,000,000, however strict the rest of it is. The route steps of architecture and block diagrams keep the same share, 4/13. Past
  them the edges left are drawn straight, with a `StraightRoutes` (MD331) warning.
- A scene keeps the profile it was laid out under. What writes it applies that profile's output limits and those of its own
  `ImageOptions.Security`: the stricter of the two, limit by limit.
- Nothing in a source changes a profile: `securityLevel`, `maxTextSize` and the like in front matter or a directive loosen nothing.
- A swimlane (`swimlane-beta`, or a flowchart under `layout: swimlane`) takes at most 20,000,000 steps, and 55,000 for each link
  and 100,000 for each box, up to 130,000,000 in all, to route its links and tidy the routes; any profile with a `Deadline` has
  4/13 of that, the same share as for the steps above. The steps are counted, never timed, so a source looks the same on every machine. When they are spent, the
  tidying stops, the links that are left take the plain route Mermaid 13 falls back to, and one `StraightRoutes` (MD331) warning
  says how many links that is. 130,000,000 steps take about 1.5 s.
- `References = Checked` asks the icon resolver only for a name or `pack:name` of `[A-Za-z0-9_-]`, and the image resolver only
  for a URL the image check keeps with no `..` segment and no IP-literal host; `None` calls neither.
- `AllowedTypes` is checked when the type is known and before its parser runs, for the calls that take a source; a parsed document is
  refused when it is drawn. `DiagramTypeNotAllowed` (MD378), a limit code: the source has no mistake, the host's setting refuses it.
- `AllowedHosts` holds for links and images in SVG, `ScenePart.Link` (also with `KeepUncheckedLinks`) and the image resolver, under every
  `References`. The URL is read three ways, as written, as kept and as decoded, and each must name a listed host. ASCII only, no user name.
- `HonourDiagramConfig = false` leaves the front matter `config` and `%%{init}%%` unread: theme, numbers, fonts and layout keys.
- A source over `MaxSourceLength` is `SourceOverSecurityLimit` (MD372), refused before it is copied or read; an arrange or a text call past
  `Deadline` is `DeadlineExceeded` (MD373). Both are limit codes (`LIMIT`). `ArrangeText` throws them; to read the reason without an
  exception, parse with a `MermaidParserContext` and `Render` the document, which has the diagnostic. The
  layout is stopped where it is: the loops that can get long call `WorkWatch.Check`, which also looks at a caller's `CancellationToken`. The
  longest stretch without a check takes about 0.1 s, for a diagram at the size limits. The lower step budgets that a `Deadline` sets, and the
  budgets for hostile input, bound the work as well.
- A new loop whose length depends on the source calls `WorkWatch.Check()` in each round, or `Check(round)` when a round is cheaper than that.
  What it rents goes back in a `finally`, and what a thread keeps between drawings is put back there: `CancellationTests` stops drawings at
  many points and compares the next one.
- `ImageRenderer.TryRenderSvg` returns false for an SVG over `MaxOutputLength`, and `RenderSvg` and `WriteSvg` throw
  `InvalidOperationException`. `WriteSvg` writes into the host's buffer as it goes, so that may then hold a part of the document, never
  more than the limit. `TryRenderPng` returns false for a raster over the profile's cap, and `RenderPng` throws.

### Which limits hold for which call

Every public method that takes or gives a scene or a raster, with its number of overloads. A test reads this table against the
public API, so a new one needs a row. "Reading" is `MaxSourceLength`, `HonourDiagramConfig`, `Deadline` with its search steps, and
`Bidi`; "resources" is `References`, `KeepUncheckedLinks` and `KeepCallbacks`, which text has no use for. "The scene's" is the
profile that the scene was laid out under.

| Call | Overloads | Profile | What it applies |
|---|---|---|---|
| `MermaidDiagram.ArrangeText` | 2 | `TextLayoutOptions.Security` | reading; of a string, the length before it is read, and it throws; of a document, which is parsed already, it returns null |
| `MermaidDiagram.TryArrangeText` | 1 | `TextLayoutOptions.Security` | reading; the length before the source is read; returns false |
| `MermaidDiagram.Arrange` | 2 | `PixelLayoutOptions.Security` | reading and resources; of a string, the length before it is read, and it throws; of a document it returns null |
| `MermaidDiagram.TryArrange` | 1 | `PixelLayoutOptions.Security` | as `Arrange` of a string; returns false |
| `MermaidDiagram.ToSvg` | 1 | `layout.Security` | reading, resources, `Links`, `MaxOutputLength` |
| `MermaidDiagram.ToPng` | 1 | `layout.Security` | reading, resources, `MaxRasterPixels` |
| `MermaidDiagram.ToTerminal` | 1 | `layout.Security` | reading, resources, `MaxRasterPixels` |
| `MermaidDiagram.ToText` | 1 | `layout.Security` | reading; throws |
| `DiagramComparison.Arrange` | 1 | `layout.Security`, else that given to `Compare` | reading of each of the two sources, and resources; the length is that of each, not of the two in one; throws |
| `MermaidBuilder.Arrange` | 1 | `layout.Security` | reading and resources; throws |
| `MermaidBuilder.ToSvg` | 1 | `layout.Security` | reading, resources, `Links`, `MaxOutputLength` |
| `MermaidBuilder.ToPng` | 1 | `layout.Security` | reading, resources, `MaxRasterPixels` |
| `MermaidBuilder.ToTerminal` | 1 | `layout.Security` | reading, resources, `MaxRasterPixels` |
| `MermaidBuilder.ToText` | 1 | `layout.Security` | reading; throws |
| `TextScene.ToText` | 2 | the scene's | nothing more: its labels are as `Bidi` left them |
| `TextScene.AppendTo` | 2 | the scene's | nothing more: its labels are as `Bidi` left them |
| `TextScene.Rasterize` | 1 | the scene's | `MaxRasterPixels` |
| `PixelScene.Rasterize` | 1 | the scene's | `MaxRasterPixels` |
| `PixelScene.CanRasterize` | 1 | the scene's | `MaxRasterPixels` |
| `ImageRenderer.WriteSvg` | 2 | the scene's and `ImageOptions.Security` | `Links`, `Bidi`, `MaxOutputLength`; throws, and the SVG is then partly written |
| `ImageRenderer.WritePng` | 2 | the scene's and `ImageOptions.Security` | `MaxRasterPixels`; throws |
| `ImageRenderer.WriteTerminal` | 2 | the scene's and `ImageOptions.Security` | `MaxRasterPixels`; throws |
| `ImageRenderer.RenderToString` | 2 | the scene's and `ImageOptions.Security` | `MaxRasterPixels` |
| `ImageRenderer.RenderPng` | 2 | the scene's and `ImageOptions.Security` | `MaxRasterPixels`; throws |
| `ImageRenderer.TryRenderPng` | 1 | the scene's and `ImageOptions.Security` | `MaxRasterPixels`; returns false |
| `ImageRenderer.RenderSvg` | 2 | the scene's and `ImageOptions.Security` | `Links`, `Bidi`, `MaxOutputLength`; throws |
| `ImageRenderer.TryRenderSvg` | 1 | the scene's and `ImageOptions.Security` | `Links`, `Bidi`, `MaxOutputLength`; returns false |
| `FrameRenderer.Render` | 1 | the scene's and `ImageOptions.Security` | `MaxRasterPixels` |
| `PixelScene.GetSize`, `PixelScene.PartBounds` | 1 | none | a size, no drawing |
| `PixelScene.HitTest`, `PixelScene.HitTestCell` | 1 | none | an index, no drawing |
| `PixelScene.MarkPart`, `PixelScene.MarkAt` | 1 | none | what the next drawing marks |
| `PixelScene.Describe`, `PixelScene.DescribeAt` | 1 | the scene's | `Bidi`, in the text of the part |
