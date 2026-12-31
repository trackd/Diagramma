namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// Mermaid 13's checks on the strings diagram text gives config keys (packages/core/src/config/resolve.ts, after v12's
/// <c>sanitizeDirective</c>): a string with markup or a data URL is ignored, and a theme variable holds only letters, digits,
/// blanks and <c>"#%(),.;</c>.
/// </summary>
internal static class ConfigValues {
    private static readonly SearchValues<char> s_markup = SearchValues.Create("<>");
    private static readonly SearchValues<char> s_themeVariable =
        SearchValues.Create("0123456789 \"#%(),.;ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
    private static readonly SearchValues<char> s_declaration = SearchValues.Create(";:");

    /// <summary>True for a string Mermaid 13 ignores with <c>CONFIG_UNSAFE_VALUE</c>: it holds <c>&lt;</c>, <c>&gt;</c> or <c>url(data:</c>.</summary>
    internal static bool IsUnsafe(ReadOnlySpan<char> value) =>
        value.ContainsAny(s_markup) || value.Contains("url(data:", StringComparison.Ordinal);

    /// <summary>
    /// True for the string at <paramref name="path"/> when it is ignored as unsafe. Mermaid 13 ignores every string of diagram
    /// text that <see cref="IsUnsafe(ReadOnlySpan{char})"/> names, whatever its key. Diagramma keeps one: a
    /// <c>treemap.valueFormat</c> that is a valid d3-format specifier, where <c>&lt;</c> and <c>&gt;</c> are the alignment
    /// characters (<c>&gt;8</c>, <c>*&lt;10</c>) and the value is parsed, never written out (deliberate-differences.json).
    /// </summary>
    internal static bool IsUnsafe(List<string> path, ReadOnlySpan<char> value) =>
        IsUnsafe(value) && !(path.Count == 2 && path[0] == "treemap" && path[1] == "valueFormat"
            && !value.Contains("url(data:", StringComparison.Ordinal) && TreemapValueFormat.TryParse(value, out _));

    /// <summary>
    /// True for a theme variable Mermaid 13 drops with <c>THEME_VARIABLE_DROPPED</c>: outside the characters a theme variable
    /// may hold, and a CSS colour function (resolve.ts <c>sanitizeThemeVariables</c>, <c>isColorFunction</c>).
    /// </summary>
    internal static bool IsDroppedThemeVariable(ReadOnlySpan<char> value) =>
        !value.IsEmpty && value.ContainsAnyExcept(s_themeVariable) && IsColorFunction(value);

    /// <summary>
    /// True for a text's colour that paints nothing (<c>none</c>, <c>transparent</c>, an alpha of 0). Mermaid 13 then draws no text; a drawing
    /// without its words has lost its meaning, so the theme's own colour stays. A rule for every type's variables, by how Mermaid names them.
    /// </summary>
    internal static bool HidesText(string name, ReadOnlySpan<char> value) =>
        IsTextColor(name) && ThemeVariables.TryColorComponents(value, out _, out double alpha) && alpha == 0;

    private static bool IsTextColor(ReadOnlySpan<char> name) {
        if (name is "sequenceNumberColor" or "railroadRuleNameColor" or "treeViewDescriptionColor" or "zenumlCommentColor" or "jsonKeyColor" or "jsonStringColor"
            or "jsonNumberColor" or "jsonBooleanColor" or "jsonNullColor" or "jsonSummaryColor" or "jsonCollapsedColor") {
            return true;
        }

        if (!name.Contains("Text", StringComparison.Ordinal) && !name.Contains("Label", StringComparison.Ordinal) && !name.Contains("Title", StringComparison.Ordinal)
            && !name.StartsWith("text") && !name.StartsWith("label") && !name.StartsWith("title")) {
            return false;
        }

        return !name.Contains("Bkg", StringComparison.Ordinal) && !name.Contains("Background", StringComparison.Ordinal) && !name.Contains("Border", StringComparison.Ordinal);
    }

    /// <summary>
    /// A CSS colour function, or a comma-separated palette that holds one, with balanced parentheses, no <c>;</c> or <c>:</c>
    /// and nothing after a closing parenthesis but a comma.
    /// </summary>
    private static bool IsColorFunction(ReadOnlySpan<char> value) {
        if (value.ContainsAny(s_declaration) || !HasColorFunction(value))
            return false;
        int depth = 0;
        bool closed = false;
        foreach (char character in value) {
            if (character == '(') {
                if (closed)
                    return false;
                depth++;
            }
            else if (character == ')') {
                if (--depth < 0)
                    return false;
            }
            else if (depth == 0 && closed && character != ',' && character > ' ') {
                return false;
            }

            closed = depth == 0 && (character == ')' || (closed && character != ','));
        }
        return depth == 0;
    }

    // Mermaid's COLOR_FUNCTION: /(?:^|,)\s*(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color(?:-mix)?|light-dark)\(/i.
    private static bool HasColorFunction(ReadOnlySpan<char> value) {
        int start = 0;
        while (true) {
            ReadOnlySpan<char> item = TrimStartJs(value[start..]);
            int open = item.IndexOf('(');
            if (open > 0 && IsColorName(item[..open]))
                return true;
            int comma = value[start..].IndexOf(',');
            if (comma < 0)
                return false;
            start += comma + 1;
        }
    }

    private static bool IsColorName(ReadOnlySpan<char> name) {
        ReadOnlySpan<string> names = ["rgb", "rgba", "hsl", "hsla", "hwb", "lab", "lch", "oklab", "oklch", "color", "color-mix", "light-dark"];
        foreach (string candidate in names) {
            if (name.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static ReadOnlySpan<char> TrimStartJs(ReadOnlySpan<char> text) {
        int at = 0;
        while (at < text.Length && (char.IsWhiteSpace(text[at]) || text[at] == '\ufeff'))
            at++;
        return text[at..];
    }

    /// <summary><paramref name="value"/> as JavaScript's <c>JSON.stringify</c> writes a string.</summary>
    internal static string JsonString(ReadOnlySpan<char> value) {
        StringBuilder text = new StringBuilder(value.Length + 2).Append('"');
        for (int i = 0; i < value.Length; i++) {
            char character = value[i];
            bool paired = char.IsHighSurrogate(character) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]);
            switch (character) {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                case '\b':
                    text.Append("\\b");
                    break;
                case '\f':
                    text.Append("\\f");
                    break;
                default:
                    if (paired)
                        text.Append(character).Append(value[++i]);
                    else if (character < ' ' || char.IsSurrogate(character))
                        text.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
                    else
                        text.Append(character);
                    break;
            }
        }
        return text.Append('"').ToString();
    }
}
