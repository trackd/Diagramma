using System.Numerics;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Node = Diagramma.Layout.Cells.GraphLayout.Node;

namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>
/// Treemap scene path: parse into a <see cref="MermaidDocument"/>, sum the leaves into their sections, then split the plot into
/// nested tiles. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class TreemapLayout {
    internal const int MaxItems = MermaidLimits.MaxNodes;
    internal const int MaxDepth = MermaidLimits.MaxDepth;
    internal const int MinWidth = 12;

    private sealed class Entry(int parent, double? value) {
        internal readonly int Parent = parent;
        internal readonly double? Value = value;
        internal int First = -1;
        internal int Last = -1;
        internal int Next = -1;
        internal double Total;
    }

    internal static bool Arrange(MermaidDocument document, int width, CultureInfo? culture, out TextScene? scene) => Read(document, width, culture, null, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        TreemapConfiguration.TreemapMetrics geometry = TreemapConfiguration.TreemapGeometry(document);
        // Without a theme, the default theme's colours.
        var chart = new PixelChart(options with { Margin = geometry.Margin ?? options.Margin, Theme = options.Theme ?? DiagramTheme.Mermaid12 }, caption);
        bool drawn = Read(document, 80, options.Culture, chart, out _, geometry);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, CultureInfo? culture, PixelChart? chart, out TextScene? scene, TreemapConfiguration.TreemapMetrics geometry = default) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var entries = new List<Entry>();
        var rows = new List<int>();
        StyleRegistry? styles = null;
        string? title = null;
        // Pixels read labels as Mermaid 13's treemap does (layout/text.ts readTreemapLabel): tags draw, a written \n breaks
        // the line, and a markdown string, or every label under markdownAlwaysOn, is markdown.
        bool markdown = chart is not null && ThemeReader.MarkdownAlwaysOn(document);
        List<PixelTextLine>? titleRuns = null;
        List<(List<PixelTextLine>? Runs, string? Key)>? labelRuns = chart is null ? null : [];
        int firstRoot = -1;
        int lastRoot = -1;
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.TreemapDiagram:
                    keyword = document.Data<TreemapDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.StyleClassDefinition: {
                    // A classDef with no styles, or one that took the next line (which the parser warned about), defines
                    // nothing Mermaid can draw.
                    ref StyleStatementData statement = ref document.Data<StyleStatementData>(row);
                    SourceSpan value = statement.Value;
                    if (value.IsEmpty || document.Text(SourceSpan.FromBounds(current.Span.Start, value.Start)).ContainsAny('\n', '\r'))
                        break;
                    // Mermaid hands the styles to CSS, which drops what it cannot read: the class then styles nothing.
                    if (!(styles ??= new(chart is not null, readFillOpacity: chart is not null, hostEntries: chart?.Options.MaxStyleEntries)).Define(document.Text(statement.Targets), document.Text(value))) {
                        if (styles.LimitExceeded)
                            return document.FailOnce(current.Span, DiagnosticCode.StyleLimitExceeded, styles.Over);
                        document.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.InvalidStyle);
                        break;
                    }
                    break;
                }
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    if (chart is not null) {
                        (title, titleRuns) = MermaidLabelText.Read(document, text, markdown);
                    }
                    else {
                        LabelWarnings.CheckWritten(document, text);
                        title = LabelMarkup.Decode(document, null, document.Text(text));
                    }
                    if (!ValidDiagramLabel(title))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.TreemapItem: {
                    if (nodes.Count >= (chart?.Options.MaxNodes ?? MaxItems))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart?.Options.MaxNodes ?? MaxItems, "items", chart is not null));
                    ref TreemapItemData data = ref document.Data<TreemapItemData>(row);
                    List<PixelTextLine>? runs = null;
                    string label;
                    if (chart is not null) {
                        (label, runs) = MermaidLabelText.Read(document, data.Label, markdown);
                    }
                    else {
                        bool quoted = MermaidLabelText.IsQuoted(document, data.Label, single: true);
                        LabelWarnings.CheckWritten(document, data.Label, document.Text(data.Label), quoted);
                        label = LabelMarkup.Decode(document, null, document.Text(data.Label), quoted: quoted);
                    }
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
                    int depth = 0;
                    for (int ancestor = data.ParentOrdinal; ancestor >= 0; ancestor = entries[ancestor].Parent)
                        depth++;
                    // A row may sit as deep as the limit under a top one, and no deeper (core limits checkDepth).
                    if (depth > (chart?.Options.MaxDepth ?? MaxDepth))
                        return document.FailOnce(current.Span, DiagnosticCode.NestingTooDeep, Cap.Depth(chart?.Options.MaxDepth ?? MaxDepth, "Items", chart is not null));
                    var node = new Node("$tree" + nodes.Count) {
                        Label = label,
                        Parent = data.ParentOrdinal,
                        SourceSpan = current.Span,
                        Ast = !AstNames.On || document.Text(data.Label).SequenceEqual(label) ? null : new("node:", document.Text(data.Label).ToString())
                    };
                    if (!data.Class.IsEmpty)
                        node.Classes = [document.Text(data.Class).ToString()];
                    int index = entries.Count;
                    // Mermaid's layout sums values with `+value || 0`: a value that is not a number takes no area.
                    var entry = new Entry(data.ParentOrdinal, data.HasValue ? (double.IsNaN(data.Number) ? 0 : data.Number) : null);
                    if (data.ParentOrdinal >= 0) {
                        Entry container = entries[data.ParentOrdinal];
                        if (container.First < 0)
                            container.First = index;
                        else
                            entries[container.Last].Next = index;
                        container.Last = index;
                    }
                    else {
                        if (firstRoot < 0)
                            firstRoot = index;
                        else
                            entries[lastRoot].Next = index;
                        lastRoot = index;
                    }

                    entries.Add(entry);
                    nodes.Add(node);
                    // A section's colour is keyed by its name as written (layout.ts sectionOf colorKey).
                    labelRuns?.Add((runs, document.Text(data.Label).SequenceEqual(label) ? null : document.Text(data.Label).ToString()));
                    rows.Add(row);
                    break;
                }
            }
        }

        if (entries.Count == 0 && chart is null)
            return SceneComposer.TitleAlone(document, title, keyword, width, out scene);
        for (int i = entries.Count - 1; i >= 0; i--) {
            Entry entry = entries[i];
            if (entry.Value is { } value) {
                entry.Total = value;
            }
            else if (entry.First < 0) {
                // Mermaid keeps a section with no item: its total is 0, so it takes no area.
                entry.Total = 0;
            }
            else {
                for (int child = entry.First; child >= 0; child = entries[child].Next)
                    entry.Total += entries[child].Total;
            }

            if (!double.IsFinite(entry.Total))
                return document.FailOnce(document.Row(rows[i]).Span, DiagnosticCode.InvalidValue);
        }

        double maximum = 0;
        for (int root = firstRoot; root >= 0; root = entries[root].Next)
            maximum = Math.Max(maximum, entries[root].Total);
        // Without an area Mermaid 13's text is its list alone.
        if (maximum <= 0 && chart is null && !LabelWarnings.t_text)
            return document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        styles?.Apply(nodes, includeDefault: false);
        if (chart is not null)
            return Draw(chart, title, titleRuns, nodes, labelRuns!, entries, geometry, TreemapConfiguration.TreemapPaint(document, chart.Options));
        return (width >= MinWidth && Draw(document, title, nodes, entries, firstRoot, width, DisplayCulture.OrInvariant(culture), out scene)) || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }
}
