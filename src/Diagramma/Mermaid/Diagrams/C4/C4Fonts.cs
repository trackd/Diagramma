using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Lazy per-role font overrides shared by both C4 syntaxes.</summary>
internal static class C4Fonts {
    [InlineArray(C4Configuration.C4FontCount)]
    internal struct Cache {
        private PixelFontOverride? _first;
    }

    internal static PixelFontOverride? Resolve(int role, ReadOnlySpan<float?> sizes, ReadOnlySpan<LabelFont?> families, ReadOnlySpan<int?> weights, Span<PixelFontOverride?> cache) {
        if (cache[role] is { } cached)
            return cached;
        float? size = role < sizes.Length ? sizes[role] : null;
        LabelFont? family = role < families.Length ? families[role] : null;
        int? weight = role < weights.Length ? weights[role] : null;
        if (!size.HasValue && !family.HasValue && !weight.HasValue)
            return null;
        // A weight above bold is written as bold (diagram-c4 render, 13.0.0).
        var font = new PixelFontOverride(size, family, weight > 700 ? 700 : weight);
        cache[role] = font;
        return font;
    }
}
