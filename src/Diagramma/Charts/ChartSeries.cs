namespace Diagramma.Charts;

/// <summary>One series of a <see cref="ChartModel"/>: values, and how they are drawn. <see cref="ChartModel.Add(ChartKind, string?, double[])"/> and its overloads make it.</summary>
public sealed class ChartSeries {
    private readonly ChartModel? _model;
    // Mermaid's radar has a legend entry for an empty name, so only a host's is made null.
    private string? _name;
    private int? _color;

    /// <summary>Creates a series.</summary>
    internal ChartSeries(ChartData data, PlotKind kind = PlotKind.Line, string? name = null, ChartModel? model = null) {
        ArgumentNullException.ThrowIfNull(data);
        (Data, Plot, _name, _model) = (data, kind, name, model);
    }

    internal ChartSeries(TimeSeries history, PlotKind kind = PlotKind.Line, string? name = null, ChartModel? model = null) : this(history.Data, kind, name, model) {
    }

    /// <summary>The values.</summary>
    internal ChartData Data { get; }
    /// <summary>How they are drawn.</summary>
    internal PlotKind Plot { get; set; }
    /// <summary>How the series is drawn, or null for a pie, which stays one. The next <see cref="ChartView.Update()"/> draws it so.</summary>
    /// <remarks>To make histograms of several series or lines of several histograms, change them all before the chart is drawn.</remarks>
    /// <exception cref="ArgumentException">The series cannot be drawn so: a histogram's values have no X coordinates, and one axis cannot show times and numbers.</exception>
    /// <exception cref="InvalidOperationException">It is a pie.</exception>
    public ChartKind? Kind {
        get => ChartModel.Public(Plot);
        set {
            PlotKind plot = ChartModel.Engine(value ?? throw new ArgumentNullException(nameof(value)), nameof(value));
            if (Plot == PlotKind.Pie)
                throw new InvalidOperationException("A pie stays one; make another chart.");
            if (plot == PlotKind.Histogram && Data is HostData { HasPlaces: true })
                throw new ArgumentException("A histogram counts values, which have no X coordinates.", nameof(value));
            if (plot != PlotKind.Histogram)
                _model?.CheckAxis(this, Data.HasTimes, nameof(value));
            Plot = plot;
        }
    }
    /// <summary>The name in the legend; a series without one is not in it. An empty name counts as none.</summary>
    public string? Name { get => _name; set => _name = ChartModel.Text(value); }
    /// <summary>The colour, such as <c>0xE8F5E9</c>, or null for the next of the theme's.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not from 0 to 0xFFFFFF, or it has an opacity.</exception>
    public RgbaColor? Color {
        get => _color;
        set => _color = value is { } color && ((uint)color.Rgb > 0xFFFFFF || !color.IsOpaque)
            ? throw new ArgumentOutOfRangeException(nameof(value), value, "A series has an opaque colour from 0 to 0xFFFFFF.") : value?.Rgb;
    }
    /// <summary>The colour of a source, which can also be one of the scene's own.</summary>
    internal int? Ink { init => _color = value; }
    /// <summary>A color for each value of a pie, gauge, radial bars or waterfall, as 0xRRGGBB. Values beyond its end have <see cref="Color"/>, or the palette's.</summary>
    internal IReadOnlyList<int>? Colors { get; set; }
    /// <summary>False leaves the series out. The others keep their colours.</summary>
    public bool Visible { get; set; } = true;
    /// <summary>Draws the line dashed.</summary>
    internal bool Dashed { get; set; }
    /// <summary>The line's width in pixels.</summary>
    internal float LineWidth { get; set; } = 1.8f;
    /// <summary>What is at the points.</summary>
    internal ChartMarker Marker { get; set; }
    /// <summary>The lower ends of error bars, one for each value.</summary>
    internal ReadOnlyMemory<double> Lower { get; set; }
    /// <summary>The upper ends of error bars, one for each value.</summary>
    internal ReadOnlyMemory<double> Upper { get; set; }

    /// <summary>Gives the series other values, at 0, 1, 2, …, or in the order of <see cref="ChartAxis.Categories"/>.</summary>
    /// <remarks>
    /// The array is not copied: it is read by the next <see cref="ChartModel.Arrange(ChartOptions?)"/> or <see cref="ChartView.Update()"/>. A host can
    /// also write new values into the array it gave and update, which costs no memory at all.
    /// </remarks>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <exception cref="ArgumentException">The values do not fit the chart; the message says how.</exception>
    /// <exception cref="InvalidOperationException">The series shows a <see cref="TimeSeries"/>; add samples to that instead.</exception>
    public void SetValues(double[] values) => Set(null, null, values);

    /// <summary>Gives the series other values, each at an X coordinate.</summary>
    /// <param name="x">The coordinates, as many as there are values.</param>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <inheritdoc cref="SetValues(double[])" path="/remarks"/>
    /// <inheritdoc cref="SetValues(double[])" path="/exception"/>
    public void SetValues(double[] x, double[] values) {
        ArgumentNullException.ThrowIfNull(x);
        Set(x, null, values);
    }

    /// <summary>Gives the series other values, each at a time.</summary>
    /// <param name="times">The times, as many as there are values.</param>
    /// <param name="values">The values. <see cref="double.NaN"/> is a gap.</param>
    /// <inheritdoc cref="SetValues(double[])" path="/remarks"/>
    /// <inheritdoc cref="SetValues(double[])" path="/exception"/>
    public void SetValues(DateTimeOffset[] times, double[] values) {
        ArgumentNullException.ThrowIfNull(times);
        Set(null, times, values);
    }

    internal void Set(double[]? x, DateTimeOffset[]? times, double[] values) {
        ArgumentNullException.ThrowIfNull(values);
        if (Data is not HostData own)
            throw new InvalidOperationException("This series shows a TimeSeries; add samples to that instead.");
        string at = x is null ? nameof(times) : nameof(x);
        if ((x?.Length ?? times?.Length) is { } places) {
            if (Plot == PlotKind.Histogram)
                throw new ArgumentException("A histogram counts values, which have no X coordinates.", at);
            if (Plot == PlotKind.Pie)
                throw new ArgumentException("A pie's values have no X coordinates.", at);
            if (places != values.Length)
                throw new ArgumentException($"There must be as many {(x is null ? "times" : "X coordinates")} as values, not {places} for {values.Length}.", at);
        }
        if (Plot == PlotKind.Pie)
            CheckSlices(values);
        _model?.CheckTimes(this, times is not null, times is null ? nameof(values) : at);
        own.Set(x, times, values);
    }

    private void CheckSlices(double[] values) {
        if (_model?.XAxis.Names is { } labels && labels.Count != values.Length)
            throw new ArgumentException($"There must be as many labels as values, not {labels.Count} for {values.Length}.", nameof(values));
        foreach (double value in values) {
            if (!(value >= 0 && double.IsFinite(value)))
                throw new ArgumentException($"A pie's values must be numbers from 0 up, not {value:R}.", nameof(values));
        }
    }
}
