namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>JavaScript-compatible number spelling into caller storage.</summary>
internal static class JavaScriptNumber {
    internal static int Write(double value, Span<char> target) {
        if (value == 0) {
            target[0] = '0';
            return 1;
        }
        Buffer32<char> formattedBuffer = default;
        Span<char> formatted = formattedBuffer[..32];
        _ = value.TryFormat(formatted, out int length, "R", CultureInfo.InvariantCulture);
        ReadOnlySpan<char> text = formatted[..length];
        int exponentAt = text.IndexOf('E');
        if (exponentAt < 0) {
            text.CopyTo(target);
            return text.Length;
        }
        int exponent = int.Parse(text[(exponentAt + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        if (exponent is >= -6 and < 21) {
            int count = 0, start = text[0] == '-' ? 1 : 0;
            if (start != 0)
                target[count++] = '-';
            int decimalAt = exponent + 1;
            if (decimalAt <= 0) {
                target[count++] = '0';
                target[count++] = '.';
                for (int i = decimalAt; i < 0; i++)
                    target[count++] = '0';
            }
            int digits = 0;
            for (int i = start; i < exponentAt; i++) {
                if (text[i] == '.')
                    continue;
                if (digits > 0 && digits == decimalAt)
                    target[count++] = '.';
                target[count++] = text[i];
                digits++;
            }
            while (digits++ < decimalAt)
                target[count++] = '0';
            return count;
        }
        text[..exponentAt].CopyTo(target);
        int at = exponentAt;
        target[at++] = 'e';
        if (exponent >= 0)
            target[at++] = '+';
        _ = exponent.TryFormat(target[at..], out int written, provider: CultureInfo.InvariantCulture);
        return at + written;
    }
}
