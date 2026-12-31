using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Mindmap;

/// <summary>
/// Mindmap scene path: parse into a <see cref="MermaidDocument"/>, then lay the tree out left to right with one undirected edge from
/// each node to its parent. Pixel layouts support bang/cloud shapes and optional host-resolved classes.
/// Unavailable pixel decorations retain the diagram with source diagnostics; cell layout has a narrower subset.
/// </summary>
internal static class MindmapLayout {

    /// <summary>
    /// The cell drawing: Mermaid 13's outline (diagram-mindmap's ascii.ts, shared/ascii/outline.ts), each node on a row of its own
    /// under its parent, behind <c>├── </c>, <c>└── </c> and <c>│</c>; its label wrapped at <c>mindmap.maxNodeWidth</c> in cells, the
    /// connectors without dashes when that is wider than <paramref name="width"/>, and the front matter title centred above it. A
    /// label with list items is drawn as Mermaid lays it out: a nested item two cells in, and each item's further lines under its text.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int width, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        var lists = new List<List<PixelTextLine>?>();
        if (!Read(document, nodes, edges, out SourceSpan keyword, lists: lists))
            return false;
        return Outline(document, nodes, edges, lists, width, caption, out scene) || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Outline(MermaidDocument document, List<Node> nodes, List<Edge> edges, List<List<PixelTextLine>?> lists, int width, string? caption, out TextScene? scene) {
        scene = null;
        int count = nodes.Count;
        // Each node's children in source order; the first node is the root.
        var children = new List<int>?[count];
        foreach (Edge edge in edges)
            (children[edge.From] ??= []).Add(edge.To);
        // `mindmap.maxNodeWidth` (200 px, clamped to 120…1200) in cells of 8 px, as Mermaid's cell profile converts it.
        float pixels = ThemeReader.GraphMetrics(document).WrapWidth ?? 200;
        int wrap = Math.Max(1, (int)Math.Floor((pixels / 8) + 0.5));
        var labels = new List<string>[count];
        for (int index = 0; index < count; index++) {
            labels[index] = [];
            if (!(lists[index] is { } list ? CellText.WrapList(list, wrap, labels[index]) : CellText.Wrap(nodes[index].Label, wrap, labels[index])))
                return false;
        }
        int wide = Rows(nodes, children, labels, lists, narrow: false, null, 0);
        bool narrow = wide > width;
        int drawn = narrow ? Rows(nodes, children, labels, lists, narrow: true, null, 0) : wide;
        List<CellText.Item> items = CellText.Begin();
        int top = CellText.Title(items, caption, drawn, width);
        Rows(nodes, children, labels, lists, narrow, items, top);
        foreach (Edge edge in edges)
            CellText.Link(items, edge.From, edge.To, directed: false);
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: true, out scene);
    }

    /// <summary>
    /// Mermaid's <c>outlineRows</c>: writes each node's rows from <paramref name="top"/> when <paramref name="items"/> is given, with a
    /// text shape for each node; returns the widest row as Mermaid's <c>widthOf</c> measures it. A label with list items
    /// (<paramref name="lists"/>) writes the cells before each line as spaces, and draws a line's leading bullet as a mark, which
    /// ASCII writes as <c>-</c>.
    /// </summary>
    private static int Rows(List<Node> nodes, List<int>?[] children, List<string>[] labels, List<List<PixelTextLine>?> lists, bool narrow, List<CellText.Item>? items, int top) {
        string dash = narrow ? string.Empty : "──";
        string tee = "├" + dash + " ", end = "└" + dash + " ", blank = new(' ', tee.Length), bar = "│" + blank[1..];
        int[]? shapes = items is null ? null : new int[4 * nodes.Count];
        var stack = new Stack<(int Node, string Prefix, string Continuation)>();
        stack.Push((0, string.Empty, string.Empty));
        int widest = 0, row = top;
        while (stack.Count > 0) {
            (int node, string prefix, string continuation) = stack.Pop();
            List<string> label = labels[node];
            bool left = lists[node] is not null;
            int lines = Math.Max(1, label.Count), labelWidth = 1;
            // `ascii.padding: roomy` puts a line between two nodes, with the branches that go on.
            if (t_roomy && prefix.Length > 0) {
                if (items is not null)
                    CellText.Glyphs(items, 0, row, CellText.Above(prefix));
                row++;
            }
            for (int line = 0; line < lines; line++) {
                string at = line == 0 ? prefix : continuation;
                string shown = line < label.Count ? label[line].TrimEnd(' ') : string.Empty;
                int indent = left ? shown.Length - shown.AsSpan().TrimStart(' ').Length : 0;
                int cells = TerminalCells.Measure(shown.AsSpan(indent));
                widest = Math.Max(widest, cells == 0 && indent == shown.Length ? at.AsSpan().TrimEnd(' ').Length : at.Length + indent + cells);
                labelWidth = Math.Max(labelWidth, indent + cells);
                if (items is not null) {
                    CellText.Glyphs(items, 0, row + line, at);
                    int x = at.Length + indent;
                    // The bullet is a mark with the space after it, which ASCII writes as `- `.
                    if (left && indent + 1 < shown.Length && shown[indent] is '•' or '◦' && shown[indent + 1] == ' ') {
                        CellText.Label(items, x, row + line, shown[indent] == '•' ? "• " : "◦ ");
                        CellText.Label(items, x + 2, row + line, shown[(indent + 2)..]);
                    }
                    else {
                        CellText.Label(items, x, row + line, indent == 0 ? shown : shown[indent..]);
                    }
                }
            }
            if (shapes is not null)
                (shapes[4 * node], shapes[(4 * node) + 1], shapes[(4 * node) + 2], shapes[(4 * node) + 3]) = (prefix.Length, row, labelWidth, lines);
            row += lines;
            // The last child is pushed first, so the first comes off the stack first.
            if (children[node] is { } list) {
                for (int i = list.Count - 1; i >= 0; i--) {
                    bool last = i == list.Count - 1;
                    stack.Push((list[i], continuation + (last ? end : tee), continuation + (last ? blank : bar)));
                }
            }
        }
        if (items is not null) {
            for (int node = 0; node < nodes.Count; node++)
                CellText.Shape(items, shapes![4 * node], shapes[(4 * node) + 1], shapes[(4 * node) + 2], shapes[(4 * node) + 3], nodes[node].Id);
        }

        return widest;
    }

    /// <summary>Arranges a parsed diagram in pixels, from the same rows and with the same limits. Null when it cannot be drawn.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption) =>
        Arrange(document, options, ref caption, out _);

    /// <summary>Also says whether it is null because there is nothing to draw, which Mermaid draws as an empty canvas.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption, out bool empty) {
        empty = false;
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        // Mermaid 13's one layout in every theme; without a theme, the default theme's colours. The classic family keeps its
        // own shape padding (core/src/theme/specs/classic-geometry.ts), as Mermaid's theme input.
        DiagramTheme theme = options.Theme ?? DiagramTheme.Mermaid12;
        Buffer16<int> fillBuffer = default, borderBuffer = default;
        Span<int> fills = fillBuffer[..12], borders = borderBuffer[..12];
        MindmapConfiguration.MindmapLook look = MindmapConfiguration.MindmapTheme(document, options, theme, fills, borders);
        // A plain node is rounded where mindmapRoundedNodes is on, else the classic default shape with its rule.
        bool classic = !look.Rounded;
        List<PixelRichLabel> rich = [];
        if (!Read(document, nodes, edges, out SourceSpan keyword, rich, classic: classic, maxNodes: options.MaxNodes, maxEdges: options.MaxEdges, host: true, iconResolver: options.IconResolver))
            return null;
        if (empty = nodes.Count == 0)
            return null;
        StyleTree(document, nodes, edges, theme, look, fills, borders, MindmapConfiguration.MindmapColorByDepth(document));
        // A node's last `:::` replaces the ones before it, as in Mermaid 13. They stand together, before the next node's.
        int classCount = 0, owner = -1, maxStyles = options.MaxStyleEntries;
        IDiagramClassResolver? resolver = options.ClassResolver;
        SourceSpan names = default;
        foreach (MindmapClass decoration in document.Descendants<MindmapClass>()) {
            int next = document.Data<MindmapNodeData>(decoration.Node.Row.Parent).Ordinal;
            if (next != owner && !ApplyClasses(owner, names))
                return null;
            (owner, names) = (next, decoration.NamesSpan);
        }
        if (!ApplyClasses(owner, names))
            return null;
        LayoutSettings layout = options with {
            Theme = theme,
            Font = theme.Tokens.Font(options.Font),
            NodeSpacing = options.NodeSpacing == 50 ? 20 : options.NodeSpacing,
            RankSpacing = options.RankSpacing == 50 ? 40 : options.RankSpacing,
            Margin = options.HasMargin ? options.Margin : 10,
        };
        ThemeReader.GraphGeometry geometry = ThemeReader.GraphMetrics(document);
        // `mindmap.maxNodeWidth` comes clamped to 120…1200 px; `mindmap.padding` pads the
        // shapes that read it and the margin, while rounded, square, and Mermaid 13 theme shapes keep fixed pads (layout/metrics.ts).
        layout = layout with {
            Padding = geometry.Padding ?? layout.Padding,
            Margin = geometry.Padding ?? layout.Margin,
            WrapWidth = geometry.WrapWidth ?? layout.WrapWidth
        };
        // `swimlane` has the tree in one lane, from the top down: no branch goes to a side, and no columns share the width.
        if (layout.Engine != Layout.Pixels.GraphEngine.Swimlane)
            BalanceBranches(nodes, edges, rich, ref layout, options.RankSpacing == 50);
        // `layered` and `grid` lay the tree out as any graph, every edge from parent to child: no branch is two-sided.
        if (layout.Engine is Layout.Pixels.GraphEngine.Layered or Layout.Pixels.GraphEngine.Grid) {
            for (int i = 0; i < edges.Count; i++)
                edges[i] = edges[i] with { ReverseRanking = false };
        }
        var graph = PixelGraph.Arrange(nodes, edges, [], "LR", layout, mindmapEdges: true, richLabels: rich);
        if (graph is null)
            MermaidLimits.FailLayout(document, keyword);
        return graph;

        bool ApplyClasses(int node, SourceSpan list) {
            if (node < 0)
                return true;
            SceneStyle style = nodes[node].Style;
            bool applied = HostClassStyles.ApplyList(document, list, ref style, resolver, ref classCount, maxStyles);
            nodes[node].Style = style;
            return applied;
        }
    }

    private static void BalanceBranches(List<Node> nodes, List<Edge> edges, List<PixelRichLabel> rich, ref LayoutSettings options, bool compactDefaultRanks) {
        // Source is bounded to 32K characters; only width-hinted arrangements need the widths. The scratch is on this frame,
        // apart from the loops, which then stay quick-jitted on a cold start (a stackalloc would have them fully optimised).
        int count = nodes.Count;
        Span<float> widths = stackalloc float[options.Width.HasValue ? count : 0];
        Span<int> links = stackalloc int[2 * count];
        BalanceBranches(nodes, edges, rich, ref options, compactDefaultRanks, widths, links);
    }

    private static void BalanceBranches(List<Node> nodes, List<Edge> edges, List<PixelRichLabel> rich, ref LayoutSettings options, bool compactDefaultRanks,
        Span<float> widths, Span<int> links) {
        double[] bands = new double[3 * nodes.Count];
        Span<double> height = bands.AsSpan(0, nodes.Count), extent = bands.AsSpan(nodes.Count, nodes.Count), own = bands.AsSpan(2 * nodes.Count);
        int[] children = new int[nodes.Count];
        for (int i = 0, label = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            bool bold = ((node.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            PixelRichLabel? styled = label < rich.Count && rich[label].Node == i ? rich[label++] : null;
            PixelText text = styled?.Header is { } header ? new PixelText(header, options.Font, options.WrapWidth, bold)
                : new PixelText(node.Label.AsMemory(), options.Font, options.WrapWidth, bold);
            Vector2 inner = PixelIcons.AddRoom(text.Size, node.IconGlyph, node.IconFace, options.Font);
            bool slot = styled is { IconText.IsEmpty: false };
            Vector2 size;
            if (PixelShapes.ArcFrame(node.Shape, inner, options.Padding) is { } frame) {
                size = PixelShapes.ArcSize(node.Shape, slot ? PixelIcons.AddTextSlot(frame) : frame);
            }
            else {
                size = PixelShapes.Size(node.Shape, inner, options.Padding, options.Theme?.Tokens ?? ThemeTokens.Classic);
                if (slot)
                    size = PixelIcons.AddTextSlot(size, PixelIcons.Round(node.Shape));
            }
            // As the double it stands for: 46.1, not the nearest float to it.
            height[i] = Math.Round(size.Y, 4);
            if (!widths.IsEmpty)
                widths[i] = size.X;
        }
        // Two cuts with sides as close to each other are common (three branches, all alike), and which of them is the closer in 13.0.0
        // hangs on its doubles: every height is added as it adds them (core/src/layout/tree/tree.ts Bands and split).
        Span<int> first = links[..nodes.Count], next = links.Slice(nodes.Count, nodes.Count);
        first.Fill(-1);
        for (int i = edges.Count - 1; i >= 0; i--) {
            (int parent, int child) = (edges[i].From, edges[i].To);
            (next[child], first[parent]) = (first[parent], child);
            children[parent]++;
        }
        // A box comes after the one it hangs from, so from the end on each finds its children's bands set.
        for (int i = nodes.Count - 1; i > 0; i--) {
            if (first[i] < 0) {
                extent[i] = height[i];
                continue;
            }
            double y = 0, start = 0, end = 0;
            for (int child = first[i]; child >= 0; child = next[child]) {
                end = y + own[child] + (height[child] / 2);
                if (child == first[i])
                    start = end;
                y += extent[child] + options.NodeSpacing;
            }
            double top = ((start + end) / 2) - (height[i] / 2), low = Math.Min(0, top), high = Math.Max(y - options.NodeSpacing, top + height[i]);
            (extent[i], own[i]) = (high - low, top - low);
        }
        int branches = children[0];
        double total = 0, rightExtent = 0, best = double.PositiveInfinity;
        foreach (Edge edge in edges)
            total += edge.From == 0 ? extent[edge.To] : 0;
        int right = branches, branch = 0;
        foreach (Edge edge in edges) {
            if (edge.From != 0 || branch >= branches - 1)
                continue;
            rightExtent += extent[edge.To];
            branch++;
            double difference = Math.Abs((2 * rightExtent) - total + (((2 * branch) - branches) * options.NodeSpacing));
            if (difference < best) {
                best = difference;
                right = branch;
            }
        }
        branch = 0;
        bool[] left = new bool[nodes.Count];
        for (int i = 0; i < edges.Count; i++) {
            Edge edge = edges[i];
            left[edge.To] = edge.From == 0 ? branch++ >= right : left[edge.From];
            if (left[edge.To])
                edges[i] = edge with { ReverseRanking = true };
        }
        if (options.Width is not float available)
            return;
        // The child-count array is no longer needed. Reuse it for signed columns,
        // preserving the branch sides chosen before any width adaptation.
        children[0] = 0;
        int firstColumn = 0, lastColumn = 0;
        foreach (Edge edge in edges) {
            int column = children[edge.To] = children[edge.From] + (edge.ReverseRanking ? -1 : 1);
            firstColumn = Math.Min(firstColumn, column);
            lastColumn = Math.Max(lastColumn, column);
        }
        int columns = lastColumn - firstColumn + 1;
        if (IntrinsicWidth(children, firstColumn, columns, widths, options) <= available)
            return;
        // Mindmap connections have no arrowheads; a 12px gap keeps a visible
        // connection without spending the ordinary graph's arrowhead clearance.
        float rank = compactDefaultRanks ? MathF.Min(12, options.RankSpacing) : options.RankSpacing;
        float cap = MathF.Max(options.Font.Size * 2, ((available - (options.Margin * 2) - ((columns - 1) * rank)) / columns) - (options.Padding * 2));
        options = options with { RankSpacing = rank };
        foreach (Node node in nodes) {
            float wrap = cap;
            if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle or PixelShapes.MindmapCircle or PixelShapes.MindmapClassicCircle) {
                // A circle gets wider if wrapping makes its text too tall. Keep
                // a balanced text block rather than blindly narrowing every shape.
                bool bold = ((node.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
                ReadOnlySpan<char> remaining = node.Label;
                float advance = 0;
                while (!remaining.IsEmpty) {
                    int newline = remaining.IndexOf('\n');
                    advance += options.Font.Measure(newline < 0 ? remaining : remaining[..newline], bold);
                    remaining = newline < 0 ? default : remaining[(newline + 1)..];
                }
                float lineHeight = options.Font.LineHeight;
                wrap = MathF.Max(wrap, MathF.Sqrt(advance * lineHeight));
            }
            node.PixelWrapWidth = MathF.Min(options.WrapWidth, wrap);
        }
    }

    /// <summary>The width the columns take side by side at their widest nodes, with the margins and the rank spacing between them.</summary>
    private static float IntrinsicWidth(int[] children, int firstColumn, int columns, ReadOnlySpan<float> widths, in LayoutSettings options) =>
        // The scratch is taken here, apart from the loops, which then stay quick-jitted on a cold start.
        IntrinsicWidth(children, firstColumn, widths, options, stackalloc float[columns]);

    private static float IntrinsicWidth(int[] children, int firstColumn, ReadOnlySpan<float> widths, in LayoutSettings options, Span<float> columnWidths) {
        int columns = columnWidths.Length;
        columnWidths.Clear();
        for (int i = 0; i < widths.Length; i++) {
            int column = children[i] - firstColumn;
            columnWidths[column] = MathF.Max(columnWidths[column], widths[i]);
        }
        float intrinsic = (options.Margin * 2) + ((columns - 1) * options.RankSpacing);
        foreach (float width in columnWidths)
            intrinsic += width;
        return intrinsic;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options, ref caption, out bool empty) is not { } graph) {
            if (!empty)
                return false;
            // Mermaid draws an empty canvas.
            var chart = new PixelChart(options, caption);
            chart.Empty();
            (scene, size) = (chart.Scene, chart.Size);
            return true;
        }
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        return true;
    }

    private static void StyleTree(MermaidDocument document, List<Node> nodes, List<Edge> edges, DiagramTheme theme, MindmapConfiguration.MindmapLook look, ReadOnlySpan<int> fills, ReadOnlySpan<int> borders, bool byDepth = false) {
        int[] sections = new int[nodes.Count], depths = new int[nodes.Count], levels = new int[nodes.Count];
        // Mermaid 13 sizes an edge by its parent's raw indent past the first node's (v12 `edge-depth-<level + 1>`), not by tree depth.
        int baseIndent = -1;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.MindmapNode)
                continue;
            ref MindmapNodeData data = ref document.Data<MindmapNodeData>(row);
            if ((uint)data.Ordinal >= (uint)levels.Length)
                continue;
            if (baseIndent < 0)
                baseIndent = data.Indent;
            levels[data.Ordinal] = data.Ordinal == 0 ? 0 : data.Indent - baseIndent;
        }
        int branch = 0;
        foreach (Node node in nodes) {
            // The theme's paddings size the shapes with or without an outline (diagram-mindmap layout/metrics.ts `themed`).
            node.Shape = look.Outlined || (theme.Tokens.Family != ThemeFamily.Classic && node.Shape != PixelShapes.MindmapClassicDefault)
                ? node.Shape switch {
                    ShapeKind.RoundedRectangle => PixelShapes.MindmapRounded,
                    ShapeKind.Circle => PixelShapes.MindmapCircle,
                    ShapeKind.Hexagon => PixelShapes.MindmapHexagon,
                    ShapeKind.Rectangle => PixelShapes.MindmapRectangle,
                    PixelShapes.MindmapClassicDefault => PixelShapes.MindmapFlatDefault,
                    _ => node.Shape,
                }
                : node.Shape switch {
                    ShapeKind.RoundedRectangle => PixelShapes.MindmapClassicRounded,
                    ShapeKind.Circle => PixelShapes.MindmapClassicCircle,
                    ShapeKind.Hexagon => PixelShapes.MindmapClassicHexagon,
                    _ => node.Shape,
                };
        }
        // A host palette paints every slot; a source theme its authored cScale<k> slots (ifSet(cScale<k>, tint)).
        int authoredScale = look.AuthoredScale == 0 && theme.Tokens.Family != ThemeFamily.Redux && !theme.MonochromeSlots && !Same(theme.Scale, theme.ModernDefaults.Scale) && !Same(theme.Scale, DiagramTheme.DarkScale) ? -1 : look.AuthoredScale;
        // git0 and gitBranchLabel0: the root of the filled and square-outlined looks.
        int rootFill = (look.RootFill ?? theme.Git[0]).Rgb;
        bool themeRoot = theme.ReduxColorSlots && rootFill == (theme.IsDark == true ? 0xffffff : 0x7373f8);
        int rootInk = !themeRoot ? PixelChart.Contrast(rootFill) : theme.IsDark == true ? 0x000000 : theme.SlotInk;
        // A node painted as the box is labelled in nodeBorder in redux's rounded look (diagram-mindmap render/paint.ts outlinedNode).
        int boxInk = (look.Rounded && (theme.MonochromeSlots || theme.Gradient is not null) ? theme.NodeStroke : theme.SlotInk).Rgb;
        SceneStyle root;
        if (look.Tinted) {
            // The root: mainBkg in a lineColor ring mindmapRootStrokeWidth wide (D909); redux, without an item palette, outlines
            // it as any node, in nodeBorder (render/paint.ts outlinedNode).
            root = new SceneStyle {
                Stroke = TextColor.Of(theme.MonochromeSlots ? theme.NodeStroke : theme.Line),
                Fill = TextColor.Of(theme.NodeFill),
                Color = TextColor.Of(boxInk),
                StrokeWidth = Width(theme.MonochromeSlots ? theme.Tokens.StrokeWidth : look.RootStrokeWidth),
                Decoration = look.RootBold ? LabelDecoration.Bold : null
            };
        }
        else if (look.Outlined) {
            // An outlined root: mainBkg with nodeBorder text where plain nodes are rounded, else git0; outlined in cScale0.
            int ring = (theme.MonochromeSlots ? theme.NodeStroke : theme.Scale[0]).Rgb;
            root = look.Rounded
                ? new SceneStyle { Stroke = TextColor.Of(ring), Fill = TextColor.Of(theme.NodeFill), Color = TextColor.Of(theme.NodeStroke) }.WithWidth(theme.Tokens.StrokeWidth)
                : new SceneStyle { Stroke = TextColor.Of(ring), Fill = TextColor.Of(rootFill), Color = TextColor.Of(rootInk) }.WithWidth(theme.Tokens.StrokeWidth);
            if (theme.Gradient is not null)
                root = root with { Stroke = TextColor.GradientOutline, Fill = TextColor.Of(theme.NodeFill), Color = TextColor.Of(boxInk) };
            if (look.RootBold)
                root = root with { Decoration = LabelDecoration.Bold };
        }
        else {
            // Mermaid 13's filled look: the root fills git0 (an author's too), labelled in the classic family's gitBranchLabel0, else
            // with text that reads on it.
            root = Filled(rootFill);
            if (look.RootInk is int rootLabel)
                root = root with { Color = TextColor.Of(rootLabel) };
            else if (theme.ReduxColorSlots)
                root = root with { Color = TextColor.Of(rootInk) };
            else if (PixelChart.Contrast(rootFill) == 0x000000)
                root = root with { Color = TextColor.Of(theme.SlotInk) };
            if (look.RootBold)
                root = root with { Decoration = LabelDecoration.Bold };
            root = root with { StrokeWidth = 0 };
            // The rule under a plain root is its slot's too, `cScaleInv0`.
            if (nodes[0].Shape == PixelShapes.MindmapClassicDefault && theme.TimelineClassicRules is { Count: > 0 } rules)
                root = root with { Stroke = TextColor.Of(rules[0]) };
        }
        nodes[0].Style = root;
        for (int i = 0; i < edges.Count; i++) {
            Edge edge = edges[i];
            int depth = depths[edge.To] = depths[edge.From] + 1;
            // A top-level branch and its descendants share a section; with colorBy: depth, a depth does (Mermaid 13's 11 sections).
            int section = sections[edge.To] = byDepth ? (depth - 1) % 11 : edge.From == 0 ? branch++ % 11 : sections[edge.From];
            int index = (section + 1) % theme.Scale.Count, slot = (section % 11) + 1;
            Node child = nodes[edge.To];
            SceneStyle style;
            if (look.Tinted) {
                // mindmapSectionFill<k> / mindmapSectionBorder<k>: the slot's tint and outline unless cScale<k> is set.
                if ((authoredScale & (1 << index)) != 0) {
                    style = Filled(theme.Scale[index].Rgb);
                }
                else {
                    style = theme.SlotStyle(index);
                    // A dark theme's palette has no fills: a branch is its outline's colour, 16 % over the background.
                    if (theme is { IsDark: true, ReduxColorSlots: true, MonochromeSlots: false })
                        style = style with { Fill = TextColor.Of(ThemeVariables.Mix(style.Stroke.Rgb, theme.Background.Rgb, 0.16)) };
                }
                if (fills[slot] >= 0)
                    style = style with { Fill = TextColor.Of(fills[slot]) };
                if (borders[slot] >= 0)
                    style = style with { Stroke = TextColor.Of(borders[slot]) };
                style = style with { Color = TextColor.Of(boxInk) };
            }
            else if (look.Outlined && theme.MonochromeSlots && (authoredScale & (1 << index)) == 0) {
                // neo's square outlined nodes: its slots are the box (mindmapSectionFill<k> is mainBkg in nodeBorder).
                style = theme.SlotStyle(index) with { Color = TextColor.Of(boxInk) };
            }
            else {
                style = Filled(theme.Scale[index].Rgb);
                // The redux and default families label their scale in cScaleLabel: the text colour, or on the dark theme's pale fills the fill
                // darkened 75% (core theme/specs redux-color.ts, redux-dark-color.ts).
                if (theme is { ReduxColorSlots: true, Tokens.Family: not ThemeFamily.Classic } && (authoredScale & (1 << index)) == 0)
                    style = style with { Color = TextColor.Of(theme.IsDark == true ? ThemeVariables.Adjust(theme.Scale[index].Rgb, 0, 0, -75) : theme.SlotInk) };
                if (look.Outlined) {
                    style = style.WithWidth(theme.Tokens.StrokeWidth);
                }
                else {
                    // The classic family labels a slot in cScaleLabel and rules a plain node in cScaleInv (render/paint.ts filled).
                    style = style with {
                        Color = TextColor.Of(theme.TimelineClassicLabels?[index % 12] ?? theme.SlotInk),
                        StrokeWidth = 0,
                        Stroke = child.Shape == PixelShapes.MindmapClassicDefault ? TextColor.Of(theme.TimelineClassicRules?[index % 12] ?? ThemeVariables.Invert(theme.Scale[index].Rgb)) : style.Stroke,
                    };
                }
            }
            // A gradient outlines every node, filled as a box: none is tinted (diagram-mindmap render/paint.ts outlinedNode).
            if (look.Outlined && theme.Gradient is not null)
                style = style with { Stroke = TextColor.GradientOutline, Fill = TextColor.Of(theme.NodeFill), Color = TextColor.Of(boxInk) };
            child.Style = style;
            int stroke = (look.Tinted && !theme.MonochromeSlots ? theme.Line : look.BorderEdges ? theme.NodeStroke : theme.Scale[index]).Rgb;
            int width = EdgeWidth(look.Outlined, levels[edge.From] + 1);
            edges[i] = edge with { Style = new SceneStyle { Stroke = TextColor.Of(stroke), StrokeWidth = (byte)width } };
        }

        static byte Width(float width) {
            return (byte)Math.Clamp(MathF.Round(width), 0, 255);
        }

        static bool Same(IReadOnlyList<RgbaColor> a, IReadOnlyList<RgbaColor> b) {
            if (ReferenceEquals(a, b))
                return true;
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++) {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Mermaid 13's <c>edgeWidth</c>: outlined (indigo) nodes <c>max(10 − 2d, 2)</c>, the others <c>14 − 3d</c>; 3 where that
    /// is not positive or past depth 10.
    /// </summary>
    private static int EdgeWidth(bool outlined, int depth) {
        int width = depth > 10 ? 3 : outlined ? Math.Max(10 - (2 * depth), 2) : 14 - (3 * depth);
        return width > 0 ? width : 3;
    }

    private static SceneStyle Filled(int fill) {
        int color = PixelChart.Contrast(fill);
        // Mermaid's default palette explicitly uses white for these two labels, irrespective of contrast.
        if (fill == DiagramTheme.Mermaid12.Scale[0] || fill == DiagramTheme.Mermaid12.Scale[3])
            color = 0xffffff;
        return new SceneStyle { Stroke = TextColor.Of(fill), Fill = TextColor.Of(fill), Color = TextColor.Of(color) };
    }

    private static bool Read(MermaidDocument document, List<Node> nodes, List<Edge> edges, out SourceSpan keyword, List<PixelRichLabel>? rich = null, bool classic = false, int maxNodes = MermaidLimits.MaxNodes, int maxEdges = MermaidLimits.MaxEdges, bool host = false, IDiagramIconResolver? iconResolver = null, List<List<PixelTextLine>?>? lists = null) {
        keyword = default;
        bool pixels = rich is not null;
        // Mermaid reads this type's labels as markdown. A name without a shape is drawn as written.
        bool always = MermaidLabelText.MarkdownAlwaysOn(document, "mindmap", byDefault: true);
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.MindmapDiagram:
                    keyword = document.Data<MindmapDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.MindmapNode: {
                    if (nodes.Count >= maxNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maxNodes, "nodes", host));
                    ref MindmapNodeData data = ref document.Data<MindmapNodeData>(row);
                    ShapeKind shape = data.Shape switch {
                        MindmapNodeShape.Square => ShapeKind.Rectangle,
                        MindmapNodeShape.Rounded => ShapeKind.RoundedRectangle,
                        MindmapNodeShape.Circle => ShapeKind.Circle,
                        MindmapNodeShape.Hexagon => ShapeKind.Hexagon,
                        // The outline draws no node shapes (Mermaid 13 omits them), so a shape only pixels draw is no failure there.
                        _ when !pixels => ShapeKind.Text,
                        MindmapNodeShape.Default => !pixels ? ShapeKind.Text : classic ? PixelShapes.MindmapClassicDefault : ShapeKind.RoundedRectangle,
                        MindmapNodeShape.Cloud when pixels => PixelShapes.MindmapCloud,
                        MindmapNodeShape.Bang when pixels => PixelShapes.MindmapBang,
                        _ => (ShapeKind)(-1),
                    };
                    if (shape == (ShapeKind)(-1))
                        return Fail(document, current.Span.Start, data.Label.End + (data.Shape == MindmapNodeShape.Bang ? 2 : 1), DiagnosticCode.NotRendered);
                    // A bare id's quotes are text in Mermaid; only a shape's text is a string.
                    bool bare = data.Shape == MindmapNodeShape.Default;
                    ReadOnlySpan<char> text = MermaidLabelText.LineFeeds(MermaidText.WithoutComments(document.Text(data.Label)), dropBlankLines: pixels);
                    (string label, List<PixelTextLine>? runs) = MermaidLabelText.ReadText(document, data.Label, text, always && !(bare && MermaidLabelText.IsName(text)), unquote: !bare);
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
                    string id = data.Id.IsEmpty ? "$mind" + nodes.Count.ToString(CultureInfo.InvariantCulture) : document.Text(data.Id).ToString();
                    if (data.ParentOrdinal >= 0 && edges.Count >= maxEdges)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(maxEdges, "links", host));
                    if (data.ParentOrdinal >= 0)
                        edges.Add(new(data.ParentOrdinal, nodes.Count, string.Empty, false, false));
                    if (runs is not null)
                        rich?.Add(new(nodes.Count, runs, null));
                    // The outline's lines of a label with list items: each item's own, as Mermaid's label layout reads them.
                    lists?.Add(runs?.Exists(static line => line.Bullet >= 0) == true ? runs : null);
                    // Mermaid's id of a node written without one is its text (model.ts MindmapNode.id), which grid.placements names.
                    nodes.Add(new(id) { Label = label, Shape = shape, SourceSpan = current.Span, GridKey = data.Id.IsEmpty ? document.Text(data.Label).Trim().ToString() : null });
                    if (AstNames.On && data.Id.IsEmpty)
                        nodes[^1].Ast = new("n:", nodes[^1].GridKey!);
                    break;
                }
                case SyntaxKind.MindmapIcon: {
                    Node node = nodes[document.Data<MindmapNodeData>(current.Parent).Ordinal];
                    if (pixels) {
                        if (PixelIcons.Resolve(document, document.Data<MindmapIconData>(row).Value, iconResolver, out DiagramIcon icon)) {
                            (node.IconGlyph, node.IconFace) = (icon.Glyph, icon.Face);
                            ShowAsWritten(document, rich, document.Data<MindmapNodeData>(current.Parent).Ordinal, default);
                        }
                        else {
                            (node.IconGlyph, node.IconFace) = (null, null);
                            HostClassStyles.Unresolved(document, current.Span);
                            ShowAsWritten(document, rich, document.Data<MindmapNodeData>(current.Parent).Ordinal, document.Data<MindmapIconData>(row).Value);
                        }
                        break;
                    }
                    // The outline omits icons, as Mermaid 13's text output does.
                    break;
                }
                case SyntaxKind.MindmapClass:
                    // Classes style pixels only; the outline omits them, as Mermaid 13's text output does.
                    break;
            }
        }

        // Mermaid draws an empty canvas; the terminal has nothing to show.
        if (nodes.Count == 0 && !pixels)
            return document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        return true;
    }

    // Mermaid 13 shows a reference no icon is drawn for as written, in the node's icon slot (diagram-mindmap render/assets.ts `drawIcon`).
    private static void ShowAsWritten(MermaidDocument document, List<PixelRichLabel>? rich, int node, SourceSpan value) {
        if (rich is null)
            return;
        ReadOnlySpan<char> written = value.Of(document.SourceMemory.Span);
        int start = written.Length - written.TrimStart().Length;
        ReadOnlyMemory<char> reference = document.SourceMemory.Slice(value.Start + start, written.Trim().Length);
        // A directive inside it is cut before Mermaid reads the diagram.
        if (reference.Span.Contains("%%{", StringComparison.Ordinal))
            reference = IshikawaLayout.WithoutDirectives(reference.Span).ToString().AsMemory();
        // A node's last `::icon()` is the one drawn; a resolved one clears the reference shown before it.
        if (rich.Count > 0 && rich[^1].Node == node)
            rich[^1] = rich[^1] with { IconText = reference };
        else if (!reference.IsEmpty)
            rich.Add(new(node, null, null) { IconText = reference });
    }

    private static bool Fail(MermaidDocument document, int start, int end, DiagnosticCode code) => document.FailOnce(SourceSpan.FromBounds(start, end), code);
}
