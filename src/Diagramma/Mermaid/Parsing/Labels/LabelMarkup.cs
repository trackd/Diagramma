using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// The labels of the types that draw on a <see cref="PixelChart"/> and keep a label as a string: the string is its plain text, and
/// the chart keeps the runs that Mermaid 13's label reader (core/src/text/label.ts) draws, its links among them.
/// </summary>
internal static class LabelMarkup {
    /// <summary>
    /// <see cref="SyntaxReader.Decode"/>, whose text <paramref name="chart"/> draws with its tags, and with its markdown when it is
    /// a markdown string (<see cref="MermaidLabelText.TakeMarkdownString"/>; <paramref name="quoted"/> when its quotes are not in
    /// <paramref name="text"/>), <paramref name="markdown"/> says so or <c>markdownAlwaysOn</c> is set. Without a chart, the plain text that these draw. Plain text keeps its runs of blanks when <paramref name="fold"/> is false.
    /// </summary>
    internal static string Decode(MermaidDocument document, PixelChart? chart, ReadOnlySpan<char> text, bool unquote = true, bool markdown = false, bool fold = true, bool quoted = false) {
        markdown |= ThemeReader.MarkdownAlwaysOn(document);
        if (chart is null && !markdown)
            return SyntaxReader.Decode(text, unquote, markdown: unquote || quoted, fold: fold, quoted: quoted);
        text = text.Trim();
        // Blank lines and the breaks at the end go before the label is read (core/src/text/label-source.ts labelSource).
        bool inside = unquote && text.Length >= 2 && text[0] == '"' && text[^1] == '"';
        ReadOnlySpan<char> inner = inside ? text[1..^1] : text, lines = AgentflowLabelLines.Read(inner);
        if (lines != inner)
            text = inside ? $"\"{lines}\"" : lines;
        string plain = SyntaxReader.Decode(text, unquote, markdown: unquote || quoted, fold: fold, quoted: quoted);
        if (inside)
            text = lines;
        if (MermaidLabelText.HasMath(text))
            return plain;
        if (MermaidLabelText.TakeMarkdownString(ref text, unquote: false, quoted || inside))
            markdown = true;
        if (!markdown && !text.Contains('<') || !MermaidLabelText.NeedsMarkup(text, markdown))
            return plain;
        string source = SyntaxReader.Folded(MermaidText.ReadBreaks(text.ToString()));
        bool read = RichLabel.TryRead(source, markdown, out List<PixelTextLine> runs, out string drawn);
        string label = markdown ? drawn : plain;
        if (read && label.Length > 0 && Styled(runs)) {
            MermaidLabelText.SpaceTabs(runs);
            chart?.Style(label, runs);
        }
        return label;
    }

    /// <summary>Whether <paramref name="lines"/> draw differently from their text alone.</summary>
    internal static bool Styled(List<PixelTextLine> lines) {
        foreach (PixelTextLine line in lines) {
            if (line.Bullet >= 0)
                return true;
            foreach (PixelTextRun run in line.Runs) {
                if (run.Styled)
                    return true;
            }
        }
        return false;
    }
}
