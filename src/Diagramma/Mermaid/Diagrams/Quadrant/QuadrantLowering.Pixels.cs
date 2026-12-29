using Diagramma.Charts;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

internal static partial class QuadrantLowering {
    /// <summary>A point's name without the quotes and backticks around it.</summary>
    private static string Written(ReadOnlySpan<char> name) => (name is ['"', '`', .. var marked, '`', '"'] ? marked : name is ['"', .. var quoted, '"'] ? quoted : name).ToString();

    private static bool Draw(MermaidDocument document, PixelChart chart, string? title, string[] quadrants, string xLow, string xHigh, string yLow, string yHigh, List<(string Label, double X, double Y)> points, List<int> pointRows, Point[] styles, QuadrantMetrics? metrics) {
        var content = new QuadrantContent { XAxis = (xLow, xHigh), YAxis = (yLow, yHigh), Look = new() { Metrics = metrics }, Parts = new() };
        for (int i = 0; i < 4; i++)
            content.Quarters[i] = quadrants[i];
        for (int i = 0; i < points.Count; i++)
            content.Items.Add(new QuadrantItem(points[i].Label, points[i].X, points[i].Y) { Color = styles[i].Color, Stroke = styles[i].Stroke, Radius = styles[i].Radius, StrokeWidth = styles[i].Width });
        Buffer16<SourceSpan?> quadrantSpansBuffer = default;
        Span<SourceSpan?> quadrantSpans = quadrantSpansBuffer[..4];
        quadrantSpans.Clear();
        foreach (var label in document.Descendants<QuadrantLabel>())
            quadrantSpans[label.Index - 1] = label.Node.Span;
        content.Parts.AxisFirst = chart.Scene.PartCount;
        for (int i = 0; i < 4; i++)
            chart.Scene.Part(ScenePartKind.Group, string.Empty, quadrants[i], sourceSpan: quadrantSpans[i], ast: !AstNames.On ? null : quadrantSpans[i] is null ? AstName.None : new("q:", Number: i + 1));
        int first = chart.Scene.PartCount;
        for (int i = 0; i < points.Count; i++)
            chart.Scene.Part(ScenePartKind.Node, string.Empty, points[i].Label, sourceSpan: document.Row(pointRows[i]).Span, ast: AstNames.On ? new("pt:", Written(document.Text(document.Data<QuadrantPointData>(pointRows[i]).Name).Trim())) : null);
        ChartView view = ChartView.Draw(new ChartModel { Title = title, Content = content }, chart);
        foreach (ChartShape shape in view.ContentShapes)
            chart.Scene.Area(first + shape.Index, shape.Min, shape.Max);
        return true;
    }
}
