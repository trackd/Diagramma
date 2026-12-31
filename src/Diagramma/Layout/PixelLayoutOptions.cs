namespace Diagramma;

/// <summary>Which layout an image is drawn from.</summary>
public enum LayoutMode : byte {
    /// <summary>Pixel layout where the diagram type has one, else the cell grid. The default.</summary>
    Pixels,
    /// <summary>The terminal's cell grid, drawn through the geometry layer.</summary>
    Cells,
}

/// <summary>
/// How a diagram is laid out for SVG and images: its theme, distances, limits and trust. Every call that draws them takes these options.
/// Distances are pixels before <see cref="RasterOptions.Scale"/>. New ones have Mermaid's
/// defaults: a 16 pixel sans serif, 50 pixels between nodes and between ranks.
/// </summary>
/// <example><code>
/// var layout = new PixelLayoutOptions { Theme = DiagramTheme.Default, NodeSpacing = 30 };
/// PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --&gt; B", layout);
/// var renderer = new ImageRenderer();
/// File.WriteAllText("diagram.svg", renderer.RenderSvg(scene));
/// File.WriteAllBytes("diagram.png", renderer.RenderPng(scene));
/// </code></example>
public sealed record PixelLayoutOptions {
    /// <summary>What a call without options draws with.</summary>
    internal static readonly PixelLayoutOptions Default = new();

    /// <summary>Pixel layout (the default) or the cell grid for every type.</summary>
    public LayoutMode Mode { get; init; } = LayoutMode.Pixels;
    /// <summary>The font labels are measured with and SVG asks for.</summary>
    public LabelFont Font { get; init; } = new();
    /// <summary>
    /// Finds the font of the labels: the default one, and any that the diagram names. Give a <see cref="FontFile"/> to draw with a font of your own.
    /// </summary>
    public ILabelFontResolver? FontResolver { get; init; }
    /// <summary>
    /// Finds the style of a class that a mindmap, Kanban board or tree view names but does not define, such as one of your page's style sheet.
    /// </summary>
    /// <remarks>
    /// What it gives wins over the built-in colors. A class that it does not know is reported as <see cref="DiagnosticCode.NotRendered"/>, and
    /// the diagram is drawn without it. The cell grid does not ask it.
    /// </remarks>
    public IDiagramClassResolver? ClassResolver { get; init; }
    /// <summary>
    /// Finds the icons that a source names, as glyphs of an icon font. An icon that it does not have is drawn as a built-in one where there is
    /// one, or left out with a <see cref="DiagnosticCode.NotRendered"/> warning.
    /// </summary>
    /// <remarks>
    /// Asked for the icons of flowcharts, swimlanes, agentflows, mindmaps, Kanban boards, architecture diagrams and tree views. In the first three an
    /// icon can have a square, a circle, a rounded frame or none, a label above or below, and a height from 48 to 256 pixels. Icons can't
    /// come from a URL or an SVG file. The cell grid does not ask it.
    /// </remarks>
    public IDiagramIconResolver? IconResolver { get; init; }
    /// <summary>
    /// Finds the pixels of the images that flowcharts and swimlanes name, and of those in labels when <see cref="ImageLabels"/> is on. The library
    /// itself never fetches an image. Leave the pixels as they are for as long as a scene uses them.
    /// </summary>
    public IDiagramImageResolver? ImageResolver { get; init; }
    /// <summary>
    /// Whether labels may show images: <c>&lt;img src&gt;</c>, and <c>![alt](url)</c> in markdown. Off by default, and the text of a diagram can't
    /// turn it on.
    /// </summary>
    /// <remarks>
    /// <para>When off, an <c>&lt;img&gt;</c> tag is shown as written, with a <see cref="DiagnosticCode.HtmlNotRendered"/> warning.</para>
    /// <para>When on, an image has the size of its <c>width</c> and <c>height</c>, at most 4000, or else is a square of 5 em. An SVG refers to
    /// its URL, a PNG has the pixels that <see cref="ImageResolver"/> gives for it, and text shows the alt text.</para>
    /// <para>A URL is http, https, relative, or a <c>data:image</c> of type png, jpeg, gif or webp. Any other is not given to the resolver: its alt
    /// text is drawn, with a <see cref="DiagnosticCode.UrlRefused"/> warning. A markdown image in a label that is not markdown gives
    /// <see cref="DiagnosticCode.MarkdownNotRead"/>.</para>
    /// </remarks>
    public bool ImageLabels { get; init; }
    /// <summary>
    /// The id of the SVG, and what the ids inside it start with, as <see cref="SvgOptions.IdPrefix"/>, which wins when both are set: a letter
    /// or <c>_</c>, then letters, digits, <c>_</c> and <c>-</c>. Give each SVG in a web page its own when scripts or style sheets look for it.
    /// Without one the SVG has no id, and two drawings in one page share an id inside only for what is the same in both. A PNG has no ids.
    /// </summary>
    /// <exception cref="ArgumentException">It has white space or a control character, which no id can have.</exception>
    public string? IdPrefix { get => _idPrefix; init => _idPrefix = SvgOptions.CheckedId(value, nameof(IdPrefix)); }
    private readonly string? _idPrefix;
    /// <summary>
    /// Says that the scene becomes a PNG or a terminal image, not an SVG: a ZenUML shortcode such as <c>[rocket]</c> then stays a word
    /// where the font has no such emoji (<see cref="ILabelFontFace.HasGlyph"/>; the built-in font has none) and would draw an empty box.
    /// <c>ToPng</c> and <c>ToTerminal</c> do so themselves.
    /// </summary>
    public bool ForPicture { get; init; }
    /// <summary>
    /// Whether an SVG says which part of the source each part of the drawing is, for scripts. Off by default.
    /// </summary>
    /// <remarks>
    /// <para>Every part then has <c>data-ast</c> with the id that Mermaid 13 gives it, <c>data-part</c> with its place in
    /// <see cref="Rendering.PixelScene.Parts"/> of this drawing, and <c>data-id</c> with its name in the source, if it has one.</para>
    /// Each type of diagram has its own ids. A flowchart's node <c>A</c> is <c>n:A</c>, its group <c>one</c> is <c>s:one</c>, and its edges are
    /// <c>e:A&gt;B</c> and <c>e:A&gt;B#2</c>. A sequence diagram's participant is <c>p:A</c> and its message <c>m:A&gt;B</c>. A pie's slice is
    /// <c>slice:Dogs</c>. What is not in <see cref="Rendering.PixelScene.Parts"/>, such as a title or an axis, has none.
    /// </remarks>
    public bool DataAst { get; init; }
    /// <summary>
    /// Writes the Mermaid source into the SVG or PNG of the diagram, so that the picture can be opened and changed again:
    /// <see cref="Mermaid.MermaidDiagram.TryReadSource"/> reads it back. On by default. All of the source travels with the picture, its comments
    /// too, and no <see cref="SecurityProfile"/> turns that off: set this to false for a picture that is only the drawing. Terminal pictures and
    /// charts never have it, and neither does a source of more than 8 MB.
    /// </summary>
    public bool IncludeSource { get; init; } = true;
    /// <summary>
    /// How much the source is trusted: its links, callbacks, images and settings, its length, and how long the layout may take. Null is
    /// <see cref="SecurityProfile.Standard"/>.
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
    /// <summary>The width at which the label of a node wraps, at a space; at least 1. Null is the type's own, 200 for most.</summary>
    /// <remarks>
    /// State diagrams, and the names of entities without attributes, wrap at 120, or at the source's <c>state.wrappingWidth</c> or
    /// <c>er.wrappingWidth</c>. As in Mermaid 13, the labels of a block diagram do not wrap, and those of a class diagram only when a header,
    /// member or note has more than 512 characters. <see cref="Width"/> can still narrow the texts of a class diagram.
    /// </remarks>
    public float? WrapWidth { get; init; }
    /// <summary>
    /// The width in pixels, before raster scaling, that the drawing should fit into. It is a wish and no guarantee: a type that knows it
    /// narrows its spacing and wraps labels, but letters keep their size, what the source sets stays, and a drawing that can't be made that
    /// narrow is wider, never cut off. Any finite number above 0; null, the default, is the diagram's own width. The guide says what each type
    /// does with it, in docs/guide/diagram-types.md. The cell grid takes <see cref="CellColumns"/> instead.
    /// </summary>
    public float? Width { get; init; }
    /// <summary>
    /// The most nodes that a diagram may have; one with more is refused with <see cref="DiagnosticCode.TooManyNodes"/>. Null is the
    /// type's own: Mermaid 13's 10,000 for most types and 2,000 for the others, as docs/guide/limits-and-security.md says. A number set here is for every type.
    /// </summary>
    /// <remarks>
    /// <para>As in Mermaid 13, these are the nodes of a flowchart or agentflow, the classes of a class diagram, the states of a state diagram and the
    /// entities of an ER diagram. There may be as many groups again, and as many notes. Other types count groups and notes as nodes.</para>
    /// <para>Some types count more than their boxes: JSON its tables and their rows, a chart its series, values and category names, a git graph
    /// its commits and branches, a timeline its sections, periods and events, and a block diagram its spaces. In a class diagram, one class
    /// may also have this many members (<see cref="DiagnosticCode.TooManyStatements"/>).</para>
    /// <para>Some types also have a smaller limit of their own, which this does not raise.</para>
    /// </remarks>
    public int? MaxNodes { get; init; }
    /// <summary>
    /// The most edges that a diagram may have; one with more is refused with <see cref="DiagnosticCode.TooManyEdges"/>. Null is the
    /// type's own: Mermaid 13's 5,000 for most types and 4,000 for the others, as docs/guide/limits-and-security.md says. A number set here is for every type.
    /// </summary>
    /// <remarks>
    /// The line to a note counts, but not in class and state diagrams, as in Mermaid 13. Some types also have a smaller limit of their own, which
    /// this does not raise.
    /// </remarks>
    public int? MaxEdges { get; init; }
    /// <summary>
    /// The most characters that one label may have; a diagram with a longer one is refused with <see cref="DiagnosticCode.TextTooLong"/>.
    /// </summary>
    /// <remarks>
    /// Characters are counted as in <see cref="string.Length"/>, after codes such as <c>#quot;</c> are read, with line breaks. Each text counts by
    /// itself: the label of a node, group or edge, a note, a member of a class, a key or value of JSON, a title or category of a chart, an
    /// event of a timeline. Some types, and the cell grid, have a limit of their own, which this does not raise.
    /// </remarks>
    public int MaxLabelLength { get; init; } = 16_384;
    /// <summary>
    /// The most styles that a source may set with <c>classDef</c> and <c>style</c>, and the most classes that it may give to nodes. A diagram with more
    /// is refused with <see cref="DiagnosticCode.StyleLimitExceeded"/>.
    /// </summary>
    /// <remarks>Setting the same style again does not count again. In mindmaps and Kanban boards every use of a class counts.</remarks>
    public int MaxStyleEntries { get; init; } = Mermaid.Diagrams.MermaidLimits.MaxStyleEntries;
    /// <summary>
    /// How much work the layout of a graph may be: its boxes, the places where edges cross the border of a group, and one bend of an edge for
    /// each rank that it passes.
    /// </summary>
    /// <remarks>
    /// Past it the diagram is still drawn, but plainer: edges end at the groups around their nodes, and the longest go straight, with a
    /// <see cref="DiagnosticCode.StraightRoutes"/> warning. It is refused with <see cref="DiagnosticCode.TooManyVertices"/> only
    /// when the boxes alone are more, or when it asks for another layout than the usual one. Types that are not laid out as a graph, such as
    /// event models, do not use it.
    /// </remarks>
    public int MaxVertices { get; init; } = 200_000;
    /// <summary>
    /// How many groups may stand inside each other. A diagram with more is refused with <see cref="DiagnosticCode.NestingTooDeep"/>, a
    /// flowchart or state diagram with <see cref="DiagnosticCode.SubgraphTooDeep"/>. Null is the type's own: Mermaid 13's 100 for most types
    /// and 32 for the others, as docs/guide/limits-and-security.md says. A number set here is for every type.
    /// </summary>
    /// <remarks>
    /// What stands in the innermost group does not count as a level. JSON counts objects and arrays inside each other. Some types also have a
    /// smaller limit of their own, which this does not raise.
    /// </remarks>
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
    /// The page's color, as <c>0xFFFFFF</c>, in place of the theme's, also of a theme that the source names; the theme's when null.
    /// <see cref="RgbaColor.Transparent"/> leaves the page out, and nothing between that and an opaque color is allowed. What is drawn on the
    /// page keeps its colors. A drawing with <see cref="DiagramTheme.Terminal"/> has no page: <see cref="RasterOptions.Background"/> gives it one.
    /// </summary>
    public RgbaColor? Background { get; init; }
    /// <summary>
    /// Finds the value of a theme variable or <c>fontFamily</c> that the source writes as CSS, such as <c>var(--brand)</c>. Not asked when
    /// <see cref="Theme"/> is set.
    /// </summary>
    /// <remarks>
    /// It is asked once for each value. One that it does not know is read as without a resolver, with the same warnings. The value it gives must
    /// be one that the diagram can use, such as a color. Other CSS in the source is not resolved.
    /// </remarks>
    public IThemeValueResolver? ThemeValueResolver { get; init; }
    /// <summary>Width in cells for the cell grid, at least 8.</summary>
    public int CellColumns { get; init; } = 80;
    /// <summary>
    /// The time that a Gantt chart takes as now, for its today marker and for the parts of a date that the chart's date format leaves
    /// out. A task that waits only for tasks that don't exist starts at midnight of that day. The time is used as it is, in no time zone. Null reads
    /// the local clock.
    /// </summary>
    public DateTime? Now { get; init; }
    /// <summary>
    /// The culture that the drawing writes dates and numbers in. Null, the default, writes them as Mermaid 13 does, in English and the same on every
    /// machine: the culture of the machine is never used.
    /// </summary>
    /// <remarks>
    /// It is for the dates on a Gantt chart's axis (names of months and days, <c>%x</c>, <c>%X</c>, <c>%c</c> and <c>%p</c>, and a written <c>/</c>
    /// or <c>:</c>), and for the values, ticks, percentages and data labels of charts. It never changes how the source is read.
    /// </remarks>
    public CultureInfo? Culture { get; init; }
}
