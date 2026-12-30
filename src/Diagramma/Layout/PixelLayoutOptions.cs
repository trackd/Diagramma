namespace Diagramma.Layout;

/// <summary>Which layout an image is drawn from.</summary>
public enum LayoutMode : byte {
    /// <summary>Pixel layout where the diagram type has one, else the cell grid. The default.</summary>
    Pixels,
    /// <summary>The terminal's cell grid, drawn through the geometry layer.</summary>
    Cells,
}

/// <summary>
/// Options for <c>MermaidDiagram.Arrange</c>. Distances are pixels before <see cref="RasterOptions.Scale"/>. New ones have Mermaid's
/// defaults: a 16 pixel sans serif, 50 pixels between nodes and between ranks.
/// </summary>
public sealed record PixelLayoutOptions {
    /// <summary>What a call without options draws with.</summary>
    internal static readonly PixelLayoutOptions Default = new();

    /// <summary>Pixel layout (the default) or the cell grid for every type.</summary>
    public LayoutMode Mode { get; init; } = LayoutMode.Pixels;
    /// <summary>The font labels are measured with and SVG asks for.</summary>
    public LabelFont Font { get; init; } = new();
    /// <summary>Optional host resolver for source font-family settings, C4 role families, Journey task/title families and Eventmodeling label/data families.</summary>
    public ILabelFontResolver? FontResolver { get; init; }
    /// <summary>
    /// Optional host class registry or CSS context for external Mindmap/Kanban node classes and TreeView name labels.
    /// Resolved paint properties override the built-in palette. Unresolved classes retain the diagram
    /// and report <c>NotRendered</c> at the class name. Cell layouts do not call this resolver.
    /// </summary>
    public IDiagramClassResolver? ClassResolver { get; init; }
    /// <summary>
    /// Optional host icon-font registry for Flowchart/Swimlane/Agentflow icon metadata, Mindmap/Kanban decorations,
    /// Architecture references and TreeView icons/maps.
    /// Glyphs are measured separately from text and painted by the same face in SVG and CPU output.
    /// Unavailable icons use a supported portable glyph or retain the diagram with <c>NotRendered</c>.
    /// Flowchart-family metadata supports no frame or square/circle/rounded frames, top/bottom labels,
    /// and icon heights from 48 to 256 pixels; unsupported heights warn at the source value.
    /// Image URLs, SVG assets, inline Font Awesome text and icon-pack loading remain host concerns or separate work.
    /// Cell layouts do not call this resolver.
    /// </summary>
    public IDiagramIconResolver? IconResolver { get; init; }
    /// <summary>Optional host image lookup for Flowchart and Swimlane metadata, and for label images under <see cref="ImageLabels"/>. Pixels are borrowed; references are never fetched by the library.</summary>
    public IDiagramImageResolver? ImageResolver { get; init; }
    /// <summary>
    /// Mermaid 13's integrator-only <c>imageLabels</c>: whether labels may show images (<c>&lt;img src&gt;</c>, and
    /// <c>![alt](url)</c> in markdown). Off by default, and diagram text cannot turn it on. When it is off, an
    /// <c>&lt;img&gt;</c> tag is shown as written with <see cref="Mermaid.Syntax.DiagnosticCode.HtmlNotRendered"/>, as in Mermaid.
    /// When it is on, labels show images as Mermaid 13 does: an inline box sized by <c>width</c> and <c>height</c> (else a 5 em
    /// square, at most 4000), an SVG <c>&lt;image href&gt;</c>, in PNG the pixels <see cref="ImageResolver"/> returns for the URL
    /// (nothing without them), and in text output the alt text. URLs are http, https, relative or a <c>data:image</c> png, jpeg,
    /// gif or webp; another draws the alt text and warns <see cref="Mermaid.Syntax.DiagnosticCode.UrlRefused"/>, and never
    /// reaches the resolver. A markdown image in a plain label counts toward <see cref="Mermaid.Syntax.DiagnosticCode.MarkdownNotRead"/>.
    /// </summary>
    public bool ImageLabels { get; init; }
    /// <summary>
    /// The id of the SVG, and what the ids inside it start with, as <see cref="Imaging.SvgOptions.IdPrefix"/>, which wins when both are set: a letter
    /// or <c>_</c>, then letters, digits, <c>_</c> and <c>-</c>. Give each SVG in a web page its own when scripts or style sheets look for it.
    /// Without one the SVG has no id, and two drawings in one page share an id inside only for what is the same in both. A PNG has no ids.
    /// </summary>
    public string? IdPrefix { get; init; }
    /// <summary>
    /// Says that the scene becomes a PNG or a terminal image, not an SVG: a ZenUML shortcode such as <c>[rocket]</c> then stays a word
    /// where the font has no such emoji (<see cref="ILabelFontFace.HasGlyph"/>; the built-in font has none) and would draw an empty box.
    /// <c>ToPng</c> and <c>ToTerminal</c> do so themselves.
    /// </summary>
    public bool ForPicture { get; init; }
    /// <summary>
    /// Gives the parts of the drawing Mermaid 13's <c>data-ast</c> ids, which an SVG of it then writes on a transparent region per
    /// part, mapping what is drawn to the source, as Mermaid's <c>output.dataAst</c> does. Each diagram type has its own: a
    /// flowchart's node <c>A</c> is <c>n:A</c>, its group <c>one</c> <c>s:one</c> and its edges <c>e:A&gt;B</c> and
    /// <c>e:A&gt;B#2</c>; a sequence diagram's participant is <c>p:A</c> and its message <c>m:A&gt;B</c>; a pie's slice is
    /// <c>slice:Dogs</c>. What is no part of its own (<see cref="Rendering.PixelScene.Parts"/>), such as a title, an axis or a
    /// class's member, has none. Off by default, when the drawing costs nothing for them. Mermaid writes them by default and calls
    /// them experimental.
    /// </summary>
    public bool DataAst { get; init; }
    /// <summary>
    /// Writes the Mermaid source into the SVG or PNG of the diagram, so that the picture can be opened and changed again:
    /// <see cref="Mermaid.MermaidDiagram.TryReadSource"/> reads it back. On by default. All of the source travels with the picture, its comments
    /// too, and no <see cref="SecurityProfile"/> turns that off: set this to false for a picture that is only the drawing. Terminal pictures and
    /// charts never have it, and neither does a source of more than 8 MB.
    /// </summary>
    public bool IncludeSource { get; init; } = true;
    /// <summary>
    /// What arrange trusts of the source: links and callbacks kept on parts, BiDi controls in labels, source length, references
    /// passed to the resolvers, the source's configuration and a deadline. Null is <see cref="SecurityProfile.Standard"/>.
    /// </summary>
    public SecurityProfile? Security { get; init; }
    /// <summary>Space between neighboring boxes of one rank, 0–1000.</summary>
    public float NodeSpacing { get; init; } = 50;
    /// <summary>Space between ranks, 24–1000. Labels add their own size.</summary>
    public float RankSpacing { get; init; } = 50;
    /// <summary>Space between neighboring edges that pass through one rank, 1–1000.</summary>
    public float EdgeSpacing { get; init; } = LayoutSettings.DefaultEdgeSpacing;
    /// <summary>Space between a label and its box above and below, 0–200; the sides get twice as much.</summary>
    public float Padding { get; init; } = 10;
    /// <summary>Space around the drawing, 8–1000. Null is the type's own, 8 for most.</summary>
    public float? Margin { get; init; }
    /// <summary>Node labels wrap at spaces beyond this width; at least 1. Null is the type's own, 200 for most.
    /// As in Mermaid 13, class text (names, members and notes) and block labels are not wrapped; only class headers, member
    /// rows and notes above 512 characters use this width, preferring comma boundaries and splitting oversized words at
    /// grapheme boundaries. <see cref="Width"/> still narrows class text to fit the host. Until the host sets it, a state
    /// diagram wraps its labels, and an ER diagram the name of an entity without attributes, at Mermaid 13's 120 (or the source's
    /// <c>state.wrappingWidth</c> or <c>er.wrappingWidth</c>).
    /// </summary>
    public float? WrapWidth { get; init; }
    /// <summary>
    /// Optional positive finite width budget in pixels before raster scaling. Flowchart, agentflow, class, state,
    /// requirement, ER, JSON and use case pixel layouts reduce their spacing, and turn a horizontal layout downward under 640 pixels, when
    /// they exceed this budget; Gantt rounds its budget up
    /// to a whole pixel and caps it at 16,384 pixels. This is not a hard fit guarantee.
    /// Mindmap uses a narrow budget to tighten default rank gaps and cap per-node wrapping without shrinking fonts
    /// or changing branch sides; custom rank spacing remains authoritative, and long words may still overflow.
    /// Legacy C4 grids may wrap default rows and compact implicit gaps/padding using measured node and label sizes. Authored row counts are kept;
    /// horizontal container directions and directional relationship layouts retain their placement.
    /// Classic connected C4 layouts with implicit directions may use the shared responsive layered layout when default
    /// node/rank spacing is used. Direction declarations, directional ports and authored relationship offsets preserve intrinsic placement.
    /// An ER table keeps its rows, fonts and minimum widths, so dense rows can still overflow.
    /// Horizontal Swimlane layouts may wrap plain labels and relax implicit node minima while keeping their direction,
    /// lanes, fonts and authored spacing/minima. Vertical Swimlanes wrap plain labels within measured lane strips/cells;
    /// rich labels and explicit constraints may retain intrinsic overflow.
    /// A Sankey network narrows to it from its own width. C4 beta bounds legend wrapping and may wrap oversized
    /// card fields at grapheme boundaries or relax implicit card minima, retaining directions, fonts, explicit widths,
    /// padding and disabled wrapping. Person heads and measured text remain geometric minima.
    /// Long beta chart titles and boundary captions may wrap within the host budget while retaining their styled text.
    /// Sequence titles may wrap to the host width while retaining their font and authored line breaks; explicitly
    /// disabled wrapping and unbreakable words retain intrinsic width.
    /// Eventmodeling may reclaim unused default lane-header reserve while keeping card sizes, fonts, chronological
    /// placement, label clearance and source padding. Long headers and dense timelines can retain intrinsic overflow.
    /// XY charts can tighten an implicit canvas after measuring the natural layout, preserving visible titles,
    /// legends, axes, category labels and data. Authored widths and bar-value-label layouts retain intrinsic sizing;
    /// an unsafe fit keeps the natural layout instead of hiding content.
    /// Packet may tighten implicit bit-cell widths while retaining bit rows, font sizes and measured number/reference-label
    /// room. Explicit bit widths and padding remain authored constraints; dense fields may retain intrinsic overflow.
    /// Wardley tightens an implicit canvas width and measures stage captions without changing normalized visibility/evolution
    /// values. Authored canvas widths and size declarations remain unchanged; captions and automatic names can wrap.
    /// Modern Cynefin may tighten an implicit canvas, wrap domain descriptions/badges and reserve vertical centre space.
    /// Explicit Cynefin canvases retain their measured-growth policy; classic layouts retain intrinsic sizing.
    /// Treemap tightens an implicit canvas while keeping value proportions and wrapping long section/leaf captions;
    /// explicit node widths stay authoritative, and genuinely tiny areas may not have room for visible labels.
    /// Horizontal Timeline may tighten columns and implicit reserves while preserving period/event order and font sizes.
    /// Authored downward timelines retain their orientation; many periods or large host margins may still overflow.
    /// ZenUML may relax implicit participant minima and gaps to measured text and glyph clearance, retaining participant
    /// order, fonts, authored participant widths, actor margins and nondefault host node spacing.
    /// Dense interactions can retain intrinsic overflow.
    /// Other diagram layouts may retain intrinsic sizes; cell layouts ignore it.
    /// </summary>
    public float? Width { get; init; }
    /// <summary>Maximum nodes, as Mermaid 13 counts them: a flowchart's or agentflow's nodes, a class diagram's classes, a state
    /// diagram's states and an ER diagram's entities. Their groups and notes, each kind apart, may be as many again.
    /// Other graph types count their groups and notes with their nodes.
    /// Flowchart, C4, State, Class, JSON, XY, Architecture, Block, Mindmap, Kanban, Git, Journey, Timeline, Treemap and Gantt
    /// report <c>TooManyNodes</c>; JSON counts tables and their rows.
    /// XY charts count authored series, data values and category labels, including subsequently replaced or clipped items.
    /// Git counts the implicit main branch and every commit/branch command, including replaced commits.
    /// Timeline counts sections, periods and event boxes; Block also counts layout spacers.
    /// Class also bounds each class's member list separately by this budget, reporting <c>TooManyStatements</c>.
    /// Other lowerings may retain smaller internal limits.
    /// Null, a type whose largest diagrams draw within about two seconds takes Mermaid 13's 10,000 (docs/guide/limits-and-security.md says which);
    /// every other type takes 2,000. A value set here applies to every type.
    /// </summary>
    public int? MaxNodes { get; init; }
    /// <summary>Maximum graph edges. The line to a note counts, but not in class and state diagrams, as in Mermaid 13.
    /// Flowchart, C4, State, Class, JSON, Architecture, Block, Mindmap, Git and Timeline report <c>TooManyEdges</c>;
    /// other lowerings may retain smaller internal limits.
    /// Null, a type whose largest diagrams draw within about two seconds takes Mermaid 13's 5,000 (docs/guide/limits-and-security.md says which);
    /// every other type takes 4,000. A value set here applies to every type.
    /// </summary>
    public int? MaxEdges { get; init; }
    /// <summary>Maximum decoded UTF-16 code units per node, group or edge label in flowchart, swimlane, Agentflow, Block, c4-beta and State pixels.
    /// Block also applies this budget to block arrows and metadata labels; cell limits remain unchanged.
    /// Class applies it separately to displayed headers (including generics and annotations), namespace captions,
    /// member rows, notes, relationship text and endpoint multiplicity labels, including retained line breaks. Its cell limits remain unchanged.
    /// State also applies this budget to note text and joined descriptions, including their line breaks.
    /// c4-beta also bounds individual authored fields before markup processing.
    /// JSON applies it to keys, displayed values and path headers. XY charts apply it to titles, category labels and series names.
    /// Timeline applies it separately to body titles, section captions, periods and events; cell limits remain unchanged.
    /// ZenUML participant, group, reference and guard captions count decoded source escapes before rich markup processing.
    /// Its comment labels count retained lines without comment markers or their surrounding indentation.
    /// Other lowerings retain their own limits.
    /// </summary>
    public int MaxLabelLength { get; init; } = 16_384;
    /// <summary>Entry budget for each source style table and each assigned-class list, the same in every type that takes <c>classDef</c>,
    /// <c>class</c> and <c>style</c>.
    /// Existing entries may be updated without consuming another table entry.
    /// Mindmap and Kanban count external class-name references across the diagram.
    /// </summary>
    public int MaxStyleEntries { get; init; } = Mermaid.Diagrams.MermaidLimits.MaxStyleEntries;
    /// <summary>
    /// Graph-layout budget for boxes, the places where edges cross group borders, and edge bends (a long edge bends once per rank
    /// it passes). Past it the layered layout still draws within it: edges end at the groups around them, and the longest go
    /// straight, with a <c>StraightRoutes</c> warning. Only when the boxes alone are more, or in another engine, is it <c>TooManyVertices</c>. Custom layouts such as Eventmodeling do not use this budget.
    /// </summary>
    public int MaxVertices { get; init; } = 200_000;
    /// <summary>Maximum nested group levels; leaves inside the last permitted group do not consume another level.
    /// Flowcharts and State report <c>SubgraphTooDeep</c>, C4, Class and JSON report <c>NestingTooDeep</c> and the other graph types report <c>NestingTooDeep</c>.
    /// JSON counts nested collection levels, including collection-only arrays without their own table.
    /// Treemap also reports <c>NestingTooDeep</c> for groups beyond this budget.
    /// Some diagram lowerings retain smaller internal limits.
    /// Null, a type whose largest diagrams draw within about two seconds takes Mermaid 13's 100 (docs/guide/limits-and-security.md says which);
    /// every other type takes 32. A value set here applies to every type.
    /// </summary>
    public int? MaxDepth { get; init; }
    /// <summary>
    /// The colors and the look to draw with. It wins over a theme in the source (<c>%%{init: {"theme": "dark"}}%%</c>, or <c>config</c> in front matter),
    /// whose <c>themeVariables</c> are then left out too. When null, the source's own theme draws, or else <see cref="DefaultTheme"/>.
    /// <see cref="DiagramTheme.Terminal"/> draws in the host's colors: light lines and no page.
    /// </summary>
    public DiagramTheme? Theme { get; init; }
    /// <summary>
    /// The colors and the look for a source that names no theme; <see cref="DiagramTheme.Default"/> when null. The source's <c>themeVariables</c> change it.
    /// A source's <c>theme: auto</c>, which a browser answers from the system's color scheme, asks this theme: a dark one (<see cref="DiagramTheme.Dark"/>)
    /// draws it dark, any other light. <see cref="Theme"/> wins over it.
    /// </summary>
    public DiagramTheme? DefaultTheme { get; init; }
    /// <summary>
    /// The page's color, as <c>new(0xFFFFFF)</c>, in place of the theme's, also of a theme that the source names; the theme's when null.
    /// <see cref="RgbaColor.Transparent"/> leaves the page out, and nothing between that and an opaque color is allowed. What is drawn on the
    /// page keeps its colors. A drawing with <see cref="DiagramTheme.Terminal"/> has no page: <see cref="RasterOptions.Background"/> gives it one.
    /// </summary>
    public RgbaColor? Background { get; init; }
    /// <summary>
    /// Optional host CSS context for source <c>themeVariables</c> and the top-level <c>fontFamily</c>.
    /// Called once per effective value on pixel layout when <see cref="Theme"/> is null.
    /// Unresolved values retain the usual behavior and diagnostics; resolved values must be supported
    /// by the corresponding renderer. This does not resolve other source CSS or diagram options.
    /// </summary>
    public IThemeValueResolver? ThemeValueResolver { get; init; }
    /// <summary>Width in cells for the cell grid, at least 8.</summary>
    public int CellColumns { get; init; } = 80;
    /// <summary>
    /// Current wall-clock time for a Gantt today marker and the date fallback for wholly unknown dependency lists,
    /// without time-zone conversion. Null uses the local clock when arranging. Dependency fallbacks use midnight.
    /// </summary>
    public DateTime? Now { get; init; }
    /// <summary>
    /// The culture the drawing writes dates and numbers in: Gantt axis dates (month and day names, <c>%x</c>, <c>%X</c>,
    /// <c>%c</c>, <c>%p</c>, and a typed <c>/</c> or <c>:</c> as the culture's separators), and the values, ticks, percentages
    /// and data labels of the chart types, with the culture's decimal and grouping marks. Null, the default, is
    /// what Mermaid 13 writes on every machine: English names, d3's en-US forms, separators as typed. The machine's culture is
    /// never read, and reading source, configuration and data never depends on this one.
    /// </summary>
    public CultureInfo? Culture { get; init; }
}
