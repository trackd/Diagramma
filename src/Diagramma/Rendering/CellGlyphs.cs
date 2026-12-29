namespace Diagramma.Rendering;

/// <summary>The glyphs a cell drawing is written with: the lines, corners, arrowheads and marks, never label text.</summary>
public enum CellCharset : byte {
    /// <summary>Unicode box drawing and geometric shapes (<c>─ │ ┌ ━ ┄ ▶ ● ✕</c>). Mermaid 13's default.</summary>
    Unicode,
    /// <summary>
    /// Printable ASCII only (<c>- | + = I . : &gt; o x</c>), as Mermaid 13 draws with <c>ascii.charset: ascii</c>. Label text is
    /// kept as written.
    /// </summary>
    Ascii,
}

/// <summary>
/// The one glyph table of the cell path. Lowerings draw in Unicode; a drawing is written in ASCII by mapping every drawn
/// cell through <see cref="Ascii(char)"/>, so one layout serves both charsets. The ASCII column follows Mermaid 13's
/// (<c>packages/core/src/ascii/glyphs.ts</c>): a light line is <c>- |</c>, a heavy or double one <c>= I</c>, a dotted one
/// <c>. :</c>, and every corner, tee and crossing <c>+</c>.
/// </summary>
internal static class CellGlyphs {
    /// <summary>The ASCII glyph for a drawn cell. Every character above U+007E has one, so ASCII output has no other.</summary>
    internal static char Ascii(char glyph) => Ascii(glyph, outline: false);

    /// <summary>
    /// The ASCII glyph for a drawn cell; with <paramref name="outline"/>, a tee is <c>|</c>, a last branch <c>`</c> and a full mark
    /// <c>*</c>, as Mermaid 13's outline (shared/ascii/outline.ts) and journey score (diagram-journey's ascii.ts) write them, and a
    /// list item's bullet (<c>•</c>, <c>◦</c>) <c>-</c>, as its mindmap does (diagram-mindmap's ascii.ts).
    /// With <paramref name="classMarks"/>, an aggregation's <c>◇</c> is <c>O</c> and an open triangle <c>T</c>, as Mermaid 13's class diagram writes them.
    /// </summary>
    internal static char Ascii(char glyph, bool outline, bool classMarks = false) {
        if (glyph <= '~')
            return glyph;
        // A class relationship's aggregation and inheritance marks, as Mermaid 13's class diagram writes them (diagram-class's ascii/edges.ts).
        if (classMarks && glyph is '◇' or '△' or '▽' or '◁' or '▷')
            return glyph == '◇' ? 'O' : 'T';
        if (outline && glyph is '├' or '└' or '●' or '•' or '◦')
            return glyph switch { '├' => '|', '└' => '`', '●' => '*', _ => '-' };
        // A relationship's bar on a vertical line, and its crow's foot over a box, as Mermaid 13 writes them in ASCII.
        if (glyph == '╪')
            return '=';
        if (glyph == 'Λ')
            return '^';
        if (glyph is >= '\u2500' and <= '\u257f')
            return Line(glyph);
        return glyph switch {
            '▶' or '►' or '▷' or '▸' or '→' or '⇒' or '⇀' or '⇁' => '>',
            '◀' or '◄' or '◁' or '◂' or '←' or '⇐' or '↼' or '↽' => '<',
            '▲' or '△' or '▴' or '↑' => '^',
            '▼' or '▽' or '▾' or '↓' => 'v',
            '↔' or '⇔' => '-',
            '●' or '○' or '◉' or '◯' => 'o',
            '✕' or '×' => 'x',
            '◆' or '◇' or '★' or '◈' => '*',
            '█' or '▓' or '▒' or '░' or '■' or '▣' or '▤' or '▥' or '▦' or '▯' or '□' => '#',
            '·' or '•' => '.',
            _ => '*',
        };
    }

    /// <summary>Box drawing (U+2500–U+257F) by its arms: straight runs keep their weight and dash, everything else is <c>+</c>.</summary>
    private static char Line(char glyph) => glyph switch {
        '─' or '╴' or '╶' or '╼' or '╾' => '-',
        '━' or '╸' or '╺' or '═' => '=',
        '┄' or '┈' or '╌' or '┅' or '┉' or '╍' => '.',
        '│' or '╵' or '╷' or '╽' or '╿' => '|',
        '┃' or '╹' or '╻' or '║' => 'I',
        '┆' or '┊' or '╎' or '┇' or '┋' or '╏' => ':',
        '╱' => '/',
        '╲' => '\\',
        '╳' => 'X',
        _ => '+',
    };

    /// <summary>
    /// Whether a label is a drawn mark (an end or shape mark), not text: one glyph that the table maps. In an
    /// <paramref name="outline"/> the marks are only a score's <c>●</c> and <c>○</c> and a list item's bullet, written with the space
    /// after it (<c>• </c>, <c>◦ </c>), which label text, trimmed, never is: Mermaid 13 keeps any other text as written.
    /// </summary>
    internal static bool IsMark(string text, bool outline = false) =>
        outline ? text is "●" or "○" or "• " or "◦ " : text.Length == 1 && text[0] > '~' && IsGlyph(text[0]);

    private static bool IsGlyph(char c) => c is >= '\u2500' and <= '\u25ff' || c is '✕' or '★' or 'Λ' or >= '\u2190' and <= '\u21ff';
}
