using Diagramma.Charts;

namespace Diagramma.Mermaid.Diagrams.Pie;

internal static partial class PieLayout {
    /// <summary>A pie is a <see cref="ChartModel"/>, with its percentages on the slices that have room and a legend to the right.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart, List<(string Label, double Value, SourceSpan Span)> slices, bool showData, string? title,
        List<List<PixelTextLine>?>? labels, List<PixelTextLine>? titleRuns) {
        (float hole, float textPosition, string legendPosition, string highlight) = PieConfiguration.PieOptions(document);
        // Mermaid 13 draws the slice `highlightSlice` names opaque and scaled 1.05 about the centre; `hover` draws nothing extra
        // (packages/diagram-pie/src/render/render.ts:94-107, layout/layout.ts:124).
        int highlighted = -1;
        string[] names = new string[slices.Count];
        double[] values = new double[slices.Count];
        bool find = highlight.Length > 0 && highlight != "hover";
        for (int i = 0; i < names.Length; i++) {
            (names[i], values[i], _) = slices[i];
            if (find && highlighted < 0 && names[i] == highlight)
                highlighted = i;
        }
        var model = new ChartModel {
            Title = title,
            ShowValues = showData,
            InnerRadius = hole,
            Parts = new(),
            Look = new PieLook {
                Title = titleRuns,
                Labels = labels,
                TextPosition = textPosition,
                LegendPosition = legendPosition,
                Highlight = highlighted,
                Opacity = PieConfiguration.PieOpacity(document, chart.Options),
                Paint = PieConfiguration.PiePaint(document, chart.Options),
            }
        };
        (model.XAxis.Scale, model.XAxis.Categories) = (ChartScale.Category, names);
        int first = chart.Scene.PartCount;
        foreach ((string Label, double Value, SourceSpan Span) slice in slices)
            chart.Scene.Part(ScenePartKind.Node, string.Empty, slice.Label, sourceSpan: slice.Span, ast: AstNames.On ? new("slice:", AstNames.Written(slice.Span)!) : null);
        model.Plots.Add(new ChartSeries(ChartData.From(values), PlotKind.Pie));
        model.Parts.Series.Add((-1, first));
        ChartView.Draw(model, chart);
        return true;
    }
}
