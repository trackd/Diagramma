using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Ishikawa;

/// <summary>
/// The ishikawa diagram as text, as Mermaid 13 writes it (diagram-ishikawa's ascii.ts and ascii/outline.ts): the effect in a box,
/// the causes below it as a <c>tree(1)</c> outline in source order, hanging from a tee on the box's bottom border under the
/// effect's first letter, each label one line of plain text. The front matter title, when there is one, is centred on the first
/// line. The fishbone has no text form.
/// </summary>
internal static class IshikawaOutline {
    /// <summary>The column the tree's trunk hangs from: the effect's first, after the border and a space.</summary>
    private const int Trunk = 2;

    private sealed class Cause(string text) {
        internal readonly string Text = text;
        internal readonly List<Cause> Causes = [];
    }

    internal static bool Arrange(MermaidDocument document, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var causes = new Dictionary<int, Cause>();
        Cause? effect = null;
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "ishikawa", byDefault: false);
        SourceSpan emphasis = default;
        bool emphasised = false;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.IshikawaNode)
                continue;
            if (causes.Count > MermaidLimits.MaxNodes)
                return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MermaidLimits.MaxNodes, "causes", host: false));
            SourceSpan span = document.Row(row).Span;
            ReadOnlySpan<char> written = IshikawaLayout.WithoutDirectives(new IshikawaNode(new SyntaxNode(document, row)).Text).Trim();
            string text = LineLabel.Read(document, written, span, markdown);
            if (!ValidDiagramLabel(text))
                return document.Fail(span, DiagnosticCode.InvalidLabelText);
            TextDrops.Link(document, span, written);
            if (!emphasised && TextDrops.Emphasis(document, span, written, markdown)) {
                (emphasised, emphasis) = (true, span);
            }
            var cause = new Cause(TextDrops.OneLine(text));
            causes[row] = cause;
            if (causes.TryGetValue(document.Row(row).Parent, out Cause? owner))
                owner.Causes.Add(cause);
            else if (effect is null)
                effect = cause;
            else
                effect.Causes.Add(cause);
        }
        string? title = caption is null ? null : TextDrops.OneLine(caption);
        if (title?.Length == 0)
            title = null;
        if (emphasised)
            TextDrops.Warn(document, emphasis, "support for some inline label styles");
        string ascii = Draw(effect, title, ascii: true).Write();
        return Draw(effect, title, ascii: false).Arrange(document, ascii, out scene);
    }

    /// <summary>The outline in one charset, with the title centred over it.</summary>
    private static CellSketch Draw(Cause? effect, string? title, bool ascii) {
        var sketch = new CellSketch(ascii);
        if (effect is not null)
            Outline(sketch, effect, title is null ? 0 : 1);
        if (title is not null)
            sketch.Text(Math.Max(0, (sketch.Columns - TerminalCells.Measure(title)) / 2), 0, title);
        return sketch;
    }

    /// <summary>The effect's box from row <paramref name="top"/>, and its causes below it as an outline.</summary>
    private static void Outline(CellSketch sketch, Cause effect, int top) {
        int width = TerminalCells.Measure(effect.Text) + (2 * Trunk);
        sketch.BoxFrame(0, top, width, 3);
        sketch.Text(Trunk, top + 1, effect.Text);
        if (effect.Causes.Count > 0)
            sketch.Put(Trunk, top + 2, CellSketch.GlyphFor(CellSketch.Arm(CellSketch.Left) | CellSketch.Arm(CellSketch.Right) | CellSketch.Arm(CellSketch.Down), sketch.Ascii));
        int row = top + 3;
        var prefix = new StringBuilder(new string(' ', Trunk));
        Branches(sketch, effect.Causes, prefix, ref row);
    }

    /// <summary>Each cause on a row of its own, its causes under it, as <c>tree(1)</c> writes them.</summary>
    private static void Branches(CellSketch sketch, List<Cause> causes, StringBuilder prefix, ref int row) {
        for (int i = 0; i < causes.Count; i++) {
            bool last = i == causes.Count - 1;
            for (int at = 0; at < prefix.Length; at++) {
                if (prefix[at] != ' ')
                    sketch.Put(at, row, prefix[at]);
            }
            int column = prefix.Length;
            string branch = sketch.Ascii ? last ? "`-- " : "|-- " : last ? "└── " : "├── ";
            foreach (char glyph in branch.AsSpan(0, 3))
                sketch.Put(column++, row, glyph);
            column++;
            sketch.Text(column, row, causes[i].Text);
            row++;
            int length = prefix.Length;
            prefix.Append(last ? "    " : sketch.Ascii ? "|   " : "│   ");
            Branches(sketch, causes[i].Causes, prefix, ref row);
            prefix.Length = length;
        }
    }
}
