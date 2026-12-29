using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Charts;

/// <summary>
/// What <see cref="ChartView.HitTest"/> found: a point of a line, area, step or scatter series, a bar, a range of a histogram, or a slice
/// of a pie. It is what was there when it was found: an update can move it.
/// </summary>
public readonly record struct ChartHit {
    internal ChartHit(int series, int index, double x, double y, Vector2 position) => (Series, Index, X, Y, Position) = (series, index, x, y, position);

    /// <summary>The index of its series in <see cref="ChartModel.Series"/>; 0 in a pie.</summary>
    public int Series { get; }
    /// <summary>The index of its value in the series, from 0: the oldest sample of a <see cref="TimeSeries"/>. In a histogram it is that of the range, and in a pie that of the slice.</summary>
    public int Index { get; }
    /// <summary>Its X coordinate: the index on a category axis and in a pie, <see cref="TimeSeries.ToSeconds"/> of the time on a time axis, and the start of the range in a histogram.</summary>
    public double X { get; }
    /// <summary>Its own value, also when it is stacked or shown as a percentage; in a histogram, how many values are in the range.</summary>
    public double Y { get; }
    /// <summary>Where it is in the drawing, in pixels: the point, the end of the bar or the middle of the slice.</summary>
    public Vector2 Position { get; }
}

/// <summary>
/// A chart that was laid out, by <see cref="ChartModel.Arrange(ChartOptions?)"/>: the drawing, and where everything in it is. It stays as it is when its chart or data
/// changes, until <see cref="Update()"/> draws them again.
/// </summary>
/// <remarks>One thread at a time may use a view and draw its <see cref="Scene"/>.</remarks>
public sealed partial class ChartView {
    private readonly ChartModel _model;
    private readonly PixelChart _chart;
    private Plotted[] _series = [];
    private AxisScale _x, _y;
    private readonly AxisScale _ownX, _ownY;
    private readonly PixelSceneBuilder _marks = new();
    // Null on another diagram's canvas, which cannot be arranged again by itself.
    private ChartSettings? _options;
    private double? _crosshair;
    private (int Series, int Index)? _highlight;
    // The model's, when it was arranged: it can be hovered after they change.
    private bool _horizontal, _content;
    private ChartScale _xScale;
    private float _hole;
    // The plot's rectangle. Points run along one side and values along the other.
    private float _left, _top, _right, _bottom;
    private float _barHalf;
    private int _barCount;
    private bool _stacked;

    /// <summary>The series shown, in order.</summary>
    private Plotted[] _shown = [];

    /// <summary>The series that are drawn, in an array of the chart's own.</summary>
    private Plotted[] Shown() {
        int count = 0;
        foreach (Plotted series in _series)
            count += series.Shown ? 1 : 0;
        if (_shown.Length != count)
            _shown = new Plotted[count];
        count = 0;
        foreach (Plotted series in _series) {
            if (series.Shown)
                _shown[count++] = series;
        }
        return _shown;
    }

    /// <summary>The scale the data needs, for an axis that leaves it open.</summary>
    private ChartScale XScale() {
        if (_model.XAxis.Names is { Count: > 0 })
            return ChartScale.Category;
        foreach (Plotted series in _series) {
            if (series.Source.Data.HasTimes && series.Kind != PlotKind.Histogram)
                return ChartScale.Time;
        }
        return ChartScale.Linear;
    }

    private bool AnyThreshold(Func<ChartThreshold, bool> match) {
        for (int i = 0; i < _model.Thresholds.Count; i++) {
            if (match(_model.Thresholds[i]))
                return true;
        }
        return false;
    }

    /// <summary>A series' points as they were when it was arranged.</summary>
    private sealed class Plotted {
        private double[] _from = [], _to = [], _spareX = [], _spareY = [];
        internal ChartSeries Source = null!;
        /// <summary>What its lines and points are drawn in.</summary>
        internal int Color;
        /// <summary>How its bars, areas and its legend key are drawn.</summary>
        internal MarkStyle Style;
        internal double[] X = [], Y = [];
        /// <summary>Where each bar or area starts and ends, when they are stacked.</summary>
        internal double[]? From, To;
        internal int Count;
        internal int Bar = -1;
        internal BoxSummary Box;
        internal PlotKind Kind;
        internal bool Shown;
        /// <summary>The scene parts of the series and of its first value, or -1.</summary>
        internal int GroupPart = -1, FirstPart = -1;

        internal void Reset(ChartSeries source, int color, in MarkStyle style) {
            (Source, Color, Style, Kind, Shown) = (source, color, style, source.Plot, source.Visible);
            (From, To, Count, Bar, Box) = (null, null, 0, -1, default);
        }

        /// <summary>Gives it <see cref="From"/> and <see cref="To"/>, with anything in them.</summary>
        internal void Stand() {
            (From, To) = (Sized(ref _from, Count), Sized(ref _to, Count));
        }

        /// <summary>Other arrays in place of <see cref="X"/> and <see cref="Y"/>, which it keeps for the next time.</summary>
        internal (double[] X, double[] Y) Spare(int count) {
            Sized(ref _spareX, count).AsSpan(0, count).Clear();
            Sized(ref _spareY, count).AsSpan(0, count).Clear();
            return (_spareX, _spareY);
        }

        internal void Swap() => (X, Y, _spareX, _spareY) = (_spareX, _spareY, X, Y);

        internal static double[] Sized(ref double[] values, int count) {
            if (values.Length < count)
                values = new double[Math.Max(count, 16)];
            return values;
        }

        internal double Top(int i) => To is null ? Y[i] : To[i];
        internal double Base(int i) => From is null ? 0 : From[i];
    }

    private readonly XyChartLook? _xyLook;
    private readonly PieLook _pieLook;
    private readonly RadarLook _radarLook;

    /// <summary>The annotations that found no free place, by index; null or empty when all did.</summary>
    internal List<int>? OmittedNotes { get; private set; }

    private ChartView(ChartModel model, PixelChart chart) {
        _model = model;
        (_xyLook, _pieLook, _radarLook) = (model.Look as XyChartLook, model.Look as PieLook ?? PieLook.None, model.Look as RadarLook ?? RadarLook.None);
        _chart = chart;
        (_x, _y) = (_ownX, _ownY) = (new AxisScale(model.XAxis), new AxisScale(model.YAxis));
    }

    /// <summary>Forgets the last drawing, but not the memory it is in.</summary>
    private void Reset() {
        if (_series.Length != _model.Plots.Count) {
            int kept = _series.Length;
            Array.Resize(ref _series, _model.Plots.Count);
            for (int i = kept; i < _series.Length; i++)
                _series[i] = new Plotted();
        }
        for (int i = 0; i < _series.Length; i++) {
            ChartSeries source = _model.Plots[i];
            int color = source.Color ?? _chart.SeriesColor(i);
            if (_model.Look is null) {
                MarkStyle style = _chart.Mark(color, source.Color.HasValue);
                _series[i].Reset(source, style.Ink, style);
            }
            else {
                // Mermaid 13 fills a bar opaque in its palette color; xyChartBarStrokeWidth and xyChartBarStrokeColor outline it, and 0 draws none.
                DiagramTheme? theme = _chart.Options.Theme;
                _series[i].Reset(source, color, new(new(color), theme?.XyChartBarStroke ?? color, _xyLook is null ? 0 : (theme?.XyChartBarStrokeWidth ?? theme?.Tokens.XyChartBarStrokeWidth ?? 0) * 0.8f));
            }
            if (_model.Parts is { } parts)
                (_series[i].GroupPart, _series[i].FirstPart) = parts.Series[i];
        }
        OmittedNotes?.Clear();
        (_horizontal, _content, _hole) = (_model.Horizontal, _model.Content is not null, _model.InnerRadius);
        _stacked = _model.Stacking != ChartStacking.None;
        (_x, _y) = (_ownX, _ownY);
        _xScale = _model.XAxis.Scale ?? XScale();
        _x.Reset(_model.XAxis, 0, _xScale);
        _y.Reset(_model.YAxis);
        (_radial, _shaped, _nameOf, _barCount, _barHalf, _barShare, _spokes, First) = (false, false, null, 0, 0, 0, 0, 0);
        _shapes.Clear();
        _kagi.Clear();
    }

    /// <summary>The drawing, for <see cref="Imaging.ImageRenderer"/> and <see cref="Imaging.FrameRenderer"/>. Updating keeps the object and changes what it draws.</summary>
    public PixelScene Scene { get; private set; } = null!;
    /// <summary>The texts of the drawing, and its size.</summary>
    internal (IReadOnlyList<GeometryLabel> Labels, Vector2 Size) Texts => (_chart.Labels, _chart.Size);
    /// <summary>The model it was arranged from.</summary>
    internal ChartModel Model => _model;
    /// <summary>The plot's corners, in pixels at scale 1.</summary>
    internal (Vector2 Min, Vector2 Max) Plot => (new(_left, _top), new(_right, _bottom));
    /// <summary>The part of the plot kept free at each end of X for marks that reach past their points.</summary>
    internal double XPadding => _x.OuterPadding;
    /// <summary>The range of the X axis.</summary>
    internal (double Minimum, double Maximum) XRange => (_x.Minimum, _x.Maximum);
    /// <summary>The range of the Y axis.</summary>
    internal (double Minimum, double Maximum) YRange => (_y.Minimum, _y.Maximum);

    internal static ChartView Create(ChartModel model, in ChartSettings options) {
        var chart = new PixelChart(Canvas(options), null) { TitleRoom = TitleRoom(options) };
        var view = new ChartView(model, chart);
        view.Build(options);
        view.Scene = chart.Scene.Build(chart.Size.X, chart.Size.Y, model.Title, null, options.Theme);
        view.Scene.Chart = view;
        view._options = options;
        view.Mark(options.Crosshair, options.Highlight);
        return view;
    }

    /// <summary>
    /// Draws what the chart and its data are now, with the same options. <see cref="Scene"/> stays the same object. A line, area, bar, step,
    /// scatter or histogram chart allocates nothing for it once it has been drawn at its largest, except for labels it did not have before.
    /// </summary>
    /// <remarks>What <see cref="Mark(ChartHit?)"/> marked stays marked: the same sample of a <see cref="TimeSeries"/> while it is kept, and else the same index.</remarks>
    /// <exception cref="InvalidOperationException">
    /// The settings of the chart do not fit each other or the data; the message says how, and the drawing is empty until an update succeeds. Or
    /// the chart is part of a Mermaid diagram.
    /// </exception>
    public void Update() => UpdateMarked(_options ?? default);

    /// <summary>Draws what the chart and its data are now, with other options.</summary>
    /// <param name="options">The size, colours and font; the chart's own when null, not those it had.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size in the options is not from 1 to 16384.</exception>
    /// <inheritdoc cref="Update()" path="/remarks"/>
    /// <inheritdoc cref="Update()" path="/exception"/>
    public void Update(ChartOptions? options) => UpdateMarked(ChartSettings.From(options));

    private void UpdateMarked(in ChartSettings settings) {
        // Old samples leave a history, so what was marked has another index now, or none.
        double? moving = _highlight is var (s, i) && (uint)s < (uint)_series.Length && _series[s] is var marked && (uint)i < (uint)marked.Count
            && marked.Source.Data is not HostData && marked.Source.Data.HasTimes && marked.Kind != PlotKind.Histogram ? marked.X[i] : null;
        Update(settings with { Crosshair = _crosshair, Highlight = _highlight });
        if (moving is { } time && _highlight is var (series, index) && (uint)series < (uint)_series.Length) {
            Plotted now = _series[series];
            int at = Array.BinarySearch(now.X, 0, now.Count, time);
            if (at != index)
                Mark(_crosshair, at < 0 ? null : (series, at));
        }
    }

    /// <summary>
    /// Arranges it again from what its model and data are now. <see cref="Scene"/> is the same object with a new drawing. Charts with
    /// axes allocate nothing for it once their buffers are large enough, except for labels they did not have before.
    /// </summary>
    /// <exception cref="ArgumentException">As from arranging the model. The chart is empty until an update succeeds.</exception>
    /// <exception cref="InvalidOperationException">It is part of a Mermaid diagram, which is arranged as a whole.</exception>
    internal void Update(in ChartSettings options) {
        if (_options is null)
            throw new InvalidOperationException("A chart in a Mermaid diagram cannot be updated; arrange the diagram again.");
        options.Validate();
        try {
            _chart.Reset(Canvas(options));
            _chart.TitleRoom = TitleRoom(options);
            Build(options);
        }
        catch {
            Vacate();
            throw;
        }
        _chart.Scene.BuildInto(Scene, _chart.Size.X, _chart.Size.Y);
        (Scene.Look, Scene.AuthoredTitle, _options) = (options.Theme, _model.Title, options);
        (_crosshair, _highlight) = (options.Crosshair, options.Highlight);
        DrawMarks();
    }

    /// <summary>
    /// Moves the crosshair (an X coordinate) and the highlight, or takes them away, without arranging anything; the drawing is
    /// as if they had been in the options. Works on Mermaid's charts too. Returns false when they are where they were.
    /// </summary>
    internal bool Mark(double? crosshair = null, (int Series, int Index)? highlight = null) {
        if (_crosshair == crosshair && _highlight == highlight)
            return false;
        (_crosshair, _highlight) = (crosshair, highlight);
        DrawMarks();
        return true;
    }

    /// <summary>Marks what a hit found, or nothing when it is null, without arranging anything.</summary>
    /// <param name="hit">What <see cref="HitTest"/> found.</param>
    /// <returns>False when that was marked already, so there is nothing to draw.</returns>
    public bool Mark(ChartHit? hit) => Mark(_crosshair, hit is { } at ? (at.Series, at.Index) : null);

    /// <summary>A hit in words, for a tooltip: the series' name, where it is and its value, written as on the axes.</summary>
    /// <param name="hit">What <see cref="HitTest"/> found.</param>
    public string Describe(ChartHit hit) {
        string name = _content || hit.Series >= _series.Length ? string.Empty : _series[hit.Series].Source.Name ?? string.Empty;
        string at = DescribeX(hit), value = DescribeY(hit);
        return (name.Length == 0 || name == at ? string.Empty : name + ", ") + at + ": " + value;
    }

    private void DrawMarks() {
        _marks.Clear();
        if (_content || _shaped)
            MarkShape();
        else if (_radial)
            MarkRadial();
        else
            MarkPlot();
        Scene.SetMarks(_marks.Commands, _marks.Points, _marks.Dashes);
    }

    /// <summary>After an update that failed: nothing is drawn or found.</summary>
    private void Vacate() {
        (_series, _radial, _shaped, _content, _nameOf) = ([], false, false, false, null);
        (_left, _top, _right, _bottom) = (0, 0, 0, 0);
        _shapes.Clear();
        _chart.Reset(_chart.Options);
        _chart.Scene.BuildInto(Scene, _chart.Size.X, _chart.Size.Y);
        (_x, _y) = (_ownX, _ownY);
        DrawMarks();
    }

    private static LayoutSettings Canvas(in ChartSettings options) => new() { Font = options.Font, Margin = options.Margin, Theme = options.Theme, Culture = options.Culture, Now = options.Now?.DateTime };

    private static float TitleRoom(in ChartSettings options) => options.Width > 0 ? MathF.Max(1, options.Width - (options.Margin * 2)) : float.PositiveInfinity;

    /// <summary>Draws on another diagram's canvas, as Mermaid's charts do, at the size the chart needs.</summary>
    internal static ChartView Draw(ChartModel model, PixelChart chart, int width = 0, int height = 0) => Draw(model, chart, width, height, out _);

    internal static ChartView Draw(ChartModel model, PixelChart chart, int width, int height, out int valueLabels, float? availableWidth = null) {
        var view = new ChartView(model, chart);
        valueLabels = view.Build(new ChartSettings { Width = width, Height = height, Margin = chart.Margin, Font = chart.Font, Theme = chart.Options.Theme, Culture = chart.Options.Culture }, availableWidth);
        chart.Scene.Chart = view;
        return view;
    }

    private int Build(in ChartSettings options, float? availableWidth = null) {
        _ownX.Zone = _ownY.Zone = options.TimeZone ?? TimeZoneInfo.Utc;
        Reset();
        if (_model.Content is { } content) {
            DrawContent(content, options);
            return 0;
        }
        Read();
        return Draw(options, availableWidth);
    }

    internal void Attach(PixelScene scene) {
        Scene = scene;
        if (scene.AuthoredTitle is null && !string.IsNullOrEmpty(_model.Title))
            scene.AuthoredTitle = _model.Title;
        if (_highlight is not null)
            DrawMarks();
    }

    // ----- data

    private static InvalidOperationException Wrong(string message) => new(message);

    private void Read() {
        bool histogram = false, box = false, others = false, round = false, shaped = false;
        foreach (Plotted series in _series) {
            if (series.Kind > PlotKind.Kagi)
                throw Wrong($"There is no chart kind {series.Kind}.");
            if (!(series.Source.LineWidth is >= 0 and <= 64))
                throw Wrong("A line's width must be from 0 to 64.");
            if (!series.Shown)
                continue;
            series.Count = series.Source.Data.CopyTo(ref series.X, ref series.Y);
            histogram |= series.Kind == PlotKind.Histogram;
            box |= series.Kind == PlotKind.BoxPlot;
            others |= series.Kind is < PlotKind.Histogram or PlotKind.Waterfall;
            shaped |= IsShaped(series.Kind);
            round |= IsRadial(series.Kind);
            if (series.Kind == PlotKind.ErrorBars && (series.Source.Lower.Length != series.Count || series.Source.Upper.Length != series.Count))
                throw Wrong("Error bars need a lower and an upper end for each value.");
        }
        if ((histogram ? 1 : 0) + (box ? 1 : 0) + (others ? 1 : 0) + (round ? 1 : 0) + (shaped ? 1 : 0) > 1)
            throw Wrong("Histograms, box plots, round charts, heatmaps, Marimekko and Kagi charts cannot share a chart with other kinds.");
        if (_horizontal && shaped)
            throw Wrong("Heatmaps, Marimekko and Kagi charts cannot be turned.");
        if (_y.Scale == ChartScale.Category)
            throw Wrong("The Y axis cannot have categories; turn the chart instead.");
        if (round)
            Radial();
        else if (shaped)
            Shaped();
        else if (histogram)
            Histogram();
        else if (box)
            Boxes();
        else
            Cartesian();
    }

    private void Cartesian() {
        int categories = 0;
        bool category = _x.IsCategory;
        if (category && Array.Exists(_series, static series => series.Shown && series.Source.Data.HasTimes))
            throw Wrong("A chart of times has no categories.");
        double low = double.PositiveInfinity, high = double.NegativeInfinity, spacing = double.PositiveInfinity;
        int most = 0;
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            most = Math.Max(most, series.Count);
            bool bar = series.Kind is PlotKind.Bars or PlotKind.Waterfall;
            double previous = double.NaN;
            for (int i = 0; i < series.Count; i++) {
                double x = _x.Transform(series.X[i]);
                if (!double.IsFinite(x)) {
                    // A point that cannot be placed is a gap.
                    series.Y[i] = double.NaN;
                    continue;
                }
                (low, high) = (Math.Min(low, series.X[i]), Math.Max(high, series.X[i]));
                if (category)
                    categories = Math.Max(categories, (int)Math.Min(int.MaxValue - 1, Math.Floor(series.X[i] + 1.5)));
                if (bar && x > previous)
                    spacing = Math.Min(spacing, x - previous);
                else if (bar && x < previous)
                    spacing = Math.Min(spacing, previous - x);
                previous = x;
            }
            if (bar && (!_stacked || _barCount == 0))
                series.Bar = _barCount++;
            else if (bar)
                series.Bar = 0;
        }
        categories = Math.Max(categories, _model.XAxis.Names?.Count ?? 0);
        if (category && categories > 100_000)
            throw Wrong("A category axis can have at most 100000 categories.");
        _x.Reset(_model.XAxis, categories, _x.Scale);
        double pad = 0;
        if (_barCount > 0 && !category) {
            if (double.IsInfinity(spacing))
                spacing = most > 1 && high > low ? (high - low) / (most - 1) : _x.Scale == ChartScale.Time ? 1 : _x.Scale == ChartScale.Logarithmic ? 0.1 : 1;
            pad = spacing / 2;
        }
        // Points fill the plot's width, so the ends of X stay where the data's are.
        _x.Fit(low, high, pad, 8, nice: false, reversible: _model.ReversibleAxes);
        double slots = category ? Math.Max(1, categories) : _barCount == 0 ? 1 : Math.Max(1, (Math.Abs(_x.Span) / spacing) + (_model.XAxis.Minimum is null || _model.XAxis.Maximum is null ? 0 : 1));
        _barHalf = (float)(0.35 / slots);
        if (_stacked) {
            Stack(areas: false);
            Stack(areas: true);
        }
        Waterfall();
        (low, high) = (double.PositiveInfinity, double.NegativeInfinity);
        bool logarithmic = _y.Scale == ChartScale.Logarithmic;
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            ReadOnlySpan<double> lower = series.Source.Lower.Span, upper = series.Source.Upper.Span;
            for (int i = 0; i < series.Count; i++) {
                double value = series.Top(i);
                if (!double.IsFinite(_y.Transform(value)))
                    continue;
                (low, high) = (Math.Min(low, value), Math.Max(high, value));
                // Bars and areas show a distance from zero, which a logarithmic axis does not have.
                if (!logarithmic && series.Kind is PlotKind.Bars or PlotKind.Area or PlotKind.Stem or PlotKind.Waterfall)
                    (low, high) = (Math.Min(low, 0), Math.Max(high, 0));
                if (series.Kind == PlotKind.ErrorBars) {
                    if (double.IsFinite(_y.Transform(lower[i])))
                        low = Math.Min(low, lower[i]);
                    if (double.IsFinite(_y.Transform(upper[i])))
                        high = Math.Max(high, upper[i]);
                }
            }
        }
        if (_model.Stacking == ChartStacking.Percent && _y.Scale != ChartScale.Linear)
            throw Wrong("Percentages need a linear Y axis.");
        if (_stacked && logarithmic)
            throw Wrong("A logarithmic Y axis cannot show stacks.");
        _y.Fit(low, high, 0, 8, reversible: _model.ReversibleAxes);
    }

    private readonly Dictionary<double, (double Up, double Down, double Sum, int Present)> _totals = [];

    /// <summary>Where each stacked value starts and ends. Points stack on those with the same X.</summary>
    private void Stack(bool areas) {
        PlotKind kind = areas ? PlotKind.Area : PlotKind.Bars;
        int height = 0;
        bool percent = _model.Stacking == ChartStacking.Percent;
        Dictionary<double, (double Up, double Down, double Sum, int Present)> totals = _totals;
        totals.Clear();
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind != kind)
                continue;
            height++;
            series.Stand();
            double previous = double.NegativeInfinity;
            for (int i = 0; i < series.Count; i++) {
                if (areas) {
                    if (!(series.X[i] > previous))
                        throw Wrong("Stacked areas need X coordinates that increase.");
                    previous = series.X[i];
                }
                if (double.IsNaN(series.Y[i]))
                    continue;
                if (series.Y[i] < 0 && (areas || percent))
                    throw Wrong(areas ? "Stacked areas cannot be negative." : "Percentages cannot be negative.");
                (double up, double down, double sum, int present) = totals.GetValueOrDefault(series.X[i]);
                totals[series.X[i]] = (up, down, sum + series.Y[i], present + 1);
            }
        }
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind != kind)
                continue;
            for (int i = 0; i < series.Count; i++) {
                (double up, double down, double sum, int present) = totals.GetValueOrDefault(series.X[i]);
                // Where one area has a gap, those above it have nothing to stand on.
                if (double.IsNaN(series.Y[i]) || (areas && present != height) || (percent && sum == 0)) {
                    series.From![i] = series.To![i] = double.NaN;
                    continue;
                }
                double value = percent ? series.Y[i] / sum * 100 : series.Y[i], from = value >= 0 ? up : down;
                (series.From![i], series.To![i]) = (from, from + value);
                if (!double.IsFinite(from + value))
                    throw Wrong("A stack's total is too large.");
                totals[series.X[i]] = value >= 0 ? (from + value, down, sum, present) : (up, from + value, sum, present);
            }
        }
    }

    private void Histogram() {
        if (_x.IsCategory)
            throw Wrong("A histogram's X axis is its values, which are not categories.");
        if (_model.Bins is < 1 or > 1000)
            throw Wrong("A histogram has from 1 to 1000 ranges.");
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        int count = 0;
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            int own = 0;
            for (int i = 0; i < series.Count; i++) {
                if (!double.IsFinite(_x.Transform(series.Y[i])))
                    continue;
                own++;
                (low, high) = (Math.Min(low, series.Y[i]), Math.Max(high, series.Y[i]));
            }
            count = Math.Max(count, own);
            series.Bar = _barCount++;
        }
        _x.Fit(low, high, 0, 8, nice: false);
        int bins = _model.Bins ?? Math.Clamp((int)Math.Ceiling(Math.Sqrt(count)), 1, 100);
        double most = 0;
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            (double[] starts, double[] counts) = series.Spare(bins);
            for (int i = 0; i < series.Count; i++) {
                double at = _x.Fraction(series.Y[i]);
                if (at is >= 0 and <= 1)
                    counts[Math.Min(bins - 1, (int)(at * bins))]++;
            }
            for (int i = 0; i < bins; i++) {
                starts[i] = _x.At((i + 0.5) / bins);
                most = Math.Max(most, counts[i]);
            }
            series.Swap();
            series.Count = bins;
        }
        _barHalf = 0.5f / bins;
        _y.Fit(_y.Scale == ChartScale.Logarithmic ? Math.Min(1, Math.Max(1, most)) : 0, Math.Max(1, most), 0, 8);
    }

    // The axis of box plots, kept so another update allocates nothing.
    private readonly List<string> _boxNames = [];
    private ChartAxis? _boxAxis;
    private AxisScale? _boxScale;

    private void Boxes() {
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        int at = 0;
        _boxNames.Clear();
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            (double[] places, double[] values) = series.Spare(series.Count);
            int kept = 0;
            foreach (double value in series.Y.AsSpan(0, Math.Min(series.Count, series.Y.Length))) {
                if (double.IsFinite(_y.Transform(value)))
                    values[kept++] = value;
            }
            _boxNames.Add(series.Source.Name ?? (at + 1).ToString(CultureInfo.InvariantCulture));
            // Kept in order, so the points beyond the whiskers are at its ends.
            Span<double> sorted = values.AsSpan(0, kept);
            sorted.Sort();
            Array.Fill(places, at++);
            series.Swap();
            series.Count = kept;
            if (kept == 0)
                continue;
            series.Box = ChartStatistics.Summarize(sorted);
            (low, high) = (Math.Min(low, sorted[0]), Math.Max(high, sorted[^1]));
        }
        _boxAxis ??= new ChartAxis { Scale = ChartScale.Category, Names = _boxNames };
        _boxAxis.Title = _model.XAxis.Title;
        _x = _boxScale ??= new AxisScale(_boxAxis);
        _x.Reset(_boxAxis, at);
        _x.Fit(0, 0, 0, 8);
        _barHalf = 0.25f / Math.Max(1, at);
        _y.Fit(low, high, 0, 8);
    }

    private bool IsBoxes => Array.Exists(_series, static series => series.Shown && series.Kind == PlotKind.BoxPlot);

    // ----- places

    private Vector2 Place(double x, double y) => PlaceAt(_x.Fraction(x), _y.Fraction(y));

    private Vector2 PlaceAt(double alongX, double alongY) {
        // Far outside is as good as anywhere outside, and a float can hold it.
        float fx = (float)Math.Clamp(alongX, -1e4, 1e4), fy = (float)Math.Clamp(alongY, -1e4, 1e4);
        return _horizontal ? new(Between.Lerp(_left, _right, fy), ReverseHorizontalX ? Between.Lerp(_bottom, _top, fx) : Between.Lerp(_top, _bottom, fx))
            : new(Between.Lerp(_left, _right, fx), Between.Lerp(_bottom, _top, fy));
    }

    private bool ReverseHorizontalX => _horizontal && _model.ReversibleAxes && !_x.IsCategory;

    /// <summary>Zero, or the end of the axis nearest to it.</summary>
    private double Baseline => _y.Scale == ChartScale.Logarithmic || _model.ReversibleAxes && (_y.Minimum >= 0 || _y.Maximum < 0)
        ? 0 : Math.Clamp(_y.Fraction(0), 0, 1);

    /// <summary>A bar's corners, inside the plot. Empty for a gap and for one outside.</summary>
    private (Vector2 Min, Vector2 Max) Bar(Plotted series, int index) {
        double value = _y.Fraction(series.Top(index)), from = series.From is null ? Baseline : _y.Fraction(series.From[index]), x = _x.Fraction(series.X[index]);
        if (!double.IsFinite(value) || !double.IsFinite(from) || !double.IsFinite(x))
            return default;
        double width = 2.0 * _barHalf / (_xyLook is not null ? 1 : Math.Max(1, _barCount));
        double start = x - _barHalf + (_xyLook is not null ? 0 : width * Math.Max(0, series.Bar));
        double low = Math.Clamp(start, 0, 1), high = Math.Clamp(start + width, 0, 1);
        Vector2 a = PlaceAt(low, Math.Clamp(from, 0, 1)), b = PlaceAt(high, Math.Clamp(value, 0, 1));
        (Vector2 min, Vector2 max) = (Vector2.Min(a, b), Vector2.Max(a, b));
        if (_xyLook is not null || high <= low)
            return (min, max);
        // However close the points are, a bar inside the plot is at least a pixel wide.
        if (_horizontal)
            (min.Y, max.Y) = AtLeastAPixel(min.Y, max.Y, _top, _bottom);
        else
            (min.X, max.X) = AtLeastAPixel(min.X, max.X, _left, _right);
        return (min, max);

        static (float, float) AtLeastAPixel(float start, float end, float first, float last) {
            if (end - start >= 1)
                return (start, end);
            start = Math.Clamp(((start + end) / 2) - 0.5f, first, MathF.Max(first, last - 1));
            return (start, start + 1);
        }
    }

    /// <summary>A bar's corners, for tests.</summary>
    internal (Vector2 Min, Vector2 Max) BarAt(int series, int index) => Bar(_series[series], index);

    /// <summary>Where a series shows a point, whether or not that is inside the plot. NaN for a gap.</summary>
    private Vector2 Point(Plotted series, int index) {
        double x = _x.Fraction(series.X[index]), y = _y.Fraction(series.Top(index));
        if (!double.IsFinite(x) || !double.IsFinite(y))
            return new(float.NaN);
        if (_xyLook is null && series.Kind is (PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall)) {
            double width = 2.0 * _barHalf / Math.Max(1, _barCount);
            x = x - _barHalf + (width * (Math.Max(0, series.Bar) + 0.5));
        }
        return PlaceAt(x, y);
    }

    private bool Inside(Vector2 point) => point.X >= _left - 0.01f && point.X <= _right + 0.01f && point.Y >= _top - 0.01f && point.Y <= _bottom + 0.01f;

    // ----- hovering

    /// <summary>The data coordinates of a point of the drawing, or null outside the plot and where there are no axes of numbers: on round charts, heatmaps, Marimekko and Kagi charts, and content.</summary>
    internal (double X, double Y)? ToData(Vector2 position) {
        if (_radial || _shaped || !Inside(position) || _right <= _left || _bottom <= _top)
            return null;
        double across = (position.X - _left) / (_right - _left), down = (position.Y - _top) / (_bottom - _top);
        return _horizontal ? (_x.At(ReverseHorizontalX ? 1 - down : down), _y.At(across)) : (_x.At(across), _y.At(1 - down));
    }

    /// <summary>The pixel at the middle of a terminal cell of the drawing, at scale 1.</summary>
    internal static Vector2 OfCell(int column, int row, in RasterSettings options) =>
        new((column + 0.5f) * options.CellWidth, (row + 0.5f) * options.CellHeight);

    /// <summary>
    /// What is at a place in the drawing: the bar or slice it is in, or else the nearest point within <paramref name="reach"/>. Null when there is
    /// nothing. It allocates nothing.
    /// </summary>
    /// <param name="position">The place in pixels, from the top left corner of an image of scale 1.</param>
    /// <param name="reach">How far away a point can be, in pixels.</param>
    public ChartHit? HitTest(Vector2 position, float reach = 12) {
        if (_shaped)
            return HitShape(position);
        if (_radial)
            return HitRadial(position, reach);
        ChartHit? found = null;
        float nearest = reach * reach;
        // The last drawn is on top.
        for (int s = _series.Length - 1; s >= 0; s--) {
            Plotted series = _series[s];
            if (!series.Shown)
                continue;
            if (series.Kind == PlotKind.BoxPlot) {
                if (series.Count > 0 && BoxCorners(series) is var box && Within(position, box.Min, box.Max))
                    return BoxHit(s);
                continue;
            }
            bool bars = series.Kind is PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall;
            for (int i = 0; i < series.Count; i++) {
                Vector2 at = Point(series, i);
                if (!float.IsFinite(at.X))
                    continue;
                if (bars) {
                    (Vector2 min, Vector2 max) = Bar(series, i);
                    if (max.X > min.X && max.Y > min.Y && Within(position, min, max))
                        return Hit(s, i, at);
                    continue;
                }
                float distance = Vector2.DistanceSquared(at, position);
                if (distance < nearest && Inside(at)) {
                    nearest = distance;
                    found = Hit(s, i, at);
                }
            }
        }
        return found;

        static bool Within(Vector2 point, Vector2 min, Vector2 max) => Vector2.Clamp(point, min, max) == point;
    }

    /// <summary>
    /// The value whose place along the X axis is nearest, wherever the pointer is above or below it: for a tooltip that is there all over the plot.
    /// Of several series at that place, it is the one nearest to the pointer. On a bar it is that bar, and on a pie the slice. Null outside the plot
    /// and when there is nothing to find. It allocates nothing.
    /// </summary>
    /// <param name="position">The place in pixels, from the top left corner of an image of scale 1.</param>
    public ChartHit? NearestByX(Vector2 position) {
        if (_shaped || _radial)
            return HitTest(position);
        if (!Inside(position))
            return null;
        // The bar it is on, if any.
        ChartHit? found = HitTest(position, 0);
        if (found is not null)
            return found;
        float nearest = float.PositiveInfinity, aside = float.PositiveInfinity;
        for (int s = _series.Length - 1; s >= 0; s--) {
            Plotted series = _series[s];
            if (!series.Shown)
                continue;
            for (int i = 0; i < series.Count; i++) {
                Vector2 at = series.Kind == PlotKind.BoxPlot ? BoxHit(s).Position : Point(series, i);
                (float along, float across) = _horizontal ? (at.Y, at.X) : (at.X, at.Y);
                // A value above or below the plot has a place along it; one before or after it has none.
                if (!float.IsFinite(along + across) || along < (_horizontal ? _top : _left) - 0.01f || along > (_horizontal ? _bottom : _right) + 0.01f)
                    continue;
                float distance = MathF.Abs(along - (_horizontal ? position.Y : position.X)), beside = MathF.Abs(across - (_horizontal ? position.X : position.Y));
                if (distance < nearest - 0.01f || (distance <= nearest + 0.01f && beside < aside)) {
                    (nearest, aside) = (distance, beside);
                    found = series.Kind == PlotKind.BoxPlot ? BoxHit(s) : Hit(s, i, at);
                }
                if (series.Kind == PlotKind.BoxPlot)
                    break;
            }
        }
        return found;
    }

    /// <summary>What is in a terminal cell of the drawing; see <see cref="HitTest"/>.</summary>
    internal ChartHit? HitTestCell(int column, int row, in RasterSettings options) =>
        HitTest(OfCell(column, row, options), MathF.Max(options.CellWidth, options.CellHeight));

    /// <summary>
    /// Each visible series' point nearest an X coordinate, for a tooltip beside a <see cref="ChartSettings.Crosshair"/>. Series
    /// with no points are left out. Writes as many as fit in <paramref name="hits"/> and returns how many that is.
    /// </summary>
    internal int NearestAt(double x, Span<ChartHit> hits) {
        if (_shaped)
            return NearestShapes(x, hits);
        if (_radial)
            return NearestRadial(x, hits);
        int written = 0;
        double at = _x.Fraction(x);
        for (int s = 0; s < _series.Length && written < hits.Length; s++) {
            Plotted series = _series[s];
            if (!series.Shown || series.Kind == PlotKind.BoxPlot)
                continue;
            int best = -1;
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < series.Count; i++) {
                double distance = Math.Abs(_x.Fraction(series.X[i]) - at);
                if (distance < nearest && double.IsFinite(series.Top(i)))
                    (nearest, best) = (distance, i);
            }
            if (best >= 0)
                hits[written++] = Hit(s, best, Point(series, best));
        }
        return written;
    }

    private ChartHit Hit(int series, int index, Vector2 at) {
        Plotted plotted = _series[series];
        double x = plotted.Kind == PlotKind.Histogram ? _x.At(index / (double)plotted.Count) : plotted.X[index];
        return new(series, index, x, plotted.Y[index], at);
    }

    private ChartHit BoxHit(int series) {
        Plotted box = _series[series];
        return new(series, 0, box.X[0], box.Box.Median, Place(box.X[0], box.Box.Median));
    }

    /// <summary>A hit's X coordinate as the axis would show it, with a time in full.</summary>
    internal string DescribeX(in ChartHit hit) => _nameOf is not null ? _nameOf(hit.Series, hit.Index) : _x.Describe(hit.X, _chart.Options.Culture);

    /// <summary>A hit's value as the axis would show it.</summary>
    internal string DescribeY(in ChartHit hit) => _shaped && (_y.IsCategory || _content) ? PixelChart.Number(hit.Y, _chart.Options.Culture) : _y.Describe(hit.Y, _chart.Options.Culture);
}
