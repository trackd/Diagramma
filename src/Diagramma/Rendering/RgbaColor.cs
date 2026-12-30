namespace Diagramma.Rendering;

/// <summary>
/// A solid color with opacity. A number is an opaque one by itself, so <c>Fill = 0xE8F5E9</c> is enough. For a half transparent color
/// give the opacity too, from 0 to 255: <c>Fill = new(0xE8F5E9, 128)</c>.
/// </summary>
/// <param name="Rgb">RGB, 0x000000–0xffffff.</param>
/// <param name="Alpha">Opacity, 255 opaque. <c>default</c> is fully transparent; construct with an RGB value alone for an opaque color.</param>
public readonly record struct RgbaColor(int Rgb, byte Alpha = 255) {
    /// <summary>Paints nothing.</summary>
    public static RgbaColor Transparent => default;

    /// <summary>An opaque color from its number, as <c>0xE8F5E9</c>. What takes the color refuses a number that is none.</summary>
    /// <param name="rgb">RGB, 0x000000–0xffffff.</param>
    public static implicit operator RgbaColor(int rgb) => new(rgb);

    /// <summary>Throws for a number that is no color.</summary>
    internal static void ThrowIfNone(RgbaColor color, string parameter) {
        ArgumentOutOfRangeException.ThrowIfNegative(color.Rgb, parameter);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(color.Rgb, 0xffffff, parameter);
    }

    /// <summary>Set on a theme's color that paints nothing (<c>none</c>, <c>transparent</c>): below it stands the color of what is behind, for contrast and mixing.</summary>
    internal const int Unpainted = 1 << 24;

    /// <summary>A theme's color with its opacity: one that paints nothing is transparent.</summary>
    internal RgbaColor Resolved => Rgb >> 24 == 1 ? new(Rgb & 0xffffff, 0) : this;

    /// <summary>A theme's color as RGB where it must paint, as text and the page do.</summary>
    internal static int Painted(int rgb) => rgb >> 24 == 1 ? rgb & 0xffffff : rgb;

    /// <summary>True when <see cref="Alpha"/> is 255.</summary>
    public bool IsOpaque => Alpha == 255;
}
