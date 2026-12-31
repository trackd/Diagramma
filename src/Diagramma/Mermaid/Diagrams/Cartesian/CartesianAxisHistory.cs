namespace Diagramma.Mermaid.Diagrams.Cartesian;

internal static partial class CartesianLayout {
    private readonly record struct AxisSnapshot(string[]? Categories, double Minimum, double Maximum) {
        internal static AxisSnapshot Of(MermaidAxis axis) => new(axis.Categories, axis.Minimum ?? 1, axis.Maximum ?? 1);

        internal bool SameData(in AxisSnapshot other) => Categories is { } categories
            ? other.Categories is { } next && categories.AsSpan().SequenceEqual(next)
            : other.Categories is null && Minimum == other.Minimum && Maximum == other.Maximum;

        internal double[] PositionsOn(in AxisSnapshot final, int count) {
            double[] positions = new double[count];
            Span<char> canonical = stackalloc char[64];
            for (int i = 0; i < count; i++) {
                double numeric = Categories is null ? count == 1 ? Minimum : CartesianPlot.Lerp(Minimum, Maximum, i / (double)(count - 1)) : 0;
                if (final.Categories is { } categories) {
                    scoped ReadOnlySpan<char> name;
                    if (Categories is { } previous) {
                        name = previous[i];
                    }
                    else {
                        int written = JavaScriptNumber.Write(numeric, canonical);
                        name = canonical[..written];
                    }
                    int index = 0;
                    for (int candidate = 0; candidate < categories.Length; candidate++) {
                        if (name.SequenceEqual(categories[candidate])) {
                            index = candidate;
                            break;
                        }
                    }
                    positions[i] = index;
                }
                else {
                    positions[i] = Categories is null ? numeric
                        : TryCoordinate(Categories[i], out double value) ? value : final.Minimum;
                }
            }
            return positions;
        }
    }

    /// <summary>Rents source-time axis state only after a data-axis change follows a plot.</summary>
    private struct AxisHistory : IDisposable {
        private PooledBuffer<AxisSnapshot> _axes;
        internal readonly bool Active => _axes.Count != 0;
        internal readonly ReadOnlySpan<AxisSnapshot> Axes => _axes.Span;

        internal void Change(in AxisSnapshot before, in AxisSnapshot after, int plots) {
            if (Active || plots == 0 || before.SameData(after))
                return;
            for (int i = 0; i < plots; i++)
                _axes.Add(before);
        }

        internal void Plot(in AxisSnapshot axis) {
            if (Active)
                _axes.Add(axis);
        }

        internal readonly bool Differs(in AxisSnapshot final) {
            foreach (AxisSnapshot axis in _axes.Span) {
                if (!axis.SameData(final))
                    return true;
            }

            return false;
        }

        public void Dispose() => _axes.Release();
    }

    /// <summary>Finite JavaScript Number conversion for an earlier categorical coordinate.</summary>
    private static bool TryCoordinate(ReadOnlySpan<char> text, out double value) {
        while (!text.IsEmpty && CoordinateSpace(text[0]))
            text = text[1..];
        while (!text.IsEmpty && CoordinateSpace(text[^1]))
            text = text[..^1];
        value = 0;
        if (text.IsEmpty)
            return true;
        if (text.Length > 2 && text[0] == '0') {
            int radix = text[1] switch { 'x' or 'X' => 16, 'o' or 'O' => 8, 'b' or 'B' => 2, _ => 0 };
            if (radix != 0) {
                foreach (char digit in text[2..]) {
                    int number = digit is >= '0' and <= '9' ? digit - '0' : digit is >= 'a' and <= 'f' ? digit - 'a' + 10 : digit is >= 'A' and <= 'F' ? digit - 'A' + 10 : -1;
                    if (number < 0 || number >= radix)
                        return false;
                    value = (value * radix) + number;
                }
                return double.IsFinite(value);
            }
        }
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    private static bool CoordinateSpace(char value) => value == '\uFEFF' || (value != '\u0085' && char.IsWhiteSpace(value));
}
