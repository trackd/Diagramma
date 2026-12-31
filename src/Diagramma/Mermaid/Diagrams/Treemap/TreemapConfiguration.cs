using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>Treemap geometry and paint.</summary>
internal static class TreemapConfiguration {
    internal readonly record struct TreemapMetrics(float? Padding, float? Margin, float? NodeWidth, float? NodeHeight, bool? ShowValues,
        TreemapValueFormat? ValueFormat = null);
    internal static TreemapMetrics TreemapGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        Setting format = values[(int)Key.TreemapValueFormat];
        if (format.Kind == Kind.Invalid)
            SequenceWarning(document, format.Span);
        return new(Length(document, values, Key.TreemapPadding), Length(document, values, Key.TreemapDiagramPadding),
            Length(document, values, Key.TreemapNodeWidth), Length(document, values, Key.TreemapNodeHeight),
            Boolean(document, values[(int)Key.TreemapShowValues]), format.Kind == Kind.Number ? format.ValueFormat : null);
    }
    /// <summary>
    /// A Mermaid 13 treemap's paints, from the theme's family and the treemap's theme variables (diagram-treemap theme/table.ts):
    /// the indigo family's tints, every other family v12's translucent rects; without a theme, the default theme's. An unreadable
    /// value warns once and leaves its entry to the theme.
    /// </summary>
    internal static TreemapPaint TreemapPaint(MermaidDocument document, in LayoutSettings options) {
        DiagramTheme theme = options.Theme ?? DiagramTheme.Mermaid12;
        var authored = new TreemapAuthored();
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return Charts.Drawing.TreemapPaint.Resolve(theme, theme.Tokens.Family == ThemeFamily.Indigo, authored);
        Found found = Read(document);
        foreach ((string key, string value) in options.ResolvedThemeVariables ?? found.Variables) {
            if (!TreemapVariable(key, value, theme.Background.Rgb, ref authored))
                VariableWarning(document, found, key);
        }
        // Mermaid 13's default and dark themes tint; the classic, redux and neo families draw v12's translucent rects. The tinted
        // table reads Mermaid 13's own base colors under the author's, not a classic theme derived from them.
        bool indigo = theme.Tokens.Family == ThemeFamily.Indigo && found.Theme is null or "default" or "dark";
        // The text colour of the light default theme is its primaryTextColor; the dark one writes it.
        if (indigo && theme.IsDark != true && (options.ResolvedThemeVariables ?? found.Variables).ContainsKey("primaryTextColor"))
            authored.Text ??= theme.Text.Rgb;
        return Charts.Drawing.TreemapPaint.Resolve(indigo ? theme.ModernDefaults : theme, indigo, authored);
    }
    /// <summary>Reads one theme variable the treemap draws with; <see langword="false"/> when it is one but its value is unreadable.</summary>
    private static bool TreemapVariable(ReadOnlySpan<char> key, ReadOnlySpan<char> value, int background, ref TreemapAuthored authored) {
        if (key.StartsWith("treemap.")) {
            // themeVariables.treemap.* sets the same entries; the flat name wins.
            return key["treemap.".Length..] switch {
                "titleColor" => authored.TitleColor is not null || VariableColor(value, background, ref authored.TitleColor),
                "titleFontSize" => authored.TitleFontSize is not null || VariableSize(value, ref authored.TitleFontSize),
                "leafLabelColor" => authored.LeafLabel is not null || VariableColor(value, background, ref authored.LeafLabel),
                _ => true,
            };
        }
        switch (key) {
            case "scaleLabelColor":
                return VariableColor(value, background, ref authored.ScaleLabel);
            case "background":
                return VariableColor(value, background, ref authored.Background);
            case "textColor":
                return VariableColor(value, background, ref authored.Text);
            case "titleColor":
                return VariableColor(value, background, ref authored.Title);
            case "treemapTitleColor":
                return VariableColor(value, background, ref authored.TitleColor);
            case "treemapTitleFontSize":
                return VariableSize(value, ref authored.TitleFontSize);
            case "treemapLeafLabelColor":
                return VariableColor(value, background, ref authored.LeafLabel);
            case "treemapSectionLabelColor":
                return VariableColor(value, background, ref authored.SectionLabel);
            case "treemapSectionStrokeWidth":
                return VariableSize(value, ref authored.SectionStrokeWidth);
            case "treemapLeafStrokeWidth":
                return VariableSize(value, ref authored.LeafStrokeWidth);
            case "treemapSectionFillOpacity":
                return VariableOpacity(value, ref authored.SectionFillOpacity);
            case "treemapSectionStrokeOpacity":
                return VariableOpacity(value, ref authored.SectionStrokeOpacity);
            case "treemapLeafFillOpacity":
                return VariableOpacity(value, ref authored.LeafFillOpacity);
            case "treemapTinted":
                authored.Tinted = value is "true" ? true : value is "false" ? false : null;
                return authored.Tinted.HasValue;
        }
        if (VariableSlot(key, "cScale", out int slot)) {
            authored.ScaleSet |= 1 << slot;
            return VariableColor(value, background, ref authored.Scale[slot]);
        }
        return VariableSlot(key, "cScalePeer", out slot) ? VariableColor(value, background, ref authored.Peer[slot])
            : VariableSlot(key, "cScaleLeafLabel", out slot) ? VariableColor(value, background, ref authored.LeafLabels[slot])
            : VariableSlot(key, "treemapSectionFill", out slot) ? VariableColor(value, background, ref authored.SectionFill[slot])
            : !VariableSlot(key, "treemapLeafFill", out slot) || VariableColor(value, background, ref authored.LeafFill[slot]);
    }
}
