using System.Linq;
using Diagramma.Charts;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

internal static partial class CartesianLowering {
    /// <summary>An xychart is a <see cref="ChartModel"/> with bars and lines, drawn as any other chart is.</summary>
    private static bool Draw(MermaidDocument document, PixelChart chart, List<Series> series, MermaidAxis xAxis, MermaidAxis yAxis, ReadOnlySpan<AxisSnapshot> history, bool horizontal, string? title) {
        CultureInfo culture = DisplayCulture.OrInvariant(chart.Options.Culture);
        if (!Range(series, yAxis, out double minimum, out double maximum, includeZero: false))
            return false;
        int count = series[0].Values.Length;
        bool categorical = xAxis.Categories is not null;
        double xMinimum = xAxis.Minimum ?? 1, xMaximum = xAxis.Maximum ?? count;
        var visibility = CartesianConfiguration.CartesianVisibility(document);
        var model = new ChartModel {
            Title = string.IsNullOrEmpty(title) ? chart.Caption : title,
            Horizontal = horizontal,
            // Mermaid 13 has one xychart layout in every theme; the theme picks only colours and fonts.
            CartesianFlags = CartesianFeatures.Source | CartesianFeatures.Modern
                | (visibility.ShowDataLabels is true ? CartesianFeatures.DataLabels : CartesianFeatures.None)
                | (visibility.OutsideDataLabels is true ? CartesianFeatures.OutsideDataLabels : CartesianFeatures.None),
            Typography = visibility.Typography,
            PlotReservedSpacePercent = visibility.PlotReservedSpacePercent,
            ShowTitle = visibility.ShowTitle ?? true,
            ShowLegend = visibility.ShowLegend ?? true
        };
        (model.XAxis.Title, model.YAxis.Title) = (xAxis.Title, yAxis.Title);
        model.XAxis.Hidden = visibility.XHidden;
        model.YAxis.Hidden = visibility.YHidden;
        (model.YAxis.Minimum, model.YAxis.Maximum, model.YAxis.Nice) = (minimum, maximum, false);
        model.YAxis.Ticks = ReferenceTicks(minimum, maximum, culture);
        ReadOnlyMemory<double> positions = default;
        // Mermaid 13 keeps a repeated category name as a slot of its own; each value keeps its own slot, so none hides another.
        string[]? categories = xAxis.Categories;
        if (categorical)
            (model.XAxis.Scale, model.XAxis.Categories) = (ChartScale.Category, categories);
        else {
            positions = Positions(count, xMinimum, xMaximum);
            if (xMinimum == xMaximum) {
                // A constant source domain maps every point to the center. Keep a
                // nonzero resolved scale for the shared chart and its inverse mapping.
                double padding = Math.Max(0.5, Math.Abs(xMinimum) * 0.1);
                double low = xMinimum - padding, high = xMaximum + padding;
                (model.XAxis.Minimum, model.XAxis.Maximum) = (double.IsFinite(low) ? low : xMinimum, double.IsFinite(high) ? high : xMaximum);
                model.XAxis.Ticks = [(xMinimum, xMinimum.ToString("G", culture))];
            }
            else {
                (model.XAxis.Minimum, model.XAxis.Maximum) = (xMinimum, xMaximum);
                model.XAxis.Ticks = ReferenceTicks(xMinimum, xMaximum, culture);
            }
        }
        AxisSnapshot finalAxis = AxisSnapshot.Of(xAxis);
        AxisSnapshot plottedAxis = new(categories, finalAxis.Minimum, finalAxis.Maximum);
        for (int index = 0; index < series.Count; index++) {
            Series item = series[index];
            bool historic = !history.IsEmpty && !history[index].SameData(finalAxis);
            ReadOnlyMemory<double> x = categorical || item.Values.Length == count ? positions : Positions(item.Values.Length, xMinimum, xMaximum);
            if (historic)
                x = history[index].PositionsOn(plottedAxis, item.Values.Length);
            int color = item.Color.Rgb;
            // Improve only our built-in modern palette. A source-derived palette or
            // a host-supplied list retains its exact authored colors, even if faint.
            if (item.Kind == SeriesKind.Line && chart.Options.Theme is { } lineTheme && ReferenceEquals(lineTheme.Series, DiagramTheme.Mermaid13.Series))
                color = VisibleLine(color, lineTheme.Background);
            var plot = new ChartSeries(categorical && !historic ? ChartData.From(item.Values) : ChartData.From(x, item.Values),
                item.Kind == SeriesKind.Bar ? ChartKind.Bars : ChartKind.Line, item.Name) {
                Color = color,
                // A singleton has no line segment, so retain one visible value mark.
                Marker = (item.Kind != SeriesKind.Line || item.Values.Length != 1) ? ChartMarker.None : ChartMarker.Automatic,
            };
            int group = chart.Scene.Part(ScenePartKind.Group, string.Empty, item.Name ?? string.Empty, sourceSpan: document.Row(item.SourceRow).Span);
            plot.SourceGroupPart = group;
            plot.SourcePartFirst = chart.Scene.PartCount;
            int point = 0;
            for (int child = document.Row(item.SourceRow).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                string? caption = null;
                CartesianValue value = new(new SyntaxNode(document, child));
                if (value.TryGetLabel(out CartesianValueLabel label)) {
                    caption = LabelMarkup.Decode(document, chart, document.Text(label.Node.Span));
                    if (!Label(document, label.TextSpan, caption, chart.Options.MaxLabelLength, true))
                        return false;
                }
                int part = chart.Scene.Part(ScenePartKind.Node, string.Empty, caption ?? item.Name ?? string.Empty, from: group, sourceSpan: document.Row(child).Span);
                if (!string.IsNullOrEmpty(caption) && point < item.Values.Length) {
                    double position = categorical && !historic ? point : x.Span[point];
                    model.Annotations.Add(new(position, item.Values.Span[point], caption) { SourcePart = part });
                }
                point++;
            }
            // xyChartLineWidth is in pixels; a scene line unit is 1.25 of them. Mermaid 13's indigo family (default, dark) draws 2.5 px.
            plot.LineWidth = (chart.Options.Theme?.XyChartLineWidth ?? chart.Options.Theme?.Tokens.XyChartLineWidth ?? 2) * 0.8f;
            model.Series.Add(plot);
        }
        try {
            (int width, int height) = CartesianConfiguration.CartesianSize(document, out bool authoredWidth);
            float? available = authoredWidth ? null : chart.Options.AvailableWidth;
            if (available.HasValue && model.Annotations.Count > 0) {
                float captionWidth = 0;
                for (int i = 0; i < model.Annotations.Count; i++)
                    captionWidth = MathF.Max(captionWidth, chart.Width(model.Annotations[i].Text));
                // Keep a readable intrinsic floor when point captions cannot share a narrow row.
                float floor = MathF.Min(width > 0 ? width : chart.Em(40), captionWidth * (horizontal ? 1 : model.Annotations.Count) + chart.Em(4));
                available = MathF.Max(available.Value, floor);
            }
            ChartView.Draw(model, chart, width, height, out int labels, available);
            for (int i = 0; i < model.Annotations.Count; i++) {
                ChartAnnotation note = model.Annotations[i];
                if (note.SourceLabelOmitted && chart.Scene.SourceSpanOf(note.SourcePart) is { } span)
                    WarnOnce(document, span, DiagnosticCode.NotRendered);
            }
            if (model.CartesianDataLabels && labels == 0 && series.Any(static item => item.Kind == SeriesKind.Bar)) {
                bool reported = false;
                foreach (Diagnostic diagnostic in document.Diagnostics)
                    reported |= diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == visibility.DataLabelSpan;
                if (!reported)
                    document.Report(DiagnosticSeverity.Warning, visibility.DataLabelSpan, DiagnosticCode.NotRendered,
                        "Bar value labels could not fit without overlap.".AsSpan(), default);
            }
            return true;
        }
        catch (ArgumentException) {
            // An axis whose ends are the wrong way around or too close to tell apart.
            return false;
        }
    }

    private static int VisibleLine(int color, int background) {
        double canvas = PixelChart.Luminance(background);
        if (Contrast(color) >= 3)
            return color;
        int target = PixelChart.ReadableContrast(background), best = target;
        float low = 0, high = 1;
        for (int i = 0; i < 8; i++) {
            float amount = (low + high) / 2;
            int candidate = (Mix(16, amount) << 16) | (Mix(8, amount) << 8) | Mix(0, amount);
            if (Contrast(candidate) >= 3) {
                best = candidate;
                high = amount;
            }
            else
                low = amount;
        }
        return best;

        int Mix(int shift, float amount) {
            int from = (color >> shift) & 255, to = (target >> shift) & 255;
            return (int)MathF.Round(from + ((to - from) * amount));
        }

        double Contrast(int candidate) {
            double ink = PixelChart.Luminance(candidate);
            return (Math.Max(ink, canvas) + 0.05) / (Math.Min(ink, canvas) + 0.05);
        }
    }

    private static double[] Positions(int count, double minimum, double maximum) {
        double[] positions = new double[count];
        for (int i = 0; i < count; i++)
            positions[i] = count == 1 ? minimum : CartesianPlot.Lerp(minimum, maximum, i / (double)(count - 1));
        return positions;
    }

    private static List<(double Value, string Label)>? ReferenceTicks(double minimum, double maximum, CultureInfo culture) {
        // A reversed axis carries the same ticks as its ascending domain.
        if (minimum > maximum)
            (minimum, maximum) = (maximum, minimum);
        double rough = (maximum - minimum) / 10;
        if (!(rough > 0) || !double.IsFinite(rough))
            return null;
        double power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        double factor = rough / power;
        double step = power * (factor >= Math.Sqrt(50) ? 10 : factor >= Math.Sqrt(10) ? 5 : factor >= Math.Sqrt(2) ? 2 : 1);
        if (!(step > 0) || !double.IsFinite(step))
            return null;
        double first = Math.Ceiling(minimum / step), last = Math.Floor(maximum / step);
        if (!double.IsFinite(first) || !double.IsFinite(last) || last - first > 20 || first == first + 1)
            return null;
        double inverse = 1 / step;
        var ticks = new List<(double Value, string Label)>();
        for (double i = first; i <= last; i++) {
            double value = step < 1 && double.IsFinite(inverse) ? i / inverse : i * step;
            value = value == 0 ? 0 : value;
            ticks.Add((value, value.ToString("G", culture)));
        }
        return ticks;
    }
}
