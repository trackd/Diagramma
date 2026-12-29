using System.Buffers;
using System.Collections.Frozen;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>
/// Mermaid 13's reading of a sequence <c>box</c> line (diagram-sequence <c>parseBoxData</c>): a leading
/// <c>rgb(…)</c>, <c>rgba(…)</c>, <c>hsl(…)</c>, <c>hsla(…)</c> or word is the colour when a browser would take it as
/// a CSS colour, and the rest is the title; otherwise the whole text is the title. Allocation-free.
/// </summary>
internal static class SequenceBoxColor {
    /// <summary>CSS named colours (both gray spellings), system colours and colour keywords.</summary>
    private static readonly FrozenSet<string> Words = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        "aliceblue", "antiquewhite", "aqua", "aquamarine", "azure", "beige", "bisque", "black", "blanchedalmond", "blue",
        "blueviolet", "brown", "burlywood", "cadetblue", "chartreuse", "chocolate", "coral", "cornflowerblue", "cornsilk",
        "crimson", "cyan", "darkblue", "darkcyan", "darkgoldenrod", "darkgray", "darkgrey", "darkgreen", "darkkhaki",
        "darkmagenta", "darkolivegreen", "darkorange", "darkorchid", "darkred", "darksalmon", "darkseagreen",
        "darkslateblue", "darkslategray", "darkslategrey", "darkturquoise", "darkviolet", "deeppink", "deepskyblue",
        "dimgray", "dimgrey", "dodgerblue", "firebrick", "floralwhite", "forestgreen", "fuchsia", "gainsboro",
        "ghostwhite", "gold", "goldenrod", "gray", "grey", "green", "greenyellow", "honeydew", "hotpink", "indianred",
        "indigo", "ivory", "khaki", "lavender", "lavenderblush", "lawngreen", "lemonchiffon", "lightblue", "lightcoral",
        "lightcyan", "lightgoldenrodyellow", "lightgray", "lightgrey", "lightgreen", "lightpink", "lightsalmon",
        "lightseagreen", "lightskyblue", "lightslategray", "lightslategrey", "lightsteelblue", "lightyellow", "lime",
        "limegreen", "linen", "magenta", "maroon", "mediumaquamarine", "mediumblue", "mediumorchid", "mediumpurple",
        "mediumseagreen", "mediumslateblue", "mediumspringgreen", "mediumturquoise", "mediumvioletred", "midnightblue",
        "mintcream", "mistyrose", "moccasin", "navajowhite", "navy", "oldlace", "olive", "olivedrab", "orange",
        "orangered", "orchid", "palegoldenrod", "palegreen", "paleturquoise", "palevioletred", "papayawhip", "peachpuff",
        "peru", "pink", "plum", "powderblue", "purple", "rebeccapurple", "red", "rosybrown", "royalblue", "saddlebrown",
        "salmon", "sandybrown", "seagreen", "seashell", "sienna", "silver", "skyblue", "slateblue", "slategray",
        "slategrey", "snow", "springgreen", "tan", "teal", "thistle", "turquoise", "violet", "wheat", "white",
        "whitesmoke", "yellow", "yellowgreen",
        "accentcolor", "accentcolortext", "activetext", "buttonborder", "buttonface", "buttontext", "canvas",
        "canvastext", "field", "fieldtext", "graytext", "highlight", "highlighttext", "linktext", "mark", "marktext",
        "selecteditem", "selecteditemtext", "visitedtext", "activeborder", "activecaption", "appworkspace", "background",
        "buttonhighlight", "buttonshadow", "captiontext", "inactiveborder", "inactivecaption", "inactivecaptiontext",
        "infobackground", "infotext", "menu", "menutext", "scrollbar", "threeddarkshadow", "threedface",
        "threedhighlight", "threedlightshadow", "threedshadow", "window", "windowframe", "windowtext",
        "transparent", "currentcolor", "inherit", "initial", "unset", "revert");

    private static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> WordLookup = Words.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>JavaScript's <c>\w</c>.</summary>
    private static readonly SearchValues<char> WordCharacters = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");

    /// <summary>The length of the colour that starts <paramref name="text"/>, or 0 when the whole text is the title.</summary>
    internal static int Length(ReadOnlySpan<char> text) {
        int split = -1;
        int name = text.StartsWith("rgba") || text.StartsWith("hsla") ? 4 : text.StartsWith("rgb") || text.StartsWith("hsl") ? 3 : 0;
        if (name > 0) {
            int open = name;
            while (open < text.Length && text[open] is ' ' or '\t')
                open++;
            int close = text.LastIndexOf(')');
            if (open < text.Length && text[open] == '(' && close > open)
                split = close + 1;
        }
        if (split < 0)
            split = text.IndexOfAnyExcept(WordCharacters) is var stop and >= 0 ? stop : text.Length;
        ReadOnlySpan<char> color = text[..split].Trim();
        return !color.IsEmpty && IsColor(color) ? split : 0;
    }

    /// <summary>What a browser's <c>CSS.supports('color', …)</c> answers for a word or a colour function.</summary>
    internal static bool IsColor(ReadOnlySpan<char> color) {
        if (WordLookup.Contains(color))
            return true;
        int open = color.IndexOf('(');
        if (open < 3 || color[^1] != ')')
            return false;
        ReadOnlySpan<char> function = color[..open];
        bool hsl = function.Equals("hsl", StringComparison.OrdinalIgnoreCase) || function.Equals("hsla", StringComparison.OrdinalIgnoreCase);
        if (!hsl && !function.Equals("rgb", StringComparison.OrdinalIgnoreCase) && !function.Equals("rgba", StringComparison.OrdinalIgnoreCase))
            return false;
        return Arguments(color[(open + 1)..^1].Trim(), hsl);
    }

    /// <summary>CSS Color 4 arguments: legacy (commas, no <c>none</c>) or modern (spaces and an optional <c>/ alpha</c>).</summary>
    private static bool Arguments(ReadOnlySpan<char> body, bool hsl) {
        Span<Range> parts = stackalloc Range[5];
        if (body.Contains(',')) {
            int count = body.Split(parts, ',');
            if (count is not (3 or 4))
                return false;
            if (count == 4 && !(Number(body[parts[3]].Trim()) || Percent(body[parts[3]].Trim())))
                return false;
            ReadOnlySpan<char> x = body[parts[0]].Trim(), y = body[parts[1]].Trim(), z = body[parts[2]].Trim();
            return hsl
                ? Angle(x) && Percent(y) && Percent(z)
                : (Number(x) && Number(y) && Number(z)) || (Percent(x) && Percent(y) && Percent(z));
        }

        int slash = body.IndexOf('/');
        ReadOnlySpan<char> main = slash < 0 ? body : body[..slash];
        if (slash >= 0) {
            ReadOnlySpan<char> alpha = body[(slash + 1)..];
            if (alpha.Contains('/') || !Value(alpha.Trim()))
                return false;
        }

        int values = main.Trim().SplitAny(parts, " \t\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (values != 3)
            return false;
        main = main.Trim();
        ReadOnlySpan<char> first = main[parts[0]];
        return (hsl ? first.Equals("none", StringComparison.OrdinalIgnoreCase) || Angle(first) : Value(first))
            && Value(main[parts[1]]) && Value(main[parts[2]]);
    }

    private static bool Value(ReadOnlySpan<char> text) => text.Equals("none", StringComparison.OrdinalIgnoreCase) || Number(text) || Percent(text);

    private static bool Percent(ReadOnlySpan<char> text) => text.EndsWith('%') && Number(text[..^1]);

    private static bool Angle(ReadOnlySpan<char> text) {
        foreach (string unit in (ReadOnlySpan<string>)["deg", "grad", "rad", "turn"]) {
            if (text.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
                return Number(text[..^unit.Length]);
        }
        return Number(text);
    }

    /// <summary><c>[+-]?(\d+(\.\d*)?|\.\d+)(e[+-]?\d+)?</c>.</summary>
    private static bool Number(ReadOnlySpan<char> text) {
        int at = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        int digits = Digits(text, ref at);
        if (at < text.Length && text[at] == '.') {
            at++;
            digits += Digits(text, ref at);
        }
        if (digits == 0)
            return false;
        if (at < text.Length && text[at] is 'e' or 'E') {
            at++;
            if (at < text.Length && text[at] is '+' or '-')
                at++;
            if (Digits(text, ref at) == 0)
                return false;
        }
        return at == text.Length;
    }

    private static int Digits(ReadOnlySpan<char> text, ref int at) {
        int start = at;
        while (at < text.Length && char.IsAsciiDigit(text[at]))
            at++;
        return at - start;
    }
}
