using Diagramma.Imaging;

namespace Diagramma.Charts;

/// <summary>How a series is drawn. The series of one chart can differ, except that a histogram shares a chart only with histograms.</summary>
public enum ChartKind : byte {
    /// <summary>Points joined by straight lines; a gap breaks them.</summary>
    Line,
    /// <summary>A line and the area between it and zero.</summary>
    Area,
    /// <summary>A bar from zero to each value.</summary>
    Bars,
    /// <summary>Points joined by level lines that jump at the next point.</summary>
    Step,
    /// <summary>Points alone.</summary>
    Scatter,
    /// <summary>How many values fall in each of a number of equal ranges.</summary>
    Histogram,
}

/// <summary>How a series is drawn, for the engine: every kind there is. The series of one chart can differ, except that histograms, box plots, waterfalls, heatmaps, Marimekko and Kagi charts and each of the round kinds are not mixed with the others.</summary>
internal enum PlotKind : byte {
    /// <summary>Points joined by straight lines; a gap breaks them.</summary>
    Line,
    /// <summary>A line and the area between it and zero.</summary>
    Area,
    /// <summary>A bar from zero to each value.</summary>
    Bars,
    /// <summary>Points joined by level lines that jump at the next point.</summary>
    Step,
    /// <summary>Points alone.</summary>
    Scatter,
    /// <summary>A thin line from zero to each point.</summary>
    Stem,
    /// <summary>Points with a bracket from <see cref="ChartSeries.Lower"/> to <see cref="ChartSeries.Upper"/>.</summary>
    ErrorBars,
    /// <summary>How many values fall in each of a number of equal ranges.</summary>
    Histogram,
    /// <summary>The quartiles of the values, whiskers to the last value within 1.5 times the box's height, and points beyond them.</summary>
    BoxPlot,
    /// <summary>Slices of a circle, one for each value, as parts of their total.</summary>
    Pie,
    /// <summary>A half ring for each value, filled as far as the value is along the Y axis: 0 to 100 unless the axis says otherwise.</summary>
    Gauge,
    /// <summary>The same with whole rings.</summary>
    RadialBars,
    /// <summary>An outline around a center, as far out on each spoke as the value. All series share the spokes.</summary>
    Radar,
    /// <summary>A bar for each value, from where the one before it ended: a running total.</summary>
    Waterfall,
    /// <summary>A colored cell for each value. Series are rows, from the top down, and the Y axis's ends are those of the colors.</summary>
    Heatmap,
    /// <summary>Stacked percentages in columns as wide as their totals.</summary>
    Marimekko,
    /// <summary>Prices as a line that turns when they turn by <see cref="ChartModel.Reversal"/>: thick above the last peak, thin below the last low.</summary>
    Kagi,
}

/// <summary>What is at a series' points.</summary>
internal enum ChartMarker : byte {
    /// <summary>A disc, when there is room between the points.</summary>
    Automatic,
    /// <summary>Nothing.</summary>
    None,
    /// <summary>A disc.</summary>
    Circle,
    /// <summary>A diamond.</summary>
    Diamond,
}

/// <summary>How an axis places values.</summary>
public enum ChartScale : byte {
    /// <summary>Evenly.</summary>
    Linear,
    /// <summary>By their base-10 logarithm. Values that are not positive are gaps.</summary>
    Logarithmic,
    /// <summary>Evenly, as seconds since year 1 UTC (see <see cref="TimeSeries.ToSeconds"/>), labeled with dates and times.</summary>
    Time,
    /// <summary>One slot for each of <see cref="ChartAxis.Categories"/>, at 0, 1, 2, ….</summary>
    Category,
}

/// <summary>Whether bars and areas of one chart stand on each other.</summary>
public enum ChartStacking : byte {
    /// <summary>Bars stand side by side, and areas overlap.</summary>
    None,
    /// <summary>Each starts where the one before it ends. Negative bars stack downward; areas must not be negative.</summary>
    Stacked,
    /// <summary>The same, as a percentage of their total.</summary>
    Percent,
}

/// <summary>One axis of a chart. The X axis runs along the points and the Y axis along the values, whichever is horizontal.</summary>
public sealed class ChartAxis {
    private readonly bool _values;

    internal ChartAxis(bool values = false) => _values = values;

    internal ChartAxisParts Hidden { get; set; }
    /// <summary>The heading, or null for none.</summary>
    public string? Title { get; set => field = ChartModel.Text(value); }
    /// <summary>The unit, which follows each label after a space, or null for none.</summary>
    public string? Unit { get; set => field = ChartModel.Text(value); }
    /// <summary>A .NET format for the labels, or null: numbers with as many digits as tell the ticks apart, in groups from a million up, and times with as much as does.</summary>
    public string? Format { get; set => field = ChartModel.Text(value); }
    /// <summary>How values are placed, or null for what the data needs: a category axis when there are <see cref="Categories"/>, a time axis when there are times, and else a linear one.</summary>
    /// <exception cref="ArgumentException">The Y axis cannot have categories.</exception>
    public ChartScale? Scale {
        get;
        set => field = value is > ChartScale.Category ? throw new ArgumentOutOfRangeException(nameof(value), value, "There is no such scale.")
            : value == ChartScale.Category && _values ? throw NoNames(nameof(value)) : value;
    }
    /// <summary>The first value shown, or null for the data's. On a time axis it is <see cref="TimeSeries.ToSeconds"/> of a time.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not a finite number.</exception>
    public double? Minimum { get; set => field = Finite(value); }
    /// <summary>The last value shown, or null for the data's. On a time axis it is <see cref="TimeSeries.ToSeconds"/> of a time.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not a finite number.</exception>
    public double? Maximum { get; set => field = Finite(value); }
    /// <summary>Extends an end that was not set to the next tick.</summary>
    internal bool Nice { get; set; } = true;
    /// <summary>The names of the values along the X axis, in order, or null for none. An empty array counts as none.</summary>
    /// <remarks>The array is not copied, as the values of a series are not.</remarks>
    /// <exception cref="ArgumentException">It is the Y axis, or a name is null.</exception>
#pragma warning disable CA1819 // An array as Add takes; PowerShell makes one of any list, which it cannot for an interface.
    public string[]? Categories {
#pragma warning restore CA1819
        get => Names as string[];
        set {
            if (value is not null && _values)
                throw NoNames(nameof(value));
            if (value is not null && Array.IndexOf(value, null!) is >= 0 and var missing)
                throw new ArgumentException($"Name {missing} is null; an empty name is \"\".", nameof(value));
            Names = value;
        }
    }
    /// <summary><see cref="Categories"/>, or the engine's own list of names.</summary>
    internal IReadOnlyList<string>? Names { get; set; }
    /// <summary>Ticks to show instead of round ones.</summary>
    internal IReadOnlyList<(double Value, string Label)>? Ticks { get; set; }

    private static double? Finite(double? value) => value is { } number && !double.IsFinite(number)
        ? throw new ArgumentOutOfRangeException(nameof(value), value, "An end of an axis must be a finite number.") : value;

    private static ArgumentException NoNames(string parameter) => new("The Y axis cannot have categories; set Horizontal to have them along the side.", parameter);
}

[Flags]
internal enum ChartAxisParts : byte { None = 0, Title = 1, Labels = 2, Ticks = 4, Line = 8 }

/// <summary>A line across the plot at a value.</summary>
/// <param name="Value">Where, on the Y axis unless <paramref name="OnX"/>.</param>
/// <param name="Label">Text beside it.</param>
/// <param name="OnX">At an X coordinate instead.</param>
/// <param name="Color">0xRRGGBB, or null for the text's color.</param>
internal sealed record ChartThreshold(double Value, string? Label = null, bool OnX = false, int? Color = null);

/// <summary>A range of values with a tinted background, or of a gauge with a color of its own.</summary>
/// <param name="From">Where it starts on the Y axis.</param>
/// <param name="To">Where it ends.</param>
/// <param name="Color">0xRRGGBB; it is drawn faintly.</param>
internal sealed record ChartBand(double From, double To, int Color);

/// <summary>Text at a point of the plot.</summary>
internal sealed record ChartAnnotation(double X, double Y, string Text, int? Color = null);

/// <summary>
/// A chart of data: lines, areas, bars, steps, points and histograms on two axes, or a pie. Give it series with
/// <see cref="Add(ChartKind, string?, double[])"/> and draw it with <see cref="ToSvg"/>, <see cref="ToPng"/> or <see cref="ToTerminal"/>, or
/// <see cref="Arrange(ChartOptions?)"/> it to update it, point at it or draw it again.
/// </summary>
/// <remarks>One thread at a time may change or draw a chart. A <see cref="TimeSeries"/> in it can get samples from any thread.</remarks>
/// <example><code>
/// var chart = new ChartModel { Title = "Response time" };
/// chart.XAxis.Categories = ["Mon", "Tue", "Wed", "Thu", "Fri"];
/// chart.YAxis.Unit = "ms";
/// chart.Add(ChartKind.Area, "median", [48, 52, 50, 61, 55]);
/// chart.Add(ChartKind.Line, "slowest 5 %", [120, 135, 128, 160, 142]);
///
/// File.WriteAllText("response.svg", chart.ToSvg(DiagramTheme.Default));
/// </code></example>
public sealed class ChartModel {
    /// <summary>Creates a chart without series.</summary>
    public ChartModel() {
    }

    /// <summary>A pie: a slice for each value, as its part of their total.</summary>
    /// <param name="labels">The names of the slices, in the legend.</param>
    /// <param name="values">The values, as many as there are labels, from 0 up.</param>
    /// <param name="title">The heading, or null for none.</param>
    /// <exception cref="ArgumentException">There are not as many labels as values, or a value is negative or not a number.</exception>
    /// <example><code>
    /// ChartModel orders = ChartModel.Pie(["Paid", "Open", "Late"], [42, 8, 3], "Orders");
    /// File.WriteAllBytes("orders.png", orders.ToPng(width: 600));
    /// </code></example>
    public static ChartModel Pie(string[] labels, double[] values, string? title = null) {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(values);
        if (labels.Length != values.Length)
            throw new ArgumentException($"There must be as many labels as values, not {labels.Length} for {values.Length}.", nameof(labels));
        var model = new ChartModel { Title = title };
        model.XAxis.Categories = labels;
        model.Add(PlotKind.Pie, null, null, null, values);
        return model;
    }

    /// <summary>What a Mermaid diagram's configuration and theme say about it; null for a host's chart.</summary>
    internal ChartLook? Look { get; init; }
    /// <summary>The scene parts its areas are recorded for, when it is drawn from a source.</summary>
    internal ChartSourceParts? Parts { get; init; }
    /// <summary>Lets an axis whose minimum is above its maximum run backwards.</summary>
    internal bool ReversibleAxes { get; init; }
    /// <summary>Where bars have their values.</summary>
    internal ValueLabels ValueLabels { get; init; }
    /// <summary>The heading, or null for none.</summary>
    public string? Title { get; set => field = Text(value); }
    /// <summary>The heading's styled runs, when the source styles it.</summary>
    internal IReadOnlyList<Layout.Pixels.Drawing.PixelTextLine>? TitleRuns { get; set; }
    /// <summary>What the chart shows instead of series: a hierarchy, flows, a schedule, a quadrant or a graph.</summary>
    internal ChartContent? Content { get; set; }
    /// <summary>The series, in the order they were added. Areas are drawn first, then bars, then the others.</summary>
    public IReadOnlyList<ChartSeries> Series => field ??= Plots.AsReadOnly();
    /// <summary>The series, for the engine.</summary>
    internal List<ChartSeries> Plots { get; } = [];
    /// <summary>The axis along the points: across, or down the side when <see cref="Horizontal"/> is set.</summary>
    public ChartAxis XAxis { get; } = new();
    /// <summary>The axis along the values.</summary>
    public ChartAxis YAxis { get; } = new(values: true);
    /// <summary>Turns the chart, so values run to the right and points downward. A pie does not change.</summary>
    public bool Horizontal { get; set; }
    /// <summary>Whether bars and areas stand on each other.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such stacking.</exception>
    public ChartStacking Stacking {
        get;
        set => field = value > ChartStacking.Percent ? throw new ArgumentOutOfRangeException(nameof(value), value, "There is no such stacking.") : value;
    }
    /// <summary>How many ranges a histogram has, 1–1000, or null for the square root of how many values there are.</summary>
    internal int? Bins { get; set; }
    /// <summary>How much a price has to turn for a Kagi chart to turn with it.</summary>
    internal double Reversal { get; set; } = 1;
    /// <summary>A heatmap's colors from lowest to highest, as 0xRRGGBB; the ones between are mixed. Null for dark violet to yellow.</summary>
    internal IReadOnlyList<int>? HeatColors { get; set; }
    /// <summary>How large a pie's hole is, as a part of its radius, from 0 to 0.95.</summary>
    internal float InnerRadius { get; set; }
    /// <summary>How many rings a radar has, 0–100; 5 unless set.</summary>
    internal int? Rings { get; set; }
    /// <summary>Draws a radar's rings from spoke to spoke instead of round.</summary>
    internal bool PolygonRings { get; set; }
    /// <summary>Adds the values to the legend of a pie, gauge or radial bars, to the cells of a heatmap or Marimekko chart, and beside bars and points where they fit.</summary>
    internal bool ShowValues { get; set; }
    /// <summary>Lines across the plot.</summary>
    internal IList<ChartThreshold> Thresholds { get; } = [];
    /// <summary>Tinted ranges behind the plot.</summary>
    internal IList<ChartBand> Bands { get; } = [];
    /// <summary>Text on the plot.</summary>
    internal IList<ChartAnnotation> Annotations { get; } = [];
    /// <summary>Draws the axes with their labels. Without them the plot fills the image, as a sparkline does. True unless set.</summary>
    public bool ShowAxes { get; set; } = true;
    /// <summary>Draws the names of the series, or of a pie's slices. One series alone has no legend when the chart has a title. True unless set.</summary>
    public bool ShowLegend { get; set; } = true;

    /// <summary>Adds a series with its values at 0, 1, 2, …, or in the order of <see cref="ChartAxis.Categories"/>.</summary>
    /// <remarks>
    /// The array is not copied: <see cref="Arrange(ChartOptions?)"/> and <see cref="ChartView.Update()"/> read it. A host can write new values into it and
    /// update, which costs no memory, or give another with <see cref="ChartSeries.SetValues(double[])"/>.
    /// </remarks>
    /// <param name="kind">How the series is drawn.</param>
    /// <param name="name">The name in the legend, or null for none.</param>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <returns>The series, to change it.</returns>
    /// <exception cref="ArgumentException">The series does not fit the chart; the message says how.</exception>
    public ChartSeries Add(ChartKind kind, string? name, double[] values) => Add(Engine(kind, nameof(kind)), name, null, null, values);

    /// <summary>Adds a series with each value at an X coordinate.</summary>
    /// <param name="kind">How the series is drawn; not a histogram, whose values have no coordinates.</param>
    /// <param name="name">The name in the legend, or null for none.</param>
    /// <param name="x">The coordinates, as many as there are values.</param>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/remarks"/>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/returns"/>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/exception"/>
    public ChartSeries Add(ChartKind kind, string? name, double[] x, double[] values) {
        ArgumentNullException.ThrowIfNull(x);
        return Add(Engine(kind, nameof(kind)), name, x, null, values);
    }

    /// <summary>Adds a series with each value at a time.</summary>
    /// <param name="kind">How the series is drawn; not a histogram, whose values have no coordinates.</param>
    /// <param name="name">The name in the legend, or null for none.</param>
    /// <param name="times">The times, as many as there are values. Series with times and series without cannot share a chart.</param>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/remarks"/>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/returns"/>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/exception"/>
    /// <example><code>
    /// DateTimeOffset[] days = [new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 8, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 29, 0, 0, 0, TimeSpan.Zero)];
    ///
    /// var visits = new ChartModel { Title = "Visits" };
    /// visits.Add(ChartKind.Line, "site", days, [1200, 1350, 2100]);
    /// visits.YAxis.Minimum = 0;
    /// visits.YAxis.Format = "N0";
    ///
    /// var options = new ChartOptions { Width = 640, Height = 320, Theme = DiagramTheme.Dark, Culture = CultureInfo.GetCultureInfo("sv-SE") };
    /// File.WriteAllText("visits.svg", visits.ToSvg(options: options));
    /// </code></example>
    public ChartSeries Add(ChartKind kind, string? name, DateTimeOffset[] times, double[] values) {
        ArgumentNullException.ThrowIfNull(times);
        return Add(Engine(kind, nameof(kind)), name, null, times, values);
    }

    /// <summary>Adds a series that shows a history: <see cref="ChartView.Update()"/> draws the samples it has by then.</summary>
    /// <remarks>
    /// Each history is read as a whole, but one after the other: a sample that arrives between two of them is in the second only until the next
    /// update.
    /// </remarks>
    /// <param name="kind">How the series is drawn. A histogram counts the values and leaves out the times.</param>
    /// <param name="name">The name in the legend, or null for none.</param>
    /// <param name="history">The samples; other threads may add to it at any time.</param>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/returns"/>
    /// <inheritdoc cref="Add(ChartKind, string?, double[])" path="/exception"/>
    public ChartSeries Add(ChartKind kind, string? name, TimeSeries history) {
        ArgumentNullException.ThrowIfNull(history);
        PlotKind plot = Engine(kind, nameof(kind));
        CheckKind(plot);
        var series = new ChartSeries(history, plot, Text(name), this);
        CheckTimes(series, true, nameof(history));
        Plots.Add(series);
        return series;
    }

    private ChartSeries Add(PlotKind kind, string? name, double[]? x, DateTimeOffset[]? times, double[] values) {
        CheckKind(kind);
        var series = new ChartSeries(new HostData(), kind, Text(name), this);
        series.Set(x, times, values);
        Plots.Add(series);
        return series;
    }

    // The engine's order is its own, so another public kind can be added at the end of the enum.
    internal static PlotKind Engine(ChartKind kind, string parameter) => kind switch {
        ChartKind.Line => PlotKind.Line,
        ChartKind.Area => PlotKind.Area,
        ChartKind.Bars => PlotKind.Bars,
        ChartKind.Step => PlotKind.Step,
        ChartKind.Scatter => PlotKind.Scatter,
        ChartKind.Histogram => PlotKind.Histogram,
        _ => throw new ArgumentOutOfRangeException(parameter, kind, "There is no such chart kind."),
    };

    /// <summary>The public kind of an engine's, or null where there is none.</summary>
    internal static ChartKind? Public(PlotKind plot) => plot switch {
        PlotKind.Line => ChartKind.Line,
        PlotKind.Area => ChartKind.Area,
        PlotKind.Bars => ChartKind.Bars,
        PlotKind.Step => ChartKind.Step,
        PlotKind.Scatter => ChartKind.Scatter,
        PlotKind.Histogram => ChartKind.Histogram,
        _ => null,
    };

    private void CheckKind(PlotKind kind) {
        foreach (ChartSeries other in Plots) {
            if (other.Plot == PlotKind.Pie)
                throw new ArgumentException("A pie has one series; make another chart.", nameof(kind));
            if (other.Plot == PlotKind.Histogram != (kind == PlotKind.Histogram))
                throw new ArgumentException("A histogram shares a chart only with histograms.", nameof(kind));
        }
    }

    /// <summary>One axis cannot show times and numbers. A histogram's shows neither.</summary>
    internal void CheckTimes(ChartSeries series, bool times, string parameter) {
        if (series.Plot != PlotKind.Histogram)
            CheckAxis(series, times, parameter);
    }

    /// <summary><see cref="CheckTimes"/> for a series that is to be on the X axis, whatever it is now.</summary>
    internal void CheckAxis(ChartSeries series, bool times, string parameter) {
        foreach (ChartSeries other in Plots) {
            if (other != series && other.Plot != PlotKind.Histogram && other.Data.HasTimes != times)
                throw new ArgumentException("Series with times and series without cannot share a chart.", parameter);
        }
    }

    /// <summary>A host's text, where an empty one is none: PowerShell gives "" for $null.</summary>
    internal static string? Text(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>Lays the chart out once, for drawing it often, updating it and finding what is at a place.</summary>
    /// <param name="options">The size, colours and font; the chart's own when null.</param>
    /// <returns>The laid out chart.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size in the options is not from 1 to 16384.</exception>
    /// <exception cref="InvalidOperationException">The settings of the chart do not fit each other or the data; the message says how.</exception>
    /// <example><code>
    /// var chart = new ChartModel();
    /// chart.XAxis.Categories = ["Mon", "Tue"];
    /// chart.Add(ChartKind.Bars, "orders", [12, 30]);
    /// ChartView view = chart.Arrange(new ChartOptions { Width = 400, Height = 300 });
    ///
    /// if (view.HitTest(new Vector2(300, 200)) is { } hit) {
    ///     Console.WriteLine($"Series {hit.Series}, value {hit.Index}: {hit.Y}");
    ///     Console.WriteLine(view.Describe(hit));
    ///     view.Mark(hit);
    /// }
    /// </code></example>
    public ChartView Arrange(ChartOptions? options = null) => Arrange(ChartSettings.From(options));

    internal ChartView Arrange(in ChartSettings settings) {
        settings.Validate();
        return ChartView.Create(this, settings);
    }

    /// <summary>Draws the chart as an SVG image.</summary>
    /// <param name="theme">The colours and fonts, such as <see cref="DiagramTheme.Default"/>; when null, those of <paramref name="options"/>.</param>
    /// <param name="width">The width of the image in pixels; when null, that of <paramref name="options"/>, or else what the chart needs.</param>
    /// <param name="height">The height of the image in pixels; when null, that of <paramref name="options"/>, or else what the chart needs.</param>
    /// <param name="options">Everything else about the drawing; the defaults when null.</param>
    /// <returns>The SVG document.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size is not from 1 to 16384.</exception>
    /// <exception cref="InvalidOperationException">The settings of the chart do not fit each other or the data; the message says how.</exception>
    /// <example><code>
    /// var chart = new ChartModel { Title = "Orders" };
    /// chart.Add(ChartKind.Bars, null, [31, 42, 55]);
    /// File.WriteAllText("orders.svg", chart.ToSvg(DiagramTheme.Dark, width: 480, height: 240));
    /// </code></example>
    public string ToSvg(DiagramTheme? theme = null, int? width = null, int? height = null, ChartOptions? options = null) =>
        new ImageRenderer().RenderSvg(Arrange(ChartSettings.From(options, theme, width, height)).Scene);

    /// <summary>Draws the chart as a PNG image.</summary>
    /// <inheritdoc cref="ToSvg" path="/param"/>
    /// <returns>The bytes of the PNG file.</returns>
    /// <inheritdoc cref="ToSvg" path="/exception"/>
    /// <example><code>
    /// var chart = new ChartModel { Title = "Time to answer, ms" };
    /// chart.Add(ChartKind.Histogram, null, [48, 52, 50, 61, 55, 49, 51, 120]);
    /// File.WriteAllBytes("times.png", chart.ToPng(width: 800));
    /// </code></example>
    public byte[] ToPng(DiagramTheme? theme = null, int? width = null, int? height = null, ChartOptions? options = null) =>
        new ImageRenderer().RenderPng(Arrange(ChartSettings.From(options, theme, width, height)).Scene);

    /// <summary>Draws the chart as text that a terminal shows as an image.</summary>
    /// <param name="theme">The colours and fonts, as for <see cref="ToSvg"/>.</param>
    /// <param name="width">The width of the image in pixels; when null, that of <paramref name="options"/>, or else what the chart needs.</param>
    /// <param name="height">The height of the image in pixels; when null, that of <paramref name="options"/>, or else what the chart needs.</param>
    /// <param name="protocol">What the terminal supports: sixel, kitty or iTerm2.</param>
    /// <param name="options">Everything else about the drawing; the defaults when null.</param>
    /// <returns>The text to write to the terminal as it is.</returns>
    /// <inheritdoc cref="ToSvg" path="/exception"/>
    /// <example><code>
    /// var chart = new ChartModel();
    /// chart.Add(ChartKind.Line, "load", [0.2, 0.4, 0.9, 0.5]);
    /// Console.Write(chart.ToTerminal(protocol: ImageProtocol.ITerm2));
    /// </code></example>
    public string ToTerminal(DiagramTheme? theme = null, int? width = null, int? height = null, ImageProtocol protocol = ImageProtocol.Sixel, ChartOptions? options = null) =>
        new ImageRenderer().RenderTerminal(Arrange(ChartSettings.From(options, theme, width, height)).Scene, new ImageOptions { Protocol = protocol });
}

/// <summary>Where bars have their values.</summary>
internal enum ValueLabels : byte { None, Inside, Outside }
