using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>Event modeling padding, sizing, font and theme variables.</summary>
internal static class EventModelingConfiguration {
    internal static (float Padding, bool UseMaxWidth, float? FontSize, LabelFont Font, IReadOnlyDictionary<string, string> Variables) EventModeling(MermaidDocument document, in LayoutSettings options) {
        Found found = Read(document);
        float padding = 30;
        if (found.EventModelingOptions.TryGetValue("padding", out var setting)) {
            if (TryNonNegativeNumber(setting.Value.AsSpan(), out float value)
                && value >= 0 && float.IsFinite(value * 4))
                padding = value;
            else
                document.Report(DiagnosticSeverity.Warning, setting.Span, DiagnosticCode.NotRendered);
        }
        bool useMaxWidth = true;
        if (found.EventModelingOptions.TryGetValue("useMaxWidth", out var width)) {
            if (!width.IsString && width.Value is "true" or "false")
                useMaxWidth = width.Value == "true";
            else
                document.Report(DiagnosticSeverity.Warning, width.Span, DiagnosticCode.NotRendered);
        }
        float? fontSize = null;
        LabelFont font = options.Font;
        bool sourceFamily = false;
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        if (options.ReadsSourceTheme) {
            if (variables.TryGetValue("fontSize", out string? size)) {
                if (TrySize(size, out float parsed))
                    fontSize = parsed;
                else
                    document.Report(DiagnosticSeverity.Warning, found.VariableSpans["fontSize"], DiagnosticCode.NotRendered);
            }
            string? family = variables.GetValueOrDefault("fontFamily") ?? (options.ThemeValueResolver is null ? found.FontFamily : options.ResolvedFontFamily);
            if (family is not null) {
                sourceFamily = true;
                // The options already draw the document's fontFamily, or warned of it, where ThemeReader.SourceFamily ran.
                if (!options.SourceFamilyApplied && !ConfigurationFontFamily.TryResolve(family, font, options.FontResolver, out font))
                    SequenceWarning(document, variables.ContainsKey("fontFamily") ? found.VariableSpans["fontFamily"] : found.FontFamilySpan);
            }
            foreach ((string key, string value) in variables) {
                if (key is "emUiFill" or "emUiStroke" or "emProcessorFill" or "emProcessorStroke" or
                    "emCommandFill" or "emCommandStroke" or "emReadModelFill" or "emReadModelStroke" or
                    "emEventFill" or "emEventStroke" or "emSwimlaneBackgroundOdd" or "emSwimlaneBackgroundStroke" or
                    "emRelationStroke" or "emArrowhead" or "emTextColor" or "emSwimlaneLabelColor" or "canvasLineColor") {
                    if (!CssColor.TryRead(value, out _))
                        document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
                }
                else if (key is "emBoxRadius" or "emSwimlaneRadius" or "emBoxStrokeWidth" or "emRelationStrokeWidth" or
                    "emSwimlaneLabelFontSize" or "emSwimlaneLabelLetterSpacing") {
                    if (!TrySize(value, out _))
                        document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
                }
                else if (key is "emNameFontWeight" or "emSwimlaneLabelFontWeight") {
                    if (!TryWeight(value, out _))
                        document.Report(DiagnosticSeverity.Warning, found.VariableSpans[key], DiagnosticCode.NotRendered);
                }
            }
        }
        if (!sourceFamily && font.Face is null && options.FontResolver is { } fontResolver) {
            font = font with { Face = fontResolver.Resolve(font.Family, font.Kind) };
            font.Validate();
        }
        return (padding, useMaxWidth, fontSize, font,
            options.ReadsSourceTheme ? variables : new Dictionary<string, string>(StringComparer.Ordinal));
    }

    /// <summary>A theme length as Mermaid 13 takes one: up to six digits, an optional fraction of up to six, an optional <c>px</c>.</summary>
    internal static bool TrySize(string text, out float size) {
        size = 0;
        ReadOnlySpan<char> value = text.AsSpan().Trim();
        if (value.EndsWith("px", StringComparison.Ordinal))
            value = value[..^2];
        int dot = value.IndexOf('.');
        ReadOnlySpan<char> whole = dot < 0 ? value : value[..dot], fraction = dot < 0 ? [] : value[(dot + 1)..];
        return whole.Length is >= 1 and <= 6 && !whole.ContainsAnyExcept(MermaidText.Digits) &&
            (dot < 0 || fraction.Length is >= 1 and <= 6 && !fraction.ContainsAnyExcept(MermaidText.Digits)) &&
            float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out size) && float.IsFinite(size);
    }

    /// <summary>
    /// A theme weight as Mermaid 13 takes one: <c>normal</c>, <c>bold</c> or a hundred from 100 to 900, in any case. A weight of
    /// 600 or more is drawn bold, as the indigo family's semibold lane label is.
    /// </summary>
    internal static bool TryWeight(string text, out bool bold) {
        ReadOnlySpan<char> value = text.AsSpan().Trim();
        bold = value.Equals("bold", StringComparison.OrdinalIgnoreCase);
        if (bold || value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            return true;
        if (value is not [>= '1' and <= '9', '0', '0'])
            return false;
        bold = value[0] >= '6';
        return true;
    }
}
