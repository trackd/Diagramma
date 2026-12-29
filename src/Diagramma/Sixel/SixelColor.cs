namespace Diagramma.Sixel;

/// <summary>An opaque 24-bit sRGB palette entry.</summary>
internal readonly record struct SixelColor(byte R, byte G, byte B) {
    public static SixelColor FromRgb(int rgb) => unchecked(new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}
