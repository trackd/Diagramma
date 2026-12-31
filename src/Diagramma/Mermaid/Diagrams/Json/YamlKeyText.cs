namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>JavaScript-compatible scalar property names, formatted into caller storage.</summary>
internal static class YamlKeyText {
    internal static double Number(ReadOnlySpan<char> raw) {
        bool negative = raw.Length > 0 && raw[0] == '-';
        ReadOnlySpan<char> digits = raw;
        if (!digits.IsEmpty && digits[0] is '+' or '-')
            digits = digits[1..];
        if (digits.Equals(".inf", StringComparison.OrdinalIgnoreCase))
            return negative ? double.NegativeInfinity : double.PositiveInfinity;
        if (digits.Equals(".nan", StringComparison.OrdinalIgnoreCase))
            return double.NaN;
        if (digits.Length > 2 && digits[0] == '0' && digits[1] is 'x' or 'o' or 'b') {
            int radix = digits[1] == 'x' ? 16 : digits[1] == 'o' ? 8 : 2;
            double value = 0;
            foreach (char digit in digits[2..])
                value = (value * radix) + JsonText.Hex(digit);
            return negative ? -value : value;
        }
        _ = double.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture, out double number);
        return number;
    }

    internal static int Write(ReadOnlySpan<char> raw, DataEncoding encoding, Span<char> target) {
        ReadOnlySpan<char> fixedText = encoding switch {
            DataEncoding.KeyNull => "null",
            DataEncoding.KeyTrue => "true",
            DataEncoding.KeyFalse => "false",
            _ => default,
        };
        if (!fixedText.IsEmpty) {
            fixedText.CopyTo(target);
            return fixedText.Length;
        }
        return JavaScriptNumber.Write(Number(raw), target);
    }
}
