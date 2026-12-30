using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>
/// The tree view's text output, as Mermaid 13 draws it (diagram-treeview's ascii/draw.ts): <c>tree(1)</c> style, a node at the top on a
/// line of its own at column 0 and each node under it behind <c>├── </c> (<c>└── </c> for the last child) and its ancestors' <c>│   </c>;
/// a directory keeps its <c>/</c>, the descriptions sit in one column two cells past the longest line, and a highlighted row is marked
/// <c>▶</c> (<c>&gt;</c> in ASCII) in a one-cell gutter, there only when a row is highlighted. It draws no title, as the SVG draws none,
/// and is never cropped.
/// </summary>
internal static class TreeViewCells {
    /// <summary>Cells between the longest line and the description column.</summary>
    private const int DescriptionGap = 2;

    private readonly record struct Row(int Node, string Prefix, string Name, string? About, bool Marked);

    /// <summary>
    /// Mermaid 13's default limits, as the pixel drawing reads them from the host: 10,000 nodes, and a node at most 100 levels under
    /// a top one; the first node over either fails (limits.spec.ts).
    /// </summary>
    private static bool WithinLimits(MermaidDocument document) {
        int[] depths = System.Buffers.ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            int nodes = 0;
            for (int row = 1; row < document.NodeCount; row++) {
                if (document.Row(row).Kind != SyntaxKind.TreeViewNode)
                    continue;
                int parent = document.Row(row).Parent;
                int depth = document.Row(parent).Kind == SyntaxKind.TreeViewNode ? depths[parent] + 1 : 0;
                depths[row] = depth;
                if (++nodes > MermaidLimits.MaxNodes)
                    return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MermaidLimits.MaxNodes, "files and folders", host: false));
                if (depth > MermaidLimits.MaxDepth)
                    return document.Fail(document.Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(MermaidLimits.MaxDepth, "Folders", host: false));
            }
            return true;
        }
        finally {
            System.Buffers.ArrayPool<int>.Shared.Return(depths);
        }
    }

    internal static bool Arrange(MermaidDocument document, out TextScene? scene) {
        scene = null;
        if (document.HasErrors || !WithinLimits(document))
            return false;
        var rows = new List<Row>();
        var stack = new Stack<(int Node, string Prefix, string Continuation)>();
        bool marked = false;
        for (int row = document.NodeCount - 1; row > 0; row--) {
            if (document.Row(row).Kind == SyntaxKind.TreeViewNode && document.Row(document.Row(row).Parent).Kind != SyntaxKind.TreeViewNode)
                stack.Push((row, string.Empty, string.Empty));
        }
        var children = new List<int>();
        while (stack.Count > 0) {
            (int node, string prefix, string continuation) = stack.Pop();
            var data = new TreeViewNode(new SyntaxNode(document, node));
            bool highlight = false;
            children.Clear();
            for (int child = document.Row(node).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                SyntaxKind kind = document.Row(child).Kind;
                if (kind == SyntaxKind.TreeViewNode)
                    children.Add(child);
                else if (kind == SyntaxKind.StyleClassReference) {
                    if (document.Text(document.Row(child).Span) is "highlight")
                        highlight = true;
                    else
                        CellText.Dropped(document, document.Row(child).Span, "classes other than highlight (:::name)");
                }
            }
            if (data.HasIcon && data.Icon is not "none")
                CellText.Dropped(document, data.IconSpan, "icons (names kept)");
            // Its tags too: the drawing reads back as treeView input (Mermaid 13's D488), where the SVG draws them.
            string name = Plain(MermaidText.DecodeReferences(MermaidText.WithoutComments(data.Name), htmlBreaks: false));
            // A folder's slash stands inside the quotes, where it is written and Mermaid 13 shows it.
            string slash = data.IsFolder ? "/" : string.Empty;
            if (name.Length == 0 || name[0] == ' ' || name[^1] == ' ' || (data.NameForm != TextForm.Plain && name.Length > 1 && name[0] == '`' && name[^1] == '`'))
                name = name.Contains('"', StringComparison.Ordinal) ? string.Concat("'", name, slash, "'") : string.Concat("\"", name, slash, "\"");
            else
                name += slash;
            string? about = data.HasDescription ? Plain(MermaidText.DecodeReferences(MermaidText.WithoutComments(data.Description), htmlBreaks: false)) : null;
            rows.Add(new(node, prefix, name, about, highlight));
            marked |= highlight;
            // The last child is pushed first, so the first comes off the stack first.
            for (int i = children.Count - 1; i >= 0; i--) {
                bool last = i == children.Count - 1;
                stack.Push((children[i], continuation + (last ? "└── " : "├── "), continuation + (last ? "    " : "│   ")));
            }
        }
        CellText.DroppedAccessibility(document);
        if (rows.Count == 0)
            return document.FailEmpty();
        int gutter = marked ? 1 : 0, column = 0;
        foreach (Row row in rows)
            column = Math.Max(column, row.Prefix.Length + TerminalCells.Measure(row.Name));
        column += DescriptionGap;
        List<CellText.Item> items = CellText.Begin();
        // `ascii.padding: roomy` puts a line between two rows, with the branches that go on.
        int step = Layout.Cells.GraphLayout.t_roomy ? 2 : 1;
        for (int index = 0; index < rows.Count; index++) {
            Row row = rows[index];
            int y = index * step;
            if (step > 1 && row.Prefix.Length > 0)
                CellText.Glyphs(items, gutter, y - 1, CellText.Above(row.Prefix));
            if (row.Marked)
                CellText.Glyphs(items, 0, y, "▶");
            CellText.Glyphs(items, gutter, y, row.Prefix);
            int x = gutter + row.Prefix.Length, cells = TerminalCells.Measure(row.Name);
            CellText.Label(items, x, y, row.Name);
            CellText.Shape(items, x, y, Math.Max(1, cells), 1, document.Text(new TreeViewNode(new SyntaxNode(document, row.Node)).NameSpan).ToString());
            if (!string.IsNullOrEmpty(row.About))
                CellText.Label(items, gutter + column, y, row.About.TrimEnd(' '));
        }
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: true, out scene) || document.FailOnce(default, DiagnosticCode.DrawingTooLarge);
    }

    /// <summary>A line break, tab or other control is one blank: one row a node, and every glyph a cell.</summary>
    private static string Plain(string text) {
        if (text.AsSpan().IndexOfAny(Controls) < 0)
            return text;
        return string.Create(text.Length, text, static (span, source) => {
            for (int i = 0; i < span.Length; i++)
                span[i] = Controls.Contains(source[i]) ? ' ' : source[i];
        });
    }

    private static readonly System.Buffers.SearchValues<char> Controls = System.Buffers.SearchValues.Create(
        "\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000a\u000b\u000c\u000d\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f\u007f\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008a\u008b\u008c\u008d\u008e\u008f\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009a\u009b\u009c\u009d\u009e\u009f\u2028\u2029");
}
