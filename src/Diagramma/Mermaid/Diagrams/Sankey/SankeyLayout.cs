using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>
/// Sankey scene path: parse into a <see cref="MermaidDocument"/>, rank the nodes by their depth (<see cref="Diagramma.Charts.Content.FlowContent.Depths"/>), then draw each
/// node as an <see cref="Area"/> and each link as a filled <see cref="ScenePath"/>, with a numbered legend. Names are literal (no
/// entity decoding). Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class SankeyLayout {
    internal const int MinWidth = 20;

    private sealed class Node(string name, SourceSpan span, bool marked, bool markdown) {
        internal readonly string Name = name;
        internal readonly SourceSpan Span = span;
        /// <summary>Whether it is written as a markdown string, whose backticks its name keeps.</summary>
        internal readonly bool Marked = marked;
        /// <summary>Whether its label is markdown: written so, or under <c>markdownAlwaysOn</c>.</summary>
        internal readonly bool Markdown = markdown;
        internal double Incoming;
        internal double Outgoing;
        internal double Total => Math.Max(Incoming, Outgoing);
        internal double X;
        internal double Y;
        internal double Input;
        internal double Output;
    }

    private readonly record struct Flow(int From, int To, double Value, SourceSpan Span);

    internal static bool Arrange(MermaidDocument document, int width, CultureInfo? culture, out TextScene? scene) => Read(document, width, culture, null, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, options.Culture, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, CultureInfo? culture, PixelChart? chart, out TextScene? scene) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var flows = new List<Flow>();
        SourceSpan keyword = default;
        // Mermaid 13 counts nodes against maxNodes and links against maxEdges, refusing the first over each (diagram-sankey
        // parser/parser.ts node, addLink).
        int nodeBudget = chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes, linkBudget = chart?.Options.MaxEdges ?? MermaidLimits.MaxEdges;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.SankeyDiagram:
                    keyword = document.Data<SankeyDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.SankeyNode: {
                    if (nodes.Count >= nodeBudget)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(nodeBudget, "nodes", chart is not null));
                    ref SankeyNodeData data = ref document.Data<SankeyNodeData>(row);
                    LabelWarnings.CheckWritten(document, data.Name);
                    string written = NodeName(document, data.Name, data.Quoted);
                    string name = MermaidText.ReadBreaks(Flowchart.AgentflowLabelLines.WithoutBlankLines(written));
                    if (!ValidDiagramLabel(name, literal: true))
                        return document.Fail(data.Name, DiagnosticCode.InvalidLabelText);
                    // A quoted name in one pair of backticks is a markdown string (diagram-sankey parser.ts RE_IN_BACKTICKS); its id keeps them.
                    bool marked = data.Quoted && name is ['`', .. var inner, '`'] && !inner.Contains('`');
                    nodes.Add(new(name, data.Name, marked, marked || ThemeReader.MarkdownAlwaysOn(document) && !MermaidLabelText.IsUnderscoredName(name)));
                    AstNames.Tell(nodes[^1], written);
                    break;
                }
                case SyntaxKind.SankeyLink: {
                    if (flows.Count >= linkBudget)
                        return document.Fail(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(linkBudget, "links", chart is not null));
                    ref SankeyLinkData data = ref document.Data<SankeyLinkData>(row);
                    int a = document.Data<SankeyNodeData>(data.Source.Row).Ordinal;
                    int b = document.Data<SankeyNodeData>(data.Target.Row).Ordinal;
                    double value = double.IsFinite(data.Number) && data.Number >= 0 ? data.Number : 0;
                    nodes[a].Outgoing += value;
                    nodes[b].Incoming += value;
                    if (!double.IsFinite(nodes[a].Outgoing) || !double.IsFinite(nodes[b].Incoming))
                        return document.Fail(data.Value, DiagnosticCode.InvalidValue);
                    flows.Add(new(a, b, value, current.Span));
                    break;
                }
            }
        }

        if (flows.Count == 0)
            return document.Fail(keyword, DiagnosticCode.EmptyDiagram);
        if (chart is not null)
            return Draw(document, chart, nodes, flows) || document.Fail(keyword, DiagnosticCode.LayoutFailed);
        (string? linkColor, SourceSpan colorSpan, Dictionary<string, string> nodeColors) = SankeyConfiguration.SankeyColors(document);
        if (linkColor is not null || nodeColors.Count > 0)
            document.Report(DiagnosticSeverity.Info, colorSpan, DiagnosticCode.NotRendered);
        CultureInfo display = DisplayCulture.OrInvariant(culture);
        return (width >= MinWidth && (Network(document, nodes, flows, width, display, out scene) || Draw(document, nodes, flows, width, display, out scene)))
            || document.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Draw(MermaidDocument document, List<Node> nodes, List<Flow> flows, int width, CultureInfo culture, out TextScene? scene) {
        scene = null;
        var connections = new GraphConnection[flows.Count];
        for (int i = 0; i < flows.Count; i++)
            connections[i] = new(flows[i].From, flows[i].To);
        if (Diagramma.Charts.Content.FlowContent.Depths(nodes.Count, connections) is not int[] ranks)
            return false;
        int layers = 1;
        foreach (Flow flow in flows) {
            if (ranks[flow.From] >= ranks[flow.To])
                return false;
            layers = Math.Max(layers, ranks[flow.To] + 1);
        }

        int columns = Math.Min(width, 160);
        if (layers > columns / 5)
            return false;
        double[] totals = new double[layers];
        int[] counts = new int[layers];
        double maximum = 0;
        foreach (Node node in nodes)
            maximum = Math.Max(maximum, node.Total);
        if (maximum <= 0)
            return false;
        for (int i = 0; i < nodes.Count; i++) {
            totals[ranks[i]] += nodes[i].Total / maximum;
            counts[ranks[i]]++;
        }

        int plotHeight = Math.Clamp(columns / 3, 12, 40);
        double scale = double.MaxValue;
        for (int i = 0; i < layers; i++)
            plotHeight = Math.Max(plotHeight, counts[i] * 2);
        for (int i = 0; i < layers; i++) {
            if (totals[i] > 0)
                scale = Math.Min(scale, (plotHeight - counts[i] - 1) / totals[i]);
        }

        double[] positions = new double[layers];
        for (int i = 0; i < layers; i++)
            positions[i] = (plotHeight - ((totals[i] * scale) + counts[i] - 1)) / 2;
        (bool? showValues, string? prefix, string? suffix) = SankeyConfiguration.SankeyLabels(document);
        var legend = new List<(string Text, SceneStyle Style)>();
        for (int i = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            node.X = 1 + ((columns - 4.0) * ranks[i] / (layers - 1));
            node.Y = positions[ranks[i]];
            double size = node.Total / maximum * scale;
            positions[ranks[i]] += size + 1;
            node.Input = node.Y + ((node.Total - node.Incoming) / maximum * scale / 2);
            node.Output = node.Y + ((node.Total - node.Outgoing) / maximum * scale / 2);
            string text = showValues ?? true
                ? string.Create(culture, $"{i + 1}. {Shown(node)}: {prefix}{Diagramma.Charts.Content.FlowContent.SankeyTotal(node.Total, culture)}{suffix}")
                : string.Create(culture, $"{i + 1}. {Shown(node)}");
            if (!List(text, i))
                return false;
        }

        // The bands say neither which places a flow joins nor how much it carries: a row each, unless that is more than a drawing may hold.
        int places = legend.Count;
        foreach (Flow flow in flows) {
            if ((long)(plotHeight + 2 + legend.Count) * columns > CellSketch.MaxCells
                || !List(string.Create(culture, $"{Shown(nodes[flow.From])} → {Shown(nodes[flow.To])}: {prefix}{flow.Value:G}{suffix}"), flow.From)) {
                legend.RemoveRange(places, legend.Count - places);
                break;
            }
        }

        int height = plotHeight + 1 + legend.Count;
        // Up to the cell path's size limit, so that a column of a few thousand nodes draws, as in Mermaid 13.
        if ((long)height * columns > CellSketch.MaxCells)
            return false;
        var canvas = new CellCanvas(columns, height);
        foreach (Flow flow in flows) {
            Node from = nodes[flow.From];
            Node to = nodes[flow.To];
            double size = flow.Value / maximum * scale;
            var points = new ScenePoint[34];
            double left = from.X + 2;
            double right = to.X;
            for (int i = 0; i <= 16; i++) {
                double t = i / 16.0;
                double smooth = t * t * (3 - (2 * t));
                double midpoint = (left + right) / 2;
                double inverse = 1 - t;
                double x = (inverse * inverse * inverse * left) + (3 * inverse * t * midpoint) + (t * t * t * right);
                double y = from.Output + ((to.Input - from.Output) * smooth);
                points[i] = new(x, y);
                points[33 - i] = new(x, y + size);
            }

            canvas.Path(new(points, new() { Fill = TextColor.Of(ChartColors[flow.From % ChartColors.Length]) }, true,
                From: Shown(from), To: Shown(to), Value: flow.Value));
            from.Output += size;
            to.Input += size;
        }

        for (int i = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            var color = TextColor.Of(ChartColors[i % ChartColors.Length]);
            canvas.Area(new(node.X, node.Y, 2, node.Total / maximum * scale, Shown(node), Shown(node), node.Total, new() { Stroke = color, Fill = color }));
        }

        for (int i = 0; i < legend.Count; i++)
            canvas.Label(0, plotHeight + 1 + i, legend[i].Text, legend[i].Style);
        if (!canvas.TryBuild(out string cells))
            return false;
        scene = canvas.Scene(document.Source, cells);
        return true;

        bool List(string text, int color) {
            var wrapped = new List<string>();
            if (!Wrap(text, columns, wrapped))
                return false;
            foreach (string part in wrapped)
                legend.Add((part, new() { Color = TextColor.Of(ChartColors[color % ChartColors.Length]) }));
            return true;
        }
    }

    /// <summary>A node's name as a label: its entities read and its tags dropped, as the SVG and Mermaid 13's text draw it.</summary>
    private static string Shown(Node node) {
        string name = node.Marked ? node.Name[1..^1] : node.Name;
        if (node.Markdown && !MermaidLabelText.HasMath(name)
            && RichLabel.TryRead(Flowchart.AgentflowLabelLines.WithoutEnd(SyntaxReader.Folded(name)), markdown: true, out _, out string plain))
            return plain;
        return SyntaxReader.Folded(MermaidText.DecodeReferences(SyntaxReader.WithoutMarkup(name, markdown: false)));
    }

    /// <summary>
    /// A node's name as Mermaid's CSV reads it: a quoted name's <c>""</c> as <c>"</c>, CRLF as LF, and the source cleanup Mermaid runs
    /// first: directives removed wherever they stand, comment lines inside a quoted name removed, a style line's last <c>;</c> dropped.
    /// </summary>
    private static string NodeName(MermaidDocument document, SourceSpan span, bool quoted) {
        ReadOnlySpan<char> view = document.Text(span), written = document.AuthoredText.Slice(span.Start, span.Length);
        bool dropped = !view.SequenceEqual(written);
        if (!dropped && view.IndexOf("%%") < 0 && view.IndexOf('\r') < 0 && !(quoted && view.Contains("\"\"", StringComparison.Ordinal)))
            return view.ToString();
        TextBufferWriter builder = TextBufferWriter.Rent();
        try {
            bool lineStart = false;
            for (int at = 0; at < view.Length; at++) {
                ReadOnlySpan<char> rest = view[at..];
                if (rest.StartsWith("%%{") && rest[3..].IndexOf("}%%") is var close and >= 0) {
                    at += close + 5;
                    continue;
                }
                if (lineStart && quoted && rest.TrimStart(" \t").StartsWith("%%") && rest.IndexOf('\n') is var lineEnd and >= 0) {
                    at += lineEnd;
                    continue;
                }
                char value = view[at];
                lineStart = value == '\n';
                if ((dropped && value != written[at]) || (value == '\r' && at + 1 < view.Length && view[at + 1] == '\n'))
                    continue;
                if (quoted && value == '"' && at + 1 < view.Length && view[at + 1] == '"')
                    at++;
                builder.Write(value);
            }
            return builder.ToString();
        }
        finally {
            TextBufferWriter.Return(builder);
        }
    }
}
