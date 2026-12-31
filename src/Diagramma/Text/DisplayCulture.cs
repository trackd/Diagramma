namespace Diagramma.Text;

/// <summary>
/// The culture for text a reader sees: dates, times and numbers in labels, ticks, values and percentages. A host opts into one
/// with <see cref="PixelLayoutOptions.Culture"/> or the culture of a text call; without one, each output keeps its default, which
/// for Mermaid is what Mermaid 13 writes on every machine. Reading source, configuration and data, and writing SVG, ids and
/// metadata, never use it: those stay invariant.
/// </summary>
internal static class DisplayCulture {
    /// <summary>The culture a drawing whose default is invariant writes in: the host's, or else the invariant culture (for Mermaid, Mermaid 13's forms).</summary>
    internal static CultureInfo OrInvariant(CultureInfo? culture) => culture ?? CultureInfo.InvariantCulture;

    /// <summary>
    /// A number written with d3's en-US marks (<c>,</c> grouping, <c>.</c> decimal point) in <paramref name="culture"/>'s marks
    /// instead; unchanged, without allocating, when there is no culture.
    /// </summary>
    internal static string Marks(string invariant, CultureInfo? culture) {
        if (culture is null || invariant.AsSpan().IndexOfAny(s_marks) < 0)
            return invariant;
        NumberFormatInfo format = culture.NumberFormat;
        var builder = new StringBuilder(invariant.Length + 4);
        foreach (char value in invariant) {
            _ = value switch {
                '.' => builder.Append(format.NumberDecimalSeparator),
                ',' => builder.Append(format.NumberGroupSeparator),
                _ => builder.Append(value),
            };
        }

        return builder.ToString();
    }

    private static readonly SearchValues<char> s_marks = SearchValues.Create(".,");
}
