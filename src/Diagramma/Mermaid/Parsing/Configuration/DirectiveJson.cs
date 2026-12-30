namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// Mermaid 13's acceptance rule for <c>%%{init: …}%%</c> arguments: every <c>'</c> is read as <c>"</c>, and the result must be
/// strict JSON (RFC 8259): no unquoted keys or values, comments, trailing commas, hex or leading-dot numbers, or text after the
/// value. Mermaid ignores a directive that fails, with an <c>INVALID_DIRECTIVE</c> warning, and uses the default configuration.
/// </summary>
internal static class DirectiveJson {
    // Deeper nesting is reported invalid rather than risking the stack; real configurations nest a few levels.
    private const int MaxDepth = 512;

    /// <summary>
    /// True when Mermaid 13 accepts <paramref name="text"/> without a warning: one JSON value with single quotes read as double
    /// quotes, or a single bare word such as <c>x</c> or <c>01</c>, which Mermaid does not read as JSON and which configures nothing.
    /// </summary>
    internal static bool IsAccepted(ReadOnlySpan<char> text) => IsWord(text) || IsValid(text);

    private static bool IsWord(ReadOnlySpan<char> text) {
        foreach (char c in text)
            if (!char.IsAsciiLetterOrDigit(c) && c != '_')
                return false;
        return !text.IsEmpty;
    }

    /// <summary>
    /// True when <paramref name="text"/> is one JSON value: with single quotes read as double quotes, or with <paramref name="apostrophes"/>
    /// false, strict JSON as <c>JSON.parse</c> reads it.
    /// </summary>
    internal static bool IsValid(ReadOnlySpan<char> text, bool apostrophes = true) {
        int position = 0;
        return Value(text, ref position, 0, apostrophes) && Skip(text, position) == text.Length;
    }

    private static bool Value(ReadOnlySpan<char> text, ref int position, int depth, bool apostrophes) {
        position = Skip(text, position);
        if (position >= text.Length)
            return false;
        switch (text[position]) {
            case '{':
                return depth < MaxDepth && Object(text, ref position, depth + 1, apostrophes);
            case '[':
                return depth < MaxDepth && Array(text, ref position, depth + 1, apostrophes);
            case '"' or '\'' when apostrophes || text[position] == '"':
                return String(text, ref position, apostrophes);
            case 't':
                return Literal(text, ref position, "true");
            case 'f':
                return Literal(text, ref position, "false");
            case 'n':
                return Literal(text, ref position, "null");
            default:
                return Number(text, ref position);
        }
    }

    private static bool Object(ReadOnlySpan<char> text, ref int position, int depth, bool apostrophes) {
        position = Skip(text, position + 1);
        if (position < text.Length && text[position] == '}') {
            position++;
            return true;
        }

        while (true) {
            if (position >= text.Length || !IsQuote(text[position], apostrophes) || !String(text, ref position, apostrophes))
                return false;
            position = Skip(text, position);
            if (position >= text.Length || text[position] != ':')
                return false;
            position++;
            if (!Value(text, ref position, depth, apostrophes))
                return false;
            position = Skip(text, position);
            if (position >= text.Length)
                return false;
            char next = text[position++];
            if (next == '}')
                return true;
            if (next != ',')
                return false;
            position = Skip(text, position);
        }
    }

    private static bool Array(ReadOnlySpan<char> text, ref int position, int depth, bool apostrophes) {
        position = Skip(text, position + 1);
        if (position < text.Length && text[position] == ']') {
            position++;
            return true;
        }

        while (true) {
            if (!Value(text, ref position, depth, apostrophes))
                return false;
            position = Skip(text, position);
            if (position >= text.Length)
                return false;
            char next = text[position++];
            if (next == ']')
                return true;
            if (next != ',')
                return false;
        }
    }

    private static bool String(ReadOnlySpan<char> text, ref int position, bool apostrophes) {
        // Either quote opens and closes, because Mermaid replaces every apostrophe before parsing.
        for (int i = position + 1; i < text.Length; i++) {
            char c = text[i];
            if (IsQuote(c, apostrophes)) {
                position = i + 1;
                return true;
            }
            if (c < ' ')
                return false;
            if (c != '\\')
                continue;
            if (++i >= text.Length)
                return false;
            switch (text[i]) {
                case '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't':
                    break;
                case '\'' when apostrophes:
                    break;
                case 'u':
                    if (i + 4 >= text.Length || !char.IsAsciiHexDigit(text[i + 1]) || !char.IsAsciiHexDigit(text[i + 2]) ||
                        !char.IsAsciiHexDigit(text[i + 3]) || !char.IsAsciiHexDigit(text[i + 4]))
                        return false;
                    i += 4;
                    break;
                default:
                    return false;
            }
        }

        return false;
    }

    private static bool Number(ReadOnlySpan<char> text, ref int position) {
        int i = position;
        if (i < text.Length && text[i] == '-')
            i++;
        if (i >= text.Length || !char.IsAsciiDigit(text[i]))
            return false;
        // A leading zero stands alone: "01" stops after "0" and then fails as trailing text.
        if (text[i++] != '0')
            i = Digits(text, i);
        if (i < text.Length && text[i] == '.') {
            int fraction = Digits(text, i + 1);
            if (fraction == i + 1)
                return false;
            i = fraction;
        }

        if (i < text.Length && text[i] is 'e' or 'E') {
            i++;
            if (i < text.Length && text[i] is '+' or '-')
                i++;
            int exponent = Digits(text, i);
            if (exponent == i)
                return false;
            i = exponent;
        }

        position = i;
        return true;
    }

    private static int Digits(ReadOnlySpan<char> text, int i) {
        while (i < text.Length && char.IsAsciiDigit(text[i]))
            i++;
        return i;
    }

    private static bool Literal(ReadOnlySpan<char> text, ref int position, string word) {
        if (!text[position..].StartsWith(word, StringComparison.Ordinal))
            return false;
        position += word.Length;
        return true;
    }

    private static bool IsQuote(char c, bool apostrophes) => c == '"' || (apostrophes && c == '\'');

    private static int Skip(ReadOnlySpan<char> text, int position) {
        while (position < text.Length && text[position] is ' ' or '\t' or '\n' or '\r')
            position++;
        return position;
    }
}
