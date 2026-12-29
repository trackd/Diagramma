using System.Numerics;

namespace Diagramma.Text;

/// <summary>
/// An immutable host font face used for label measurement, SVG identity and rasterization.
/// Implementations must be safe to use for the lifetime of any scene that retains the face.
/// </summary>
public interface ILabelFontFace {
    /// <summary>A CSS font-family identifying this face for SVG output.</summary>
    string Family { get; }

    /// <summary>Measures a single line at the specified pixel size, as <see cref="Rasterize"/> draws it.</summary>
    /// <param name="text">One line of text.</param>
    /// <param name="size">The em size in pixels.</param>
    /// <param name="decoration">The line's style. <see cref="LabelDecoration.Bold"/> and <see cref="LabelDecoration.Italic"/> select a face; what a face does not know, it ignores.</param>
    /// <returns>A finite nonnegative advance in pixels.</returns>
    float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration);

    /// <summary>
    /// Whether the face draws <paramref name="text"/>, one character as a reader sees it, rather than an empty box. Asked about an emoji
    /// that a diagram names in words: false keeps the words in a picture. True unless the face says otherwise.
    /// </summary>
    /// <param name="text">The character, of one or more code points.</param>
    bool HasGlyph(ReadOnlySpan<char> text) => true;

    /// <summary>Returns bounds enclosing all raster ink, including decoration and rotation, in scene coordinates.</summary>
    /// <param name="label">The scaled label to be rasterized.</param>
    /// <returns>Finite minimum and maximum corners.</returns>
    LabelInkBounds GetInkBounds(in GeometryLabel label);

    /// <summary>Writes one byte of alpha coverage per pixel to a zeroed row-major mask.</summary>
    /// <param name="label">The label translated into mask coordinates; respect its size, weight, decoration and rotation.</param>
    /// <param name="coverage">The width by height mask; each byte is coverage from 0 to 255.</param>
    /// <param name="width">Mask width in pixels.</param>
    /// <param name="height">Mask height in pixels.</param>
    void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height);
}

/// <summary>The rectangle that holds all the ink of a label, in scene coordinates.</summary>
/// <param name="min">The top left corner.</param>
/// <param name="max">The bottom right corner.</param>
public readonly struct LabelInkBounds(Vector2 min, Vector2 max) {
    /// <summary>The top left corner.</summary>
    public Vector2 Min { get; } = min;
    /// <summary>The bottom right corner.</summary>
    public Vector2 Max { get; } = max;
}

/// <summary>Resolves a source CSS font-family list to a host face, or returns null to use the configured fallback.</summary>
public interface ILabelFontResolver {
    /// <summary>Resolves the requested font family.</summary>
    /// <param name="family">The source CSS font-family list.</param>
    /// <param name="fallbackKind">The configured embedded fallback kind.</param>
    /// <returns>A face that measures and rasterizes the font, or null when unavailable.</returns>
    ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind);
}
