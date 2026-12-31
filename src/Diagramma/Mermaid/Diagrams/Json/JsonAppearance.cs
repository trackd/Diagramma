namespace Diagramma.Mermaid.Diagrams.Json;

internal enum JsonPaint : byte {
    Border0, Header0 = 12, HeaderText = 24, Box, Separator, Key, String, Number, Boolean, Null, Summary, Swatch, Edge, Collapsed, Count,
}

/// <summary>Resolved authored paints, stored by role rather than per-node variable names or palette arrays.</summary>
internal sealed class JsonAppearance {
    [InlineArray((int)JsonPaint.Count)]
    private struct Paints { private int? _first; }
    private Paints _paints;
    private readonly ulong _explicit;
    private int _borders = 12, _headers = 12;
    internal LabelFont Font { get; }
    internal float Radius { get; }
    internal float StrokeWidth { get; }
    internal AgentflowShadow? Shadow { get; }

    internal JsonAppearance(MermaidDocument document, in LayoutSettings options, IReadOnlyDictionary<string, string> variables,
        IReadOnlyDictionary<string, SourceSpan> spans, string? family, SourceSpan familySpan) {
        Font = JsonTypography.Resolve(document, options, variables, spans, family, familySpan);
        ThemeTokens tokens = options.Theme?.Tokens ?? ThemeTokens.Classic;
        (Radius, StrokeWidth) = (tokens.Radius, tokens.StrokeWidth);
        int baseFill = JsonLayout.BodyFill(options.Theme);
        int background = baseFill;
        if (variables.TryGetValue("jsonBoxBkg", out string? body) && ThemeVariables.TryColor(body, background, out int bodyColor))
            background = bodyColor;
        foreach (KeyValuePair<string, string> variable in variables) {
            if (TryRole(variable.Key, out JsonPaint role)) {
                if (ThemeVariables.TryColor(variable.Value, role == JsonPaint.Box ? baseFill : background, out int color)) {
                    _paints[(int)role] = color;
                    _explicit |= 1UL << (int)role;
                }
                else {
                    Warn(document, spans[variable.Key]);
                }
            }
        }
        // An author's primaryTextColor is drawn as written; the theme's own gives way where it does not read.
        if (variables.TryGetValue("primaryTextColor", out string? ink) && ThemeVariables.TryColor(ink, background, out int ownInk)) {
            InkWritten = true;
            _paints[(int)JsonPaint.String] ??= ownInk;
            _paints[(int)JsonPaint.HeaderText] ??= ownInk;
        }
        // slot(borderColorArray, n, primaryBorderColor) and slot(bkgColorArray, n, clusterBkg) (theme/table.ts): the shared colours
        // stand in only where the theme carries no palette.
        if (options.Theme?.ReduxColorSlots != true && variables.TryGetValue("primaryBorderColor", out string? border) && ThemeVariables.TryColor(border, background, out int sharedBorder)) {
            for (int i = 0; i < 12; i++)
                _paints[i] ??= sharedBorder;
        }

        if (options.Theme is not { ReduxColorSlots: true, IsDark: not true } && variables.TryGetValue("clusterBkg", out string? header) && ThemeVariables.TryColor(header, background, out int sharedHeader)) {
            for (int i = 12; i < 24; i++)
                _paints[i] ??= sharedHeader;
        }

        Palette("borderColorArray", true, variables, spans, document, background, JsonLayout.PrimaryBorder(options.Theme));
        Palette("bkgColorArray", false, variables, spans, document, background, (options.Theme?.ClusterFill ?? 0xf9f9fb).Rgb);
        if (variables.TryGetValue("radius", out string? radius)) {
            if (Metric(radius, 0, 1000, out float value))
                Radius = value;
            else
                Warn(document, spans["radius"]);
        }
        if (variables.TryGetValue("strokeWidth", out string? width)) {
            if (Metric(width, 0, 64, out float value))
                StrokeWidth = value;
            else
                Warn(document, spans["strokeWidth"]);
        }
        if (variables.TryGetValue("dropShadow", out string? shadow) && shadow.Trim() != "none") {
            if (AgentflowShadow.TryRead(shadow, out AgentflowShadow parsed))
                Shadow = parsed;
            else
                Warn(document, spans["dropShadow"]);
        }
    }

    /// <summary>Whether the author wrote <c>primaryTextColor</c>, the ink of headers and strings.</summary>
    internal bool InkWritten { get; }
    internal int? Color(JsonPaint role) => _paints[(int)role];
    internal int? Border(int depth) => _paints[depth % _borders];
    internal int? Header(int depth) => _paints[12 + (depth % _headers)];
    internal static bool IsOption(string key) => TryRole(key, out _) || key is "borderColorArray" or "bkgColorArray" or "radius" or "strokeWidth" or "dropShadow" or "fontSize" or "fontFamily";

    private static bool TryRole(ReadOnlySpan<char> key, out JsonPaint role) {
        role = key switch {
            "jsonHeaderTextColor" => JsonPaint.HeaderText,
            "jsonBoxBkg" => JsonPaint.Box,
            "jsonRowSeparator" => JsonPaint.Separator,
            "jsonKeyColor" => JsonPaint.Key,
            "jsonStringColor" => JsonPaint.String,
            "jsonNumberColor" => JsonPaint.Number,
            "jsonBooleanColor" => JsonPaint.Boolean,
            "jsonNullColor" => JsonPaint.Null,
            "jsonSummaryColor" => JsonPaint.Summary,
            "jsonSwatchBorder" => JsonPaint.Swatch,
            "jsonEdgeColor" => JsonPaint.Edge,
            "jsonCollapsedColor" => JsonPaint.Collapsed,
            _ => JsonPaint.Count,
        };
        if (role != JsonPaint.Count)
            return true;
        bool border = key.StartsWith("jsonBorder", StringComparison.Ordinal), header = key.StartsWith("jsonHeaderBkg", StringComparison.Ordinal);
        ReadOnlySpan<char> suffix = border ? key[10..] : header ? key[13..] : [];
        if (suffix.Length is < 1 or > 2 || suffix.ContainsAnyExcept(MermaidText.Digits) ||
            !int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int slot) || slot >= 12) {
            return false;
        }

        role = (JsonPaint)((border ? 0 : 12) + slot);
        return true;
    }

    private void Palette(string key, bool border, IReadOnlyDictionary<string, string> variables, IReadOnlyDictionary<string, SourceSpan> spans,
        MermaidDocument document, int background, int fallback) {
        if (!variables.TryGetValue(key, out string? raw))
            return;
        ReadOnlySpan<char> text = raw.AsSpan().Trim();
        int trimOffset = raw.Length - raw.AsSpan().TrimStart().Length;
        if (text.StartsWith('-')) {
            Paints block = default;
            int blockCount = 0;
            foreach (Range range in raw.AsSpan().Split('\n')) {
                ReadOnlySpan<char> line = raw.AsSpan()[range].Trim();
                if (line.IsEmpty || line[0] == '#')
                    continue;
                if (line.Length < 2 || line[0] != '-' || !char.IsWhiteSpace(line[1])) {
                    Warn(document, spans[key]);
                    return;
                }
                ReadOnlySpan<char> token = line[1..].Trim();
                int start = range.Start.Value + raw.AsSpan()[range].IndexOf(token, StringComparison.Ordinal);
                if (token.Length > 1 && token[0] is '\'' or '"') {
                    char quote = token[0];
                    int close = 1;
                    while (close < token.Length && token[close] != quote) {
                        if (quote == '"' && token[close] == '\\')
                            close++;
                        close++;
                    }
                    if (close == token.Length) {
                        Warn(document, spans[key]);
                        return;
                    }
                    ReadOnlySpan<char> tail = token[(close + 1)..].TrimStart();
                    if (!tail.IsEmpty && tail[0] != '#') {
                        Warn(document, spans[key]);
                        return;
                    }
                    if (quote == '"' && token[..(close + 1)].Contains('\\')) {
                        string decoded = DataText.Decode(raw.AsMemory(start, close + 1), DataEncoding.YamlDouble);
                        token = decoded;
                    }
                    else {
                        token = token[1..close];
                    }
                }
                else {
                    int comment = token.IndexOf('#');
                    if (comment >= 0)
                        token = token[..comment].TrimEnd();
                }
                if (!ThemeVariables.TryColor(token, background, out int color)) {
                    Warn(document, spans[key]);
                    return;
                }
                if (blockCount < 12)
                    block[blockCount] = color;
                blockCount++;
            }
            ApplyPalette(block, blockCount, border, fallback);
            return;
        }
        if (text.Length < 2 || text[0] != '[' || text[^1] != ']') {
            Warn(document, spans[key]);
            return;
        }
        Paints parsed = default;
        int count = 0, at = 1;
        while (at < text.Length - 1) {
            while (at < text.Length - 1 && text[at] is ' ' or '\t' or '\r' or '\n')
                at++;
            if (at == text.Length - 1)
                break;
            int begin = at;
            char quote = text[at] is '\'' or '"' ? text[at++] : '\0';
            while (at < text.Length - 1 && (quote != '\0' ? text[at] != quote : text[at] != ',')) {
                if (quote == '"' && text[at] == '\\')
                    at++;
                at++;
            }
            if (quote != '\0' && at < text.Length - 1)
                at++;
            ReadOnlySpan<char> token = text[begin..at].Trim();
            string? decoded = null;
            if (quote != '\0') {
                if (token.Length < 2 || token[^1] != quote) {
                    Warn(document, spans[key]);
                    return;
                }
                if (token.Contains('\\') && quote == '"')
                    decoded = JsonText.Decode(raw.AsMemory(trimOffset + begin, token.Length));
                token = decoded is null ? token[1..^1] : decoded.AsSpan();
            }
            if (!ThemeVariables.TryColor(token, background, out int color)) {
                Warn(document, spans[key]);
                return;
            }
            if (count < 12)
                parsed[count] = color;
            count++;
            while (at < text.Length - 1 && text[at] is ' ' or '\t' or '\r' or '\n')
                at++;
            if (at < text.Length - 1 && text[at++] != ',') {
                Warn(document, spans[key]);
                return;
            }
        }
        ApplyPalette(parsed, count, border, fallback);
    }

    private void ApplyPalette(Paints parsed, int count, bool border, int fallback) {
        int slots = Math.Clamp(count, 1, 12), offset = border ? 0 : 12;
        if (count == 0)
            parsed[0] = fallback;
        for (int i = 0; i < slots; i++) {
            if ((_explicit & (1UL << (offset + i))) == 0)
                _paints[offset + i] = parsed[i] ?? _paints[offset + i];
        }

        if (border)
            _borders = slots;
        else
            _headers = slots;
    }

    internal static bool Metric(ReadOnlySpan<char> text, float minimum, float maximum, out float value) {
        text = text.Trim();
        if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            text = text[..^2];
        return float.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum;
    }

    internal static void Warn(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
    }
}
