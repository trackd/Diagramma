using System.Numerics;

namespace Diagramma.Charts;

/// <summary>
/// Charts whose parts are places of their own rather than points on axes: heatmaps, Marimekko and Kagi charts, and content.
/// They are drawn together with the list of shapes that hovering looks through.
/// </summary>
public sealed partial class ChartView {
    private const int Rise = 0x54a24b, Fall = 0xe45756;
    private readonly List<ChartShape> _shapes = [];
    /// <summary>The already-arranged hit geometry, for source-owning Mermaid layouts.</summary>
    internal ReadOnlySpan<ChartShape> ContentShapes => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_shapes);
    private Func<int, int, string>? _nameOf;
    private bool _shaped;
    private double _coldest, _hottest;
    /// <summary>The largest number written on slices and cells, without its sign, so that all are written alike.</summary>
    private double _largest;
    // A Marimekko chart's columns: where each ends, as a part of the width.
    private double[] _widths = [];
    private readonly List<(int Column, double From, double To, int Point, bool Yang, bool Joint)> _kagi = [];

    /// <summary>Viridis, from dark to light.</summary>
    private static readonly int[] s_heat = [0x440154, 0x414487, 0x2a788e, 0x22a884, 0x7ad151, 0xfde725];

    private static bool IsShaped(PlotKind kind) => kind is PlotKind.Heatmap or PlotKind.Marimekko or PlotKind.Kagi;

    /// <summary>The color of a part of a scale from 0 to 1.</summary>
    private int HeatColor(double part) {
        IReadOnlyList<int>? own = _model.HeatColors is { Count: > 0 } set ? set : null;
        int last = (own?.Count ?? s_heat.Length) - 1;
        double at = Math.Clamp(part, 0, 1) * last;
        int low = Math.Min((int)at, last), high = Math.Min(low + 1, last);
        (low, high) = own is null ? (s_heat[low], s_heat[high]) : (own[low], own[high]);
        double mix = at - Math.Min((int)at, last);
        int result = 0;
        for (int shift = 16; shift >= 0; shift -= 8)
            result |= (int)Math.Round(Between.Lerp((low >> shift) & 255, (high >> shift) & 255, mix)) << shift;
        return result;
    }

    // ----- reading

    // What the shapes are read into, kept from one drawing to the next: the points' names, the columns' and the rows'.
    private readonly List<string> _names = [], _columnNames = [], _rowNames = [];
    private readonly List<(double, string)> _columnTicks = [];
    private double[] _columnSums = [];
    private ChartAxis? _nameAxis, _columnAxis, _rowAxis, _shareAxis, _percentAxis;
    private AxisScale? _nameScale, _columnScale, _rowScale, _shareScale, _percentScale;
    private Func<int, int, string>? _pointName;

    /// <summary>The scale of a chart's own axis of slots.</summary>
    private static AxisScale Slots(ref ChartAxis? axis, ref AxisScale? scale, IReadOnlyList<string>? names, int count) {
        axis ??= new ChartAxis { Scale = ChartScale.Category };
        axis.Names = names;
        scale ??= new AxisScale(axis, count);
        scale.Reset(axis, count);
        return scale;
    }

    /// <summary>The heatmap's row names, from the last series up: a series without a name is called by its number.</summary>
    private void RowNames(Plotted[] shown) {
        _rowNames.Clear();
        for (int i = shown.Length; i > 0; i--)
            _rowNames.Add(shown[i - 1].Source.Name ?? i.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>What the points are called along X, whatever kind of axis that is.</summary>
    private void Names(Plotted longest) {
        _names.Clear();
        AxisScale scale;
        if (_xScale == ChartScale.Category || _model.XAxis.Names is not null) {
            scale = Slots(ref _nameAxis, ref _nameScale, _model.XAxis.Names, longest.Count);
            for (int i = 0; i < longest.Count; i++)
                _names.Add(scale.Describe(i, _chart.Options.Culture));
            return;
        }
        scale = _nameScale ??= new AxisScale(_model.XAxis);
        scale.Reset(_model.XAxis, 0, _xScale);
        scale.Zone = _ownX.Zone;
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < longest.Count; i++)
            (low, high) = (Math.Min(low, longest.X[i]), Math.Max(high, longest.X[i]));
        scale.Fit(low, high, 0, 8, nice: false);
        for (int i = 0; i < longest.Count; i++)
            _names.Add(scale.Named(longest.X[i], _chart.Options.Culture));
    }

    private void Shaped() {
        _shaped = true;
        Plotted[] shown = Shown();
        PlotKind kind = shown[0].Kind;
        foreach (Plotted series in shown) {
            if (series.Kind != kind)
                throw Wrong("A chart can have only one of heatmap, Marimekko and Kagi.");
        }
        if (_model.Annotations.Count > 0 || (_model.Thresholds.Count > 0 && (kind != PlotKind.Kagi || AnyThreshold(static threshold => threshold.OnX))))
            throw Wrong("Heatmaps, Marimekko and Kagi charts have no annotations, and only a Kagi chart has thresholds, on its values.");
        Plotted longest = shown[0];
        foreach (Plotted series in shown) {
            if (series.Count > longest.Count)
                longest = series;
        }
        if (longest.Count > 100_000)
            throw Wrong("A chart of this kind can have at most 100000 columns.");
        foreach (Plotted series in shown) {
            for (int i = 0; i < series.Count; i++) {
                if (series.X[i] != longest.X[i])
                    throw Wrong("The series must have the same X coordinates.");
            }
        }
        Names(longest);
        switch (kind) {
            case PlotKind.Heatmap: {
                (_coldest, _hottest) = (double.PositiveInfinity, double.NegativeInfinity);
                foreach (Plotted series in shown) {
                    for (int i = 0; i < series.Count; i++) {
                        if (double.IsFinite(series.Y[i]))
                            (_coldest, _hottest) = (Math.Min(_coldest, series.Y[i]), Math.Max(_hottest, series.Y[i]));
                    }
                }
                (_coldest, _hottest) = (_model.YAxis.Minimum ?? Finite(_coldest, 0), _model.YAxis.Maximum ?? Finite(_hottest, 1));
                if (_coldest > _hottest)
                    throw Wrong("A heatmap's minimum must not be more than its maximum.");
                _largest = Math.Max(Math.Abs(_coldest), Math.Abs(_hottest));
                // Rows from the top down, as they are listed.
                Columns(_names);
                RowNames(shown);
                _y = Slots(ref _rowAxis, ref _rowScale, _rowNames, shown.Length);
                _y.Fit(0, 0, 0, 8);
                break;
            }
            case PlotKind.Marimekko:
                Marimekko(shown, longest.Count);
                break;
            default:
                if (shown.Length > 1)
                    throw Wrong("A Kagi chart shows one series of prices.");
                Kagi(shown[0]);
                break;
        }

        static double Finite(double value, double otherwise) {
            return double.IsFinite(value) ? value : otherwise;
        }
    }

    private void Columns(List<string> names) {
        _x = Slots(ref _columnAxis, ref _columnScale, names, names.Count);
        _columnAxis!.Title = _model.XAxis.Title;
        _x.Fit(0, 0, 0, 8);
    }

    private void Marimekko(Plotted[] shown, int count) {
        double largest = 0, total = 0;
        foreach (Plotted series in shown) {
            for (int i = 0; i < series.Count; i++) {
                if (series.Y[i] < 0)
                    throw Wrong("A Marimekko chart's values cannot be negative.");
                if (double.IsFinite(series.Y[i]))
                    largest = Math.Max(largest, series.Y[i]);
            }
        }
        _largest = largest;
        Span<double> columns = Plotted.Sized(ref _columnSums, count).AsSpan(0, count);
        columns.Clear();
        foreach (Plotted series in shown) {
            series.Stand();
            for (int i = 0; i < series.Count; i++) {
                // Where it starts and ends in its column, before the column's total is known.
                series.From![i] = columns[i];
                if (largest > 0 && double.IsFinite(series.Y[i]))
                    columns[i] += series.Y[i] / largest;
                series.To![i] = columns[i];
            }
        }
        foreach (double column in columns)
            total += column;
        if (_widths.Length != count)
            _widths = new double[count];
        double sum = 0;
        for (int i = 0; i < count; i++) {
            sum += total > 0 ? columns[i] / total : 0;
            _widths[i] = sum;
        }
        foreach (Plotted series in shown) {
            for (int i = 0; i < series.Count; i++)
                (series.From![i], series.To![i]) = columns[i] > 0 ? (series.From[i] / columns[i], series.To[i] / columns[i]) : (double.NaN, double.NaN);
        }
        _columnTicks.Clear();
        for (int i = 0; i < count; i++) {
            if (columns[i] > 0)
                _columnTicks.Add((((i == 0 ? 0 : _widths[i - 1]) + _widths[i]) / 2, _names[i]));
        }
        _x = _shareScale ??= new AxisScale(_shareAxis ??= new ChartAxis { Minimum = 0, Maximum = 1, Ticks = _columnTicks });
        _x.Reset(_shareAxis!);
        _x.Fit(0, 1, 0, 8, nice: false);
        _y = _percentScale ??= new AxisScale(_percentAxis ??= new ChartAxis { Minimum = 0, Maximum = 100 });
        _percentAxis!.Unit = _model.YAxis.Unit ?? "%";
        _y.Reset(_percentAxis);
        _y.Fit(0, 100, 0, 8);
        _nameOf = PointName;
    }

    private Func<int, int, string> PointName => _pointName ??= (_, i) => _names[i];

    /// <summary>From fullscreen's <c>ChartMarket</c>: a new column when the price turns by the reversal, thick above the last shoulder and thin below the last waist.</summary>
    private void Kagi(Plotted series) {
        if (!(_model.Reversal > 0) || double.IsInfinity(_model.Reversal))
            throw Wrong("A Kagi chart's reversal must be more than zero.");
        int column = 0, direction = 0;
        double current = 0, shoulder = double.PositiveInfinity, waist = double.NegativeInfinity, low = double.PositiveInfinity, high = double.NegativeInfinity;
        bool active = false, yang = false;
        for (int i = 0; i < series.Count; i++) {
            double price = series.Y[i];
            if (!double.IsFinite(_y.Transform(price))) {
                if (active)
                    column += 2;
                (active, direction, shoulder, waist) = (false, 0, double.PositiveInfinity, double.NegativeInfinity);
                continue;
            }
            (low, high) = (Math.Min(low, price), Math.Max(high, price));
            if (!active) {
                (current, shoulder, waist, active, yang) = (price, price, price, true, false);
                _kagi.Add((column, price, price, i, yang, false));
                continue;
            }
            if (price == current)
                continue;
            int move = price > current ? 1 : -1;
            if (direction == 0) {
                (direction, yang) = (move, move > 0);
                // The point it starts with is drawn as what it turns out to start.
                _kagi[^1] = _kagi[^1] with { Yang = yang };
            }
            else if (direction != move) {
                if (Math.Abs(price - current) < _model.Reversal)
                    continue;
                if (direction > 0)
                    shoulder = current;
                else
                    waist = current;
                _kagi.Add((column, current, current, i, yang, true));
                column++;
                direction = move;
            }
            double crossing = yang ? waist : shoulder;
            if ((yang && price < waist) || (!yang && price > shoulder)) {
                _kagi.Add((column, current, crossing, i, yang, false));
                (yang, current) = (!yang, crossing);
            }
            _kagi.Add((column, current, price, i, yang, false));
            current = price;
        }
        // A column is named after the first point in it.
        _columnNames.Clear();
        for (int i = 0; i <= column && _kagi.Count > 0; i++)
            _columnNames.Add(string.Empty);
        for (int i = _kagi.Count - 1; i >= 0; i--)
            _columnNames[_kagi[i].Column] = _names[_kagi[i].Point];
        Columns(_columnNames);
        _nameOf = PointName;
        _y.Fit(low, high, 0, 8);
    }

    /// <summary>The columns and rows a chart of slots has, for a size of its own; 0 for one that has none.</summary>
    private int Rows => _shaped && _y.IsCategory ? _y.Slots : 0;

    // ----- drawing

    private void PaintShapes() {
        bool thick = false;
        _run.Clear();
        Plotted[] shown = Shown();
        switch (shown[0].Kind) {
            case PlotKind.Heatmap:
                for (int row = 0; row < shown.Length; row++) {
                    for (int i = 0; i < shown[row].Count; i++) {
                        double value = shown[row].Y[i];
                        if (!double.IsFinite(value))
                            continue;
                        double columns = Math.Max(1, _x.Slots), rows = shown.Length;
                        Cell(shown[row], i, PlaceAt(i / columns, 1 - ((row + 1) / rows)), PlaceAt((i + 1) / columns, 1 - (row / rows)),
                            new(new(HeatColor(_hottest > _coldest ? CartesianPlot.Ratio(_coldest, _hottest, value) : 0.5)), 0, 0), value);
                    }
                }
                break;
            case PlotKind.Marimekko:
                foreach (Plotted series in shown) {
                    for (int i = 0; i < series.Count; i++) {
                        if (series.To![i] > series.From![i])
                            Cell(series, i, PlaceAt(i == 0 ? 0 : _widths[i - 1], series.From[i]), PlaceAt(_widths[i], series.To[i]), series.Style, series.Y[i]);
                        else if (_model.ShowValues && double.IsFinite(series.Y[i]))
                            _valuesOmitted++;
                    }
                }
                break;
            default:
                for (int k = 0; k < _kagi.Count; k++) {
                    (int column, double from, double to, int point, bool yang, bool joint) = _kagi[k];
                    double at = _x.Fraction(column);
                    Vector2 a = PlaceAt(at, _y.Fraction(from)), b = PlaceAt(joint ? _x.Fraction(column + 1) : at, _y.Fraction(to));
                    // Pieces of one thickness are one line.
                    if (k == 0 || _kagi[k - 1].Yang != yang || _run.Count == 0 || _run[^1] != a) {
                        Flush();
                        _run.Clear();
                    }
                    if (_run.Count == 0)
                        _run.Add(a);
                    _run.Add(b);
                    thick = yang;
                    if (!joint && Clip(ref a, ref b)) {
                        Vector2 reach = new(_chart.Em(0.35f));
                        _shapes.Add(new(Vector2.Min(a, b) - reach, Vector2.Max(a, b) + reach, null, Array.IndexOf(_series, shown[0]), point, shown[0].Y[point]));
                    }
                }
                Flush();
                break;
        }

        void Flush() {
            _clipped.Clear();
            for (int i = 1; i < _run.Count; i++) {
                Vector2 a = _run[i - 1], b = _run[i];
                if (!Clip(ref a, ref b))
                    continue;
                if (_clipped.Count > 0 && _clipped[^1] != a)
                    Stroke();
                if (_clipped.Count == 0)
                    _clipped.Add(a);
                _clipped.Add(b);
            }
            Stroke();
        }

        void Stroke() {
            if (_clipped.Count > 1)
                _chart.Scene.StrokePolyline(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_clipped), KagiInk(thick), KagiWidth(thick), false);
            _clipped.Clear();
        }

        void Cell(Plotted series, int index, Vector2 a, Vector2 b, in MarkStyle style, double value) {
            (Vector2 min, Vector2 max) = (Vector2.Min(a, b), Vector2.Max(a, b));
            Vector2 size = max - min;
            float space = MathF.Min(size.X, size.Y) > 4 ? 0.5f : 0;
            _chart.Mark(min + new Vector2(space), max - new Vector2(space), style);
            _shapes.Add(new(min, max, null, Array.IndexOf(_series, series), index, value));
            if (!_model.ShowValues)
                return;
            string text = _chart.NumberText(value, _largest);
            if (_chart.Width(text) + 4 > size.X || _chart.Line > size.Y)
                _valuesOmitted++;
            else
                _chart.Text(text, (min.X + max.X) / 2, (min.Y + max.Y) / 2, GeometryAnchor.Middle, _chart.TextOn(style.Fill));
        }
    }

    private int KagiInk(bool rises) => _chart.Mark(rises ? Rise : Fall).Ink;
    private static float KagiWidth(bool rises) => rises ? 3 : 1.4f;

    /// <summary>A heatmap's legend: its colors from end to end, with their values. Returns its height.</summary>
    private float HeatLegend(float left, float top, float width, bool draw) {
        float gap = _chart.Em(0.5f), bar = _chart.Em(0.8f);
        if (!draw)
            return gap + _chart.Line;
        string low = _chart.NumberText(_coldest, _largest), high = _chart.NumberText(_hottest, _largest);
        float from = left + _chart.Width(low) + gap, length = MathF.Min(_chart.Em(12), width - _chart.Width(low) - _chart.Width(high) - (gap * 2)), y = top + gap + (_chart.Line / 2);
        if (length < 8)
            return gap + _chart.Line;
        const int Steps = 48;
        for (int i = 0; i < Steps; i++)
            _chart.Fill(from + (length * i / Steps), y - (bar / 2), (length / Steps) + 0.5f, bar, HeatColor((i + 0.5) / Steps));
        _chart.Text(low, left, y);
        _chart.Text(high, from + length + gap, y);
        return gap + _chart.Line;
    }

    /// <summary>The bars of a waterfall: each from where the one before it ended.</summary>
    private void Waterfall() {
        Plotted? series = null;
        int shown = 0;
        foreach (Plotted each in _series) {
            shown += each.Shown ? 1 : 0;
            if (each.Shown && each.Kind == PlotKind.Waterfall)
                series = each;
        }
        if (series is null)
            return;
        if (shown > 1)
            throw Wrong("A waterfall is one series, alone.");
        if (_y.Scale != ChartScale.Linear)
            throw Wrong("A waterfall needs a linear Y axis.");
        series.Stand();
        double total = 0;
        for (int i = 0; i < series.Count; i++) {
            if (!double.IsFinite(series.Y[i])) {
                series.From![i] = series.To![i] = double.NaN;
                continue;
            }
            series.From![i] = total;
            total += series.Y[i];
            series.To![i] = total;
            if (!double.IsFinite(total))
                throw Wrong("A waterfall's total is too large.");
        }
    }

    /// <summary>What rises is a tint in an outline and what falls is solid, so that neither needs its colour to be told from the other.</summary>
    private MarkStyle WaterfallStyle(Plotted series, int i) {
        int? own = series.Source.Colors is { } colors && i < colors.Count ? colors[i] : series.Source.Color?.Rgb;
        MarkStyle style = own is { } given ? _chart.Mark(given, true) : series.Y[i] > 0 ? _chart.Mark(Rise) : series.Y[i] < 0 ? _chart.Mark(Fall) : series.Style;
        return series.Y[i] < 0 ? style with { Fill = new(style.Ink) } : style;
    }

    /// <summary>Lines from the end of each bar of a waterfall to the start of the next.</summary>
    private void Connectors(Plotted series) {
        for (int i = 1; i < series.Count; i++) {
            if (!double.IsFinite(series.To![i - 1]) || !double.IsFinite(series.To[i]))
                continue;
            double y = _y.Fraction(series.To[i - 1]);
            Vector2 a = PlaceAt(_x.Fraction(series.X[i - 1]) + _barHalf, y), b = PlaceAt(_x.Fraction(series.X[i]) - _barHalf, y);
            if (float.IsFinite(a.X + a.Y + b.X + b.Y) && Clip(ref a, ref b))
                _chart.Scene.StrokeLine(a, b, PixelChart.Quiet with { Alpha = 150 }, 1);
        }
    }

    // ----- content

    private void DrawContent(ChartContent content, in ChartSettings options) {
        _shaped = true;
        if (_model.Plots.Count > 0)
            throw Wrong("A chart shows series or content, not both.");
        var canvas = new ContentCanvas(_chart, options, _model.Title, _shapes) { TitleRuns = _model.TitleRuns };
        content.Draw(canvas);
        if (canvas.NeedsFoot) {
            // How many there are is known when all is drawn: once more, with a line less.
            _chart.Reset(_chart.Options);
            _shapes.Clear();
            canvas = new ContentCanvas(_chart, options, _model.Title, _shapes) { TitleRuns = _model.TitleRuns, Foot = _chart.Line };
            content.Draw(canvas);
        }
        _nameOf = canvas.Name;
        (_left, _top, _right, _bottom) = (0, 0, _chart.Size.X, _chart.Size.Y);
        _x.Fit(0, 1, 0, 8);
        _y.Fit(0, 1, 0, 8);
    }

    private void MarkShape() {
        if (_highlight is not var (series, index))
            return;
        foreach (ChartShape shape in _shapes) {
            if (shape.Series != series || shape.Index != index)
                continue;
            if (shape.Outline is { } outline)
                _marks.StrokePolygon(outline, PixelScene.Foreground, 1.6f);
            else
                _marks.StrokeRectangle(shape.Min, shape.Max, 0, PixelScene.Foreground, 1.6f);
        }
    }

    // ----- hovering

    private static ChartHit HitOf(in ChartShape shape) => new(shape.Series, shape.Index, shape.Index, shape.Value, (shape.Min + shape.Max) / 2);

    private ChartHit? HitShape(Vector2 position) {
        // The last drawn is on top, and what is in something was drawn after it.
        for (int i = _shapes.Count - 1; i >= 0; i--) {
            if (_shapes[i].Contains(position))
                return HitOf(_shapes[i]);
        }
        return null;
    }

    private int NearestShapes(double x, Span<ChartHit> hits) {
        int written = 0, index = (int)Math.Clamp(Math.Round(x), -1, int.MaxValue / 2), last = -1;
        foreach (ChartShape shape in _shapes) {
            // A line can have several pieces for one point.
            if (written == hits.Length || shape.Index != index || shape.Series == last)
                continue;
            hits[written++] = HitOf(shape);
            last = shape.Series;
        }
        return written;
    }
}
