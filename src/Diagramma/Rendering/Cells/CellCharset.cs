namespace Diagramma;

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
