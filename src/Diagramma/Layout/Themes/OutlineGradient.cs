namespace Diagramma.Layout.Themes;

/// <summary>
/// The gradient a theme strokes its outlines with instead of their border color, Mermaid 13's <c>useGradient</c>,
/// <c>gradientStart</c> and <c>gradientStop</c> (core/src/theme/theme.ts <c>outline</c>): left to right across each outline's own
/// box. A stroke refers to it as <see cref="PixelScene.GradientOutline"/>.
/// </summary>
/// <param name="From">The color at the left edge.</param>
/// <param name="To">The color at the right edge.</param>
/// <param name="Plain">The node border, for a dot and a rule that Mermaid 13 draws without the gradient.</param>
internal sealed record OutlineGradient(RgbaColor From, RgbaColor To, int Plain) {
    internal RgbaColor At(float t) => Between(From, To, t);

    /// <summary>The color <paramref name="t"/> of the way from one to the other, in sRGB as SVG mixes it.</summary>
    internal static RgbaColor Between(RgbaColor from, RgbaColor to, float t) {
        return new((Channel(from.Rgb >> 16, to.Rgb >> 16) << 16) | (Channel(from.Rgb >> 8, to.Rgb >> 8) << 8) | Channel(from.Rgb, to.Rgb),
            (byte)Channel(from.Alpha, to.Alpha));

        int Channel(int a, int b) {
            return (int)MathF.Round(((a & 255) * (1 - t)) + ((b & 255) * t));
        }
    }
}
