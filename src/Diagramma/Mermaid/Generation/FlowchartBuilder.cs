using System.Linq;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid;

/// <summary>Builds a flowchart: nodes, the edges between them, and subgraphs. Start with <see cref="MermaidDiagram.Flowchart"/>.</summary>
/// <remarks>
/// Nodes and subgraphs are known by their name. The label is what they show; without one they show their name. An edge may
/// come before the nodes it names, but each of them has to be added before the flowchart is written. A node in a subgraph is
/// named as any other, from anywhere in the flowchart.
/// <para>
/// Each subgraph has a builder of its own, and the one a node is added with decides where it stands. Everything else, such as
/// edges and outputs, is about the whole flowchart, whichever builder it is called on.
/// </para>
/// </remarks>
public sealed class FlowchartBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "end\n", words: ["cssClass"]);
    private readonly FlowchartBuilder _flowchart;
    private List<FlowchartBuilder?>? _subgraphs;
    private int _edges;

    internal FlowchartBuilder(DiagramDirection direction) : base("flowchart ", s_syntax) {
        _flowchart = this;
        Direction = direction;
        Start();
    }

    private FlowchartBuilder(FlowchartBuilder flowchart, int container) : base(flowchart.Source) {
        _flowchart = flowchart;
        Direction = flowchart.Direction;
        Container = container;
    }

    /// <summary>The direction the edges of the flowchart flow in.</summary>
    public DiagramDirection Direction { get; }

    /// <summary>Adds a node.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What the node shows; its name when left out.</param>
    /// <param name="shape">The outline.</param>
    /// <exception cref="ArgumentException">There is a node or subgraph with this name already.</exception>
    public FlowchartBuilder Node(string name, MermaidLabel label = default, FlowchartNodeShape shape = FlowchartNodeShape.Rectangle) {
        string? shapeName = ShapeName(shape);
        (string open, string close) = Brackets(shape);
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write(id);
        string text = label.Text ?? name;
        if (shape != FlowchartNodeShape.Rectangle || label.IsMarkdown || text != id) {
            output.Write(open);
            SourceWriter.Quoted(output, text, label.IsMarkdown, TextPlace.Flowchart);
            output.Write(close);
        }
        if (shapeName is not null) {
            output.Write("@{ shape: ");
            output.Write(shapeName);
            output.Write(" }");
        }
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a decision, drawn as a diamond.</summary>
    /// <inheritdoc cref="Node"/>
    public FlowchartBuilder Decision(string name, MermaidLabel label = default) => Node(name, label, FlowchartNodeShape.Rhombus);

    /// <summary>Adds a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Node"/>
    public FlowchartBuilder Database(string name, MermaidLabel label = default) => Node(name, label, FlowchartNodeShape.Cylinder);

    /// <summary>Adds several nodes that show their names.</summary>
    /// <param name="names">The names.</param>
    public FlowchartBuilder Nodes(params ReadOnlySpan<string> names) {
        Source.Names.EnsureRoomFor(names.Length);
        foreach (string name in names)
            Node(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Nodes(ReadOnlySpan{string})"/>
    public FlowchartBuilder Nodes(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Nodes(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a node for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's node, which must be its own.</param>
    /// <param name="label">What an item's node shows; its name when left out.</param>
    /// <param name="shape">The outline of an item's node.</param>
    public FlowchartBuilder Nodes<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, FlowchartNodeShape>? shape = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        if (items.TryGetNonEnumeratedCount(out int count))
            Source.Names.EnsureRoomFor(count);
        foreach (T item in items)
            Node(name(item), label?.Invoke(item), shape?.Invoke(item) ?? FlowchartNodeShape.Rectangle);
        return this;
    }

    /// <summary>Adds an edge.</summary>
    /// <param name="from">The name of the node or subgraph it leaves.</param>
    /// <param name="to">The name of the node or subgraph it enters.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="arrow">How it looks, for example <see cref="FlowchartArrow.Dotted"/>.</param>
    public FlowchartBuilder Edge(string from, string to, MermaidLabel label = default, FlowchartArrow arrow = default) {
        Check(arrow);
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(' ');
        WriteArrow(output, arrow);
        if (!string.IsNullOrEmpty(label.Text)) {
            output.Write('|');
            SourceWriter.Quoted(output, label.Text, label.IsMarkdown, TextPlace.Flowchart);
            output.Write('|');
        }
        output.Write(' ');
        output.Write(target);
        output.Write('\n');
        if (!arrow.Style.IsDefault) {
            output = Source.Tail;
            output.Write("linkStyle ");
            output.Write(_flowchart._edges);
            arrow.Style.WriteTo(output);
        }
        _flowchart._edges++;
        return this;
    }

    /// <summary>Connects nodes one after the other: <c>Path("Cart", "Pay", "Ship")</c> is an edge from Cart to Pay and one from Pay to Ship.</summary>
    /// <param name="names">
    /// The names of nodes or subgraphs. This is the one call that adds what is not there yet: such a name becomes a node here that
    /// shows its name. What is there already keeps its label, shape and place.
    /// </param>
    public FlowchartBuilder Path(params ReadOnlySpan<string> names) {
        string? last = null;
        foreach (string name in names) {
            if ((Source.Names.Use(name).State & NameState.Declared) == 0)
                Node(name);
            if (last is not null)
                Edge(last, name);
            last = name;
        }
        return this;
    }

    /// <summary>Adds an edge for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of the node an item's edge leaves.</param>
    /// <param name="to">The name of the node it enters.</param>
    /// <param name="label">The text on it; null for none.</param>
    /// <param name="arrow">How it looks.</param>
    public FlowchartBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null, Func<T, FlowchartArrow>? arrow = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Edge(from(item), to(item), label?.Invoke(item), arrow?.Invoke(item) ?? default);
        return this;
    }

    /// <summary>Adds edges from each item's node to several others, for example to what it depends on.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of the node an item's edges leave.</param>
    /// <param name="to">The names of the nodes they enter; null for none.</param>
    /// <param name="arrow">How they look.</param>
    public FlowchartBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, IEnumerable<string>?> to, FlowchartArrow arrow = default) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items) {
            if (to(item) is not { } targets)
                continue;
            string source = from(item);
            foreach (string target in targets)
                Edge(source, target, default, arrow);
        }
        return this;
    }

    /// <summary>Adds a subgraph, a titled box around what <paramref name="content"/> adds, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use, and the title.</param>
    /// <param name="content">Adds the nodes and subgraphs in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the flowchart's when left out.</param>
    /// <exception cref="ArgumentException">A node has this name, or the subgraph stands elsewhere or has another direction.</exception>
    public FlowchartBuilder Subgraph(string name, Action<FlowchartBuilder> content, DiagramDirection? direction = null) => Subgraph(name, default, content, direction);

    /// <summary>Adds a subgraph whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds the nodes and subgraphs in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the flowchart's when left out.</param>
    /// <exception cref="ArgumentException">A node has this name, or the subgraph stands elsewhere or has another title or direction.</exception>
    public FlowchartBuilder Subgraph(string name, MermaidLabel label, Action<FlowchartBuilder> content, DiagramDirection? direction = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InSubgraph(name, label, direction));
        return this;
    }

    /// <summary>Adds a subgraph for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's subgraph, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    public FlowchartBuilder Subgraphs<T>(IEnumerable<T> items, Func<T, string> name, Action<FlowchartBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InSubgraph(name(item)), item);
        return this;
    }

    /// <summary>
    /// The builder of a subgraph, which is added if there is none of this name. It can be kept in a variable and used at any time,
    /// for example in a loop or after an <c>await</c>.
    /// </summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">The title; its name when left out.</param>
    /// <param name="direction">The direction inside it; the flowchart's when left out.</param>
    /// <returns>The subgraph's builder, not this one.</returns>
    /// <exception cref="ArgumentException">A node has this name, or the subgraph stands elsewhere or has another title or direction.</exception>
    public FlowchartBuilder InSubgraph(string name, MermaidLabel label = default, DiagramDirection? direction = null) {
        string? inner = direction is { } given ? SourceWriter.DirectionName(given) : null;
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, Container, "subgraph", name, label.Text, label.IsMarkdown, direction);
            return Open(entry.Number);
        }
        entry = ref Source.Names.Declare(name);
        string title = label.Text ?? name;
        int index = Source.Containers.Add(Container, title, label.IsMarkdown, SourceContainers.Trait(direction));
        entry.Number = index;
        SourceText output = Source.Elements;
        output.Write("subgraph ");
        output.Write(entry.Id!);
        output.Write(" [");
        SourceWriter.Quoted(output, title, label.IsMarkdown, TextPlace.Flowchart);
        output.Write("]\n");
        Source.Containers.EndHead(inner);
        return Open(index);
    }

    private FlowchartBuilder Open(int container) =>
        BuilderParts.Open(ref _flowchart._subgraphs, _flowchart, container, static (flowchart, part) => new FlowchartBuilder(flowchart, part));

    /// <summary>Gives nodes or subgraphs colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">The names of the nodes and subgraphs.</param>
    public FlowchartBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        if (style.IsDefault)
            return this;
        foreach (string name in names) {
            string id = Source.Names.Use(name).Id!;
            Source.Tail.Write("style ");
            Source.Tail.Write(id);
            style.WriteTo(Source.Tail);
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public FlowchartBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    /// <summary>Makes a node a link.</summary>
    /// <param name="name">The node.</param>
    /// <param name="url">
    /// Where it leads. It is checked as the SVG writer checks links: an address that is not http, https, mailto or relative,
    /// such as <c>javascript:</c> in any spelling or encoding, is written as <c>about:blank</c>, as Mermaid's own sanitizer does.
    /// </param>
    /// <param name="tooltip">What a browser shows when the pointer rests on it; none when left out.</param>
    /// <param name="target">Where a browser opens it.</param>
    public FlowchartBuilder Link(string name, string url, string? tooltip = null, MermaidLinkTarget target = MermaidLinkTarget.Default) {
        SourceLinks.CheckTarget(target);
        ArgumentNullException.ThrowIfNull(url);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Tail;
        output.Write("click ");
        output.Write(id);
        output.Write(" href ");
        SourceLinks.Quoted(output, url);
        if (tooltip is not null) {
            output.Write(' ');
            SourceWriter.Quoted(output, tooltip, isMarkdown: false, TextPlace.Flowchart);
        }
        SourceLinks.Target(output, target);
        output.Write('\n');
        return this;
    }

    private protected override string Missing => "with Node or Subgraph.";

    private protected override void Start() {
        _edges = 0;
        Source.Elements.Write(SourceWriter.DirectionName(Direction));
        Source.Elements.Write('\n');
    }

    private static (string Open, string Close) Brackets(FlowchartNodeShape shape) => shape switch {
        FlowchartNodeShape.Rectangle => ("[", "]"),
        FlowchartNodeShape.Rounded => ("(", ")"),
        FlowchartNodeShape.Stadium => ("([", "])"),
        FlowchartNodeShape.Subroutine => ("[[", "]]"),
        FlowchartNodeShape.Cylinder => ("[(", ")]"),
        FlowchartNodeShape.Circle => ("((", "))"),
        FlowchartNodeShape.DoubleCircle => ("(((", ")))"),
        FlowchartNodeShape.Rhombus => ("{", "}"),
        FlowchartNodeShape.Hexagon => ("{{", "}}"),
        FlowchartNodeShape.LeanRight => ("[/", "/]"),
        FlowchartNodeShape.LeanLeft => ("[\\", "\\]"),
        FlowchartNodeShape.Trapezoid => ("[/", "\\]"),
        FlowchartNodeShape.TrapezoidAlternate => ("[\\", "/]"),
        FlowchartNodeShape.Asymmetric => (">", "]"),
        FlowchartNodeShape.Ellipse => ("(-", "-)"),
        _ => ("[", "]"),
    };

    /// <summary>The name of a shape that has no brackets of its own; null for one that has.</summary>
    private static string? ShapeName(FlowchartNodeShape shape) => shape switch {
        <= FlowchartNodeShape.Asymmetric or FlowchartNodeShape.Ellipse => null,
        FlowchartNodeShape.Text => "text",
        FlowchartNodeShape.Start => "f-circ",
        FlowchartNodeShape.Stop => "fr-circ",
        FlowchartNodeShape.Fork => "fork",
        FlowchartNodeShape.Document => "doc",
        FlowchartNodeShape.Triangle => "tri",
        FlowchartNodeShape.InvertedTriangle => "flip-tri",
        FlowchartNodeShape.Delay => "delay",
        FlowchartNodeShape.Cloud => "cloud",
        FlowchartNodeShape.Bang => "bang",
        FlowchartNodeShape.Hourglass => "hourglass",
        FlowchartNodeShape.Bolt => "bolt",
        FlowchartNodeShape.CrossedCircle => "cross-circ",
        FlowchartNodeShape.SmallCircle => "sm-circ",
        FlowchartNodeShape.Choice => "choice",
        FlowchartNodeShape.Anchor => "anchor",
        FlowchartNodeShape.Datastore => "datastore",
        FlowchartNodeShape.NotchedRectangle => "notch-rect",
        FlowchartNodeShape.NotchedPentagon => "notch-pent",
        FlowchartNodeShape.LinedRectangle => "lin-rect",
        FlowchartNodeShape.DividedRectangle => "div-rect",
        FlowchartNodeShape.WindowPane => "win-pane",
        FlowchartNodeShape.TaggedRectangle => "tag-rect",
        FlowchartNodeShape.SlopedRectangle => "sl-rect",
        FlowchartNodeShape.Folder => "folder",
        FlowchartNodeShape.TaggedDocument => "tag-doc",
        FlowchartNodeShape.LinedDocument => "lin-doc",
        FlowchartNodeShape.HorizontalCylinder => "h-cyl",
        FlowchartNodeShape.LinedCylinder => "lin-cyl",
        FlowchartNodeShape.Brace => "brace",
        FlowchartNodeShape.BraceRight => "brace-r",
        FlowchartNodeShape.Braces => "braces",
        FlowchartNodeShape.CurvedTrapezoid => "curv-trap",
        FlowchartNodeShape.BowRectangle => "bow-rect",
        FlowchartNodeShape.Flag => "flag",
        FlowchartNodeShape.Bucket => "bucket",
        FlowchartNodeShape.StackedDocument => "docs",
        FlowchartNodeShape.StackedRectangle => "st-rect",
        FlowchartNodeShape.Console => "console",
        FlowchartNodeShape.Browser => "browser",
        FlowchartNodeShape.Person => "person",
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static void Check(in FlowchartArrow arrow) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)arrow.Line, (int)FlowchartEdgeStroke.Invisible, nameof(arrow));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)arrow.Start, (int)FlowchartArrowHead.Cross, nameof(arrow));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)arrow.End, (int)FlowchartArrowHead.Cross, nameof(arrow));
        if (arrow.Style.Fill is not null)
            throw new ArgumentException("An edge has no fill; use Stroke for the line and Text for the label.", nameof(arrow));
    }

    private static void WriteArrow(SourceText output, in FlowchartArrow arrow) {
        bool invisible = arrow.Line == FlowchartEdgeStroke.Invisible, headless = arrow.End == FlowchartArrowHead.None;
        if (!invisible)
            WriteHead(output, arrow.Start, "<");
        (string before, char line, int count, string after) = arrow.Line switch {
            FlowchartEdgeStroke.Dotted => ("-", '.', 1, "-"),
            FlowchartEdgeStroke.Invisible => ("", '~', 3, ""),
            FlowchartEdgeStroke.Thick => ("", '=', headless ? 3 : 2, ""),
            _ => ("", '-', headless ? 3 : 2, ""),
        };
        output.Write(before);
        for (count += arrow.Length - 1; count > 0; count--)
            output.Write(line);
        output.Write(after);
        if (!invisible)
            WriteHead(output, arrow.End, ">");
    }

    private static void WriteHead(SourceText output, FlowchartArrowHead head, string arrow) => output.Write(head switch {
        FlowchartArrowHead.Arrow => arrow,
        FlowchartArrowHead.Circle => "o",
        FlowchartArrowHead.Cross => "x",
        _ => "",
    });
}
