namespace Diagramma.Text;

/// <summary>An immutable RGB color, or the inherited terminal color. The default value inherits.</summary>
public readonly record struct TextColor {
    private readonly int _encoded;
    public int Rgb => IsDefault ? -1 : Paint & 0xffffff;
    /// <summary>True when it is default.</summary>
    public bool IsDefault => _encoded == 0;
    private TextColor(int paint) {
        _encoded = unchecked(paint + 1);
    }

    /// <summary>
    /// The color with its opacity, as a <see cref="Rendering.PixelScene"/> takes it: <c>255 - alpha</c> above the 24 bits of
    /// <see cref="Rgb"/>, so an opaque color is its RGB. A transparent one is always <c>0xff000000</c>, and the default is -1.
    /// </summary>
    internal int Paint => unchecked(_encoded - 1);
    /// <summary>The opacity an author's style gave the color; 255 for every color made from RGB alone.</summary>
    internal byte Alpha => IsDefault ? (byte)255 : unchecked((byte)~(Paint >> 24));
    /// <summary>The color without its opacity, which a terminal cell does not have.</summary>
    internal TextColor Opaque => (uint)_encoded <= 0x1000000 ? this : new(Rgb);
    internal static TextColor FromInk(Rendering.RgbaColor ink) =>
        new(ink.Alpha == 0 ? unchecked((int)0xff000000) : ((255 - ink.Alpha) << 24) | ink.Rgb);
    /// <summary>The opaque color seen where this one is drawn over <paramref name="ground"/>, white when that is not known.</summary>
    internal int Over(int ground) => Alpha == 255 ? Rgb : Layout.ThemeVariables.Mix(Rgb, ground < 0 ? 0xffffff : ground, Alpha / 255.0);

    /// <summary>An outline in the theme's gradient, <see cref="Rendering.PixelScene.GradientOutline"/>: for a pixel layout's strokes only.</summary>
    internal static TextColor GradientOutline => new(Rendering.PixelScene.GradientOutline);

    public static TextColor Default => default;
    public static TextColor Black => new(0);
    public static TextColor White => new(0xffffff);
    public static TextColor Gray => new(0x808080);
    public static TextColor Red => new(0xff0000);
    public static TextColor Green => new(0x008000);
    public static TextColor Lime => new(0x00ff00);
    public static TextColor Blue => new(0x0000ff);
    public static TextColor Yellow => new(0xffff00);
    public static TextColor Cyan => new(0x00ffff);
    public static TextColor Magenta => new(0xff00ff);

    public static TextColor FromRgb(byte red, byte green, byte blue) => new((red << 16) | (green << 8) | blue);
    public static TextColor FromRgb(int rgb) {
        ArgumentOutOfRangeException.ThrowIfNegative(rgb);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rgb, 0xffffff);
        return new(rgb);
    }

    /// <summary>A theme's color: as <see cref="FromRgb(int)"/>, and transparent for one that paints nothing (<see cref="Rendering.RgbaColor.Unpainted"/>).</summary>
    internal static TextColor Of(int rgb) => rgb >> 24 == 1 ? FromInk(default) : FromRgb(rgb);

    /// <summary>Accepts #RGB, #RRGGBB, or default. Parsing is independent of culture.</summary>
    public static TextColor Parse(string value) {
        ArgumentNullException.ThrowIfNull(value);
        return Parse(value.AsSpan());
    }
    public static TextColor Parse(ReadOnlySpan<char> value) => TryParse(value, out TextColor color)
        ? color : throw new FormatException("Expected #RGB, #RRGGBB, or default.");

    public static bool TryParse(ReadOnlySpan<char> value, out TextColor color) {
        color = default;
        if (value.Equals("default", StringComparison.OrdinalIgnoreCase))
            return true;
        if (value.IsEmpty || value[0] != '#')
            return false;
        value = value[1..];
        if (value.Length is not (3 or 6) || !int.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
            return false;
        if (value.Length == 3)
            rgb = (((rgb >> 8) & 15) * 0x110000) | (((rgb >> 4) & 15) * 0x1100) | ((rgb & 15) * 0x11);
        color = new(rgb);
        return true;
    }

    public override string ToString() => IsDefault ? "default" : Alpha == 255 ? $"#{Rgb:X6}" : $"#{Rgb:X6}{Alpha:X2}";
}
