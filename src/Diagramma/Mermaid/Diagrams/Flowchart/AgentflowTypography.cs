using System.Globalization;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Source typography resolved before labels are measured, with the host's fallback retained.</summary>
internal static class AgentflowTypography {
    internal static (LabelFont Font, LabelFont Labels) Resolve(MermaidDocument document, in LayoutSettings options,
        IReadOnlyDictionary<string, string> variables, IReadOnlyDictionary<string, SourceSpan> spans,
        string? rootFamily, SourceSpan rootFamilySpan) {
        LabelFont font = options.Font;
        // Labels in the theme's fontSize (16 px in the classic family, 14 in redux and neo).
        float themeSize = options.Theme?.Tokens.FontSize ?? 16;
        float labelSize = themeSize == 16 ? font.Size : MathF.Max(1, font.Size * themeSize / 16);
        if (!options.ReadsSourceTheme) {
            if (font.Face is null && options.FontResolver is { } hostResolver)
                font = font with { Face = hostResolver.Resolve(font.Family, font.Kind) };
            font.Validate();
            return (font, font with { Size = labelSize });
        }
        if (variables.TryGetValue("fontSize", out string? size)) {
            ReadOnlySpan<char> value = size.AsSpan().Trim();
            if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                value = value[..^2];
            if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float parsed) && parsed is >= 1 and <= 256) {
                font = font with { Size = parsed };
                labelSize = parsed;
            }
            else
                document.Report(DiagnosticSeverity.Warning, spans["fontSize"], DiagnosticCode.NotRendered);
        }
        string? family = variables.GetValueOrDefault("fontFamily") ?? rootFamily;
        // The options already draw the document's fontFamily, or warned of it, where ThemeReader.SourceFamily ran.
        if (family is not null) {
            if (!options.SourceFamilyApplied && !ConfigurationFontFamily.TryResolve(family, font, options.FontResolver, out font))
                document.Report(DiagnosticSeverity.Warning, variables.ContainsKey("fontFamily") ? spans["fontFamily"] : rootFamilySpan, DiagnosticCode.NotRendered);
        }
        else if (font.Face is null && options.FontResolver is { } resolver)
            font = font with { Face = resolver.Resolve(font.Family, font.Kind) };
        font.Validate();
        return (font, font with { Size = labelSize });
    }
}
