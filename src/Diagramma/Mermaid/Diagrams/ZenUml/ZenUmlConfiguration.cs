using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>ZenUML settings, geometry and paint.</summary>
internal static class ZenUmlConfiguration {
    internal readonly record struct ZenUmlSettings(float? ActorMargin, bool? MirrorActors, bool? ShowNumbers);

    internal static ZenUmlSettings ZenUmlGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        if (document.Filled<ZenUmlSettings>() is not { } cache) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            cache = document.Table<ZenUmlSettings>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                ReadNumbers(document, values);
                cache.Items.Add(new(Length(document, values, Key.ZenUmlActorMargin, 10000),
                    Boolean(document, values[(int)Key.ZenUmlMirrorActors]), Boolean(document, values[(int)Key.ZenUmlShowNumbers])));
                cache.Filled = true;
            }
        }
        return cache.Items[0];
    }
    private readonly record struct ZenUmlThemeLengthSource(string? Radius, SourceSpan RadiusSpan, string? GlyphBand, SourceSpan GlyphBandSpan,
        string? StrokeWidth, SourceSpan StrokeWidthSpan);

    internal static (float? Radius, float? GlyphBand, float? StrokeWidth) ZenUmlThemeGeometry(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return default;
        if (document.Filled<ZenUmlThemeLengthSource>() is not { } cache) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            cache = document.Table<ZenUmlThemeLengthSource>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Found found = ReadSource(document);
                cache.Items.Add(new(found.Variables.GetValueOrDefault("zenumlActorRadius"), found.VariableSpans.GetValueOrDefault("zenumlActorRadius"),
                    found.Variables.GetValueOrDefault("zenumlGlyphBand"), found.VariableSpans.GetValueOrDefault("zenumlGlyphBand"),
                    found.Variables.GetValueOrDefault("zenumlActorStrokeWidth"), found.VariableSpans.GetValueOrDefault("zenumlActorStrokeWidth")));
                cache.Filled = true;
            }
        }
        ZenUmlThemeLengthSource source = cache.Items[0];
        return (Length(document, source.Radius, source.RadiusSpan, "zenumlActorRadius", options.ResolvedThemeVariables),
            Length(document, source.GlyphBand, source.GlyphBandSpan, "zenumlGlyphBand", options.ResolvedThemeVariables),
            Length(document, source.StrokeWidth, source.StrokeWidthSpan, "zenumlActorStrokeWidth", options.ResolvedThemeVariables));

        static float? Length(MermaidDocument document, string? value, SourceSpan span, string name, IReadOnlyDictionary<string, string>? resolved) {
            if (value is null)
                return null;
            if (resolved is not null && resolved.TryGetValue(name, out string? replacement))
                value = replacement;
            ReadOnlySpan<char> scalar = value.AsSpan().Trim();
            if (name == "zenumlActorStrokeWidth" && scalar.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                scalar = scalar[..^2];
            if (float.TryParse(scalar, NumberStyles.Float, CultureInfo.InvariantCulture, out float length) && float.IsFinite(length) && length is >= 0 and <= 10000)
                return length;
            SequenceWarning(document, span);
            return null;
        }
    }

    internal static ZenUmlThemeColors ZenUmlPaint(MermaidDocument document, in LayoutSettings options) {
        ZenUmlThemeColors colors = default;
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return colors;
        foreach (RoleSetting<ZenUmlThemeColors.Role> setting in RoleSettings(document, ZenUmlThemeColors.Parse)) {
            if (setting.Value is not { } value)
                continue;
            value = Resolved(options, ZenUmlThemeColors.Name(setting.Role), value);
            if (ThemeVariables.TryColorComponents(value, out int rgb, out double alpha) && alpha == 1)
                colors[setting.Role] = TextColor.Of(rgb);
            else
                SequenceWarning(document, setting.Span);
        }
        return colors;
    }
}
