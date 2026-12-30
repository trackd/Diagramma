using System.Buffers;
using Diagramma.Rendering;
using Diagramma.Styling;

namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>
/// The properties and values Mermaid 13 keeps from a <c>style</c>, <c>classDef</c> or <c>linkStyle</c> statement
/// (core/src/svg/declarations.ts <c>checkStyle</c>, core/src/svg/style.ts <c>PROPERTIES</c>), and its font sizes.
/// </summary>
internal static class StyleValues {
    private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");
    private static readonly SearchValues<char> s_dashSeparators = SearchValues.Create(" \t\r\n\\,");

    /// <summary>
    /// The warning for a declaration Mermaid 13 drops: <see cref="DiagnosticCode.StylePropertyDropped"/> for a property it does
    /// not know, <see cref="DiagnosticCode.StyleValueDropped"/> for a value its property does not take, and null for one it keeps.
    /// </summary>
    internal static DiagnosticCode? Dropped(ReadOnlySpan<char> property, ReadOnlySpan<char> value) {
        const int longest = 17;
        if (property.Length > longest)
            return DiagnosticCode.StylePropertyDropped;
        Buffer32<char> buffer = default;
        Span<char> name = ((Span<char>)buffer)[..property.Length];
        property.ToLowerInvariant(name);
        bool? kept = name switch {
            "fill" or "stroke" => IsColor(value),
            "color" => StyleDirectives.StyleRegistry.Color(value, out TextColor ink) && ink.Alpha != 0,
            "stroke-width" or "rx" or "ry" or "stroke-dashoffset" => TryLength(value, out _, out _),
            "font-size" => TryFontSize(value, out _),
            "letter-spacing" => Is(value, "normal") || TryLength(value, out _, out _),
            "opacity" or "fill-opacity" or "stroke-opacity" => TryLength(value, out double opacity, out ReadOnlySpan<char> unit) && opacity >= 0
                && value[0] != '-' && unit is "" or "%",
            "stroke-dasharray" => IsDash(value),
            "font-weight" => Is(value, "normal") || Is(value, "bold") || Is(value, "bolder") || Is(value, "lighter") || Is(value, "initial")
                || value.Length == 3 && value[0] is >= '1' and <= '9' && value[1..] is "00",
            "font-style" => Is(value, "normal") || Is(value, "italic") || Is(value, "oblique") || Is(value, "initial"),
            "text-decoration" => IsDecoration(value),
            "font-family" => IsFamily(value),
            "stroke-linecap" => Is(value, "butt") || Is(value, "round") || Is(value, "square"),
            "stroke-linejoin" => Is(value, "miter") || Is(value, "round") || Is(value, "bevel"),
            "mix-blend-mode" => Is(value, "normal") || Is(value, "multiply"),
            _ => null,
        };
        return kept is null ? DiagnosticCode.StylePropertyDropped : kept.Value ? null : DiagnosticCode.StyleValueDropped;
    }

    /// <summary>A <c>mix-blend-mode</c> other than normal, the one property Mermaid 13 draws on a shape or line and this library does not.</summary>
    internal static bool IsBlend(ReadOnlySpan<char> property, ReadOnlySpan<char> value) => Is(property, "mix-blend-mode") && !Is(value, "normal");

    /// <summary>
    /// A <c>font-size</c> that labels cannot have: 0 or below, of the window (<c>vw</c>, <c>vh</c>), or 1000 px and more
    /// (<see cref="Rendering.SceneStyle.Font"/>). Mermaid 13 sizes the box for the inherited size and draws the letters at this one.
    /// </summary>
    internal static bool IsUnusableFontSize(ReadOnlySpan<char> property, ReadOnlySpan<char> value) => Is(property, "font-size")
        && TryFontSize(value, out float size) && (size >= 1000 || size == -1 && !(TryLength(value, out double number, out ReadOnlySpan<char> unit)
            && number > 0 && (unit is "%" || Is(unit, "em") || Is(unit, "ex") || Is(unit, "ch"))));

    /// <summary>
    /// Warns of each <c>font-size</c> in <c>em</c>, <c>ex</c>, <c>ch</c> or <c>%</c> that comes to 1000 px or more of the theme's
    /// <c>fontSize</c>, as <see cref="IsUnusableFontSize"/> does of a length: labels keep the size they had. <paramref name="theme"/> is
    /// null where the document's own theme is not read yet.
    /// </summary>
    internal static void WarnLargeFontSizes(MermaidDocument document, Layout.Themes.ThemeTokens? theme) {
        ReadOnlySpan<StyleDeclarationData> declarations = document.TableItems<StyleDeclarationData>();
        for (int i = 0; i < declarations.Length; i++) {
            SourceSpan value = declarations[i].Value;
            // A theme's own size is under 1000 px, so a multiple under 1 is never too large.
            if (!Is(document.Text(declarations[i].Property), "font-size") || !TryFontSize(document.Text(value), out float size) || size >= -1)
                continue;
            theme ??= ThemeReader.Apply(document, new Layout.LayoutSettings()).Theme?.Tokens ?? Layout.Themes.ThemeTokens.Classic;
            if (-size * theme.FontSize >= 1000)
                document.WarnOnce(value, DiagnosticCode.StyleValueDropped);
        }
    }

    /// <summary>
    /// A <c>font-size</c> as <see cref="Rendering.SceneStyle.FontSize"/> holds it (core/src/text/font-size.ts <c>fontSizePx</c>):
    /// pixels, or a negated multiple of the inherited size. A size Mermaid 13 keeps but cannot measure (<c>0</c>, a negative one,
    /// <c>vw</c> and <c>vh</c>) is the inherited size, -1; one it drops is false.
    /// </summary>
    internal static bool TryFontSize(ReadOnlySpan<char> value, out float size) {
        size = Is(value, "xx-small") ? 9 : Is(value, "x-small") ? 10 : Is(value, "small") ? 13 : Is(value, "medium") ? 16
            : Is(value, "large") ? 18 : Is(value, "x-large") ? 24 : Is(value, "xx-large") ? 32
            : Is(value, "smaller") ? -1 / 1.2f : Is(value, "larger") ? -1.2f : 0;
        if (size != 0)
            return true;
        if (!TryLength(value, out double number, out ReadOnlySpan<char> unit))
            return false;
        double read = unit.IsEmpty || Is(unit, "px") ? number : Is(unit, "pt") ? number * 4 / 3 : Is(unit, "pc") || Is(unit, "rem") ? number * 16
            : Is(unit, "in") ? number * 96 : Is(unit, "cm") ? number * 96 / 2.54 : Is(unit, "mm") ? number * 96 / 25.4
            : Is(unit, "em") ? -number : Is(unit, "ex") || Is(unit, "ch") ? -number / 2 : unit is "%" ? -number / 100 : 0;
        size = number > 0 && read != 0 ? (float)read : -1;
        return true;
    }

    /// <summary><c>-?digits[.digits][unit]</c>, at most ten digits each side (style.ts <c>RE_LENGTH</c>).</summary>
    private static bool TryLength(ReadOnlySpan<char> value, out double number, out ReadOnlySpan<char> unit) {
        number = 0;
        unit = default;
        ReadOnlySpan<char> digits = value.StartsWith('-') ? value[1..] : value;
        int whole = Digits(digits), end = whole;
        if (end < digits.Length && digits[end] == '.') {
            int fraction = Digits(digits[(end + 1)..]);
            if (fraction is 0 or > 10)
                return false;
            end += fraction + 1;
        }
        if (end == 0 || whole > 10)
            return false;
        unit = digits[end..];
        if (!(unit.IsEmpty || unit is "%" || Is(unit, "px") || Is(unit, "em") || Is(unit, "rem") || Is(unit, "ex") || Is(unit, "ch") || Is(unit, "pt")
            || Is(unit, "pc") || Is(unit, "cm") || Is(unit, "mm") || Is(unit, "in") || Is(unit, "vw") || Is(unit, "vh")))
            return false;
        return double.TryParse(value[..^unit.Length], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);
    }

    private static int Digits(ReadOnlySpan<char> text) {
        int end = text.IndexOfAnyExcept(s_digits);
        return end < 0 ? text.Length : end;
    }

    /// <summary>
    /// A color this library draws. Mermaid 13 also keeps <c>var()</c>, <c>light-dark()</c>, the CSS-wide keywords and the system
    /// colors, and leaves them to the browser; no PNG or terminal can resolve them, so they are reported and the theme's color stays.
    /// The color of a text also stays where the new one paints nothing.
    /// </summary>
    private static bool IsColor(ReadOnlySpan<char> value) => StyleDirectives.StyleRegistry.Color(value, out _);

    private static bool IsDash(ReadOnlySpan<char> value) {
        if (Is(value, "none"))
            return true;
        int count = 0;
        foreach (Range range in value.SplitAny(s_dashSeparators)) {
            ReadOnlySpan<char> part = value[range];
            if (part.IsEmpty)
                continue;
            if (++count > 32 || !TryLength(part, out _, out _))
                return false;
        }
        return count > 0;
    }

    private static bool IsDecoration(ReadOnlySpan<char> value) {
        if (Is(value, "initial") || Is(value, "unset"))
            return true;
        int count = 0;
        foreach (Range range in value.Split(' ')) {
            ReadOnlySpan<char> word = value[range];
            if (word.IsEmpty)
                continue;
            if (++count > 3 || !(Is(word, "none") || Is(word, "underline") || Is(word, "overline") || Is(word, "line-through")))
                return false;
        }
        return count > 0;
    }

    /// <summary>The lines a checked <c>text-decoration</c> draws; <c>none</c>, <c>initial</c> and <c>unset</c> draw none.</summary>
    internal static LabelDecoration Lines(ReadOnlySpan<char> value) {
        LabelDecoration lines = LabelDecoration.None;
        foreach (Range range in value.Split(' ')) {
            ReadOnlySpan<char> word = value[range];
            lines |= Is(word, "underline") ? LabelDecoration.Underline : Is(word, "line-through") ? LabelDecoration.Strikethrough
                : Is(word, "overline") ? LabelDecoration.Overline : LabelDecoration.None;
        }
        return lines;
    }

    private static bool IsFamily(ReadOnlySpan<char> value) {
        if (value.Length is 0 or > 200)
            return false;
        foreach (char c in value) {
            if (!char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c) && c is not (',' or '\'' or '"' or '_' or '.' or '-' or '\\'))
                return false;
        }
        return true;
    }

    private static bool Is(ReadOnlySpan<char> value, ReadOnlySpan<char> word) => value.Equals(word, StringComparison.OrdinalIgnoreCase);
}
