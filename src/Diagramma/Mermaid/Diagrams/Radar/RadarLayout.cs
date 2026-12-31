using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>
/// Radar scene path: parse into a <see cref="MermaidDocument"/>, resolve each curve's values against the axes, then write the
/// cells as Mermaid 13's table (RadarLayout.Table.cs) or draw the pixel chart. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class RadarLayout {
    /// <summary>Mermaid's <c>MAX_TICKS</c>: more rings are clamped, with a warning.</summary>
    internal const int MaxTicks = 32;

    private readonly record struct Axis(string Id, string Label, SourceSpan Span);

    internal static bool Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, out TextScene? scene) => Read(document, width, culture, null, out scene, caption);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, options.Culture, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, CultureInfo? culture, PixelChart? chart, out TextScene? scene, string? caption = null) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        var axes = new List<Axis>();
        var curves = new List<(string Label, int Row)>();
        string title = "";
        bool polygon = false;
        bool legend = true;
        int ticks = 5;
        double minimum = 0;
        double? maximum = null;
        SourceSpan keyword = default;
        // Axes and curves count together against the node budget, Mermaid 13's maxNodes (limits.spec.ts): the first over it is
        // refused at its entry.
        int budget = chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.RadarDiagram:
                    keyword = document.Data<RadarDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    LabelWarnings.CheckWritten(document, text);
                    title = LabelMarkup.Decode(document, chart, document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.RadarAxis: {
                    if (axes.Count + curves.Count >= budget)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(budget, "axes and curves", chart is not null));
                    if (!Label(document, chart, row, out string id, out string label))
                        return false;
                    axes.Add(new(id, label, current.Span));
                    break;
                }
                case SyntaxKind.RadarCurve: {
                    if (axes.Count + curves.Count >= budget)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(budget, "axes and curves", chart is not null));
                    if (!Label(document, chart, row, out _, out string label))
                        return false;
                    curves.Add((label, row));
                    break;
                }
                case SyntaxKind.RadarOption: {
                    ref RadarOptionData data = ref document.Data<RadarOptionData>(row);
                    switch (data.Kind) {
                        case RadarOptionKind.Min:
                            minimum = data.Number;
                            break;
                        case RadarOptionKind.Max:
                            maximum = data.Number;
                            break;
                        case RadarOptionKind.Ticks:
                            if (data.Number < 0 || double.IsNaN(data.Number))
                                return document.Fail(data.Value, DiagnosticCode.ValueOutOfRange);
                            if (data.Number > MaxTicks)
                                document.Report(DiagnosticSeverity.Warning, data.Value, DiagnosticCode.ValueOutOfRange);
                            // Mermaid draws ⌈ticks⌉ rings, ring k at k/ticks of the radius; whole rings are evenly spaced here.
                            if (data.Number != Math.Floor(data.Number) && data.Number < MaxTicks)
                                document.Report(DiagnosticSeverity.Warning, data.Value, DiagnosticCode.NotRendered);
                            ticks = (int)Math.Ceiling(Math.Min(data.Number, MaxTicks));
                            break;
                        case RadarOptionKind.Graticule:
                            polygon = document.Text(data.Value) is "polygon";
                            break;
                        case RadarOptionKind.ShowLegend:
                            legend = document.Text(data.Value) is "true";
                            break;
                    }

                    break;
                }
            }
        }

        if (axes.Count == 0 && chart is null)
            return SceneComposer.TitleAlone(document, title, keyword, width, out scene);
        var series = new List<Series>();
        // Mermaid's default max is the largest value written, whatever min is.
        double highest = double.NegativeInfinity;
        bool unknownReported = false, drawn = false;
        Dictionary<string, int>? entries = null;
        for (int c = 0; c < curves.Count; c++) {
            int curve = curves[c].Row;
            int first = document.Row(curve).FirstChild;
            double[]? values = first >= 0 && document.Data<RadarValueData>(first).Keyed
                ? Keyed(document, curve, axes, entries ??= new(StringComparer.Ordinal), ref unknownReported)
                : Positional(document, curve, axes.Count);
            if (values is null) {
                if (first >= 0 && document.Data<RadarValueData>(first).Keyed)
                    return document.Fail(document.Row(curve).Span, DiagnosticCode.InvalidCurve);
                // Mermaid's layout leaves out a positional curve whose value count is not the axis count.
                SourceSpan span = document.Row(curve).Span;
                bool reported = false;
                foreach (Diagnostic diagnostic in document.Diagnostics)
                    reported |= diagnostic.Code == DiagnosticCode.InvalidCurve && diagnostic.Span == span;
                if (!reported)
                    document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.InvalidCurve);
                // It keeps its legend row (diagram-radar layout.ts): a curve with no values here.
                if (chart is not null)
                    series.Add(new(SeriesKind.Line, curves[c].Label, default, TextColor.Of(chart.RadarColor(c))) { SourceRow = curve });
                continue;
            }
            drawn = true;
            foreach (double value in values)
                highest = Math.Max(highest, value);
            series.Add(new(SeriesKind.Line, curves[c].Label, values, TextColor.Of(chart is null ? ChartColors[c % ChartColors.Length] : chart.RadarColor(c))) { SourceRow = curve });
        }

        double max = maximum ?? (!drawn ? minimum + 1 : highest);
        if (!double.IsFinite(max - minimum))
            return document.Fail(keyword, DiagnosticCode.InvalidValue);
        // With no range Mermaid draws every curve at the centre; see ChartView.RadarShare.
        if (drawn && max == minimum)
            document.Report(DiagnosticSeverity.Warning, keyword, DiagnosticCode.InvalidValue);
        if (chart is not null)
            return Draw(document, chart, axes, [.. series], title, polygon, legend, ticks, minimum, max, RadarConfiguration.RadarFactors(document), RadarConfiguration.RadarCanvas(document));
        // The chart's own title, else the front matter's.
        return Table(document, axes, series, title.Length > 0 || string.IsNullOrWhiteSpace(caption) ? title : caption, minimum, max, width, DisplayCulture.OrInvariant(culture), out scene);
    }

    /// <summary>Positional values as written, or null when their count is not the axis count.</summary>
    private static double[]? Positional(MermaidDocument document, int curve, int axes) {
        int count = 0;
        for (int child = document.Row(curve).FirstChild; child >= 0; child = document.Row(child).NextSibling)
            count++;
        if (count != axes)
            return null;
        double[] values = new double[axes];
        count = 0;
        for (int child = document.Row(curve).FirstChild; child >= 0; child = document.Row(child).NextSibling)
            values[count++] = document.Data<RadarValueData>(child).Number;
        return values;
    }

    /// <summary>
    /// Mermaid's <c>computeCurveEntries</c>: for each axis in order, the first entry that names it. An entry that names no
    /// axis is ignored with one warning for the diagram; null when an axis has no entry.
    /// </summary>
    private static double[]? Keyed(MermaidDocument document, int curve, List<Axis> axes, Dictionary<string, int> entries, ref bool unknownReported) {
        double[] values = new double[axes.Count];
        int[] rows = new int[axes.Count];
        if (!KeyedRows(document, curve, axes, entries, rows))
            return null;
        for (int i = 0; i < rows.Length; i++)
            values[i] = document.Data<RadarValueData>(rows[i]).Number;
        if (unknownReported)
            return values;
        // The axes' ids, by the entry rows that name them: a key no axis has is the one that names no axis.
        entries.Clear();
        foreach (Axis axis in axes)
            entries.TryAdd(axis.Id, 0);
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> named = entries.GetAlternateLookup<ReadOnlySpan<char>>();
        for (int child = document.Row(curve).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
            ref RadarValueData value = ref document.Data<RadarValueData>(child);
            if (!value.Keyed || named.ContainsKey(document.Text(value.Key)))
                continue;
            document.Report(DiagnosticSeverity.Warning, value.Key, DiagnosticCode.InvalidAxis);
            unknownReported = true;
            break;
        }
        return values;
    }

    /// <summary>
    /// For each axis in order, the row of the first keyed entry of <paramref name="curve"/> that names it, in one pass over the
    /// entries and one over the axes; false when an axis has none.
    /// </summary>
    private static bool KeyedRows(MermaidDocument document, int curve, List<Axis> axes, Dictionary<string, int> entries, Span<int> rows) {
        entries.Clear();
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> first = entries.GetAlternateLookup<ReadOnlySpan<char>>();
        for (int child = document.Row(curve).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
            ref RadarValueData value = ref document.Data<RadarValueData>(child);
            if (value.Keyed)
                first.TryAdd(document.Text(value.Key), child);
        }
        for (int i = 0; i < rows.Length; i++) {
            if (!entries.TryGetValue(axes[i].Id, out rows[i]))
                return false;
        }
        return true;
    }

    private static bool Label(MermaidDocument document, PixelChart? chart, int row, out string id, out string label) {
        ref RadarIdentityData data = ref document.Data<RadarIdentityData>(row);
        id = document.Text(data.Id).ToString();
        if (data.HasLabel)
            LabelWarnings.CheckWritten(document, data.Label);
        label = data.HasLabel ? LabelMarkup.Decode(document, chart, MermaidText.UnescapeLangium(MermaidLabelText.LineFeeds(MermaidText.WithoutComments(document.Text(data.Label)), dropBlankLines: true), stackalloc char[128], lineFeeds: true, writtenBreaks: true), unquote: false, quoted: true) : id;
        return ValidDiagramLabel(label) || document.Fail(data.HasLabel ? data.Label : data.Id, DiagnosticCode.InvalidLabelText);
    }
}
