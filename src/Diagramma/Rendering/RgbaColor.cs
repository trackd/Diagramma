namespace Diagramma.Rendering;

/// <summary>A solid color with opacity.</summary>
/// <param name="Rgb">RGB, 0x000000–0xffffff.</param>
/// <param name="Alpha">Opacity, 255 opaque. <c>default</c> is fully transparent; construct with an RGB value alone for an opaque color.</param>
public readonly record struct RgbaColor(int Rgb, byte Alpha = 255) {
    /// <summary>Paints nothing.</summary>
    public static RgbaColor Transparent => default;

    /// <summary>Set on a theme's color that paints nothing (<c>none</c>, <c>transparent</c>): below it stands the color of what is behind, for contrast and mixing.</summary>
    internal const int Unpainted = 1 << 24;

    /// <summary>A theme's color with its opacity: one that paints nothing is transparent.</summary>
    internal RgbaColor Resolved => Rgb >> 24 == 1 ? new(Rgb & 0xffffff, 0) : this;

    /// <summary>A theme's color as RGB where it must paint, as text and the page do.</summary>
    internal static int Painted(int rgb) => rgb >> 24 == 1 ? rgb & 0xffffff : rgb;

    /// <summary>True when <see cref="Alpha"/> is 255.</summary>
    public bool IsOpaque => Alpha == 255;
}
