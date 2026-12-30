using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>
/// The cynefin diagram as text, as Mermaid 13 writes it (diagram-cynefin's ascii.ts): the four quadrants as boxes two by two
/// sharing their borders, confusion's box between the rows, each box its domain's name, its decision model and practice when
/// descriptions are shown, and its items, centred; then a line per transition (<c>From → To</c>, <c>-&gt;</c> in ASCII) with its
/// label. The title is the first line. With a width, a box's lines wrap between words at half of it.
/// </summary>
internal static class CynefinBoxes {
    private static readonly string[] s_titles = ["Complex", "Complicated", "Clear", "Chaotic", "Confusion"];
    private static readonly string[] s_models = ["Probe → Sense → Respond", "Sense → Analyse → Respond", "Sense → Categorise → Respond", "Act → Sense → Respond", ""];
    private static readonly string[] s_practices = ["Emergent Practices", "Good Practices", "Best Practices", "Novel Practices", "Disorder"];

    internal static bool Arrange(MermaidDocument document, int width, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        bool descriptions = CynefinConfiguration.CynefinDescriptions(document) ?? true;
        bool markdownAlways = ThemeReader.MarkdownAlwaysOn(document);
        string? title = null;
        var items = new List<string>[5];
        for (int i = 0; i < items.Length; i++)
            items[i] = [];
        var moves = new List<(int From, int To, string Label)>();
        SourceSpan emphasis = default;
        bool emphasised = false;
        int count = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            var node = new SyntaxNode(document, row);
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title: {
                    SourceSpan text = new Title(node).TextSpan;
                    title = LabelMarkup.Decode(document, null, document.Text(text));
                    Check(document.Text(text), text, false);
                    break;
                }
                case SyntaxKind.CynefinItem: {
                    var item = new CynefinItem(node);
                    if (!item.Owner.IsEffective)
                        break;
                    if (++count > MermaidLimits.MaxNodes)
                        return document.Fail(item.LabelSpan, DiagnosticCode.TooManyNodes, Cap.Nodes(MermaidLimits.MaxNodes, "items", host: false));
                    if (!Text(document, item.Label, item.LabelForm, out string text))
                        return document.Fail(item.LabelSpan, DiagnosticCode.InvalidLabelText);
                    Check(item.Label, item.LabelSpan, (item.LabelForm & TextForm.Markdown) != 0);
                    items[(int)item.Owner.Kind].Add(text);
                    break;
                }
                case SyntaxKind.CynefinTransition: {
                    var move = new CynefinTransition(node);
                    // Mermaid's parser drops a transition from a domain to itself.
                    if (move.From == move.To)
                        break;
                    if (moves.Count == MermaidLimits.MaxEdges)
                        return document.Fail(node.Span, DiagnosticCode.TooManyEdges, Cap.Edges(MermaidLimits.MaxEdges, "transitions", host: false));
                    if (!Text(document, move.Label, move.LabelForm, out string text))
                        return document.Fail(move.LabelSpan, DiagnosticCode.InvalidLabelText);
                    Check(move.Label, move.LabelSpan, (move.LabelForm & TextForm.Markdown) != 0);
                    moves.Add(((int)move.From, (int)move.To, text));
                    break;
                }
            }
        }
        // The last title with text, else the front matter's (D218).
        if (string.IsNullOrWhiteSpace(title))
            title = caption;
        TextDrops.Accessibility(document);
        if (emphasised)
            TextDrops.Warn(document, emphasis, "label formatting");
        int target = Math.Max(1, (width - 7) / 2);
        string ascii = Draw(title, items, moves, descriptions, target, ascii: true).Write();
        return Draw(title, items, moves, descriptions, target, ascii: false).Arrange(document, ascii, out scene);

        void Check(ReadOnlySpan<char> written, SourceSpan span, bool markdown) {
            LabelWarnings.CheckIcon(document, span, written);
            TextDrops.Link(document, span, written);
            if (!emphasised && TextDrops.Emphasis(document, span, written, markdown || markdownAlways))
                (emphasised, emphasis) = (true, span);
        }
    }

    private static bool Text(MermaidDocument document, ReadOnlySpan<char> written, TextForm form, out string text) {
        if (form != TextForm.Plain)
            written = TextDrops.WrittenBreaks(written);
        text = LabelMarkup.Decode(document, null, form == TextForm.Plain ? written : MermaidText.UnescapeLangium(written, stackalloc char[128], lineFeeds: true),
            markdown: (form & TextForm.Markdown) != 0, quoted: form != TextForm.Plain);
        return ValidDiagramLabel(text, literal: true);
    }

    /// <summary>A label's lines as Mermaid lays them out in cells, each wrapped between words at <paramref name="target"/>; a longer word stays whole.</summary>
    private static void Wrap(string text, int target, List<string> lines) {
        Layout.WorkWatch.Check();
        var line = new StringBuilder();
        foreach (string written in TextDrops.Lines(text)) {
            int used = 0;
            foreach (Range word in written.AsSpan().Split(' ')) {
                ReadOnlySpan<char> part = written.AsSpan()[word];
                int cells = TerminalCells.Measure(part);
                if (used > 0 && used + 1 + cells > target) {
                    lines.Add(line.ToString());
                    line.Clear();
                    used = 0;
                }
                if (used > 0) {
                    line.Append(' ');
                    used++;
                }
                line.Append(part);
                used += cells;
            }
            lines.Add(line.ToString());
            line.Clear();
        }
    }

    /// <summary>A domain's box: its lines, each label's lines a group, and its size (its widest line and four cells, and its rows and two).</summary>
    private sealed class Domain {
        internal readonly List<List<string>> Labels = [];
        internal int Width, Height;

        internal void Add(string text, int target) {
            var lines = new List<string>();
            Wrap(text, target, lines);
            Labels.Add(lines);
        }

        internal void Measure() {
            int widest = 0, rows = 2;
            foreach (List<string> label in Labels) {
                foreach (string line in label)
                    widest = Math.Max(widest, TerminalCells.Measure(line));
                rows += Math.Max(1, label.Count);
            }
            (Width, Height) = (widest + 4, rows);
        }
    }

    private static CellSketch Draw(string? title, List<string>[] items, List<(int From, int To, string Label)> moves, bool descriptions, int target, bool ascii) {
        var sketch = new CellSketch(ascii);
        var domains = new Domain[5];
        for (int i = 0; i < domains.Length; i++) {
            var domain = domains[i] = new Domain();
            domain.Labels.Add([s_titles[i]]);
            if (descriptions) {
                if (s_models[i].Length > 0)
                    domain.Add(ascii ? s_models[i].Replace("→", "->", StringComparison.Ordinal) : s_models[i], target);
                domain.Add(s_practices[i], target);
            }
            foreach (string item in items[i])
                domain.Add(item, target);
            domain.Measure();
        }
        Domain middle = domains[4];
        int width = (middle.Width + 2) / 2;
        for (int i = 0; i < 4; i++)
            width = Math.Max(width, domains[i].Width);
        int y = 0;
        if (title is not null) {
            foreach (string line in TextDrops.Lines(title))
                sketch.Text(0, y++, line);
        }
        y = Pair(sketch, domains[0], domains[1], width, y);
        Box(sketch, middle, ((2 * width) - 1 - middle.Width) / 2, y, middle.Width, middle.Height);
        y += middle.Height - 1;
        y = Pair(sketch, domains[3], domains[2], width, y) + 1;
        string arrow = ascii ? " -> " : " → ";
        foreach ((int from, int to, string label) in moves) {
            string start = s_titles[from], end = s_titles[to];
            int x = sketch.Text(0, y, start);
            x = sketch.Text(x, y, arrow);
            x = sketch.Text(x, y, end);
            var lines = new List<string>();
            Wrap(label, int.MaxValue, lines);
            if (lines.Count == 0) {
                y++;
                continue;
            }
            foreach (string line in lines)
                sketch.Text(x + 2, y++, line);
        }
        return sketch;
    }

    private static int Pair(CellSketch sketch, Domain left, Domain right, int width, int y) {
        int height = Math.Max(left.Height, right.Height);
        Box(sketch, left, 0, y, width, height);
        Box(sketch, right, width - 1, y, width, height);
        return y + height - 1;
    }

    private static void Box(CellSketch sketch, Domain domain, int x, int top, int width, int height) {
        Layout.WorkWatch.Check();
        sketch.BoxFrame(x, top, width, height);
        int y = top + 1;
        foreach (List<string> label in domain.Labels) {
            int widest = 0;
            foreach (string line in label)
                widest = Math.Max(widest, TerminalCells.Measure(line));
            int left = x + ((width - widest) / 2);
            foreach (string line in label)
                sketch.Text(left, y++, line);
            if (label.Count == 0)
                y++;
        }
    }
}
