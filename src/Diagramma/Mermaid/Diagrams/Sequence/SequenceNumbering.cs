namespace Diagramma.Mermaid.Diagrams.Sequence;

internal static class SequenceNumbering {
    internal static bool TryRead(ReadOnlySpan<char> source, out double value) {
        value = 0;
        return !source.IsEmpty && (char.IsAsciiDigit(source[0]) || source[0] == '.') && char.IsAsciiDigit(source[^1])
            && double.TryParse(source, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    internal static double Advance(double value, double step) => Math.Round((value + step) * 100, MidpointRounding.AwayFromZero) / 100;

    internal static int? Integer(double value) => value >= 0 && value <= int.MaxValue && value == Math.Truncate(value) ? (int)value : null;
}
