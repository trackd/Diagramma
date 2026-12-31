using Diagramma.Charts;
using Node = Diagramma.Layout.Cells.GraphLayout.Node;

namespace Diagramma.Mermaid.Diagrams.Treemap;

internal static partial class TreemapLayout {
    /// <summary>A treemap is a <see cref="TreeContent"/>: the entries' totals are added up there as they are here.</summary>
    private static bool Draw(PixelChart chart, string? title, List<PixelTextLine>? titleRuns, List<Node> nodes, List<(List<PixelTextLine>? Runs, string? Key)> labelRuns, List<Entry> entries, TreemapConfiguration.TreemapMetrics geometry, TreemapPaint? paint) {
        var content = new TreeContent {
            Look = new() {
                Padding = geometry.Padding, // 0 is 13.0.0's canvas of 960 by 500 (layout/metrics.ts `fallbackWidth`).
                NodeWidth = geometry.NodeWidth is 0 ? 96 : geometry.NodeWidth,
                NodeHeight = geometry.NodeHeight is 0 ? 50 : geometry.NodeHeight,
                ShowValues = geometry.ShowValues,
                ValueFormat = geometry.ValueFormat ?? TreemapValueFormat.Default,
                Paint = paint,
            },
        };
        for (int i = 0; i < nodes.Count; i++)
            content.Items.Add(new TreeItem(nodes[i].Label, entries[i].Parent, entries[i].Value ?? 0) { Style = nodes[i].Style, Runs = labelRuns[i].Runs, Key = labelRuns[i].Key });
        var view = ChartView.Draw(new ChartModel { Title = title, TitleRuns = titleRuns, Content = content }, chart);
        int firstPart = -1;
        for (int i = 0; i < nodes.Count; i++) {
            Node node = nodes[i];
            // An item written without a value is a section, even with nothing in it.
            int part = chart.Scene.Part(entries[i].First >= 0 || entries[i].Value is null ? ScenePartKind.Group : ScenePartKind.Node, node.Id, node.Label,
                from: node.Parent < 0 ? -1 : firstPart + node.Parent, sourceSpan: node.SourceSpan, ast: node.Ast);
            if (firstPart < 0)
                firstPart = part;
        }
        foreach (ChartShape shape in view.ContentShapes)
            chart.Scene.Area(firstPart + shape.Index, shape.Min, shape.Max);
        return true;
    }
}
