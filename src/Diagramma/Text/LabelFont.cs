namespace Diagramma;

/// <summary>Which advance table <see cref="LabelFont"/> measures with.</summary>
public enum LabelFontKind : byte {
    /// <summary>A proportional sans serif with Arial's advances (Helvetica and Liberation Sans share them).</summary>
    Sans,
    /// <summary>A monospace font: 0.6 em per terminal cell, so wide characters take 1.2 em.</summary>
    Monospace,
    /// <summary>Trebuchet MS, with the advances of Mermaid 13's <c>mermaid/fonts/trebuchet-ms.json</c>.</summary>
    Trebuchet,
    /// <summary>Verdana, with the advances of Mermaid 13's <c>mermaid/fonts/verdana.json</c>.</summary>
    Verdana,
    /// <summary>Recursive, the redux themes' font, with the advances of Mermaid 13's <c>mermaid/fonts/recursive.json</c>.</summary>
    Recursive,
}

/// <summary>
/// The font of the labels: its size, and how wide its letters are. The library measures with tables of its own and not with the fonts of the
/// machine, so a drawing is the same everywhere. Give a <see cref="Face"/> to use a font of your own.
/// </summary>
/// <remarks>
/// An SVG names <see cref="Family"/>, which the browser draws with. The tables know the widths of the letters of western Europe, for
/// <see cref="LabelFontKind.Sans"/> also those of other letters in the built-in font. Any other character has an average width.
/// </remarks>
public readonly record struct LabelFont {
    /// <summary>
    /// The CSS family for <see cref="LabelFontKind.Sans"/>: Mermaid 13's default stack, Arimo and the fonts that share
    /// Arial's advances.
    /// </summary>
    public static string SansFamily => SansStack;
    /// <summary>The CSS family for <see cref="LabelFontKind.Trebuchet"/>: Trebuchet MS, then <see cref="SansFamily"/>.</summary>
    public static string TrebuchetFamily => TrebuchetStack;
    /// <summary>The CSS family for <see cref="LabelFontKind.Verdana"/>: Verdana, then <see cref="SansFamily"/>.</summary>
    public static string VerdanaFamily => VerdanaStack;
    /// <summary>The CSS family for <see cref="LabelFontKind.Recursive"/>: Mermaid 13's redux stack, Recursive, then <see cref="SansFamily"/>.</summary>
    public static string RecursiveFamily => RecursiveStack;
    /// <summary>The CSS family for <see cref="LabelFontKind.Monospace"/>.</summary>
    public static string MonospaceFamily => MonospaceStack;

    // The same as constants, for what needs one; a public constant would be baked into its callers.
    internal const string SansStack = "Arimo, Arial, \"Liberation Sans\", Helvetica, sans-serif";
    internal const string TrebuchetStack = "\"Trebuchet MS\", " + SansStack;
    internal const string VerdanaStack = "Verdana, " + SansStack;
    internal const string RecursiveStack = "\"Recursive Variable\", Recursive, " + SansStack;
    internal const string MonospaceStack = "ui-monospace, Consolas, \"Liberation Mono\", monospace";

    /// <summary>
    /// Advance in 1/1000 em of a one-cell character the embedded font lacks, such as <c>♥</c> or a box-drawing one: Arimo's mean a–z
    /// advance, regular and bold, as Mermaid 13 measures a character no table has (core/src/text/table.ts <c>other</c>).
    /// </summary>
    internal const int FallbackAdvance = 489, FallbackAdvanceBold = 539;
    /// <summary>Advance in 1/1000 em of a character outside Latin-1 that takes two terminal cells (CJK, most emoji).</summary>
    internal const int WideAdvance = 1000;

    /// <summary>Creates a 16 pixel sans serif font, Mermaid's default label size.</summary>
    public LabelFont() {
    }

    /// <summary>The advance table.</summary>
    public LabelFontKind Kind { get; init; }
    /// <summary>The size's bits, apart from those of 16: a font that nobody made has that size, and 0, which hides a text, stays 0.</summary>
    private readonly int _size;

    /// <summary>The em size in pixels, 1–256; 16, Mermaid's own, where none is given.</summary>
    public float Size {
        get => BitConverter.Int32BitsToSingle(_size ^ BitConverter.SingleToInt32Bits(16));
        init => _size = BitConverter.SingleToInt32Bits(value) ^ BitConverter.SingleToInt32Bits(16);
    }
    /// <summary>
    /// The distance between baselines of consecutive lines: the face's hhea ascent, descent and line gap, as Mermaid 13
    /// measures lines. 1.15 em for the sans face, 1.133 em for the monospace one (Courier New's), 1.161 em for Trebuchet MS, 1.215 em for Verdana and
    /// 1.2 em for Recursive.
    /// </summary>
    public float LineHeight => Size * Kind switch {
        LabelFontKind.Trebuchet => LabelFontTables.TrebuchetLineHeight,
        LabelFontKind.Verdana => LabelFontTables.VerdanaLineHeight,
        LabelFontKind.Recursive => LabelFontTables.RecursiveLineHeight,
        LabelFontKind.Monospace => 1.133f,
        _ => 1.15f,
    };
    /// <summary>The face's hhea ascent in pixels: 0.905 em for the sans face (Arimo's).</summary>
    internal float Ascent => Size * Kind switch {
        LabelFontKind.Trebuchet => LabelFontTables.TrebuchetAscent,
        LabelFontKind.Verdana => LabelFontTables.VerdanaAscent,
        LabelFontKind.Recursive => LabelFontTables.RecursiveAscent,
        LabelFontKind.Monospace => 0.833f,
        _ => 0.905f,
    };
    /// <summary>The CSS font-family of the host face, or the embedded font's metric-compatible family.</summary>
    public string Family => AuthoredFamily ?? Face?.Family ?? KindFamily(Kind);
    /// <summary>Optional host face; null uses the deterministic embedded-font metrics and rasterizer.</summary>
    public ILabelFontFace? Face { get; init; }
    // A document's own family list that neither a host face nor a built-in table answers, as the SVG names it: Mermaid 13
    // writes the authored family and measures it with the default table (core/src/text/table.ts). The list ends in the
    // embedded fallback's stack, which measures and rasterizes it. Null names the face's or the kind's family.
    internal string? AuthoredFamily { get; init; }
    /// <summary>
    /// A CSS weight the author sets that is neither regular nor bold, 1 to 1000, which SVG output names; zero for none. Text is measured
    /// and rasterized regular below 600 and bold from there, the two faces there are.
    /// </summary>
    internal ushort Weight { get; init; }
    /// <summary>Room after each character in pixels that a style asks for (CSS <c>letter-spacing</c>); every measure includes it.</summary>
    internal float LetterSpacing { get; init; }

    internal static string KindFamily(LabelFontKind kind) => kind switch {
        LabelFontKind.Monospace => MonospaceFamily,
        LabelFontKind.Trebuchet => TrebuchetFamily,
        LabelFontKind.Verdana => VerdanaFamily,
        LabelFontKind.Recursive => RecursiveFamily,
        _ => SansFamily,
    };

    /// <summary>The width of one line of text in pixels. Line breaks are not interpreted; split lines first.</summary>
    public float Measure(ReadOnlySpan<char> text) => Measure(text, false);

    /// <summary>
    /// The width of <paramref name="text"/> drawn with <paramref name="letterSpacing"/> after each of its characters (code
    /// points), as CSS <c>letter-spacing</c> draws it and as Mermaid 13 measures it (diagram-eventmodeling layout.ts <c>spaced</c>).
    /// </summary>
    internal float Measure(ReadOnlySpan<char> text, bool bold, float letterSpacing) =>
        letterSpacing == 0 ? Measure(text, bold) : Measure(text, bold) + (Characters(text) * letterSpacing);

    /// <summary>How many characters (code points) <paramref name="text"/> has, which letter spacing follows each of.</summary>
    internal static int Characters(ReadOnlySpan<char> text) {
        int count = 0;
        for (int i = 0; i < text.Length; i++)
            if (!char.IsLowSurrogate(text[i]) || i == 0 || !char.IsHighSurrogate(text[i - 1]))
                count++;
        return count;
    }

    /// <summary>The width of one line at the requested weight in pixels.</summary>
    public float Measure(ReadOnlySpan<char> text, bool bold) => Measure(text, bold ? LabelDecoration.Bold : LabelDecoration.None);

    /// <summary>The width of one line in pixels, in the style <paramref name="decoration"/> gives it: a host face may have its own italics, the embedded fonts have not.</summary>
    internal float Measure(ReadOnlySpan<char> text, LabelDecoration decoration) =>
        LetterSpacing == 0 ? MeasureGlyphs(text, decoration) : MathF.Max(0, MeasureGlyphs(text, decoration) + (Characters(text) * LetterSpacing));

    private float MeasureGlyphs(ReadOnlySpan<char> text, LabelDecoration decoration) {
        bool bold = (decoration & LabelDecoration.Bold) != 0;
        if (Face is { } face) {
            float width = face.Measure(text, Size, decoration);
            return float.IsFinite(width) && width >= 0 ? width : throw new InvalidOperationException("The font face returned an invalid advance.");
        }
        if (Kind == LabelFontKind.Monospace)
            return MonospaceCells(text) * 0.6f * Size;
        if (Kind != LabelFontKind.Sans)
            return MeasureTable(text, bold) * Size / 1000f;
        // Bold text up to U+00FF takes Arimo's bold advances, as Mermaid 13's table measures it (core/src/text/table.ts: the
        // bold half of the Arimo row for Style.Bold or a weight of 600 and up). Past Latin-1 a one-cell glyph is the embedded
        // face's advance, 10% wider when bold, as there is no bold outline; a wide one is 1 em at either weight.
        ReadOnlySpan<ushort> advances = bold ? LabelFontTables.ArimoBold : Advances;
        long thousandths = 0, embedded = 0;
        while (!text.IsEmpty) {
            char c = text[0];
            if (c < 256) {
                thousandths += advances[c];
                text = text[1..];
                continue;
            }
            if (IsLineSeparator(c)) {
                text = text[1..];
                continue;
            }
            int length = TerminalCells.NextClusterLength(text);
            int cells = TerminalCells.Measure(text[..length]);
            if (cells >= 2)
                thousandths += WideAdvance;
            else if (cells == 1) {
                int glyph = Rendering.Painting.OutlineFont.Sans.FindCluster(text[..length]);
                if (glyph < 0)
                    thousandths += bold ? FallbackAdvanceBold : FallbackAdvance;
                else
                    embedded += Rendering.Painting.OutlineFont.Sans.Advance(glyph);
            }
            text = text[length..];
        }
        return (thousandths + (embedded * (bold ? 1.1f : 1))) * Size / 1000f;
    }

    /// <summary>
    /// The width in 1/1000 em of one line in a face Mermaid 13 publishes a table for: the table's advance up to U+00FF, and
    /// past it, as Mermaid measures a character no table has, 1 em for a wide one, nothing for a zero-width one and the
    /// face's mean a–z advance for the rest; U+2028 and U+2029 nothing (<see cref="IsLineSeparator"/>).
    /// </summary>
    private long MeasureTable(ReadOnlySpan<char> text, bool bold) {
        (ushort[] table, int other) = (Kind, bold) switch {
            (LabelFontKind.Trebuchet, false) => (LabelFontTables.TrebuchetRegular, LabelFontTables.TrebuchetOtherRegular),
            (LabelFontKind.Trebuchet, true) => (LabelFontTables.TrebuchetBold, LabelFontTables.TrebuchetOtherBold),
            (LabelFontKind.Verdana, false) => (LabelFontTables.VerdanaRegular, LabelFontTables.VerdanaOtherRegular),
            (LabelFontKind.Verdana, true) => (LabelFontTables.VerdanaBold, LabelFontTables.VerdanaOtherBold),
            (_, false) => (LabelFontTables.RecursiveRegular, LabelFontTables.RecursiveOtherRegular),
            _ => (LabelFontTables.RecursiveBold, LabelFontTables.RecursiveOtherBold),
        };
        long thousandths = 0;
        while (!text.IsEmpty) {
            char c = text[0];
            if (c < 256) {
                thousandths += table[c];
                text = text[1..];
                continue;
            }
            if (IsLineSeparator(c)) {
                text = text[1..];
                continue;
            }
            int length = TerminalCells.NextClusterLength(text);
            int cells = TerminalCells.Measure(text[..length]);
            thousandths += cells switch { >= 2 => WideAdvance, 1 => other, _ => 0 };
            text = text[length..];
        }
        return thousandths;
    }

    /// <summary>
    /// U+2028 and U+2029 advance nothing. Mermaid 13 keeps them in a label's text, unbroken, and its tables measure them as any
    /// character they lack (`other`), but a browser draws nothing for them, so the box it sized is wider than its text and the
    /// text after one sits left of where the measure put it. Zero keeps the measure and the drawing together.
    /// </summary>
    private static bool IsLineSeparator(char c) => c is '\u2028' or '\u2029';

    /// <summary>The cells of a monospace line, the line and paragraph separators taking none.</summary>
    private static int MonospaceCells(ReadOnlySpan<char> text) {
        int cells = 0;
        for (int at; (at = text.IndexOfAny('\u2028', '\u2029')) >= 0; text = text[(at + 1)..])
            cells += TerminalCells.Measure(text[..at]);
        return cells + TerminalCells.Measure(text);
    }

    internal void Validate() {
        if (!(Size is >= 1 and <= 256))
            throw new ArgumentOutOfRangeException(nameof(Size), Size, "A label font has a size from 1 to 256 pixels.");
        if (Kind > LabelFontKind.Recursive)
            throw new ArgumentOutOfRangeException(nameof(Kind));
        if (Face is { } face && string.IsNullOrWhiteSpace(face.Family))
            throw new ArgumentException("The font face must have a CSS family.", nameof(Face));
    }

    /// <summary>
    /// Arial advances in 1/1000 em for U+0000–U+00FF; control characters and the soft hyphen advance nothing, as Mermaid 13
    /// measures them (core/src/text/table.ts isZeroWidth; Arimo's own advance for U+00AD is 0 too).
    /// </summary>
    internal static ReadOnlySpan<ushort> Advances => s_advances;

    // An array, not a constant span: unoptimized builds allocate on every access to a constant span of ushort.
    private static readonly ushort[] s_advances = [
        // U+0000–U+001F: controls
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        // space ! " # $ % & ' ( ) * + , - . /
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        // 0–9 : ; < = > ?
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        // @ A–O
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        // P–Z [ \ ] ^ _
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        // ` a–o
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        // p–z { | } ~ DEL
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 0,
        // U+0080–U+009F: controls
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        // nbsp ¡ ¢ £ ¤ ¥ ¦ § ¨ © ª « ¬ shy ® ¯
        278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 0, 737, 552,
        // ° ± ² ³ ´ µ ¶ · ¸ ¹ º » ¼ ½ ¾ ¿
        400, 549, 333, 333, 333, 576, 537, 333, 333, 333, 365, 556, 834, 834, 834, 611,
        // À–Ï
        667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
        // Ð–ß
        722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
        // à–ï
        556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
        // ð–ÿ
        556, 556, 556, 556, 556, 556, 556, 549, 611, 556, 556, 556, 556, 500, 556, 500,
    ];
}
