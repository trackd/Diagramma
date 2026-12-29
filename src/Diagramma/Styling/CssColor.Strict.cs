namespace Diagramma.Styling;

// The strict reader of a quadrant point's colors, kept beside the lenient one so that every color is read in one place.
internal static partial class CssColor {
    /// <summary>
    /// <c>#rgb</c> or <c>#rrggbb</c>, without alpha; where <paramref name="bareHex"/>, the <c>#</c> may be left out, as a
    /// quadrant point's colors are written.
    /// </summary>
    internal static bool TryOpaqueHex(ReadOnlySpan<char> value, bool bareHex, out int rgb) {
        rgb = 0;
        if (!value.IsEmpty && value[0] == '#')
            value = value[1..];
        else if (!bareHex)
            return false;
        if (value.Length is not (3 or 6) || !uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint hex))
            return false;
        rgb = value.Length == 3 ? ShortHex(hex >> 8, hex >> 4, hex) : (int)hex;
        return true;
    }
}
