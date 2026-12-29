using System.Diagnostics.CodeAnalysis;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Mindmap;

namespace Diagramma.Mermaid;

/// <summary>Library entry point for Mermaid source.</summary>
public static class MermaidDiagram {
    /// <summary>Starts a flowchart.</summary>
    /// <param name="direction">The direction the edges flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static FlowchartBuilder Flowchart(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new FlowchartBuilder(direction), settings);

    /// <summary>Starts a sequence diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static SequenceBuilder Sequence(MermaidSettings? settings = null) => With(new SequenceBuilder(), settings);

    /// <summary>Starts a pie chart.</summary>
    /// <param name="showValues">Whether the legend shows each value.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static PieChartBuilder PieChart(bool showValues = false, MermaidSettings? settings = null) => With(new PieChartBuilder(showValues), settings);

    /// <summary>Starts an entity relationship diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static EntityDiagramBuilder EntityDiagram(MermaidSettings? settings = null) => With(new EntityDiagramBuilder(), settings);

    /// <summary>Starts a class diagram.</summary>
    /// <param name="direction">The direction the relations run in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static ClassDiagramBuilder ClassDiagram(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new ClassDiagramBuilder(direction), settings);

    /// <summary>Starts a state diagram.</summary>
    /// <param name="direction">The direction the transitions run in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static StateDiagramBuilder StateDiagram(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new StateDiagramBuilder(direction), settings);

    /// <summary>Starts a Gantt chart.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static GanttBuilder Gantt(MermaidSettings? settings = null) => With(new GanttBuilder(), settings);

    /// <summary>Starts a chart of bars and lines.</summary>
    /// <param name="horizontal">Whether the bars lie, with the categories from top to bottom.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static XyChartBuilder XyChart(bool horizontal = false, MermaidSettings? settings = null) => With(new XyChartBuilder(horizontal), settings);

    /// <summary>Starts a mindmap.</summary>
    /// <param name="root">What the topic in the middle shows.</param>
    /// <param name="shape">The shape of that topic.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome, for that topic: <c>fa fa-book</c>. None when left out.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static MindmapBuilder Mindmap(MermaidLabel root, MindmapNodeShape shape = MindmapNodeShape.Default, string? icon = null, MermaidSettings? settings = null) =>
        With(new MindmapBuilder(root, shape, icon), settings);

    /// <summary>Starts a timeline.</summary>
    /// <param name="direction">Whether it runs from left to right or from top to bottom; it has no other directions.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static TimelineBuilder Timeline(DiagramDirection direction = DiagramDirection.LeftToRight, MermaidSettings? settings = null) => With(new TimelineBuilder(direction), settings);

    /// <summary>Starts a user journey.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static JourneyBuilder Journey(MermaidSettings? settings = null) => With(new JourneyBuilder(), settings);

    /// <summary>Starts a Kanban board.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static KanbanBuilder Kanban(MermaidSettings? settings = null) => With(new KanbanBuilder(), settings);

    /// <summary>Starts a tree of folders and files.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static TreeViewBuilder TreeView(MermaidSettings? settings = null) => With(new TreeViewBuilder(), settings);

    /// <summary>Starts a treemap.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static TreemapBuilder Treemap(MermaidSettings? settings = null) => With(new TreemapBuilder(), settings);

    /// <summary>Starts a fishbone diagram, also called an Ishikawa diagram.</summary>
    /// <param name="effect">What is to be explained, at the head of the fish.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static IshikawaBuilder Ishikawa(string effect, MermaidSettings? settings = null) => With(new IshikawaBuilder(effect), settings);

    /// <summary>Starts an event model.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static EventModelingBuilder EventModeling(MermaidSettings? settings = null) => With(new EventModelingBuilder(), settings);

    /// <summary>Starts a railroad diagram, which draws the rules of a grammar.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static RailroadBuilder Railroad(MermaidSettings? settings = null) => With(new RailroadBuilder(), settings);

    /// <summary>Draws JSON as a tree. For an object of your own, give <c>JsonSerializer.Serialize(value)</c>.</summary>
    /// <param name="json">The JSON. It is checked, so nothing in it can become a statement of the diagram.</param>
    /// <param name="direction">Where the tree grows to.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <exception cref="ArgumentException">The text is not JSON.</exception>
    public static JsonBuilder Json(string json, DiagramDirection direction = DiagramDirection.LeftToRight, MermaidSettings? settings = null) => With(new JsonBuilder(json, direction), settings);

    /// <summary>Starts a ZenUML sequence diagram, in which a call holds what it leads to.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static ZenUmlBuilder ZenUml(MermaidSettings? settings = null) => With(new ZenUmlBuilder(), settings);

    /// <summary>Starts a git graph. The builder stands for its first branch; see <see cref="GitGraphBuilder"/>.</summary>
    /// <param name="direction">Where the commits go: left to right, top to bottom or bottom to top.</param>
    /// <param name="mainBranch">The name of the first branch: letters, digits, <c>-</c>, <c>_</c>, <c>.</c> and <c>/</c>.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static GitGraphBuilder GitGraph(DiagramDirection direction = DiagramDirection.LeftToRight, string mainBranch = "main", MermaidSettings? settings = null) =>
        With(new GitGraphBuilder(direction, mainBranch), settings);

    /// <summary>Starts a quadrant chart: points on two axes, <b>x before y</b>.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static QuadrantBuilder Quadrant(MermaidSettings? settings = null) => With(new QuadrantBuilder(), settings);

    /// <summary>Starts a radar chart.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static RadarBuilder Radar(MermaidSettings? settings = null) => With(new RadarBuilder(), settings);

    /// <summary>Starts a Sankey diagram. Its nodes are added by the flows that name them.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static SankeyBuilder Sankey(MermaidSettings? settings = null) => With(new SankeyBuilder(), settings);

    /// <summary>Starts a packet diagram: the fields of a message, bit by bit.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static PacketBuilder Packet(MermaidSettings? settings = null) => With(new PacketBuilder(), settings);

    /// <summary>Starts a Venn diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static VennBuilder Venn(MermaidSettings? settings = null) => With(new VennBuilder(), settings);

    /// <summary>Starts a Cynefin diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static CynefinBuilder Cynefin(MermaidSettings? settings = null) => With(new CynefinBuilder(), settings);

    /// <summary>Starts a Wardley map. Places on it are given as <b>visibility before evolution</b>.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    public static WardleyBuilder Wardley(MermaidSettings? settings = null) => With(new WardleyBuilder(), settings);

    private static TBuilder With<TBuilder>(TBuilder builder, MermaidSettings? settings) where TBuilder : MermaidBuilder {
        if (settings is not null)
            builder.SetSettings(settings);
        return builder;
    }

    /// <summary>
    /// Parses supported Mermaid syntax into a retained scene. Sources longer than 50,000 UTF-16 code units fail: cell scenes
    /// have that limit; <see cref="Arrange(string, PixelLayoutOptions?)"/> draws images and SVG, which have no such limit.
    /// </summary>
    /// <exception cref="MermaidException">
    /// The source has an error, breaks a limit, or is valid but cannot be drawn as cells. As Mermaid 13's <c>MermaidError</c>,
    /// its <see cref="MermaidException.Code"/> is <c>SYNTAX</c>, <c>SEMANTIC</c>, <c>LIMIT</c>, <c>UNSUPPORTED_DIAGRAM</c> or
    /// <c>UNSUPPORTED_FORMAT</c>, its message is the first error's code frame, and <see cref="MermaidException.ShortMessage"/>
    /// is one line.
    /// </exception>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="options">The width to fit into and the rest of the layout; the defaults when null.</param>
    public static TextScene ArrangeText(string source, TextLayoutOptions? options = null) {
        ArgumentNullException.ThrowIfNull(source);
        options ??= TextLayoutOptions.Default;
        return ArrangeText(source, options.Width, options);
    }

    private static TextScene ArrangeText(string source, int width, TextLayoutOptions options) {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 8);
        if (SceneParser.Refused(source.Length, options.Security) is { } limit)
            throw MermaidException.From(source, [SceneParser.Refusal(limit, source.Length, options.Security)]);
        MermaidDocument document = SceneParser.ParseCached(source, options.Security);
        if (SceneParser.TryLower(document, width, options.Culture, options.Now, options.Security, out TextScene? scene))
            return scene!;
        throw MermaidException.From(source, document.Diagnostics);
    }

    /// <summary>
    /// Parses supported Mermaid syntax into a retained scene; returns false for unsupported input or layout, and for sources
    /// longer than 50,000 UTF-16 code units or than <see cref="TextLayoutOptions.Security"/> allows; no source makes it throw. To learn why one
    /// failed, call <see cref="ArrangeText(string, TextLayoutOptions?)"/>, whose exception has the diagnostics, or <see cref="ArrangeText(MermaidDocument, TextLayoutOptions?)"/> on a parsed document, which adds
    /// them to <see cref="MermaidDocument.Diagnostics"/>.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="scene">The scene, when the source can be drawn as cells.</param>
    /// <param name="options">The width to fit into and the rest of the layout; the defaults when null.</param>
    public static bool TryArrangeText(string source, [NotNullWhen(true)] out TextScene? scene, TextLayoutOptions? options = null) {
        ArgumentNullException.ThrowIfNull(source);
        options ??= TextLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Width, 8);
        if (SceneParser.TryCreateScene(source, options.Width, options.Culture, options.Now, options.Security, out TextScene? created)) {
            scene = created!;
            return true;
        }
        scene = null;
        return false;
    }

    /// <summary>
    /// Lowers a parsed document to a retained scene without parsing again; returns null when the document has errors or
    /// Diagramma cannot draw it. Renderer limits are added to <see cref="MermaidDocument.Diagnostics"/> as 3xx codes; a
    /// source longer than 50,000 UTF-16 code units reports <see cref="DiagnosticCode.SourceTooLarge"/>. The document must come
    /// from a <see cref="MermaidParserContext"/> whose parser is a built-in one.
    /// </summary>
    /// <param name="document">A document a built-in parser produced.</param>
    /// <param name="options">
    /// The width to fit into and the rest of the layout; the defaults when null. The document has been read by now, so a host that must
    /// not read a long source checks its length first, or calls <see cref="ArrangeText(string, TextLayoutOptions?)"/>.
    /// </param>
    public static TextScene? ArrangeText(MermaidDocument document, TextLayoutOptions? options = null) {
        ArgumentNullException.ThrowIfNull(document);
        options ??= TextLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Width, 8);
        return SceneParser.TryLower(document, options.Width, options.Culture, options.Now, options.Security, out TextScene? scene) ? scene : null;
    }

    /// <summary>
    /// Arranges a document for images and SVG. Types with a pixel layout (flowchart) get boxes sized to their text and
    /// spaced in pixels; others, and every type under <see cref="LayoutMode.Cells"/>, use their cell scene. Null when the
    /// document has errors or cannot be drawn; limits are added to <see cref="MermaidDocument.Diagnostics"/> as 3xx codes.
    /// </summary>
    public static PixelScene? Arrange(MermaidDocument document, PixelLayoutOptions? options = null) {
        ArgumentNullException.ThrowIfNull(document);
        return SceneParser.Arrange(document, options);
    }

    /// <summary>Parses Mermaid source and arranges it for images and SVG.</summary>
    /// <exception cref="MermaidException">
    /// The source has an error, breaks a limit, or cannot be drawn; the message has the line it is about, as for
    /// <see cref="ArrangeText(string, TextLayoutOptions?)"/>.
    /// </exception>
    public static PixelScene Arrange(string source, PixelLayoutOptions? options = null) => ArrangeWith(source, options);

    private static PixelScene ArrangeWith(string source, in LayoutSettings options) {
        ArgumentNullException.ThrowIfNull(source);
        if (SceneParser.RefusedForPixels(source.Length, options.Security))
            throw MermaidException.From(source, [SceneParser.Refusal(DiagnosticCode.SourceOverSecurityLimit, source.Length, options.Security)]);
        MermaidDocument document = SceneParser.ParseCached(source, options.Security);
        return SceneParser.Arrange(document, options) ?? throw MermaidException.From(source, document.Diagnostics);
    }

    /// <summary>
    /// Parses Mermaid source and arranges it for images and SVG; returns false for a source with errors, over a limit, or that
    /// cannot be drawn. <see cref="Arrange(string, PixelLayoutOptions?)"/> throws an exception that says why.
    /// </summary>
    public static bool TryArrange(string source, [NotNullWhen(true)] out PixelScene? scene, PixelLayoutOptions? options = null) {
        ArgumentNullException.ThrowIfNull(source);
        scene = SceneParser.Arrange(source, options);
        return scene is not null;
    }

    /// <summary>Draws Mermaid source as an SVG document, within the links and the length that the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="theme">
    /// The colours and fonts. They win over a theme in the source; when null, the source's theme is used, or else that of
    /// <paramref name="layout"/>, or else Mermaid's own look.
    /// </param>
    /// <param name="width">The width in pixels to fit into, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <exception cref="MermaidException">The source has an error, breaks a limit, or cannot be drawn.</exception>
    public static string ToSvg(string source, DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null) =>
        new ImageRenderer().RenderSvg(ArrangeWith(source, MermaidBuilder.Options(theme, width, layout)), new ImageOptions { Security = layout?.Security });

    /// <summary>Draws Mermaid source as a PNG image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <inheritdoc cref="ToSvg" path="/param"/>
    /// <inheritdoc cref="ToSvg" path="/exception"/>
    public static byte[] ToPng(string source, DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null) =>
        new ImageRenderer().RenderPng(ArrangeWith(source, MermaidBuilder.Options(theme, width, layout)), new ImageOptions { Security = layout?.Security });

    /// <summary>Draws Mermaid source as text that a terminal shows as an image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width in pixels to fit into, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="protocol">What the terminal supports: sixel, kitty or iTerm2.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <inheritdoc cref="ToSvg" path="/exception"/>
    public static string ToTerminal(string source, DiagramTheme? theme = null, float? width = null, ImageProtocol protocol = ImageProtocol.Sixel, PixelLayoutOptions? layout = null) =>
        new ImageRenderer().RenderToString(ArrangeWith(source, MermaidBuilder.Options(theme, width, layout)), new ImageOptions { Protocol = protocol, Security = layout?.Security });

    /// <summary>Draws Mermaid source as terminal text: box drawing in cells, as Mermaid 13's text output.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="width">The columns to fit into, at least 8; when null, those of <paramref name="layout"/>, 80 by default.</param>
    /// <param name="charset">
    /// The glyphs: Unicode box drawing or ASCII. When null, the source's own <c>ascii.charset</c> setting, or else Unicode.
    /// </param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <inheritdoc cref="ArrangeText(string, TextLayoutOptions?)" path="/exception"/>
    public static string ToText(string source, int? width = null, CellCharset? charset = null, TextLayoutOptions? layout = null) {
        ArgumentNullException.ThrowIfNull(source);
        layout ??= TextLayoutOptions.Default;
        TextScene scene = ArrangeText(source, width ?? layout.Width, layout);
        return charset is { } chosen ? scene.ToText(chosen) : scene.ToText();
    }
}
