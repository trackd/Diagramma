using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Charts;

/// <summary>Pies, gauges, radial bars and radars: what is drawn around a center instead of along axes.</summary>
public sealed partial class ChartView {
    // Lanes of gauges and radial bars go from the edge inward, and leave a hole.
    private const double LaneSpan = 0.8, LaneFill = 0.8;
    private bool _radial;
    private Vector2 _center;
    private float _radius;
    private int _spokes;
    // A pie's slices: where each ends, as a part of the whole circle. A point without a slice ends where the one before does.
    private double[] _ends = [];
    private double[] _pieShares = [];
    private PixelText[] _spokeTexts = [];
    private readonly List<(string Text, int Color, MarkStyle Style)> _entries = [];
    // The legend's texts of the last drawing, and how many characters each has after its name.
    private (string Text, int Tail)[] _entryTexts = [];
    // The legend's first entries there is room for, their width, and the lines each may have; 0 for as many as it needs.
    private int _legendShown, _legendLines;
    private float _legendWrap;
    // The names of spokes a plain radar leaves out are counted below it, at this height.
    private int _spokesOmitted;
    private float _spokeNoteTop;
    private ChartAxis? _spokeAxis;
    private AxisScale? _spokeScale;

    private static bool IsRadial(PlotKind kind) => kind is >= PlotKind.Pie and <= PlotKind.Radar;

    private bool IsRadar => _series[First].Kind == PlotKind.Radar;

    /// <summary>A plain radar needs a value, and draws two as a line; a Mermaid radar is drawn with any number of axes, as Mermaid draws it.</summary>
    private int MinSpokes => _model.Look is RadarLook ? 0 : 1;

    /// <summary>
    /// Mermaid's <c>relativeRadius</c> as a part of the radius: the value clamped to [min, max] (to max when max is below min),
    /// and the centre for an empty range or a share that overflows.
    /// </summary>
    internal static double RadarShare(double value, double minimum, double maximum) {
        if (!(maximum > minimum || maximum < minimum))
            return 0;
        double clipped = Math.Min(Math.Max(value, minimum), maximum);
        if (clipped == maximum)
            return 1;
        if (clipped == minimum)
            return 0;
        double share = (clipped - minimum) / (maximum - minimum);
        return double.IsFinite(share) ? share : 0;
    }

    /// <summary>The one series of a pie, gauge or radial bars, and the first of a radar.</summary>
    private int First { get; set; }

    /// <summary>The spokes' names in so wide a room, on one line each when <paramref name="lines"/> is 1.</summary>
    private void SpokeTexts(bool any, in LabelFont font, float width, int lines = 0) {
        int count = any ? _spokes : 0;
        if (_spokeTexts.Length != count)
            _spokeTexts = count == 0 ? [] : new PixelText[count];
        for (int i = 0; i < count; i++)
            _spokeTexts[i] = lines == 0 ? _chart.Wrap(NameOf(i), font, width) : _chart.Fit(NameOf(i), font, width, lines);
    }

    /// <summary>Whether a spoke's name would stand on the last one drawn, or on the first.</summary>
    private bool SpokeNameHidden(int i, int named) => named >= 0 && (SpokeNamesMeet(i, named) || SpokeNamesMeet(i, 0));

    private int OmittedSpokes() {
        int omitted = 0, named = -1;
        for (int i = 0; i < _spokeTexts.Length; i++) {
            if (SpokeNameHidden(i, named))
                omitted++;
            else
                named = i;
        }
        return omitted;
    }

    /// <summary>The widest legend entry; there is one at least.</summary>
    private float WidestEntry(in LabelFont font) {
        float widest = font.Measure(_entries[0].Text);
        for (int i = 1; i < _entries.Count; i++)
            widest = Folds.Max(widest, font.Measure(_entries[i].Text));
        return widest;
    }

    private void Radial() {
        _radial = true;
        ReadOnlySpan<Plotted> shown = Shown();
        First = Array.IndexOf(_series, shown[0]);
        PlotKind kind = shown[0].Kind;
        foreach (Plotted series in shown) {
            if (series.Kind != kind)
                throw Wrong("A chart can have only one of pie, gauge, radial bars and radar.");
        }
        if (kind != PlotKind.Radar && shown.Length > 1)
            throw Wrong("A pie, a gauge and radial bars show one series, with a slice or a bar for each value.");
        if (_y.Scale != ChartScale.Linear)
            throw Wrong("A round chart needs a linear Y axis.");
        if (_model.Annotations.Count > 0 || (_model.Thresholds.Count > 0 && (kind != PlotKind.Gauge || AnyThreshold(static threshold => threshold.OnX))))
            throw Wrong("Round charts have no annotations, and only a gauge has thresholds, on its values.");
        if (_model.InnerRadius is not (>= 0 and <= 0.95f))
            throw Wrong("A pie's hole can be from 0 to 0.95 of it.");
        if (_model.Rings is < 0 or > 100)
            throw Wrong("A radar has from 0 to 100 rings.");
        int most = shown[0].Count;
        foreach (Plotted series in shown)
            most = Math.Max(most, series.Count);
        _spokes = Math.Max(most, kind == PlotKind.Radar ? _model.XAxis.Names?.Count ?? 0 : 0);
        if (_spokes > 10_000)
            throw Wrong("A round chart can show at most 10000 values.");
        _x = Slots(ref _spokeAxis, ref _spokeScale, _model.XAxis.Names, _spokes);
        _x.Fit(0, 0, 0, 8);
        if (kind == PlotKind.Pie) {
            Slices(shown[0]);
            _y.Fit(0, 1, 0, 8);
        }
        else if (kind == PlotKind.Radar) {
            double low = 0, high = double.NegativeInfinity;
            foreach (Plotted series in shown) {
                for (int i = 0; i < series.Count; i++) {
                    if (double.IsFinite(series.Y[i]))
                        (low, high) = (Math.Min(low, series.Y[i]), Math.Max(high, series.Y[i]));
                }
            }
            _y.Fit(low, double.IsFinite(high) ? high : 1, 0, _model.Rings ?? 5);
        }
        else {
            // A load: 0 to 100 unless the axis says otherwise.
            double low = _model.YAxis.Minimum ?? (_model.YAxis.Maximum is <= 0 ? _model.YAxis.Maximum.Value - 100 : 0);
            double high = _model.YAxis.Maximum ?? Math.Max(100, low + 100);
            _y.Fit(low, high, 0, 8, nice: false);
        }
    }

    private void Slices(Plotted series) {
        double largest = 0, total = 0, sum = 0;
        for (int i = 0; i < series.Count; i++) {
            if (series.Y[i] < 0)
                throw Wrong("A pie's values cannot be negative.");
            if (double.IsFinite(series.Y[i]))
                largest = Math.Max(largest, series.Y[i]);
        }
        _largest = _model.Look is PieLook ? 0 : largest;
        // Of the largest, so the total of large values is finite.
        for (int i = 0; i < series.Count && largest > 0; i++)
            total += double.IsFinite(series.Y[i]) ? series.Y[i] / largest : 0;
        bool modernPie = _model.Look is PieLook;
        // A Mermaid pie writes its shares as Mermaid 13 computes them, over the plain sum of the values, and leaves out the
        // slices under 1%.
        _pieShares = _model.Look is PieLook ? new double[series.Count] : [];
        double visible = 0;
        if (_model.Look is PieLook && total > 0) {
            (double unit, double whole) = PieShares.Total(series.Y.AsSpan(0, series.Count));
            for (int i = 0; i < series.Count; i++) {
                _pieShares[i] = PieShares.Share(series.Y[i], unit, whole);
                if (modernPie && PieShares.Drawn(_pieShares[i]))
                    visible += _pieShares[i];
            }
        }
        if (_ends.Length != series.Count)
            _ends = new double[series.Count];
        for (int i = 0; i < series.Count; i++) {
            if (modernPie && visible > 0 && PieShares.Drawn(_pieShares[i]))
                sum += _pieShares[i] / visible;
            else if (!modernPie && total > 0 && double.IsFinite(series.Y[i]))
                sum += series.Y[i] / largest / total;
            _ends[i] = sum;
        }
        // Close only a nonempty rendered circle; fully filtered pies keep zero-length arcs.
        for (int i = series.Count - 1; i >= 0 && total > 0 && (!modernPie || visible > 0); i--) {
            bool last = i == 0 || _ends[i] != _ends[i - 1];
            _ends[i] = 1;
            if (last)
                break;
        }
    }

    private (double Start, double End) Slice(int i) => (i == 0 ? 0 : _ends[i - 1], _ends[i]);

    private string NameOf(int i) => _x.Named(i, _chart.Options.Culture);

    /// <summary>A value's color: its own, else its series', else the palette's.</summary>
    private int ColorOf(Plotted series, int i) {
        if (series.Source.Colors is { } colors && i < colors.Count)
            return colors[i];
        if (series.Source.Color is { } color)
            return color.Rgb;
        if (series.Kind == PlotKind.Pie)
            return _chart.PieColor(i);
        if (series.Kind != PlotKind.Gauge)
            return _chart.SeriesColor(i);
        // A gauge says how bad its load is: by the model's bands, else green, yellow and red.
        double value = series.Y[i];
        for (int bandIndex = 0; bandIndex < _model.Bands.Count; bandIndex++) {
            ChartBand band = _model.Bands[bandIndex];
            if (value >= Math.Min(band.From, band.To) && value <= Math.Max(band.From, band.To))
                return band.Color;
        }
        return _y.Fraction(value) switch { < 0.6 => 0x54a24b, < 0.85 => 0xeeca3b, _ => 0xe45756 };
    }

    /// <summary>How a host's value is drawn: a color of the host's own is kept, one of the theme's stands out from what is behind it.</summary>
    private MarkStyle StyleOf(Plotted series, int i) {
        bool given = series.Source.Color.HasValue || (series.Source.Colors is { } colors && i < colors.Count);
        int? track = series.Kind != PlotKind.Pie && _chart.Options.Theme is { } theme ? ThemeVariables.Mix(theme.Text.Rgb, theme.Background.Rgb, TrackAlpha / 255.0) : null;
        return _chart.Mark(ColorOf(series, i), given, track);
    }

    /// <summary>The empty part of a gauge or a radial bar.</summary>
    private const byte TrackAlpha = 24;

    // ----- layout

    /// <summary>Places the circle, with the legend to its right. False when a given size leaves too little and there is something to give up.</summary>
    private bool LayoutRadial(in ChartSettings options, bool axes, bool legend, bool title) {
        PixelChart chart = _chart;
        float margin = chart.Margin;
        // A Mermaid pie or radar has Mermaid 13's one layout whatever the theme; the theme gives only its colours.
        _modernPie = _model.Look is PieLook;
        _modernRadar = _model.Look is RadarLook;
        if (_modernRadar)
            return LayoutMermaidRadar(axes, legend, title);
        if (_modernPie) {
            LabelFont font = PieFont(_pieLook.Paint.LegendSize, 17);
            LabelFont titleFont = PieFont(_pieLook.Paint.TitleSize, 25);
            Entries(legend);
            _pieLegendWidth = 0;
            _pieLegendRuns = legend ? StyledEntries(font) : null;
            for (int i = 0; i < _entries.Count; i++) {
                if (_pieLegendRuns?[i] is { } styled) {
                    _pieLegendWidth = MathF.Max(_pieLegendWidth, styled.Size.X);
                    continue;
                }
                string text = _entries[i].Text;
                foreach (Range line in text.AsSpan().Split('\n'))
                    _pieLegendWidth = MathF.Max(_pieLegendWidth, font.Measure(text[line]));
            }
            string position = _pieLook.LegendPosition;
            // Mermaid 13 (diagram-pie layout/layout.ts legendColumns): a row is 22 px and taller by its label's extra lines;
            // a legend taller than the pie's circle breaks into columns of the circle's height, except over the pie.
            (_pieLegendColumn, _pieLegendTop) = (new int[_entries.Count], new float[_entries.Count]);
            int columns = _entries.Count == 0 ? 0 : 1;
            float pieLegendHeight = 0, columnTop = 0, columnLimit = position == "center" ? float.PositiveInfinity : 2 * PieRadius;
            for (int i = 0; i < _entries.Count; i++) {
                float pitch = PieLegendRow + (_entries[i].Text.AsSpan().Count('\n') * font.LineHeight);
                if (columnTop > 0 && columnTop + pitch > columnLimit) {
                    columns++;
                    columnTop = 0;
                }
                (_pieLegendColumn[i], _pieLegendTop[i]) = (columns - 1, columnTop);
                columnTop += pitch;
                pieLegendHeight = MathF.Max(pieLegendHeight, columnTop);
            }
            float spread = Math.Max(0, columns - 1) * ((2 * PieLegendRow) + _pieLegendWidth);
            float centeredX = PieMiddle - ((spread + _pieLegendWidth) / 2) - PieLegendRow;
            float shiftX = position == "left" ? _pieLegendWidth + PieLegendRow + spread : 0;
            float shiftY = position == "top" ? pieLegendHeight + PieLegendRow : 0;
            _radius = PieRadius;
            _center = new(PieMiddle + shiftX, PieMiddle + shiftY);
            string? heading = string.IsNullOrEmpty(_model.Title) ? chart.Caption : _model.Title;
            float availableWidth = chart.Options.Width ?? 0;
            float titleWidth = MathF.Max(PieCanvas, availableWidth) - (chart.Margin * 2);
            float titleWrap = title && availableWidth > 0 && !string.IsNullOrEmpty(heading) && titleFont.Measure(heading) > titleWidth
                ? MathF.Max(titleFont.Size, titleWidth) : float.PositiveInfinity;
            _titleTop = chart.Begin(title ? _model.Title : null, titleFont, false, columns > 1 ? _center.X : PieMiddle, 20, (chart.Options.Theme?.PieTitle ?? chart.Options.Theme?.Text)?.Rgb, wrapWidth: titleWrap, runs: title ? _pieLook.Title : null);
            // The title's last line has its baseline at 25 (layout.ts titleBox: titleY, extra lines grow up), and the drawing grows
            // above by what passes its top.
            float titleExtra = 0;
            if (chart.TitleWidth > 0) {
                float extra = MathF.Max(0, _titleTop - (chart.Margin * 2) - titleFont.LineHeight);
                titleExtra = MathF.Max(0, titleFont.Ascent + extra - PieTitleBaseline);
                chart.SetTitleBottom(PieTitleBaseline - (titleFont.Size * 0.33f));
                chart.LowerTitle(titleExtra);
            }
            _center.Y += titleExtra;
            (_left, _top, _right, _bottom) = (_center.X - _radius, _center.Y - _radius, _center.X + _radius, _center.Y + _radius);
            _legendAt = position switch {
                // Beside the pie a legend taller than the circle starts at its top (layout.ts legendPlace sideY).
                "left" => new(PieMiddle - PieRadius - PieLegendRow, PieMiddle + MathF.Max(-PieRadius, -pieLegendHeight / 2)),
                "top" => new(centeredX, PieMiddle - PieRadius),
                "bottom" => new(centeredX, PieMiddle + PieRadius + PieLegendRow),
                "center" => new(centeredX, PieMiddle - (pieLegendHeight / 2)),
                _ => new(PieMiddle + PieRightLegendX, PieMiddle + MathF.Max(-PieRadius, -pieLegendHeight / 2))
            };
            _legendAt.Y += titleExtra;
            // A side legend keeps its 22 px lead with no rows, as v12 did (layout.ts legendPlace side).
            float pieWidth = position is "left" or "right" ? PieCanvas + PieMargin + PieLegendRow + _pieLegendWidth + spread : PieCanvas + PieMargin;
            _radialSize = new(pieWidth, (position is "top" or "bottom" ? PieCanvas + pieLegendHeight : PieCanvas) + titleExtra);
            Vector2 least = Vector2.Zero;
            _pieTitleShift = 0;
            // The drawing is the union of the canvas and all that is drawn (layout.ts Box): the title, and shares written past it.
            if (chart.TitleWidth > 0) {
                float middle = columns > 1 ? _center.X : PieMiddle, reach = chart.TitleWidth / 2;
                (least.X, _radialSize.X) = (MathF.Min(0, middle - reach), MathF.Max(_radialSize.X, middle + reach));
            }
            if (_pieLook.TextPosition > 1)
                IncludeShares(ref least);
            if (least != Vector2.Zero) {
                (_center, _legendAt, _radialSize, _pieTitleShift) = (_center - least, _legendAt - least, _radialSize - least, -least.X);
                (_left, _top, _right, _bottom) = (_left - least.X, _top - least.Y, _right - least.X, _bottom - least.Y);
                if (least.Y < 0)
                    chart.LowerTitle(-least.Y);
            }
            return true;
        }
        _titleTop = chart.Begin(title ? _model.Title : null);
        Plotted first = _series[First];
        bool half = first.Kind == PlotKind.Gauge;
        Entries(axes && (!IsRadar || LegendSays()));
        // A drawing too small for its legend still says how many names that leaves out.
        int lost = legend || !_model.ShowLegend || _model.Look is not null || (options.Height > 0 && options.Height < chart.Line * 6) ? 0 : _entries.Count;
        if (!legend)
            _entries.Clear();
        Vector2 legendSize = MeasureLegend(options, out bool legendFits);
        float legendWidth = legendSize.X, legendHeight = legendSize.Y;
        if (!legendFits)
            return false;
        float beside = _entries.Count == 0 ? 0 : legendWidth + chart.Em(1.5f);
        // Room for a radar's labels on every side of its circle.
        SpokeTexts(IsRadar && axes, chart.Font, chart.Em(9));
        _spokesOmitted = 0;
        float note = lost > 0 ? chart.Line : 0;
        float natural = chart.Em(IsRadar ? 12 : half ? 11 : 9.5f);
        (Vector2 low, Vector2 high) = Extent(natural);
        float radius = natural;
        if (options.Width > 0 || options.Height > 0) {
            radius = Room(options, natural);
            // Fewer lines, then shorter ones, until the circle has a size.
            for (int step = 0; step < 5 && radius < chart.Em(4) && _spokeTexts.Length > 0; step++) {
                (float wide, int lines) = step switch { 0 => (9f, 3), 1 => (9f, 2), 2 => (7f, 2), 3 => (5f, 2), _ => (5f, 1) };
                SpokeTexts(true, chart.Font, chart.Em(wide), lines);
                (low, high) = Extent(natural);
                radius = Room(options, natural);
            }
            if (radius < MinimumPlot / 2 && (axes || legend || title))
                return false;
            radius = MathF.Max(radius, 1);
            (low, high) = Extent(radius);
            // Names above and below reach further past a small circle than past the natural one.
            for (int round = 0; round < 4 && _spokeTexts.Length > 0 && Room(options, radius) is var less && less < radius - 0.1f; round++) {
                radius = MathF.Max(1, less);
                (low, high) = Extent(radius);
            }
        }
        _radius = radius;
        if (OmittedSpokes() > 0) {
            note = chart.Line;
            if (options.Height > 0) {
                radius = MathF.Max(1, MathF.Min(radius, Room(options, radius)));
                (low, high) = Extent(radius);
                _radius = radius;
            }
            _spokesOmitted = OmittedSpokes();
        }
        _spokesOmitted += lost;
        float width = high.X - low.X, height = high.Y - low.Y + note;
        float total = options.Height > 0 ? options.Height - margin - _titleTop : MathF.Max(height, legendHeight);
        float spare = options.Width > 0 ? MathF.Max(0, options.Width - (margin * 2) - width - beside) / 2 : 0;
        // A radar's legend starts at the top, and the others' are centered on their circle.
        float down = IsRadar && options.Height == 0 ? 0 : MathF.Max(0, (total - height) / 2);
        _center = new(margin + spare - low.X, _titleTop + down - low.Y);
        (_left, _top, _right, _bottom) = (_center.X - radius, _center.Y - radius, _center.X + radius, half ? _center.Y : _center.Y + radius);
        _spokeNoteTop = _center.Y + high.Y;
        _legendAt = new(margin + spare + width + chart.Em(1.5f), IsRadar ? _titleTop : _titleTop + MathF.Max(0, (total - legendHeight) / 2));
        _radialSize = new(_legendAt.X - (_entries.Count == 0 ? chart.Em(1.5f) : 0) + (_entries.Count == 0 ? 0 : legendWidth) + margin,
            _titleTop + (IsRadar ? MathF.Max(height, legendHeight) : total) + margin);
        return true;

        // The circle's radius, by what there is less what does not grow with it.
        float Room(in ChartSettings options, float r) {
            Vector2 around = high - low - (half ? new(r * 2, r) : new Vector2(r * 2));
            float wide = options.Width > 0 ? (options.Width - (margin * 2) - beside - around.X) / 2 : float.PositiveInfinity;
            float tall = options.Height > 0 ? (options.Height - _titleTop - margin - note - around.Y) / (half ? 1 : 2) : float.PositiveInfinity;
            return MathF.Min(MathF.Min(wide, tall), options.Width > 0 && options.Height > 0 ? float.PositiveInfinity : natural * 4);
        }

        (Vector2, Vector2) Extent(float r) {
            Vector2 a = new(-r, -r), b = new(r, half ? 0 : r);
            for (int i = 0; i < _spokeTexts.Length; i++) {
                Vector2 at = Label(i, r), reach = _spokeTexts[i].Size / 2;
                (a, b) = (Vector2.Min(a, at - reach), Vector2.Max(b, at + reach));
            }
            return (a, b);
        }
    }

    /// <summary>The legend's size: its entries wrapped, else on a line each, else as many as there is room for and the number of the others.</summary>
    private Vector2 MeasureLegend(in ChartSettings options, out bool fits) {
        fits = true;
        (_legendShown, _legendLines, _legendWrap) = (_entries.Count, 0, _chart.Em(IsRadar ? 14 : 16));
        if (_entries.Count == 0)
            return default;
        float key = _chart.Em(1.3f);
        if (options.Width > 0)
            _legendWrap = MathF.Min(_legendWrap, ((options.Width - (_chart.Margin * 2)) / 2) - key - _chart.Em(1.5f));
        // Room for three letters of each name before its value, or for all of it.
        float least = _chart.Em(3);
        for (int i = 0; i < _entries.Count && _entryTexts[i].Tail > 0; i++) {
            ReadOnlySpan<char> entry = _entries[i].Text;
            least = MathF.Max(least, MathF.Min(_chart.Font.Measure(entry), _chart.Em(2.8f) + _chart.Font.Measure(entry[^_entryTexts[i].Tail..])));
        }
        if (_legendWrap < least) {
            fits = false;
            return default;
        }
        float room = options.Height > 0 ? options.Height - _titleTop - _chart.Margin : float.PositiveInfinity;
        Vector2 size = Measure();
        if (size.Y > room) {
            _legendLines = 1;
            size = Measure();
            if (size.Y > room) {
                _legendShown = Math.Clamp((int)(room / _chart.Line) - 1, 0, _entries.Count);
                fits = room >= _chart.Line;
                size = Measure();
                size = new(MathF.Max(size.X, key + _chart.Width(_chart.More(_entries.Count - _legendShown))), size.Y + _chart.Line);
            }
        }
        return size;

        Vector2 Measure() {
            Vector2 all = default;
            for (int i = 0; i < _legendShown; i++) {
                Vector2 block = LegendBlock(i).Size;
                all = new(MathF.Max(all.X, block.X + key), all.Y + block.Y);
            }
            return all;
        }
    }

    private PixelText LegendBlock(int i) => _chart.Fit(_entries[i].Text, _chart.Font, _legendWrap, _legendLines == 0 ? int.MaxValue : _legendLines, tail: _entryTexts[i].Tail);

    /// <summary>
    /// Mermaid 13's radar layout (diagram-radar layout/layout.ts layoutRadar), on the authored canvas or its 600 px default:
    /// the centre and radius from the canvas; each axis label anchored <c>radius · axisLabelFactor + 4</c> out, by the side
    /// it is on; the legend ¾ of the way to the canvas corner, moved right of an axis label a row meets (legendOf); the title
    /// hung from the top, moved above an axis label it meets (titleOf); and the drawing the union of the canvas and all that
    /// is drawn.
    /// </summary>
    private bool LayoutMermaidRadar(bool axes, bool legend, bool title) {
        PixelChart chart = _chart;
        RadarCanvas canvas = _radarLook.Canvas ?? RadarCanvas.Mermaid;
        RadarPaint paint = _radarLook.Paint;
        LabelFont font = RadarAxisFont, legendFont = RadarLegendFont;
        LabelFont titleFont = chart.Options.Theme?.Tokens.Font(chart.Font) ?? chart.Font;
        Entries(legend);
        SpokeTexts(axes, font, float.PositiveInfinity);
        _radius = MathF.Min(canvas.Width, canvas.Height) / 2;
        _center = new(canvas.Left + (canvas.Width / 2), canvas.Top + (canvas.Height / 2));
        Vector2 low = Vector2.Zero, high = new(canvas.Width + canvas.Left + canvas.Right, canvas.Height + canvas.Top + canvas.Bottom);
        if ((_model.Rings ?? 5) > 0) {
            float ringStroke = paint.GraticuleStrokeWidth / 2;
            if (!_model.PolygonRings) {
                Disc(_center, _radius + ringStroke);
            }
            else {
                for (int i = 0; i < _spokes; i++)
                    Disc(_center + (Direction(i) * _radius), ringStroke);
            }
        }
        float axisLength = _radius * (_radarLook.AxisScaleFactor ?? 1), labelRadius = (_radius * (_radarLook.AxisLabelFactor ?? 1.05f)) + 4;
        for (int i = 0; i < _spokes; i++) {
            Disc(_center, paint.AxisStrokeWidth / 2);
            Disc(_center + (Direction(i) * axisLength), paint.AxisStrokeWidth / 2);
        }
        // A label sits after its anchor, before it or about it, by the sign of its direction past a 0.01 dead band; one of
        // several lines grows away from the chart: down from a top, up from a baseline, both ways about a middle (placeAt).
        _spokeBoxes = new Vector2[_spokeTexts.Length];
        for (int i = 0; i < _spokeTexts.Length; i++) {
            Vector2 direction = Direction(i), at = _center + (direction * labelRadius), size = _spokeTexts[i].Size;
            _spokeBoxes[i] = new(
                direction.X > AnchorBand ? at.X : direction.X < -AnchorBand ? at.X - size.X : at.X - (size.X / 2),
                direction.Y > AnchorBand ? at.Y : direction.Y < -AnchorBand ? at.Y - font.Ascent - (size.Y - font.LineHeight) : at.Y - (size.Y / 2));
            Box(_spokeBoxes[i], size);
        }
        // A curve's Bézier segments stay inside the hull of their points and control points.
        float tension = _radarLook.CurveTension ?? 0.17f, curveStroke = paint.CurveStrokeWidth / 2;
        foreach (Plotted series in _series) {
            bool whole = series.Shown && _spokes > 0;
            for (int i = 0; i < _spokes && whole; i++)
                whole = float.IsFinite(Vertex(series, i).X);
            if (!whole)
                continue;
            for (int i = 0; i < _spokes; i++) {
                Vector2 p1 = Vertex(series, i);
                Disc(p1, curveStroke);
                if (_model.PolygonRings)
                    continue;
                Vector2 p0 = Vertex(series, (i + _spokes - 1) % _spokes), p2 = Vertex(series, (i + 1) % _spokes), p3 = Vertex(series, (i + 2) % _spokes);
                Disc(p1 + ((p2 - p0) * tension), curveStroke);
                Disc(p2 - ((p3 - p1) * tension), curveStroke);
            }
        }
        float swatch = paint.LegendBoxSize;
        _legendAt = new(_center.X + (0.75f * ((canvas.Width / 2) + canvas.Right)), _center.Y - (0.75f * ((canvas.Height / 2) + canvas.Top)));
        while (_entries.Count > 0) {
            float right = float.NegativeInfinity, y = _legendAt.Y;
            foreach ((string text, _, _) in _entries) {
                Vector2 label = Measured(text, legendFont);
                for (int i = 0; i < _spokeBoxes.Length; i++) {
                    if (Meets(new(_legendAt.X, y), new(swatch), _spokeBoxes[i], _spokeTexts[i].Size)
                        || Meets(new(_legendAt.X + swatch + 4, y), label, _spokeBoxes[i], _spokeTexts[i].Size)) {
                        right = MathF.Max(right, _spokeBoxes[i].X + _spokeTexts[i].Size.X);
                    }
                }
                y += 20 + label.Y - legendFont.LineHeight;
            }
            if (right == float.NegativeInfinity)
                break;
            _legendAt.X = right + 4;
        }
        float rowY = _legendAt.Y;
        foreach ((string text, _, _) in _entries) {
            Vector2 label = Measured(text, legendFont);
            Box(new(_legendAt.X, rowY), new(swatch));
            Box(new(_legendAt.X + swatch + 4, rowY), label);
            rowY += 20 + label.Y - legendFont.LineHeight;
        }
        string? heading = title ? _model.Title : null;
        if (string.IsNullOrEmpty(heading))
            heading = chart.Caption;
        float titleTop = 0;
        if (!string.IsNullOrEmpty(heading)) {
            Vector2 size = Measured(heading, titleFont), corner = new(_center.X - (size.X / 2), 0);
            for (int i = 0; i < _spokeBoxes.Length; i++) {
                if (Meets(corner, size, _spokeBoxes[i], _spokeTexts[i].Size)) {
                    corner.Y = _spokeBoxes[i].Y - 4 - size.Y;
                    i = -1;
                }
            }
            titleTop = corner.Y;
            Box(corner, size);
        }
        _center -= low;
        _legendAt -= low;
        for (int i = 0; i < _spokeBoxes.Length; i++)
            _spokeBoxes[i] -= low;
        _radialSize = high - low;
        _titleTop = chart.Begin(title ? _model.Title : null, titleFont, false, _center.X, titleTop + (titleFont.LineHeight / 2) - low.Y, chart.Options.Theme?.Text.Rgb);
        (_left, _top, _right, _bottom) = (_center.X - _radius, _center.Y - _radius, _center.X + _radius, _center.Y + _radius);
        return true;

        void Disc(Vector2 at, float r) {
            Box(at - new Vector2(r), new(2 * r));
        }

        void Box(Vector2 corner, Vector2 size) {
            low = Vector2.Min(low, corner);
            high = Vector2.Max(high, corner + size);
        }

        // Two boxes share area; boxes that only touch do not.
        static bool Meets(Vector2 a, Vector2 aSize, Vector2 b, Vector2 bSize) {
            return a.X < b.X + bSize.X && b.X < a.X + aSize.X && a.Y < b.Y + bSize.Y && b.Y < a.Y + aSize.Y;
        }

        // A label of written lines: its widest line, and a line height for each.
        Vector2 Measured(string text, in LabelFont font) {
            if (chart.IsStyled(text))
                return chart.Wrap(text, font, float.PositiveInfinity).Size;
            float widest = 0;
            int lines = 0;
            foreach (Range line in text.AsSpan().Split('\n')) {
                widest = MathF.Max(widest, font.Measure(text.AsSpan()[line]));
                lines++;
            }
            return new(widest, lines * font.LineHeight);
        }
    }

    // Mermaid 13's dead band about an axis for a label's anchor and baseline (layout/metrics.ts anchorThreshold).
    private const float AnchorBand = 0.01f;
    // Each axis label's top-left corner in a Mermaid radar.
    private Vector2[] _spokeBoxes = [];

    private Vector2 _legendAt, _radialSize;
    private bool _modernPie, _modernRadar;
    // How far right a Mermaid pie's title moves with its drawing, for what is drawn left of the canvas.
    private float _pieTitleShift;

    /// <summary>Widens a Mermaid pie's box, from <paramref name="low"/> to <see cref="_radialSize"/>, to the shares written outside its circle.</summary>
    private void IncludeShares(ref Vector2 low) {
        LabelFont font = PieFont(_pieLook.Paint.SectionSize, 17);
        Buffer16<char> buffer = default;
        Span<char> text = buffer;
        for (int i = 0; i < _pieShares.Length; i++) {
            (double start, double end) = Slice(i);
            if (end <= start)
                continue;
            float half = font.Measure(text[..PieShares.Format(_pieShares[i], text)]) / 2;
            Vector2 anchor = _center + (Turn((start + end) / 2) * (_radius * _pieLook.TextPosition));
            low = Vector2.Min(low, new(anchor.X - half, anchor.Y - font.Ascent));
            _radialSize = Vector2.Max(_radialSize, new(anchor.X + half, anchor.Y - font.Ascent + font.LineHeight));
        }
    }

    /// <summary>A modern radar's spoke names, at <c>radarAxisLabelFontSize</c> (12 px of a 16 px font unless set).</summary>
    private LabelFont RadarAxisFont => _chart.Font with { Size = _chart.Font.Size * _radarLook.Paint.AxisLabelFontSize / 16 };

    /// <summary>A modern radar's legend names, at <c>radarLegendFontSize</c>.</summary>
    private LabelFont RadarLegendFont => _chart.Font with { Size = _chart.Font.Size * _radarLook.Paint.LegendFontSize / 16 };
    // The redux and neo families keep the classic slices, faded with black outlines, whatever their palette (diagram-pie theme/table.ts).
    private bool ModernPieSlots => _modernPie && _chart.Options.Theme is { Tokens.Family: ThemeFamily.Indigo };
    private float _pieLegendWidth;
    private int[] _pieLegendColumn = [];
    private float[] _pieLegendTop = [];
    private PixelText?[]? _pieLegendRuns;
    // Mermaid 13's pie (diagram-pie layout/metrics.ts PIE_METRICS): the canvas, its margin, its middle and the radius.
    private const float PieCanvas = 450, PieMargin = 40, PieMiddle = PieCanvas / 2, PieRadius = PieMiddle - PieMargin;
    /// <summary>The baseline of a Mermaid pie title's last line (layout/metrics.ts titleY).</summary>
    private const float PieTitleBaseline = 25;
    // A swatch, a row (swatch and spacing, also from a swatch to its text), and the right legend's left edge from the centre.
    private const float PieSwatch = 18, PieLegendRow = PieSwatch + 4, PieRightLegendX = 12 * PieSwatch;

    private Vector2 Direction(int spoke) => Turn(spoke / (double)Math.Max(1, _spokes));

    /// <summary>A direction, by how much of a turn it is clockwise from the top.</summary>
    private static Vector2 Turn(double part) => RingOutline.Turn(part);

    private bool SpokeNamesMeet(int a, int b) {
        Vector2 apart = Vector2.Abs(Label(a, _radius) - Label(b, _radius)), room = (_spokeTexts[a].Size + _spokeTexts[b].Size) / 2;
        return apart.X < room.X && apart.Y < room.Y;
    }

    /// <summary>Far enough out that the whole label clears the circle.</summary>
    private Vector2 Label(int spoke, float radius) {
        Vector2 direction = Direction(spoke);
        return direction * (radius + _chart.Em(0.6f) + Vector2.Dot(Vector2.Abs(direction), _spokeTexts[spoke].Size / 2));
    }

    private void Entries(bool any) {
        _entries.Clear();
        if (!any)
            return;
        Plotted first = _series[First];
        if (IsRadar) {
            foreach (Plotted series in _series) {
                if (series.Shown && (series.Source.Name is { Length: > 0 } || (_model.Look is RadarLook && series.Source.Name is not null)))
                    Add(series.Source.Name!, [], series.Color, series.Style);
            }
            return;
        }
        if (_model.Look is null && _model.XAxis.Names is null && _xScale == ChartScale.Linear && !((_model.ShowValues || first.Kind == PlotKind.RadialBars) && first.Count > 1)) {
            // Values without names have no legend but for the order of bars around each other, but one alone can have its series' name.
            if (first is { Count: 1, Source.Name: { Length: > 0 } name } && string.IsNullOrEmpty(_model.Title))
                Add(name, [], ColorOf(first, 0), StyleOf(first, 0));
            return;
        }
        Buffer128<char> buffer = default;
        for (int i = 0; i < first.Count; i++)
            Add(NameOf(i), EntryValue(first, i, buffer), ColorOf(first, i), _model.Look is null ? StyleOf(first, i) : default);

        // An entry that says what it said in the last drawing is the same string.
        void Add(string name, scoped ReadOnlySpan<char> value, int color, MarkStyle style) {
            int i = _entries.Count;
            if (i >= _entryTexts.Length)
                Array.Resize(ref _entryTexts, Math.Max(8, i * 2));
            string? old = _entryTexts[i].Text;
            string text = value.IsEmpty ? name
                : old is not null && old.Length == name.Length + value.Length && old.StartsWith(name, StringComparison.Ordinal) && old.AsSpan(name.Length).SequenceEqual(value) ? old
                : string.Concat(name, value);
            _entryTexts[i] = (text, value.Length);
            _entries.Add((_modernPie ? SingleSpaced(text) : text, color, style));
        }
    }

    /// <summary>A label as Mermaid 13 lays its words out: a run of spaces is one, and none starts or ends a line.</summary>
    private static string SingleSpaced(string text) {
        if (!text.StartsWith(' ') && !text.StartsWith('\n') && !text.EndsWith(' ') && !text.Contains("  ") && !text.Contains(" \n") && !text.Contains("\n "))
            return text;
        var kept = new StringBuilder(text.Length);
        foreach (char c in text) {
            if (c == '\n' && kept.Length > 0 && kept[^1] == ' ')
                kept.Length--;
            if (c == '\n' && kept.Length == 0)
                continue;
            if (c != ' ' || (kept.Length > 0 && kept[^1] is not (' ' or '\n')))
                kept.Append(c);
        }
        if (kept.Length > 0 && kept[^1] == ' ')
            kept.Length--;
        return kept.ToString();
    }

    /// <summary>What a legend entry says after its name with <see cref="ChartModel.ShowValues"/>.</summary>
    private ReadOnlySpan<char> EntryValue(Plotted series, int i, Span<char> buffer) {
        if (!_model.ShowValues || !double.IsFinite(series.Y[i]))
            return default;
        int length;
        if (series.Kind != PlotKind.Pie) {
            string value = _y.Named(series.Y[i], _chart.Options.Culture);
            // A unit can be of any length.
            if (value.Length + 2 > buffer.Length)
                return string.Concat(": ", value);
            ": ".CopyTo(buffer);
            value.CopyTo(buffer[2..]);
            length = value.Length + 2;
        }
        else {
            // Mermaid's values are as they were typed.
            if (_largest >= 1e6 && _chart.NumberText(series.Y[i], _largest) is { } grouped) {
                grouped.CopyTo(buffer[2..]);
                length = grouped.Length;
            }
            else if (!ValueText(series.Y[i], buffer[2..^1], out length)) {
                return default;
            }

            " [".CopyTo(buffer);
            buffer[length + 2] = ']';
            length += 3;
        }
        return buffer[..length];
    }

    /// <summary>The Mermaid pie's legend entries whose names draw styled runs, laid out with their values; null when none does.</summary>
    private PixelText?[]? StyledEntries(LabelFont font) {
        if (_pieLook.Labels is not { } labels)
            return null;
        var entries = new PixelText?[_entries.Count];
        Plotted first = _series[First];
        Buffer128<char> buffer = default;
        for (int i = 0; i < entries.Length && i < labels.Count; i++) {
            if (labels[i] is not { Count: > 0 } lines)
                continue;
            if (EntryValue(first, i, buffer) is { Length: > 0 } value) {
                lines = [.. lines];
                lines[^1] = lines[^1] with { Runs = [.. lines[^1].Runs, new PixelTextRun(value.ToString())] };
            }
            entries[i] = new PixelText(lines, font, float.PositiveInfinity, false);
        }
        return entries;
    }

    // ----- drawing

    private void PaintRadial(in ChartSettings options) {
        PixelChart chart = _chart;
        int sourceFirst = _series[First].Kind == PlotKind.Pie ? _series[First].FirstPart : -1;
        if (sourceFirst >= 0) {
            int areas = _entries.Count;
            for (int i = 0; i < _series[First].Count; i++) {
                (double start, double end) = Slice(i);
                if (end > start)
                    areas++;
            }
            chart.Scene.ReserveAreas(areas);
        }
        switch (_series[First].Kind) {
            case PlotKind.Pie:
                Pie(_series[First]);
                break;
            case PlotKind.Radar:
                Radar();
                break;
            default:
                Lanes(_series[First]);
                break;
        }
        chart.Scene.MarksAt = chart.Scene.Count;
        float y = _legendAt.Y;
        if (_modernPie) {
            LabelFont font = PieFont(_pieLook.Paint.LegendSize, 17);
            for (int i = 0; i < _entries.Count; i++) {
                (string text, int color, _) = _entries[i];
                float x = _legendAt.X + (_pieLegendColumn[i] * ((2 * PieLegendRow) + _pieLegendWidth));
                y = _legendAt.Y + _pieLegendTop[i];
                // A swatch is outlined in its slot's own outline (pieStroke<n>) at pieLegendStrokeWidth (1.5 px indigo, 1 px
                // classic) where the slot has one, else in its fill at the SVG default 1 px; the scene widens strokes by 1.25.
                chart.Fill(x, y, PieSwatch, PieSwatch, color, ModernPieSlots ? SlotAlpha(i) : (byte)255);
                RgbaColor? own = OwnStroke(i);
                float legendStroke = own is not null ? (_pieLook.Paint.LegendStrokeWidth ?? (ModernPieSlots ? 1.5f : 1)) * 0.8f : 0.8f;
                chart.Scene.StrokeRectangle(new(x, y), new(x + PieSwatch, y + PieSwatch), 0, own ?? new RgbaColor(color), legendStroke);
                // A label of several lines keeps its first line where a one-line label sits; the rest follow a line apart.
                float textWidth = 0, lineY = y + (PieSwatch / 2);
                int ink = (chart.Options.Theme?.PieLegend ?? chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb;
                if (_pieLegendRuns?[i] is { } styled) {
                    chart.Block(styled, x + PieLegendRow, lineY - (font.LineHeight / 2), color: ink, leftAligned: true);
                    (textWidth, lineY) = (styled.Size.X, lineY + styled.Size.Y);
                }
                else {
                    foreach (Range range in text.AsSpan().Split('\n')) {
                        string line = text[range];
                        float lineWidth = font.Measure(line);
                        chart.Put(line, font, x + PieLegendRow, lineY, lineWidth, ink);
                        textWidth = MathF.Max(textWidth, lineWidth);
                        lineY += font.LineHeight;
                    }
                }

                if (sourceFirst >= 0) {
                    float halfHeight = MathF.Max(PieSwatch / 2, font.LineHeight / 2);
                    chart.Scene.Area(sourceFirst + i, new(x, y + (PieSwatch / 2) - halfHeight), new(x + PieLegendRow + textWidth, lineY - font.LineHeight + halfHeight));
                }
            }
        }
        else if (_modernRadar) {
            // Mermaid steps a row by 20 px whatever the swatch and font size, and hangs the name from the row's top.
            LabelFont font = RadarLegendFont;
            RadarPaint paint = _radarLook.Paint;
            float box = paint.LegendBoxSize;
            foreach ((string text, int color, _) in _entries) {
                chart.Fill(_legendAt.X, y, box, box, color, RadarPaint.Alpha(paint.CurveOpacity));
                chart.Outline(_legendAt.X, y, box, box, color, RadarPaint.Stroke(1));
                if (_chart.IsStyled(text)) {
                    PixelText styled = chart.Wrap(text, font, float.PositiveInfinity);
                    chart.Block(styled, _legendAt.X + box + 4, y, color: (chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb, leftAligned: true);
                    y += 20 + styled.Size.Y - font.LineHeight;
                    continue;
                }
                // A name of several lines (a written \n) keeps its first line where one sits; each further line, 1.15 em
                // down, pushes the rows below down as far.
                for (int start = 0; ;) {
                    int end = text.IndexOf('\n', start);
                    string line = end < 0 ? start == 0 ? text : text[start..] : text[start..end];
                    chart.Put(line, font, _legendAt.X + box + 4, y + (font.LineHeight / 2), font.Measure(line), (chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb);
                    if (end < 0)
                        break;
                    start = end + 1;
                    y += font.LineHeight;
                }
                y += 20;
            }
        }
        else {
            for (int i = 0; i < _legendShown; i++)
                y += chart.LegendEntry(LegendBlock(i), _legendAt.X, y, _entries[i].Style, sourceFirst < 0 ? -1 : sourceFirst + i);
            if (_legendShown < _entries.Count)
                chart.Text(chart.More(_entries.Count - _legendShown), _legendAt.X + chart.Em(1.3f), y + (chart.Line / 2));
        }
        if (_spokesOmitted > 0)
            _chart.Text(_chart.More(_spokesOmitted), _center.X, _spokeNoteTop + (_chart.Line / 2), GeometryAnchor.Middle);
        float? titleCenter = _modernPie ? _pieLegendColumn is [.., > 0] ? _center.X : PieMiddle + _pieTitleShift : null;
        // A host's title is centred on the canvas, as on every other chart.
        chart.Finish(_model.Look is null && options.Width > 0 ? options.Width : _radialSize.X, _radialSize.Y, titleCenter, _modernPie ? 0 : null);
        if (options.Width > 0 || options.Height > 0)
            chart.Resize(options.Width > 0 ? options.Width : chart.Size.X, options.Height > 0 ? options.Height : chart.Size.Y);
    }

    private void Pie(Plotted series) {
        float hole = _radius * _model.InnerRadius;
        // Room for every slice's commands, and a ring's turn, at once, rather than growing from four by doubling: a drawn
        // slice's fill, edge, outline and share, and each legend entry's square and name.
        int drawn = 0, points = 0;
        for (int i = 0; i < series.Count; i++) {
            (double start, double end) = Slice(i);
            if (end <= start)
                continue;
            drawn++;
            if (hole != 0)
                points += RingOutline.TurnPoints;
        }
        _chart.Scene.Reserve(commands: (7 * drawn) + (2 * series.Count) + 12, points, labels: drawn + series.Count + 4);
        _chart.ReserveLabels(drawn + series.Count + 4);
        for (int i = 0; i < series.Count; i++) {
            (double start, double end) = Slice(i);
            if (end <= start)
                continue;
            RgbaColor ink = _modernPie ? new(ColorOf(series, i), SliceAlpha(i, hole != 0)) : StyleOf(series, i).Fill;
            float scale = Scale(i);
            if (hole == 0)
                _chart.Scene.FillSector(_center, new(_radius * scale), (start * Math.Tau) - (Math.PI / 2), (end - start) * Math.Tau, ink);
            else
                Ring(hole * scale, _radius * scale, start, end, ink);
            // The slice's area is its ring's outline, worked out when a hit test or an interaction region asks for it.
            if (series.FirstPart >= 0)
                _chart.Scene.Area(series.FirstPart + i, new RingOutline(_center, hole * scale, _radius * scale, start, end));
        }
        Buffer16<char> percentageBuffer = default;
        Span<char> percentage = percentageBuffer;
        Vector2 lastSpot = default, firstSpot = default;
        float lastWidth = 0, firstWidth = 0;
        LabelFont percentageFont = _modernPie ? PieFont(_pieLook.Paint.SectionSize, 17) : _chart.Font;
        for (int i = 0; i < series.Count; i++) {
            (double start, double end) = Slice(i);
            double share = end - start, sweep = share * Math.Tau;
            if (share <= 0)
                continue;
            int written;
            if (_model.Look is PieLook) {
                written = PieShares.Format(_pieShares[i], percentage);
            }
            else {
                (share * 100).TryFormat(percentage, out written, "0.#", DisplayCulture.OrInvariant(_chart.Options.Culture));
                percentage[written++] = '%';
            }
            ReadOnlySpan<char> caption = percentage[..written];
            float textWidth = percentageFont.Measure(caption);
            float at = _modernPie ? _radius * _pieLook.TextPosition : hole == 0 ? _radius * 0.72f : (hole + _radius) / 2;
            // Mermaid 13 writes every drawn slice's share, however narrow. Here a share is left out only where its level box
            // would run into the last share written (or, at the end of the circle, the first). The other appearances write a
            // share only where it fits inside its slice, at the radius it is written at.
            if (_modernPie) {
                Vector2 spot = _center + (Turn((start + end) / 2) * at);
                if (Collides(spot, textWidth, lastSpot, lastWidth) || Collides(spot, textWidth, firstSpot, firstWidth))
                    continue;
                (lastSpot, lastWidth) = (spot, textWidth);
                if (firstWidth == 0)
                    (firstSpot, firstWidth) = (spot, textWidth);
            }
            else if (percentageFont.LineHeight > (_radius - hole) * 0.9f || !(sweep >= Math.PI || textWidth + 4 < 2 * at * Math.Sin(sweep / 2))
                || (hole > 0 && textWidth > _radius - hole)) {
                continue;
            }

            Vector2 middle = _center + (!_modernPie && share >= 1 - 1e-6 && hole == 0 ? Vector2.Zero : Turn((start + end) / 2) * at);
            // The corner farthest from the centre stays in the circle.
            if (!_modernPie && (Vector2.Abs(middle - _center) + new Vector2(textWidth / 2, percentageFont.Size * 0.4f)).Length() > _radius - 1)
                continue;
            string percent = _modernPie ? caption.ToString() : _chart.Written(caption);
            if (_modernPie) {
                _chart.Put(percent, percentageFont, middle.X - (textWidth / 2), middle.Y - 5, textWidth, (_chart.Options.Theme?.PieSectionText ?? _chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb);
            }
            else {
                _chart.Text(percent, middle.X, middle.Y, GeometryAnchor.Middle, _chart.TextOn(StyleOf(series, i).Fill));
            }
        }

        // Two level labels centred at a and b overlap when they are closer than half their widths across and a line down.
        bool Collides(Vector2 a, float aWidth, Vector2 b, float bWidth) {
            return bWidth > 0 && MathF.Abs(a.X - b.X) < (aWidth + bWidth) / 2 && MathF.Abs(a.Y - b.Y) < percentageFont.LineHeight;
        }

        bool empty = series.Count == 0 || _ends[^1] == 0;
        // A slice's outline is drawn at the slice's opacity (render.ts: the path's `opacity` is pieOpacity, 0.7 unless set).
        byte outlineAlpha = _pieLook.Opacity is { } opacity ? (byte)MathF.Round(opacity * 255, MidpointRounding.AwayFromZero) : (byte)179;
        if (!_modernPie && !empty) {
            for (int i = 0; i < series.Count; i++) {
                (double start, double end) = Slice(i);
                if (end > start)
                    SliceOutline(i, start, end, new RgbaColor(StyleOf(series, i).Ink), 1);
            }
            return;
        }
        // A theme's slices can be as pale as its background, so they have outlines.
        if (_chart.Options.Theme is null && !empty)
            return;
        PiePaint paint = _pieLook.Paint;
        if (ModernPieSlots) {
            // Mermaid 13's indigo family hides the outer circle but for an empty pie, which takes pieEmptyStrokeColor
            // (the author's outer circle colour, else nodeBorder).
            int? outerColor = _chart.Options.Theme?.PieOuterStroke?.Rgb;
            RgbaColor outerInk = empty ? paint.EmptyStroke ?? new RgbaColor((outerColor ?? _chart.Options.Theme!.NodeStroke).Rgb)
                : new RgbaColor(outerColor ?? 0, outerColor is null ? (byte)0 : (byte)255);
            _chart.Scene.StrokeEllipse(_center, new(_radius + ((_pieLook.Paint.OuterStrokeWidth ?? 2) / 2)), outerInk, OuterStroke);
            for (int i = 0; i < series.Count; i++) {
                (double start, double end) = Slice(i);
                if (end <= start)
                    continue;
                RgbaColor own = OwnStroke(i)!.Value;
                // An authored pieOpacity fades the whole slice, its outline too; the family's own slices are opaque.
                if (_pieLook.Opacity is { } faded && i != _pieLook.Highlight)
                    own = own with { Alpha = (byte)MathF.Round(own.Alpha * faded, MidpointRounding.AwayFromZero) };
                SliceOutline(i, start, end, own, Scale(i));
            }
            return;
        }
        if (_modernPie) {
            int outer = (_chart.Options.Theme?.PieOuterStroke ?? 0x000000).Rgb;
            _chart.Scene.StrokeEllipse(_center, new(_radius + ((_pieLook.Paint.OuterStrokeWidth ?? 2) / 2)), empty && paint.EmptyStroke is { } emptyInk ? emptyInk : new RgbaColor(outer), OuterStroke);
            // An empty pie draws only its outer circle (render.ts: no slices).
            if (!empty)
                _chart.Scene.StrokeEllipse(_center, new(_radius), new RgbaColor((_chart.Options.Theme?.PieStroke ?? 0x000000).Rgb, outlineAlpha), SliceStroke);
        }
        else {
            _chart.Scene.StrokeEllipse(_center, new(_radius), PixelScene.Foreground, 1);
        }

        if (hole > 0)
            _chart.Scene.StrokeEllipse(_center, new(hole), _modernPie ? new RgbaColor((_chart.Options.Theme?.PieStroke ?? 0x000000).Rgb, outlineAlpha) : new RgbaColor(PixelScene.Foreground), _modernPie ? SliceStroke : 1);
        for (int i = 0; i < series.Count; i++) {
            (double start, double end) = Slice(i);
            if (end - start is > 0 and < 1) {
                _chart.Scene.StrokeLine(_center + (Turn(start) * hole), _center + (Turn(start) * _radius),
                    _modernPie ? new RgbaColor((_chart.Options.Theme?.PieStroke ?? 0x000000).Rgb, outlineAlpha) : new RgbaColor(PixelScene.Foreground), _modernPie ? SliceStroke : 1);
            }
        }
        // A slot with an outline of its own (pieStroke<n>) draws it around its slice, at the slice's opacity.
        for (int i = 0; _modernPie && paint.AnyStroke && i < series.Count; i++) {
            (double start, double end) = Slice(i);
            if (end > start && OwnStroke(i) is { } own)
                SliceOutline(i, start, end, own with { Alpha = (byte)(((own.Alpha * SliceAlpha(i, false)) + 127) / 255) }, Scale(i));
        }
        // The highlighted slice keeps its outline where it stands out of the circle.
        if (_pieLook.Highlight is var lit && lit >= 0 && lit < series.Count && !(_modernPie && OwnStroke(lit) is not null)) {
            (double start, double end) = Slice(lit);
            if (end > start)
                SliceOutline(lit, start, end, new RgbaColor((_modernPie ? _chart.Options.Theme?.PieStroke ?? 0x000000 : PixelScene.Foreground).Rgb), HighlightScale);
        }

        void SliceOutline(int i, double start, double end, RgbaColor ink, float scale) {
            RingEdge(hole * scale, _radius * scale, start, end, ink, SliceStroke * scale);
        }
    }

    /// <summary>The outline of a part of a ring, or of a circle when it has no hole.</summary>
    private void RingEdge(float inner, float outer, double start, double end, RgbaColor ink, float width) {
        _chart.Scene.StrokeArc(_center, new(outer), (float)((start * Math.Tau) - (Math.PI / 2)), (float)((end - start) * Math.Tau), ink, width);
        if (end - start < 1) {
            _chart.Scene.StrokeLine(_center + (Turn(start) * inner), _center + (Turn(start) * outer), ink, width);
            _chart.Scene.StrokeLine(_center + (Turn(end) * inner), _center + (Turn(end) * outer), ink, width);
        }
        if (inner > 0)
            _chart.Scene.StrokeArc(_center, new(inner), (float)((start * Math.Tau) - (Math.PI / 2)), (float)((end - start) * Math.Tau), ink, width);
    }

    /// <summary>
    /// Slice <paramref name="i"/>'s own outline: the author's <c>pieStroke&lt;n&gt;</c>, else in Mermaid 13's indigo family
    /// the author's <c>pieStrokeColor</c>, then the slot's colour; <see langword="null"/> where the slot has none (classic).
    /// </summary>
    private RgbaColor? OwnStroke(int i) =>
        _pieLook.Paint.Stroke(i) is { } own ? own
        : ModernPieSlots ? new RgbaColor((_chart.Options.Theme?.PieStroke ?? _chart.PieColor(i)).Rgb) : null;

    /// <summary>Mermaid's <c>highlightSlice</c> scale about the centre (packages/diagram-pie/src/layout/metrics.ts:16-17).</summary>
    private const float HighlightScale = 1.05f;

    private float Scale(int i) => i == _pieLook.Highlight ? HighlightScale : 1;

    /// <summary>Mermaid's 2 px slice outlines, at the width written: the scene widens strokes by 1.25.</summary>
    private const float PieStroke = 1.6f;

    /// <summary>The slices' outline in scene units: <c>pieStrokeWidth</c> where authored (a CSS pixel is 0.8), else 2 px.</summary>
    private float SliceStroke => _pieLook.Paint.StrokeWidth is { } width ? width * 0.8f : PieStroke;

    /// <summary>The outer circle's outline in scene units: <c>pieOuterStrokeWidth</c> where authored, else 2 px.</summary>
    private float OuterStroke => _pieLook.Paint.OuterStrokeWidth is { } width ? width * 0.8f : PieStroke;

    /// <summary>A modern pie font: the authored CSS size, else Mermaid 13's (17 or 25 px of a 16 px font).</summary>
    private LabelFont PieFont(float? authored, float size) => _chart.Font with { Size = authored ?? (_chart.Font.Size * (size / 16)) };

    /// <summary>
    /// A slice's opacity. Mermaid 13's default and dark themes paint the slot's strong colour mixed into the page (50 %, 42 %
    /// dark), opaque, and an author's <c>pie&lt;n&gt;</c> as written; the classic look draws its slices at <c>pieOpacity</c>, 0.7.
    /// </summary>
    private byte SliceAlpha(int i, bool ring) {
        // A highlighted slice is opaque (v12's `.highlighted { opacity: 1 }`): its fill as the theme paints it, without pieOpacity.
        if (i == _pieLook.Highlight)
            return _modernPie && ModernPieSlots ? SlotAlpha(i) : (byte)255;
        if (!_modernPie)
            return 255;
        if (_pieLook.Opacity is not { } opacity)
            return ModernPieSlots ? SlotAlpha(i) : (byte)179;
        return (byte)MathF.Round(opacity * (ModernPieSlots ? SlotAlpha(i) : 255), MidpointRounding.AwayFromZero);
    }

    /// <summary>The share of a slot's strong colour in its Mermaid 13 tint; an authored slot colour is drawn whole.</summary>
    private byte SlotAlpha(int i) {
        DiagramTheme theme = _chart.Options.Theme!;
        IReadOnlyList<RgbaColor> defaults = DiagramTheme.SharedDefault.Pie;
        bool authored = theme.Pie.Count > 0 && theme.Pie[i % theme.Pie.Count] != defaults[i % defaults.Count];
        return authored ? (byte)255 : MarkStyle.TintAlpha(theme);
    }

    /// <summary>A part of a ring, between two radii and two parts of a turn, kept as its arcs.</summary>
    private void Ring(float inner, float outer, double start, double end, RgbaColor ink) {
        if (end - start > 0 && outer > inner)
            _chart.Scene.FillRing(_center, inner, outer, start, end, ink);
    }

    private void RingPoints(float inner, float outer, double start, double end) {
        CollectionsMarshal.SetCount(_run, RingOutline.PointCount(outer, start, end));
        RingOutline.Fill(_center, inner, outer, start, end, CollectionsMarshal.AsSpan(_run));
    }

    private (float Inner, float Outer) Lane(int i) {
        double each = LaneSpan / Math.Max(1, _spokes), outer = 1 - (each * i);
        // A single lane is a band, not nearly a disc.
        double depth = Math.Min(each * LaneFill, 0.3);
        return ((float)(outer - depth) * _radius, (float)outer * _radius);
    }

    /// <summary>The turn a gauge or a radial bar covers.</summary>
    private (double Start, double Length) Scope => _series[First].Kind == PlotKind.Gauge ? (-0.25, 0.5) : (0, 1);

    private void Lanes(Plotted series) {
        (double from, double length) = Scope;
        for (int i = 0; i < series.Count; i++) {
            (float inner, float outer) = Lane(i);
            Ring(inner, outer, from, from + length, PixelChart.Quiet with { Alpha = TrackAlpha });
            double load = _y.Fraction(series.Y[i]);
            if (!double.IsFinite(load))
                continue;
            MarkStyle style = StyleOf(series, i);
            double to = from + (length * Math.Clamp(load, 0, 1));
            Ring(inner, outer, from, to, style.Fill);
            if (to > from)
                RingEdge(inner + (style.Outline / 2), outer - (style.Outline / 2), from, to, new RgbaColor(style.Ink), style.Outline);
            // More or less than the axis holds: a mark at its end.
            if (load is > 1 or < 0) {
                double end = load > 1 ? from + length : from, mark = 0.012 * length;
                Ring(inner, outer, load > 1 ? end - mark : end, load > 1 ? end : end + mark, new RgbaColor(PixelScene.Foreground));
            }
        }
        for (int thresholdIndex = 0; thresholdIndex < _model.Thresholds.Count; thresholdIndex++) {
            ChartThreshold threshold = _model.Thresholds[thresholdIndex];
            double at = _y.Fraction(threshold.Value);
            if (!(at is >= 0 and <= 1) || series.Count == 0)
                continue;
            Vector2 way = Turn(from + (length * at));
            _chart.Scene.StrokeLine(_center + (way * Lane(series.Count - 1).Inner), _center + (way * _radius), threshold.Color ?? PixelScene.Foreground, 1.6f);
        }
        // One value is written in the middle.
        if (series.Count == 1 && _model.ShowAxes && double.IsFinite(series.Y[0])) {
            string text = _y.Named(series.Y[0], _chart.Options.Culture);
            bool half = series.Kind == PlotKind.Gauge;
            if (_chart.Width(text, true) < Lane(0).Inner * (half ? 1.6f : 1.7f) && _chart.Line < Lane(0).Inner)
                _chart.Text(text, _center.X, _center.Y - (half ? _chart.Line * 0.6f : 0), GeometryAnchor.Middle, (_chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb, true);
        }
    }

    private void Radar() {
        if (_spokes < MinSpokes)
            return;
        int graticule = (_modernRadar ? _chart.Options.Theme?.RadarGraticule ?? 0xdedede : 0xdedede).Rgb;
        int rings = _model.Rings ?? 5;
        RadarPaint paint = _radarLook.Paint;
        float ringWidth = _modernRadar ? RadarPaint.Stroke(paint.GraticuleStrokeWidth) : 0.8f;
        RgbaColor ringFill = new(graticule, _modernRadar ? RadarPaint.Alpha(paint.GraticuleOpacity) : (byte)77);
        for (int ring = 1; ring <= rings; ring++) {
            float at = _radius * ring / rings;
            // Two corners are no ring.
            if (!_model.PolygonRings || (_model.Look is null && _spokes < 3)) {
                if (_model.Look is RadarLook)
                    _chart.Scene.FillEllipse(_center, new(at), ringFill);
                _chart.Scene.StrokeEllipse(_center, new(at), _model.Look is RadarLook ? new RgbaColor(graticule) : PixelChart.Quiet, ringWidth);
                continue;
            }
            _run.Clear();
            for (int i = 0; i < _spokes; i++)
                _run.Add(_center + (Direction(i) * at));
            if (_model.Look is RadarLook)
                _chart.Scene.FillPolygon(CollectionsMarshal.AsSpan(_run), ringFill);
            _chart.Scene.StrokePolygon(CollectionsMarshal.AsSpan(_run), _model.Look is RadarLook ? new RgbaColor(graticule) : PixelChart.Quiet, ringWidth);
        }
        int named = -1;
        for (int i = 0; i < _spokes; i++) {
            Vector2 tip = _center + (Direction(i) * _radius * (_radarLook.AxisScaleFactor ?? 1));
            if (_modernRadar)
                _chart.Scene.StrokeLine(_center, tip, _chart.Options.Theme is { } axisTheme ? axisTheme.RadarAxis ?? axisTheme.Line : PixelScene.Foreground, RadarPaint.Stroke(paint.AxisStrokeWidth));
            else
                _chart.Rule(_center.X, _center.Y, tip.X, tip.Y);
            if (i >= _spokeTexts.Length)
                continue;
            if (_modernRadar) {
                // Each line centred in the label's box, as Mermaid writes a middle-anchored label.
                LabelFont font = RadarAxisFont;
                Vector2 corner = _spokeBoxes[i], size = _spokeTexts[i].Size;
                if (_model.Parts is { AxisFirst: >= 0 and var axisFirst })
                    _chart.Scene.Area(axisFirst + i, corner, corner + size);
                // A spoke an axisScaleFactor carries through its own label is masked behind it, so the label can be read.
                Vector2 middle = corner + (size / 2);
                if (Vector2.Distance(_center, tip) >= Vector2.Distance(_center, middle) - Vector2.Dot(Vector2.Abs(Direction(i)), size / 2))
                    _chart.Scene.FillRectangle(corner - new Vector2(2), corner + size + new Vector2(2), 2, PixelScene.Backdrop);
                if (_spokeTexts[i].IsStyled) {
                    _chart.Block(_spokeTexts[i], middle.X, corner.Y, GeometryAnchor.Middle, (_chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb);
                    continue;
                }
                float y = corner.Y + (font.LineHeight / 2);
                foreach ((string value, float width) in _spokeTexts[i].Lines) {
                    // A reader's own font may draw an emoji wider than it is measured here: such a line is held at its middle.
                    bool plain = Ascii.IsValid(value);
                    _chart.Put(value, font, corner.X + ((size.X - (plain ? width : 0)) / 2), y, width, (_chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb, anchor: plain ? GeometryAnchor.Start : GeometryAnchor.Middle);
                    y += font.LineHeight;
                }
                continue;
            }
            if (SpokeNameHidden(i, named))
                continue;
            named = i;
            Vector2 text = _center + Label(i, _radius);
            _chart.Block(_spokeTexts[i], text.X, text.Y - (_spokeTexts[i].Size.Y / 2), GeometryAnchor.Middle);
        }
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            _run.Clear();
            for (int i = 0; i < _spokes; i++) {
                Vector2 at = Vertex(series, i);
                if (float.IsFinite(at.X))
                    _run.Add(at);
            }
            if (_run.Count == _spokes) {
                if (_model.Look is RadarLook && !_model.PolygonRings)
                    RoundRadarCurve();
                _chart.Scene.FillPolygon(CollectionsMarshal.AsSpan(_run), new RgbaColor(series.Color, _modernRadar ? RadarPaint.Alpha(paint.CurveOpacity) : (byte)60));
                _chart.Scene.StrokePolygon(CollectionsMarshal.AsSpan(_run), series.Color, _modernRadar ? RadarPaint.Stroke(paint.CurveStrokeWidth) : series.Source.LineWidth);
                if (series.GroupPart >= 0)
                    _chart.Scene.Area(series.GroupPart, [.. _run]);
            }
            else {
                // A missing value leaves the outline open, and nothing to fill.
                for (int i = 0; i < _spokes; i++) {
                    Vector2 a = Vertex(series, i), b = Vertex(series, (i + 1) % _spokes);
                    if (float.IsFinite(a.X + b.X))
                        _chart.Scene.StrokePolyline([a, b], series.Color, _modernRadar ? RadarPaint.Stroke(paint.CurveStrokeWidth) : series.Source.LineWidth, series.Source.Dashed);
                }
            }
            bool marked = series.Source.Marker is ChartMarker.Circle or ChartMarker.Diamond;
            for (int i = 0; i < _spokes; i++) {
                Vector2 at = Vertex(series, i);
                bool alone = (_model.Look is null && _spokes == 1) || (!float.IsFinite(Vertex(series, (i + 1) % _spokes).X) && !float.IsFinite(Vertex(series, (i + _spokes - 1) % _spokes).X));
                if (float.IsFinite(at.X) && series.FirstPart >= 0)
                    _chart.Scene.Area(series.FirstPart + i, at - new Vector2(3), at + new Vector2(3));
                if (float.IsFinite(at.X) && (marked || alone))
                    _chart.Scene.FillEllipse(at, new(_chart.Em(0.2f)), series.Color);
            }
        }
    }

    private void RoundRadarCurve() {
        Vector2[] vertices = [.. _run];
        _run.Clear();
        float tension = _radarLook.CurveTension ?? 0.17f;
        for (int i = 0; i < vertices.Length; i++) {
            Vector2 a = vertices[i], b = vertices[(i + 1) % vertices.Length];
            Vector2 c1 = a + ((b - vertices[(i + vertices.Length - 1) % vertices.Length]) * tension);
            Vector2 c2 = b - ((vertices[(i + 2) % vertices.Length] - a) * tension);
            int steps = _modernRadar ? 32 : 8;
            for (int step = 0; step < steps; step++) {
                _run.Add(Between.Cubic(a, c1, c2, b, (float)step / steps));
            }
        }
    }

    /// <summary>Where a radar shows a value, or NaN where it has none. Values beyond the axis are on its ends.</summary>
    /// <summary>How far out a radar value is, as a part of the radius; NaN for a value that is not drawn.</summary>
    private double Part(Plotted series, int i) =>
        i >= series.Count || double.IsNaN(series.Y[i]) ? double.NaN
        : _radarLook.Range is var (minimum, maximum) ? RadarShare(series.Y[i], minimum, maximum)
        : _y.Fraction(series.Y[i]);

    private Vector2 Vertex(Plotted series, int i) {
        double part = Part(series, i);
        return double.IsFinite(part) ? _center + (Direction(i) * _radius * (float)Math.Clamp(part, 0, 1)) : new(float.NaN);
    }

    private void MarkRadial() {
        if (_highlight is not var (s, index) || (uint)s >= (uint)_series.Length || _series[s] is not { Shown: true } series || (uint)index >= (uint)series.Count)
            return;
        if (IsRadar) {
            Vector2 at = Vertex(series, index);
            if (_spokes >= MinSpokes && float.IsFinite(at.X))
                _marks.StrokeEllipse(at, new(_chart.Em(0.4f)), PixelScene.Foreground, 1.6f);
            return;
        }
        (double start, double length) = Scope;
        (float inner, float outer) = (_radius * _hole, _radius);
        if (series.Kind == PlotKind.Pie) {
            (start, double end) = Slice(index);
            length = end - start;
        }
        else {
            (inner, outer) = Lane(index);
        }
        if (length <= 0)
            return;
        RingPoints(inner, outer, start, start + length);
        _marks.StrokePolygon(CollectionsMarshal.AsSpan(_run), PixelScene.Foreground, 2);
    }

    // ----- hovering

    private ChartHit? HitRadial(Vector2 position, float reach) {
        if (IsRadar) {
            ChartHit? found = null;
            float nearest = reach * reach;
            for (int s = _series.Length - 1; s >= 0 && _spokes >= MinSpokes; s--) {
                for (int i = 0; _series[s].Shown && i < _series[s].Count; i++) {
                    Vector2 at = Vertex(_series[s], i);
                    if (float.IsFinite(at.X) && Vector2.DistanceSquared(at, position) < nearest) {
                        nearest = Vector2.DistanceSquared(at, position);
                        found = HitAt(s, i);
                    }
                }
            }
            return found;
        }
        Plotted series = _series[First];
        Vector2 from = position - _center;
        float distance = from.Length();
        // Clockwise from the top, as a part of a turn.
        double turn = (Math.Atan2(from.X, -from.Y) / Math.Tau) + 1;
        turn -= Math.Floor(turn);
        if (distance > _radius)
            return null;
        if (series.Kind == PlotKind.Pie) {
            if (distance < _radius * _hole)
                return null;
            for (int i = 0; i < series.Count; i++) {
                (double start, double end) = Slice(i);
                if (turn >= start && turn < end)
                    return HitAt(First, i);
            }
            return null;
        }
        if (series.Kind == PlotKind.Gauge && turn is > 0.25 and < 0.75)
            return null;
        for (int i = 0; i < series.Count; i++) {
            (float inner, float outer) = Lane(i);
            if (distance >= inner && distance <= outer && double.IsFinite(series.Y[i]))
                return HitAt(First, i);
        }
        return null;
    }

    private ChartHit HitAt(int s, int i) {
        Plotted series = _series[s];
        Vector2 at;
        if (series.Kind == PlotKind.Radar) {
            at = Vertex(series, i);
        }
        else if (series.Kind == PlotKind.Pie) {
            (double start, double end) = Slice(i);
            at = _center + (Turn((start + end) / 2) * _radius * ((_hole + 1) / 2));
        }
        else {
            (float inner, float outer) = Lane(i);
            (double start, double length) = Scope;
            at = _center + (Turn(start + (length * Math.Clamp(_y.Fraction(series.Y[i]), 0, 1) / 2)) * (inner + outer) / 2);
        }
        return new(s, i, i, series.Y[i], at);
    }

    private int NearestRadial(double x, Span<ChartHit> hits) {
        int written = 0, spoke = (int)Math.Clamp(Math.Round(x), -1, int.MaxValue / 2);
        for (int s = 0; s < _series.Length && written < hits.Length; s++) {
            if (_series[s].Shown && (uint)spoke < (uint)_series[s].Count && double.IsFinite(_series[s].Y[spoke]) && (!IsRadar || _spokes >= MinSpokes))
                hits[written++] = HitAt(s, spoke);
        }
        return written;
    }
}
