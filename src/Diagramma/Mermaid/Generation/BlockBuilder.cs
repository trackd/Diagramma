using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid;

/// <summary>Builds a block diagram: blocks in a grid that the code sets out, and edges between them. Start with <see cref="MermaidDiagram.Block"/>.</summary>
/// <remarks>
/// The grid is filled row by row in the order of the calls. A block, a block arrow and a group each take one column, or as many
/// as their span says. All of them are known by their name, and an edge may come before what it connects.
/// </remarks>
/// <example><code>
/// var rack = MermaidDiagram.Block(columns: 2)
///     .Block("Router", span: 2)
///     .Blocks("Web 1", "Web 2")
///     .Edge("Router", "Web 1");
/// Console.WriteLine(rack.ToMermaid());
/// </code></example>
public sealed class BlockBuilder : MermaidBuilder {
    private const int MaxSpan = 1000, MaxSpace = 100_000; // what Mermaid cuts off
    private static readonly SourceSyntax s_syntax = new(foot: "end\n", words: ["block", "columns", "space"]);
    private readonly BlockBuilder _diagram;
    private readonly int _columns;
    private List<BlockBuilder?>? _groups;

    internal BlockBuilder(int columns) : base("block\n", s_syntax) {
        CheckColumns(columns);
        (_diagram, _columns) = (this, columns);
        Start();
    }

    private BlockBuilder(BlockBuilder diagram, int container) : base(diagram.Source) => (_diagram, Container) = (diagram, container);

    /// <summary>Adds a block.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What the block shows; its name when left out.</param>
    /// <param name="shape">The outline.</param>
    /// <param name="span">How many columns it takes.</param>
    /// <exception cref="ArgumentException">There is a block, block arrow or group with this name already.</exception>
    public BlockBuilder Block(string name, MermaidLabel label = default, BlockShape shape = BlockShape.Rectangle, int span = 1) {
        (string open, string close) = Brackets(shape);
        SourceText output = Item(name, span, out string id);
        if (shape != BlockShape.Rectangle || label.IsMarkdown || (label.Text ?? name) != id) {
            output.Write(open);
            SourceWriter.Quoted(output, label.Text ?? name, label.IsMarkdown, TextPlace.Item);
            output.Write(close);
        }
        End(output, span);
        return this;
    }

    /// <summary>Adds blocks that show their names.</summary>
    /// <param name="names">The names.</param>
    public BlockBuilder Blocks(params ReadOnlySpan<string> names) {
        Source.Names.EnsureRoomFor(names.Length);
        foreach (string name in names)
            Block(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Blocks(ReadOnlySpan{string})"/>
    public BlockBuilder Blocks(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Blocks(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a block for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's block, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="shape">Its outline.</param>
    /// <param name="span">How many columns it takes.</param>
    public BlockBuilder Blocks<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, BlockShape>? shape = null, Func<T, int>? span = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Block(name(item), label?.Invoke(item), shape?.Invoke(item) ?? BlockShape.Rectangle, span?.Invoke(item) ?? 1);
        return this;
    }

    /// <summary>Adds a block arrow: a block with the outline of a thick arrow, which stands in the grid as any other.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out, and nothing for a blank.</param>
    /// <param name="direction">Where it points.</param>
    /// <param name="span">How many columns it takes.</param>
    /// <exception cref="ArgumentException">There is a block, block arrow or group with this name already.</exception>
    public BlockBuilder Arrow(string name, MermaidLabel label = default, BlockArrowDirection direction = BlockArrowDirection.Right, int span = 1) {
        string points = direction switch {
            BlockArrowDirection.Up => "up",
            BlockArrowDirection.Down => "down",
            BlockArrowDirection.Left => "left",
            BlockArrowDirection.Right => "right",
            BlockArrowDirection.UpDown => "y",
            BlockArrowDirection.LeftRight => "x",
            BlockArrowDirection.UpLeft => "up, left",
            BlockArrowDirection.UpRight => "up, right",
            BlockArrowDirection.DownLeft => "down, left",
            BlockArrowDirection.DownRight => "down, right",
            BlockArrowDirection.UpDownLeft => "y, left",
            BlockArrowDirection.UpDownRight => "y, right",
            BlockArrowDirection.UpLeftRight => "x, up",
            BlockArrowDirection.DownLeftRight => "x, down",
            BlockArrowDirection.All => "x, y",
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        SourceText output = Item(name, span, out _);
        output.Write("<[");
        SourceWriter.Quoted(output, label.Text ?? name, label.IsMarkdown, TextPlace.Item);
        output.Write("]>(");
        output.Write(points);
        output.Write(')');
        End(output, span);
        return this;
    }

    /// <summary>Leaves columns empty.</summary>
    /// <param name="columns">How many.</param>
    public BlockBuilder Space(int columns = 1) {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, MaxSpace);
        SourceText output = Source.Containers.Line(Container);
        output.Write("space");
        End(output, columns);
        return this;
    }

    /// <summary>Adds a group, a box with a grid of its own, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use. It is not shown.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="span">How many columns it takes in the grid around it.</param>
    /// <param name="columns">The columns of its own grid; 0 for a single row.</param>
    /// <exception cref="ArgumentException">A block has this name, or the group stands elsewhere or was added in another way.</exception>
    public BlockBuilder Group(string name, Action<BlockBuilder> content, int span = 1, int columns = 0) => Group(name, default, content, span, columns);

    /// <summary>Adds a group with a title, a box with a grid of its own, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use. It is not shown.</param>
    /// <param name="label">Its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="span">How many columns it takes in the grid around it.</param>
    /// <param name="columns">The columns of its own grid; 0 for a single row.</param>
    /// <exception cref="ArgumentException">A block has this name, or the group stands elsewhere or was added in another way.</exception>
    public BlockBuilder Group(string name, MermaidLabel label, Action<BlockBuilder> content, int span = 1, int columns = 0) {
        ArgumentNullException.ThrowIfNull(content);
        content(InGroup(name, label, span, columns));
        return this;
    }

    /// <summary>Adds a group for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's group.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="columns">The columns of each group's own grid; 0 for a single row.</param>
    /// <param name="label">The title of an item's group; none when left out.</param>
    public BlockBuilder Groups<T>(IEnumerable<T> items, Func<T, string> name, Action<BlockBuilder, T> content, int columns = 0, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InGroup(name(item), label?.Invoke(item), columns: columns), item);
        return this;
    }

    /// <summary>The builder of a group, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">The name that edges use. It is not shown.</param>
    /// <param name="label">Its title; none when left out.</param>
    /// <param name="span">How many columns it takes in the grid around it.</param>
    /// <param name="columns">The columns of its own grid; 0 for a single row.</param>
    /// <returns>The group's builder, not this one.</returns>
    /// <exception cref="ArgumentException">A block has this name, or the group stands elsewhere or was added in another way.</exception>
    public BlockBuilder InGroup(string name, MermaidLabel label = default, int span = 1, int columns = 0) {
        CheckColumns(columns);
        CheckSpan(span);
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        int size = (columns * (MaxSpan + 1)) + span;
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, Container, "group", name, label.Text, label.IsMarkdown, direction: null);
            if (size != 1 && size != Source.Containers[entry.Number].Trait)
                throw new ArgumentException($"The group '{ControlText.Visible(name)}' was added with other columns or another span. Leave them out to go on with it.", nameof(name));
        }
        else {
            entry = ref Source.Names.Declare(name);
            entry.Number = Source.Containers.Add(Container, label.Text, label.IsMarkdown, size, needsContent: columns == 0);
            SourceText output = Source.Elements;
            output.Write("block:");
            output.Write(entry.Id!);
            if (label.Text is not null) {
                output.Write('[');
                SourceWriter.Quoted(output, label.Text, label.IsMarkdown, TextPlace.Item);
                output.Write(']');
            }
            End(output, span);
            if (columns > 0)
                WriteColumns(Source.Containers.HeadLine(), columns);
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _diagram._groups, _diagram, entry.Number, static (diagram, part) => new BlockBuilder(diagram, part));
    }

    /// <summary>Adds an edge.</summary>
    /// <param name="from">The name of the block or group it leaves.</param>
    /// <param name="to">The name of the block or group it enters.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="arrow">How it looks, for example <see cref="FlowchartArrow.Dotted"/>. A block diagram has no invisible edges, and none with a length or colours.</param>
    public BlockBuilder Edge(string from, string to, MermaidLabel label = default, FlowchartArrow arrow = default) {
        FlowchartBuilder.Check(arrow);
        if (arrow.Line == FlowchartEdgeStroke.Invisible || arrow.Length > 1 || !arrow.Style.IsDefault)
            throw new ArgumentException("An edge of a block diagram cannot be invisible, and has no length or style.", nameof(arrow));
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(' ');
        // Without a label, Mermaid reads the circle or cross at a start as the name of a block.
        if (!string.IsNullOrEmpty(label.Text) || arrow.Start >= FlowchartArrowHead.Circle) {
            output.Write(arrow.Line switch { FlowchartEdgeStroke.Dotted => "-. ", FlowchartEdgeStroke.Thick => "== ", _ => "-- " });
            SourceWriter.Quoted(output, label.Text ?? "", label.IsMarkdown, TextPlace.Item);
            output.Write(' ');
        }
        FlowchartBuilder.WriteArrow(output, arrow);
        output.Write(' ');
        output.Write(target);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds an edge for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of the block an item's edge leaves.</param>
    /// <param name="to">The name of the block it enters.</param>
    /// <param name="label">The text on it; null for none.</param>
    /// <param name="arrow">How it looks.</param>
    public BlockBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null, Func<T, FlowchartArrow>? arrow = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Edge(from(item), to(item), label?.Invoke(item), arrow?.Invoke(item) ?? default);
        return this;
    }

    /// <summary>Gives blocks or groups colours. Unlike in a flowchart, a later style takes the place of an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">The names of the blocks and groups.</param>
    public BlockBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        BuilderParts.Style(Source, style, names);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public BlockBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    private protected override string Missing => "with Block, Arrow or Group.";

    private protected override void Start() {
        if (_columns > 0)
            WriteColumns(Source.Elements, _columns);
    }

    /// <summary>The text behind the id of something new in the grid.</summary>
    private SourceText Item(string name, int span, out string id) {
        CheckSpan(span);
        Source.Containers.Check(Container);
        id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write(id);
        return output;
    }

    private static void End(SourceText output, int span) {
        if (span > 1) {
            output.Write(':');
            output.Write(span);
        }
        output.Write('\n');
    }

    private static void WriteColumns(SourceText output, int columns) {
        output.Write("columns ");
        output.Write(columns);
        output.Write('\n');
    }

    private static void CheckColumns(int columns) {
        ArgumentOutOfRangeException.ThrowIfNegative(columns);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, MaxSpan);
    }

    private static void CheckSpan(int span) {
        ArgumentOutOfRangeException.ThrowIfLessThan(span, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(span, MaxSpan);
    }

    private static (string Open, string Close) Brackets(BlockShape shape) => FlowchartBuilder.Brackets(shape switch {
        BlockShape.Rectangle => FlowchartNodeShape.Rectangle,
        BlockShape.Rounded => FlowchartNodeShape.Rounded,
        BlockShape.Diamond => FlowchartNodeShape.Rhombus,
        BlockShape.Hexagon => FlowchartNodeShape.Hexagon,
        BlockShape.LeanRight => FlowchartNodeShape.LeanRight,
        BlockShape.LeanLeft => FlowchartNodeShape.LeanLeft,
        BlockShape.Trapezoid => FlowchartNodeShape.Trapezoid,
        BlockShape.TrapezoidAlternate => FlowchartNodeShape.TrapezoidAlternate,
        BlockShape.Subroutine => FlowchartNodeShape.Subroutine,
        BlockShape.Cylinder => FlowchartNodeShape.Cylinder,
        BlockShape.DoubleCircle => FlowchartNodeShape.DoubleCircle,
        BlockShape.Circle => FlowchartNodeShape.Circle,
        BlockShape.Stadium => FlowchartNodeShape.Stadium,
        BlockShape.Asymmetric => FlowchartNodeShape.Asymmetric,
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    });
}
