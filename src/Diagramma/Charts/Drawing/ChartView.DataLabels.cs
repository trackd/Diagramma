using System.Numerics;

namespace Diagramma.Charts;

public sealed partial class ChartView {
    private const float ValueLabelGap = 4;

    private int BarValueLabels() {
        // Mermaid 13's sizing: each bar fits its own size (FittedValueSize); the labels share the smallest of them, leaving
        // out the stubs (under 8 px on a bar thick enough for 8 px) unless every bar is one, capped at the value axis font.
        // A bar whose own size is under the shared one puts its label outside.
        float cap = MathF.Max(1, MathF.Floor(_xyLook?.Typography?.Y.LabelFontSize ?? (_chart.Font.Size * (14f / 16))));
        float pooled = float.PositiveInfinity, stubs = float.PositiveInfinity;
        Buffer32<char> bufferStorage = default;
        Span<char> buffer = bufferStorage;
        foreach (Plotted series in _series) {
            if (!series.Shown || series.Kind != PlotKind.Bars)
                continue;
            for (int i = 0; i < series.Count; i++) {
                if (!ValueText(series.Y[i], buffer, out int length))
                    continue;
                float fitted = FittedValueSize(Bar(series, i), length, out float cross);
                if (fitted <= 0)
                    continue;
                if (fitted >= MinimumValueSize || cross < MinimumValueSize)
                    pooled = MathF.Min(pooled, fitted);
                else
                    stubs = MathF.Min(stubs, fitted);
            }
        }
        float size = MathF.Min(cap, float.IsFinite(pooled) ? pooled : stubs);
        if (!float.IsFinite(size))
            return 0;
        LabelFont font = _chart.Font with { Size = size };
        float height = font.LineHeight;
        int first = _chart.Labels.Count, printed = 0;
        for (int s = 0; s < _series.Length; s++) {
            Plotted series = _series[s];
            if (!series.Shown || series.Kind != PlotKind.Bars)
                continue;
            for (int i = 0; i < series.Count; i++) {
                (Vector2 Min, Vector2 Max) bar = Bar(series, i);
                if (!ValueText(series.Y[i], buffer, out int length))
                    continue;
                float fitted = FittedValueSize(bar, length, out _);
                if (fitted <= 0)
                    continue;
                bool outside = _model.ValueLabels == ValueLabels.Outside || fitted < size;
                ReadOnlySpan<char> text = buffer[..length];
                float width = font.Measure(text);
                Vector2 extent = new(width, height);
                bool forward = _y.Fraction(series.Y[i]) >= Baseline;
                for (int choice = 0; choice < 5; choice++) {
                    ValuePlacement placement = choice switch {
                        0 => outside ? ValuePlacement.OutsideTip : ValuePlacement.InsideTip,
                        1 => outside ? ValuePlacement.InsideTip : ValuePlacement.OutsideTip,
                        2 => ValuePlacement.Center,
                        3 => ValuePlacement.AfterSide,
                        _ => ValuePlacement.BeforeSide
                    };
                    bool inside = placement is ValuePlacement.InsideTip or ValuePlacement.Center;
                    Vector2 center = ValuePosition(bar, extent, forward, placement);
                    if (!ValueFits(center, extent, bar, inside, s, first))
                        continue;
                    DiagramTheme? theme = _chart.Options.Theme;
                    int color = inside ? theme?.XyChartDataLabel?.Rgb ?? InkOn(series.Color, theme)
                        : theme?.XyChartDataLabelOutside ?? (theme?.XyChartDataLabel ?? theme?.Text)?.Rgb ?? PixelScene.Foreground;
                    // Measurement and rejected placements use the stack buffer. Only
                    // a label retained in the scene needs an owned display string.
                    _chart.Put(series.Y[i] == 0 ? "0" : text.ToString(), font, center.X, center.Y, width, color,
                        anchor: GeometryAnchor.Middle, lineHeight: height);
                    printed++;
                    break;
                }
            }
        }
        return printed;
    }

    /// <summary>The values of a host's chart beside their bars and points, each where it stands clear; returns how many.</summary>
    private int SeriesValues(int firstLabel) {
        LabelFont font = _chart.Font with { Size = MathF.Max(1, MathF.Floor(_chart.Font.Size * 0.86f)) };
        float height = font.LineHeight, length = _horizontal ? _bottom - _top : _right - _left, away = _chart.Em(0.22f);
        int printed = 0, text = (_chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb;
        string format = _y.ValueFormat;
        Buffer128<char> bufferStorage = default;
        Span<char> buffer = bufferStorage;
        for (int s = 0; s < _series.Length; s++) {
            Plotted series = _series[s];
            bool bars = series.Kind is PlotKind.Bars or PlotKind.Waterfall or PlotKind.Histogram;
            // Values closer than half a letter would only be a few by chance.
            if (!series.Shown || IsBoxes)
                continue;
            bool crowded = series.Count * font.Size * 0.5f > length;
            for (int i = 0; i < series.Count; i++) {
                double value = series.Y[i];
                if (!double.IsFinite(value))
                    continue;
                Vector2 at = bars ? default : Point(series, i);
                // What the axes leave out has no place to be missed from.
                if (!float.IsFinite(at.X + at.Y) || (!bars && !Inside(at)))
                    continue;
                _valuesOmitted++;
                if (crowded || !PixelChart.Shown(value, format).TryFormat(buffer, out int written, format, DisplayCulture.OrInvariant(_chart.Options.Culture)))
                    continue;
                (Vector2 Min, Vector2 Max) bar = bars ? Bar(series, i) : (at - new Vector2(away), at + new Vector2(away));
                Vector2 extent = new(font.Measure(buffer[..written]), font.Size); // digits have nothing below their line
                bool forward = series.Kind == PlotKind.Waterfall ? value >= 0 : _y.Fraction(value) >= Baseline;
                RgbaColor fill = (series.Kind == PlotKind.Waterfall ? WaterfallStyle(series, i) : series.Style).Fill;
                for (int choice = 0; choice < (bars ? 3 : 6); choice++) {
                    // Bars on each other have their values inside; a point has its value on either side, never on it.
                    bool inside = bars && (choice == 2 || choice == 0 == _stacked);
                    ValuePlacement placement = choice == 2 ? ValuePlacement.Center : inside ? ValuePlacement.InsideTip : ValuePlacement.OutsideTip;
                    if (bars && _stacked && !inside)
                        continue;
                    Vector2 center;
                    if (bars) {
                        center = ValuePosition(bar, extent, forward, placement);
                        // The first and the last bar are at the plot's sides, and their values can be wider.
                        if (!inside && !_horizontal)
                            center.X = Math.Clamp(center.X, _left + (extent.X / 2), MathF.Max(_left + (extent.X / 2), _right - (extent.X / 2)));
                    }
                    else {
                        // Above and below, then both a little to the right and to the left; inside the plot's sides.
                        float aside = choice < 2 ? 0 : (choice < 4 ? 1 : -1) * ((extent.X / 2) + 2);
                        center = at + new Vector2(aside, (choice % 2 == 0 ? -1 : 1) * (away + 3 + (extent.Y / 2)));
                        center.X = Math.Clamp(center.X, _left + (extent.X / 2), MathF.Max(_left + (extent.X / 2), _right - (extent.X / 2)));
                    }
                    if (!ValueFits(center, extent, bar, inside, s, firstLabel, i))
                        continue;
                    _chart.Put(buffer[..written].ToString(), font, center.X, center.Y, extent.X,
                        inside ? _chart.TextOn(fill) : text, anchor: GeometryAnchor.Middle, lineHeight: height);
                    printed++;
                    _valuesOmitted--;
                    break;
                }
            }
        }
        return printed;
    }

    /// <summary>How many values of a host's chart with axes found no room.</summary>
    private int _valuesOmitted;

    private enum ValuePlacement : byte { InsideTip, OutsideTip, Center, AfterSide, BeforeSide }

    private bool ValueText(double value, Span<char> buffer, out int length) {
        length = 0;
        if (!double.IsFinite(value))
            return false;
        if (value == 0) {
            buffer[0] = '0';
            length = 1;
            return true;
        }
        return value.TryFormat(buffer, out length, "G", DisplayCulture.OrInvariant(_chart.Options.Culture));
    }

    /// <summary>
    /// Mermaid 13's <c>fittedLabels</c>: a horizontal bar starts at 0.7 of its thickness and a vertical one at the size whose
    /// text (0.7 em a character) spans its width, then steps down a pixel at a time until the text clears the bar's length
    /// by 10 px. <paramref name="cross"/> is the starting size; a result of 0 or less means the bar has no label.
    /// </summary>
    private float FittedValueSize((Vector2 Min, Vector2 Max) bar, int length, out float cross) {
        float width = bar.Max.X - bar.Min.X, height = bar.Max.Y - bar.Min.Y;
        cross = 0;
        if (!(width > 0 && height > 0))
            return 0;
        float chars = Math.Max(1, length) * ValueCharWidth;
        float start = _horizontal ? height * 0.7f : width / chars;
        float bound = _horizontal ? (width - ValueMargin) / chars : height - ValueMargin;
        cross = MathF.Floor(start);
        return MathF.Floor(start <= bound ? start : start - MathF.Ceiling(start - bound));
    }

    private const float ValueCharWidth = 0.7f, ValueMargin = 10, MinimumValueSize = 8;

    private Vector2 ValuePosition((Vector2 Min, Vector2 Max) bar, Vector2 size, bool forward, ValuePlacement placement) {
        Vector2 center = (bar.Min + bar.Max) / 2;
        if (placement == ValuePlacement.Center)
            return center;
        if (placement is ValuePlacement.AfterSide or ValuePlacement.BeforeSide) {
            bool after = placement == ValuePlacement.AfterSide;
            if (_horizontal) {
                center.X = forward ? bar.Max.X : bar.Min.X;
                center.Y = after ? bar.Max.Y + ValueLabelGap + (size.Y / 2) : bar.Min.Y - ValueLabelGap - (size.Y / 2);
            }
            else {
                center.Y = forward ? bar.Min.Y : bar.Max.Y;
                center.X = after ? bar.Max.X + ValueLabelGap + (size.X / 2) : bar.Min.X - ValueLabelGap - (size.X / 2);
            }
            return center;
        }
        bool outside = placement == ValuePlacement.OutsideTip;
        float sign = forward ? 1 : -1;
        if (_horizontal) {
            float tip = forward ? bar.Max.X : bar.Min.X;
            center.X = tip + (sign * (outside ? 1 : -1) * (ValueLabelGap + (size.X / 2)));
        }
        else {
            float tip = forward ? bar.Min.Y : bar.Max.Y;
            center.Y = tip - (sign * (outside ? 1 : -1) * (ValueLabelGap + (size.Y / 2)));
        }
        return center;
    }

    private bool ValueFits(Vector2 center, Vector2 size, (Vector2 Min, Vector2 Max) bar, bool inside, int series, int firstLabel, int index = -1) {
        Vector2 min = center - (size / 2), max = center + (size / 2);
        if (min.X < _left || min.Y < _top || max.X > _right || max.Y > _bottom)
            return false;
        if (inside && (min.X < bar.Min.X || min.Y < bar.Min.Y || max.X > bar.Max.X || max.Y > bar.Max.Y))
            return false;
        Vector2 gap = new(2);
        for (int i = firstLabel; i < _chart.Labels.Count; i++) {
            GeometryLabel label = _chart.Labels[i];
            if (Overlaps(min - gap, max + gap, new(label.Left, label.Y - (label.LineHeight / 2)), new(label.Left + label.Width, label.Y + (label.LineHeight / 2))))
                return false;
        }
        // Mermaid's bars of one place cover each other, the last on top; a host's (index >= 0) stand beside each other.
        for (int s = index >= 0 ? 0 : series + 1; s < _series.Length; s++) {
            Plotted later = _series[s];
            if (!later.Shown || later.Kind is not (PlotKind.Bars or PlotKind.Waterfall or PlotKind.Histogram))
                continue;
            for (int i = 0; i < later.Count; i++) {
                if (s == series && i == index)
                    continue;
                (Vector2 Min, Vector2 Max) other = Bar(later, i);
                if (other.Max.X > other.Min.X && other.Max.Y > other.Min.Y && Overlaps(min, max, other.Min, other.Max))
                    return false;
            }
        }
        foreach (Plotted line in _series) {
            if (line.Shown && LineTouches(line, min - gap, max + gap))
                return false;
        }

        if (ThresholdTouches(min, max))
            return false;
        return true;
    }

    private static bool Overlaps(Vector2 min, Vector2 max, Vector2 otherMin, Vector2 otherMax) =>
        min.X < otherMax.X && otherMin.X < max.X && min.Y < otherMax.Y && otherMin.Y < max.Y;

    private static bool LineTouchesValue(Vector2 a, Vector2 b, Vector2 min, Vector2 max) {
        if (!float.IsFinite(a.X) || !float.IsFinite(a.Y) || !float.IsFinite(b.X) || !float.IsFinite(b.Y))
            return false;
        Vector2 delta = b - a;
        float low = 0, high = 1;
        return Edge(-delta.X, a.X - min.X) && Edge(delta.X, max.X - a.X)
            && Edge(-delta.Y, a.Y - min.Y) && Edge(delta.Y, max.Y - a.Y);

        bool Edge(float direction, float distance) {
            if (direction == 0)
                return distance >= 0;
            float at = distance / direction;
            if (direction < 0) {
                if (at > high)
                    return false;
                low = MathF.Max(low, at);
            }
            else {
                if (at < low)
                    return false;
                high = MathF.Min(high, at);
            }
            return true;
        }
    }

    /// <summary>A value in its bar: Mermaid 13 writes it in the theme's text colour (diagram-xychart theme/table.ts), where that reads on the bar.</summary>
    private int InkOn(int fill, DiagramTheme? theme) =>
        _xyLook is not null && theme is not null ? PixelChart.ReadableOn(theme.Text.Rgb, fill) : PixelChart.ReadableContrast(fill);
}
