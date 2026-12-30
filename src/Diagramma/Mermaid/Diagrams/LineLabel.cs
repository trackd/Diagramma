using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams;

/// <summary>Labels written without delimiters of their own, so that quotes, backticks and icon names in them are text.</summary>
internal static class LineLabel {
    /// <summary>
    /// What Mermaid 13 draws for <paramref name="text"/>, which is written at <paramref name="span"/>: markdown when all of it is
    /// <c>"`…`"</c> or <paramref name="markdown"/> says that every label is, else the text as written but for drawn tags, line
    /// breaks and character references.
    /// </summary>
    internal static string Read(MermaidDocument document, ReadOnlySpan<char> text, SourceSpan span, bool markdown, Layout.Pixels.Drawing.PixelChart? chart = null, bool icons = true) {
        markdown |= MermaidLabelText.TakeMarkdownString(ref text, unquote: false);
        LabelWarnings.Check(document, span, text, markdown, icons || markdown);
        if (chart is not null)
            return LabelMarkup.Decode(document, chart, text, unquote: false, markdown);
        return markdown ? MermaidLabelText.ReadDecoded(document, span, text.ToString(), true).Text
            : SyntaxReader.Decode(text, unquote: false, markdown: false);
    }
}
