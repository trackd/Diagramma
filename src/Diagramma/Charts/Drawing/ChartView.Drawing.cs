using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Charts;

public sealed partial class ChartView {
    // Below this there is no room for a legend, then for a title, then for axes.
    private const float MinimumPlot = 24;

    private int Draw(in ChartSettings options, float? availableWidth = null) {
        bool axes = _model.ShowAxes, legend = _model.ShowLegend, title = _xyLook?.ShowTitle ?? true;
        while (!(_radial ? LayoutRadial(options, axes, legend, title) : Layout(options, axes, legend, title))) {
            if (legend)
                legend = false;
            else if (title && axes && options.Height > 0)
                title = false;
            else if (axes)
                axes = false;
            else
                title = false;
        }
        if (_radial) {
            PaintRadial(options);
            return 0;
        }
        ChartSettings effective = options;
        float naturalWidth = MathF.Max(options.Width > 0 ? options.Width : _right + _end + _chart.Margin, _chart.TitleWidth + (2 * _chart.Margin));
        if (_xyLook is not null && availableWidth is float available && naturalWidth > available
            && (_model.ValueLabels == ValueLabels.None || _barCount == 0)) {
            ChartSettings candidate = options with { Width = Math.Max(1, (int)MathF.Ceiling(available)) };
            ChartAxisParts across = _layoutAcrossHidden, up = _layoutUpHidden;
            bool hadLegend = _layoutLegend, hadAbove = _above is not null, hadBelow = _below is not null;
            bool hadTitle = title && !string.IsNullOrEmpty(_model.Title) && _titleTop > 0;
            int every = _every;
            float acrossOverlap = TickOverlap(true), upOverlap = TickOverlap(false);
            if (Layout(candidate, axes, legend, title)
                && (_layoutAcrossHidden & ~across) == 0 && (_layoutUpHidden & ~up) == 0
                && (!hadLegend || _layoutLegend) && (!hadAbove || _above is not null) && (!hadBelow || _below is not null)
                && (!hadTitle || _titleTop > 0) && (!_x.IsCategory || _horizontal || _every <= every)
                && TickOverlap(true) <= acrossOverlap + 0.01f && TickOverlap(false) <= upOverlap + 0.01f
                && _chart.TitleWidth + (2 * _chart.Margin) <= candidate.Width
                && _right - _left >= MinimumPlot && _bottom - _top >= MinimumPlot) {
                effective = candidate;
            }
            else {
                Layout(options, axes, legend, title);
            }
        }
        return Paint(effective, axes, legend);
    }

    private float TickOverlap(bool across) {
        List<(double Value, string Label)> ticks = across ? _acrossTicks : _upTicks;
        List<PixelText> texts = across ? _acrossTexts : _upTexts;
        AxisScale scale = across ? (_horizontal ? _y : _x) : (_horizontal ? _x : _y);
        float length = across ? _right - _left : _bottom - _top;
        float overlap = 0;
        int previousIndex = -1;
        for (int i = 0; i < texts.Count; i++) {
            if (across ? i % _every != 0 : !UpLabelVisible(i))
                continue;
            if (previousIndex < 0) {
                previousIndex = i;
                continue;
            }
            Vector2 previous = across ? RotatedSize(texts[previousIndex].Size, AcrossRotation) : texts[previousIndex].Size;
            Vector2 current = across ? RotatedSize(texts[i].Size, AcrossRotation) : texts[i].Size;
            float distance = (float)Math.Abs(scale.Fraction(ticks[i].Value) - scale.Fraction(ticks[previousIndex].Value)) * length;
            overlap = MathF.Max(overlap, ((across ? previous.X + current.X : previous.Y + current.Y) / 2) - distance);
            previousIndex = i;
        }
        return overlap;
    }

    private readonly List<(double Value, string Label)> _acrossTicks = [], _upTicks = [];
    private readonly List<PixelText> _acrossTexts = [], _upTexts = [];
    private PixelText? _above, _below;
    private int _every = 1, _upEvery = 1;
    private float _titleTop, _footer, _end, _canvasWidth;
    private ChartAxisParts _layoutAcrossHidden, _layoutUpHidden;
    private bool _layoutLegend;

    /// <summary>Places the plot. False when a given size leaves it too little room and there is something to give up.</summary>
    private bool Layout(in ChartSettings options, bool axes, bool legend, bool title) {
        _canvasWidth = options.Width;
        PixelChart chart = _chart;
        _x.SetOuterPadding(0);
        _y.SetOuterPadding(0);
        float margin = chart.Margin, gap = chart.Em(0.5f);
        CartesianTypography? typography = _xyLook?.Typography;
        LabelFont? titleFont = typography?.TitleFontSize is { } authoredTitle ? chart.Font with { Size = authoredTitle }
            : _xyLook is not null ? chart.Font with { Size = chart.Font.Size * (20f / 16) } : null;
        _titleTop = chart.Begin(title ? _model.Title : null, titleFont, _xyLook is null,
            color: _xyLook is not null ? (chart.Options.Theme?.XyChartTitle ?? chart.Options.Theme?.Text)?.Rgb : null,
            lineHeight: titleFont?.LineHeight, padding: typography?.TitlePadding ?? (_xyLook is not null ? chart.Em(0.625f) : null),
            emptyHeight: _xyLook is not null ? 0 : null, showTitle: title,
            wrapWidth: _xyLook is not null && options.Width > 0 ? MathF.Max(1, options.Width - (2 * margin)) : float.PositiveInfinity);
        float? reserved = _xyLook?.PlotReservedSpacePercent;
        float innerWidth = MathF.Max(1, options.Width - (_xyLook is not null ? 0 : margin * 2));
        float innerHeight = MathF.Max(1, options.Height - (_xyLook is not null ? 0 : margin * 2));
        float axisWidthRoom = reserved.HasValue && options.Width > 0 ? innerWidth * (1 - (reserved.Value / 100)) : float.PositiveInfinity;
        float axisHeightRoom = reserved.HasValue && options.Height > 0 ? innerHeight * (1 - (reserved.Value / 100)) : float.PositiveInfinity;
        // Mermaid 13 measures the title on one line (layout/text.ts: width Infinity) when it asks whether the title fits in
        // what the plot's reserved share leaves (layout.ts allotSpace, Title.calculateSpace).
        float titleNeed = _xyLook is not null && _titleTop > 0 && titleFont is { } oneLine
            ? MathF.Min(_titleTop, oneLine.LineHeight + (2 * (typography?.TitlePadding ?? chart.Em(0.625f)))) : _titleTop;
        if (reserved.HasValue && titleNeed > axisHeightRoom)
            _titleTop = chart.Begin(null, emptyHeight: 0, showTitle: false);
        axisHeightRoom = MathF.Max(0, axisHeightRoom - _titleTop);
        bool horizontal = _horizontal;
        AxisScale across = horizontal ? _y : _x, up = horizontal ? _x : _y;
        ChartAxisParts acrossHidden = horizontal ? _model.YAxis.Hidden : _model.XAxis.Hidden;
        ChartAxisParts upHidden = horizontal ? _model.XAxis.Hidden : _model.YAxis.Hidden;
        CartesianAxisTypography acrossType = (horizontal ? typography?.Y : typography?.X) ?? default;
        CartesianAxisTypography upType = (horizontal ? typography?.X : typography?.Y) ?? default;
        (string? acrossTitle, string? upTitle) = horizontal ? (_model.YAxis.Title, _model.XAxis.Title) : (_model.XAxis.Title, _model.YAxis.Title);
        if ((acrossHidden & ChartAxisParts.Title) != 0)
            acrossTitle = null;
        if ((upHidden & ChartAxisParts.Title) != 0)
            upTitle = null;
        bool categories = _x.IsCategory || (_xyLook is null && _model.XAxis.Ticks is not null);
        int rows = Rows;
        int points = categories ? Math.Max(1, _x.IsCategory ? _x.Slots : _model.XAxis.Ticks!.Count) : 8;
        float fixedHeight = options.Height - _titleTop - margin;
        // About how many labels fit: one for every two lines up, and one for every seven characters across.
        int upCount = options.Height == 0 ? 8 : Math.Clamp((int)(fixedHeight / (chart.Line * 2)), 2, 8);
        int acrossCount = options.Width == 0 ? 8 : Math.Clamp((int)(options.Width / chart.Em(6)), 2, 12);
        _upTicks.Clear();
        _acrossTicks.Clear();
        if (axes) {
            up.Ticks(upCount, _upTicks, _chart.Options.Culture);
            across.Ticks(acrossCount, _acrossTicks, _chart.Options.Culture);
        }
        float widestLabel = _xyLook is not null ? float.PositiveInfinity : options.Width > 0 ? MathF.Min(chart.Em(10), options.Width * 0.4f) : chart.Em(10);
        // A number is not broken before it takes much of the width.
        float wrapUp = _xyLook is null ? up.IsCategory || _model.XAxis.Ticks is not null || _model.YAxis.Ticks is not null ? widestLabel : options.Width > 0 ? MathF.Max(widestLabel, options.Width * 0.36f) : chart.Em(18) : (horizontal && categories) || rows > 0 ? chart.Em(10) : float.PositiveInfinity;
        WrapAll(_upTicks, _upTexts, wrapUp, (upHidden & ChartAxisParts.Labels) == 0, upType.LabelFontSize);
        if (_xyLook is not null && axes && !string.IsNullOrEmpty(upTitle)) {
            LabelFont font = AxisTitleFont(upType.TitleFontSize);
            // Mermaid 13 draws the title on one line; it wraps here to stay on the canvas, and on a chart too short to hold
            // two letters a line it breaks between words only, rather than one letter a line.
            float room = fixedHeight - (chart.Line * 2);
            float available = options.Height > 0 ? room >= font.Size * 2 ? room : WidestWord(upTitle, font) : chart.Em(22);
            _above = _xyLook is not null ? chart.WrapBounded(upTitle, font, available)
                : chart.Wrap(upTitle, font, available);
        }
        else {
            _above = null;
        }

        if (reserved.HasValue && axes) {
            upHidden = ReserveAxis(upType, upHidden, axisWidthRoom, Largest(_upTexts).X, _above?.Size.Y ?? 0);
            if ((upHidden & ChartAxisParts.Labels) != 0)
                _upTexts.Clear();
            if ((upHidden & ChartAxisParts.Title) != 0)
                (_above, upTitle) = (null, null);
        }
        float labels = Largest(_upTexts).X;
        float upLine = axes ? AxisLineDepth(upType, upHidden) : 0;
        float upTick = axes ? AxisTickDepth(upType, upHidden) : 0;
        _left = _xyLook is not null && axes
            ? upLine + upTick + (labels > 0 ? labels + (2 * (upType.LabelPadding ?? 5)) : 0)
            : MathF.Ceiling(margin + upLine + upTick + (labels > 0 ? labels + (2 * (upType.LabelPadding ?? (gap / 2))) : 0));
        if (_xyLook is not null && _above is not null)
            _left += _above.Size.Y + (2 * (upType.TitlePadding ?? 5));
        float widest = 0;
        foreach ((_, string label) in _acrossTicks)
            widest = MathF.Max(widest, MathF.Min(widestLabel, AxisLabelFont(acrossType.LabelFontSize).Measure(label)));
        _end = _xyLook is not null || !axes || across.IsCategory ? 0 : widest / 2;
        _right = options.Width > 0 ? (_xyLook is not null && axes ? options.Width : MathF.Floor(options.Width - margin - _end))
            : _left + MathF.Ceiling(horizontal || !categories ? chart.Em(36) : Math.Clamp(points * (MathF.Min(widest, chart.Em(8)) + gap), chart.Em(36), chart.Em(150)));
        // Mermaid 13 sets its legend right of the plot when it fits beside the plot's reserved share, and drops it whole when not.
        _sideLegend = default;
        // A host's stands there too when the plot keeps most of the width, and else below.
        legend = legend && LegendSays();
        bool side = legend && rows == 0 && (_xyLook is null || (options.Width > 0 && options.Height > 0));
        if (side && _xyLook is null) {
            Vector2 size = Legend(chart.Em(10), 0, 0, false, column: true);
            float beside = size.X + chart.Em(1);
            side = size.X > 0 && (options.Width == 0 || (options.Width >= chart.Em(30) && beside <= options.Width * 0.3f))
                && size.Y <= (options.Height > 0 ? options.Height - _titleTop - margin - (chart.Line * 4) : chart.Em(20));
            if (side) {
                _sideLegend = new(beside, size.Y);
                if (options.Width > 0)
                    _right = MathF.Floor(options.Width - margin - MathF.Max(_end, beside));
            }
        }
        else if (side) {
            Vector2 size = SideLegend(0, 0, false);
            float share = (reserved ?? 50) / 100;
            if (size.X > 0 && size.X <= options.Width - MathF.Floor(options.Width * share) - _left && size.Y <= MathF.Floor(options.Height * share)) {
                _sideLegend = size;
                _right -= size.X;
            }
        }
        float plotWidth = _right - _left;
        if (plotWidth < MinimumPlot && options.Width > 0 && (axes || legend || title))
            return false;
        float slot = horizontal || !categories || AcrossRotation != 0 ? float.PositiveInfinity : MathF.Max(chart.Em(1), (plotWidth / points) - 4);
        if (_xyLook is null) {
            // A slot too narrow for a word gets it whole, up to eight letters' room, and every second or third label goes.
            float word = 0;
            foreach ((_, string label) in _acrossTicks)
                word = MathF.Max(word, WidestWord(label, chart.Font));
            slot = MathF.Min(widestLabel, MathF.Max(slot, MathF.Min(word, chart.Em(4))));
        }
        WrapAll(_acrossTicks, _acrossTexts, slot, (acrossHidden & ChartAxisParts.Labels) == 0, acrossType.LabelFontSize);
        _every = 1;
        if (_xyLook is null) {
            int every = PickLabels(true);
            if (every > 1 && across.IsCategory) {
                WrapAll(_acrossTicks, _acrossTexts, MathF.Min(widestLabel, MathF.Max(slot, (plotWidth / points * every) - gap)), true, null);
                PickLabels(true);
            }
        }
        else if (_acrossTexts.Count > 1) {
            // Labels that still do not fit are thinned out.
            float most = AcrossLabelSize.X;
            // Turned labels are parallel lines: they clear each other once the step between them, measured across the
            // text, holds a line, well before their upright boxes stop overlapping (Mermaid 13 keeps them all).
            if (AcrossRotation != 0)
                most = MathF.Min(most, Largest(_acrossTexts).Y / MathF.Abs(Angle.Sin(AcrossRotation * (MathF.PI / 180))));
            float step = categories && !horizontal ? plotWidth / points : MathF.Abs((float)(across.Fraction(_acrossTicks[1].Value) - across.Fraction(_acrossTicks[0].Value))) * plotWidth;
            while (_every < _acrossTexts.Count && most > (step * _every) - (categories && !horizontal ? 2 : gap))
                _every++;
        }
        if (_xyLook is null)
            _above = axes && !string.IsNullOrEmpty(upTitle) ? AxisTitle(upTitle, upType.TitleFontSize, plotWidth, true) : null;
        if (reserved.HasValue && _xyLook is null && _above is not null) {
            float need = _above.Size.Y + (2 * upType.TitlePadding.GetValueOrDefault());
            if (need <= axisHeightRoom) {
                axisHeightRoom -= need;
            }
            else {
                _above = null;
                upHidden |= ChartAxisParts.Title;
            }
        }
        _below = axes && !string.IsNullOrEmpty(acrossTitle) ? AxisTitle(acrossTitle, acrossType.TitleFontSize, plotWidth,
            _xyLook is null) : null;
        if (reserved.HasValue && axes) {
            acrossHidden = ReserveAxis(acrossType, acrossHidden, axisHeightRoom, AcrossLabelSize.Y, _below?.Size.Y ?? 0);
            if ((acrossHidden & ChartAxisParts.Labels) != 0) {
                _acrossTexts.Clear();
                _right = options.Width > 0 && _xyLook is null ? MathF.Floor(options.Width - margin) : _right + _end;
                _end = 0;
                plotWidth = _right - _left;
            }
            if ((acrossHidden & ChartAxisParts.Title) != 0)
                _below = null;
        }
        _footer = _acrossTexts.Count == 0 ? 0 : (gap / 2) + AcrossLabelSize.Y;
        float acrossSpace = _footer + (_below is null ? 0 : _below.Size.Y + (2 * (acrossType.TitlePadding ?? (gap / 4))));
        if (_xyLook is null && _acrossTexts.Count > 0 && acrossType.LabelPadding is { } labelPadding)
            acrossSpace += (2 * labelPadding) - (gap / 2);
        bool acrossTop = _xyLook is not null && horizontal && axes;
        float acrossLine = axes ? AxisLineDepth(acrossType, acrossHidden) : 0;
        float acrossTick = axes ? AxisTickDepth(acrossType, acrossHidden) : 0;
        if (_xyLook is not null) {
            acrossSpace = acrossLine + acrossTick + (_acrossTexts.Count == 0 ? 0 : AcrossLabelSize.Y + (2 * (acrossType.LabelPadding ?? 5)))
                + (_below is null ? 0 : _below.Size.Y + (2 * (acrossType.TitlePadding ?? 5)));
        }
        else {
            acrossSpace += acrossLine + acrossTick;
        }

        float axisTopGap = _xyLook is null && axes ? (reserved.HasValue ? margin : _model.ShowValues && !IsBoxes ? chart.Line * 1.1f : chart.Line / 2) : 0;
        if (_xyLook is null && _above is not null && upType.TitlePadding is { } upPadding)
            axisTopGap += 2 * upPadding;
        _top = MathF.Ceiling(_titleTop + (_xyLook is not null ? 0 : _above?.Size.Y ?? 0) + (acrossTop ? acrossSpace : 0) + axisTopGap);
        float legendHeight = !legend || side ? 0 : rows > 0 ? HeatLegend(0, 0, 0, false) : Legend(plotWidth, 0, 0, false).Y;
        _layoutLegend = side ? _sideLegend.X > 0 : legend && (!reserved.HasValue || legendHeight <= MathF.Max(0, axisHeightRoom - acrossSpace));
        _layoutAcrossHidden = acrossHidden;
        _layoutUpHidden = upHidden;
        float under = (acrossTop ? 0 : acrossSpace) + (_layoutLegend && !side ? legendHeight : 0);
        _bottom = options.Height > 0 ? (_xyLook is not null && axes ? options.Height - under : MathF.Floor(options.Height - margin - under))
            : _top + MathF.Ceiling(horizontal ? MathF.Max(chart.Em(18), (_x.IsCategory ? _x.Slots : categories ? points : 0) * RowHeight()) : rows > 0 ? Math.Clamp(rows * RowHeight(), chart.Em(6), chart.Em(60)) : chart.Em(22));
        if (_bottom - _top < MinimumPlot && options.Height > 0 && (axes || legend || title))
            return false;
        _right = MathF.Max(_right, _left + 1);
        _bottom = MathF.Max(_bottom, _top + 1);
        if (_xyLook is not null && axes) {
            float width = _right - _left, height = _bottom - _top;
            Vector2 acrossSize = AcrossLabelSize, upSize = Largest(_upTexts);
            float xLength = horizontal ? height : width, yLength = horizontal ? width : height;
            // A fifth of the room the axis was given, which is what the plot's reserved share leaves (layout/axis.ts calculateSpace).
            float xRoom = MathF.Min(xLength, horizontal ? axisHeightRoom : axisWidthRoom);
            float yRoom = MathF.Min(yLength, horizontal ? axisWidthRoom - _left : axisHeightRoom - acrossSpace);
            float xPad = MathF.Min((horizontal ? upSize.Y : acrossSize.X) / 2, MathF.Max(0, xRoom) * 0.2f);
            float yPad = MathF.Min((horizontal ? acrossSize.X : upSize.Y) / 2, MathF.Max(0, yRoom) * 0.2f);
            // Where that leaves the top label half off the canvas, as Mermaid's lies, the pad is as much of the plot as the label needs.
            float topPad = MathF.Min(height * 0.2f, (upSize.Y / 2) - _top);
            if (horizontal)
                xPad = MathF.Max(xPad, topPad);
            else
                yPad = MathF.Max(yPad, topPad);
            int xTicks = Math.Max(1, horizontal ? _upTicks.Count : _acrossTicks.Count);
            if (_barCount > 0) {
                float barPadding = MathF.Floor(0.35f * (xLength - (2 * xPad)) / xTicks);
                xPad = MathF.Max(xPad, barPadding);
                _barHalf = 0.475f * MathF.Min(2 * xPad, (xLength - (2 * xPad)) / xTicks) / xLength;
            }
            _x.SetOuterPadding(xPad / xLength, pointCategories: true);
            _y.SetOuterPadding(yPad / yLength);
        }
        _upEvery = 1;
        if (_xyLook is null) {
            PadForMarks();
            if (up.IsCategory && _upTexts.Count > 0) {
                // The names of rows keep the lines their row holds.
                WrapAll(_upTicks, _upTexts, MathF.Max(1, labels), true, null, Math.Clamp((int)((_bottom - _top) / up.Slots / chart.Line), 1, MostLines));
            }
            PickLabels(false);
        }
        else if (!up.IsCategory) {
            for (int i = 1; i < _upTexts.Count; i++) {
                float distance = (float)Math.Abs(up.Fraction(_upTicks[i].Value) - up.Fraction(_upTicks[i - 1].Value)) * (_bottom - _top);
                float needed = (_upTexts[i].Size.Y + _upTexts[i - 1].Size.Y) / 2;
                if (distance > 0 && distance < needed)
                    _upEvery = Math.Max(_upEvery, (int)MathF.Min(_upTexts.Count, MathF.Ceiling((needed + chart.Em(0.125f)) / distance)));
            }
        }
        if (_xyLook is not null && options.Height > 0
            && TickOverlap(false) > 0.01f && (axes || legend || title)) {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Moves the ends of the axes apart by what the marks nearest to them reach past their points: bars, points and caps along X,
    /// and a thick line both ways. Lines and areas of an ordinary width still fill the plot from side to side.
    /// </summary>
    private void PadForMarks() {
        if (_barShare == 0)
            _barShare = _barHalf;
        float along = _horizontal ? _bottom - _top : _right - _left, up = _horizontal ? _right - _left : _bottom - _top, padX = 0, padY = 0;
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind is PlotKind.Histogram or PlotKind.BoxPlot)
                continue;
            float line = series.Kind is PlotKind.Line or PlotKind.Area or PlotKind.Step ? ThickReach(series) : 0;
            float reach = series.Kind switch {
                PlotKind.Bars or PlotKind.Waterfall => _barShare * along,
                PlotKind.Scatter or PlotKind.Stem => _chart.Em(0.22f) + 2,
                PlotKind.ErrorBars => _chart.Em(0.35f) + 2,
                _ => line,
            };
            if (reach == 0)
                continue;
            for (int i = 0; i < series.Count; i++) {
                if (!double.IsFinite(series.Top(i)))
                    continue;
                padX = MathF.Max(padX, Pad(_x.Fraction(series.X[i]), reach / along));
                if (line > 0)
                    padY = MathF.Max(padY, Pad(_y.Fraction(series.Top(i)), line / up));
            }
        }
        _x.SetOuterPadding(padX);
        _y.SetOuterPadding(padY);
        _barHalf = _barShare * (1 - (2 * padX));

        // What puts a point this far along at least this far from the ends; none for one that is not in the plot.
        static float Pad(double at, float reach) {
            double near = Math.Min(at, 1 - at);
            return near >= -1e-9 && near < reach ? (float)Math.Min(0.25, (reach - near) / Math.Max(0.5, 1 - (2 * near))) : 0;
        }
    }

    /// <summary>A bar's half width when the axis has no padding.</summary>
    private float _barShare;

    /// <summary>How far a line of this width reaches past the plot when its middle is on the edge, over a small margin.</summary>
    private float ThickReach(Plotted series) =>
        _xyLook is not null ? 0 : Math.Clamp((series.Source.LineWidth * 0.625f) - _chart.Em(0.25f), 0, MathF.Min(_right - _left, _bottom - _top) / 4);

    private const int MostLines = 3;
    /// <summary>Whether each tick of the axis has its label, in a chart of the host's.</summary>
    private readonly List<bool> _acrossShown = [], _upShown = [];
    private readonly List<(float At, float Half, float Tick, int Index)> _placed = [];

    /// <summary>The height of a row whose name is on the vertical axis.</summary>
    private float RowHeight() => MathF.Max(_chart.Line * 1.4f, _xyLook is null ? Largest(_upTexts).Y + (_chart.Line * 0.4f) : 0);

    /// <summary>
    /// Chooses the tick labels that clear each other: every one, every second and so on where the ticks are even, and else
    /// each that clears the one before it. Returns the step.
    /// </summary>
    private int PickLabels(bool across) {
        (List<bool> shown, List<PixelText> texts) = across ? (_acrossShown, _acrossTexts) : (_upShown, _upTexts);
        List<(double Value, string Label)> ticks = across ? _acrossTicks : _upTicks;
        AxisScale scale = across == _horizontal ? _y : _x;
        float length = across ? _right - _left : _bottom - _top, gap = across ? _chart.Em(0.4f) : 0, largest = 0;
        shown.Clear();
        _placed.Clear();
        bool sorted = true;
        for (int i = 0; i < texts.Count; i++) {
            shown.Add(false);
            double at = scale.Fraction(ticks[i].Value);
            if (at is not (>= -1e-9 and <= 1 + 1e-9))
                continue;
            float half = (across ? texts[i].Size.X : texts[i].Size.Y) / 2;
            float tick = (float)at * length, place = across ? AcrossMiddle(i, _left + tick) : tick;
            sorted &= _placed.Count == 0 || place >= _placed[^1].At;
            largest = MathF.Max(largest, half * 2);
            _placed.Add((place, half, tick, i));
        }
        if (_placed.Count == 0)
            return 1;
        if (!sorted)
            _placed.Sort(static (a, b) => a.At.CompareTo(b.At));
        int every = 1;
        if (scale.IsCategory) {
            every = Math.Max(1, (int)MathF.Ceiling(((largest + gap) * scale.Slots / length) - 0.01f));
        }
        else if (_placed.Count > 2) {
            float step = (_placed[^1].Tick - _placed[0].Tick) / (_placed.Count - 1);
            bool even = step > 0;
            for (int i = 1; even && i < _placed.Count; i++)
                even = MathF.Abs(_placed[i].Tick - _placed[i - 1].Tick - step) < 1;
            if (even)
                every = Math.Max(1, (int)MathF.Ceiling(((largest + gap) / step) - 0.01f));
        }
        float end = float.NegativeInfinity;
        for (int i = 0; i < _placed.Count; i += every) {
            (float at, float half, _, int index) = _placed[i];
            if (at - half < end - 0.01f)
                continue;
            shown[index] = true;
            end = at + half + gap;
        }
        return every;
    }

    /// <summary>The middle of a label under the plot: one at an end moves in as far as the canvas asks.</summary>
    private float AcrossMiddle(int index, float x) {
        float margin = _chart.Margin, reach = RotatedSize(_acrossTexts[index].Size, AcrossRotation).X / 2;
        AxisScale across = _horizontal ? _y : _x;
        // End labels of a numeric axis sit at the plot's corners, inside the drawing.
        float middle = across.IsCategory ? x : Math.Clamp(x, MathF.Min(_left, margin + reach), _right + margin + _end);
        if (_xyLook is null)
            middle = MathF.Max(middle, _left - _chart.Em(0.4f) + reach); // clear of the lowest label beside the plot
        if (_canvasWidth > 0)
            middle = MathF.Min(middle, _canvasWidth - reach); // the canvas keeps its size, so a long last label moves in
        return MathF.Max(middle, reach);
    }

    private bool UpLabelVisible(int index) {
        if (_xyLook is null)
            return _upShown[index];
        if (_upEvery == 1 || index == 0 || index == _upTexts.Count - 1)
            return true;
        if (index % _upEvery != 0)
            return false;
        AxisScale up = _horizontal ? _x : _y;
        float distance = (float)Math.Abs(up.Fraction(_upTicks[^1].Value) - up.Fraction(_upTicks[index].Value)) * (_bottom - _top);
        return distance >= ((_upTexts[^1].Size.Y + _upTexts[index].Size.Y) / 2) + _chart.Em(0.125f);
    }

    private static float WidestWord(ReadOnlySpan<char> text, LabelFont font) {
        float widest = 0;
        foreach (Range word in text.SplitAny(" \n"))
            widest = MathF.Max(widest, font.Measure(text[word]));
        return MathF.Max(1, widest);
    }

    private static ChartAxisParts ReserveAxis(CartesianAxisTypography type, ChartAxisParts hidden, float room, float labels, float title) {
        Take(ChartAxisParts.Line, AxisLineDepth(type, hidden), strict: true);
        Take(ChartAxisParts.Labels, labels > 0 ? labels + (2 * (type.LabelPadding ?? 5)) : 0);
        Take(ChartAxisParts.Ticks, AxisTickDepth(type, hidden));
        Take(ChartAxisParts.Title, title > 0 ? title + (2 * (type.TitlePadding ?? 5)) : 0);
        return hidden;

        void Take(ChartAxisParts part, float needed, bool strict = false) {
            if ((hidden & part) != 0)
                return;
            if (strict ? room > needed : room >= needed)
                room -= needed;
            else
                hidden |= part;
        }
    }

    private void WrapAll(List<(double Value, string Label)> ticks, List<PixelText> texts, float width, bool visible = true, float? fontSize = null, int lines = MostLines) {
        texts.Clear();
        if (!visible)
            return;
        LabelFont font = AxisLabelFont(fontSize);
        foreach ((_, string label) in ticks) {
            float line = font.LineHeight;
            texts.Add(_xyLook is not null ? _chart.WrapBounded(label, font, width, lineHeight: line)
                : FitLabel(label, font, width, lines));
        }
    }

    private PixelText FitLabel(string label, LabelFont font, float width, int lines) => _chart.Fit(label, font, width, lines);

    private PixelText AxisTitle(string title, float? authored, float width, bool bold) => _xyLook is not null
        ? _chart.WrapBounded(title, AxisTitleFont(authored), width, bold)
        : _chart.Wrap(title, AxisTitleFont(authored), width, bold);

    private LabelFont AxisLabelFont(float? authored) => _chart.Font with { Size = authored ?? (_xyLook is not null ? _chart.Font.Size * (14f / 16) : _chart.Font.Size) };
    private LabelFont AxisTitleFont(float? authored) => _chart.Font with { Size = authored ?? _chart.Font.Size };

    private static float AxisLineDepth(CartesianAxisTypography type, ChartAxisParts hidden) =>
        (hidden & ChartAxisParts.Line) != 0 ? 0 : type.AxisLineWidth ?? 2;

    private static float AxisTickDepth(CartesianAxisTypography type, ChartAxisParts hidden) =>
        (hidden & ChartAxisParts.Ticks) != 0 ? 0 : type.TickLength ?? 5;

    // Recorded widths are multiples of RasterOptions.LineWidth (1.25 by default).
    private static float AxisStroke(float? authored, float fallback) => authored is { } width ? width * 0.8f : fallback;

    private float AcrossRotation => _horizontal ? 0 : _xyLook?.Typography?.X.LabelRotation ?? 0;
    private Vector2 AcrossLabelSize => RotatedSize(Largest(_acrossTexts), AcrossRotation);

    private static Vector2 RotatedSize(Vector2 size, float angle) {
        if (angle == 0)
            return size;
        (float sin, float cos) = Angle.SinCos(angle * (MathF.PI / 180));
        return new((MathF.Abs(cos) * size.X) + (MathF.Abs(sin) * size.Y),
            MathF.Max(size.Y, (MathF.Abs(sin) * size.X) + (MathF.Abs(cos) * size.Y)));
    }

    private static Vector2 Largest(List<PixelText> texts) {
        Vector2 size = Vector2.Zero;
        foreach (PixelText text in texts)
            size = Vector2.Max(size, text.Size);
        return size;
    }

    private Vector2 _sideLegend;

    /// <summary>
    /// Mermaid 13's xychart legend, right of the plot: one row a plot name, <c>legendFontSize</c> high (14 unless set) plus the
    /// name's extra lines, and half the size apart, inside <c>legendPadding</c> (10); a bar's swatch is a square of three quarters
    /// of the font size, a line's a stroke as long. A name of several lines keeps its first line where one line sits and grows
    /// down. Drawn or only measured; returns its size, zero without a named plot.
    /// </summary>
    private Vector2 SideLegend(float left, float top, bool draw) {
        float size = _xyLook?.Typography?.LegendFontSize ?? 14, padding = _xyLook?.Typography?.LegendPadding ?? 10;
        float marker = size * 0.75f, markerGap = size * 0.35f;
        LabelFont font = _chart.Font with { Size = size };
        DiagramTheme? theme = _chart.Options.Theme;
        float widest = 0, y = top + padding, extra = 0;
        int count = 0;
        foreach (Plotted series in _series) {
            if (!series.Shown || string.IsNullOrEmpty(series.Source.Name) || series.Kind == PlotKind.BoxPlot)
                continue;
            PixelText name = _chart.Wrap(series.Source.Name, font, float.PositiveInfinity);
            float more = MathF.Max(0, name.Size.Y - font.LineHeight);
            widest = MathF.Max(widest, name.Size.X);
            if (draw) {
                float x = left + padding, middle = y + (marker / 2);
                if (series.Kind is PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall) {
                    _chart.Scene.FillRectangle(new(x, y), new(x + marker, y + marker), 0, series.Style.Fill);
                    if (series.Style.Outline > 0)
                        _chart.Scene.StrokeRectangle(new(x, y), new(x + marker, y + marker), 0, series.Style.Ink, series.Style.Outline);
                }
                else {
                    _chart.Scene.StrokeLine(new(x, middle), new(x + marker, middle), series.Color, series.Source.LineWidth);
                }

                int ink = (theme?.XyChartLegendText ?? theme?.Text ?? PixelScene.Foreground).Rgb;
                float line = middle;
                if (name.IsStyled) {
                    _chart.Block(name, x + marker + markerGap, middle - (font.LineHeight / 2), color: ink, leftAligned: true);
                }
                else {
                    foreach ((string value, float width) in name.Lines) {
                        _chart.Put(value, font, x + marker + markerGap, line, width, ink);
                        line += font.LineHeight;
                    }
                }
            }
            y += size + more + (size * 0.5f);
            extra += more;
            count++;
        }
        return count == 0 ? default : new((padding * 2) + marker + markerGap + widest, (padding * 2) + (count * size) + extra + ((count - 1) * size * 0.5f));
    }

    /// <summary>Whether a legend tells more than the title: one series under a title has none.</summary>
    private bool LegendSays() {
        if (_xyLook is not null || Rows > 0 || string.IsNullOrEmpty(_model.Title))
            return true;
        int shown = 0;
        foreach (Plotted series in _series)
            shown += series.Shown ? 1 : 0;
        return shown > 1;
    }

    /// <summary>The legend's entries, in rows from its corner or in one <paramref name="column"/>, drawn or only measured. Returns its size.</summary>
    private Vector2 Legend(float width, float left, float top, bool draw, bool column = false) {
        LabelFont font = _chart.Font with { Size = _xyLook?.Typography?.LegendFontSize ?? _chart.Font.Size };
        float padding = column ? 0 : _xyLook?.Typography?.LegendPadding ?? _chart.Em(0.5f);
        float x = 0, y = 0, rowHeight = 0, widest = 0, side = font.Size * 0.8f, key = side;
        bool any = false;
        foreach (Plotted series in _series) {
            // A dashed line needs room for its dashes.
            if (_xyLook is null && series.Shown && series.Source.Dashed && series.Kind is PlotKind.Line or PlotKind.Step)
                key = font.Size * 1.6f;
        }
        foreach (Plotted series in _series) {
            if (!series.Shown || string.IsNullOrEmpty(series.Source.Name) || series.Kind == PlotKind.BoxPlot)
                continue;
            float available = column ? width : MathF.Max(1, width - key - (font.Size * 1.2f));
            PixelText text = _xyLook is not null ? _chart.WrapBounded(series.Source.Name, font, available) : FitLabel(series.Source.Name, font, available, MostLines);
            float needs = text.Size.X + key + (font.Size * 0.5f);
            if (!any) {
                y += padding;
                any = true;
            }
            else if (column || x + needs > width) {
                x = 0;
                y += rowHeight + (column ? font.Size * 0.3f : 0);
                rowHeight = 0;
            }
            if (draw && _xyLook is not null) {
                _chart.Legend(text, left + x, top + y, new(new(series.Color), series.Color, 0), _chart.Options.Theme?.XyChartLegendText ?? PixelScene.Foreground);
            }
            else if (draw) {
                Key(series, new(left + x, top + y + ((font.LineHeight - side) / 2)), new(key, side));
                _chart.Block(text, left + x + key + (font.Size * 0.5f), top + y, lineHeight: font.LineHeight);
            }
            widest = MathF.Max(widest, x + needs);
            x += needs + font.Size;
            rowHeight = MathF.Max(rowHeight, text.Size.Y);
        }
        return any ? new(widest, y + rowHeight + (!column && _xyLook?.Typography?.LegendPadding is not null ? padding : 0)) : default;
    }

    /// <summary>A series' legend key: its mark, small.</summary>
    private void Key(Plotted series, Vector2 corner, Vector2 size) {
        Vector2 middle = corner + (size / 2), half = new(size.Y / 2), up = new(0, size.Y / 2), quarter = new(size.Y / 4, 0);
        float width = MathF.Min(series.Source.LineWidth, size.Y / 2), dot = _chart.Em(0.22f);
        bool diamond = series.Source.Marker == ChartMarker.Diamond;
        switch (series.Kind) {
            case PlotKind.Line or PlotKind.Step:
                Vector2 across = new(size.X / 2, 0);
                _chart.Scene.StrokePolyline([middle - across, middle + across], series.Color, width, series.Source.Dashed);
                break;
            case PlotKind.Scatter:
                Dot(middle, dot * 1.2f, diamond, series.Color);
                break;
            case PlotKind.Stem:
                _chart.Scene.StrokeLine(middle - up + new Vector2(0, dot), middle + up, series.Color, width * 0.7f);
                Dot(middle - up + new Vector2(0, dot), dot, diamond, series.Color);
                break;
            case PlotKind.ErrorBars:
                _chart.Scene.StrokeLine(middle - up, middle + up, series.Color, width * 0.7f);
                Dot(middle, dot, diamond, series.Color);
                break;
            case PlotKind.Kagi:
                _chart.Scene.StrokeLine(middle - quarter - up, middle - quarter + up, KagiInk(false), KagiWidth(false));
                _chart.Scene.StrokeLine(middle + quarter - up, middle + quarter + up, KagiInk(true), KagiWidth(true));
                break;
            case PlotKind.Waterfall when FirstStep(series, rises: true) is >= 0 and var rise && FirstStep(series, rises: false) is >= 0 and var fall:
                _chart.Mark(middle - half, middle + new Vector2(0, half.Y), WaterfallStyle(series, rise));
                _chart.Mark(middle - new Vector2(0, half.Y), middle + half, WaterfallStyle(series, fall));
                break;
            case PlotKind.Waterfall:
                _chart.Mark(middle - half, middle + half, series.Count > 0 ? WaterfallStyle(series, Math.Max(0, FirstStep(series, rises: series.Y[0] > 0))) : series.Style);
                break;
            default:
                _chart.Mark(middle - half, middle + half, series.Style);
                break;
        }
    }

    private static int FirstStep(Plotted series, bool rises) {
        for (int i = 0; i < series.Count; i++) {
            if (rises ? series.Y[i] > 0 : series.Y[i] < 0)
                return i;
        }
        return -1;
    }

    private void Dot(Vector2 at, float radius, bool diamond, int color) {
        if (diamond)
            _chart.Scene.FillPolygon([at - new Vector2(0, radius * 1.3f), at + new Vector2(radius * 1.3f, 0), at + new Vector2(0, radius * 1.3f), at - new Vector2(radius * 1.3f, 0)], color);
        else
            _chart.Scene.FillEllipse(at, new(radius), color);
    }

    private int Paint(in ChartSettings options, bool axes, bool legend) {
        legend = _layoutLegend;
        _valuesOmitted = 0;
        PixelChart chart = _chart;
        float margin = chart.Margin, gap = chart.Em(0.5f);
        float frameWidth = options.Width > 0 ? options.Width : _right + margin;
        bool horizontal = _horizontal;
        DiagramTheme? theme = chart.Options.Theme;
        int fallback = (theme?.Text ?? PixelScene.Foreground).Rgb;
        int acrossTitle = ((horizontal ? theme?.XyChartYAxisTitle : theme?.XyChartXAxisTitle) ?? fallback).Rgb;
        int acrossLabel = ((horizontal ? theme?.XyChartYAxisLabel : theme?.XyChartXAxisLabel) ?? fallback).Rgb;
        int acrossTick = ((horizontal ? theme?.XyChartYAxisTick : theme?.XyChartXAxisTick) ?? fallback).Rgb;
        int acrossLine = ((horizontal ? theme?.XyChartYAxisLine : theme?.XyChartXAxisLine) ?? fallback).Rgb;
        int upTitle = ((horizontal ? theme?.XyChartXAxisTitle : theme?.XyChartYAxisTitle) ?? fallback).Rgb;
        int upLabel = ((horizontal ? theme?.XyChartXAxisLabel : theme?.XyChartYAxisLabel) ?? fallback).Rgb;
        int upTick = ((horizontal ? theme?.XyChartXAxisTick : theme?.XyChartYAxisTick) ?? fallback).Rgb;
        int upLine = ((horizontal ? theme?.XyChartXAxisLine : theme?.XyChartYAxisLine) ?? fallback).Rgb;
        AxisScale across = horizontal ? _y : _x, up = horizontal ? _x : _y;
        ChartAxisParts acrossHidden = _layoutAcrossHidden;
        ChartAxisParts upHidden = _layoutUpHidden;
        CartesianAxisTypography acrossType = (horizontal ? _xyLook?.Typography?.Y : _xyLook?.Typography?.X) ?? default;
        CartesianAxisTypography upType = (horizontal ? _xyLook?.Typography?.X : _xyLook?.Typography?.Y) ?? default;
        float upLineSpace = AxisLineDepth(upType, upHidden);
        float upTickSpace = AxisTickDepth(upType, upHidden);
        float acrossLineSpace = AxisLineDepth(acrossType, acrossHidden);
        float acrossTickSpace = AxisTickDepth(acrossType, acrossHidden);
        // A host's grid is along the values only, and along both axes of a scatter plot.
        bool grid = _xyLook is null && Rows == 0, bothWays = grid && Array.TrueForAll(_series, static series => !series.Shown || series.Kind == PlotKind.Scatter);
        float upTickWidth = AxisStroke(upType.TickWidth, 1.6f);
        float acrossTickWidth = AxisStroke(acrossType.TickWidth, 1.6f);
        float upAxisWidth = AxisStroke(upType.AxisLineWidth, 1.6f);
        float acrossAxisWidth = AxisStroke(acrossType.AxisLineWidth, 1.6f);
        bool acrossTop = _xyLook is not null && horizontal;
        int rows = Rows;
        if (_above is not null) {
            if (_xyLook is not null) {
                float scale = _above.Size.X > 0 ? MathF.Min(1, (_bottom - _top) / _above.Size.X) : 1;
                LabelFont font = _above.Font with { Size = _above.Font.Size * scale };
                float x = (upType.TitlePadding ?? 5) + (font.LineHeight / 2), y = (_top + _bottom) / 2;
                if (_above.IsStyled) {
                    PixelText title = scale < 1 ? chart.WrapBounded((horizontal ? _model.XAxis : _model.YAxis).Title!, font, _bottom - _top + 1) : _above;
                    chart.BlockTurned(title, new(x + ((_above.Lines.Count - 1) * _above.Font.LineHeight / 2), y), upTitle, -90);
                }
                else {
                    foreach ((string text, float width) in _above.Lines) {
                        chart.Put(text, font, x, y, width * scale, upTitle, anchor: GeometryAnchor.Middle, rotation: -90);
                        x += _above.Font.LineHeight;
                    }
                }
            }
            else {
                chart.Block(_above, margin, _titleTop + (upType.TitlePadding ?? 0), color: upTitle, decoration: LabelDecoration.Bold, lineHeight: _above.Font.LineHeight);
            }
        }
        for (int i = 0; i < _model.Bands.Count; i++) {
            ChartBand band = _model.Bands[i];
            double from = _y.Fraction(band.From), to = _y.Fraction(band.To);
            if (!double.IsFinite(from) || !double.IsFinite(to))
                continue;
            Vector2 a = PlaceAt(0, Math.Clamp(from, 0, 1)), b = PlaceAt(1, Math.Clamp(to, 0, 1)), min = Vector2.Min(a, b), size = Vector2.Max(a, b) - min;
            if (size.X > 0 && size.Y > 0)
                chart.Fill(min.X, min.Y, size.X, size.Y, band.Color, 40);
        }
        for (int i = 0; i < _upTicks.Count; i++) {
            double at = up.Fraction(_upTicks[i].Value);
            if (at is not (>= -1e-9 and <= 1 + 1e-9))
                continue;
            bool labelled = (_xyLook is null && _upTexts.Count == 0) || UpLabelVisible(i);
            if (!labelled && (_xyLook is not null || up.IsCategory))
                continue;
            float y = horizontal && !ReverseHorizontalX ? Between.Lerp(_top, _bottom, (float)at) : Between.Lerp(_bottom, _top, (float)at);
            if (upTickSpace > 0 && upTickWidth > 0)
                chart.Scene.StrokeLine(new(_left - upLineSpace - upTickSpace, y), new(_left - upLineSpace, y), upTick, upTickWidth);
            if (grid && (!horizontal || bothWays) && (upHidden & ChartAxisParts.Ticks) == 0)
                chart.Scene.StrokeLine(new(_left, y), new(_right, y), PixelChart.Grid, 0.8f);
            if ((upHidden & ChartAxisParts.Labels) != 0 || !labelled)
                continue;
            TickText(_upTexts[i], _left - upLineSpace - upTickSpace - (upType.LabelPadding ?? (_xyLook is not null ? 5 : gap)), y - (_upTexts[i].Size.Y / 2), GeometryAnchor.End, upLabel);
        }
        float end = 0;
        for (int i = 0; i < _acrossTicks.Count; i++) {
            double at = across.Fraction(_acrossTicks[i].Value);
            if (at is not (>= -1e-9 and <= 1 + 1e-9))
                continue;
            float x = Between.Lerp(_left, _right, (float)at);
            // Among names, only those written have a tick; a number's place is its own.
            if (acrossTickSpace > 0 && acrossTickWidth > 0 && (_xyLook is not null || !across.IsCategory || _acrossTexts.Count == 0 || _acrossShown[i])) {
                float y = acrossTop ? _top - acrossLineSpace : _bottom + acrossLineSpace;
                chart.Scene.StrokeLine(new(x, y), new(x, y + (acrossTop ? -acrossTickSpace : acrossTickSpace)), acrossTick, acrossTickWidth);
            }
            if (grid && (horizontal || bothWays) && (acrossHidden & ChartAxisParts.Ticks) == 0)
                chart.Scene.StrokeLine(new(x, _top), new(x, _bottom), PixelChart.Grid, 0.8f);
            if ((acrossHidden & ChartAxisParts.Labels) != 0 || (_xyLook is null ? !_acrossShown[i] : i % _every != 0))
                continue;
            float reach = RotatedSize(_acrossTexts[i].Size, AcrossRotation).X / 2, middle = AcrossMiddle(i, x);
            float labelTop = acrossTop ? _top - acrossLineSpace - acrossTickSpace - (acrossType.LabelPadding ?? 5) - _acrossTexts[i].Size.Y
                : _bottom + acrossLineSpace + acrossTickSpace + (acrossType.LabelPadding ?? (_xyLook is not null ? 5 : gap / 2));
            TickText(_acrossTexts[i], middle, labelTop, GeometryAnchor.Middle, acrossLabel, AcrossRotation);
            end = MathF.Max(end, middle + reach - _right);
        }
        Series();
        // A host's captions are placed first and its values where room is left; Mermaid's points stand clear of its values.
        int firstLabel = chart.Labels.Count, valueLabels = 0;
        if (_xyLook is null)
            Notes();
        if (_model.ValueLabels != ValueLabels.None)
            valueLabels = BarValueLabels();
        else if (_model.ShowValues && !_shaped)
            valueLabels = SeriesValues(firstLabel);
        // Above the plot, where no value stands; a chart without axes is only its marks.
        if (_xyLook is null && axes && _valuesOmitted > 0 && chart.More(0, _valuesOmitted) is { } more && chart.Width(more) <= _right - _left)
            chart.Text(more, _right, _top - (chart.Line * 0.55f), GeometryAnchor.End);
        if (_xyLook is not null)
            Notes();
        chart.Scene.MarksAt = chart.Scene.Count;
        if (axes) {
            if ((upHidden & ChartAxisParts.Line) == 0 && upAxisWidth > 0)
                chart.Scene.StrokeLine(new(_left - (upLineSpace / 2), _top), new(_left - (upLineSpace / 2), _bottom), upLine, upAxisWidth);
            float y = acrossTop ? _top - (acrossLineSpace / 2) : _bottom + (acrossLineSpace / 2);
            if ((acrossHidden & ChartAxisParts.Line) == 0 && acrossAxisWidth > 0)
                chart.Scene.StrokeLine(new(_left, y), new(_right, y), acrossLine, acrossAxisWidth);
        }
        float under = _bottom + (acrossTop ? 0 : _xyLook is not null && axes
            ? acrossLineSpace + acrossTickSpace + (_acrossTexts.Count == 0 ? 0 : (2 * (acrossType.LabelPadding ?? 5)) + AcrossLabelSize.Y)
            : _footer + (axes ? acrossLineSpace + acrossTickSpace : 0) + (_acrossTexts.Count > 0 && acrossType.LabelPadding is { } p ? (2 * p) - (gap / 2) : 0));
        if (_below is not null) {
            chart.Block(_below, (_left + _right) / 2, acrossTop ? _titleTop + (acrossType.TitlePadding ?? 5) : under + (acrossType.TitlePadding ?? (_xyLook is not null ? 5 : gap / 2)), GeometryAnchor.Middle, acrossTitle,
                _xyLook is not null ? LabelDecoration.None : LabelDecoration.Bold, lineHeight: _below.Font.LineHeight);
            if (!acrossTop)
                under += _below.Size.Y + (2 * (acrossType.TitlePadding ?? (_xyLook is not null ? 5 : gap / 4)));
        }
        if (legend && _sideLegend.X > 0 && _xyLook is null)
            Legend(chart.Em(10), _right + chart.Em(1), _top + MathF.Max((_bottom - _top - _sideLegend.Y) / 2, 0), true, column: true);
        else if (legend && _sideLegend.X > 0)
            SideLegend(_right, _top + MathF.Max((_bottom - _top - _sideLegend.Y) / 2, 0), true);
        else if (legend)
            under += rows > 0 ? HeatLegend(_left, under, _right - _left, true) : Legend(_right - _left, _left, under, true).Y;
        chart.Finish(options.Width > 0 ? options.Width : _right + MathF.Max(MathF.Max(_end, end), _xyLook is null ? _sideLegend.X : 0) + margin, options.Height > 0 ? options.Height : under + margin,
            _xyLook is not null && axes ? (_left + _right) / 2 : null);
        if (options.Width > 0 || options.Height > 0)
            chart.Resize(options.Width > 0 ? options.Width : chart.Size.X, options.Height > 0 ? options.Height : chart.Size.Y);
        return valueLabels;

        void TickText(PixelText text, float x, float top, GeometryAnchor anchor, int color, float rotation = 0) {
            if (rotation != 0) {
                LabelFont rotatedFont = text.Font;
                float lineHeight = rotatedFont.LineHeight;
                Vector2 size = RotatedSize(text.Size, rotation);
                float centerX = Math.Clamp(x, size.X / 2, MathF.Max(size.X / 2, frameWidth - (size.X / 2)));
                if (text.IsStyled) {
                    chart.BlockTurned(text, new(centerX, top + (size.Y / 2)), color, rotation);
                    return;
                }
                float centerY = top + (size.Y / 2), relativeY = (-text.Size.Y / 2) + (lineHeight / 2);
                (float sin, float cos) = Angle.SinCos(rotation * (MathF.PI / 180));
                foreach ((string value, float width) in text.Lines) {
                    chart.Put(value, rotatedFont, centerX - (sin * relativeY), centerY + (cos * relativeY), width, color,
                        anchor: GeometryAnchor.Middle, rotation: rotation, lineHeight: lineHeight);
                    relativeY += lineHeight;
                }
                return;
            }
            if (_xyLook is null || text.IsStyled) {
                chart.Block(text, x, top, anchor, color, lineHeight: text.Font.LineHeight);
                return;
            }
            LabelFont font = text.Font;
            float line = font.LineHeight, y = top + (line / 2);
            foreach ((string value, float width) in text.Lines) {
                chart.Put(value, font, x, y, width, color, anchor: anchor, lineHeight: line);
                y += line;
            }
        }
    }

    // ----- series

    private readonly List<Vector2> _run = [], _clipped = [], _spare = [], _floors = [];
    private readonly List<int> _floorEnds = [];
    private int _floor;

    private void Series() {
        if (_shaped) {
            PaintShapes();
            return;
        }
        if (IsBoxes) {
            foreach (Plotted series in _series) {
                if (series.Shown && series.Count > 0)
                    Box(series);
            }
            return;
        }
        foreach (Plotted series in _series) {
            if (series.Shown && series.Kind == PlotKind.Area)
                Area(series);
        }
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind is not (PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall))
                continue;
            if (series.Kind == PlotKind.Waterfall)
                Connectors(series);
            for (int i = 0; i < series.Count; i++) {
                (Vector2 min, Vector2 max) = Bar(series, i);
                // No change is still a step.
                if (series.Kind == PlotKind.Waterfall && double.IsFinite(series.Y[i]) && series.Y[i] == 0)
                    Segment(PlaceAt(_x.Fraction(series.X[i]) - _barHalf, _y.Fraction(series.To![i])), PlaceAt(_x.Fraction(series.X[i]) + _barHalf, _y.Fraction(series.To[i])), WaterfallStyle(series, i).Ink, 1.5f, false);
                if (max.X > min.X && max.Y > min.Y) {
                    MarkStyle style = series.Kind == PlotKind.Waterfall ? WaterfallStyle(series, i) : series.Style;
                    if (_xyLook is null) {
                        // Neighboring ranges of a histogram share the outline between them.
                        float shared = series.Kind == PlotKind.Histogram ? style.Outline * 0.625f : 0;
                        Vector2 reach = _horizontal ? new(0, shared) : new(shared, 0);
                        _chart.Mark(min - reach, max + reach, style);
                    }
                    else {
                        _chart.Scene.FillRectangle(min, max, 0, style.Fill);
                        if (style.Outline > 0)
                            _chart.Scene.StrokeRectangle(min, max, 0, style.Ink, style.Outline);
                    }
                    if (series.FirstPart >= 0)
                        _chart.Scene.Area(series.FirstPart + i, min, max);
                }
            }
        }
        foreach (Plotted series in _series) {
            if (!series.Shown)
                continue;
            switch (series.Kind) {
                case PlotKind.Line or PlotKind.Area or PlotKind.Step:
                    Lines(series);
                    break;
                case PlotKind.Stem:
                    for (int i = 0; i < series.Count; i++) {
                        Vector2 at = Point(series, i);
                        if (float.IsFinite(at.X))
                            Segment(PlaceAt(_x.Fraction(series.X[i]), Baseline), at, series.Color, series.Source.LineWidth * 0.7f, series.Source.Dashed);
                    }
                    break;
                case PlotKind.ErrorBars:
                    Brackets(series);
                    break;
            }
            if (series.FirstPart >= 0 && series.Kind == PlotKind.Line) {
                for (int i = 0; i < series.Count; i++) {
                    Vector2 at = Point(series, i);
                    if (float.IsFinite(at.X) && Inside(at))
                        _chart.Scene.Area(series.FirstPart + i, at - new Vector2(3), at + new Vector2(3));
                }
            }
            if (series.Kind is not (PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall))
                Markers(series);
        }
    }

    private enum RunUse : byte { Line, Floor, Area }

    /// <summary>Draws or keeps each unbroken run of points, in pixels, thinned to what can be seen.</summary>
    private void Runs(Plotted series, RunUse use) {
        bool top = use != RunUse.Floor;
        _run.Clear();
        // Many points per pixel: the first, lowest, highest and last of each column say everything.
        float length = _horizontal ? _bottom - _top : _right - _left;
        bool thin = series.Count > length * 4;
        int column = int.MinValue, low = -1, high = -1, first = -1, last = -1;
        for (int i = 0; i < series.Count; i++) {
            double value = top ? series.Top(i) : series.From is null ? double.NaN : series.From[i];
            double x = _x.Fraction(series.X[i]), y = top || series.From is not null ? _y.Fraction(value) : Baseline;
            bool gap = !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(series.Top(i));
            int here = gap ? int.MinValue : (int)Math.Clamp(x * length, -1e6, 1e6);
            if (thin && !gap && here == column) {
                last = i;
                if (value < Value(low))
                    low = i;
                if (value > Value(high))
                    high = i;
                continue;
            }
            Flush();
            if (gap) {
                if (_run.Count > 0)
                    Use(series, use);
                _run.Clear();
                column = int.MinValue;
                continue;
            }
            column = here;
            first = low = high = last = i;
        }
        Flush();
        if (_run.Count > 0)
            Use(series, use);

        double Value(int i) {
            return top ? series.Top(i) : series.From is null ? 0 : series.From[i];
        }

        void Flush() {
            if (first < 0)
                return;
            Add(first);
            if (last != first) {
                (int a, int b) = low < high ? (low, high) : (high, low);
                if (a != first)
                    Add(a);
                if (b != a && b != last)
                    Add(b);
                Add(last);
            }
            first = -1;
        }

        void Add(int i) {
            Vector2 at = top || series.From is not null ? Place(series.X[i], Value(i)) : PlaceAt(_x.Fraction(series.X[i]), Baseline);
            if (top && series.Kind == PlotKind.Step && _run.Count > 0)
                _run.Add(_horizontal ? new(_run[^1].X, at.Y) : new(at.X, _run[^1].Y));
            _run.Add(at);
        }
    }

    private void Use(Plotted series, RunUse use) {
        if (use == RunUse.Line) {
            StrokeRun(series);
        }
        else if (use == RunUse.Area) {
            FillRun(series);
        }
        else {
            _floors.AddRange(_run);
            _floorEnds.Add(_floors.Count);
        }
    }

    private void Lines(Plotted series) => Runs(series, RunUse.Line);

    /// <summary>Pieces inside the plot: a line leaves it where it crosses its edge, not at the point beyond.</summary>
    private void StrokeRun(Plotted series) {
        _clipped.Clear();
        float inset = ThickReach(series);
        for (int i = 1; i < _run.Count; i++) {
            Vector2 a = _run[i - 1], b = _run[i];
            if (!Clip(ref a, ref b, inset)) {
                Emit(series);
                continue;
            }
            if (_clipped.Count == 0 || _clipped[^1] != a) {
                Emit(series);
                _clipped.Add(a);
            }
            _clipped.Add(b);
        }
        Emit(series);
    }

    private void Emit(Plotted series) {
        if (_clipped.Count > 1) {
            _chart.Scene.StrokePolyline(CollectionsMarshal.AsSpan(_clipped), series.Color, series.Source.LineWidth, series.Source.Dashed);
            // The point of a thick line's corner would reach far past the plot.
            if (ThickReach(series) > 0)
                _chart.Scene.RoundLast();
            if (series.GroupPart >= 0)
                _chart.Scene.Line(series.GroupPart, [.. _clipped]);
        }
        _clipped.Clear();
    }

    private void Area(Plotted series) {
        _floors.Clear();
        _floorEnds.Clear();
        _floor = 0;
        if (series.From is not null)
            Runs(series, RunUse.Floor);
        Runs(series, RunUse.Area);
    }

    private void FillRun(Plotted series) {
        _clipped.Clear();
        _clipped.AddRange(_run);
        if (series.From is not null) {
            int start = _floor == 0 ? 0 : _floorEnds[_floor - 1];
            for (int i = _floorEnds[_floor++] - 1; i >= start; i--)
                _clipped.Add(_floors[i]);
        }
        else {
            Vector2 zero = PlaceAt(0, Baseline);
            _clipped.Add(_horizontal ? new(zero.X, _run[^1].Y) : new(_run[^1].X, zero.Y));
            _clipped.Add(_horizontal ? new(zero.X, _run[0].Y) : new(_run[0].X, zero.Y));
        }
        ClipPolygon();
        if (_clipped.Count > 2)
            _chart.Scene.FillPolygon(CollectionsMarshal.AsSpan(_clipped), _stacked ? series.Style.Fill : new RgbaColor(series.Color, _xyLook is not null ? (byte)80 : MarkStyle.ReadableAlpha(series.Color, _chart.Options.Theme, 80, 6)));
    }

    private void Brackets(Plotted series) {
        ReadOnlySpan<double> lower = series.Source.Lower.Span, upper = series.Source.Upper.Span;
        float cap = MathF.Min(_chart.Em(0.35f), (_horizontal ? _bottom - _top : _right - _left) / Math.Max(1, series.Count) / 3);
        Vector2 side = _horizontal ? new(0, cap) : new(cap, 0);
        for (int i = 0; i < series.Count; i++) {
            if (!double.IsFinite(series.Y[i]) || !(lower[i] <= upper[i]))
                continue;
            Vector2 low = Place(series.X[i], lower[i]), high = Place(series.X[i], upper[i]);
            if (!double.IsFinite(_y.Fraction(lower[i])) || !double.IsFinite(_y.Fraction(upper[i])) || !float.IsFinite(low.X + low.Y + high.X + high.Y))
                continue;
            Segment(low, high, series.Color, series.Source.LineWidth * 0.7f, false);
            Segment(low - side, low + side, series.Color, series.Source.LineWidth * 0.7f, false);
            Segment(high - side, high + side, series.Color, series.Source.LineWidth * 0.7f, false);
        }
    }

    /// <summary>A line of more values than this has no points on it.</summary>
    private const int MostMarked = 25;

    private void Markers(Plotted series) {
        ChartMarker marker = series.Source.Marker;
        if (marker == ChartMarker.None)
            return;
        bool needed = series.Kind is PlotKind.Scatter or PlotKind.Stem or PlotKind.ErrorBars;
        float length = _horizontal ? _bottom - _top : _right - _left;
        // A lone point between gaps has no line to be seen by.
        bool crowded = marker == ChartMarker.Automatic && !needed && (series.Count > MostMarked || series.Count * _chart.Em(0.7f) > length);
        if (series.Kind == PlotKind.Area && marker == ChartMarker.Automatic && _stacked)
            crowded = true;
        float radius = _chart.Em(series.Count > 1000 ? 0.12f : 0.22f);
        for (int i = 0; i < series.Count; i++) {
            if (crowded && !(Gap(i - 1) && Gap(i + 1)))
                continue;
            Vector2 at = Point(series, i);
            if (!float.IsFinite(at.X) || !Inside(at))
                continue;
            Dot(at, radius, marker == ChartMarker.Diamond, series.Color);
        }

        bool Gap(int i) {
            return (uint)i >= (uint)series.Count || !float.IsFinite(Point(series, i).X);
        }
    }

    private (Vector2 Min, Vector2 Max) BoxCorners(Plotted series) {
        double x = _x.Fraction(series.X[0]);
        Vector2 a = PlaceAt(x - _barHalf, Math.Clamp(_y.Fraction(series.Box.FirstQuartile), 0, 1)), b = PlaceAt(x + _barHalf, Math.Clamp(_y.Fraction(series.Box.ThirdQuartile), 0, 1));
        return (Vector2.Min(a, b), Vector2.Max(a, b));
    }

    private void Box(Plotted series) {
        BoxSummary box = series.Box;
        double x = _x.Fraction(series.X[0]);
        float width = series.Source.LineWidth * 0.8f;
        (Vector2 min, Vector2 max) = BoxCorners(series);
        Level(box.LowerWhisker, _barHalf / 2);
        Level(box.UpperWhisker, _barHalf / 2);
        Segment(PlaceAt(x, _y.Fraction(box.LowerWhisker)), PlaceAt(x, _y.Fraction(box.FirstQuartile)), series.Color, width, false);
        Segment(PlaceAt(x, _y.Fraction(box.ThirdQuartile)), PlaceAt(x, _y.Fraction(box.UpperWhisker)), series.Color, width, false);
        if (max.X > min.X && max.Y > min.Y) {
            _chart.Scene.FillRectangle(min, max, 0, series.Style.Fill);
            _chart.Scene.StrokeRectangle(min, max, 0, series.Color, width);
        }
        Level(box.Median, _barHalf);
        for (int i = 0; i < series.Count; i++) {
            double value = series.Y[i];
            if (value >= box.LowerWhisker && value <= box.UpperWhisker)
                continue;
            Vector2 at = PlaceAt(x, _y.Fraction(value));
            if (Inside(at))
                _chart.Scene.StrokeEllipse(at, new(_chart.Em(0.2f)), series.Color, width);
        }

        void Level(double value, double half) {
            Segment(PlaceAt(x - half, _y.Fraction(value)), PlaceAt(x + half, _y.Fraction(value)), series.Color, width * 1.4f, false);
        }
    }

    /// <summary>Thresholds and annotations, over the series.</summary>
    private void Notes() {
        int ink = (_chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb;
        for (int i = 0; i < _model.Thresholds.Count; i++) {
            ChartThreshold threshold = _model.Thresholds[i];
            double at = (threshold.OnX ? _x : _y).Fraction(threshold.Value);
            if (at is not (>= 0 and <= 1))
                continue;
            Vector2 a = threshold.OnX ? PlaceAt(at, 0) : PlaceAt(0, at), b = threshold.OnX ? PlaceAt(at, 1) : PlaceAt(1, at);
            _chart.Scene.StrokePolyline([a, b], threshold.Color ?? ink, 1.2f, true);
        }
        _captions.Clear();
        // The lines are drawn first, so no caption has one through its backing.
        for (int i = 0; i < _model.Thresholds.Count; i++) {
            ChartThreshold threshold = _model.Thresholds[i];
            if (!string.IsNullOrEmpty(threshold.Label) && (threshold.OnX ? _x : _y).Fraction(threshold.Value) is >= 0 and <= 1)
                ThresholdCaption(threshold, ink);
        }
        Buffer16<Vector2> placementBuffer = default;
        Span<Vector2> placements = placementBuffer[..16];
        for (int i = 0; i < _model.Annotations.Count; i++) {
            ChartAnnotation note = _model.Annotations[i];
            Vector2 at = Place(note.X, note.Y);
            if (!double.IsFinite(_x.Fraction(note.X)) || !double.IsFinite(_y.Fraction(note.Y)) || !Inside(at))
                continue;
            // A word longer than a line is broken: whole it would find no place, or be wider than the plot.
            PixelText text = _chart.WrapBounded(note.Text, _chart.Font, MathF.Min(_chart.Em(12), MathF.Max(1, _right - _left - 8)));
            float y = at.Y - text.Size.Y - 2 < _top ? at.Y + 2 : at.Y - text.Size.Y - 2, reach = text.Size.X / 2;
            // One wider than the plot is centred on it.
            float center = reach * 2 > _right - _left ? (_left + _right) / 2 : Math.Clamp(at.X, _left + reach, _right - reach);
            y += y > at.Y ? 2 : -2;
            placements[0] = new(center - reach, y);
            placements[1] = new(center - reach, at.Y + 4);
            placements[2] = new(at.X - text.Size.X - 4, at.Y - (text.Size.Y / 2));
            placements[3] = new(at.X + 4, at.Y - (text.Size.Y / 2));
            float after = Math.Clamp(at.X + 4, _left, MathF.Max(_left, _right - text.Size.X));
            float before = Math.Clamp(at.X - text.Size.X - 4, _left, MathF.Max(_left, _right - text.Size.X));
            placements[4] = new(after, at.Y - text.Size.Y - 4);
            placements[5] = new(before, at.Y - text.Size.Y - 4);
            placements[6] = new(after, at.Y + 4);
            placements[7] = new(before, at.Y + 4);
            int count = 8;
            if (BarSpan(at, out Vector2 barMin, out Vector2 barMax)) {
                // Beside the bars that share the point's place, then past their ends where those are near.
                float level = Math.Clamp(at.Y - (text.Size.Y / 2), _top, MathF.Max(_top, _bottom - text.Size.Y));
                placements[count++] = new(barMax.X + 4, level);
                placements[count++] = new(barMin.X - text.Size.X - 4, level);
                if (_horizontal) {
                    placements[count++] = new(at.X + 4, barMax.Y + 2);
                    placements[count++] = new(at.X + 4, barMin.Y - text.Size.Y - 2);
                }
                else {
                    float line = text.Size.Y + 4;
                    for (int row = 1; row <= 2; row++) {
                        if (at.Y - barMin.Y <= line * 4)
                            placements[count++] = new(center - reach, barMin.Y - (row * line));
                        if (barMax.Y - at.Y <= line * 4)
                            placements[count++] = new(center - reach, barMax.Y + 4 + ((row - 1) * line));
                    }
                }
            }
            bool placed = false, backed = false;
            // First a place clear of the bars, or whole in one; else one by the point on the edge of a bar.
            for (int pass = 0; pass < 2 && !placed; pass++) {
                foreach (Vector2 candidate in placements[..(pass == 0 ? count : 8)]) {
                    if (!PointCaptionFits(candidate, text.Size) || (pass == 0 && CaptionBar(candidate, candidate + text.Size, out bool whole) is not null && !whole))
                        continue;
                    center = candidate.X + reach;
                    y = candidate.Y;
                    placed = true;
                    break;
                }
            }
            for (int row = 2; !placed && row <= 16; row++) {
                float offset = row * (text.Size.Y + 4);
                if (at.Y - offset < _top && at.Y + offset + text.Size.Y > _bottom)
                    break;
                for (int side = 0; side < 2; side++) {
                    Vector2 candidate = new(center - reach, at.Y + (side == 0 ? -offset : offset));
                    if (!PointCaptionFits(candidate, text.Size))
                        continue;
                    y = candidate.Y;
                    placed = true;
                    break;
                }
            }
            // A host's note stands on a line rather than nowhere.
            if (_xyLook is null) {
                foreach (Vector2 candidate in placements[..(placed ? 0 : count)]) {
                    if (!PointCaptionFits(candidate, text.Size, lines: false))
                        continue;
                    (center, y, placed, backed) = (candidate.X + reach, candidate.Y, true, true);
                    break;
                }
            }

            if (!placed) {
                (OmittedNotes ??= []).Add(i);
                continue;
            }
            _captions.Add((new(center - reach, y), new(center + reach, y + text.Size.Y)));
            Vector2 corner = new(center - reach, y);
            Caption(text, corner, note.Color, ink, backed);
            if (_model.Parts is { } parts)
                _chart.Scene.Area(parts.Notes[i], new(center - reach, y), new(center + reach, y + text.Size.Y));
        }
    }

    /// <summary>Where captions stand, those of thresholds before those of points.</summary>
    private readonly List<(Vector2 Min, Vector2 Max)> _captions = [];

    /// <summary>Writes a caption, on the page's colour where no ink reads on all that is behind it.</summary>
    private void Caption(PixelText text, Vector2 corner, int? color, int ink, bool backed) {
        int captionInk = color ?? ink;
        int? fill = CaptionBar(corner, corner + text.Size, out bool within);
        if (backed || fill is not null) {
            if ((backed || !within) && _chart.Options.Theme is { } page)
                _chart.Fill(corner.X - 1, corner.Y, text.Size.X + 2, text.Size.Y, (page.XyChartBackground ?? page.Background).Rgb, radius: 2);
            else if (color is null && fill is { } bar)
                // In a Mermaid chart the theme's text colour stays from 3:1 on, the least the render checks take for text.
                captionInk = _chart.Options.Theme is null ? InkOn(bar, null) : PixelChart.ReadableOn(ink, bar, _xyLook is null ? 4.5 : 3);
        }
        _chart.Block(text, corner.X + (text.Size.X / 2), corner.Y, GeometryAnchor.Middle, captionInk);
    }

    /// <summary>Above or below a level line, from its end inward, or beside an upright one, from its top down.</summary>
    private void ThresholdCaption(ChartThreshold threshold, int ink) {
        double fraction = (threshold.OnX ? _x : _y).Fraction(threshold.Value);
        Vector2 line = threshold.OnX ? PlaceAt(fraction, 0) : PlaceAt(0, fraction);
        bool level = threshold.OnX == _horizontal;
        PixelText text = FitLabel(threshold.Label!, _chart.Font, MathF.Max(1, MathF.Min(_chart.Em(16), _right - _left - 8)), 1);
        Vector2 size = text.Size, step = level ? new(-MathF.Max(size.X / 2, 8), 0) : new(0, size.Y);
        // Clear of bars and lines, then of lines, then of other captions alone.
        for (int pass = 0; pass < 3; pass++) {
            for (int side = 0; side < 2; side++) {
                Vector2 corner = level ? new(_right - size.X - 4, side == 0 ? line.Y - size.Y - 1 : line.Y + 2) : new(side == 0 ? line.X + 4 : line.X - size.X - 4, _top);
                for (int i = 0; i < 64 && corner.X >= _left && corner.Y + size.Y <= _bottom; i++, corner += step) {
                    if (!PointCaptionFits(corner, size, lines: pass < 2) || (pass == 0 && CaptionBar(corner, corner + size, out _) is not null))
                        continue;
                    _captions.Add((corner, corner + size));
                    Caption(text, corner, threshold.Color, ink, pass == 2);
                    return;
                }
            }
        }
    }

    private bool PointCaptionFits(Vector2 min, Vector2 size, bool lines = true) {
        Vector2 max = min + size;
        if (min.X < _left || max.X > _right || min.Y < _top || max.Y > _bottom)
            return false;
        foreach ((Vector2 Min, Vector2 Max) occupied in _captions) {
            if (min.X < occupied.Max.X + 2 && max.X > occupied.Min.X - 2 &&
                min.Y < occupied.Max.Y + 2 && max.Y > occupied.Min.Y - 2) {
                return false;
            }
        }

        return !lines || !AnnotationMeetsLine(min, max);
    }

    /// <summary>What the bars at a point's place on the category axis cover together; false where there is none.</summary>
    private bool BarSpan(Vector2 at, out Vector2 min, out Vector2 max) {
        (min, max) = (new(float.PositiveInfinity), new(float.NegativeInfinity));
        float along = _horizontal ? at.Y : at.X;
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind is not (PlotKind.Bars or PlotKind.Waterfall or PlotKind.Histogram))
                continue;
            for (int i = 0; i < series.Count; i++) {
                (Vector2 Min, Vector2 Max) bar = Bar(series, i);
                if (along < (_horizontal ? bar.Min.Y : bar.Min.X) || along > (_horizontal ? bar.Max.Y : bar.Max.X))
                    continue;
                (min, max) = (Vector2.Min(min, bar.Min), Vector2.Max(max, bar.Max));
            }
        }
        return float.IsFinite(min.X);
    }

    /// <summary>The color of the topmost bar a point's caption stands on, and whether the caption is whole in it; null where it is on none.</summary>
    private int? CaptionBar(Vector2 min, Vector2 max, out bool whole) {
        whole = false;
        for (int s = _series.Length - 1; s >= 0; s--) {
            Plotted series = _series[s];
            if (!series.Shown || series.Kind is not (PlotKind.Bars or PlotKind.Waterfall or PlotKind.Histogram))
                continue;
            for (int i = 0; i < series.Count; i++) {
                (Vector2 Min, Vector2 Max) bar = Bar(series, i);
                if (min.X >= bar.Max.X || max.X <= bar.Min.X || min.Y >= bar.Max.Y || max.Y <= bar.Min.Y)
                    continue;
                whole = min.X >= bar.Min.X && max.X <= bar.Max.X && min.Y >= bar.Min.Y && max.Y <= bar.Max.Y;
                MarkStyle style = series.Kind == PlotKind.Waterfall ? WaterfallStyle(series, i) : series.Style;
                return style.Fill.IsOpaque ? style.Fill.Rgb : style.Ink;
            }
        }
        return null;
    }

    private bool AnnotationMeetsLine(Vector2 min, Vector2 max) {
        Vector2 gap = new(2);
        foreach (Plotted series in _series) {
            if (series.Shown && LineTouches(series, min - gap, max + gap))
                return true;
        }

        return ThresholdTouches(min, max);
    }

    /// <summary>Whether a threshold's line runs through a rectangle; its own caption stands a pixel from it.</summary>
    private bool ThresholdTouches(Vector2 min, Vector2 max) {
        for (int i = 0; i < _model.Thresholds.Count; i++) {
            ChartThreshold threshold = _model.Thresholds[i];
            double at = (threshold.OnX ? _x : _y).Fraction(threshold.Value);
            if (at is not (>= 0 and <= 1))
                continue;
            Vector2 line = threshold.OnX ? PlaceAt(at, 0) : PlaceAt(0, at);
            if (threshold.OnX == _horizontal ? line.Y > min.Y && line.Y < max.Y : line.X > min.X && line.X < max.X)
                return true;
        }
        return false;
    }

    /// <summary>Whether a series' line runs through a rectangle.</summary>
    private bool LineTouches(Plotted series, Vector2 min, Vector2 max) {
        if (series.Kind is PlotKind.Scatter or PlotKind.Stem or PlotKind.ErrorBars) {
            // Its points, and the bracket or stem through each.
            ReadOnlySpan<double> lower = series.Source.Lower.Span, upper = series.Source.Upper.Span;
            for (int i = 0; i < series.Count; i++) {
                Vector2 at = Point(series, i);
                if (Vector2.Clamp(at, min, max) == at)
                    return true;
                if (series.Kind == PlotKind.ErrorBars && LineTouchesValue(Place(series.X[i], lower[i]), Place(series.X[i], upper[i]), min, max))
                    return true;
                if (series.Kind == PlotKind.Stem && LineTouchesValue(PlaceAt(_x.Fraction(series.X[i]), Baseline), at, min, max))
                    return true;
            }
            return false;
        }
        if (series.Kind is not (PlotKind.Line or PlotKind.Area or PlotKind.Step))
            return false;
        for (int i = 1; i < series.Count; i++) {
            Vector2 a = Point(series, i - 1), b = Point(series, i);
            if (series.Kind == PlotKind.Step) {
                Vector2 turn = _horizontal ? new(a.X, b.Y) : new(b.X, a.Y);
                if (LineTouchesValue(a, turn, min, max))
                    return true;
                a = turn;
            }
            if (LineTouchesValue(a, b, min, max))
                return true;
        }
        return false;
    }

    /// <summary>The crosshair and the highlighted point.</summary>
    private void MarkPlot() {
        if (_right <= _left)
            return;
        if (_crosshair is { } crosshair && _x.Fraction(crosshair) is >= 0 and <= 1) {
            double at = _x.Fraction(crosshair);
            _marks.StrokeLine(PlaceAt(at, 0), PlaceAt(at, 1), new RgbaColor(PixelScene.Foreground, 150), 1);
        }
        if (_highlight is var (s, index) && (uint)s < (uint)_series.Length && _series[s] is { Shown: true } series && (uint)index < (uint)series.Count) {
            if (series.Kind is PlotKind.Bars or PlotKind.Histogram or PlotKind.Waterfall) {
                (Vector2 min, Vector2 max) = Bar(series, index);
                if (max.X > min.X && max.Y > min.Y)
                    _marks.StrokeRectangle(min, max, 0, PixelScene.Foreground, 1.6f);
            }
            else if (series.Kind == PlotKind.BoxPlot) {
                (Vector2 min, Vector2 max) = BoxCorners(series);
                _marks.StrokeRectangle(min, max, 0, PixelScene.Foreground, 2);
            }
            else if (Point(series, index) is var at && float.IsFinite(at.X) && Inside(at)) {
                _marks.StrokeEllipse(at, new(_chart.Em(0.4f)), PixelScene.Foreground, 1.6f);
            }
        }
    }

    // ----- clipping

    private void Segment(Vector2 a, Vector2 b, int color, float width, bool dashed) {
        if (float.IsFinite(a.X + a.Y + b.X + b.Y) && Clip(ref a, ref b))
            _chart.Scene.StrokePolyline([a, b], color, width, dashed);
    }

    /// <summary>The part of a segment in the plot (Liang and Barsky); false when none is.</summary>
    private bool Clip(ref Vector2 a, ref Vector2 b, float inset = 0) {
        Vector2 d = b - a;
        float from = 0, to = 1;
        if (!Edge(-d.X, a.X - _left - inset) || !Edge(d.X, _right - inset - a.X) || !Edge(-d.Y, a.Y - _top - inset) || !Edge(d.Y, _bottom - inset - a.Y))
            return false;
        (a, b) = (from > 0 ? a + (d * from) : a, to < 1 ? a + (d * to) : b);
        return true;

        bool Edge(float p, float q) {
            if (p == 0)
                return q >= -0.01f;
            float r = q / p;
            if (p < 0)
                from = MathF.Max(from, r);
            else
                to = MathF.Min(to, r);
            return from <= to;
        }
    }

    /// <summary>Cuts the polygon in <see cref="_clipped"/> to the plot (Sutherland and Hodgman).</summary>
    private void ClipPolygon() {
        for (int edge = 0; edge < 4 && _clipped.Count > 0; edge++) {
            _spare.Clear();
            Vector2 previous = _clipped[^1];
            foreach (Vector2 point in _clipped) {
                float a = Outside(previous, edge), b = Outside(point, edge);
                if ((a > 0) != (b > 0))
                    _spare.Add(Between.Lerp(previous, point, a / (a - b)));
                if (b <= 0)
                    _spare.Add(point);
                previous = point;
            }
            _clipped.Clear();
            _clipped.AddRange(_spare);
        }

        float Outside(Vector2 point, int edge) {
            return edge switch { 0 => _left - point.X, 1 => point.X - _right, 2 => _top - point.Y, _ => point.Y - _bottom };
        }
    }
}
