using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Charts.Drawing;

/// <summary>
/// How a chart draws a mark of one colour: a pale tint of it inside an outline of the same hue. Lines, points and texts beside the
/// mark take <see cref="Ink"/>, the outline's colour.
/// </summary>
/// <param name="Fill">The tint; opaque where the page behind it is known.</param>
/// <param name="Ink">The strong colour, at least 3:1 against what is behind the mark unless the host gave it.</param>
/// <param name="Outline">The outline's width in scene units; 0 draws none.</param>
internal readonly record struct MarkStyle(RgbaColor Fill, int Ink, float Outline) {
    /// <summary>Mermaid's 2 px outlines, at the width written: the scene widens strokes by 1.25.</summary>
    internal const float TwoPixels = 1.6f;
    /// <summary>The outline of a chart's own marks, a little over a pixel.</summary>
    private const float OutlineWidth = 1.1f;
    /// <summary>A colour this near the page's is a tint as it is.</summary>
    private const double PaleContrast = 1.25;

    /// <summary>The share of a strong colour in its tint, as Mermaid 13 mixes a pie's slots into the page: 50 %, 42 % on a dark one.</summary>
    internal static byte TintAlpha(DiagramTheme? theme) => theme?.IsDark == true ? (byte)107 : (byte)128;

    /// <summary>The style of a mark in <paramref name="color"/> on <paramref name="ground"/>, the theme's page unless another is given; a colour that is <paramref name="given"/> by the host is kept.</summary>
    internal static MarkStyle Of(int color, DiagramTheme? theme, bool given, int? ground = null) {
        byte alpha = TintAlpha(theme);
        // Without a theme nothing says what the page is.
        if (theme is null)
            return new(new(color, alpha), color, OutlineWidth);
        int ink = given ? color : Visible(color, theme.Background, keepHue: true);
        if (!given && ground is { } behind)
            ink = Visible(ink, behind, keepHue: true);
        alpha = ReadableAlpha(color, theme, alpha);
        int tint = PixelChart.ContrastRatio(color, theme.Background) < PaleContrast ? color : ThemeVariables.Mix(color, theme.Background, alpha / 255.0);
        return new(new(tint), ink, OutlineWidth);
    }

    /// <summary>The most of a colour, up to <paramref name="alpha"/>, that may lie on the page under the theme's text and leave it <paramref name="least"/>:1.</summary>
    internal static byte ReadableAlpha(int color, DiagramTheme? theme, byte alpha, double least = 4.5) {
        if (theme is null || PixelChart.ContrastRatio(theme.Text, theme.Background) < least)
            return alpha;
        int low = 0, high = alpha;
        while (low < high) {
            int middle = (low + high + 1) / 2;
            if (PixelChart.ContrastRatio(theme.Text, ThemeVariables.Mix(color, theme.Background, middle / 255.0)) >= least)
                low = middle;
            else
                high = middle - 1;
        }
        return (byte)low;
    }

    /// <summary>
    /// The colour nearest to <paramref name="color"/> that reaches 3:1 on <paramref name="ground"/>: mixed with black or white, or
    /// with <paramref name="keepHue"/> only made darker or lighter, which keeps pale colours apart.
    /// </summary>
    internal static int Visible(int color, int ground, bool keepHue = false) {
        if (PixelChart.ContrastRatio(color, ground) >= 3)
            return color;
        int target = PixelChart.ReadableContrast(ground), best = target;
        float low = 0, high = 1;
        for (int i = 0; i < 8; i++) {
            float amount = (low + high) / 2;
            int candidate = keepHue ? ThemeVariables.Shade(color, target == 0 ? -amount : amount)
                : (Mix(16, amount) << 16) | (Mix(8, amount) << 8) | Mix(0, amount);
            if (PixelChart.ContrastRatio(candidate, ground) >= 3) {
                best = candidate;
                high = amount;
            }
            else
                low = amount;
        }
        return best;

        int Mix(int shift, float amount) {
            int from = (color >> shift) & 255, to = (target >> shift) & 255;
            return (int)MathF.Round(from + ((to - from) * amount));
        }
    }
}
