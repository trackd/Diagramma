namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>A CSS size token; relative units stay typed until the host font is known.</summary>
internal readonly record struct ConfigurationFontSize(float Value, ConfigurationFontSize.Unit Units) {
    internal enum Unit : byte { Pixels, Em, Rem, Ex, Percent, Smaller }

    internal float Resolve(float basis) => Value * (Units switch {
        Unit.Em => basis,
        Unit.Rem => 16,
        Unit.Ex => basis / 2,
        Unit.Percent => basis / 100,
        Unit.Smaller => basis / 1.2f,
        _ => 1
    });

    internal static bool TryParse(ReadOnlySpan<char> text, out ConfigurationFontSize size) {
        ReadOnlySpan<char> value = text.Trim();
        size = default;
        if (value.IsEmpty)
            return false;
        if (Keyword(value, out size))
            return true;
        int end = 0;
        while (end < value.Length && (value[end] is >= '0' and <= '9' || value[end] == '.'))
            end++;
        if (end == 0 || value[end - 1] == '.' || !float.TryParse(value[..end], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number))
            return false;
        ReadOnlySpan<char> unit = value[end..];
        Unit units = Unit.Pixels;
        float factor = 1;
        if (unit.IsEmpty || unit.Equals("px", StringComparison.OrdinalIgnoreCase)) {
            size = new(number, Unit.Pixels);
            return float.IsFinite(number);
        }
        if (unit.Equals("em", StringComparison.OrdinalIgnoreCase))
            units = Unit.Em;
        else if (unit.Equals("rem", StringComparison.OrdinalIgnoreCase))
            units = Unit.Rem;
        else if (unit.Equals("ex", StringComparison.OrdinalIgnoreCase) || unit.Equals("ch", StringComparison.OrdinalIgnoreCase))
            units = Unit.Ex;
        else if (unit is "%")
            units = Unit.Percent;
        else if (unit.Equals("pt", StringComparison.OrdinalIgnoreCase))
            factor = 4f / 3;
        else if (unit.Equals("pc", StringComparison.OrdinalIgnoreCase))
            factor = 16;
        else if (unit.Equals("in", StringComparison.OrdinalIgnoreCase))
            factor = 96;
        else if (unit.Equals("cm", StringComparison.OrdinalIgnoreCase))
            factor = 96 / 2.54f;
        else if (unit.Equals("mm", StringComparison.OrdinalIgnoreCase))
            factor = 96 / 25.4f;
        else
            return false;
        size = new(number * factor, units);
        return float.IsFinite(size.Value);
    }

    private static bool Keyword(ReadOnlySpan<char> value, out ConfigurationFontSize size) {
        float pixels = value.Equals("xx-small", StringComparison.OrdinalIgnoreCase) ? 9
            : value.Equals("x-small", StringComparison.OrdinalIgnoreCase) ? 10
            : value.Equals("small", StringComparison.OrdinalIgnoreCase) ? 13
            : value.Equals("medium", StringComparison.OrdinalIgnoreCase) ? 16
            : value.Equals("large", StringComparison.OrdinalIgnoreCase) ? 18
            : value.Equals("x-large", StringComparison.OrdinalIgnoreCase) ? 24
            : value.Equals("xx-large", StringComparison.OrdinalIgnoreCase) ? 32 : 0;
        if (pixels > 0) {
            size = new(pixels, Unit.Pixels);
            return true;
        }
        size = value.Equals("smaller", StringComparison.OrdinalIgnoreCase) ? new(1, Unit.Smaller)
            : value.Equals("larger", StringComparison.OrdinalIgnoreCase) ? new(1.2f, Unit.Em) : default;
        return size.Value > 0;
    }
}
