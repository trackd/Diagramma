using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Block;

/// <summary>
/// Block scene path: parse into a <see cref="MermaidDocument"/>, replay the mentions to place each node in the block where it first
/// appears, then measure the column grid of every block (nested blocks recursively), draw it and route the edges around it.
/// Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class BlockLayout {
    // Mermaid 13's defaults, which a host may lower but not raise. The search for ways round the blocks has a budget of its own
    // (SearchWork), and the edges it has none left for run straight, with a warning.
    internal const int MaxNodes = MermaidLimits.MaxNodes;
    internal const int MaxEdges = MermaidLimits.MaxEdges;
    internal const int MaxColumns = 64;
    internal const int MaxIdentifierLength = 512;

    private sealed class Group {
        internal readonly List<Item> Items = [];
        internal int Columns;
        internal int Width;
        internal int Height;
        /// <summary>The columns drawn, and the cells each needs: with every label on its own lines, and with only its longest word whole.</summary>
        internal int Drawn, Wide, Least;
        /// <summary>Whether the columns fill the block the group stands in.</summary>
        internal bool Fills;
    }

    /// <summary>
    /// Makes a composite that holds nothing (its blocks stand where they were written first) a block of its own. A drawing keeps its frame
    /// and its title's band, as in Mermaid 13; the text draws a box.
    /// </summary>
    private static void CloseEmpty(Group group, bool pixels) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        foreach (Item item in group.Items) {
            if (item.Children is not { } children)
                continue;
            CloseEmpty(children, pixels);
            if (children.Items.Count > 0 || item.Node is not { } node)
                continue;
            item.Children = null;
            if (!pixels)
                node.Shape = ShapeKind.Rectangle;
        }
    }

    private sealed class Item(Node? node, int span = 1) {
        internal readonly Node? Node = node;
        internal Group? Children;
        internal int Span = span;
        internal int X;
        internal int Y;
        internal int Width;
        internal int Height;
        internal BlockArrowDirection? Directions;
        internal char Arrow => Directions switch {
            null => '\0',
            BlockArrowDirection.Down or BlockArrowDirection.UpDown => '▼',
            BlockArrowDirection.Up => '▲',
            BlockArrowDirection.Left => '◀',
            _ => '▶',
        };
        internal int DrawWidth;
        internal int TitleRows;
        internal bool Both => Directions is BlockArrowDirection.UpDown or BlockArrowDirection.LeftRight;
    }

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) => Read(document, width, null, out scene);

    /// <summary>Draws a parsed diagram in pixels using host item, depth and decoded label budgets.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        float? padding = BlockConfiguration.BlockPadding(document);
        var chart = new PixelChart(padding.HasValue ? options with { Padding = padding.Value } : options, caption);
        bool drawn = Read(document, 80, chart, out _, padding);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, PixelChart? chart, out TextScene? scene, float? padding = null) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        // Composites numbered in declaration order: a composite's palette slot (Mermaid 13's colorIndex, parser/builder.ts).
        var compositeSlots = new Dictionary<Node, int>(ReferenceEqualityComparer.Instance);
        var placed = new Dictionary<int, Item>();
        var groups = new Dictionary<int, Group>();
        var edges = new List<BoundaryEdge>();
        var root = new Group();
        StyleRegistry? styles = null;
        int spaces = 0, unnamed = 0;
        int maximumNodes = Math.Min(chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes, MaxNodes);
        int maximumLabelLength = chart?.Options.MaxLabelLength ?? MermaidLimits.MaxLabelLength;
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.BlockDiagram:
                    keyword = document.Data<BlockDiagramData>(row).Keyword;
                    groups[row] = root;
                    break;
                case SyntaxKind.LinkStyle:
                    document.Report(DiagnosticSeverity.Warning, current.Span, DiagnosticCode.NotRendered);
                    break;
                case SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement:
                    if (!Style(document, row, styles ??= Registry(chart), pixels: chart is not null))
                        return document.FailOnce(current.Span, styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, styles.Over);
                    break;
                case SyntaxKind.BlockColumns:
                    if (document.Data<BlockColumnsData>(row).Count > MaxColumns)
                        return document.FailOnce(document.Data<BlockColumnsData>(row).Value, DiagnosticCode.ValueOutOfRange);
                    groups[current.Parent].Columns = document.Data<BlockColumnsData>(row).Count;
                    break;
                case SyntaxKind.BlockComposite: {
                    if (nodes.Count + (chart is null ? 0 : spaces) >= maximumNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "blocks", maximumNodes < MaxNodes));
                    int depth = 0;
                    for (int ancestor = current.Parent; document.Row(ancestor).Kind == SyntaxKind.BlockComposite; ancestor = document.Row(ancestor).Parent)
                        depth++;
                    if (depth >= (chart?.Options.MaxDepth ?? MermaidLimits.MaxDepth))
                        return document.FailOnce(current.Span, DiagnosticCode.NestingTooDeep, Cap.Depth(chart?.Options.MaxDepth ?? MermaidLimits.MaxDepth, "Blocks", chart is not null));
                    ref BlockCompositeData data = ref document.Data<BlockCompositeData>(row);
                    int span = Span(document, data.Columns, data.ColumnsValue);
                    if (data.Id.IsEmpty)
                        unnamed++;
                    string id = data.Id.IsEmpty ? "$block" + nodes.Count.ToString(CultureInfo.InvariantCulture) : Key(document.Text(data.Id));
                    if (!data.Label.IsEmpty)
                        LabelWarnings.CheckWritten(document, data.Label);
                    string label = data.Label.IsEmpty ? string.Empty : LabelMarkup.Decode(document, chart, Cooked(document.Text(data.Label)));
                    if (!ValidDiagramLabel(label, literal: true, maxLength: maximumLabelLength))
                        return document.FailOnce(data.Label, label.Length > maximumLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(maximumLabelLength, "A label", chart is not null, label.Length));
                    // A composite whose id names an earlier block turns that block into the composite, where it stands.
                    if (ids.TryGetValue(id, out int existing)) {
                        Node earlier = nodes[existing];
                        earlier.Shape = ShapeKind.Cluster;
                        compositeSlots.TryAdd(earlier, compositeSlots.Count);
                        if (!data.Label.IsEmpty || earlier.Label == earlier.Id)
                            earlier.Label = label;
                        if (!placed.TryGetValue(existing, out Item? at)) {
                            placed.Add(existing, at = new Item(earlier, span));
                            groups[current.Parent].Items.Add(at);
                        }
                        groups[row] = at.Children ??= new();
                        break;
                    }
                    ids.Add(id, nodes.Count);
                    var node = new Node(id) {
                        Shape = ShapeKind.Cluster,
                        Label = label,
                        SourceSpan = current.Span,
                        // Mermaid 13 numbers the blocks without a name and the spaces together (diagram-block parser/builder.ts nextId).
                        Ast = data.Id.IsEmpty && AstNames.On ? new("block:id-", Number: unnamed) : null
                    };
                    nodes.Add(node);
                    compositeSlots.Add(node, compositeSlots.Count);
                    var item = new Item(node, span) { Children = new() };
                    groups[current.Parent].Items.Add(item);
                    placed.Add(nodes.Count - 1, item);
                    groups[row] = item.Children;
                    break;
                }
                case SyntaxKind.BlockSpace: {
                    unnamed++;
                    if (++spaces > (maximumNodes - nodes.Count))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "blocks", maximumNodes < MaxNodes));
                    ref BlockSpaceData space = ref document.Data<BlockSpaceData>(row);
                    int cells = space.Columns;
                    if (cells > MaxColumns) {
                        // Mermaid cuts a spacer past its cap with a warning (D445); Diagramma's cap is the column limit.
                        document.Report(DiagnosticSeverity.Warning, space.ColumnsValue, DiagnosticCode.ValueOutOfRange);
                        cells = MaxColumns;
                    }
                    // `space:0` takes no cell.
                    if (cells > 0)
                        groups[current.Parent].Items.Add(new(null, cells));
                    break;
                }
                case SyntaxKind.BlockNode or SyntaxKind.BlockMention:
                    if (!Mention(document, row, nodes, ids, placed, groups[current.Parent], ref styles, chart, maximumNodes - (chart is null ? 0 : spaces), maximumLabelLength))
                        return false;
                    break;
                case SyntaxKind.BlockEdge: {
                    if (edges.Count >= Math.Min(chart?.Options.MaxEdges ?? MermaidLimits.MaxEdges, MaxEdges))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(chart?.Options.MaxEdges ?? MermaidLimits.MaxEdges, MaxEdges, "edges"));
                    ref BlockEdgeData data = ref document.Data<BlockEdgeData>(row);
                    LabelWarnings.CheckWritten(document, data.Label);
                    string label = LabelMarkup.Decode(document, chart, Cooked(document.Text(data.Label)));
                    if (chart is not null && label.Length > maximumLabelLength)
                        return document.FailOnce(data.Label, DiagnosticCode.TextTooLong, Cap.Length(maximumLabelLength, "A label", host: true, label.Length));
                    if (!ValidDiagramLabel(label, literal: true, maxLength: maximumLabelLength))
                        return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
                    if (!Find(document, data.To, nodes, ids, out int to, maximumNodes - (chart is null ? 0 : spaces)))
                        return false;
                    if (!placed.ContainsKey(to)) {
                        var item = new Item(nodes[to]);
                        placed.Add(to, item);
                        groups[current.Parent].Items.Add(item);
                    }

                    edges.Add(new(Key(document.Text(data.From)), nodes[to].Id, label, data.ToEnd != FlowchartArrowHead.None, data.Line == FlowchartEdgeStroke.Dotted) {
                        SourceSpan = current.Span,
                        FromArrow = data.FromEnd != FlowchartArrowHead.None,
                        FromMarker = Marker(data.FromEnd),
                        ToMarker = Marker(data.ToEnd),
                        FromMark = CellMark(Marker(data.FromEnd)),
                        ToMark = CellMark(Marker(data.ToEnd)),
                        Thick = data.Line == FlowchartEdgeStroke.Thick,
                        Invisible = data.Line == FlowchartEdgeStroke.Invisible,
                    });
                    break;
                }
            }
        }

        if (nodes.Count == 0)
            return chart is not null ? chart.Empty() : document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        if (chart is not null) {
            foreach (Node node in nodes) {
                if (node.Label.Length > maximumLabelLength)
                    return document.FailOnce(node.SourceSpan ?? keyword, DiagnosticCode.TextTooLong, Cap.Length(maximumLabelLength, "A label", chart is not null, node.Label.Length));
            }
            styles?.Apply(nodes);
            if (chart.Options.Theme is { } theme) {
                // A filled block's text takes the ink of its fill in every theme (diagram-block render/render.ts, theme.ink).
                foreach (Node node in nodes) {
                    node.Style = node.Shape == ShapeKind.Cluster ? PixelClusters.TitleInk(node.Style, theme) : PixelClusters.Ink(node.Style, theme);
                    node.Style = node.Shape == ShapeKind.Cluster ? CompositeStyle(theme, compositeSlots.GetValueOrDefault(node), node.Style)
                        : (theme.Style(node.Shape == ShapeKind.Text ? ShapeKind.Rectangle : node.Shape) with { Stroke = theme.OutlineColor(theme.NodeStroke.Rgb) }).Merge(node.Style);
                }
            }

            CloseEmpty(root, true);
            if (!Draw(chart, root, edges, padding, out int straight))
                return MermaidLimits.Oversized(chart.Size) ? MermaidLimits.FailSize(document, keyword, chart.Size) : document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
            if (straight > 0)
                MermaidLimits.ReportStraightRoutes(document, straight);
            return true;
        }

        CloseEmpty(root, false);
        // The blocks stand as close as in Mermaid 13's text, and further apart where an edge or its label finds no room between them.
        int room = CellGap;
        foreach (BoundaryEdge edge in edges)
            room = Math.Max(room, Math.Min(40, EdgeLabelSize(edge.Label).Width + 4));
        width = Math.Min(width, 240);
        int least = LabelsBetweenOnePair(edges);
        for (int gap = least; ; gap = Math.Min(room, gap * 3)) {
            // Spaces before and after a single row of blocks are only a margin, which Mermaid 13's text trims: left out where the row does
            // not fit with them (`space:100001`).
            if (!Measure(root, width, gap) && !(TrimSpaces(root) && Measure(root, width, gap)))
                return document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
            if (gap == least)
                styles?.Apply(nodes);
            if (Draw(root, edges, document.Source, out scene))
                return true;
            if (gap == room)
                return document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
        }
    }

    /// <summary>The cells between two blocks in the text, as Mermaid 13's.</summary>
    private const int CellGap = 4;

    /// <summary>
    /// The gap to begin with: <see cref="CellGap"/>, or room for the longest label where two labelled edges join the same two blocks, whose
    /// labels would otherwise stand right above each other and read as one.
    /// </summary>
    private static int LabelsBetweenOnePair(List<BoundaryEdge> edges) {
        int gap = CellGap;
        Dictionary<(string, string), int>? widest = null;
        foreach (BoundaryEdge edge in edges) {
            if (edge.Label.Length == 0 || edge.From == edge.To)
                continue;
            (string, string) pair = string.CompareOrdinal(edge.From, edge.To) < 0 ? (edge.From, edge.To) : (edge.To, edge.From);
            int width = EdgeLabelSize(edge.Label).Width;
            widest ??= [];
            ref int held = ref CollectionsMarshal.GetValueRefOrAddDefault(widest, pair, out bool again);
            held = Math.Max(held, width);
            if (again)
                gap = Math.Max(gap, Math.Min(40, held + 2));
        }
        return gap;
    }

    /// <summary>
    /// A block's span in columns: past the layouts' <see cref="MaxColumns"/> it is cut to it with a warning, as a <c>space</c> is;
    /// Mermaid draws it (up to its own cap of 1,000, see <see cref="DiagnosticCode.BlockTruncated"/>).
    /// </summary>
    private static int Span(MermaidDocument document, int columns, SourceSpan value) {
        if (columns <= MaxColumns)
            return columns;
        document.WarnOnce(value, DiagnosticCode.ValueOutOfRange);
        return MaxColumns;
    }

    private static EdgeMarker Marker(FlowchartArrowHead end) => end switch {
        FlowchartArrowHead.Arrow => EdgeMarker.Arrow,
        FlowchartArrowHead.Circle => EdgeMarker.Circle,
        FlowchartArrowHead.Cross => EdgeMarker.Cross,
        _ => EdgeMarker.None,
    };

    /// <summary>
    /// A block id as Mermaid 13 reads it: with the directives its preprocessing cut and its <c>#name;</c> and <c>#123;</c> codes
    /// decoded, so <c>a#35;b</c> is the block <c>a#b</c>.
    /// </summary>
    private static string Key(ReadOnlySpan<char> raw) {
        if (raw.IndexOfAny('#', '%') < 0)
            return raw.ToString();
        string text = Cooked(raw);
        return text.Contains('#', StringComparison.Ordinal) ? MermaidText.DecodeReferences(text) : text;
    }

    /// <summary><paramref name="raw"/> without the directives and comment lines Mermaid's preprocessing cut out of it.</summary>
    private static string Cooked(ReadOnlySpan<char> raw) => CutText.Cooked(raw);

    private static StyleRegistry Registry(PixelChart? chart) => new(chart is not null, hostEntries: chart?.Options.MaxStyleEntries);

    /// <summary>A <c>classDef</c>, <c>class</c> or <c>style</c> row: a class name that is no identifier styles nothing, as in Mermaid.</summary>
    // On the text path a style Mermaid 13's text cannot read costs only that style (TextDrops.Style).
    private static bool Style(MermaidDocument document, int row, StyleRegistry styles, bool pixels) {
        const string What = "colours and styles (style, classDef, class)";
        ref SyntaxRow current = ref document.Row(row);
        ref StyleStatementData data = ref document.Table<StyleStatementData>().Items[current.Payload];
        return current.Kind switch {
            SyntaxKind.StyleClassDefinition => pixels ? styles.Define(document.Text(data.Targets), document.Text(data.Value))
                : TextDrops.Define(document, styles, current.Span, document.Text(data.Targets), document.Text(data.Value), What),
            SyntaxKind.StyleClassAssignment => styles.Assign(document.Text(data.Targets), document.Text(data.Value)) || !styles.LimitExceeded,
            _ => pixels ? styles.Parse(document.Text(current.Span).TrimEnd(';'))
                : TextDrops.Style(document, styles, current.Span, document.Text(current.Span).TrimEnd(';'), What),
        };
    }

    /// <summary>The node with this id, created (unplaced) at its first mention.</summary>
    /// <summary>
    /// A composite's paint (diagram-block render/paint.ts and render.ts basePaint): its palette slot where the theme has a palette
    /// (the redux family), else with <c>blockCompositeClusterPaint</c> on the cluster colours, the fill at half opacity and the
    /// border at a fifth, else the leaves' colours. The author's <c>classDef</c> and <c>style</c> win, and an authored fill is opaque.
    /// </summary>
    private static SceneStyle CompositeStyle(DiagramTheme theme, int slot, SceneStyle authored) {
        SceneStyle cluster = theme.Style(ShapeKind.Cluster);
        SceneStyle paint = theme.ReduxColorSlots ? cluster.Merge(theme.SlotStyle(slot) with { StrokeWidth = null })
            : theme.BlockCompositeClusterPaint switch {
                true => cluster.Merge(new SceneStyle {
                    Stroke = TextColor.Of(ThemeVariables.Mix(theme.ClusterStroke.Rgb, theme.Background.Rgb, 0.2)),
                    Fill = TextColor.Of(theme.ClusterFill),
                    FillOpacity = 128
                }),
                false => cluster.Merge(theme.Style(ShapeKind.Rectangle) with { Color = default, Decoration = null }),
                null => cluster,
            };
        if (theme.Gradient is not null && !theme.ReduxColorSlots)
            paint = paint with { Stroke = TextColor.GradientOutline };
        SceneStyle merged = paint.Merge(authored);
        return authored.Fill.IsDefault ? merged : merged with { FillOpacity = authored.FillOpacity };
    }

    private static bool Find(MermaidDocument document, SourceSpan id, List<Node> nodes, Dictionary<string, int> ids, out int index, int maximum) {
        ReadOnlySpan<char> raw = document.Text(id);
        bool plain = raw.IndexOfAny('#', '%') < 0;
        index = -1;
        if (plain && ids.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(raw, out index))
            return true;
        string text = plain ? raw.ToString() : Key(raw);
        if (!plain && ids.TryGetValue(text, out index))
            return true;
        if (nodes.Count >= maximum)
            return document.FailOnce(id, DiagnosticCode.TooManyNodes, Cap.Nodes(maximum, "blocks", maximum < MaxNodes));
        index = nodes.Count;
        ids.Add(text, index);
        nodes.Add(new(text) { SourceSpan = id });
        return true;
    }

    private static bool Mention(MermaidDocument document, int row, List<Node> nodes, Dictionary<string, int> ids, Dictionary<int, Item> placed, Group group, ref StyleRegistry? styles, PixelChart? chart, int maximum, int maximumLabelLength) {
        bool pixels = chart is not null;
        ref BlockNodeData data = ref document.Data<BlockNodeData>(row);
        if (data.Id.Length > MaxIdentifierLength)
            return document.FailOnce(data.Id, DiagnosticCode.IdentifierTooLong, Cap.Length(MaxIdentifierLength, "An identifier", host: false, data.Id.Length));
        if (!pixels && TextForms.Inner(document, data.Label, TextForm.Quoted).Length > MermaidLimits.MaxLabelLength)
            return document.FailOnce(data.Label, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false));
        if (!Find(document, data.Id, nodes, ids, out int index, maximum))
            return false;
        Node node = nodes[index];
        if (node.SourceSpan == data.Id || data.Shape is not null || data.Arrow is not null)
            node.SourceSpan = document.Row(row).Span;
        for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
            ref SyntaxRow decoration = ref document.Row(child);
            if (decoration.Kind == SyntaxKind.StyleClassReference) {
                if (decoration.Span.Length > MaxIdentifierLength)
                    return document.FailOnce(decoration.Span, DiagnosticCode.IdentifierTooLong, Cap.Length(MaxIdentifierLength, "A class name", host: false, decoration.Span.Length));
                if (!(styles ??= Registry(chart)).AddClass(node.Id, document.Text(decoration.Span)))
                    return document.FailOnce(decoration.Span, DiagnosticCode.StyleLimitExceeded, styles.Over);
                continue;
            }

            ref BlockPropertyData attribute = ref document.Data<BlockPropertyData>(child);
            ReadOnlySpan<char> value = document.Text(attribute.Value);
            switch (document.Text(attribute.Key)) {
                case "shape": {
                    ShapeKind? kind = Unquote(value) switch {
                        "rect" => ShapeKind.Rectangle,
                        "rounded" => ShapeKind.RoundedRectangle,
                        "diamond" => ShapeKind.Decision,
                        "stadium" => ShapeKind.Stadium,
                        "subproc" => ShapeKind.Subroutine,
                        "cyl" => ShapeKind.Cylinder,
                        "circle" => ShapeKind.Circle,
                        "dbl-circ" => ShapeKind.DoubleCircle,
                        "hex" => ShapeKind.Hexagon,
                        "lean-r" => ShapeKind.Parallelogram,
                        "lean-l" => ShapeKind.ParallelogramAlternate,
                        "trap-b" => ShapeKind.Trapezoid,
                        "trap-t" => ShapeKind.TrapezoidAlternate,
                        _ => null,
                    };
                    if (kind is null && pixels && NodeShapes.Named(Unquote(value)) is { } shape)
                        kind = NodeShapes.Pixels(shape);

                    if (kind is null)
                        return document.FailOnce(attribute.Value, DiagnosticCode.UnknownShape);
                    node.Shape = kind.Value;
                    node.SourceSpan = document.Row(row).Span;
                    break;
                }
                case "label": {
                    if (!pixels && value.Length > 514)
                        return document.FailOnce(attribute.Value, DiagnosticCode.LabelTooLong, Cap.Length(512, "A label", host: false, value.Length - 2));
                    string label = LabelMarkup.Decode(document, chart, value);
                    if (pixels && label.Length > maximumLabelLength)
                        return document.FailOnce(attribute.Value, DiagnosticCode.TextTooLong, Cap.Length(maximumLabelLength, "A label", host: true, label.Length));
                    foreach (char character in label) {
                        if (character is '<' or '>' or '`' || (char.IsControl(character) && character != '\n'))
                            return document.FailOnce(attribute.Value, DiagnosticCode.InvalidLabelText);
                    }

                    node.Label = label;
                    node.SourceSpan = document.Row(row).Span;
                    break;
                }
                default:
                    if (!pixels)
                        return document.FailOnce(attribute.Key, DiagnosticCode.UnsupportedAttribute);
                    document.Report(DiagnosticSeverity.Info, attribute.Key, DiagnosticCode.NotRendered);
                    break;
            }
        }

        if (data.Shape is not null) {
            LabelWarnings.CheckWritten(document, data.Label);
            string label = LabelMarkup.Decode(document, chart, Cooked(document.Text(data.Label)));
            if (pixels && label.Length > maximumLabelLength)
                return document.FailOnce(data.Label, DiagnosticCode.TextTooLong, Cap.Length(maximumLabelLength, "A label", host: true, label.Length));
            if (!ValidDiagramLabel(label, maxLength: maximumLabelLength))
                return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
            node.Label = label;
            node.Shape = data.Shape switch {
                BlockShape.Rounded => ShapeKind.RoundedRectangle,
                BlockShape.Diamond => ShapeKind.Decision,
                BlockShape.Hexagon => ShapeKind.Hexagon,
                BlockShape.LeanRight => ShapeKind.Parallelogram,
                BlockShape.LeanLeft => ShapeKind.ParallelogramAlternate,
                BlockShape.Trapezoid => ShapeKind.Trapezoid,
                BlockShape.TrapezoidAlternate => ShapeKind.TrapezoidAlternate,
                BlockShape.Subroutine => ShapeKind.Subroutine,
                BlockShape.Cylinder => ShapeKind.Cylinder,
                BlockShape.DoubleCircle => ShapeKind.DoubleCircle,
                BlockShape.Circle => ShapeKind.Circle,
                BlockShape.Stadium => ShapeKind.Stadium,
                BlockShape.Asymmetric when pixels => PixelShapes.Asymmetric,
                _ => ShapeKind.Rectangle,
            };
        }

        if (!placed.TryGetValue(index, out Item? item)) {
            // The first mention sets the columns a block spans; a later one adds its shape and label (diagram-block parser/builder.ts `merge`).
            item = new(node, data.Columns != 1 ? Span(document, data.Columns, data.ColumnsValue) : 1);
            placed.Add(index, item);
            group.Items.Add(item);
        }
        // Written again with a shape, an arrow is that shape.
        if (data.Shape is not null)
            item.Directions = null;

        if (data.Arrow is not null) {
            LabelWarnings.CheckWritten(document, data.ArrowLabel);
            string label = LabelMarkup.Decode(document, chart, Cooked(document.Text(data.ArrowLabel)));
            if (pixels && label.Length > maximumLabelLength)
                return document.FailOnce(data.ArrowLabel, DiagnosticCode.TextTooLong, Cap.Length(maximumLabelLength, "A label", host: true, label.Length));
            if (!ValidDiagramLabel(label, maxLength: maximumLabelLength))
                return document.FailOnce(data.ArrowLabel, DiagnosticCode.InvalidLabelText);
            item.Directions = data.Arrow;
            // No-break spaces take a line's height in a drawing, as in Mermaid 13; plain ones nothing.
            node.Label = string.IsNullOrWhiteSpace(label) && !(pixels && label.Contains('\u00a0')) ? string.Empty : label;
            // The text draws it as a box with a head in each side named.
            node.Shape = pixels ? ShapeKind.Text : ShapeKind.Rectangle;
        }

        return true;
    }

    private static bool Draw(Group root, List<BoundaryEdge> edges, string source, out TextScene? scene) {
        // Edges that find no way round the blocks (four from one block to the next) get rows for it above and below them.
        for (int margin = 0; ; margin = margin == 0 ? 2 : margin * 2) {
            if (Draw(root, edges, source, margin, out scene))
                return true;
            if (margin >= 2 * edges.Count)
                return false;
        }
    }

    private static bool Draw(Group root, List<BoundaryEdge> edges, string source, int margin, out TextScene? scene) {
        scene = null;
        // Room round the blocks for the edges that go outside them; what stays blank is cut off.
        margin += edges.Count > 0 ? 2 : 0;
        int width = root.Width + (2 * margin), height = root.Height + (2 * margin);
        if (!MermaidLimits.FitsText(width, height))
            return false;
        var canvas = new CellCanvas(width, height);
        Draw(root, margin, margin, canvas);
        foreach (BoundaryEdge edge in edges) {
            if (!edge.Invisible && !canvas.RouteBoundary(edge))
                return false;
        }

        canvas.Crop();
        if (!canvas.TryBuild(out string cells))
            return false;
        scene = canvas.Scene(source, cells);
        return true;
    }

    /// <summary>Drops the spaces at the ends of a group whose items all stand in one row; false when there are none, or nothing else.</summary>
    private static bool TrimSpaces(Group group) {
        List<Item> items = group.Items;
        int first = items.FindIndex(static item => item.Node is not null), last = items.FindLastIndex(static item => item.Node is not null);
        if (group.Columns != 0 || first < 0 || last - first + 1 == items.Count)
            return false;
        items.RemoveRange(last + 1, items.Count - last - 1);
        items.RemoveRange(0, first);
        return true;
    }

    /// <summary>
    /// The cells a group needs with its labels on their own lines, and with only their longest word whole: its columns are all as wide as the
    /// widest of its blocks needs, as in Mermaid 13's text.
    /// </summary>
    private static bool Need(Group group, int gap) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int columns = group.Columns;
        if (columns == 0) {
            foreach (Item item in group.Items)
                columns += item.Span;
        }
        if (group.Items.Count == 0 || columns > MaxColumns)
            return false;
        (group.Wide, group.Least) = (5, 5);
        int column = 0, used = 0;
        foreach (Item item in group.Items) {
            int span = Math.Min(item.Span, columns);
            column = column + span > columns ? span : column + span;
            used = Math.Max(used, column);
            int wide = 5, least = 5;
            if (item.Children is { } children) {
                if (!Need(children, gap))
                    return false;
                (wide, least) = (Wide(children, children.Wide), Wide(children, children.Least));
            }
            if (item.Node is { Label.Length: > 0 } node) {
                int line = 0, word = 0;
                foreach (Range range in node.Label.AsSpan().Split('\n')) {
                    ReadOnlySpan<char> text = node.Label.AsSpan()[range];
                    line = Math.Max(line, TerminalCells.Measure(text));
                    foreach (Range part in text.Split(' '))
                        word = Math.Max(word, TerminalCells.Measure(text[part]));
                }
                bool decision = item.Children is null && node.Shape == ShapeKind.Decision;
                int around = decision ? 3 : ShapePadding(item.Children is null ? node.Shape : ShapeKind.Cluster), times = decision ? 2 : 1;
                // A line up to the 40 cells of Mermaid 13's text, and a blank each side of it.
                wide = Math.Max(wide, (Math.Max(word, Math.Min(line, 40)) * times) + around + (decision ? 0 : 2));
                least = Math.Max(least, (word * times) + around);
            }
            int between = (span - 1) * gap;
            group.Wide = Math.Max(group.Wide, (wide - between + span - 1) / span);
            group.Least = Math.Max(group.Least, (least - between + span - 1) / span);
        }
        group.Drawn = used;
        return true;

        // Held at a width no text drawing has: each level can double it, and past int's range it came back as a small or negative one.
        int Wide(Group children, int cell) {
            return (int)Math.Min(((long)children.Drawn * cell) + ((children.Drawn - 1L) * gap) + Frame, WidestNeed);
        }
    }

    /// <summary>A composite's frame and the blank cells inside it, on both sides, as in Mermaid 13's text.</summary>
    private const int Frame = 6;

    private const int WidestNeed = 1 << 20;

    /// <summary>Lays the blocks out within <paramref name="width"/>; at the most columns there are, with their words broken where they do not fit whole.</summary>
    private static bool Measure(Group root, int width, int gap) => Need(root, gap)
        && ((Arrange(root, width, gap, breaks: false) && root.Width <= width) || (width >= 240 && Arrange(root, width, gap, breaks: true) && root.Width <= width));

    private static bool Arrange(Group group, int width, int gap, bool breaks) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int columns = group.Drawn;
        // As wide as the blocks need where that fits, else their labels wrap, down to their longest word.
        int share = (width - ((columns - 1) * gap)) / columns;
        int cell = Math.Min(group.Wide, Math.Max(share, breaks ? 5 : group.Least));
        // A group's columns fill it, as Mermaid 13's do.
        if (group.Fills)
            cell = Math.Max(cell, share);
        int column = 0;
        int row = 0;
        int rowHeight = 0;
        foreach (Item item in group.Items) {
            item.Span = Math.Min(item.Span, columns); // as the pixel layout: a block wider than its row fills it
            if (column + item.Span > columns) {
                row += rowHeight + (gap == CellGap ? 2 : CellGap);
                column = 0;
                rowHeight = 0;
            }
            item.X = column * (cell + gap);
            item.Y = row;
            item.Width = (cell * item.Span) + ((item.Span - 1) * gap);
            item.DrawWidth = item.Width;
            // A row of spaces alone, which Mermaid 13's text leaves out, still parts the rows round it.
            item.Height = item.Node is null ? 1 : 3;
            item.Node?.Lines.Clear();
            if (item.Children is { } children) {
                children.Fills = true;
                if (!Arrange(children, item.Width - Frame, gap, breaks) || children.Width > item.Width - Frame)
                    return false;
                item.Height = children.Height + 4;
                // The title's lines stand under the frame's top, a blank row above the first block.
                if (item.Node is { } composite && !string.IsNullOrWhiteSpace(composite.Label)) {
                    if (!Wrap(composite.Label, item.Width - ShapePadding(ShapeKind.Cluster), composite.Lines))
                        return false;
                    item.TitleRows = composite.Lines.Count;
                    item.Height += item.TitleRows;
                }
            }
            else if (item.Node is { } node && node.Label.Length > 0) {
                if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle) {
                    int natural = 5;
                    foreach (Range line in node.Label.AsSpan().Split('\n'))
                        natural = Math.Max(natural, TerminalCells.Measure(node.Label.AsSpan()[line]) + ShapePadding(node.Shape));
                    item.DrawWidth = Math.Min(item.Width, Math.Min(24, natural));
                }
                int labelWidth = node.Shape == ShapeKind.Decision ? (item.DrawWidth - 3) / 2 : item.DrawWidth - ShapePadding(node.Shape);
                if (labelWidth < 1 || !Wrap(node.Label, labelWidth, node.Lines))
                    return false;
                item.Height = Math.Max(item.Height, node.Shape == ShapeKind.Decision ? (node.Lines.Count * 3) + 2 : node.Lines.Count + 2);
                if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle)
                    item.Height = Math.Max(item.Height, (item.DrawWidth + 1) / 2);
                if (node.Shape == ShapeKind.Cylinder)
                    item.Height += 2;
            }
            rowHeight = Math.Max(rowHeight, item.Height);
            column += item.Span;
        }
        group.Width = (columns * cell) + ((columns - 1) * gap);
        group.Height = row + rowHeight;
        return true;
    }

    private static void Draw(Group group, int x, int y, CellCanvas canvas) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        foreach (Item item in group.Items) {
            if (item.Node is not { } node)
                continue;
            node.X = x + item.X + ((item.Width - item.DrawWidth) / 2);
            node.Y = y + item.Y;
            canvas.Node(node, item.DrawWidth, item.Height);
            if (item.Children is { } children) {
                Draw(children, node.X + (Frame / 2), node.Y + 2 + item.TitleRows, canvas);
            }
            else if (item.Directions is not null) {
                // A block arrow: a head in the middle of each side it names, as in Mermaid 13's text.
                int mask = BlockArrows.Mask(item.Directions);
                int cx = node.X + (item.DrawWidth / 2), cy = node.Y + (item.Height / 2);
                if ((mask & 1) != 0)
                    canvas.SequenceArrow(cx, node.Y, '▲');
                if ((mask & 2) != 0)
                    canvas.SequenceArrow(cx, node.Y + item.Height - 1, '▼');
                if ((mask & 4) != 0)
                    canvas.SequenceArrow(node.X, cy, '◀');
                if ((mask & 8) != 0)
                    canvas.SequenceArrow(node.X + item.DrawWidth - 1, cy, '▶');
            }
        }
    }
}
