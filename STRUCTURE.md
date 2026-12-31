# Structure

The library and its NuGet package are named `Diagramma`.

```
src/Diagramma/
  Text/                 Diagramma.Text                styled text, LabelFont (pixel text metrics), FontFile (a font of the user's; `Fonts/` reads TrueType and CFF), cell width, Unicode graphemes
  Rendering/            Diagramma.Rendering           what every drawing shares: RgbaColor, Palette, StackBuffers, ITextSink
    Scenes/                                           TextScene (the retained geometry model), PixelScene (a diagram arranged for pixels) and its ScenePart (what can be pointed at), what changed between two scenes
    Cells/                                            CellCanvas, CellSketch and the glyphs of text drawings
    Geometry/                                         IGeometrySink (the geometry layer), its commands, and the arithmetic of outlines, strokes and angles
    Painting/                                         PixelSink and PixelPainter (high resolution), RgbaRaster, RasterOptions, the embedded outline font (OutlineFont)
  Layout/               Diagramma.Layout              PixelLayoutOptions, TextLayoutOptions, SecurityProfile, the resolvers of a host, and LayoutSettings (the options inside the library)
    Themes/                                           DiagramTheme, ThemeVariables, and each type's theme colors
    Cells/                                            text drawings: GraphLayout (layered and compound graphs), LayeredLayout, NoteLayout
    Pixels/                                           pictures: GraphEngines (which layout a graph takes), LayoutBudget
      Layered/ Swimlanes/ Grid/ Tree/ Compass/ C4/    a folder for each layout
      Routing/                                        lines around boxes: PixelRouter, OrthogonalRoutes, LinkLabels, LineHops
      Drawing/                                        PixelGraph, PixelShapes, PixelEdges, PixelText, PixelChart
  Styling/              Diagramma.Styling             CssColor (the shared CSS Color 4 parser for themes, configuration and diagram styles)
  Charts/               Diagramma.Charts              charts of data, public: ChartModel with its ChartSeries and ChartAxis, ChartOptions, ChartView (updates, hit-testing), TimeSeries. Mermaid's charts become ChartModels
    Content/ Scales/ Drawing/                         internal: what a flow, tree or schedule holds and where it goes; axes and ticks; the parts of ChartView that draw, and the looks
  Sixel/                Diagramma.Sixel               SixelEncoder (indexed rasters), SixelRenderer (Raster or quantized RgbaRaster to sixel); all internal
  Imaging/              Diagramma.Imaging             ImageRenderer (the one public way from a scene to an image), PictureSource (the Mermaid text in a picture)
    Svg/ Png/ Terminal/ Buffers/                      SvgWriter (a geometry sink); PngEncoder; KittyEncoder, ITerm2Encoder, FrameRenderer (only what changed), ColorQuantizer; what they write into
  Mermaid/              Diagramma.Mermaid             entry points: MermaidDiagram, MermaidParserContext, MermaidText (label decoding)
    Generation/                                       fluent builders that write Mermaid source: MermaidBuilder (shared outputs) with one builder per type, MermaidLabel/MermaidStyle/FlowchartArrow/SequenceArrow/GanttStart (values), SourceWriter (literal text), MermaidSource/SourceContainers/NameTable (internal: lines, containers, names); see docs/internal/fluent-api-design.md
    Comparison/                                       internal: the parts of two versions, matched, and the drawing of both
    Syntax/             Diagramma.Mermaid.Syntax      MermaidDocument, SyntaxNode, SyntaxKind, SourceSpan, Diagnostic, pooled tables, TextForm, DiagramDirection, shared preamble handles (FrontMatter, Directive, AccessibleTitle/Description, Title) and style handles (ClassDef, ClassAssignment, StyleStatement, ClassRef, LinkStyle, Click)
    Parsing/                                          internal: Preamble (front matter, directives, accTitle/accDescr in place), SceneParser (from a source to its layout, and the limits of a scene), FixFinder, embedded diagrams
      Configuration/ Labels/ Styles/ Tokens/          config keys and ThemeReader; label text, markup and images; classDef, class, style, :::, linkStyle, click; SourceLines, SyntaxReader and the lexers that types share
    Diagrams/<Type>/    Diagramma.Mermaid.Diagrams.<Type>   one folder per diagram type: handles, parser, layout
src/Diagramma.Editor/                         Diagramma.Editor: reads and changes a source for an editor, and writes the C# for it; no browser (docs/internal/live-editor.md)
  Model/ Edits/ Suggestions/ CSharp/          what is in a diagram; changes to its source; completion, values and forms; a file for each type's C#
src/Diagramma.Editor.Web/                     the live editor: Diagramma.Editor on WebAssembly (not in the solution)
  wwwroot/element/                            <diagramma-editor>, for any page: docs/guide/editor.md; the publish puts the WebAssembly in its browser/
  wwwroot/                                    our own page around it: drafts, links, the site's colours
  DevServer/ tests/ wwwroot/                  the page's calls on ordinary .NET, the tests in Chromium, and the page itself
src/Diagramma.Cli/                            the command line, the .NET tool Diagramma.Cli: docs/guide/command-line.md
src/Diagramma.Markdig/                        Mermaid blocks in Markdig's HTML, on the public API alone; the one package that depends on Markdig: docs/guide/markdown.md
src/Diagramma.Blazor/                         the component <Diagram> for Blazor, on the public API alone; without the ASP.NET Core framework, for WebAssembly: docs/guide/blazor.md
src/Diagramma.AspNetCore/                     Results.Extensions.Diagram for ASP.NET Core: SVG or PNG as the answer to a request, on the public API alone; not published in 0.1
src/Diagramma.EntityFrameworkCore/            entity relationship diagrams of an EF Core model, on the public API alone; the one package that depends on EF Core: docs/guide/entity-framework.md
src/Shared/                                   what the command line and the PowerShell module both compile in: Markdown's diagrams, names, colours, what the terminal shows
  Docs/ Mcp/ Projects/ Output/                the pictures of Markdown; the server for AI assistants; reads solutions; draws and compares for the command line and the server
src/Diagramma.VSCode/                         the extension for VS Code around the element: docs/guide/vscode.md is its README; Build-Vsix.ps1 packs it, tests/ run the package
src/Diagramma.Fonts.Windows/                  optional Windows Desktop system-font resolver (WPF; not Native AOT)
```

The diagram types under `Mermaid/Diagrams/` each use the singular Mermaid name:

| Folder | Mermaid headers |
|---|---|
| `Agentflow` | `agentflow`, `agentflow-beta` |
| `Architecture` | `architecture-beta` |
| `Block` | `block-beta`, `block` |
| `C4` | `C4Context`, `C4Container`, `C4Component`, `C4Dynamic`, `C4Deployment`, `c4-beta` |
| `Cartesian` | `xychart`, `xychart-beta` |
| `Class` | `classDiagram`, `classDiagram-v2` |
| `Cynefin` | `cynefin`, `cynefin-beta` |
| `Entity` | `erDiagram` |
| `EventModeling` | `eventmodeling` |
| `Flowchart` | `flowchart`, `graph`, `swimlane-beta` |
| `Gantt` | `gantt` |
| `Git` | `gitGraph` |
| `Info` | `info` |
| `Ishikawa` | `ishikawa`, `ishikawa-beta` |
| `Json` | `json`, `json-beta`, `yaml`, `yaml-beta` |
| `Journey` | `journey` |
| `Kanban` | `kanban` |
| `Mindmap` | `mindmap` |
| `Packet` | `packet`, `packet-beta` |
| `Pie` | `pie` |
| `Quadrant` | `quadrantChart` |
| `Radar` | `radar-beta` |
| `Railroad` | `railroad-beta`, `railroad-ebnf-beta`, `railroad-abnf-beta`, `railroad-peg-beta` |
| `Requirement` | `requirementDiagram` |
| `Sankey` | `sankey-beta`, `sankey` |
| `Sequence` | `sequenceDiagram` |
| `State` | `stateDiagram`, `stateDiagram-v2` |
| `Timeline` | `timeline` |
| `TreeView` | `treeView-beta` |
| `Treemap` | `treemap-beta`, `treemap` |
| `Usecase` | `usecase-beta` |
| `Venn` | `venn-beta` |
| `Wardley` | `wardley-beta` |
| `ZenUml` | `zenuml` |

The data flow is source → `MermaidDocument` (AST) → layout → `TextScene` → either `Raster` (cells) and `CellCanvas`, or the geometry layer (`TextScene.Draw` into an `IGeometrySink`): `RgbaRaster` (high resolution) or SVG. Types with a pixel layout (flowchart) can skip cells: `MermaidDiagram.Arrange` turns the AST into a `PixelScene`, which feeds the same sinks. Images then go out as sixel, kitty, iTerm2, PNG or SVG through `Diagramma.Imaging`. Charts are `ChartModel`s (`Diagramma.Charts`), from a host's data or from Mermaid's, and become a `PixelScene` too.

For editor navigation, use `PixelScene.HitTest` to index `PixelScene.Parts` and read `ScenePart.SourceSpan`. It is a nullable `SourceSpan` in UTF-16 offsets into the exact source passed to `Arrange`, and remains valid after reusing or disposing the parser context. It points to the originating syntax node, not necessarily its full declaration: flowchart nodes use their first identifier, and grouped links can share a span. Generated parts and types not yet mapped return null. Mappings cover flowchart, swimlane, sequence, state, class, entity, requirement, mindmap, C4, architecture, kanban, packet, tree view and ishikawa; cell scenes have no parts, and chart points use `ChartView` hit-testing instead. Class and entity members are not separate parts.

`tests/Diagramma.AotCheck` (not in the solution) publishes the whole library with Native AOT; the publish must have no warnings and print the same hash as `dotnet run`. `dotnet run` with `--processors` checks that the hash does not depend on AVX2 or on vector instructions at all, and `--each` prints a hash per drawing. Geometry uses `Between.Lerp` and `PointRotation`, not the runtime's `Lerp`, `Transform` and matrices, which fuse on some processors and would change pixels.

Windows Desktop hosts can reference `Diagramma.Fonts.Windows` and pass `new WindowsFontResolver()` as `PixelLayoutOptions.FontResolver`. It resolves installed families and CSS generic family names, uses WPF for text shaping, measurement and raster coverage, and reports the available family list for SVG. Unavailable families fall back to the core's embedded font; SVG viewers need the selected fonts installed. This opt-in provider requires Windows Desktop, is not Native AOT compatible, and is separate from the host-neutral core and solution. WPF and browser font fallback and metrics may differ; the current font-face measurement API does not include italic style. Run its Windows-only tests separately with `dotnet test tests/Diagramma.Fonts.Windows.Tests/Diagramma.Fonts.Windows.Tests.csproj`.

Tests mirror this layout under `tests/Diagramma.Tests/`. Each type's folder holds both its syntax tests (`<Type>SyntaxTests`) and its render tests (`<Type>Tests`). Tests covering several types are in `Mermaid/Families/`, `Mermaid/Limits/`, `Mermaid/Diagnostics/`, `Mermaid/Themes/` and `Mermaid/Conformance/`, or in `Mermaid/` itself.

## Folders and namespaces
- **Folders follow the code, namespaces the user:** a file lies with the code it belongs to, and its namespace may be that of any folder above. `SourceConventionTests.Namespace_IsInTheFolder` checks that; the compiler's own rule (IDE0130) is off.
- **`Diagramma`** has what every drawing takes: themes, colors, fonts, options and the interfaces of a host. `Layout/Themes/DiagramTheme.cs` is in it.
- **`Diagramma.Mermaid`** has what a program names when it builds, reads or checks a diagram: the builders, the values they take, `MermaidDocument`, `DiagramType` and the diagnostics. `Mermaid/Diagrams/Flowchart/FlowchartNodeShape.cs` is in it.
- **`Diagramma.Mermaid.Syntax` and `Diagramma.Mermaid.Diagrams.*`** have the experimental syntax trees and nothing else that is public.
- **Internal types** are in the namespace of their folder: `Layout/Pixels/Routing/PixelRouter.cs` is in `Diagramma.Layout.Pixels.Routing`.
- **Usings:** a new internal namespace goes into `GlobalUsings.cs`, of the library and of its tests.
- **A layout is where a type is arranged:** `<Type>Layout`, with `.Text.cs` and `.Pixels.cs` where one class does both. Flowchart, sequence and ZenUML have a class for each, such as `FlowchartTextLayout` and `FlowchartPixelLayout`.

## Naming rules
1. **The namespace carries the context, so type names don't repeat it.** It's `RgbaRaster`, not `DiagramRaster`, and `PieParser`, not `MermaidPieParser`.
2. **Entry-point types keep the `Mermaid` prefix,** as Markdig does with `Markdown`, `MarkdownDocument` and `MarkdownPipeline`: `MermaidDiagram`, `MermaidDocument`, `MermaidParserContext`. Consumers import these next to other libraries, so the prefix tells them apart.
3. **Diagram-type types keep the type's name** (`FlowchartNode`, `SequenceMessage`, `ClassMember`). Several types' namespaces can be imported together without ambiguity.
4. **No bare names that collide with the BCL or common UI frameworks** (WPF, WinForms, Avalonia, System.Drawing). Those get a `Scene` or other qualifier: `SceneShape`, `SceneLabel`, `ScenePath`, `ScenePoint`, `SceneStroke`, `SceneStyle`, `ScheduleTaskStatus`, `EdgeCardinality`, and `StyleStatement` (the shared `style` handle; WPF has `Style`). Names with no clash stay bare: `Arrow`, `Link`, `Bounds`, `Area`, `Sector`, `Series`, `Raster`.
5. **No type or member may share a name with a namespace directly under `Diagramma` or `Diagramma.Mermaid`.** Simple-name lookup finds those namespaces first; that's why `GraphLayout.Layout` became `GraphLayout.Arrange`. Diagram-type namespaces sit one level deeper, under `Diagrams`, so members such as `ShapeKind.Entity` or `SequenceBranch.Block` don't clash with them. Two kinds of member are exempt: a member that rule 7 names (`TextSpan`/`Text`, as in `PieTitle.Text` or `SceneLabel.Text`) and an enum member (`ShapeKind.Text`, `ImageProtocol.Sixel`). The clash only hides the namespace inside the declaring type, so it costs that type a qualified `Diagramma.Text.X`, while hosts and other types see no difference; `GraphLayout.Layout` broke because `GraphLayout` itself used `Layout.X`.
6. **Diagram-type namespaces are singular Mermaid names**, with no exceptions. `Diagrams.Class` is allowed by a CA1716 suppression in `GlobalSuppressions.cs`. CA1716 warns that `Class` is a Visual Basic keyword, but C#, F# and PowerShell use it as is, and VB can write `[Class]`.
7. **Text values come in pairs: `XSpan` and `X`.** `XSpan` is the `SourceSpan`; `X` is the raw text over `Source` as a `ReadOnlySpan<char>` (`FlowchartNode.IdSpan`/`Id`). A typed value keeps the pair with a typed `X` (`PieSlice.ValueSpan`/`Value`). A span property never goes without the `Span` suffix, so it's `KeywordSpan`, not `Keyword`. Hosts decode text with `MermaidText`; where a type decodes text its own way, `GetXText()` gives it as a new string (`PieSlice.GetLabelText`).
8. **Spans exclude delimiters, and a `TextForm` says which were written.** Quotes, single quotes, backticks and markdown backticks are never inside a value's span. The form property is named after the value (`LabelForm`, `NameForm`, `ValueForm`, `TextForm`).
9. **Renderer limits belong to layout.** A parser rejects only what Mermaid rejects, plus sanity guards (overflow, non-positive counts). Lengths, counts and ranges that Diagramma can't draw are 3xx diagnostics reported by layout.
10. **Optional values:** an optional number or enum is `T?` (`GitBranch.Order`, `FlowchartSubgraph.Direction`). Optional text is `HasX` beside `XSpan`/`X`, because written-but-empty and absent can differ (`FlowchartNode.HasLabel`, `EntityField.HasComment`). Never let an empty span alone mean absent. A `bool` starts with `Is` or `Has`.
11. **Back-references and containers:** a required back-reference is `Owner` (`EntityField.Owner`, `TimelineEvent.Owner`). An optional typed container is `TryGetX(out XHandle)` (`ZenUmlParticipant.TryGetGroup`), never a default handle. The two sides of a link are `From` and `To`, with `FromEnd`, `ToEnd` and `Line` for how they are drawn. Never return a bare `SyntaxNode` where a handle exists; a member whose target can be several handle types (`StyleClassReference.Owner`, `TryFindItem`) says so in its summary.
12. **Children:** `SyntaxNode.Children<T>()` yields the direct children a handle accepts, without entering nested scopes; `Descendants<T>()` enters them. Handles name their typed children (`ClassDeclaration.Members`, `EntityDeclaration.Fields`, `TimelinePeriod.Events`), each a `SyntaxChildren<T>` struct enumerator.
13. **`Kind` and enums:** `Kind` on a handle is the type's own subtype enum, and an enum used as `Kind` ends in `Kind` (`RequirementRelationKind`); `Node.Kind` is the `SyntaxKind`. `None = 0` is only for `[Flags]` enums and for absence, of a thing or of a modifier (`FlowchartArrowHead.None`, `ChartStacking.None`: no stacking). `Unknown` is for names that are syntax but not in our list (`DirectiveKind.Unknown`, `LinkTarget.Unknown`), so hosts keep them.
14. **One handle per thing.** A handle that matches several kinds says so in its summary (`FlowchartNode` also matches subgraphs). Repeated mentions get their own handle: `BlockNode` is unique per id, `BlockMention` is every mention.
15. **Every public member has a doc comment.** CS1591 is on for the library (warnings are errors); Rendering, Text, Sixel and Layout are excluded in `.editorconfig` until they are documented. `Imaging` is fully documented, and so are the new Rendering types (`RasterOptions`, `RgbaRaster`, `IGeometrySink` and the `Geometry*` command types). Handle summaries give the span, the children and whether the handle is unique.

## Adding a diagram type's AST
Create `Mermaid/Diagrams/<Type>/` with namespace `Diagramma.Mermaid.Diagrams.<Type>` containing:
- `<Type>Syntax.cs`: `Kind` values, side-table rows and `readonly struct` handles.
- `<Type>SyntaxParser.cs`: the span-based parser.
- `<Type>Parser.cs`: the `IDiagramParser` pipeline entry.
- `<Type>Layout.cs`: AST → layout and `TextScene`.

The type's `<Type>Parser` implements `IDiagramParser` and, explicitly, the internal `ITextLayout` (one line that calls `<Type>Layout.Arrange`). Keep it `internal sealed` and register it in `MermaidPipeline.BuiltIn`; `SceneParser` then reaches it through the pipeline with no other change. Add tests under `tests/Diagramma.Tests/Mermaid/Diagrams/<Type>/`. [The syntax tree](#the-syntax-tree) says how a document is stored.

### The syntax tree
`MermaidDocument` owns one flat table of rows for the nodes of every type: kind, span in the source, parent, first and last child, next sibling, and an index into a side table of the type's own (`document.Table<T>()`). Row 0 is the document. Text is kept as spans, never as strings, and ids are found through a table keyed by span. All tables come from `ArrayPool`; a `MermaidParserContext` keeps one document and reuses it, so parsing again allocates nothing. The public handles (`SyntaxNode` and the typed ones) are structs over a row, as `JsonElement` is, and throw once the document is parsed anew or disposed. Only the layout decodes labels, makes strings and applies the limits of a drawing.

### Shared statements
A type parser starts at `MermaidDocument.BodyStart` (the header line, after the preamble). It reads body lines through `SourceLines(document)`, which hands `accTitle`, `accDescr` and `%%{…}%%` to `Preamble.TryStatement`, or it calls `Preamble.TryStatement` itself at each statement start. The parser never sees those statements. Their rows (kinds in the shared `0x0010` block) go under the diagram. A layout that walks rows must skip kinds below `SyntaxKind.FlowchartDiagram`. A body `title` uses the shared `SyntaxKind.Title`; `Title` also matches the older per-type title kinds.

Style and interaction statements go through `StyleStatements` (`Parse` for `classDef`/`class`/`cssClass`/`style`, `StyleClassReference`, `LinkStyle`, `Click`, and `StyleClassDefinition`/`Declarations` for types that validate their own syntax first). A type never defines its own style, class-reference or click kinds.

## Adding a drawing backend
The geometry layer is where every backend plugs in. `TextScene.Draw<TSink>(in RasterSettings, ref TSink)` walks a scene once, decides every shape's real outline, the paint order and the label cells, and sends pixel-space commands to an `IGeometrySink`. The high-resolution rasterizer (`PixelSink`, internal) and SVG (`SvgWriter`, internal, behind `SvgEncoder`) are sinks. All of it is internal. A new output (PDF, say) implements `IGeometrySink` on a struct, or a ref struct when it holds spans, and passes it by reference; the walk is generic with `allows ref struct`, so there is no interface dispatch.

Commands are in pixels, not cells, so producers other than the cell-based walk can use them too. Pixel layout (`PixelScene`) feeds the same sinks. Geometry decisions belong in the walk, not in a sink: a sink only turns commands into its format, and may flatten curves (the rasterizer does) or keep them (SVG does). Name new command types `Geometry<Thing>` (`RgbaColor`, `GeometryStroke`, `GeometryText`, `GeometryFrame`); WPF and Avalonia own the bare `Geometry`, `Pen` and `Brush`. `SOURCES.md` has the command list and the SVG details.

Text legibility is a rendering design invariant: layout should keep unrelated lines and shapes out of label bounds. Edge labels should remain integrated with their connection, with the path interrupted by an inline label or bubble. When routing cannot prevent a collision, preserve readability using an appropriate knockout or halo; do not erase intentional fills or override explicit source styles. Default text on fills should use readable contrast. Eventmodeling's custom fills use the shared sRGB relative-luminance contrast selector; other existing contrast callers still use a brightness heuristic. `PixelLabelObstacles` can interrupt Bézier paths at label bounds without painting on the background; the modern Cynefin layout uses it for transitions and boundaries, and shared graph and flowchart edges use it for edge labels. This is not yet a guarantee of current layouts: other primitive kinds and renderers, unusually thick strokes, transparent backgrounds, gradients and style provenance need shared handling, and some existing diagrams still overlap.
