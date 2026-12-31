namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Validated JSON string operations. Hashing and comparison decode units without allocating.</summary>
internal static class JsonText {
    internal static char Unit(ReadOnlySpan<char> source, ref int at) {
        char value = source[at++];
        if (value != '\\')
            return value;
        char escape = source[at++];
        if (escape != 'u')
            return escape switch { 'b' => '\b', 'f' => '\f', 'n' => '\n', 'r' => '\r', 't' => '\t', _ => escape };
        int code = 0;
        for (int i = 0; i < 4; i++)
            code = (code << 4) | Hex(source[at++]);
        return (char)code;
    }

    internal static int Hex(char c) => c is >= '0' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10 : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;

    internal static uint Hash(ReadOnlySpan<char> quoted) {
        uint hash = 2166136261;
        for (int at = 1; at < quoted.Length - 1;)
            hash = unchecked((hash ^ Unit(quoted, ref at)) * 16777619);
        return hash;
    }

    internal static bool Equal(ReadOnlySpan<char> left, ReadOnlySpan<char> right) {
        int a = 1, b = 1;
        while (a < left.Length - 1 && b < right.Length - 1) {
            if (Unit(left, ref a) != Unit(right, ref b))
                return false;
        }

        return a == left.Length - 1 && b == right.Length - 1;
    }

    internal static string Decode(ReadOnlyMemory<char> quoted) {
        int length = Length(quoted.Span);
        return string.Create(length, quoted, static (target, raw) => {
            int at = 1;
            for (int i = 0; i < target.Length; i++)
                target[i] = Unit(raw.Span, ref at);
        });
    }

    internal static int Length(ReadOnlySpan<char> quoted) {
        int length = 0;
        for (int at = 1; at < quoted.Length - 1; length++)
            _ = Unit(quoted, ref at);
        return length;
    }

    internal static string Quote(string text) {
        // Paths follow JSON.stringify spelling, including readable non-ASCII and escaped lone surrogates.
        StringBuilder result = new StringBuilder(text.Length + 2).Append('"');
        for (int i = 0; i < text.Length; i++) {
            char unit = text[i];
            if (unit is '"' or '\\') {
                result.Append('\\').Append(unit);
            }
            else if (unit < ' ' || char.IsSurrogate(unit)) {
                if (char.IsHighSurrogate(unit) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) {
                    result.Append(unit).Append(text[++i]);
                    continue;
                }
                result.Append(unit switch { '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", '\b' => "\\b", '\f' => "\\f", _ => "\\u" + ((int)unit).ToString("x4", CultureInfo.InvariantCulture) });
            }
            else {
                result.Append(unit);
            }
        }
        return result.Append('"').ToString();
    }
}
