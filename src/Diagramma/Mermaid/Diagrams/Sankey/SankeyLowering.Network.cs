using Diagramma.Charts;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>
/// The sankey diagram as text, as Mermaid 13 writes it (diagram-sankey ascii.ts and ascii/network.ts): a rail per node, left to
/// right in the order of its layer, headed by its name and total; then a row per flow, from its source's rail to its target's,
/// with its value on it. A name or value too wide for the asked width is keyed (<c>N1</c>, <c>L1</c>) and listed below. A network
/// wider than the cell path draws is drawn as the band chart instead, so a column of a few thousand nodes still draws.
/// </summary>
internal static partial class SankeyLowering {
    private static bool Network(MermaidDocument document, List<Node> nodes, List<Flow> flows, int width, CultureInfo culture, out TextScene? scene) {
        scene = null;
        var connections = new GraphConnection[flows.Count];
        for (int i = 0; i < flows.Count; i++)
            connections[i] = new(flows[i].From, flows[i].To);
        if (FlowContent.Depths(nodes.Count, connections) is not int[] ranks)
            return false;
        int layers = 1;
        foreach (Flow flow in flows)
            layers = Math.Max(layers, ranks[flow.To] + 1);
        FlowContent.Align(ranks, layers, connections, SankeyConfiguration.SankeyAlignment(document) ?? "justify");
        (bool? showValues, string? prefix, string? suffix) = SankeyConfiguration.SankeyLabels(document);
        prefix ??= string.Empty;
        suffix ??= string.Empty;
        string[] labels = new string[nodes.Count], values = new string[flows.Count];
        for (int i = 0; i < nodes.Count; i++)
            labels[i] = showValues ?? true ? Shown(nodes[i]) + " " + prefix + FlowContent.MermaidTotal(nodes[i].Total, culture) + suffix : Shown(nodes[i]);
        for (int i = 0; i < flows.Count; i++)
            values[i] = prefix + flows[i].Value.ToString("G", culture) + suffix;
        // Stations in layer order, then node order.
        int[] order = new int[nodes.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        Array.Sort(order, (a, b) => ranks[a] != ranks[b] ? ranks[a].CompareTo(ranks[b]) : a.CompareTo(b));
        int limit = Math.Max(width, SceneParser.MaxCellColumns);
        // Mermaid 13 keys the wide names and values only when the network is wider than asked.
        NetworkLayout? net = Layout(false);
        if (net is null || net.Width > width)
            net = Layout(true);
        if (net is null || net.Extent > limit || (long)net.Width * (net.HeadingRows + flows.Count + net.Legend.Count + 1) > CellSketch.MaxCells)
            return false;
        List<CellText.Item> items = CellText.Begin();
        int y = 0;
        for (int heading = 0; heading < net.HeadingRows; heading++, y++) {
            foreach (int node in order) {
                string[] lines = net.Lines[node];
                int line = heading - net.HeadingRows + lines.Length;
                if (line >= 0 && lines[line].Length > 0)
                    CellText.Label(items, net.X[node], y, lines[line]);
            }
        }
        var row = new StringBuilder();
        for (int link = 0; link < flows.Count; link++, y++) {
            int at = FlowRow(net, order, flows[link], link, row);
            CellText.Glyphs(items, 0, y, row.ToString());
            CellText.Label(items, at, y, net.Quantities[link]);
        }
        if (net.Legend.Count > 0)
            y++;
        foreach ((string key, string text) in net.Legend) {
            string indent = new(' ', key.Length + 2);
            bool first = true;
            foreach (Range range in text.AsSpan().Split('\n')) {
                CellText.Label(items, 0, y++, ((first ? key + "  " : indent) + text[range]).TrimEnd());
                first = false;
            }
        }
        return CellText.Build(items, document.SourceMemory, false, out scene);

        NetworkLayout? Layout(bool compact) {
            var legend = new List<(string, string)>();
            string Keyed(char kind, int index, string text) {
                string name = kind + (index + 1).ToString(CultureInfo.InvariantCulture);
                bool multiline = kind == 'L' && text.Contains('\n');
                if (!multiline && (!compact || name.Length >= CellText.Widest(text)))
                    return text;
                legend.Add((name, text));
                return name;
            }
            string[][] lines = new string[nodes.Count][];
            int[] widths = new int[nodes.Count], pitches = new int[nodes.Count], x = new int[nodes.Count], last = new int[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) {
                lines[i] = Keyed('N', i, labels[i]).Split('\n');
                widths[i] = 1;
                foreach (string line in lines[i])
                    widths[i] = Math.Max(widths[i], TerminalCells.Measure(line));
                pitches[i] = widths[i] + 1;
                last[i] = -1;
            }
            string[] quantities = new string[flows.Count];
            for (int i = 0; i < flows.Count; i++) {
                quantities[i] = Keyed('L', i, values[i]);
                pitches[flows[i].From] = Math.Max(pitches[flows[i].From], 5 + TerminalCells.Measure(quantities[i]));
                last[flows[i].From] = i;
                last[flows[i].To] = i;
            }
            int left = 0, right = 0, rows = 0, wide = 0;
            foreach ((string key, string text) in legend)
                wide = Math.Max(wide, key.Length + 2 + CellText.Widest(text));
            foreach (int node in order) {
                x[node] = left;
                right = left + widths[node];
                left += pitches[node];
                rows = Math.Max(rows, lines[node].Length);
                if (left > limit * 2L)
                    return null;
            }
            return new(lines, x, last, quantities, legend, right, Math.Max(right, wide), rows);
        }
    }

    private sealed record NetworkLayout(string[][] Lines, int[] X, int[] Last, string[] Quantities, List<(string Key, string Text)> Legend, int Width, int Extent, int HeadingRows);

    /// <summary>One flow's row (network.ts <c>flowRow</c>): only its two ends join a rail, and it crosses the rails between them.</summary>
    private static int FlowRow(NetworkLayout net, int[] order, Flow flow, int link, StringBuilder row) {
        row.Clear();
        int at = 0, quantity = TerminalCells.Measure(net.Quantities[link]);
        int end = 0;
        foreach (int node in order) {
            if (net.Last[node] < link)
                continue;
            int x = net.X[node], gap = x - end;
            end = x + 1;
            if (node == flow.From) {
                row.Append(' ', gap).Append(net.Last[node] == link ? '└' : '├').Append('─');
                at = row.Length;
                row.Append(' ', quantity);
                end += 1 + quantity;
            }
            else if (node == flow.To)
                row.Append('─', Math.Max(0, gap - 1)).Append('►').Append(net.Last[node] == link ? '┘' : '┤');
            else if (net.X[flow.From] < x && x < net.X[flow.To])
                row.Append('─', gap).Append('╪');
            else
                row.Append(' ', gap).Append('│');
        }
        return at;
    }
}
