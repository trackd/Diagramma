# Review of the public API, 2026-12-29

Two readers who had not seen the library read the public surface before the first package: one the everyday calls, one the syntax trees. Their
reports are below as they were written. What was decided and done stands here first.

## Done

- A handle of an earlier parse throws in every build (8f1158a3c), and the guide says how long a document lives.
- The first call for a line number is safe while other threads use the document (42c804d44); a test showed the fault.
- The everyday surface, points 1 to 4, 6, 9, 21 and 22, and two of its notes: the zeros of `LayoutMode` and `RasterMode` are the defaults,
  and a drawing that is too large throws `InvalidOperationException` in every format.
- Points 7 and 8: `Arrange(string)` and the builders throw a `MermaidException` that quotes the line, `TryArrange` returns false, and
  `MermaidDiagram.ToSvg`, `ToPng`, `ToTerminal` and `ToText` draw source in one call. The text calls are `ArrangeText` and
  `TryArrangeText`, `Scene` is `TextScene`, and its `Cells` is `ToText()`.
- Point 10: `ImageProtocol` has the terminal protocols only, and `ImageRenderer.WriteSvg`, `WritePng` and `WriteTerminal` take the host's writer.
- Points 11, 14 and 15: the options are records given last and optional, five limits are null for the type's own, and text calls take
  `TextLayoutOptions`. Of point 16, `RasterOptions.Background` and `Matte` are null for none.
- Points 13 and 23: the old looks are `DiagramTheme.Classic` and `ClassicDark`. A theme's member is named by what it paints, without
  `Color` or `Ink` at the end (`PacketTitle`), and the xy chart's start with `XyChart`, as its builder does.
- Points 12 and 16 to 20: `TextStyle` holds `TextColor` and its default is the terminal's own colours; `GeometryInk` is `RgbaColor`; a font
  face is asked for a `LabelDecoration` and returns `LabelInkBounds`; a theme value resolver returns null with false; the font families,
  `SvgOptions.DefaultFontFamily` and `PixelScene.MaxRasterPixels` are properties; the library alone makes parts, links and callbacks.
- The PowerShell notes: `SetTitle`, `SetSettings` and `AddRaw` are public, each builder call that takes `params ReadOnlySpan<T>` also takes
  an array, because PowerShell cannot call the span one, and the PowerShell page shows how to change a colour.
- The syntax trees, every point: the library alone makes handles, they are marked experimental, one thing has one name in all types (a
  test, `SyntaxNamesTests`, checks the rules), and a disposed document throws `ObjectDisposedException`. A document names its `Type`, links
  have `FromSpan` and `ToSpan`, and a box in a sequence has its `Ordinal`.

Left for after 0.1: a call that escapes a label, an id on `ScenePart` for links, `PixelScene.PartBounds` walking every area, and point 16 of
the trees (their child sequences are not `IEnumerable<T>`, which PowerShell would need).

## Decisions

- The first release is 0.1.0, not 1.0 (owner, 2026-12-29). "1.0" in the reports below means that first release.
- The syntax trees are marked `[Experimental]`, and the problems found in them are fixed before the release all the same (owner, 2026-12-29).
- Every MUST and SHOULD below is done before the release, unless a line here says otherwise.
- `Diagramma.Charts`, the cell-layout records, the encoders and `IGeometrySink` become internal: no guide page uses them, and making
  something public later breaks nobody (coordinator).
- A small part of `Diagramma.Charts` is public after all, without the mark: `ChartModel` with six kinds and pie, `ChartView`, `ChartOptions` and `TimeSeries`
  (owner, 2026-12-29). The other kinds, contents and settings stay internal; a port of fullscreen's `HistoryChart` needed none of them.
- What live terminal hosts use (`FrameRenderer`, `HitTest`, `MarkPart`, `DescribeAt`) stays public (coordinator).

## What the live editor missed, as an outside user

- `MermaidText.Decode` has no counterpart that escapes a label.
- `FlowchartEdge` has no `FromSpan` and `ToSpan`, unlike the sequence, class and state links; `FlowchartNode.IdSpan` gives one place only.
- `ScenePart.Id` is empty for links, and the links of `A --> B & C` share one span, so a click cannot tell them apart.
- `PixelScene.PartBounds(int)` goes through every area at each call.
- `MermaidDocument` does not say which type of diagram it holds.
- `StateNode.TryGetComposite` gives the composite around a state, not its own. `SequenceBox` has no id.

# The everyday surface

The surface outside `Diagrams`, `Syntax` and `Parsing` is 2,224 lines. The "make internal" items below remove about 1,050 of them. I read the source but ran nothing.

Counts are lines in `PublicAPI.Unshipped.txt`, type lines included. Paths are under `src/Diagramma/` unless noted. `Diagramma.Tests` already has `InternalsVisibleTo`; `bench` and `tools/mermaid-comparison` do not, and use some of these types.

## MUST (before 1.0)

### Make internal

1. **`Diagramma.Charts.*` and `PixelScene.Chart`** (441 lines; `Charts/`, `Rendering/PixelScene.cs:140`).
   - This is a second product: mutable models, 17 chart kinds, live `TimeSeries`, and `ChartData.CopyTo(ref double[], ref double[])`.
   - The guide, README, samples and `Fonts.Windows` never use it. Only the tests and the library's own lowerings do.
   - `docs/internal/release-plan.md:251` puts charts that Mermaid lacks outside 1.0.
   - If wanted, ship it later as its own package.

2. **Cell-layout records** (298 lines; `Rendering/Scene.cs:3-45, 91-99`, plus `Area.cs`, `Sector.cs`, `ScenePath.cs`, `ScheduleTask.cs`).
   - Types: `SceneStroke`, `SceneShape`, `Link`, `SceneLabel`, `Arrow`, `Sector`, `ScheduleTask`, `ScheduleTaskStatus`, `Area`, `ScenePath`, `ScenePoint`, `ShapeKind`, `RelationKind`, `EdgeCardinality`, and the nine `Scene` properties that return them.
   - Several of their own docs say "not a stable contract". Names like `Link`, `Area` and `Arrow` also collide with user types.
   - `ScheduleTaskStatus` depends on item 1, because `ScheduleItem` uses it.

3. **Encoders and indexed rasters** (88 lines).
   - Types: all of `Diagramma.Sixel` (38), `ColorQuantizer`, `ITerm2Encoder`, `PngEncoder`, `PngOptions`, `SvgEncoder` and `Raster` (41).
   - Members: `Scene.Rasterize(int, int[, Raster])`, `RgbaRaster.CopyFrom`, and `KittyEncoder.ChunkSize/Encode/Write/Transmit`.
   - `ImageRenderer` calls itself "the one entry point" (`Imaging/ImageRenderer.cs:54`). These are second ways in, and `SvgEncoder` never applies `MaxOutputLength`.
   - Keep `KittyEncoder.Place` and `Delete` (hosts need them with `ImageId`), and `RgbaRaster` with `Rasterize(RasterOptions, RgbaRaster)`.

4. **Dead or incidental types** (74 lines).
   - `PlacedScene` and `Bounds` (`Rendering/Scene.cs:47,50`): nothing in `src` uses them.
   - `Series` and `SeriesKind` (`Rendering/CartesianPlot.cs:3-4`): no public member returns them.
   - `LayeredLayout`, `LayerRanking` and `GraphConnection` (`Layout/LayeredLayout.cs:6-27`): a graph algorithm.

5. **`IDiagramParser`, `MermaidPipeline`, `MermaidPipelineBuilder`** (46 lines with the two `Parse(…, IDiagramParser)` overloads and `Context.Pipeline`; `Mermaid/MermaidPipeline.cs:10,43,179,304,328,335`).
   - It is an interface nobody outside can implement, because `Parse` is internal. The only way to get a parser is by its position in `Parsers`.
   - The guide does not mention it.
   - Change to `MermaidParserContext()`. If restricting types matters, add an enum-based option later.

6. **`IGeometrySink`, `GeometryFrame/Gradient/Stroke/Text`, and `Draw<TSink>`** (107 lines; `Rendering/IGeometrySink.cs:12-261`, `PixelScene.cs:278`, `Scene.Geometry.cs:16`).
   - An outside sink silently loses line joins and caps, which are internal members of `GeometryStroke`.
   - The interface has already grown through default members that can box struct sinks.
   - Keep `GeometryLabel`, `GeometryAnchor` and `GeometryImage`; the font and image resolvers need them.

### Entry points

7. **Source to picture loses errors.**
   - `README.md:41` shows `RenderSvg(MermaidDiagram.Arrange(source))`. `Arrange(string)` returns null for bad source (`Mermaid/MermaidDiagram.cs:143`), so the user gets `ArgumentNullException` and no diagnostic.
   - Meanwhile `Parse` throws `MermaidException`, `Render` returns null, and builders throw `InvalidOperationException` (`Generation/MermaidBuilder.cs:183`).
   - Proposal: `Arrange(string)` throws `MermaidException`, and a new `TryArrange(string, out PixelScene?, options)` returns false. Builders throw `MermaidException` for drawing failures.
   - Add `MermaidDiagram.ToSvg/ToPng/ToTerminal/ToText(string source, …)` to match the builders.

8. **One word, two meanings.**
   - `MermaidDiagram.Parse` returns a cell drawing, while `MermaidParserContext.Parse` returns a syntax tree.
   - `MermaidDiagram.Render` also lays out, but `ImageRenderer.Render` writes.
   - `Scene.Cells` is a string (`Rendering/Scene.cs:66`), but `PixelScene.Cells` is a `Scene` (`PixelScene.cs:126`).
   - Proposal: `Parse`/`TryParse`/`Render` become `ArrangeText`/`TryArrangeText`; `Scene` becomes `TextScene`; `Scene.Cells` becomes `ToText()`.

9. **`MaxOutputLength` is skipped when streaming.**
   - `ImageRenderer.Render(…, IBufferWriter<byte>)` writes SVG without the check (`ImageRenderer.cs:96-101, 210-212`). Only the string methods check (`:134, :282`).
   - `SecurityProfile`'s remarks promise that whatever writes a scene applies its output limits.
   - Enforce it there with a counting writer, and document that output may be partial when it throws.

10. **`ImageProtocol` mixes files with terminal protocols** (`ImageRenderer.cs:4`).
    - `ToTerminal(protocol: Png)` compiles and throws. `Render(scene, new ImageOptions(), byteWriter)` always throws, because the default is sixel.
    - Remove `Png` and `Svg` from the enum. Replace the `Render` overloads with `WriteSvg`/`WritePng(…, IBufferWriter<byte>)` and `WriteTerminal(…, IBufferWriter<char>)`.

### Shapes that freeze

11. **Options are structs passed by `in`** (`PixelLayoutOptions.cs:12`, `ImageRenderer.cs:18`, `RasterOptions.cs:22`).
    - `default` throws: font size 0, cell width 0.
    - PowerShell needs `[ref]` (`docs/guide/powershell.md:36`).
    - Make all three `sealed record` classes and use `Arrange(string source, PixelLayoutOptions? options = null)`. This costs one small allocation unless the host reuses the object, and it removes four overloads.

12. **`default(TextStyle)` is black on black.** Its sentinel is -1, not 0 (`Text/TextStyle.cs:20`). Hosts implementing `ITextSink` will hit this. Store `TextColor` in `Foreground` and `Background`, and drop the `int` constructor and the `ForegroundColor`/`BackgroundColor` duplicates.

13. **`DiagramTheme.Default` is not the default, and contradicts `MermaidTheme.Default`** (`Layout/DiagramTheme.cs:432`; `Generation/MermaidSettings.cs:8`).
    - The first is the old lavender look; the second is Mermaid 13's.
    - Rename `Default`/`Dark` to `Classic`/`ClassicDark`, the words `MermaidTheme` already uses.
    - The doc at `:446` ("beta.6… opt-in") is stale.

14. **Limits that misreport themselves.** `MaxNodes`, `MaxEdges` and `MaxDepth` read 2000/4000/32 when unset, though many types then use 10,000/5,000/100 (`PixelLayoutOptions.cs:150,158,193`). `Margin` and `WrapWidth` likewise behave differently once set to their own default (`:68,85`). Make all five nullable, with null meaning "the type's own".

## SHOULD

15. **Text calls carry four optional parameters** (`width, culture, now, security`) on `Parse`, `TryParse`, `Render` and `ToText` (`MermaidDiagram.cs:75,98,123`; `MermaidBuilder.cs:159`). A fifth would be a binary break. Use `TextLayoutOptions { Width, Culture, Now, Security }`, and rename `GanttNow` to `Now` to match.

16. **Five ways to say a colour:** `int` with -1, `int?`, `TextColor`, `GeometryInk` and `SixelColor`. Make `RasterOptions.Background` and `Matte` `int?` (`RasterOptions.cs:42,48`). In `SequenceBuilder.Box/InBox/Rect/OpenRect`, replace `GeometryInk` with one public colour type that has alpha.

17. **`ILabelFontFace`** (`Text/ILabelFontFace.cs:18,23`): `Measure(…, bool bold)` cannot express italic, though rasterizing can. Use `Measure(ReadOnlySpan<char>, float size, LabelDecoration)`, and return a named struct instead of a tuple from `GetInkBounds`.

18. **`IThemeValueResolver.TryResolve(…, out string resolved)`** (`Layout/IThemeValueResolver.cs:19`): false still demands a non-null value. Use `[NotNullWhen(true)] out string?`.

19. **Constants baked into callers:** the five `LabelFont.*Family` strings (`LabelFont.cs:29-37`), `SvgOptions.DefaultFontFamily` and `PixelScene.MaxRasterPixels`. Make them static properties.

20. **`ScenePart`, `SceneLink` and `SceneCallback`** (`Rendering/ScenePart.cs:28,55,64`): positional records freeze constructor and `Deconstruct`, yet the library creates them. Make the constructors internal and drop the positional form.

21. **`PixelScene` says "Immutable"** (`PixelScene.cs:7`), but `MarkPart` and `MarkAt` change it (`ScenePart.cs:513,547`). Only `MarkPart` warns about threads. State the rule on the type.

22. **`ImageRenderer.LastRgba` and `FrameRenderer.LastRgba`** (2 lines) expose a buffer the next render overwrites. Only tests use them. Make internal.

23. **`DiagramTheme` names** mix `GanttGrid` with `PacketTitleColor`, and `XYChart…` with `XyChartBuilder`. Pick one suffix rule and one casing.

## NOTE

- **No `CancellationToken` anywhere.** `Deadline` is checked only after layout. An overload can be added later without a break, provided item 15 is done.
- **No `Stream` output.** This is also additive.
- **Enum zeros:** `LayoutMode.Cells` and `RasterMode.Cells` are 0, but the defaults are the other members. Reorder now.
- **Failures differ by format:** `RenderPng` throws `ArgumentOutOfRangeException` when too large, `RenderSvg` throws `InvalidOperationException`. Use one type.
- **PowerShell:**
  - `Title`, `Settings` and `Raw` are extension methods, so `$flow.Title('x')` does not work. Making `SetTitle`, `SetSettings` and `AddRaw` public would fix it.
  - PowerShell has no `with`, so changing one theme colour means `FromMermaid('base', …)`. Document that.
  - Try `Nodes('a','b')` in PowerShell; `params ReadOnlySpan<string>` may not expand there.
- **Good as they are:** builder constructors are closed to outside inheritance, `MermaidStyle`, `SequenceArrow` and `MermaidLabel` have usable defaults, and thread-safety is stated on builders, contexts and renderers.

## Questions for the owner

1. Is `Diagramma.Charts` meant for any host outside this repository? If so, should it be a separate package rather than part of the 1.0 promise?
2. Are live terminal hosts (`FrameRenderer`, `HitTest`, `MarkPart`, `DescribeAt`) a supported 1.0 feature? The guide never mentions them. If not, they can go internal too.
3. Should outside drawing backends (`IGeometrySink`) be supported at 1.0? If so, joins, caps and shadows must become public first.

# The syntax trees

Scope reviewed by reading only; nothing was built or run. Paths are under `src/Diagramma/Mermaid/`. Counts are entries in `PublicAPI.Unshipped.txt`.

## 1. Exposure

**Size**
- `Diagrams.*` has 2,799 entries in 266 types, of which 195 are node handles. `Syntax` has 731. There is no public `Parsing` type.
- The new types account for 964 entries plus 66 `SyntaxKind` values. Swimlane adds no type.

**Machinery rather than syntax**
- `IDiagramParser`
- `SyntaxNode.Index`, `GetData` and `SetData`
- Resolved, not written, values:
  - `AgentflowNode.CollapsedInto`, `.Classes`, `.IsGlobal`, and `AgentflowEdge.Classes`
  - `ZenUmlParticipant.Canonical` and its "effective" members

**Users outside the library**

| Place | What it uses |
|---|---|
| Guide | Only `MermaidDocument`, diagnostics and `SourceSpan`; no tree handle |
| Samples | Only builder enums from `Diagrams.*` |
| Tools | `EmbeddedDiagram`, `RailroadRule` (`tools/mermaid-comparison/Exporter/Program.cs:347,430`) |
| Bench | Imports the Flowchart and Sequence namespaces |
| `Diagramma.Fonts.Windows` | Nothing |
| README line 7 | Promises "a syntax tree … for editors" |

Twelve enums (124 entries) must stay public in any case, because builder signatures use them:
- `ClassMemberVisibility`, `ClassMemberClassifier`, `EntityCardinality`, `EntityKeys`
- `FlowchartArrowHead`, `FlowchartEdgeStroke`, `FlowchartNodeShape`, `GanttTags`
- `SequenceArrowHead`, `SequenceLineStyle`, `SequenceBlockKind`, `SequenceParticipantKind`

| Option | Stable entries | What is lost |
|---|---|---|
| Public as is | 5,758 | Freedom to fix section 2 after 1.0 |
| Experimental, new types only | 4,728 (1,030 marked) | Freedom to fix the 22 older trees |
| Experimental, all trees | about 2,605 (about 3,150 marked) | Nothing; C# users suppress one ID |
| Internal | about 2,605 | Node navigation, outlines and structural lint rules; README promise; exporter tool breaks |

**Recommendation: mark all trees `[Experimental]`.**
- Keep `MermaidDocument`, `Diagnostic*`, `SourceSpan`, `DiagramDirection`, `TextForm` and the 12 enums stable.
- Remove the attribute type by type, the older 22 first.
- The attribute does not warn PowerShell users, so the guide must say it too.

## MUST (before 1.0)

1. **Stale handles are not detected in the shipped build.** `Syntax/SyntaxNode.cs:22-34,44`, `Syntax/MermaidDocument.cs:602`.
   - The version check is `#if DEBUG` / `[Conditional("DEBUG")]`. In a Release package, a handle kept across `context.Parse` silently reads a row of the new diagram, and `SetData` writes to it.
   - Change: always keep the version. It fits the struct's padding on 64-bit. Carry it in the enumerators too, which lack it even in Debug. Benchmark it.

2. **The guide does not mention document lifetime.** `docs/guide/csharp-api.md:157` says to reuse the context, but not that the next `Parse` returns the same `MermaidDocument` object and invalidates the earlier one. Only XML comments say so (`MermaidDocument.cs:11`, `MermaidPipeline.cs:297`).
   - Change: add it to the guide, with "one context per document you keep".

3. **Reading a line number can corrupt the shared pool.** `MermaidDocument.GetLineColumn` (`:215-233`), `SyntaxNode.Line` and `.Column` (`SyntaxNode.cs:56,58`).
   - These fill a `PooledBuffer` lazily without a lock. Two threads in `PooledBuffer.Grow` can return one array to `ArrayPool.Shared` twice. The document advertises concurrent layout, so concurrent reads look safe. I found this by reading and did not reproduce it.
   - Change: build the table locally, then publish it under the lock.
   - Otherwise I found no way for safe, single-threaded code to corrupt the pool.

4. **Every handle has a public, unchecked constructor.** For example `FlowchartEdge(SyntaxNode)` (`Diagrams/Flowchart/FlowchartSyntax.cs:396`), as in all 195, plus the shared handles.
   - `new FlowchartEdge(aNode.Node)` can return another row's data, because no kind is checked. `As<T>()` is the checked route.
   - Change: make the constructors internal and implement `Accepts`/`Create` explicitly, as `SyntaxNode` does (`SyntaxNode.cs:81-83`). That removes 585 entries from `Diagrams.*` alone.

5. **`IDiagramParser` looks like an extension point but is not one.** `MermaidPipeline.cs:10-16`.
   - `Parse` is internal, so nobody outside can implement it. A parser has no name, so items in `MermaidPipeline.Parsers` (`:61`) can only be told apart by trying `CanParse`.
   - Change: make it internal, with `Parsers`, `Use(IDiagramParser)` (`:183`) and both `Parse(…, IDiagramParser)` (`:328,335`). Keep `UseFlowchart()` and the rest. Drop the one-off `ParseFlowchart` pair (`:366,372`); only bench uses it.

## SHOULD

6. **Edge ends have two vocabularies.** `RequirementRelationship.Source/Target` (`RequirementSyntax.cs:218-224`) and `SankeyLink.Source/Target` (`SankeySyntax.cs:78-80`), against `From/To` on 12 other handles. `RequirementRelationship.SourceSpan` also has the same name as its type.
   - Change: use `From/To`.

7. **Edge markers and lines have several shapes.**
   - Ends: `StartHead/Head` (Flowchart), `FromEnd/ToEnd` (Block, Class), `Start/End` (`UsecaseRelation`), `FromArrow/ToArrow` (Architecture).
   - `FlowchartArrowHead`, `BlockEdgeEnd` and `UsecaseMark` have identical members.
   - `BlockEdgeLine` and `FlowchartEdgeStroke` have the same names, but `Thick` and `Dotted` swap values (`BlockSyntax.cs:38`, `FlowchartSyntax.cs:121`).
   - Change: use `FromEnd/ToEnd` and `Line` everywhere, with one shared enum for each.

8. **Eleven title kinds exist for one idea.** `PieTitle`, `GanttTitle`, `JourneyTitle`, `TimelineTitle`, `PacketTitle`, `QuadrantTitle`, `RadarTitle`, `CartesianTitle`, `C4Title`, `C4BetaTitle`, beside shared `Title`, which already accepts them all (`Syntax/PreambleSyntax.cs:214-247`). This breaks rule 14.
   - Change: remove the ten, and their `SyntaxKind` values.

9. **Default handles stand for "absent" against rule 11.**
   - `ZenUmlDiagram.Starter`, `ZenUmlParticipant.Group/CreatedBy`, `ZenUmlStatement.From/To`, `ZenUmlReference.Participant` (`ZenUmlSyntax.cs:156,215,217,255,257,325`)
   - `EntityRelationship.From/To` (`EntitySyntax.cs:223,225`), `AgentflowNode.CollapsedInto` (`AgentflowSyntax.cs:65`)
   - Change: `TryGetX(out …)`.

10. **Optional text without `HasX` (rule 10).** `Id` on `FlowchartEdge`, `UsecaseRelation` and `GitMerge`; `Label` on `BlockEdge` and `ClassRelation`. `JsonDatum.ReferenceNameSpan` is the only `SourceSpan?` (`JsonSyntax.cs:136`).
    - Change: add `HasX`; make that span non-null.

11. **Spans without their text (rule 7).** `StateNote.IdSpan`, `AgentflowDiagram.KeywordSpan`, `ZenUmlStatement.MethodSpan/AssigneeSpan/LabelSpan`, `ZenUmlParticipant.ColorSpan/StereotypeSpan`, and others.
    - Change: add the pair.

12. **Decoded text has four forms.** `NormalizedX` as `string`, `NormalizedText` as `ReadOnlySpan<char>` (`Title`), `GetString()`/`GetKey()` (JSON), and `ZenUmlStatement.Comment`, a decoded `string` without a marker in its name.
    - Change: one form, for example `GetXText()`, because it allocates.

13. **Boolean names vary.** `ExplicitArrow`, `QuotedValue`, `C4BetaLegend.Visible`, `ShowInfo`; `UsecaseElement.IsQuoted` duplicates `LabelForm`.
    - Change: use `Is…`/`Has…`; remove `IsQuoted`.

14. **Two numbers for one value.** `SequenceAutonumber.Start/Step` (`int?`) return null for `1.5`, while `StartValue/StepValue` hold it (`SequenceSyntax.cs:518-524`).
    - Change: make `Start/Step` `double?` and drop the others.

15. **`SyntaxNode.GetData/SetData`** (`SyntaxNode.cs:75,77`) mutate a pooled document without a lock. Only tests use them.
    - Change: remove them; `SyntaxNode` already works as a dictionary key.

16. **PowerShell cannot use the tree well.** The child sequences do not implement `IEnumerable<T>`, and text is `ReadOnlySpan<char>`. `GetDiagnostics()` exists for this reason (`MermaidDocument.cs:100-104`).
    - Change: implement `IEnumerable<T>` explicitly and add `GetText(SourceSpan)` returning `string`. This can be added later without a break.

17. **Style handles read like class-diagram types.** `ClassDef`, `ClassAssignment`, `ClassRef` (`Syntax/StyleSyntax.cs:130,166,216`), beside `ClassDeclaration` and `ClassAnnotation`.
    - Change: `StyleClassDefinition`, `StyleClassAssignment`, `StyleClassReference`.

18. **`DiagnosticCode` names overlap.** `Syntax/Diagnostic.cs`: `SourceTooLarge` (308) and `SourceTooLong` (372); `SubgraphTooDeep` (304) and `NestingTooDeep` (311). `LabelTooLong` (218) is a limit in the 2xx block.
    - Change: name the cause (`SourceOverSecurityLimit`), merge the depth pair, and move 218 to 3xx.

## NOTE

- **`DiagnosticCode` is otherwise sound.** All 166 values are explicit and unique, and I found no code without a use in the library. Gaps: 259, 319 and 335 are explained as retired, 361-369 and 377-389 as reserved; 303 has no comment. The "other lanes" comment (`:437`) should go.
- **`SyntaxKind`:** `CartesianValueLabel` (8710) sits in the ZenUML block, against the file's own rule. `JsonKey` has no handle, and `Style` pairs with `StyleStatement`. Renumber and rename now.
- **`ArchitecturePort`** has no zero member; its values are letter codes (`ArchitectureSyntax.cs:4`).
- **`C4Beta*`** will be misnamed once Mermaid drops "beta".
- **Default sequences:** `default(SyntaxChildren)` and `default(SyntaxDescendants<T>)` throw `NullReferenceException` when enumerated; `SyntaxChildren<T>` is simply empty.
- **After `Dispose`,** `HasErrors` is false and `Source` is empty. The context has no disposed check. Throw `ObjectDisposedException`.
- **Equality:** only `SyntaxNode` has `==`; typed handles use the slower default `Equals`. This can be added later.

## Questions for the owner

1. Is the syntax tree a 1.0 feature, or is it enough that it is available as experimental?
2. Should PowerShell users be able to walk the tree, or only read diagnostics?
3. May hosts ever add their own diagram types? If so, `IDiagramParser` needs a different design, which is another reason to hide it now.
