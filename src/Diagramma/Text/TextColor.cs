namespace Diagramma;

/// <summary>An immutable RGB color, or the inherited terminal color. The default value inherits.</summary>
public readonly record struct TextColor {
    private readonly int _encoded;
    /// <summary>The colour as <c>0xRRGGBB</c>, or -1 for the terminal's own colour.</summary>
    public int Rgb => IsDefault ? -1 : Paint & 0xffffff;
    /// <summary>Whether this is the terminal's own colour, not one that was chosen.</summary>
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
    internal static TextColor FromInk(RgbaColor ink) =>
        new(ink.Alpha == 0 ? unchecked((int)0xff000000) : ((255 - ink.Alpha) << 24) | ink.Rgb);
    /// <summary>The opaque color seen where this one is drawn over <paramref name="ground"/>, white when that is not known.</summary>
    internal int Over(int ground) => Alpha == 255 ? Rgb : Layout.Themes.ThemeVariables.Mix(Rgb, ground < 0 ? 0xffffff : ground, Alpha / 255.0);

    /// <summary>An outline in the theme's gradient, <see cref="Rendering.PixelScene.GradientOutline"/>: for a pixel layout's strokes only.</summary>
    internal static TextColor GradientOutline => new(Rendering.PixelScene.GradientOutline);

    /// <summary>The terminal's own colour, which is also the default value.</summary>
    public static TextColor Default => default;
    /// <summary>Black, <c>#000000</c>.</summary>
    public static TextColor Black => new(0);
    /// <summary>White, <c>#FFFFFF</c>.</summary>
    public static TextColor White => new(0xffffff);
    /// <summary>Gray, <c>#808080</c>.</summary>
    public static TextColor Gray => new(0x808080);
    /// <summary>Red, <c>#FF0000</c>.</summary>
    public static TextColor Red => new(0xff0000);
    /// <summary>Green, <c>#008000</c>.</summary>
    public static TextColor Green => new(0x008000);
    /// <summary>Lime, <c>#00FF00</c>.</summary>
    public static TextColor Lime => new(0x00ff00);
    /// <summary>Blue, <c>#0000FF</c>.</summary>
    public static TextColor Blue => new(0x0000ff);
    /// <summary>Yellow, <c>#FFFF00</c>.</summary>
    public static TextColor Yellow => new(0xffff00);
    /// <summary>Cyan, <c>#00FFFF</c>.</summary>
    public static TextColor Cyan => new(0x00ffff);
    /// <summary>Magenta, <c>#FF00FF</c>.</summary>
    public static TextColor Magenta => new(0xff00ff);

    /// <summary>Makes a colour of its three parts, each 0 to 255.</summary>
    /// <param name="red">The red part.</param>
    /// <param name="green">The green part.</param>
    /// <param name="blue">The blue part.</param>
    public static TextColor FromRgb(byte red, byte green, byte blue) => new((red << 16) | (green << 8) | blue);
    /// <summary>Makes a colour of one number.</summary>
    /// <param name="rgb">The colour as <c>0xRRGGBB</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rgb"/> is below 0 or above <c>0xFFFFFF</c>.</exception>
    public static TextColor FromRgb(int rgb) {
        ArgumentOutOfRangeException.ThrowIfNegative(rgb);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rgb, 0xffffff);
        return new(rgb);
    }

    /// <inheritdoc cref="Of(int)"/>
    internal static TextColor Of(RgbaColor color) => Of(color.Rgb);

    /// <summary>A theme's color: as <see cref="FromRgb(int)"/>, and transparent for one that paints nothing (<see cref="RgbaColor.Unpainted"/>).</summary>
    internal static TextColor Of(int rgb) => rgb >> 24 == 1 ? FromInk(default) : FromRgb(rgb);

    /// <summary>Reads a colour: <c>#RGB</c>, <c>#RRGGBB</c> or <c>default</c>, in upper or lower case.</summary>
    /// <param name="value">The colour as text, without blanks around it.</param>
    /// <returns>The colour.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    /// <exception cref="FormatException">The text is none of these.</exception>
    public static TextColor Parse(string value) {
        ArgumentNullException.ThrowIfNull(value);
        return Parse(value.AsSpan());
    }
    /// <summary>Reads a colour: <c>#RGB</c>, <c>#RRGGBB</c> or <c>default</c>, in upper or lower case.</summary>
    /// <param name="value">The colour as text, without blanks around it.</param>
    /// <returns>The colour.</returns>
    /// <exception cref="FormatException">The text is none of these.</exception>
    public static TextColor Parse(ReadOnlySpan<char> value) => TryParse(value, out TextColor color)
        ? color : throw new FormatException("Expected #RGB, #RRGGBB, or default.");

    /// <summary>Reads a colour without throwing: <c>#RGB</c>, <c>#RRGGBB</c> or <c>default</c>, in upper or lower case.</summary>
    /// <param name="value">The colour as text, without blanks around it.</param>
    /// <param name="color">The colour, or <see cref="Default"/> when the text is none.</param>
    /// <returns>Whether the text is a colour.</returns>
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

    /// <summary>The colour as <c>#RRGGBB</c>, or <c>default</c>, which <see cref="Parse(string)"/> reads. A colour that is not opaque has its opacity after it, which <see cref="Parse(string)"/> refuses.</summary>
    public override string ToString() => IsDefault ? "default" : Alpha == 255 ? $"#{Rgb:X6}" : $"#{Rgb:X6}{Alpha:X2}";
}
