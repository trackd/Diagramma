using Diagramma.Styling;

namespace Diagramma;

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

    /// <summary>An opaque color from its red, green and blue.</summary>
    /// <param name="red">Red, 0 to 255.</param>
    /// <param name="green">Green, 0 to 255.</param>
    /// <param name="blue">Blue, 0 to 255.</param>
    public static RgbaColor FromRgb(byte red, byte green, byte blue) => new((red << 16) | (green << 8) | blue);

    /// <summary>
    /// Reads a color as a stylesheet writes it: <c>#rrggbb</c> or <c>#rgb</c>, with an opacity <c>#rrggbbaa</c> or <c>#rgba</c>, or a
    /// name, such as <c>steelblue</c> or <c>transparent</c>.
    /// </summary>
    /// <param name="text">The color, such as <c>#E8F5E9</c>.</param>
    /// <exception cref="FormatException"><paramref name="text"/> is not such a color.</exception>
    public static RgbaColor Parse(string text) {
        ArgumentNullException.ThrowIfNull(text);
        return TryParse(text, out RgbaColor color) ? color
            : throw new FormatException($"'{text}' is not a color. Write it as #rrggbb, such as #E8F5E9, or as a CSS name, such as steelblue.");
    }

    /// <summary>Reads a color as <see cref="Parse(string)"/> does.</summary>
    /// <param name="text">The color, such as <c>#E8F5E9</c>.</param>
    /// <param name="color">The color, or <see cref="Transparent"/> if <paramref name="text"/> is none.</param>
    /// <returns>False if <paramref name="text"/> is not a color.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out RgbaColor color) {
        if (CssColor.TryHex(text, out int rgb, out byte alpha)) {
            color = new(rgb, alpha);
            return true;
        }
        bool isName = CssColor.TryName(text, out rgb);
        color = isName ? new(rgb) : Transparent;
        return isName || text.Equals("transparent", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The color as <see cref="Parse(string)"/> reads it: <c>#E8F5E9</c>, with two more digits when it is not opaque.</summary>
    public override string ToString() => IsOpaque ? $"#{Rgb:X6}" : $"#{Rgb:X6}{Alpha:X2}";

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
