using System.Numerics;

namespace Diagramma.Rendering.Scenes;

/// <summary>
/// The rarer properties of an authored style, apart from <see cref="SceneStyle"/> so that a drawing without them pays one
/// reference. Every number is read and bounded, and the family's names checked, where the style is parsed.
/// </summary>
internal sealed record StyleExtras {
    /// <summary>The most a <c>letter-spacing</c> adds after a character, either way, in pixels.</summary>
    internal const float MaxLetterSpacing = 100;

    /// <summary>
    /// A rectangle's authored <c>rx</c> and <c>ry</c>: pixels, or a negated share of its width or height, or NaN when unspecified.
    /// </summary>
    internal float RadiusX { get; init; } = float.NaN;
    /// <inheritdoc cref="RadiusX"/>
    internal float RadiusY { get; init; } = float.NaN;
    /// <summary>An authored <c>stroke-opacity</c>.</summary>
    internal byte? StrokeOpacity { get; init; }
    /// <summary>An authored <c>stroke-dashoffset</c> in pixels, which <see cref="SceneStyle.StrokeDash"/> already starts at.</summary>
    internal float? DashOffset { get; init; }
    /// <summary>An authored <c>font-weight</c> that is neither regular nor bold, or null when unspecified (<see cref="LabelFont.Weight"/>).</summary>
    internal ushort? Weight { get; init; }
    /// <summary>An authored <c>letter-spacing</c>: pixels in <c>X</c>, a multiple of the font size in <c>Y</c>.</summary>
    internal Vector2? LetterSpacing { get; init; }
    /// <summary>The built-in face that measures and rasterizes an authored <c>font-family</c>, or null when it is unspecified or no list names one.</summary>
    internal LabelFontKind? FontKind { get; init; }
    /// <summary>An authored <c>font-family</c> with the stack that stands in for it, or null when unspecified or a built-in face's own name.</summary>
    internal string? Family { get; init; }

    /// <summary>An authored <c>stroke-linejoin</c>.</summary>
    internal StrokeJoin? Join { get; init; }

    internal bool HasRadius => !float.IsNaN(RadiusX) || !float.IsNaN(RadiusY);

    /// <summary>Both, <paramref name="other"/> over <paramref name="first"/>; with <paramref name="weighed"/> it sets the weight, if only to regular or bold.</summary>
    internal static StyleExtras? Merge(StyleExtras? first, StyleExtras? other, bool weighed) => first is null ? other : other is null ? weighed && first.Weight is not null ? first with { Weight = null } : first : new() {
        RadiusX = float.IsNaN(other.RadiusX) ? first.RadiusX : other.RadiusX,
        RadiusY = float.IsNaN(other.RadiusY) ? first.RadiusY : other.RadiusY,
        StrokeOpacity = other.StrokeOpacity ?? first.StrokeOpacity,
        DashOffset = other.DashOffset ?? first.DashOffset,
        Weight = weighed ? other.Weight : first.Weight,
        Join = other.Join ?? first.Join,
        LetterSpacing = other.LetterSpacing ?? first.LetterSpacing,
        FontKind = other.FontKind is null && other.Family is null ? first.FontKind : other.FontKind,
        Family = other.FontKind is null && other.Family is null ? first.Family : other.Family,
    };

    /// <summary><paramref name="font"/> with the authored family, weight and spacing.</summary>
    internal LabelFont Apply(LabelFont font) {
        if (FontKind is { } kind)
            // A font of the host's own (FontFile) stays: it takes the place of every family but, often, the monospace ones.
            font = font with { Kind = kind, Face = font.Face is FontFile and ILabelFontResolver own ? own.Resolve(LabelFont.KindFamily(kind), kind) : null, AuthoredFamily = Family };
        else if (Family is not null)
            font = font with { AuthoredFamily = Family };
        if (Weight is { } weight)
            font = font with { Weight = weight };
        if (LetterSpacing is { } spacing)
            font = font with { LetterSpacing = Math.Clamp(spacing.X + (spacing.Y * font.Size), -MaxLetterSpacing, MaxLetterSpacing) };
        return font;
    }

    /// <summary>
    /// The corner radii of a rectangle of <paramref name="size"/> whose own radius is <paramref name="own"/>, as SVG reads <c>rx</c> and
    /// <c>ry</c>: the one left out is as the other, and neither is over half the side. An own radius is an <c>rx</c>.
    /// </summary>
    internal Vector2 Radii(Vector2 size, float own) {
        float x = float.IsNaN(RadiusX) ? own > 0 ? own : float.NaN : RadiusX < 0 ? -RadiusX * size.X : RadiusX;
        float y = float.IsNaN(RadiusY) ? float.NaN : RadiusY < 0 ? -RadiusY * size.Y : RadiusY;
        if (float.IsNaN(x))
            x = float.IsNaN(y) ? 0 : y;
        if (float.IsNaN(y))
            y = x;
        return Vector2.Min(new(x, y), size / 2);
    }
}
