using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>C4 and C4 beta settings, fonts and paint.</summary>
internal static class C4Configuration {
    internal readonly record struct C4Metrics(int? ShapesPerRow, int? BoundariesPerRow, SourceSpan ShapesSpan = default, SourceSpan BoundariesSpan = default) {
        internal float? MarginX { get; init; }
        internal float? MarginY { get; init; }
        internal float? ShapeMargin { get; init; }
        internal float? Width { get; init; }
        internal float? ShapePadding { get; init; }
        internal float? NextLinePadding { get; init; }
        internal SourceSpan NextLinePaddingSpan { get; init; }
        internal bool? WrapElements { get; init; }
        internal bool? WrapOthers { get; init; }
        internal SourceSpan MarginXSpan { get; init; }
        internal SourceSpan MarginYSpan { get; init; }
        internal SourceSpan ShapeMarginSpan { get; init; }
        internal bool HasGridSettings => ShapesPerRow.HasValue || BoundariesPerRow.HasValue || MarginX.HasValue || MarginY.HasValue || ShapeMargin.HasValue || Width.HasValue || ShapePadding.HasValue || NextLinePadding.HasValue;
    }

    internal const int C4BoundaryFontIndex = (int)C4ElementKind.ComponentQueueExt + 1;
    internal const int C4MessageFontIndex = C4BoundaryFontIndex + 1;
    internal const int C4FontCount = C4MessageFontIndex + 1;

    internal readonly record struct C4BetaMetrics(float? Padding, float? PersonWrappingWidth, byte HiddenKinds, bool ShowStereotypes, bool? UseMaxWidth, bool MarkdownAlwaysOn = false) {
        internal bool Shows(C4BetaElementKind kind) => ShowStereotypes && (HiddenKinds & (1 << (int)kind)) == 0;
    }

    internal static C4BetaThemeColors C4BetaPaint(MermaidDocument document, in LayoutSettings options) {
        var colors = C4BetaThemeColors.Defaults(options.Theme);
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return colors;
        ReadOnlySpan<RoleSetting<C4BetaThemeColors.Role>> source = RoleSettings(document, C4BetaThemeColors.Parse);
        foreach (RoleSetting<C4BetaThemeColors.Role> setting in source) {
            if (setting.Value is not { } value)
                continue;
            value = Resolved(options, C4BetaThemeColors.Name(setting.Role), value);
            if (ThemeVariables.TryColorComponents(value, out int rgb, out double alpha) && alpha > 0) // Half transparent, it is seen over the page.
                colors[setting.Role] = TextColor.Of(alpha < 1 ? ThemeVariables.Mix(rgb, (options.Theme?.Background ?? 0xffffff).Rgb, alpha) : rgb);
            else
                SequenceWarning(document, setting.Span);
        }
        // An authored tag background re-picks the label ink unless that is authored too (table.ts:145-147).
        if (options.Theme is { } theme && !colors[C4BetaThemeColors.Role.EdgeBackground].IsDefault && !Authored(source, C4BetaThemeColors.Role.EdgeLabel))
            colors.SetLabelInk(theme, colors[C4BetaThemeColors.Role.EdgeBackground].Rgb);
        return colors;

        static bool Authored(ReadOnlySpan<RoleSetting<C4BetaThemeColors.Role>> settings, C4BetaThemeColors.Role role) {
            foreach (RoleSetting<C4BetaThemeColors.Role> setting in settings) {
                if (setting.Role == role && setting.Value is not null)
                    return true;
            }
            return false;
        }
    }

    internal static C4BetaMetrics C4BetaGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return new(null, null, 0, true, null);
        // These settings depend only on source; host font and color resolution stays per render.
        if (document.Filled<C4BetaMetrics>() is not { } cache) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            cache = document.Table<C4BetaMetrics>();
            if (!cache.Filled) {
                cache.Items.Clear();
                cache.Items.Add(ReadC4BetaGeometry(document));
                cache.Filled = true;
            }
        }
        return cache.Items[0];
    }

    private static C4BetaMetrics ReadC4BetaGeometry(MermaidDocument document) {
        KeySettings settings = default;
        Span<Setting> values = settings;
        values.Clear();
        ReadNumbers(document, values);
        Setting list = values[(int)Key.C4BetaHideStereotypes];
        Setting width = values[(int)Key.C4BetaUseMaxWidth];
        if (width.Kind == Kind.Missing)
            width = values[(int)Key.C4UseMaxWidth];
        bool markdown = C4MarkdownFlag(values[(int)Key.C4BetaMarkdownAlwaysOn])
            ?? C4MarkdownFlag(values[(int)Key.C4MarkdownAlwaysOn]) ?? C4MarkdownFlag(values[(int)Key.RootMarkdownAlwaysOn]) ?? false;
        return new(Length(document, values, Key.C4BetaPadding), Length(document, values, Key.C4BetaPersonWrap), list.Kind == Kind.Palette ? (byte)list.Value : (byte)0,
            values[(int)Key.C4BetaShowStereotypes].Kind != Kind.False, width.Kind == Kind.Missing ? null : width.Kind != Kind.False, markdown);
    }

    // Every key's setting as a local: a stackalloc would have C4Geometry, which loops, fully optimised on a cold start.
    [InlineArray((int)Key.Count)]
    private struct KeySettings {
        private Setting _first;
    }

    [InlineArray(C4FontCount)]
    internal struct C4FontFamilies {
        private LabelFont? _first;
    }

    internal static C4Metrics C4Geometry(MermaidDocument document, Span<float?> fontSizes = default,
        Span<LabelFont?> fontFamilies = default, in LayoutSettings fontOptions = default, Span<int?> fontWeights = default, Span<SceneStyle> colors = default) {
        fontSizes.Clear();
        fontFamilies.Clear();
        fontWeights.Clear();
        colors.Clear();
        if (!HasConfiguration(document))
            return default;
        KeySettings settings = default;
        Span<Setting> values = settings;
        values.Clear();
        ReadNumbers(document, values);
        FamilyCache cache = default;
        bool? rootWrap = Boolean(document, values[(int)Key.RootWrap]);
        bool? scopedWrap = Boolean(document, values[(int)Key.C4Wrap]);
        for (int i = 0; i < C4FontCount; i++) {
            float? size = FontSize(document, values[(int)Key.C4PersonFontSize + i], i == C4MessageFontIndex ? 12 : 14);
            if (i < fontSizes.Length)
                fontSizes[i] = size;
            LabelFont? family = Family(document, values[(int)Key.C4PersonFontFamily + i], fontOptions.Font, fontOptions.FontResolver, ref cache);
            if (i < fontFamilies.Length)
                fontFamilies[i] = family;
            int? weight = C4Weight(document, values[(int)Key.C4PersonFontWeight + i]);
            if (i < fontWeights.Length)
                fontWeights[i] = weight;
            if (i < colors.Length && fontOptions.ReadsSourceTheme) {
                colors[i] = new() {
                    Stroke = C4Color(document, values[(int)Key.C4PersonBorder + i]),
                    Fill = C4Color(document, values[(int)Key.C4PersonBackground + i])
                };
            }
        }
        return new(C4RowCount(document, values[(int)Key.C4ShapesPerRow]), C4RowCount(document, values[(int)Key.C4BoundariesPerRow]),
            values[(int)Key.C4ShapesPerRow].Span, values[(int)Key.C4BoundariesPerRow].Span) {
            MarginX = Length(document, values, Key.C4MarginX),
            MarginY = Length(document, values, Key.C4MarginY),
            ShapeMargin = Length(document, values, Key.C4ShapeMargin),
            MarginXSpan = values[(int)Key.C4MarginX].Span,
            MarginYSpan = values[(int)Key.C4MarginY].Span,
            ShapeMarginSpan = values[(int)Key.C4ShapeMargin].Span,
            Width = Length(document, values, Key.C4Width),
            ShapePadding = Length(document, values, Key.C4ShapePadding),
            NextLinePadding = C4Indent(document, values[(int)Key.C4NextLinePadding]),
            NextLinePaddingSpan = values[(int)Key.C4NextLinePadding].Span,
            WrapElements = rootWrap ?? scopedWrap,
            WrapOthers = rootWrap ?? (scopedWrap.HasValue ? false : null)
        };
    }

    private static TextColor C4Color(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return default;
        if (setting.Kind == Kind.Color)
            return TextColor.FromInk(setting.Color);
        SequenceWarning(document, setting.Span);
        return default;
    }

    private static float? C4Indent(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind == Kind.Number && setting.Value is >= -10000 and <= 10000)
            return setting.Value;
        SequenceWarning(document, setting.Span);
        return null;
    }

    private static int? C4RowCount(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind == Kind.Number && setting.Value >= 1 && MathF.Truncate(setting.Value) == setting.Value)
            return setting.Value >= int.MaxValue ? int.MaxValue : (int)setting.Value;
        SequenceWarning(document, setting.Span);
        return null;
    }
}
