using Diagramma.Charts;
using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>
/// The radar chart as text, as Mermaid 13 writes it (diagram-radar's ascii.ts): a table with a row per axis and a column per
/// drawn curve, each cell the value as written and a bar of its share of the range (ten cells at the maximum, fewer when the
/// table would pass the asked width; a dot for a share too small for a cell).
/// </summary>
internal static partial class RadarLayout {
    /// <summary>The longest bar, at the maximum.</summary>
    private const int BarCells = 10;

    private static bool Table(MermaidDocument document, List<Axis> axes, List<Series> series, string title, double minimum, double max, int width, CultureInfo culture, out TextScene? scene) {
        scene = null;
        TextDrops.Accessibility(document);
        // Each value as text, and the widest of a curve's values.
        string[][] values = new string[series.Count][];
        int[] digits = new int[series.Count], header = new int[series.Count];
        for (int c = 0; c < series.Count; c++) {
            ReadOnlySpan<double> written = series[c].Values.Span;
            values[c] = new string[written.Length];
            for (int a = 0; a < written.Length; a++) {
                values[c][a] = Number(written[a], culture);
                digits[c] = Math.Max(digits[c], TerminalCells.Measure(values[c][a]));
            }
            header[c] = Widest(series[c].Name);
        }
        int axisWidth = 4;
        foreach (Axis axis in axes)
            axisWidth = Math.Max(axisWidth, Widest(axis.Label));
        // The longest common bar that fits the asked width beside the headers.
        int capacity = BarCells;
        for (; capacity > 1; capacity--) {
            int total = axisWidth;
            for (int c = 0; c < series.Count; c++)
                total += 2 + Math.Max(header[c], digits[c] + 1 + capacity);
            if (total <= width)
                break;
        }
        string ascii = Sketch(true).Write();
        return Sketch(false).Arrange(document, ascii, out scene);

        CellSketch Sketch(bool plain) {
            var sketch = new CellSketch(plain);
            int top = title.Length == 0 ? 0 : Rows(sketch, 0, 0, title);
            sketch.Text(0, top, "Axis");
            int x = axisWidth + 2, y = top + 1;
            Span<int> left = series.Count <= 64 ? stackalloc int[series.Count] : new int[series.Count];
            for (int c = 0; c < series.Count; c++) {
                left[c] = x;
                y = Math.Max(y, Rows(sketch, x, top, series[c].Name));
                x += Math.Max(header[c], digits[c] + 1 + capacity) + 2;
            }
            for (int a = 0; a < axes.Count; a++) {
                int next = Rows(sketch, 0, y, axes[a].Label);
                for (int c = 0; c < series.Count; c++) {
                    sketch.Text(left[c], y, values[c][a]);
                    double share = ChartView.RadarShare(series[c].Values.Span[a], minimum, max);
                    int count = (int)Math.Round(Math.Clamp(share, 0, 1) * capacity, MidpointRounding.AwayFromZero);
                    int at = left[c] + digits[c] + 1;
                    // Marks in the curve's colour: the cell rasters draw them, a terminal colours them.
                    TextColor color = TextColor.Of(ChartColors[c % ChartColors.Length]);
                    if (count == 0 && share > 0)
                        sketch.Mark(at, y, '.', color);
                    for (int i = 0; i < count; i++)
                        sketch.Mark(at + i, y, plain ? '#' : '█', color);
                }
                y = Math.Max(y + 1, next);
            }
            return sketch;
        }
    }

    /// <summary>Writes a label's lines from a cell down; the row after the last.</summary>
    private static int Rows(CellSketch sketch, int x, int y, string? label) {
        if (string.IsNullOrEmpty(label))
            return y;
        sketch.Text(x, y, label);
        return y + 1 + label.AsSpan().Count('\n');
    }

    /// <summary>The cells of a label's widest line.</summary>
    private static int Widest(string? label) {
        int widest = 0;
        if (label is null)
            return 0;
        foreach (Range line in label.AsSpan().Split('\n'))
            widest = Math.Max(widest, TerminalCells.Measure(label.AsSpan(line)));
        return widest;
    }

    /// <summary>
    /// A value as JavaScript's <c>String(number)</c> writes it (the shortest digits that read back the same; an exponent from
    /// 1e21 and below 1e-6), with the culture's decimal separator and minus sign when a host asks for one.
    /// </summary>
    internal static string Number(double value, CultureInfo culture) {
        if (double.IsNaN(value))
            return "NaN";
        if (value == 0)
            return "0";
        string sign = value < 0 ? culture.NumberFormat.NegativeSign : string.Empty;
        if (double.IsInfinity(value))
            return string.Concat(sign, "Infinity");
        // The shortest round-trip digits and the decimal exponent, from the exponent form.
        Span<char> mantissa = stackalloc char[24];
        string shortest = Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);
        int count = 0, point = 0, exponent = 0;
        bool fraction = false;
        for (int i = 0; i < shortest.Length; i++) {
            char c = shortest[i];
            if (c == '.') {
                (fraction, point) = (true, count);
            }
            else if (c == 'E') {
                exponent = int.Parse(shortest.AsSpan(i + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                break;
            }
            else if (count > 0 || c != '0') {
                mantissa[count++] = c;
            }
            else if (fraction) {
                point--; // a zero after the point, before the first digit
            }
        }
        // n: the place of the decimal point after the first digit run, as ECMAScript's Number::toString counts it.
        int n = (fraction ? point : count) + exponent;
        while (count > 1 && mantissa[count - 1] == '0' && count > n)
            count--;
        ReadOnlySpan<char> d = mantissa[..count];
        string separator = culture.NumberFormat.NumberDecimalSeparator;
        if (count <= n && n <= 21)
            return string.Concat(sign, d, new string('0', n - count));
        if (n is > 0 and <= 21)
            return string.Concat(sign, d[..n], separator, d[n..]);
        if (n is > -6 and <= 0)
            return string.Concat(string.Concat(sign, "0", separator), new string('0', -n), d);
        string power = string.Concat(n - 1 < 0 ? "e-" : "e+", Math.Abs(n - 1).ToString(CultureInfo.InvariantCulture));
        return count == 1 ? string.Concat(sign, d, power) : string.Concat(string.Concat(sign, d[..1], separator), d[1..], power);
    }
}
