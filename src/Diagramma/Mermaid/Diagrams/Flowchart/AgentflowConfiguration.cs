using System.Linq;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Agentflow settings: typography, palettes, shadow and layout.</summary>
internal static class AgentflowConfiguration {
    internal static AgentflowSettings Agentflow(MermaidDocument document, in LayoutSettings options) {
        Found found = Read(document);
        bool named = options.ReadsSourceTheme && found.Theme is "neo" or "neo-dark";
        // A host's neo theme brings its gradient with it.
        bool neo = named || options.Theme?.Tokens.Family == ThemeFamily.Neo;
        (RgbaColor From, RgbaColor To)? gradient = !named && options.Theme?.Gradient is { } own ? (own.From, own.To) : null;
        (LabelFont Font, LabelFont Labels) typography = AgentflowTypography.Resolve(document, options,
            options.ResolvedThemeVariables ?? found.Variables, found.VariableSpans,
            options.ThemeValueResolver is null ? found.FontFamily : options.ResolvedFontFamily, found.FontFamilySpan);
        float node = Length("nodeSpacing", 50), rank = Length("rankSpacing", 50);
        float margin = Length("diagramPadding", 8), wrap = Length("wrappingWidth", 120), minimum = Length("minNodeWidth", 120);
        float titleMargin = 25;
        if (document.TryGetFrontMatter(out FrontMatter matter) && !matter.DecodedTitle.Trim().IsEmpty)
            titleMargin = Length("titleTopMargin", 25);
        float padding = 15;
        if (found.FlowchartSizes.TryGetValue("padding", out (string Value, SourceSpan Span, bool IsString) pad))
            padding = ReadLength(pad, 15);
        bool useMaxWidth = true;
        if (found.AgentflowOptions.TryGetValue("useMaxWidth", out (string Value, SourceSpan Span, bool IsString) width)) {
            if (!width.IsString && width.Value is "true" or "false")
                useMaxWidth = width.Value == "true";
            else if (width.IsString || width.Value != "null") // null is an unset key, without a warning
                document.Report(DiagnosticSeverity.Warning, width.Span, DiagnosticCode.AgentflowConfigInvalid);
        }
        int? stroke = null;
        float? strokeWidth = null, radius = null;
        bool suppressShadow = false;
        AgentflowShadow? literalShadow = null;
        int[] borders = [], fills = [];
        if (options.Theme?.ReduxColorSlots == true) {
            borders = Enumerable.Range(0, 12).Select(index => DiagramTheme.ReduxNodeStyle(index).Stroke.Rgb).ToArray();
            if (options.Theme.IsDark != true)
                fills = Enumerable.Range(0, 12).Select(index => DiagramTheme.ReduxNodeStyle(index).Fill.Rgb).ToArray();
        }
        if (options.ReadsSourceTheme) {
            IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
            strokeWidth = Metric("strokeWidth");
            radius = Metric("radius");
            if (variables.TryGetValue("dropShadow", out string? shadow)) {
                suppressShadow = shadow.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);
                if (!suppressShadow && AgentflowShadow.TryRead(shadow.AsSpan(), out AgentflowShadow parsedShadow))
                    literalShadow = parsedShadow;
                else if (!suppressShadow)
                    ShadowWarning(found.VariableSpans["dropShadow"]);
            }
            if (named && (!variables.TryGetValue("useGradient", out string? enabled) || enabled != "false")) {
                RgbaColor from = GradientColor("gradientStart", 0x0042eb);
                RgbaColor to = GradientColor("gradientStop", 0xeb0042);
                gradient = (from, to);
            }
            int paletteBackground = (options.Theme?.Background ?? 0xffffff).Rgb;
            borders = Palette("borderColorArray", borders);
            fills = Palette("bkgColorArray", fills);
            string key = variables.ContainsKey("flowContainerStroke") ? "flowContainerStroke" : "secondaryBorderColor";
            if (variables.TryGetValue(key, out string? color)) {
                if (CssColor.TryRead(color, out RgbaColor ink))
                    stroke = ThemeVariables.Mix(ink.Rgb, (options.Theme?.Background ?? 0xffffff).Rgb, ink.Alpha / 255.0);
                else
                    document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
            }

            int[] Palette(string key, int[] fallback) {
                if (!variables.TryGetValue(key, out string? text))
                    return fallback;
                if (TryAgentflowPalette(text, paletteBackground, out int[] palette))
                    return palette;
                foreach (Diagnostic diagnostic in document.Diagnostics) {
                    if (diagnostic.Code == DiagnosticCode.AgentflowConfigInvalid && diagnostic.Span == found.VariableSpans[key])
                        return fallback;
                }

                document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.AgentflowConfigInvalid);
                return fallback;
            }
            RgbaColor GradientColor(string key, int fallback) {
                if (!variables.TryGetValue(key, out string? text))
                    return new RgbaColor(fallback);
                if (CssColor.TryRead(text, out RgbaColor ink))
                    return ink;
                document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
                return new RgbaColor(fallback);
            }
            float? Metric(string key) {
                if (!variables.TryGetValue(key, out string? text))
                    return null;
                ReadOnlySpan<char> value = text.AsSpan().Trim();
                if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                    value = value[..^2];
                if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float parsed) && parsed is >= 0 and <= 10000)
                    return parsed;
                document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
                return null;
            }
        }
        return new(options with {
            Font = typography.Font,
            NodeSpacing = node,
            RankSpacing = rank,
            Margin = margin
        },
            wrap, minimum, padding, titleMargin, useMaxWidth, stroke, borders, fills, neo, gradient, typography.Labels, strokeWidth, radius, suppressShadow, literalShadow);

        void ShadowWarning(SourceSpan span) {
            // A retained document can be arranged repeatedly as the host's available width changes.
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span && diagnostic.Severity == DiagnosticSeverity.Warning)
                    return;
            }
            document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        }

        float Length(string key, float fallback) {
            return found.AgentflowOptions.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) value) ? ReadLength(value, fallback) : fallback;
        }

        float ReadLength((string Value, SourceSpan Span, bool IsString) value, float fallback) {
            if (TryNonNegativeNumber(value.Value.AsSpan(), out float parsed) && parsed is >= 0 and <= 10000)
                return parsed;
            if (value.IsString || value.Value != "null")
                document.Report(DiagnosticSeverity.Warning, value.Span, DiagnosticCode.AgentflowConfigInvalid);
            return fallback;
        }
    }

    /// <summary>A palette written as one string of colours with commas between them (core theme/palette-source.ts <c>paletteItems</c>).</summary>
    private static bool TryPaletteText(ReadOnlySpan<char> text, int background, out int[] colors) {
        colors = [];
        var palette = new List<int>();
        int start = 0, depth = 0;
        for (int at = 0; at <= text.Length; at++) {
            if (at < text.Length && (text[at] != ',' || depth > 0)) {
                depth += text[at] switch { '(' => 1, ')' => -1, _ => 0 };
                continue;
            }
            if (palette.Count == MaxVariables || !CssColor.TryRead(text[start..at].Trim(), out RgbaColor ink))
                return false;
            palette.Add(ThemeVariables.Mix(ink.Rgb, background, ink.Alpha / 255.0));
            start = at + 1;
        }
        colors = palette.ToArray();
        return true;
    }

    private static bool TryAgentflowPalette(ReadOnlySpan<char> text, int background, out int[] colors) {
        colors = [];
        text = text.Trim();
        if (text.Length < 2 || text[0] != '[' || text[^1] != ']')
            return TryPaletteText(text, background, out colors);
        text = text[1..^1];
        var palette = new List<int>();
        int at = 0;
        while (true) {
            Space(text, ref at);
            if (at == text.Length) {
                colors = palette.ToArray();
                return true;
            }
            int begin = at;
            if (palette.Count == MaxVariables || !Scalar(text, ref at, false, out Range value))
                return false;
            ReadOnlySpan<char> color = text[value];
            if (text[begin] == '"' && color.Contains('\\')) {
                if (!Quoted(text[begin..at], false, out string decoded))
                    return false;
                color = decoded;
            }
            if (!CssColor.TryRead(color, out RgbaColor ink))
                return false;
            palette.Add(ThemeVariables.Mix(ink.Rgb, background, ink.Alpha / 255.0));
            Space(text, ref at);
            if (at == text.Length) {
                colors = palette.ToArray();
                return true;
            }
            if (text[at++] != ',')
                return false;
        }
    }
}
