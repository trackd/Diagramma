using System.Diagnostics.CodeAnalysis;
using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Mindmap;

namespace Diagramma.Mermaid;

/// <summary>Draws Mermaid text as SVG, PNG or terminal output, and starts the diagrams that you build in code.</summary>
/// <example><code>
/// string source = "flowchart LR\nCart --&gt; Pay --&gt; Ship";
/// File.WriteAllText("order.svg", MermaidDiagram.ToSvg(source));
/// Console.WriteLine(MermaidDiagram.ToText(source));
/// </code></example>
public static class MermaidDiagram {
    /// <summary>Starts a flowchart.</summary>
    /// <param name="direction">The direction the edges flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static FlowchartBuilder Flowchart(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new FlowchartBuilder(direction), settings);

    /// <summary>Starts a sequence diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static SequenceBuilder Sequence(MermaidSettings? settings = null) => With(new SequenceBuilder(), settings);

    /// <summary>Starts a pie chart.</summary>
    /// <param name="showValues">Whether the legend shows each value.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static PieChartBuilder PieChart(bool showValues = false, MermaidSettings? settings = null) => With(new PieChartBuilder(showValues), settings);

    /// <summary>Starts an entity relationship diagram.</summary>
    /// <param name="direction">The direction the relationships run in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static EntityDiagramBuilder EntityDiagram(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new EntityDiagramBuilder(direction), settings);

    /// <summary>Starts a class diagram.</summary>
    /// <param name="direction">The direction the relations run in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static ClassDiagramBuilder ClassDiagram(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new ClassDiagramBuilder(direction), settings);

    /// <summary>Starts a state diagram.</summary>
    /// <param name="direction">The direction the transitions run in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static StateDiagramBuilder StateDiagram(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new StateDiagramBuilder(direction), settings);

    /// <summary>Starts a Gantt chart.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static GanttBuilder Gantt(MermaidSettings? settings = null) => With(new GanttBuilder(), settings);

    /// <summary>Starts a chart of bars and lines.</summary>
    /// <param name="horizontal">Whether the bars lie, with the categories from top to bottom.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static XyChartBuilder XyChart(bool horizontal = false, MermaidSettings? settings = null) => With(new XyChartBuilder(horizontal), settings);

    /// <summary>Starts a mindmap.</summary>
    /// <param name="root">What the topic in the middle shows.</param>
    /// <param name="shape">The shape of that topic.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome, for that topic: <c>fa fa-book</c>. None when left out.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static MindmapBuilder Mindmap(MermaidLabel root, MindmapNodeShape shape = MindmapNodeShape.Default, string? icon = null, MermaidSettings? settings = null) =>
        With(new MindmapBuilder(root, shape, icon), settings);

    /// <summary>Starts a timeline.</summary>
    /// <param name="direction">Whether it runs from left to right or from top to bottom; it has no other directions.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static TimelineBuilder Timeline(DiagramDirection direction = DiagramDirection.LeftToRight, MermaidSettings? settings = null) => With(new TimelineBuilder(direction), settings);

    /// <summary>Starts a user journey.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static JourneyBuilder Journey(MermaidSettings? settings = null) => With(new JourneyBuilder(), settings);

    /// <summary>Starts a Kanban board.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static KanbanBuilder Kanban(MermaidSettings? settings = null) => With(new KanbanBuilder(), settings);

    /// <summary>Starts a tree of folders and files.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static TreeViewBuilder TreeView(MermaidSettings? settings = null) => With(new TreeViewBuilder(), settings);

    /// <summary>Starts a treemap.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static TreemapBuilder Treemap(MermaidSettings? settings = null) => With(new TreemapBuilder(), settings);

    /// <summary>Starts a fishbone diagram, also called an Ishikawa diagram.</summary>
    /// <param name="effect">What is to be explained, at the head of the fish.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static IshikawaBuilder Ishikawa(string effect, MermaidSettings? settings = null) => With(new IshikawaBuilder(effect), settings);

    /// <summary>Starts an event model.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static EventModelingBuilder EventModeling(MermaidSettings? settings = null) => With(new EventModelingBuilder(), settings);

    /// <summary>Starts a railroad diagram, which draws the rules of a grammar.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static RailroadBuilder Railroad(MermaidSettings? settings = null) => With(new RailroadBuilder(), settings);

    /// <summary>Draws JSON as a tree. For an object of your own, give <c>JsonSerializer.Serialize(value)</c>.</summary>
    /// <param name="json">The JSON. It is checked, so nothing in it can become a statement of the diagram.</param>
    /// <param name="direction">Where the tree grows to.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    /// <exception cref="ArgumentException">The text is not JSON.</exception>
    public static JsonBuilder Json(string json, DiagramDirection direction = DiagramDirection.LeftToRight, MermaidSettings? settings = null) => With(new JsonBuilder(json, direction), settings);

    /// <summary>Starts a ZenUML sequence diagram, in which a call holds what it leads to.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static ZenUmlBuilder ZenUml(MermaidSettings? settings = null) => With(new ZenUmlBuilder(), settings);

    /// <summary>Starts a git graph. The builder stands for its first branch; see <see cref="GitGraphBuilder"/>.</summary>
    /// <param name="direction">Where the commits go: left to right, top to bottom or bottom to top.</param>
    /// <param name="mainBranch">The name of the first branch: letters, digits, <c>-</c>, <c>_</c>, <c>.</c> and <c>/</c>.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static GitGraphBuilder GitGraph(DiagramDirection direction = DiagramDirection.LeftToRight, string mainBranch = "main", MermaidSettings? settings = null) =>
        With(new GitGraphBuilder(direction, mainBranch), settings);

    /// <summary>Starts a quadrant chart: points on two axes, <b>x before y</b>.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static QuadrantBuilder Quadrant(MermaidSettings? settings = null) => With(new QuadrantBuilder(), settings);

    /// <summary>Starts a radar chart.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static RadarBuilder Radar(MermaidSettings? settings = null) => With(new RadarBuilder(), settings);

    /// <summary>Starts a Sankey diagram. Its nodes are added by the flows that name them.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static SankeyBuilder Sankey(MermaidSettings? settings = null) => With(new SankeyBuilder(), settings);

    /// <summary>Starts a packet diagram: the fields of a message, bit by bit.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static PacketBuilder Packet(MermaidSettings? settings = null) => With(new PacketBuilder(), settings);

    /// <summary>Starts a Venn diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static VennBuilder Venn(MermaidSettings? settings = null) => With(new VennBuilder(), settings);

    /// <summary>Starts a Cynefin diagram.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static CynefinBuilder Cynefin(MermaidSettings? settings = null) => With(new CynefinBuilder(), settings);

    /// <summary>Starts a Wardley map. Places on it are given as <b>visibility before evolution</b>.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static WardleyBuilder Wardley(MermaidSettings? settings = null) => With(new WardleyBuilder(), settings);

    /// <summary>Starts a swimlane diagram: a flowchart whose outer subgraphs are lanes, one for each team, person or system.</summary>
    /// <param name="direction">The direction the edges flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static FlowchartBuilder Swimlane(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new FlowchartBuilder(direction, "swimlane "), settings);

    /// <summary>Starts a block diagram, whose blocks stand in a grid in the order they are added.</summary>
    /// <param name="columns">The columns of the grid; 0 for a single row.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static BlockBuilder Block(int columns = 0, MermaidSettings? settings = null) => With(new BlockBuilder(columns), settings);

    /// <summary>Starts an architecture diagram: services in groups, joined at their sides.</summary>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static ArchitectureBuilder Architecture(MermaidSettings? settings = null) => With(new ArchitectureBuilder(), settings);

    /// <summary>Starts a requirement diagram: requirements, the elements that meet them, and how they relate.</summary>
    /// <param name="direction">The direction the relations flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static RequirementBuilder Requirements(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new RequirementBuilder(direction), settings);

    /// <summary>Starts a C4 diagram: people, systems, containers and components, and how they relate.</summary>
    /// <param name="kind">What it is about; the relations of a dynamic one are numbered.</param>
    /// <param name="direction">Whether the elements fill rows or columns, and from which side.</param>
    /// <param name="shapesPerRow">How many elements stand in a row; Mermaid's 4 when 0.</param>
    /// <param name="boundariesPerRow">How many boundaries stand in a row; Mermaid's 2 when 0.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static C4Builder C4(C4DiagramKind kind = C4DiagramKind.Context, DiagramDirection direction = DiagramDirection.TopToBottom, int shapesPerRow = 0, int boundariesPerRow = 0, MermaidSettings? settings = null) =>
        With(new C4Builder(kind, direction, shapesPerRow, boundariesPerRow), settings);

    /// <summary>Starts a use case diagram: actors, what they do with a system, and how that hangs together.</summary>
    /// <param name="direction">The direction the lines flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static UseCaseBuilder UseCase(DiagramDirection direction = DiagramDirection.LeftToRight, MermaidSettings? settings = null) => With(new UseCaseBuilder(direction), settings);

    /// <summary>Starts an agentflow: agents, the steps they take, and the tools and documents they use.</summary>
    /// <param name="direction">The direction the edges flow in.</param>
    /// <param name="settings">Mermaid settings such as the theme, written in the front matter; none when null.</param>
    /// <returns>A builder: add to it, then draw it, for example with <see cref="MermaidBuilder.ToSvg"/>.</returns>
    public static AgentflowBuilder Agentflow(DiagramDirection direction = DiagramDirection.TopToBottom, MermaidSettings? settings = null) => With(new AgentflowBuilder(direction), settings);

    private static TBuilder With<TBuilder>(TBuilder builder, MermaidSettings? settings) where TBuilder : MermaidBuilder {
        if (settings is not null)
            builder.SetSettings(settings);
        return builder;
    }

    /// <summary>
    /// Lays out Mermaid source as text in rows and columns, to write it more than once or with colours. A source longer than 50,000 characters is
    /// refused; <see cref="Arrange(string, PixelLayoutOptions?, CancellationToken)"/>, for images and SVG, has no such limit.
    /// </summary>
    /// <returns>The laid out text, which <see cref="TextScene.ToText()"/> writes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <exception cref="MermaidException">
    /// The source has an error, breaks a limit, or is valid but cannot be drawn as cells. As Mermaid 13's <c>MermaidError</c>,
    /// its <see cref="MermaidException.Code"/> is <c>SYNTAX</c>, <c>SEMANTIC</c>, <c>LIMIT</c>, <c>UNSUPPORTED_DIAGRAM</c> or
    /// <c>UNSUPPORTED_FORMAT</c>, its message is the first error's code frame, and <see cref="MermaidException.ShortMessage"/>
    /// is one line.
    /// </exception>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="layout">The width to fit into and the rest of the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <example><code>
    /// TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\nA --&gt; B", new TextLayoutOptions { Width = 100 });
    /// Console.WriteLine(scene.ToText(CellCharset.Unicode));
    /// Console.WriteLine(scene.ToText(CellCharset.Ascii));
    /// </code></example>
    public static TextScene ArrangeText(string source, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(source);
        layout ??= TextLayoutOptions.Default;
        return ArrangeText(source, layout.Width, layout);
    }

    private static TextScene ArrangeText(string source, int width, TextLayoutOptions layout) {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 8);
        if (SceneParser.Refused(source.Length, layout.Security) is { } limit)
            throw MermaidException.From(source, [SceneParser.Refusal(limit, source.Length, layout.Security)]);
        using ThreadParser parser = ThreadParser.Take();
        MermaidDocument document = parser.Parse(source, layout.Security);
        if (SceneParser.TryArrange(document, width, layout.Culture, layout.Now, layout.Security, out TextScene? scene))
            return scene!;
        throw MermaidException.From(source, document.Diagnostics);
    }

    /// <summary>
    /// Lays out Mermaid source as text in rows and columns, or returns false when it has an error, cannot be drawn as text, or is
    /// longer than 50,000 characters or than <see cref="TextLayoutOptions.Security"/> allows; no source makes it throw. To learn why one
    /// failed, call <see cref="ArrangeText(string, TextLayoutOptions?, CancellationToken)"/>, whose exception has the diagnostics, or <see cref="TryArrangeText(MermaidDocument, out TextScene?, TextLayoutOptions?, CancellationToken)"/> on a parsed document, which
    /// adds them to <see cref="MermaidDocument.Diagnostics"/>.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="scene">The scene, when the source can be drawn as cells.</param>
    /// <param name="layout">The width to fit into and the rest of the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether the source can be drawn as text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <example><code>
    /// if (MermaidDiagram.TryArrangeText("flowchart LR\nA --&gt; B", out TextScene? scene, new TextLayoutOptions { Width = 60 }))
    ///     Console.WriteLine(scene.ToText(CellCharset.Ascii));
    /// </code></example>
    public static bool TryArrangeText(string source, [NotNullWhen(true)] out TextScene? scene, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(source);
        layout ??= TextLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(layout.Width, 8);
        if (SceneParser.TryCreateScene(source, layout.Width, layout.Culture, layout.Now, layout.Security, out TextScene? created)) {
            scene = created!;
            return true;
        }
        scene = null;
        return false;
    }

    /// <summary>
    /// Lays out a parsed document as text, without reading it again. What stops the drawing, a limit too, is in the exception and
    /// is added to <see cref="MermaidDocument.Diagnostics"/>; a source longer than 50,000 characters reports
    /// <see cref="DiagnosticCode.SourceTooLarge"/>.
    /// </summary>
    /// <returns>The laid out text, which <see cref="TextScene.ToText()"/> writes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <exception cref="MermaidException">
    /// The document has an error, breaks a limit, or cannot be drawn as cells, as for <see cref="ArrangeText(string, TextLayoutOptions?, CancellationToken)"/>.
    /// </exception>
    /// <param name="document">What a <see cref="MermaidParserContext"/> has read.</param>
    /// <param name="layout">
    /// The width to fit into and the rest of the layout; the defaults when null. The document has been read by now, so a host that must
    /// not read a long source checks its length first, or calls <see cref="ArrangeText(string, TextLayoutOptions?, CancellationToken)"/>.
    /// </param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <example><code>
    /// using var context = new MermaidParserContext();
    /// MermaidDocument document = context.Parse("sequenceDiagram\nBrowser-&gt;&gt;Server: log in");
    /// TextScene scene = MermaidDiagram.ArrangeText(document);
    /// Console.WriteLine($"{scene.Width} columns, {scene.Height} rows");
    /// Console.WriteLine(scene.ToText());
    /// </code></example>
    public static TextScene ArrangeText(MermaidDocument document, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(document);
        // Until it ends, the document shows what this drawing found, and not what one on another thread did.
        bool started = document.StartDraw();
        try {
            return TryArrangeText(document, out TextScene? scene, layout, cancellationToken) ? scene : throw MermaidException.From(document.Source, document.Diagnostics);
        }
        finally {
            MermaidDocument.EndDraw(started);
        }
    }

    /// <summary>
    /// Lays out a parsed document as text, without reading it again; returns false when it has an error, breaks a limit, or cannot be
    /// drawn as cells. <see cref="MermaidDocument.Diagnostics"/> then says why.
    /// </summary>
    /// <param name="document">What a <see cref="MermaidParserContext"/> has read.</param>
    /// <param name="scene">The scene, when the document can be drawn as cells.</param>
    /// <param name="layout">The width to fit into and the rest of the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether the document can be drawn as text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <example><code>
    /// using var context = new MermaidParserContext();
    /// MermaidDocument document = context.Parse("flowchart LR\nCart[Cart --&gt; Pay");
    /// if (!MermaidDiagram.TryArrangeText(document, out TextScene? scene))
    ///     Console.WriteLine(document.Diagnostics[0].Message);
    /// </code></example>
    public static bool TryArrangeText(MermaidDocument document, [NotNullWhen(true)] out TextScene? scene, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(document);
        layout ??= TextLayoutOptions.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(layout.Width, 8);
        scene = SceneParser.TryArrange(document, layout.Width, layout.Culture, layout.Now, layout.Security, out TextScene? created) ? created : null;
        return scene is not null;
    }

    /// <summary>
    /// Arranges a parsed document for images and SVG, without reading it again. What stops the drawing, a limit too, is in the
    /// exception and is added to <see cref="MermaidDocument.Diagnostics"/>, as are its warnings.
    /// </summary>
    /// <returns>The laid out drawing, which an <see cref="ImageRenderer"/> writes as a file.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A setting of the layout is out of its range.</exception>
    /// <exception cref="MermaidException">
    /// The document has an error, breaks a limit, or cannot be drawn, as for <see cref="Arrange(string, PixelLayoutOptions?, CancellationToken)"/>.
    /// </exception>
    /// <param name="document">What a <see cref="MermaidParserContext"/> has read.</param>
    /// <param name="layout">The layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <example><code>
    /// using var context = new MermaidParserContext();
    /// MermaidDocument document = context.Parse("stateDiagram-v2\n[*] --&gt; Open\nOpen --&gt; Paid");
    /// PixelScene scene = MermaidDiagram.Arrange(document);
    /// File.WriteAllText("states.svg", new ImageRenderer().RenderSvg(scene));
    /// </code></example>
    public static PixelScene Arrange(MermaidDocument document, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(document);
        bool started = document.StartDraw();
        try {
            return TryArrange(document, out PixelScene? scene, layout, cancellationToken) ? scene : throw MermaidException.From(document.Source, document.Diagnostics);
        }
        finally {
            MermaidDocument.EndDraw(started);
        }
    }

    /// <summary>
    /// Arranges a parsed document for images and SVG, without reading it again; returns false when it has an error, breaks a limit, or
    /// cannot be drawn. <see cref="MermaidDocument.Diagnostics"/> then says why.
    /// </summary>
    /// <param name="document">What a <see cref="MermaidParserContext"/> has read.</param>
    /// <param name="scene">The scene, when the document can be drawn.</param>
    /// <param name="layout">The layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether the document can be drawn.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A setting of the layout is out of its range.</exception>
    /// <example><code>
    /// using var context = new MermaidParserContext();
    /// MermaidDocument document = context.Parse("flowchart LR\nA --&gt; B --&gt; C");
    ///
    /// bool hasText = MermaidDiagram.TryArrangeText(document, out TextScene? text, new TextLayoutOptions { Width = 60 });
    /// bool hasPicture = MermaidDiagram.TryArrange(document, out PixelScene? picture, new PixelLayoutOptions { MaxNodes = 2 });
    ///
    /// Console.WriteLine(hasText ? "Text" : "No text");
    /// Console.WriteLine(hasPicture ? "Picture" : "No picture");
    /// foreach (Diagnostic message in document.Diagnostics)
    ///     Console.WriteLine($"{message.Severity} {message.Code}: {message.Message}");
    /// </code></example>
    public static bool TryArrange(MermaidDocument document, [NotNullWhen(true)] out PixelScene? scene, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(document);
        scene = SceneParser.Arrange(document, layout);
        return scene is not null;
    }

    /// <summary>Lays out Mermaid source for images and SVG, to draw it more than once or to find its parts.</summary>
    /// <returns>The laid out drawing, which an <see cref="ImageRenderer"/> writes as a file.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A setting of the layout is out of its range.</exception>
    /// <exception cref="MermaidException">
    /// The source has an error, breaks a limit, or cannot be drawn; the message has the line it is about, as for
    /// <see cref="ArrangeText(string, TextLayoutOptions?, CancellationToken)"/>.
    /// </exception>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="layout">The layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <example><code>
    /// var layout = new PixelLayoutOptions { Theme = DiagramTheme.Dark };
    /// PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --&gt; B", layout);
    /// File.WriteAllText("dark.svg", new ImageRenderer().RenderSvg(scene));
    /// </code></example>
    public static PixelScene Arrange(string source, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        return ArrangeWith(source, layout);
    }

    private static PixelScene.Once ArrangeOnce(string source, in LayoutSettings layout) => new(ArrangeWith(source, layout with { DrawnOnce = true }));

    private static PixelScene ArrangeWith(string source, in LayoutSettings layout) {
        ArgumentNullException.ThrowIfNull(source);
        if (SceneParser.RefusedForPixels(source.Length, layout.Security))
            throw MermaidException.From(source, [SceneParser.Refusal(DiagnosticCode.SourceOverSecurityLimit, source.Length, layout.Security)]);
        using ThreadParser parser = ThreadParser.Take();
        MermaidDocument document = parser.Parse(source, layout.Security);
        return SceneParser.Arrange(document, layout) ?? throw MermaidException.From(source, document.Diagnostics);
    }

    /// <summary>
    /// Lays out Mermaid source for images and SVG, or returns false for a source with errors, over a limit, or that
    /// cannot be drawn. <see cref="Arrange(string, PixelLayoutOptions?, CancellationToken)"/> throws an exception that says why.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="scene">The scene, when the source can be drawn.</param>
    /// <param name="layout">The layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether the source can be drawn.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A setting of the layout is out of its range.</exception>
    /// <example><code>
    /// string source = "flowchart LR\nCart --&gt; Pay";
    /// if (MermaidDiagram.TryArrange(source, out PixelScene? scene))
    ///     File.WriteAllBytes("order.png", new ImageRenderer().RenderPng(scene));
    /// else
    ///     Console.WriteLine("This text cannot be drawn.");
    /// </code></example>
    public static bool TryArrange(string source, [NotNullWhen(true)] out PixelScene? scene, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(source);
        scene = SceneParser.Arrange(source, layout);
        return scene is not null;
    }

    /// <summary>Draws Mermaid source as an SVG document, within the links and the length that the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="theme">
    /// The colours and fonts. They win over a theme in the source; when null, the source's theme is used, or else that of
    /// <paramref name="layout"/>, or else Mermaid's own look.
    /// </param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The SVG document, from <c>&lt;svg&gt;</c> to <c>&lt;/svg&gt;</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width, or a setting of the layout, is out of its range.</exception>
    /// <exception cref="MermaidException">The source has an error, breaks a limit, or cannot be drawn.</exception>
    /// <example><code>
    /// string svg = MermaidDiagram.ToSvg("sequenceDiagram\nBrowser-&gt;&gt;Server: log in", DiagramTheme.Dark, width: 600);
    /// File.WriteAllText("login.svg", svg);
    /// </code></example>
    public static string ToSvg(string source, DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        using PixelScene.Once once = ArrangeOnce(source, MermaidBuilder.Options(theme, width, layout));
        return new ImageRenderer().RenderSvg(once.Scene, new ImageOptions { Security = layout?.Security }, cancellationToken);
    }

    /// <summary>
    /// Writes the SVG of <see cref="ToSvg"/> as UTF-8 to a buffer, such as an <see cref="ArrayBufferWriter{T}"/>, without a string in between. A source that
    /// cannot be drawn throws before anything is written, but an SVG that turns out longer than the profile allows, or a cancellation, throws halfway: the
    /// output then holds a part of the SVG. A buffer can be cleared. The pipe of a web response can't take it back, so fill a buffer first there.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The width, or a setting of the layout, is out of its range.</exception>
    /// <exception cref="MermaidException">The source has an error, breaks a limit, or cannot be drawn; or the SVG is longer than the profile allows, and the output then holds a part of it.</exception>
    /// <example><code>
    /// var output = new ArrayBufferWriter&lt;byte&gt;();
    /// MermaidDiagram.WriteSvg("flowchart LR\nA --&gt; B", output);
    /// Console.WriteLine(output.WrittenCount &gt; 0);
    /// </code></example>
    public static void WriteSvg(string source, IBufferWriter<byte> output, DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(output);
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        using PixelScene.Once once = ArrangeOnce(source, MermaidBuilder.Options(theme, width, layout));
        new ImageRenderer().WriteSvg(once.Scene, output, new ImageOptions { Security = layout?.Security }, cancellationToken);
    }

    /// <summary>Draws Mermaid source as a PNG image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="scale">How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. The limits on its size hold for the picture at this scale.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <exception cref="MermaidException">The source has an error, breaks a limit, or cannot be drawn.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not above 0 and at most 8, or the width or a setting of the layout is out of its range.</exception>
    /// <example><code>
    /// byte[] png = MermaidDiagram.ToPng("flowchart LR\nA --&gt; B", scale: 2);
    /// File.WriteAllBytes("diagram.png", png);
    /// </code></example>
    public static byte[] ToPng(string source, DiagramTheme? theme = null, float? width = null, float scale = 1, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        var options = new ImageOptions { Raster = RasterOptions.At(scale), Security = layout?.Security };
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        using PixelScene.Once once = ArrangeOnce(source, MermaidBuilder.Options(theme, width, layout) with { ForPicture = true });
        return new ImageRenderer().RenderPng(once.Scene, options, cancellationToken);
    }

    /// <summary>Writes the PNG of <see cref="ToPng"/> to a buffer, as <see cref="WriteSvg"/> writes an SVG.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="scale">How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. The limits on its size hold for the picture at this scale.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="MermaidException">The source has an error, breaks a limit, or cannot be drawn.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not above 0 and at most 8, or the width or a setting of the layout is out of its range.</exception>
    /// <example><code>
    /// var output = new ArrayBufferWriter&lt;byte&gt;();
    /// MermaidDiagram.WritePng("pie\n\"Paid\" : 42\n\"Open\" : 8", output, scale: 2);
    /// File.WriteAllBytes("orders.png", output.WrittenSpan.ToArray());
    /// </code></example>
    public static void WritePng(string source, IBufferWriter<byte> output, DiagramTheme? theme = null, float? width = null, float scale = 1, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(output);
        var options = new ImageOptions { Raster = RasterOptions.At(scale), Security = layout?.Security };
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        using PixelScene.Once once = ArrangeOnce(source, MermaidBuilder.Options(theme, width, layout) with { ForPicture = true });
        new ImageRenderer().WritePng(once.Scene, output, options, cancellationToken);
    }

    /// <summary>Draws Mermaid source as text that a terminal shows as an image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="protocol">What the terminal supports: sixel, kitty or iTerm2.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The text to write to the terminal as it is.</returns>
    /// <inheritdoc cref="ToSvg" path="/exception"/>
    /// <example><code>
    /// Console.Write(MermaidDiagram.ToTerminal("flowchart LR\nCart --&gt; Paid", protocol: ImageProtocol.Kitty));
    /// </code></example>
    public static string ToTerminal(string source, DiagramTheme? theme = null, float? width = null, ImageProtocol protocol = ImageProtocol.Sixel, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        using PixelScene.Once once = ArrangeOnce(source, MermaidBuilder.Options(theme, width, layout) with { ForPicture = true });
        return new ImageRenderer().RenderTerminal(once.Scene, new ImageOptions { Protocol = protocol, Security = layout?.Security }, cancellationToken);
    }

    /// <summary>Draws Mermaid source as terminal text: box drawing in cells, as Mermaid 13's text output.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="width">The columns to fit into, at least 8; when null, those of <paramref name="layout"/>, 80 by default.</param>
    /// <param name="charset">
    /// The glyphs: Unicode box drawing or ASCII. When null, the source's own <c>ascii.charset</c> setting, or else Unicode.
    /// </param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The drawing, its rows separated by <c>\n</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <inheritdoc cref="ArrangeText(string, TextLayoutOptions?, CancellationToken)" path="/exception"/>
    /// <example><code>
    /// string text = MermaidDiagram.ToText("flowchart LR\nCart --&gt; Pay", width: 60, CellCharset.Ascii);
    /// Console.WriteLine(text);
    /// </code></example>
    public static string ToText(string source, int? width = null, CellCharset? charset = null, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(source);
        layout ??= TextLayoutOptions.Default;
        TextScene scene = ArrangeText(source, width ?? layout.Width, layout);
        return charset is { } chosen ? scene.ToText(chosen) : scene.ToText();
    }

    /// <summary>Compares two versions of a diagram: which elements, groups and links were added, removed, changed or moved.</summary>
    /// <param name="before">The Mermaid source of the older version.</param>
    /// <param name="after">The Mermaid source of the newer version, of the same type.</param>
    /// <param name="security">What both sources may be, when they are not trusted. It holds for the drawings of the comparison too, unless their options name another.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The changes, which can be listed and drawn.</returns>
    /// <exception cref="MermaidException">One of the sources has an error or breaks a limit; the message has the line it is about.</exception>
    /// <exception cref="ArgumentException">The sources are of two types.</exception>
    /// <example><code>
    /// string before = """
    ///     flowchart LR
    ///     cart[Cart] --&gt; pay[Pay]
    ///     pay --&gt; post[Send by post]
    ///     """;
    /// string after = """
    ///     flowchart LR
    ///     cart[Cart] --&gt; pay[Pay by card]
    ///     pay --&gt; mail[Send a mail]
    ///     """;
    ///
    /// DiagramComparison changes = MermaidDiagram.Compare(before, after);
    /// File.WriteAllText("changes.svg", changes.ToSvg());
    /// foreach (DiagramChange change in changes.Changes)
    ///     Console.WriteLine($"{change.Kind} {change.Part} {change.Name}");
    /// </code></example>
    public static DiagramComparison Compare(string before, string after, SecurityProfile? security = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        return DiagramComparison.Of(before, after, security);
    }

    /// <summary>
    /// Corrections for the errors and warnings of a document, in the order of its diagnostics. Each was tried: with it that mistake is gone, and no new
    /// one has come. Several with the same <see cref="DiagnosticFix.Diagnostic"/> are a choice. Many mistakes have none. Nothing is looked for until this is called,
    /// which then reads the text again for every guess: at most the first 50 mistakes and 4,000,000 characters in all.
    /// </summary>
    /// <param name="document">
    /// What a <see cref="MermaidParserContext"/> read. What only a drawing finds, as a layout that nobody knows, is among its diagnostics after
    /// <see cref="Arrange(MermaidDocument, PixelLayoutOptions?, CancellationToken)"/>.
    /// </param>
    /// <returns>The corrections; empty when there are none.</returns>
    /// <example><code>
    /// string source = "flowchart LR\nsubgraph Shop\nCart --&gt; Pay";
    /// using var context = new MermaidParserContext();
    /// MermaidDocument document = context.Parse(source);
    /// foreach (DiagnosticFix fix in MermaidDiagram.GetFixes(document)) {
    ///     Console.WriteLine($"{fix.Diagnostic.Message} {fix.Title}");
    ///     Console.WriteLine(fix.Apply(source));
    /// }
    /// </code></example>
    public static IReadOnlyList<DiagnosticFix> GetFixes(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        return FixFinder.Find(document);
    }

    /// <summary>
    /// Reads the Mermaid source back from an SVG or PNG file that was drawn with <see cref="PixelLayoutOptions.IncludeSource"/>. False for any other
    /// file, a damaged one, one with a document type declaration, and a source of more than 8 MB. It never throws, so the file may be a stranger's; treat the
    /// source as one too.
    /// </summary>
    /// <param name="picture">All bytes of the file. An SVG is read as UTF-8.</param>
    /// <param name="source">The Mermaid source.</param>
    /// <returns>Whether the file holds a source.</returns>
    /// <example><code>
    /// string source = "flowchart LR\nA[Read me] --&gt; B";
    /// byte[] png = MermaidDiagram.ToPng(source);
    ///
    /// if (MermaidDiagram.TryReadSource(png, out string? found))
    ///     Console.WriteLine(found);
    /// </code></example>
    public static bool TryReadSource(ReadOnlySpan<byte> picture, [NotNullWhen(true)] out string? source) => (source = PictureSource.Read(picture)) is not null;
}
