using System.Text.Json;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Lenient JSON configuration: single quotes, bare words, trailing commas.</summary>
internal static partial class ThemeReader {
    // ----- JSON

    private static bool Json(ReadOnlySpan<char> text, Found found, bool yaml = false, Span<Setting> numbers = default, List<string>? path = null) {
        found.YamlValues = yaml;
        int at = 0;
        bool any = false;
        path?.Clear();
        Value(text, ref at, path ?? [], found, ref any, yaml: yaml, numbers: numbers);
        return any;
    }

    /// <summary>One value. False when the text cannot be read on from here.</summary>
    private static bool Value(ReadOnlySpan<char> text, ref int at, List<string> path, Found found, ref bool any, int baseOffset = 0, bool ignored = false, bool yaml = false, Span<Setting> numbers = default) {
        Space(text, ref at);
        if (at >= text.Length || path.Count > MaxDepth)
            return false;
        if (text[at] is '{' or '[') {
            int begin = at;
            if (!ignored)
                found.Opened(path, text[at] == '[');
            if (!ignored && text[at] == '{')
                found.TreeViewMapObject(path);
            if (!ignored && Found.IsTreeViewIconMap(path) && (path.Count == 3 || text[at] == '['))
                found.Take(path, text.Slice(begin, 1), false, new SourceSpan(found.Span.Start + baseOffset + begin, 1));
            if (!ignored && text[at] == '[' && path.Count == 1 && path[0] is "c4beta" or "c4")
                found.Take(path, text.Slice(begin, 1), false, new SourceSpan(found.Span.Start + baseOffset + begin, 1), numbers);
            if (!ignored && Found.IsScalarOption(path))
                found.Take(path, text.Slice(begin, 1), valueSpan: new SourceSpan(found.Span.Start + baseOffset + begin, 1), numbers: numbers);
            if (!ignored && (Found.IsFlowchartSize(path) || Found.IsFlowchartUseMaxWidth(path) || Found.IsSequenceSize(path) || Found.IsSequenceUseMaxWidth(path) || Found.IsWrap(path) || Found.IsMirrorActors(path) || Found.IsShowNumbers(path) || Found.IsSankeySize(path) || Found.IsSankeyLabel(path) || Found.IsCartesianDimension(path) || Found.IsCartesianOrientation(path) || Found.IsSvgWidth(path) || Found.IsKanbanTicketUrl(path)))
                found.Take(path, string.Empty, false, new SourceSpan(found.Span.Start + baseOffset + begin, 1), numbers);
            else if (!ignored && (Found.IsLineHops(path) || Found.IsCurve(path) || Found.IsWrap(path) || Found.IsMirrorActors(path) || Found.IsShowNumbers(path) || Found.IsSequenceSize(path) || Found.IsSankeyLinkColor(path) || Found.IsSankeySize(path) || Found.IsSankeyLabel(path) || Found.IsPieOption(path) || Found.IsCartesianDimension(path) || Found.IsCartesianOrientation(path) || Found.IsSvgWidth(path)))
                found.Take(path, string.Empty, false);
            bool list = text[at++] == '[';
            int item = 0;
            while (true) {
                Space(text, ref at);
                if (at >= text.Length)
                    return false;
                if (text[at] is '}' or ']') {
                    at++;
                    if (!ignored && found.StateDiagram && Found.IsCurve(path))
                        found.Take(path, string.Empty, false, new SourceSpan(found.Span.Start + baseOffset + begin, at - begin));
                    if (!ignored && Found.IsScalarOption(path))
                        found.Take(path, text[begin..at], valueSpan: new SourceSpan(found.Span.Start + baseOffset + begin, at - begin), numbers: numbers);
                    if (!ignored && (Found.IsFlowchartSize(path) || Found.IsFlowchartUseMaxWidth(path) || Found.IsSequenceSize(path) || Found.IsSequenceUseMaxWidth(path) || Found.IsWrap(path) || Found.IsMirrorActors(path) || Found.IsShowNumbers(path) || Found.IsSankeySize(path) || Found.IsSankeyLabel(path) || Found.IsCartesianDimension(path) || Found.IsCartesianOrientation(path) || Found.IsSvgWidth(path) || Found.IsKanbanTicketUrl(path))) {
                        found.Take(path, string.Empty, false, new SourceSpan(found.Span.Start + baseOffset + begin, at - begin), numbers);
                    }
                    // A list is read whole by its key, as a YAML one is; one where a single value belongs is kept to be named in a warning.
                    else if (!ignored && (list ? Found.IsXYPalette(path) || (path.Count is 1 or 2 && !GridConfig.Owns(path) && !Found.IsTreeViewIconMap(path) && !Found.IsScalarOption(path) && !(path.Count == 1 && path[0] is "c4beta" or "c4") && !(found.StateDiagram && Found.IsCurve(path)))
                        : found.JsonDiagram && path.Count == 2 && path[0] == "themeVariables" && found.Profile.ThemeOption!(path[1]))) {
                        any |= found.Take(path, text[begin..at], valueSpan: new SourceSpan(found.Span.Start + baseOffset + begin, at - begin), numbers: numbers);
                    }

                    return true;
                }
                if (text[at] == ',') {
                    at++;
                    continue;
                }
                string key = string.Empty;
                bool invalidKey = false;
                Range keyRange = default;
                if (!list) {
                    int keyStart = at;
                    if (!Scalar(text, ref at, true, out keyRange, yaml)) {
                        if (text[keyStart] is '"' or '\'')
                            found.InvalidScalar(new(found.Span.Start + baseOffset + keyStart, text.Length - keyStart));
                        return false;
                    }
                    if (text[keyStart] is '"' or '\'') {
                        if (PlainQuoted(text[keyStart..at], yaml)) {
                            key = CanonicalKey(text[keyRange]);
                        }
                        else if (!Quoted(text[keyStart..at], yaml, out key)) {
                            found.InvalidScalar(new(found.Span.Start + baseOffset + keyStart, at - keyStart));
                            invalidKey = true;
                        }
                    }
                    else {
                        key = CanonicalKey(text[keyRange]);
                    }

                    Space(text, ref at);
                    if (at >= text.Length || text[at] != ':')
                        return false;
                    at++;
                }
                // An init directive's `config` belongs to the diagram's own section.
                if (path.Count == 0 && found.InitSection is { } section && key == "config")
                    key = section;
                path.Add(key);
                if (list)
                    found.Keys?.Item(path.Count - 1, item++);
                if (found.Keys is not null && !list && !ignored && !invalidKey)
                    found.Keys.Key(path, new SourceSpan(found.Span.Start + baseOffset + keyRange.Start.Value, keyRange.End.Value - keyRange.Start.Value), JsonValueKind(text, at, yaml));
                if (!Value(text, ref at, path, found, ref any, baseOffset, ignored || invalidKey, yaml, numbers))
                    return false;
                path.RemoveAt(path.Count - 1);
            }
        }
        int start = at;
        bool quoted = text[at] is '"' or '\'';
        if (!Scalar(text, ref at, false, out Range valueRange, yaml)) {
            if (quoted)
                found.InvalidScalar(new(found.Span.Start + baseOffset + start, text.Length - start));
            return false;
        }
        ReadOnlySpan<char> value = text[valueRange];
        int length = quoted ? at - start : text[start..at].TrimEnd().Length;
        var valueSpan = new SourceSpan(found.Span.Start + baseOffset + start, length);
        if (quoted) {
            if (PlainQuoted(text[start..at], yaml)) {
                if (!ignored)
                    any |= found.TakeScalar(path, value, true, valueSpan, numbers);
                return true;
            }
            if (!Quoted(text[start..at], yaml, out string decoded)) {
                found.InvalidScalar(valueSpan);
                return true;
            }
            if (!ignored)
                any |= found.TakeScalar(path, decoded.AsSpan(), true, valueSpan, numbers, decoded);
        }
        else if (!ignored) {
            any |= found.TakeScalar(path, value, IsString(value), valueSpan, numbers);
        }

        return true;
    }

    /// <summary>What the value after a key's colon at <paramref name="at"/> is, for the key checks: <c>null</c> (or YAML's <c>~</c>) or anything else.</summary>
    private static ConfigValueKind JsonValueKind(ReadOnlySpan<char> text, int at, bool yaml) {
        ReadOnlySpan<char> rest = text[at..].TrimStart();
        int end = rest.IndexOfAny(',', '}', ']');
        ReadOnlySpan<char> scalar = (end < 0 ? rest : rest[..end]).TrimEnd();
        return scalar is "null" || (yaml && scalar is "~" or "Null" or "NULL" or "") ? ConfigValueKind.Null : ConfigValueKind.Value;
    }

    internal static bool Scalar(ReadOnlySpan<char> text, ref int at, bool key, out Range value, bool yaml = false) {
        value = default;
        int start = at;
        if (text[at] is '"' or '\'') {
            char quote = text[at++];
            int contentStart = at;
            while (at < text.Length) {
                if (text[at] == quote) {
                    if (yaml && quote == '\'' && at + 1 < text.Length && text[at + 1] == quote) {
                        at += 2;
                        continue;
                    }
                    value = new Range(contentStart, at);
                    at++;
                    return true;
                }
                if (text[at] == '\\' && !(yaml && quote == '\''))
                    at++;
                at++;
            }
            return false;
        }
        // Bare: a key to its colon, a value to the comma outside any parentheses.
        for (int depth = 0; at < text.Length && text[at] is not ('}' or ']' or '{' or '[' or '\n'); at++) {
            depth += text[at] == '(' ? 1 : text[at] == ')' ? -1 : 0;
            if (text[at] == (key ? ':' : ',') && depth <= 0)
                break;
        }
        ReadOnlySpan<char> candidate = text[start..at];
        ReadOnlySpan<char> trimmedStart = candidate.TrimStart();
        int trimmedOffset = candidate.Length - trimmedStart.Length;
        ReadOnlySpan<char> trimmed = trimmedStart.TrimEnd();
        value = new Range(start + trimmedOffset, start + trimmedOffset + trimmed.Length);
        return !trimmed.IsEmpty;
    }

    internal static bool PlainQuoted(ReadOnlySpan<char> token, bool yaml) {
        ReadOnlySpan<char> inside = token[1..^1];
        return !inside.ContainsAny(s_notPlain) && !(yaml && token[0] == '\'' && inside.Contains('\''));
    }

    // A backslash or a C0 control. Not IndexOfAnyInRange('\0', '\u001f'): on .NET 10 x64 without AVX-512 that
    // allocates 96 bytes a call for char, and plain quoted keys and values are read on every parse.
    private static readonly SearchValues<char> s_notPlain = SearchValues.Create(
        "\\\0\u0001\u0002\u0003\u0004\u0005\u0006\a\b\t\n\v\f\r\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");

    // A C0 control other than tab, which a YAML double-quoted scalar may not hold.
    private static readonly SearchValues<char> s_yamlControls = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\a\b\n\v\f\r\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");

    internal static bool Quoted(ReadOnlySpan<char> token, bool yaml, out string value) {
        value = string.Empty;
        ReadOnlySpan<char> inside = token[1..^1];
        if (yaml && token[0] == '\'') {
            value = inside.ToString().Replace("''", "'", StringComparison.Ordinal);
            return true;
        }
        if (yaml) {
            // Mermaid's YAML reader: YAML's escapes (a superset of JSON's), and any character but a C0 control other than tab.
            if (inside.ContainsAny(s_yamlControls) || !YamlQuoted.TryRead(inside, '"', out string? decoded))
                return false;
            value = decoded ?? inside.ToString();
            return true;
        }
        if (!inside.ContainsAny(s_notPlain)) {
            value = inside.ToString();
            return true;
        }
        string json;
        if (token[0] == '"') {
            json = token.ToString();
        }
        else {
            // Legacy single-quoted directives use the same escapes, plus an escaped apostrophe.
            StringBuilder builder = new StringBuilder(inside.Length + 2).Append('"');
            for (int i = 0; i < inside.Length; i++) {
                char character = inside[i];
                if (character == '\\' && i + 1 < inside.Length) {
                    char next = inside[++i];
                    if (next != '\'')
                        builder.Append('\\');
                    builder.Append(next);
                }
                else {
                    if (character == '"')
                        builder.Append('\\');
                    builder.Append(character);
                }
            }
            json = builder.Append('"').ToString();
        }
        try {
            using var parsed = JsonDocument.Parse(json);
            value = parsed.RootElement.GetString()!;
            return true;
        }
        catch (JsonException) {
            return false;
        }
        catch (InvalidOperationException) {
            // JsonDocument accepts lone surrogate escapes, but cannot decode them as UTF-16 strings.
            return false;
        }
    }

    internal static void Space(ReadOnlySpan<char> text, ref int at) {
        while (at < text.Length && char.IsWhiteSpace(text[at]))
            at++;
    }

    internal static bool IsString(ReadOnlySpan<char> value) => value is not ("true" or "false" or "null")
        && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
}
