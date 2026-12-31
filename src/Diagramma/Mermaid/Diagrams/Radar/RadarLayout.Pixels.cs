using System.Linq;
using Diagramma.Charts;

namespace Diagramma.Mermaid.Diagrams.Radar;

internal static partial class RadarLayout {
    /// <summary>A radar is a <see cref="ChartModel"/> with a series for each curve.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart, List<Axis> axes, Series[] series, string title, bool polygon, bool legend, int ticks, double minimum, double max,
        (float? AxisScale, float? LabelScale, float? Tension) factors, RadarCanvas? canvas) {
        var model = new ChartModel {
            Title = title,
            ShowLegend = legend,
            Rings = ticks,
            PolygonRings = polygon,
            Parts = new(),
            Look = new RadarLook {
                AxisScaleFactor = factors.AxisScale,
                AxisLabelFactor = factors.LabelScale,
                CurveTension = factors.Tension,
                Canvas = canvas,
                Range = (minimum, max),
                Paint = RadarConfiguration.RadarPaint(document, chart.Options),
            }
        };
        (model.XAxis.Scale, model.XAxis.Categories) = (ChartScale.Category, [.. axes.Select(static axis => axis.Label)]);
        (model.YAxis.Minimum, model.YAxis.Maximum) = max > minimum ? (minimum, max) : (Math.Min(minimum, max), Math.Min(minimum, max) + 1);
        model.Parts.AxisFirst = chart.Scene.PartCount;
        foreach (Axis axis in axes)
            chart.Scene.Part(ScenePartKind.Group, axis.Id, axis.Label, sourceSpan: axis.Span);
        // A radar with no curves is drawn on the same layout: a nameless series with no values gives the chart its axes
        // and draws nothing.
        if (series.Length == 0) {
            model.Plots.Add(new ChartSeries(Nothing(), PlotKind.Radar, null));
            model.Parts.Series.Add((-1, -1));
        }
        Dictionary<string, int>? entries = null;
        int[] rows = new int[axes.Count];
        foreach (Series curve in series) {
            if (curve.Values.IsEmpty) {
                // A curve left out for its value count has a legend row and nothing else.
                model.Plots.Add(new ChartSeries(Nothing(), PlotKind.Radar, curve.Name) { Ink = curve.Color.Rgb });
                model.Parts.Series.Add((-1, -1));
                continue;
            }
            int group = chart.Scene.Part(ScenePartKind.Group, string.Empty, curve.Name ?? string.Empty, sourceSpan: document.Row(curve.SourceRow).Span,
                ast: AstNames.On ? new("curve:", document.Text(document.Data<RadarIdentityData>(curve.SourceRow).Id).ToString()) : null);
            int first = chart.Scene.PartCount;
            // A keyed curve can be written in any order: each axis takes the entry the value reader took for it.
            int entry = document.Row(curve.SourceRow).FirstChild;
            if (entry >= 0 && document.Data<RadarValueData>(entry).Keyed) {
                KeyedRows(document, curve.SourceRow, axes, entries ??= new(StringComparer.Ordinal), rows);
            }
            else {
                for (int axis = 0; axis < rows.Length; axis++, entry = document.Row(entry).NextSibling)
                    rows[axis] = entry;
            }

            for (int axis = 0; axis < axes.Count; axis++)
                chart.Scene.Part(ScenePartKind.Node, string.Empty, axes[axis].Label, from: group, sourceSpan: document.Row(rows[axis]).Span);
            model.Plots.Add(new ChartSeries(ChartData.From(curve.Values), PlotKind.Radar, curve.Name) { Ink = curve.Color.Rgb, LineWidth = 2 });
            model.Parts.Series.Add((group, first));
        }
        ChartView.Draw(model, chart);
        // The nameless series only lays the axes out, and a curve left out only has its legend row: the chart model a host reads
        // has the curves that are drawn.
        for (int i = model.Plots.Count - 1; i >= 0; i--) {
            if (series.Length == 0 || series[i].Values.IsEmpty)
                model.Plots.RemoveAt(i);
        }

        return true;

        ChartData Nothing() {
            double[] none = new double[axes.Count];
            Array.Fill(none, double.NaN);
            return ChartData.From(none);
        }
    }
}
