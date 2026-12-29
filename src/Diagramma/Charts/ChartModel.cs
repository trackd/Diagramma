namespace Diagramma.Charts;

/// <summary>How a series is drawn. The series of one chart can differ, except that histograms, box plots, waterfalls, heatmaps, Marimekko and Kagi charts and each of the round kinds are not mixed with the others.</summary>
internal enum ChartKind : byte {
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
internal enum ChartScale : byte {
    /// <summary>Evenly.</summary>
    Linear,
    /// <summary>By their base-10 logarithm. Values that are not positive are gaps.</summary>
    Logarithmic,
    /// <summary>Evenly, as seconds since year 1 UTC (see <see cref="TimeSeries.ToSeconds"/>), labeled with dates and times in the current culture.</summary>
    Time,
    /// <summary>One slot for each of <see cref="ChartAxis.Categories"/>, at 0, 1, 2, ….</summary>
    Category,
}

/// <summary>Whether bars and areas of one chart stand on each other.</summary>
internal enum ChartStacking : byte {
    /// <summary>Bars stand side by side, and areas overlap.</summary>
    None,
    /// <summary>Each starts where the one before it ends. Negative bars stack downward; areas must not be negative.</summary>
    Stacked,
    /// <summary>The same, as a percentage of their total.</summary>
    Percent,
}

/// <summary>One series: values, and how they are drawn.</summary>
internal sealed class ChartSeries {
    // Mermaid's source parts follow the value order, without a second lookup table.
    internal int SourcePartFirst { get; set; } = -1;
    internal int SourceGroupPart { get; set; } = -1;

    /// <summary>Creates a series.</summary>
    public ChartSeries(ChartData data, ChartKind kind = ChartKind.Line, string? name = null) {
        ArgumentNullException.ThrowIfNull(data);
        (Data, Kind, Name) = (data, kind, name);
    }

    /// <summary>The values.</summary>
    public ChartData Data { get; }
    /// <summary>How they are drawn.</summary>
    public ChartKind Kind { get; set; }
    /// <summary>The name in the legend; a series without one is not in it.</summary>
    public string? Name { get; set; }
    /// <summary>The color as 0xRRGGBB, or null for the next of the theme's or palette's.</summary>
    public int? Color { get; set; }
    /// <summary>A color for each value of a pie, gauge, radial bars or waterfall, as 0xRRGGBB. Values beyond its end have <see cref="Color"/>, or the palette's.</summary>
    public IReadOnlyList<int>? Colors { get; set; }
    /// <summary>False leaves the series out. Its palette color stays its own.</summary>
    public bool Visible { get; set; } = true;
    /// <summary>Draws the line dashed.</summary>
    public bool Dashed { get; set; }
    /// <summary>The line's width in pixels.</summary>
    public float LineWidth { get; set; } = 1.8f;
    /// <summary>What is at the points.</summary>
    public ChartMarker Marker { get; set; }
    /// <summary>The lower ends of error bars, one for each value.</summary>
    public ReadOnlyMemory<double> Lower { get; set; }
    /// <summary>The upper ends of error bars, one for each value.</summary>
    public ReadOnlyMemory<double> Upper { get; set; }
    /// <summary>Anything of the host's, for finding its own object from a <see cref="ChartHit"/>.</summary>
    public object? Tag { get; set; }
}

/// <summary>One axis of a chart. The X axis runs along the points and the Y axis along the values, whichever is horizontal.</summary>
internal sealed class ChartAxis {
    internal ChartAxisParts Hidden { get; set; }
    /// <summary>The heading.</summary>
    public string? Title { get; set; }
    /// <summary>Appended to the labels after a space.</summary>
    public string? Unit { get; set; }
    /// <summary>A .NET format for the labels, or null: six digits for numbers, and for times as much as tells the ticks apart.</summary>
    public string? Format { get; set; }
    /// <summary>How values are placed.</summary>
    public ChartScale Scale { get; set; }
    /// <summary>The first value shown, or null for the data's.</summary>
    public double? Minimum { get; set; }
    /// <summary>The last value shown, or null for the data's.</summary>
    public double? Maximum { get; set; }
    /// <summary>Extends an end that was not set to the next tick.</summary>
    public bool Nice { get; set; } = true;
    /// <summary>The names of a category axis.</summary>
    public IReadOnlyList<string>? Categories { get; set; }
    /// <summary>Ticks to show instead of round ones.</summary>
    public IReadOnlyList<(double Value, string Label)>? Ticks { get; set; }
    /// <summary>The zone times are shown in; the local one by default.</summary>
    public TimeZoneInfo TimeZone { get; set; } = TimeZoneInfo.Local;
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
internal sealed record ChartAnnotation(double X, double Y, string Text, int? Color = null) {
    /// <summary>The retained source point for Mermaid captions; absent for general annotations.</summary>
    internal int SourcePart { get; init; } = -1;
    internal bool SourceLabelOmitted { get; set; }
}

/// <summary>
/// A chart: series on two axes. Mermaid's xychart becomes one, and a host can build one from its own data.
/// <see cref="Arrange(in ChartOptions)"/> makes the drawing; the model can then change and be arranged again.
/// </summary>
internal sealed class ChartModel {
    internal int SourceAxisPartFirst { get; set; } = -1;
    internal CartesianTypography? Typography { get; init; }
    internal float? PlotReservedSpacePercent { get; init; }
    /// <summary>The heading.</summary>
    public string? Title { get; set; }
    /// <summary>The heading's styled runs, when the source styles it.</summary>
    internal IReadOnlyList<Layout.Pixels.PixelTextLine>? TitleRuns { get; set; }
    /// <summary>What the chart shows instead of series: a hierarchy, flows, a schedule, a quadrant or a graph.</summary>
    public ChartContent? Content { get; set; }
    /// <summary>The series, in drawing order within their kind: areas, then bars, then the others.</summary>
    public IList<ChartSeries> Series { get; } = [];
    /// <summary>The axis along the points.</summary>
    public ChartAxis XAxis { get; } = new();
    /// <summary>The axis along the values.</summary>
    public ChartAxis YAxis { get; } = new();
    /// <summary>Turns the chart so values run to the right and points downward.</summary>
    public bool Horizontal { get; set; }
    /// <summary>Whether bars and areas stand on each other.</summary>
    public ChartStacking Stacking { get; set; }
    /// <summary>How many ranges a histogram has, 1–1000, or null for the square root of how many values there are.</summary>
    public int? Bins { get; set; }
    /// <summary>How much a price has to turn for a Kagi chart to turn with it.</summary>
    public double Reversal { get; set; } = 1;
    /// <summary>A heatmap's colors from lowest to highest, as 0xRRGGBB; the ones between are mixed. Null for dark violet to yellow.</summary>
    public IReadOnlyList<int>? HeatColors { get; set; }
    /// <summary>How large a pie's hole is, as a part of its radius, from 0 to 0.95.</summary>
    public float InnerRadius { get; set; }
    /// <summary>How many rings a radar has, 0–100; 5 unless set.</summary>
    public int? Rings { get; set; }
    /// <summary>Draws a radar's rings from spoke to spoke instead of round.</summary>
    public bool PolygonRings { get; set; }
    internal bool MermaidRadar { get; init; }
    internal float? MermaidRadarAxisScaleFactor { get; init; }
    internal float? MermaidRadarAxisLabelFactor { get; init; }
    internal float? MermaidRadarCurveTension { get; init; }
    internal Layout.Pixels.RadarCanvas? MermaidRadarCanvas { get; init; }
    /// <summary>Mermaid 13's radar tokens: stroke widths, opacities, the axis and legend font sizes and the legend swatch.</summary>
    internal RadarPaint MermaidRadarPaint { get; init; } = RadarPaint.Default;
    /// <summary>Mermaid's radar <c>min</c> and <c>max</c>, which place a value by <see cref="ChartView.RadarShare"/>, even when <c>max</c> is not above <c>min</c>.</summary>
    internal (double Minimum, double Maximum)? MermaidRadarRange { get; init; }
    internal bool MermaidPie { get; init; }
    /// <summary>The lines of each slice's name that draws styled runs, by slice; null for one that is plain text, or when all are.</summary>
    internal IReadOnlyList<List<Layout.Pixels.PixelTextLine>?>? MermaidPieLabels { get; init; }
    /// <summary>The lines of a title that draws styled runs, or null.</summary>
    internal List<Layout.Pixels.PixelTextLine>? MermaidPieTitle { get; init; }
    internal float MermaidPieTextPosition { get; init; } = 0.75f;
    internal string MermaidPieLegendPosition { get; init; } = "right";
    /// <summary>Mermaid's <c>highlightSlice</c>: the slice drawn opaque and 1.05 times as large about the centre, or -1.</summary>
    internal int MermaidPieHighlight { get; init; } = -1;
    /// <summary>The author's <c>pieOpacity</c> for the slices; unset, the theme family's (0.7 classic, opaque tints otherwise).</summary>
    internal float? MermaidPieOpacity { get; init; }
    /// <summary>The author's pie outlines: <c>pieStroke&lt;n&gt;</c>, <c>pieEmptyStrokeColor</c> and <c>pieLegendStrokeWidth</c>.</summary>
    internal PiePaint MermaidPiePaint { get; init; } = PiePaint.None;
    internal CartesianFeatures CartesianFlags { get; init; }
    internal bool MermaidCartesian => (CartesianFlags & CartesianFeatures.Modern) != 0;
    // Source semantics are independent of the selected visual appearance.
    internal bool CartesianSource => (CartesianFlags & CartesianFeatures.Source) != 0;
    internal bool CartesianDataLabels => (CartesianFlags & CartesianFeatures.DataLabels) != 0;
    internal bool CartesianOutsideDataLabels => (CartesianFlags & CartesianFeatures.OutsideDataLabels) != 0;
    internal bool ShowTitle { get; init; } = true;
    /// <summary>Adds the values to the legend of a pie, gauge or radial bars, and to the cells of a heatmap or Marimekko chart.</summary>
    public bool ShowValues { get; set; }
    /// <summary>Lines across the plot.</summary>
    public IList<ChartThreshold> Thresholds { get; } = [];
    /// <summary>Tinted ranges behind the plot.</summary>
    public IList<ChartBand> Bands { get; } = [];
    /// <summary>Text on the plot.</summary>
    public IList<ChartAnnotation> Annotations { get; } = [];
    /// <summary>Draws axes, ticks and their labels; the spokes' names of a radar, and the value in the middle of a gauge. Without them the plot fills the image, as a sparkline does.</summary>
    public bool ShowAxes { get; set; } = true;
    /// <summary>Draws the names of the series, or of the values of a pie, gauge or radial bars (<see cref="ChartAxis.Categories"/> of the X axis).</summary>
    public bool ShowLegend { get; set; } = true;

    /// <summary>Lays the chart out.</summary>
    /// <exception cref="ArgumentException">The series and axes do not fit each other; the message says how.</exception>
    public ChartView Arrange(in ChartOptions options) {
        options.Validate();
        return ChartView.Create(this, options);
    }

    /// <summary>Lays the chart out at its own size.</summary>
    public ChartView Arrange() => Arrange(new ChartOptions());
}

[Flags]
internal enum CartesianFeatures : byte { None = 0, Source = 1, Modern = 2, DataLabels = 4, OutsideDataLabels = 8 }

/// <summary>How a <see cref="ChartModel"/> is laid out. Distances are pixels before <see cref="RasterOptions.Scale"/>.</summary>
internal readonly record struct ChartOptions {
    /// <summary>Creates options for a chart of its own size.</summary>
    public ChartOptions() {
    }

    /// <summary>The image's width, or 0 for what the chart needs. A chart that does not fit gives up its legend, then its title, then its axes.</summary>
    public int Width { get; init; }
    /// <summary>The image's height, or 0 for what the chart needs.</summary>
    public int Height { get; init; }
    /// <summary>The font of the labels.</summary>
    public LabelFont Font { get; init; } = new() { Size = 14 };
    /// <summary>Space around the drawing, 0–1000.</summary>
    public float Margin { get; init; } = 8;
    /// <summary>The colors, or null for the host's and a built-in palette.</summary>
    public DiagramTheme? Theme { get; init; }
    /// <summary>
    /// The culture for the chart's tick labels, value labels and dates; null, the default, uses the current culture where the
    /// chart writes in a culture, and the invariant form where it writes a plain number.
    /// </summary>
    public CultureInfo? Culture { get; init; }
    /// <summary>An X coordinate to mark with a line across the plot, as where the pointer is.</summary>
    public double? Crosshair { get; init; }
    /// <summary>A point to mark, as what the pointer is on.</summary>
    public (int Series, int Index)? Highlight { get; init; }

    internal void Validate() {
        Font.Validate();
        Theme?.Validate();
        if (Width is < 0 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(Width));
        if (Height is < 0 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(Height));
        if (!(Margin is >= 0 and <= 1000))
            throw new ArgumentOutOfRangeException(nameof(Margin));
    }
}
