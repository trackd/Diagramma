namespace Diagramma.Mermaid.Diagrams.Pie;

/// <summary>
/// Mermaid 13's pie shares (<c>pieSum</c>, D226): a value's share is <c>value / unit / sum</c> over every section, where
/// <c>unit</c> is 1 unless the plain sum overflows, then the largest value. Each share is written alone as
/// <c>toFixed(0)</c> of its percentage, ties up, so the written shares need not add up to 100 (3 and 5 write 38% and 63%).
/// </summary>
internal static class PieShares {
    /// <summary>The unit and the sum the shares are taken over; non-finite values count as 0.</summary>
    internal static (double Unit, double Sum) Total(ReadOnlySpan<double> values) {
        double sum = 0, largest = 0;
        foreach (double value in values) {
            if (!double.IsFinite(value))
                continue;
            sum += value;
            largest = Math.Max(largest, value);
        }
        if (double.IsFinite(sum))
            return (1, sum);
        double scaled = 0;
        foreach (double value in values) {
            if (double.IsFinite(value))
                scaled += value / largest;
        }
        return (largest, scaled);
    }

    /// <summary>A value's share as a part of 1, as Mermaid computes it; 0 when the sum is not positive.</summary>
    internal static double Share(double value, double unit, double sum) => sum > 0 && double.IsFinite(value) ? value / unit / sum : 0;

    /// <summary>Whether Mermaid draws a slice of this share: 1% or more (D223).</summary>
    internal static bool Drawn(double share) => share * 100 >= 1;

    /// <summary>Writes the share as Mermaid does, <c>toFixed(0)</c> of its percentage and <c>%</c>; ties round up.</summary>
    internal static int Format(double share, Span<char> destination) {
        // toFixed picks the larger integer on an exact tie; Math.Round's AwayFromZero is exact on the double, and shares are not negative.
        double percent = Math.Round(share * 100, MidpointRounding.AwayFromZero);
        percent.TryFormat(destination, out int written, "0", CultureInfo.InvariantCulture);
        destination[written++] = '%';
        return written;
    }
}
