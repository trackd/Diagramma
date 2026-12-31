using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>
/// Architecture scene path: parse into a <see cref="MermaidDocument"/>, then draw it as Mermaid 13's text does (ids over titles,
/// numbered routes from the sides named and a list of them below) on the compass grid the pixels place by, or in pixels with
/// the engine the configuration names. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class ArchitectureLayout {
    // Tighter than Mermaid 13's limits under its own compass engine, under grid and on the cell path: compass routes every
    // edge around every service and group (10,000 services with 5,000 random edges take 2.6 s, other sources far more) and
    // grid takes 1.8 s. The layered, tidy-tree and swimlane engines draw Mermaid's 10,000 within 1 s (deliberate-differences.json,
    // "Size limits").
    internal const int MaxItems = 2000;

    /// <summary>The services, groups and junctions an architecture diagram may have in pixels under <paramref name="engine"/>.</summary>
    internal static int Caps(GraphEngine engine) =>
        engine is GraphEngine.Layered or GraphEngine.TidyTree or GraphEngine.Swimlane ? MermaidLimits.MaxNodes : MaxItems;
    private enum IconKind : byte { None, Server, Database, Disk, Cloud, Internet, Unknown, Host, Text }

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) => Read(document, width, null, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        // Without a theme, the default theme's colours.
        LayoutSettings layout = options.Theme is null ? options with { Theme = DiagramTheme.Mermaid12 } : options;
        layout = layout with { Font = layout.Theme!.Tokens.Font(options.Font) };
        var chart = new PixelChart(layout, caption);
        bool drawn = Read(document, 80, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, PixelChart? chart, out TextScene? scene) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        var icons = new List<IconKind>();
        // Node indices are nonnegative; an edge uses -(index + 1).
        Dictionary<int, PixelText>? richLabels = null;
        (float? Padding, float? IconSize) geometry = chart is null ? default : ArchitectureConfiguration.ArchitectureGeometry(document);
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "architecture", byDefault: true);
        var nodeOfRow = new Dictionary<int, int>();
        string? title = null;
        var aligned = new List<(bool Row, List<int> Nodes)>();
        List<CellItem>? cellItems = chart is null ? [] : null;
        int horizontal = 0;
        int vertical = 0;
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.Title when chart is null:
                    title = Decode(document.Text(Data<PreambleData>(document, row).Value));
                    if (!ValidDiagramLabel(title))
                        return Fail(document, current.Span, DiagnosticCode.InvalidLabelText);
                    break;
                case SyntaxKind.ArchitectureDiagram:
                    keyword = Data<ArchitectureDiagramData>(document, row).Keyword;
                    break;
                case SyntaxKind.ArchitectureGroup:
                case SyntaxKind.ArchitectureService:
                case SyntaxKind.ArchitectureJunction: {
                    if (nodes.Count >= Math.Min(chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes, chart is null ? MaxItems : Caps(chart.Options.Engine)))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes, chart is null ? MaxItems : Caps(chart.Options.Engine), "services, groups and junctions"));
                    ref ArchitectureItemData data = ref Data<ArchitectureItemData>(document, row);
                    string key = document.Text(data.Id).ToString();
                    // An untitled group or service has no label in pixels (Mermaid 13's prepare.ts measures none); text output shows its id,
                    // and so does a service's part.
                    (string label, List<PixelTextLine>? titleRuns) = data.HasTitle ? ReadLabel(document, data.Title, data.TitleForm, chart is not null, markdown)
                        : (chart is not null && current.Kind == SyntaxKind.ArchitectureGroup ? string.Empty : key, null);
                    if (!ValidDiagramLabel(label))
                        return Fail(document, data.HasTitle ? data.Title : data.Id, DiagnosticCode.InvalidLabelText);
                    int parent = -1;

                    ReadOnlySpan<char> icon = data.IconText ? default : document.Text(data.Icon);
                    CellItem? cellItem = cellItems is null ? null : new CellItem { Id = key, Title = data.HasTitle ? label : null, Span = current.Span };
                    if (data.IconText) {
                        (string text, List<PixelTextLine>? iconRuns) = ReadLabel(document, data.Icon, data.IconForm, chart is not null, markdown, textIcon: true);
                        if (!ValidDiagramLabel(text))
                            return Fail(document, data.Icon, DiagnosticCode.InvalidLabelText);
                        if (chart is not null) {
                            // The two are drawn apart, so the title is always a prepared label; the node's own is both, for its part.
                            if (data.HasTitle)
                                titleRuns ??= PlainLines(label);
                            if (FitIconText(iconRuns ?? PlainLines(text), chart.Font, geometry.IconSize ?? 80) is { } fitted)
                                (richLabels ??= [])[IconTextKey + nodes.Count] = fitted;
                        }
                        label = data.HasTitle ? text + "\n" + label : text;
                        cellItem?.IconText = text;
                    }

                    IconKind iconKind = icon switch {
                        "cloud" => IconKind.Cloud,
                        "server" => IconKind.Server,
                        "database" => IconKind.Database,
                        "disk" => IconKind.Disk,
                        "internet" => IconKind.Internet,
                        "" => data.IconText && !data.Icon.IsEmpty ? IconKind.Text : IconKind.None, // An empty text, `""`, is no icon.
                        _ => IconKind.Unknown,
                    };
                    bool junction = current.Kind == SyntaxKind.ArchitectureJunction;
                    DiagramIcon hostIcon = default;
                    if (chart is not null && !junction && !data.IconText && !data.Icon.IsEmpty
                        && PixelIcons.Resolve(document, data.Icon, chart.Options.IconResolver, out hostIcon)) {
                        iconKind = IconKind.Host;
                    }

                    if (iconKind == IconKind.Unknown && chart is not null) {
                        // An icon of a pack a host would have to supply: a question mark, as in Mermaid.
                        HostClassStyles.Unresolved(document, data.Icon);
                    }

                    ShapeKind shape = junction ? ShapeKind.InitialState : ShapeKind.Rectangle;
                    if (iconKind is IconKind.Database or IconKind.Disk)
                        shape = ShapeKind.Cylinder;
                    else if (iconKind == IconKind.Cloud)
                        shape = ShapeKind.RoundedRectangle;
                    else if (iconKind == IconKind.Internet)
                        shape = ShapeKind.Circle;
                    if (current.Kind == SyntaxKind.ArchitectureGroup)
                        shape = ShapeKind.Cluster;

                    icons.Add(junction ? IconKind.None : iconKind);
                    if (junction)
                        label = string.Empty;
                    if (cellItem is not null) {
                        // Text has no icons: one named is dropped with a warning.
                        cellItem.Icon = !data.IconText && !data.Icon.IsEmpty;
                        cellItems!.Add(cellItem);
                    }
                    nodeOfRow[row] = nodes.Count;
                    if (titleRuns is not null)
                        (richLabels ??= [])[nodes.Count] = new(titleRuns, chart!.Font, NodeLabelWidth(shape == ShapeKind.Cluster, geometry.IconSize ?? 80), false);
                    nodes.Add(new(key) {
                        Label = label,
                        Shape = shape,
                        Parent = parent,
                        SourceSpan = current.Span,
                        IconGlyph = iconKind == IconKind.Host ? hostIcon.Glyph : null,
                        IconFace = iconKind == IconKind.Host ? hostIcon.Face : null
                    });
                    break;
                }
            }
        }

        foreach (KeyValuePair<int, int> item in nodeOfRow) {
            int parent = document.Row(item.Key).Parent;
            nodes[item.Value].Parent = nodeOfRow.TryGetValue(parent, out int owner) ? owner : -1;
        }
        foreach (KeyValuePair<int, int> item in nodeOfRow) {
            int depth = chart is not null && nodes[item.Value].Shape == ShapeKind.Cluster ? 1 : 0;
            for (int ancestor = nodes[item.Value].Parent; ancestor >= 0; ancestor = nodes[ancestor].Parent) {
                if (++depth > (chart?.Options.MaxDepth ?? MermaidLimits.MaxDepth))
                    return Fail(document, document.Row(item.Key).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(chart?.Options.MaxDepth ?? MermaidLimits.MaxDepth, "Groups", chart is not null));
            }
        }

        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            if (current.Kind == SyntaxKind.Setting) {
                if (!Aligned(document, row, nodeOfRow, out (bool, List<int>) line))
                    return false;
                aligned.Add(line);
            }

            if (current.Kind != SyntaxKind.ArchitectureEdge)
                continue;
            if (edges.Count >= (chart?.Options.MaxEdges ?? MermaidLimits.MaxEdges))
                return Fail(document, current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(chart?.Options.MaxEdges ?? MermaidLimits.MaxEdges, "edges", chart is not null));
            ref ArchitectureEdgeData data = ref Data<ArchitectureEdgeData>(document, row);
            int fromRow = document.FindId(document.Text(data.From));
            int toRow = document.FindId(document.Text(data.To));
            if (fromRow < 0 || toRow < 0 || document.Row(fromRow).Kind == SyntaxKind.ArchitectureGroup || document.Row(toRow).Kind == SyntaxKind.ArchitectureGroup)
                return Fail(document, fromRow < 0 || document.Row(fromRow).Kind == SyntaxKind.ArchitectureGroup ? data.From : data.To, DiagnosticCode.InvalidEdge);
            char fromPort = "LRTB"[(int)data.FromPort];
            char toPort = "LRTB"[(int)data.ToPort];
            horizontal += fromPort is 'L' or 'R' && toPort is 'L' or 'R' ? 1 : 0;
            vertical += fromPort is 'T' or 'B' && toPort is 'T' or 'B' ? 1 : 0;
            (string edgeTitle, List<PixelTextLine>? edgeRuns) = ReadLabel(document, data.Title, data.TitleForm, chart is not null, markdown);
            if (!ValidDiagramLabel(edgeTitle))
                return Fail(document, data.Title, DiagnosticCode.InvalidLabelText);
            if (edgeRuns is not null)
                (richLabels ??= [])[-edges.Count - 1] = new(edgeRuns, chart!.Font, float.PositiveInfinity, false);
            edges.Add(new(nodeOfRow[fromRow], nodeOfRow[toRow], edgeTitle, data.ToArrow, false) { FromPort = fromPort, ToPort = toPort, FromArrow = data.FromArrow, FromGroup = data.FromGroup, ToGroup = data.ToGroup, SourceSpan = current.Span });
        }

        bool upright = vertical > horizontal;
        for (int i = 0; i < edges.Count; i++) {
            Edge edge = edges[i];
            int delta = upright ? Axis(edge.FromPort, true) - Axis(edge.ToPort, true) : Axis(edge.FromPort, false) - Axis(edge.ToPort, false);
            edges[i] = edge with { ReverseRanking = delta < 0 };
        }

        if (chart is not null) {
            if (!Draw(chart, nodes, edges, icons, aligned, richLabels, geometry.Padding, geometry.IconSize, out int straight, out int simplified))
                return MermaidLimits.FailLayout(document, keyword);
            if (straight > 0)
                MermaidLimits.ReportStraightRoutes(document, straight);
            MermaidLimits.ReportSimplified(document, simplified);
            return true;
        }
        // Mermaid 13's text has no title, so the title is only checked.
        return DrawText(document, Math.Max(width, SceneParser.MaxCellColumns), nodes, edges, cellItems!, aligned, out scene);
    }

    /// <summary>The nodes of <c>align row a b</c>, which must be siblings. Pixels and text place by it.</summary>
    private static bool Aligned(MermaidDocument document, int row, Dictionary<int, int> nodeOfRow, out (bool Row, List<int> Nodes) line) {
        SourceSpan value = Data<PreambleData>(document, row).Value;
        ReadOnlySpan<char> text = document.Text(value);
        line = (text.StartsWith("row"), []);
        bool first = true;
        foreach (Range range in text.SplitAny(' ', '\t')) {
            if (text[range].IsEmpty)
                continue;
            if (first) {
                first = false;
                continue;
            }

            if (document.FindId(text[range]) is var item && (item < 0 || !nodeOfRow.TryGetValue(item, out int node)))
                return Fail(document, new(value.Start + range.Start.Value, text[range].Length), DiagnosticCode.InvalidIdentifier);
            line.Nodes.Add(nodeOfRow[item]);
        }

        return true;
    }

    private static int Axis(char port, bool vertical) => vertical ? port == 'T' ? -1 : port == 'B' ? 1 : 0
        : port == 'L' ? -1 : port == 'R' ? 1 : 0;

    private static (string Text, List<PixelTextLine>? Runs) ReadLabel(MermaidDocument document, SourceSpan span, TextForm form, bool pixels, bool markdown, bool textIcon = false) {
        ReadOnlySpan<char> text = MermaidText.WithoutComments(document.Text(span)).Trim();
        bool quoted = (form & (TextForm.Quoted | TextForm.SingleQuoted)) != 0;
        if (!textIcon)
            LabelWarnings.Check(document, span, text, markdown || (form & TextForm.Markdown) != 0);
        if (text.IndexOf('\r') >= 0 || (quoted && text.IndexOf('\\') >= 0)
            || (pixels && text.Contains('\t'))) {
            var value = TextBufferWriter.Rent();
            try {
                for (int i = 0; i < text.Length; i++) {
                    char character = text[i];
                    if (character == '\r') {
                        if (i + 1 < text.Length && text[i + 1] == '\n')
                            i++;
                        character = '\n';
                    }
                    else if (quoted && character == '\\' && i + 1 < text.Length && (textIcon || text[i + 1] is '"' or '\'')) {
                        character = text[++i];
                        if (textIcon) {
                            character = character switch {
                                'b' => '\b',
                                'f' => '\f',
                                'n' => '\n',
                                'r' => '\r',
                                't' => '\t',
                                'v' => '\v',
                                '0' => '\0',
                                _ => character,
                            };
                        }
                    }
                    value.Write(pixels && character == '\t' ? ' ' : character);
                }
                return ReadLabelValue(value.WrittenSpan, form, pixels, markdown);
            }
            finally {
                TextBufferWriter.Return(value);
            }
        }
        return ReadLabelValue(MermaidLabelText.LineFeeds(text, dropBlankLines: true), form, pixels, markdown);
    }

    private static (string Text, List<PixelTextLine>? Runs) ReadLabelValue(ReadOnlySpan<char> text, TextForm form, bool pixels, bool markdown) {
        if ((form & TextForm.Markdown) != 0) {
            if (pixels) {
                string raw = text.ToString();
                if (!RichLabel.TryRead(raw, true, out List<PixelTextLine>? runs, out string plain))
                    return (plain, null);
                MermaidLabelText.SpaceTabs(runs);
                return (plain, runs);
            }
            return (MermaidText.Decode(WithoutMarkup(text, true)), null);
        }
        // Every label is markdown by default. One with math is not read so: markdown would take TeX's escapes for its own.
        if (markdown && MermaidLabelText.NeedsMarkup(text, true) && !MermaidLabelText.HasMath(text)) {
            if (!RichLabel.TryRead(text.ToString(), true, out List<PixelTextLine>? runs, out string plain))
                return (pixels ? plain.Replace('\t', ' ') : plain, null);
            if (!pixels)
                return (plain, null);
            MermaidLabelText.SpaceTabs(runs);
            return (plain, runs);
        }
        if (pixels && RichLabel.TryReadTags(text, sequence: false, out List<PixelTextLine>? tagged, out string drawn))
            return (drawn, tagged);
        // Without markdown, bare backticks are literal; only double-quoted backticks mark Markdown.
        string decoded = text.Length >= 2 && text[0] == '`' && text[^1] == '`' ? MermaidText.Decode(text) : Decode(text, unquote: false);
        return (pixels ? decoded.Replace('\t', ' ') : decoded, null);
    }

    private static List<PixelTextLine> PlainLines(string text) {
        var lines = new List<PixelTextLine>();
        foreach (Range range in text.AsSpan().Split('\n'))
            lines.Add(new([new(text[range])]));
        return lines;
    }

    private static ref T Data<T>(MermaidDocument document, int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];

    private static bool Fail(MermaidDocument document, SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        document.ErrorOnce(span, code, cap);
        return false;
    }
}
