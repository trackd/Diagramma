namespace Diagramma.Styling;

/// <summary>
/// CSS Color 4 values as Mermaid's styles and themes accept them: names, hex, <c>rgb()</c>/<c>hsl()</c> with or without commas,
/// <c>hwb()</c>, Lab and LCH (plain and OK), <c>color()</c> and <c>color-mix()</c>.
/// </summary>
internal static partial class CssColor {
    private static readonly SearchValues<char> CssWhitespace = SearchValues.Create(" \t\r\n\f");
    private static readonly SearchValues<char> CssColorSeparators = SearchValues.Create(" \t\r\n\f/");
    private static readonly SearchValues<char> CssComma = SearchValues.Create(",");
    private static readonly SearchValues<char> LegacySeparators = SearchValues.Create(", /\t\r\n\f");

    /// <summary>Parses a CSS color; a missing alpha (<c>none</c>) reads as 0.</summary>
    internal static bool TryRead(ReadOnlySpan<char> value, out RgbaColor ink) {
        value = TrimCss(value);
        if (value.StartsWith("hwb(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("lab(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("lch(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("oklab(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("oklch(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("color(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("color-mix(", StringComparison.OrdinalIgnoreCase) ||
            ((value.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase) || value.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase)) &&
                value.Contains("none", StringComparison.OrdinalIgnoreCase)) ||
            ((value.StartsWith("hsl(", StringComparison.OrdinalIgnoreCase) || value.StartsWith("hsla(", StringComparison.OrdinalIgnoreCase)) &&
                (!value.Contains(',') || value.Contains("none", StringComparison.OrdinalIgnoreCase)))) {
            if (TryCssColor(value, 0, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color)) {
                ink = new RgbaColor((Channel(color.R) << 16) | (Channel(color.G) << 8) | Channel(color.B),
                    color.MissingAlpha ? (byte)0 : (byte)Math.Round(color.A * 255, MidpointRounding.AwayFromZero));
                return true;
            }
            ink = default;
            return false;
        }
        value = value.Trim();
        if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
            ink = new RgbaColor(0, 0);
            return true;
        }
        if (TryHex(value, out int rgb, out byte alpha)) {
            ink = new RgbaColor(rgb, alpha);
            return true;
        }
        int open = value.IndexOf('(');
        if (open > 0 && IsLegacyFunction(value[..open]))
            return TryFunctionalColor(value, open, out ink);
        ink = TryName(value, out rgb) ? new RgbaColor(rgb) : default;
        return ink != default;
    }

    /// <summary>
    /// A color as Mermaid's theme variables take it (khroma's reading): hex with or without alpha, a name, <c>transparent</c>,
    /// or <c>rgb()</c>/<c>rgba()</c>/<c>hsl()</c>/<c>hsla()</c> with commas, spaces or a slash in any mix. Alpha is unrounded.
    /// </summary>
    internal static bool TryReadComponents(ReadOnlySpan<char> text, out int rgb, out double alpha, out (double R, double G, double B) precise) {
        text = text.Trim();
        alpha = 1;
        precise = default;
        if (TryHex(text, out rgb, out byte hexAlpha)) {
            alpha = hexAlpha / 255.0;
            precise = Unit(rgb);
            return true;
        }
        if (text.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
            alpha = 0;
            return true;
        }
        int open = text.IndexOf('(');
        if (open > 0 && text[^1] == ')')
            return TryLegacyComponents(text, open, out rgb, out alpha, out precise) || TryModernComponents(text, out rgb, out alpha, out precise);
        if (!TryName(text, out rgb))
            return false;
        precise = Unit(rgb);
        return true;
    }

    /// <summary>The functions CSS has added to rgb and hsl, <c>hwb()</c> to <c>color-mix()</c>, which a style takes too (<see cref="TryRead"/>).</summary>
    private static bool TryModernComponents(ReadOnlySpan<char> text, out int rgb, out double alpha, out (double R, double G, double B) precise) {
        if (!TryCssColor(TrimCss(text), 0, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color)) {
            (rgb, alpha, precise) = (0, 1, default);
            return false;
        }
        precise = (color.R, color.G, color.B);
        rgb = (Channel(color.R) << 16) | (Channel(color.G) << 8) | Channel(color.B);
        alpha = color.MissingAlpha ? 0 : color.A;
        return true;
    }

    /// <summary>The RGB of an HSL color, hue in degrees and the others in percent, each channel from 0 to 1.</summary>
    internal static (double R, double G, double B) HslComponents(double h, double s, double l) {
        h /= 360;
        s /= 100;
        l /= 100;
        double q = l < 0.5 ? l * (1 + s) : l + s - (l * s), p = (2 * l) - q;
        return (Hue(h + (1 / 3.0)), Hue(h), Hue(h - (1 / 3.0)));

        double Hue(double t) {
            t = t < 0 ? t + 1 : t > 1 ? t - 1 : t;
            return s == 0 ? l : t < 1 / 6.0 ? p + ((q - p) * 6 * t) : t < 0.5 ? q : t < 2 / 3.0 ? p + ((q - p) * ((2 / 3.0) - t) * 6) : p;
        }
    }

    /// <summary>The 24-bit RGB of an HSL color; see <see cref="HslComponents"/>.</summary>
    internal static int HslRgb(double h, double s, double l) {
        (double r, double g, double b) = HslComponents(h, s, l);
        return (Channel(r) << 16) | (Channel(g) << 8) | Channel(b);
    }

    /// <summary><c>#rgb</c>, <c>#rgba</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c>.</summary>
    internal static bool TryHex(ReadOnlySpan<char> value, out int rgb, out byte alpha) {
        rgb = 0;
        alpha = 255;
        if (value.Length is not (4 or 5 or 7 or 9) || value[0] != '#' ||
            !uint.TryParse(value[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint hex)) {
            return false;
        }

        (rgb, alpha) = value.Length switch {
            4 => (ShortHex(hex >> 8, hex >> 4, hex), (byte)255),
            5 => (ShortHex(hex >> 12, hex >> 8, hex >> 4), (byte)((hex & 15) * 17)),
            7 => ((int)hex, (byte)255),
            _ => ((int)(hex >> 8), (byte)hex),
        };
        return true;
    }

    /// <summary>The RGB of a three-digit hex color, each digit doubled.</summary>
    private static int ShortHex(uint r, uint g, uint b) => (int)(((r & 15) * 0x110000) | ((g & 15) * 0x1100) | ((b & 15) * 0x11));

    private static bool IsLegacyFunction(ReadOnlySpan<char> name) =>
        name.Equals("rgb", StringComparison.OrdinalIgnoreCase) || name.Equals("rgba", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("hsl", StringComparison.OrdinalIgnoreCase) || name.Equals("hsla", StringComparison.OrdinalIgnoreCase);

    private static (double R, double G, double B) Unit(int rgb) => (((rgb >> 16) & 255) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0);

    /// <summary>The components of <c>rgb()</c>, <c>rgba()</c>, <c>hsl()</c> or <c>hsla()</c>, any separators, as khroma reads them.</summary>
    private static bool TryLegacyComponents(ReadOnlySpan<char> text, int open, out int rgb, out double alpha, out (double R, double G, double B) precise) {
        rgb = 0;
        alpha = 1;
        precise = default;
        ReadOnlySpan<char> name = text[..open];
        if (!IsLegacyFunction(name))
            return false;
        bool hsl = (name[0] | 0x20) == 'h';
        Span<double> parts = stackalloc double[4];
        parts[3] = 1;
        int count = 0;
        ReadOnlySpan<char> list = text[(open + 1)..^1];
        foreach (Range range in list.SplitAny(LegacySeparators)) {
            ReadOnlySpan<char> part = list[range].Trim();
            if (part.IsEmpty)
                continue;
            bool percent = part[^1] == '%';
            double huePeriod = 0;
            if (!percent && hsl && count == 0) {
                if (part.EndsWith("grad", StringComparison.OrdinalIgnoreCase)) {
                    huePeriod = 400;
                    part = part[..^4];
                }
                else if (part.EndsWith("turn", StringComparison.OrdinalIgnoreCase)) {
                    huePeriod = 1;
                    part = part[..^4];
                }
                else if (part.EndsWith("rad", StringComparison.OrdinalIgnoreCase)) {
                    huePeriod = 2 * Math.PI;
                    part = part[..^3];
                }
                else if (part.EndsWith("deg", StringComparison.OrdinalIgnoreCase)) {
                    part = part[..^3];
                }
            }
            if (percent)
                part = part[..^1];
            if (count == 4 || !double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out parts[count]) || !double.IsFinite(parts[count]))
                return false;
            if (huePeriod != 0)
                parts[count] = parts[count] % huePeriod * (360 / huePeriod);
            if (percent && count == 3)
                parts[3] /= 100;
            else if (percent && !hsl)
                parts[count] = parts[count] * 255 / 100;
            count++;
        }
        if (count < 3)
            return false;
        if (hsl) {
            precise = HslComponents(((parts[0] % 360) + 360) % 360, Math.Clamp(parts[1], 0, 100), Math.Clamp(parts[2], 0, 100));
            rgb = (Channel(precise.R) << 16) | (Channel(precise.G) << 8) | Channel(precise.B);
        }
        else {
            rgb = (Byte(parts[0]) << 16) | (Byte(parts[1]) << 8) | Byte(parts[2]);
            precise = (Math.Clamp(parts[0], 0, 255) / 255, Math.Clamp(parts[1], 0, 255) / 255, Math.Clamp(parts[2], 0, 255) / 255);
        }
        alpha = Math.Clamp(parts[3], 0, 1);
        return true;

        static int Byte(double value) {
            return (int)Math.Round(Math.Clamp(value, 0, 255), MidpointRounding.AwayFromZero);
        }
    }

    private static int Channel(double component) =>
        (int)Math.Round((Math.Clamp(component, 0, 1) * 255) + 1e-10, MidpointRounding.AwayFromZero);

    private static bool TryCssColor(ReadOnlySpan<char> value, int depth, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color) {
        color = default;
        value = TrimCss(value);
        if (depth >= 16 || value.IsEmpty)
            return false;
        if (value.StartsWith("lab(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("lch(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("oklab(", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("oklch(", StringComparison.OrdinalIgnoreCase)) {
            return TryLabColor(value, out color);
        }

        if (value.StartsWith("hwb(", StringComparison.OrdinalIgnoreCase))
            return TryHslOrHwb(value, hwb: true, standalone: depth == 0, out color);
        if ((value.StartsWith("hsl(", StringComparison.OrdinalIgnoreCase) ||
             value.StartsWith("hsla(", StringComparison.OrdinalIgnoreCase)) &&
            (!value.Contains(',') || value.Contains("none", StringComparison.OrdinalIgnoreCase))) {
            return TryHslOrHwb(value, hwb: false, standalone: depth == 0, out color);
        }

        if ((value.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase) ||
             value.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase)) &&
            value.Contains("none", StringComparison.OrdinalIgnoreCase)) {
            if (!value.EndsWith(")", StringComparison.Ordinal))
                return false;
            return TrySrgbComponents(value[(value.IndexOf('(') + 1)..^1], rgbUnits: true, out color);
        }
        if (value.StartsWith("color-mix(", StringComparison.OrdinalIgnoreCase)) {
            if (!value.EndsWith(")", StringComparison.Ordinal))
                return false;
            ReadOnlySpan<char> args = value[10..^1];
            int first = TopLevelComma(args);
            if (first < 0 || !SrgbPrelude(args[..first]))
                return false;
            ReadOnlySpan<char> rest = args[(first + 1)..];
            int second = TopLevelComma(rest);
            if (second < 0 || TopLevelComma(rest[(second + 1)..]) >= 0 ||
                !TryMixPart(rest[..second], depth + 1, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) left, out double? leftWeight) ||
                !TryMixPart(rest[(second + 1)..], depth + 1, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) right, out double? rightWeight)) {
                return false;
            }

            double a = leftWeight ?? (rightWeight is null ? 0.5 : 1 - rightWeight.Value);
            double b = rightWeight ?? (leftWeight is null ? 0.5 : 1 - leftWeight.Value);
            double total = a + b;
            if (total == 0) {
                a = b = 0.5;
            }
            else {
                a /= total;
                b /= total;
            }
            // Missing components inherit their counterpart; two missing components remain missing.
            bool missingAlpha = left.MissingAlpha && right.MissingAlpha;
            double leftAlpha = left.MissingAlpha && !right.MissingAlpha ? right.A : left.A;
            double rightAlpha = right.MissingAlpha && !left.MissingAlpha ? left.A : right.A;
            int missingChannels = left.MissingChannels & right.MissingChannels;
            double leftR = (left.MissingChannels & 1) != 0 ? right.R : left.R;
            double leftG = (left.MissingChannels & 2) != 0 ? right.G : left.G;
            double leftB = (left.MissingChannels & 4) != 0 ? right.B : left.B;
            double rightR = (right.MissingChannels & 1) != 0 ? left.R : right.R;
            double rightG = (right.MissingChannels & 2) != 0 ? left.G : right.G;
            double rightB = (right.MissingChannels & 4) != 0 ? left.B : right.B;
            if ((missingChannels & 1) != 0)
                leftR = rightR = 0;
            if ((missingChannels & 2) != 0)
                leftG = rightG = 0;
            if ((missingChannels & 4) != 0)
                leftB = rightB = 0;
            double alpha = (leftAlpha * a) + (rightAlpha * b);
            if (alpha == 0) {
                color = (0, 0, 0, 0, false, missingChannels);
                return true;
            }
            color = (((leftR * leftAlpha * a) + (rightR * rightAlpha * b)) / alpha,
                ((leftG * leftAlpha * a) + (rightG * rightAlpha * b)) / alpha,
                ((leftB * leftAlpha * a) + (rightB * rightAlpha * b)) / alpha,
                missingAlpha ? 1 : alpha * Math.Min(total, 1), missingAlpha, missingChannels);
            return true;
        }
        if (value.StartsWith("color(", StringComparison.OrdinalIgnoreCase)) {
            if (!value.EndsWith(")", StringComparison.Ordinal))
                return false;
            ReadOnlySpan<char> args = TrimCss(value[6..^1]);
            int space = args.IndexOfAny(" \t\r\n\f");
            if (space < 0 || !TrySrgbComponents(args[space..], rgbUnits: false, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) components))
                return false;
            return TryPredefinedColor(args[..space], components, out color);
        }
        if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
            color = (0, 0, 0, 0, false, 0);
            return true;
        }
        if (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]) || !TryRead(value, out RgbaColor ink))
            return false;
        if (TryReadComponents(value, out _, out double opacity, out (double R, double G, double B) precise)) {
            color = (precise.R, precise.G, precise.B, opacity, false, 0);
        }
        else {
            (double R, double G, double B) unit = Unit(ink.Rgb);
            color = (unit.R, unit.G, unit.B, ink.Alpha / 255.0, false, 0);
        }
        return true;
    }

    private static bool TrySrgbComponents(ReadOnlySpan<char> args, bool rgbUnits, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color) {
        color = default;
        if (args.Contains(','))
            return false;
        int slash = args.IndexOf('/');
        if (slash >= 0 && args[(slash + 1)..].Contains('/'))
            return false;
        ReadOnlySpan<char> channels = slash < 0 ? args : args[..slash];
        Span<double> values = stackalloc double[3];
        int count = 0, missingChannels = 0;
        foreach (Range range in channels.SplitAny(CssWhitespace)) {
            ReadOnlySpan<char> part = channels[range];
            if (part.IsEmpty)
                continue;
            if (count == 3)
                return false;
            if (part.Equals("none", StringComparison.OrdinalIgnoreCase)) {
                values[count] = 0;
                missingChannels |= 1 << count;
            }
            else {
                bool percent = part.EndsWith("%", StringComparison.Ordinal);
                if (!CssComponent(part, alpha: false, out double component))
                    return false;
                values[count] = rgbUnits ? Math.Clamp(percent ? component : component / 255, 0, 1) : component;
            }
            count++;
        }
        double alpha = 1;
        ReadOnlySpan<char> alphaPart = slash < 0 ? [] : TrimCss(args[(slash + 1)..]);
        bool missingAlpha = slash >= 0 && alphaPart.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (count != 3 || (slash >= 0 && !missingAlpha && !CssComponent(alphaPart, alpha: true, out alpha)))
            return false;
        color = (values[0], values[1], values[2], alpha, missingAlpha, missingChannels);
        return true;
    }

    private static bool TryPredefinedColor(ReadOnlySpan<char> space,
        (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) components,
        out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color) {
        color = default;
        if (space.Equals("srgb", StringComparison.OrdinalIgnoreCase)) {
            color = components;
            return true;
        }
        double r = components.R, g = components.G, b = components.B;
        if (!space.Equals("srgb-linear", StringComparison.OrdinalIgnoreCase)) {
            double x, y, z;
            bool d50 = false;
            if (space.Equals("display-p3", StringComparison.OrdinalIgnoreCase)) {
                r = SrgbInverse(r);
                g = SrgbInverse(g);
                b = SrgbInverse(b);
                x = (0.4865709486 * r) + (0.2656676932 * g) + (0.1982172852 * b);
                y = (0.2289745641 * r) + (0.6917385218 * g) + (0.0792869141 * b);
                z = (0.0451133819 * g) + (1.0439443689 * b);
            }
            else if (space.Equals("a98-rgb", StringComparison.OrdinalIgnoreCase)) {
                r = SignedPow(r, 563.0 / 256);
                g = SignedPow(g, 563.0 / 256);
                b = SignedPow(b, 563.0 / 256);
                x = (0.5767309 * r) + (0.1855540 * g) + (0.1881852 * b);
                y = (0.2973769 * r) + (0.6273491 * g) + (0.0752741 * b);
                z = (0.0270343 * r) + (0.0706872 * g) + (0.9911085 * b);
            }
            else if (space.Equals("prophoto-rgb", StringComparison.OrdinalIgnoreCase)) {
                r = ProphotoInverse(r);
                g = ProphotoInverse(g);
                b = ProphotoInverse(b);
                x = (0.7977666449 * r) + (0.1351812974 * g) + (0.0313477341 * b);
                y = (0.2880748288 * r) + (0.7118352342 * g) + (0.0000899369 * b);
                z = 0.8251046025 * b;
                d50 = true;
            }
            else if (space.Equals("rec2020", StringComparison.OrdinalIgnoreCase)) {
                r = Rec2020Inverse(r);
                g = Rec2020Inverse(g);
                b = Rec2020Inverse(b);
                x = (0.6369580483 * r) + (0.1446169036 * g) + (0.1688809752 * b);
                y = (0.2627002120 * r) + (0.6779980715 * g) + (0.0593017165 * b);
                z = (0.0280726930 * g) + (1.0609850577 * b);
            }
            else if (space.Equals("xyz", StringComparison.OrdinalIgnoreCase) ||
                     space.Equals("xyz-d65", StringComparison.OrdinalIgnoreCase)) {
                (x, y, z) = (r, g, b);
            }
            else if (space.Equals("xyz-d50", StringComparison.OrdinalIgnoreCase)) {
                (x, y, z) = (r, g, b);
                d50 = true;
            }
            else {
                return false;
            }

            if (d50)
                (x, y, z) = AdaptD50(x, y, z);
            (r, g, b) = LinearSrgb(x, y, z);
        }
        r = SrgbTransfer(r);
        g = SrgbTransfer(g);
        b = SrgbTransfer(b);
        if (!double.IsFinite(r) || !double.IsFinite(g) || !double.IsFinite(b))
            return false;
        color = (r, g, b, components.A, components.MissingAlpha, components.MissingChannels);
        return true;
    }

    private static double SignedPow(double value, double exponent) =>
        Math.CopySign(Math.Pow(Math.Abs(value), exponent), value);

    private static double SrgbInverse(double value) =>
        Math.Abs(value) <= 0.04045 ? value / 12.92 :
            Math.CopySign(Math.Pow((Math.Abs(value) + 0.055) / 1.055, 2.4), value);

    private static double ProphotoInverse(double value) =>
        Math.Abs(value) <= 16.0 / 512 ? value / 16 : SignedPow(value, 1.8);

    private static double Rec2020Inverse(double value) {
        const double alpha = 1.09929682680944, beta = 0.0180539685108;
        return Math.Abs(value) < beta * 4.5 ? value / 4.5 :
            Math.CopySign(Math.Pow((Math.Abs(value) + alpha - 1) / alpha, 1 / 0.45), value);
    }

    private static (double X, double Y, double Z) AdaptD50(double x, double y, double z) =>
        ((0.9555766 * x) - (0.0230393 * y) + (0.0631636 * z),
         (-0.0282895 * x) + (1.0099416 * y) + (0.0210077 * z),
         (0.0122982 * x) - (0.0204830 * y) + (1.3299098 * z));

    private static (double R, double G, double B) LinearSrgb(double x, double y, double z) =>
        ((3.2409699419 * x) - (1.5373831776 * y) - (0.4986107603 * z),
         (-0.9692436363 * x) + (1.8759675015 * y) + (0.0415550574 * z),
         (0.0556300797 * x) - (0.2039769589 * y) + (1.0569715142 * z));

    private static bool TryLabColor(ReadOnlySpan<char> value, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color) {
        color = default;
        if (!value.EndsWith(")", StringComparison.Ordinal))
            return false;
        int open = value.IndexOf('(');
        bool ok = value[..open].StartsWith("ok", StringComparison.OrdinalIgnoreCase);
        bool polar = value[..open].EndsWith("lch", StringComparison.OrdinalIgnoreCase);
        ReadOnlySpan<char> args = value[(open + 1)..^1];
        if (args.Contains(','))
            return false;
        int slash = args.IndexOf('/');
        if (slash >= 0 && args[(slash + 1)..].Contains('/'))
            return false;
        ReadOnlySpan<char> channels = slash < 0 ? args : args[..slash];
        Span<double> parts = stackalloc double[3];
        int count = 0, missing = 0;
        foreach (Range range in channels.SplitAny(CssWhitespace)) {
            ReadOnlySpan<char> part = channels[range];
            if (part.IsEmpty)
                continue;
            if (count == 3)
                return false;
            if (part.Equals("none", StringComparison.OrdinalIgnoreCase)) {
                parts[count++] = 0;
                missing++;
                continue;
            }
            if (polar && count == 2) {
                if (!TryCssHue(part, out parts[count]))
                    return false;
            }
            else {
                bool percent = part.EndsWith("%", StringComparison.Ordinal);
                if (percent)
                    part = part[..^1];
                if (!CssNumber(part, out double component))
                    return false;
                double scale = count == 0 ? (ok ? 1 : 100) : ok ? 0.4 : polar ? 150 : 125;
                parts[count] = percent ? component / 100 * scale : component;
            }
            count++;
        }
        double alpha = 1;
        ReadOnlySpan<char> alphaPart = slash < 0 ? [] : TrimCss(args[(slash + 1)..]);
        bool missingAlpha = slash >= 0 && alphaPart.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (count != 3 || (slash >= 0 && !missingAlpha && !CssComponent(alphaPart, alpha: true, out alpha)))
            return false;
        double lightness = Math.Clamp(parts[0], 0, ok ? 1 : 100);
        double a = parts[1], b = parts[2];
        if (polar) {
            double angle = parts[2] * Math.PI / 180;
            double chroma = Math.Max(parts[1], 0);
            a = chroma * Math.Cos(angle);
            b = chroma * Math.Sin(angle);
        }
        double r, g, blue;
        if (ok) {
            double l = lightness + (0.3963377774 * a) + (0.2158037573 * b);
            double m = lightness - (0.1055613458 * a) - (0.0638541728 * b);
            double s = lightness - (0.0894841775 * a) - (1.2914855480 * b);
            l = l * l * l;
            m = m * m * m;
            s = s * s * s;
            r = (4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s);
            g = (-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s);
            blue = (-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s);
        }
        else {
            // CSS Color 4 converts Lab's D50 reference white to D65 before sRGB.
            double fy = (lightness + 16) / 116;
            double x = 0.96422 * LabInverse(fy + (a / 500));
            double y = LabInverse(fy);
            double z = 0.82521 * LabInverse(fy - (b / 200));
            (x, y, z) = AdaptD50(x, y, z);
            (r, g, blue) = LinearSrgb(x, y, z);
        }
        r = SrgbTransfer(r);
        g = SrgbTransfer(g);
        blue = SrgbTransfer(blue);
        if (!double.IsFinite(r) || !double.IsFinite(g) || !double.IsFinite(blue))
            return false;
        color = (r, g, blue, alpha, missingAlpha, missing == 3 ? 7 : 0);
        return true;
    }

    private static double LabInverse(double component) {
        const double delta = 6.0 / 29;
        return component > delta ? component * component * component : 3 * delta * delta * (component - (4.0 / 29));
    }

    private static double SrgbTransfer(double component) =>
        Math.Abs(component) <= 0.0031308 ? 12.92 * component :
            Math.CopySign((1.055 * Math.Pow(Math.Abs(component), 1 / 2.4)) - 0.055, component);

    private static bool TryCssHue(ReadOnlySpan<char> part, out double degrees) {
        double period = 360;
        if (part.EndsWith("grad", StringComparison.OrdinalIgnoreCase)) {
            period = 400;
            part = part[..^4];
        }
        else if (part.EndsWith("turn", StringComparison.OrdinalIgnoreCase)) {
            period = 1;
            part = part[..^4];
        }
        else if (part.EndsWith("rad", StringComparison.OrdinalIgnoreCase)) {
            period = 2 * Math.PI;
            part = part[..^3];
        }
        else if (part.EndsWith("deg", StringComparison.OrdinalIgnoreCase)) {
            part = part[..^3];
        }

        if (!CssNumber(part, out double hue)) {
            degrees = 0;
            return false;
        }
        degrees = ((hue % period) + period) % period * (360 / period);
        return true;
    }

    private static bool TryHslOrHwb(ReadOnlySpan<char> value, bool hwb, bool standalone, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color) {
        color = default;
        if (!value.EndsWith(")", StringComparison.Ordinal))
            return false;
        ReadOnlySpan<char> args = value[(value.IndexOf('(') + 1)..^1];
        if (args.Contains(','))
            return false;
        int slash = args.IndexOf('/');
        if (slash >= 0 && args[(slash + 1)..].Contains('/'))
            return false;
        ReadOnlySpan<char> channels = slash < 0 ? args : args[..slash];
        Span<double> parts = stackalloc double[3];
        int count = 0, missing = 0;
        foreach (Range range in channels.SplitAny(CssWhitespace)) {
            ReadOnlySpan<char> part = channels[range];
            if (part.IsEmpty)
                continue;
            if (count == 3)
                return false;
            if (part.Equals("none", StringComparison.OrdinalIgnoreCase)) {
                parts[count++] = 0;
                missing++;
                continue;
            }
            if (count == 0) {
                if (!TryCssHue(part, out parts[count]))
                    return false;
            }
            else {
                if (part.EndsWith("%", StringComparison.Ordinal))
                    part = part[..^1];
                if (!CssNumber(part, out double component))
                    return false;
                parts[count] = hwb ? Math.Max(component / 100, 0) : Math.Max(component, 0);
            }
            count++;
        }
        double alpha = 1;
        ReadOnlySpan<char> alphaPart = slash < 0 ? [] : TrimCss(args[(slash + 1)..]);
        bool missingAlpha = slash >= 0 && alphaPart.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (count != 3 || (slash >= 0 && !missingAlpha && !CssComponent(alphaPart, alpha: true, out alpha)))
            return false;
        int missingChannels = missing == 3 ? 7 : 0;
        if (!hwb) {
            // Standalone resolved HSL clamps here; color-mix and missing components retain out-of-gamut values.
            if (standalone && missing == 0 && !missingAlpha) {
                parts[1] = Math.Min(parts[1], 100);
                parts[2] = Math.Min(parts[2], 100);
            }
            (double R, double G, double B) rgb = HslComponents(parts[0], parts[1], parts[2]);
            color = (rgb.R, rgb.G, rgb.B, alpha, missingAlpha, missingChannels);
            return true;
        }
        double white = parts[1], black = parts[2], total = white + black;
        if (total >= 1) {
            double gray = white / total;
            color = (gray, gray, gray, alpha, missingAlpha, missingChannels);
            return true;
        }
        (double R, double G, double B) hueColor = HslComponents(parts[0], 100, 50);
        double factor = 1 - total;
        color = ((hueColor.R * factor) + white, (hueColor.G * factor) + white, (hueColor.B * factor) + white, alpha, missingAlpha, missingChannels);
        return true;
    }

    private static bool TryMixPart(ReadOnlySpan<char> part, int depth, out (double R, double G, double B, double A, bool MissingAlpha, int MissingChannels) color, out double? weight) {
        part = TrimCss(part);
        weight = null;
        int firstSpace = part.IndexOfAny(" \t\r\n\f");
        if (firstSpace > 0 && part[..firstSpace].EndsWith("%", StringComparison.Ordinal) &&
            CssNumber(part[..(firstSpace - 1)], out double prefixPercent)) {
            if (prefixPercent is < 0 or > 100) {
                color = default;
                return false;
            }
            weight = prefixPercent / 100;
            part = TrimCss(part[firstSpace..]);
        }
        if (part.EndsWith("%", StringComparison.Ordinal)) {
            int at = part.Length - 1;
            while (at > 0 && !IsCssSpace(part[at - 1]))
                at--;
            if (weight.HasValue || at == 0 || !CssNumber(part[at..^1], out double percent) || percent is < 0 or > 100) {
                color = default;
                return false;
            }
            weight = percent / 100;
            part = TrimCss(part[..at]);
        }
        return TryCssColor(part, depth, out color);
    }

    private static int TopLevelComma(ReadOnlySpan<char> text) {
        int depth = 0;
        for (int i = 0; i < text.Length; i++) {
            if (text[i] == '(')
                depth++;
            else if (text[i] == ')')
                depth--;
            else if (text[i] == ',' && depth == 0)
                return i;
            if (depth < 0)
                return -1;
        }
        return -1;
    }

    private static bool SrgbPrelude(ReadOnlySpan<char> text) {
        text = TrimCss(text);
        if (text.Length < 3 || !text[..2].Equals("in", StringComparison.OrdinalIgnoreCase) || !IsCssSpace(text[2]))
            return false;
        return TrimCss(text[2..]).Equals("srgb", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCssSpace(char value) => value is ' ' or '\t' or '\r' or '\n' or '\f';

    private static ReadOnlySpan<char> TrimCss(ReadOnlySpan<char> value) {
        int start = 0, end = value.Length;
        while (start < end && IsCssSpace(value[start]))
            start++;
        while (end > start && IsCssSpace(value[end - 1]))
            end--;
        return value[start..end];
    }

    private static bool CssComponent(ReadOnlySpan<char> part, bool alpha, out double value) {
        bool percent = part.EndsWith("%", StringComparison.Ordinal);
        if (percent)
            part = part[..^1];
        if (!CssNumber(part, out value))
            return false;
        value = percent ? value / 100 : value;
        if (alpha)
            value = Math.Clamp(value, 0, 1);
        return true;
    }

    private static bool CssNumber(ReadOnlySpan<char> text, out double value) {
        value = 0;
        int at = 0;
        if (at < text.Length && text[at] is '+' or '-')
            at++;
        int digits = at;
        while (at < text.Length && char.IsAsciiDigit(text[at]))
            at++;
        bool hasDigits = at > digits;
        if (at < text.Length && text[at] == '.') {
            int fraction = ++at;
            while (at < text.Length && char.IsAsciiDigit(text[at]))
                at++;
            if (at == fraction)
                return false;
            hasDigits = true;
        }
        if (!hasDigits)
            return false;
        if (at < text.Length && text[at] is 'e' or 'E') {
            at++;
            if (at < text.Length && text[at] is '+' or '-')
                at++;
            int exponent = at;
            while (at < text.Length && char.IsAsciiDigit(text[at]))
                at++;
            if (at == exponent)
                return false;
        }
        return at == text.Length &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    private static bool TryFunctionalColor(ReadOnlySpan<char> value, int open, out RgbaColor ink) {
        ink = default;
        if (!value.EndsWith(")", StringComparison.Ordinal))
            return false;
        bool hsl = char.ToLowerInvariant(value[0]) == 'h';
        ReadOnlySpan<char> args = value[(open + 1)..^1];
        bool comma = args.Contains(',');
        int slash = args.IndexOf('/');
        if ((comma && slash >= 0) || (slash >= 0 && args[(slash + 1)..].Contains('/')))
            return false;
        int count = 0, beforeSlash = 0;
        bool? rgbPercent = null;
        foreach (Range range in args.SplitAny(comma ? CssComma : CssColorSeparators)) {
            ReadOnlySpan<char> part = TrimCss(args[range]);
            if (part.IsEmpty) {
                if (comma)
                    return false;
                continue;
            }
            if (count > 3)
                return false;
            if (slash < 0 || range.Start.Value < slash)
                beforeSlash++;
            bool percent = part.EndsWith("%", StringComparison.Ordinal);
            if (comma && !hsl && count < 3) {
                if (rgbPercent is not null && rgbPercent != percent)
                    return false;
                rgbPercent = percent;
            }
            if (hsl && ((count is 1 or 2 && !percent) || (count == 0 && percent)))
                return false;
            if (percent) {
                part = part[..^1];
            }
            else if (hsl && count == 0) {
                if (part.EndsWith("grad", StringComparison.OrdinalIgnoreCase) || part.EndsWith("turn", StringComparison.OrdinalIgnoreCase))
                    part = part[..^4];
                else if (part.EndsWith("deg", StringComparison.OrdinalIgnoreCase) || part.EndsWith("rad", StringComparison.OrdinalIgnoreCase))
                    part = part[..^3];
            }
            if (!CssNumber(part, out _))
                return false;
            count++;
        }
        if (count is < 3 or > 4 || (slash >= 0 && (beforeSlash != 3 || count != 4)) ||
            (!comma && slash < 0 && count != 3)) {
            return false;
        }

        if (!TryLegacyComponents(value, open, out int rgb, out double alpha, out _))
            return false;
        ink = new RgbaColor(rgb, (byte)Math.Round(alpha * 255, MidpointRounding.AwayFromZero));
        return true;
    }
}
