using System.Numerics;

namespace Diagramma.Text;

/// <summary>
/// A font of your own: it measures labels, draws them in PNG and terminal images, and gives an SVG the name of its family. It must not change, and
/// must stay usable for as long as a scene uses it.
/// </summary>
/// <remarks>It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.</remarks>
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

    /// <summary>Returns the rectangle that holds everything <see cref="Rasterize"/> draws for a label, its decoration and rotation too.</summary>
    /// <param name="label">The label, at the size it is drawn in.</param>
    /// <returns>The top left and bottom right corners, both finite.</returns>
    LabelInkBounds GetInkBounds(in GeometryLabel label);

    /// <summary>Draws a label into a mask: one byte for each pixel, row by row, which is 0 before the call.</summary>
    /// <param name="label">The label, placed in the mask. Draw it in its size, weight, decoration and rotation.</param>
    /// <param name="coverage">The mask, <paramref name="width"/> times <paramref name="height"/> bytes. Each says how much
    /// of the pixel is ink, from 0 to 255.</param>
    /// <param name="width">The width of the mask in pixels.</param>
    /// <param name="height">The height of the mask in pixels.</param>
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

/// <summary>Finds a font of your own for a font family that a source names.</summary>
/// <remarks>It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.</remarks>
public interface ILabelFontResolver {
    /// <summary>Finds the font for a list of font families.</summary>
    /// <param name="family">The list as the source has it, in the form of CSS.</param>
    /// <param name="fallbackKind">The built-in font that is used when there is none.</param>
    /// <returns>The font, or null when there is none.</returns>
    ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind);
}
