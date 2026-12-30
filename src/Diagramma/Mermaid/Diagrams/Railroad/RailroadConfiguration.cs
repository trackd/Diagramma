using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>Railroad geometry and colours.</summary>
internal static class RailroadConfiguration {
    internal readonly record struct RailroadMetrics(float? Padding, float? VerticalSeparation, float? HorizontalSeparation, float? ArcRadius, float? StrokeWidth, float? MarkerRadius);
    internal static RailroadMetrics RailroadGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return new(Length(document, values, Key.RailroadPadding), Length(document, values, Key.RailroadVerticalSeparation),
            Length(document, values, Key.RailroadHorizontalSeparation), Length(document, values, Key.RailroadArcRadius),
            Length(document, values, Key.RailroadStrokeWidth), Length(document, values, Key.RailroadMarkerRadius));
    }

    /// <summary>
    /// The font the <c>railroad</c> section sets, key by key (diagram-railroad config.ts railroadFontOverride, layout.ts:102):
    /// <c>fontFamily</c> where it is a usable family and <c>fontSize</c> as a length, a number or a string that starts with
    /// one; what is unset or unusable is the theme's, and an unusable one warns as <c>RAILROAD_CONFIG_INVALID</c> does.
    /// Mermaid draws a size of 0 as given; here it is unusable too, since text of no size says nothing.
    /// </summary>
    internal static LabelFont RailroadFont(MermaidDocument document, in LayoutSettings options, LabelFont theme) {
        if (!HasConfiguration(document))
            return theme;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        FamilyCache cache = default;
        LabelFont font = Family(document, values[(int)Key.RailroadFontFamily], theme, options.FontResolver, ref cache) ?? theme;
        // The config's size is in px at Mermaid's 16 px root, as the theme's 14 is.
        return PositiveLength(document, values, Key.RailroadFontSize) is { } size ? font with { Size = options.Font.Size * (size / 16) } : font;
    }

    /// <summary>
    /// The railroad colours the author set: each <c>railroad</c> config colour key over the <c>railroad*</c> theme variable it
    /// names (diagram-railroad config.ts <c>RAILROAD_COLOUR_KEYS</c>, render/paint.ts). A key that is not a colour is drawn with
    /// the theme's, and warned about, as Mermaid 13's <c>RAILROAD_CONFIG_INVALID</c> does.
    /// </summary>
    internal static RailroadThemeColors RailroadPaint(MermaidDocument document, in LayoutSettings options) {
        RailroadThemeColors theme = options.Theme?.Railroad ?? default;
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return theme;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        int background = options.Theme?.Background ?? 0xffffff;
        return new() {
            TerminalFill = Paint(document, values, Key.RailroadTerminalFill, background) ?? theme.TerminalFill,
            TerminalStroke = Paint(document, values, Key.RailroadTerminalStroke, background) ?? theme.TerminalStroke,
            TerminalText = Paint(document, values, Key.RailroadTerminalText, background) ?? theme.TerminalText,
            NonTerminalFill = Paint(document, values, Key.RailroadNonTerminalFill, background) ?? theme.NonTerminalFill,
            NonTerminalStroke = Paint(document, values, Key.RailroadNonTerminalStroke, background) ?? theme.NonTerminalStroke,
            NonTerminalText = Paint(document, values, Key.RailroadNonTerminalText, background) ?? theme.NonTerminalText,
            Line = Paint(document, values, Key.RailroadLineColor, background) ?? theme.Line,
            MarkerFill = Paint(document, values, Key.RailroadMarkerFill, background) ?? theme.MarkerFill,
            SpecialFill = Paint(document, values, Key.RailroadSpecialFill, background) ?? theme.SpecialFill,
            SpecialStroke = Paint(document, values, Key.RailroadSpecialStroke, background) ?? theme.SpecialStroke,
            RuleName = Paint(document, values, Key.RailroadRuleNameColor, background) ?? theme.RuleName,
        };

        static int? Paint(MermaidDocument document, ReadOnlySpan<Setting> values, Key key, int background) {
            // A translucent colour is drawn over the canvas, as the browser composites it.
            return ThemeReader.Color(document, values[(int)key]) is { } ink
                ? ink.Alpha == 255 ? ink.Rgb : ink.Alpha == 0 ? background | RgbaColor.Unpainted : ThemeVariables.Mix(ink.Rgb, background, ink.Alpha / 255.0) : null;
        }
    }
}
