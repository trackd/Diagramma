using System.Linq;
using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;
using static Diagramma.Rendering.Scenes.SceneComposer;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>
/// XY chart scene path: parse into a <see cref="MermaidDocument"/>, apply the axis statements (pixel data variants replace
/// one another; title-only statements keep data), then draw bars and lines with tick labels, categories, axis titles and a legend,
/// vertical or horizontal. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class CartesianLayout {
    internal const int MaxSeries = 8;
    internal const int MaxPoints = 64;

    private sealed class MermaidAxis {
        internal string? Title;
        internal string[]? Categories;
        /// <summary>In cells, where <see cref="Categories"/> are as written: the label that each one draws.</summary>
        internal Dictionary<string, string>? CategoryLabels;
        internal double? Minimum;
        internal double? Maximum;
    }

    /// <summary>Draws the parsed rows in pixels using the host item budget; cell limits remain separate.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, chart);
        if (drawn && options.Theme?.XyChartBackground is { } canvas)
            chart.Scene.Backdrop(chart.Size, canvas);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, PixelChart chart) {
        AxisHistory history = default;
        try {
            return Read(document, chart, ref history);
        }
        finally {
            history.Dispose();
        }
    }

    /// <summary>Reads the rows for the pixel chart. The text drawing has a reader of its own (CartesianLayout.Text.cs).</summary>
    private static bool Read(MermaidDocument document, PixelChart chart, ref AxisHistory history) {
        // The data points of every plot count against the node limit, and nothing else does: neither the categories of an axis
        // nor the plots themselves (Mermaid 13 limits.spec.ts).
        int nodes = 0;
        int maximum = chart.Options.MaxNodes;
        int labelMaximum = chart.Options.MaxLabelLength;
        var series = new List<Series>();
        var xAxis = new MermaidAxis();
        var yAxis = new MermaidAxis();
        bool? horizontal = null;
        string? title = null;
        SourceSpan keyword = default;
        SourceSpan xAxisSpan = default;
        // Holds a label read without its gaps until it is decoded.
        Buffer128<char> scratchBuffer = default;
        Span<char> scratch = scratchBuffer;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.CartesianDiagram:
                    keyword = document.Data<CartesianDiagramData>(row).Keyword;
                    SourceSpan orientation = document.Data<CartesianDiagramData>(row).Orientation;
                    if (!orientation.IsEmpty)
                        horizontal = document.Text(orientation).SequenceEqual("horizontal");
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    title = Read(document, chart, text, scratch);
                    if (!Label(document, text, title, labelMaximum, true))
                        return false;
                    break;
                }
                case SyntaxKind.CartesianAxis: {
                    ref CartesianAxisData data = ref document.Data<CartesianAxisData>(row);
                    MermaidAxis axis = data.Axis == CartesianAxisKind.X ? xAxis : yAxis;
                    AxisSnapshot before = AxisSnapshot.Of(axis);
                    if (data.Axis == CartesianAxisKind.X)
                        xAxisSpan = current.Span;
                    axis.Title = null;
                    if (data.HasTitle) {
                        axis.Title = Read(document, chart, data.Title, scratch);
                        if (!Label(document, data.Title, axis.Title, labelMaximum, true))
                            return false;
                    }

                    if (data.Form == CartesianAxisForm.Range) {
                        axis.Categories = null;
                        axis.Minimum = data.MinimumValue;
                        axis.Maximum = data.MaximumValue;
                    }
                    else if (data.Form == CartesianAxisForm.Categories) {
                        (axis.Minimum, axis.Maximum) = (null, null);
                        var labels = new List<string>();
                        for (int child = current.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                            string value = Read(document, chart, document.Row(child).Span, scratch);
                            if (!Label(document, document.Row(child).Span, value, labelMaximum, true))
                                return false;
                            labels.Add(value);
                        }

                        axis.Categories = [.. labels];
                    }

                    if (data.Axis == CartesianAxisKind.X && data.Form != CartesianAxisForm.TitleOnly)
                        history.Change(before, AxisSnapshot.Of(axis), series.Count);

                    break;
                }
                case SyntaxKind.CartesianSeries: {
                    ref CartesianSeriesData data = ref document.Data<CartesianSeriesData>(row);
                    string? name = data.HasName ? Read(document, chart, data.Name, scratch) : null;
                    if (name is not null && !Label(document, data.Name, name, labelMaximum, true))
                        return false;
                    var values = new List<double>();
                    for (int child = current.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                        if (!NodeRoom(document, document.Row(child).Span, ref nodes, maximum))
                            return false;
                        values.Add(document.Data<CartesianValueData>(child).Number);
                    }

                    ReadOnlyMemory<double> plotted = values.ToArray();
                    if (xAxis.Categories is { } categories) {
                        if (plotted.Length < categories.Length)
                            WarnOnce(document, current.Span, DiagnosticCode.MissingSeriesValues);
                        if (plotted.Length > categories.Length)
                            plotted = plotted[..categories.Length];
                    }
                    else if (xAxis.Minimum is null)
                        (xAxis.Minimum, xAxis.Maximum) = (1, plotted.Length);
                    history.Plot(AxisSnapshot.Of(xAxis));
                    series.Add(new(data.Kind == CartesianSeriesKind.Bar ? SeriesKind.Bar : SeriesKind.Line, name, plotted, TextColor.Of(chart.PlotColor(series.Count))) { SourceRow = row });
                    break;
                }
            }
        }

        if (series.Count == 0)
            return document.Fail(keyword, DiagnosticCode.EmptyDiagram);
        if (string.IsNullOrEmpty(title) && chart.Caption is { } caption && document.TryGetFrontMatter(out FrontMatter matter)
            && !Label(document, matter.TitleSpan, caption, labelMaximum, true))
            return false;
        if (xAxis.Categories is { Length: 0 })
            return document.Fail(keyword, DiagnosticCode.InvalidSeries);
        if (history.Differs(AxisSnapshot.Of(xAxis)))
            WarnOnce(document, xAxisSpan, DiagnosticCode.PlotBeforeAxis);
        bool? configured = CartesianConfiguration.CartesianHorizontal(document);
        return Draw(document, chart, series, xAxis, yAxis, history.Axes, horizontal ?? configured ?? false, title) || document.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    /// <summary>The text of a title, a name or a category, less its gaps and the blank lines between its lines (core text/label-source.ts).</summary>
    private static string Read(MermaidDocument document, PixelChart? chart, SourceSpan span, Span<char> scratch, bool fold = true) =>
        LabelMarkup.Decode(document, chart, Flowchart.AgentflowLabelLines.Read(TextGaps.Text(document, span, scratch)), fold: fold,
            quoted: MermaidLabelText.IsQuoted(document, span));

    private static void WarnOnce(MermaidDocument document, SourceSpan span, DiagnosticCode code) {
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Code == code && diagnostic.Span == span)
                return;
        document.Report(DiagnosticSeverity.Warning, span, code);
    }

    /// <summary>
    /// The value axis: the data's range (from zero when there are bars), or what the axis statement says. A statement's range may run
    /// downwards, as Mermaid draws it: <paramref name="minimum"/> is then the axis start and greater than <paramref name="maximum"/>.
    /// </summary>
    private static bool Range(List<Series> series, MermaidAxis yAxis, out double minimum, out double maximum, bool includeZero = true) {
        minimum = double.PositiveInfinity;
        maximum = double.NegativeInfinity;
        foreach (Series item in series) {
            foreach (double value in item.Values.Span) {
                minimum = Math.Min(minimum, value);
                maximum = Math.Max(maximum, value);
            }
        }

        if (includeZero && series.Any(static item => item.Kind == SeriesKind.Bar)) {
            minimum = Math.Min(0, minimum);
            maximum = Math.Max(0, maximum);
        }

        if (minimum == maximum) {
            double padding = Math.Max(1, Math.Abs(minimum) * 0.1);
            double lower = minimum - padding;
            double upper = maximum + padding;
            minimum = double.IsFinite(lower) ? lower : minimum;
            maximum = double.IsFinite(upper) ? upper : maximum;
        }

        minimum = yAxis.Minimum ?? minimum;
        maximum = yAxis.Maximum ?? maximum;
        return double.IsFinite(minimum) && double.IsFinite(maximum) && maximum != minimum;
    }

    private static bool NodeRoom(MermaidDocument document, SourceSpan span, ref int count, int maximum) {
        if (count < maximum) {
            count++;
            return true;
        }
        return FailOnce(document, span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximum, "values", host: true));
    }

    private static bool Label(MermaidDocument document, SourceSpan span, string text, int maximum, bool pixels) {
        LabelWarnings.CheckWritten(document, span);
        if (ValidDiagramLabel(text, maxLength: maximum))
            return true;
        DiagnosticCode code = pixels && text.Length > maximum ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText;
        return pixels ? FailOnce(document, span, code, Cap.Length(maximum, "A label", host: true, text.Length)) : document.Fail(span, code);
    }

    private static bool FailOnce(MermaidDocument document, SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Code == code && diagnostic.Span == span)
                return false;
        return document.Fail(span, code, cap);
    }
}
