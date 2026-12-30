using Diagramma.Mermaid.Parsing;

namespace Diagramma.Rendering.Cells;

/// <summary>
/// A drawing written row by row, as Mermaid 13's text-only outputs are (a mindmap's outline, a journey's task rows, a timeline's
/// period columns): label text and connector glyphs at cells, with a text shape for each item and a link with no route for each
/// pair it joins. The canvas is as wide and tall as what is written, so it is sized when the scene is built.
/// </summary>
internal static class CellText {
    internal enum Part : byte { Label, Glyphs, Shape, Link }

    internal readonly record struct Item(Part Part, int X, int Y, int Width, int Height, string Text);

    // The items of the drawing being written, kept for the thread and taken while in use.
    [ThreadStatic]
    private static List<Item>? t_items;

    /// <summary>Starts a drawing: the items list of this thread, cleared.</summary>
    internal static List<Item> Begin() {
        List<Item> items = t_items ?? [];
        t_items = null;
        items.Clear();
        return items;
    }

    /// <summary>Label text at (<paramref name="x"/>, <paramref name="y"/>); kept as written in either charset.</summary>
    internal static void Label(List<Item> items, int x, int y, string text) {
        if (text.Length > 0)
            items.Add(new(Part.Label, x, y, TerminalCells.Measure(text), 1, text));
    }

    /// <summary>Writes each line of a <see cref="Clean"/>ed label from (<paramref name="x"/>, <paramref name="y"/>); returns the row after it.</summary>
    internal static int Lines(List<Item> items, string label, int x, int y) {
        label = Clean(label);
        foreach (Range range in label.AsSpan().Split('\n'))
            Label(items, x, y++, label[range].TrimEnd(' '));
        return y;
    }

    /// <summary>The cells the widest line of a <see cref="Clean"/>ed label takes.</summary>
    internal static int Widest(string label) {
        label = Clean(label);
        int widest = 0;
        foreach (Range range in label.AsSpan().Split('\n'))
            widest = Math.Max(widest, TerminalCells.Measure(label.AsSpan()[range].TrimEnd(' ')));
        return widest;
    }

    /// <summary>Drawn cells from (<paramref name="x"/>, <paramref name="y"/>): each character but a space is a glyph, mapped to ASCII.</summary>
    internal static void Glyphs(List<Item> items, int x, int y, string glyphs) => items.Add(new(Part.Glyphs, x, y, glyphs.Length, 1, glyphs));

    /// <summary>The line above an outline's row behind <paramref name="prefix"/>: the branches that go on, and the row's own (Mermaid 13's <c>above</c>).</summary>
    internal static string Above(string prefix) => string.Concat(prefix.AsSpan(0, prefix.AsSpan().LastIndexOfAny('├', '└')), "│");

    /// <summary>The cells an item takes, as a <see cref="ShapeKind.Text"/> shape named <paramref name="id"/>.</summary>
    internal static void Shape(List<Item> items, int x, int y, int width, int height, string id) => items.Add(new(Part.Shape, x, y, width, height, id));

    /// <summary>A link from shape <paramref name="from"/> to shape <paramref name="to"/> (in the order the shapes were added), with no route.</summary>
    internal static void Link(List<Item> items, int from, int to, bool directed) => items.Add(new(Part.Link, from, to, directed ? 1 : 0, 0, string.Empty));

    /// <summary>
    /// Each line of <paramref name="text"/> wrapped at <paramref name="width"/> cells between words, a word wider than that split, as
    /// Mermaid 13 wraps a label in cells (<c>keepWords</c> off); an empty text is one empty line.
    /// </summary>
    internal static bool Wrap(string text, int width, List<string> lines) {
        Layout.WorkWatch.Check();
        text = Clean(text);
        if (text.Length == 0) {
            lines.Add(string.Empty);
            return true;
        }
        return SyntaxReader.Wrap(text, width, lines);
    }

    /// <summary>
    /// The lines of a label with list items as Mermaid 13 lays them out (core text/label.ts, <c>layoutLabel</c>): a nested item two
    /// cells in, each item's bullet (<c>• </c>, <c>◦ </c>) before its first line and its further lines under its text, each wrapped at
    /// what is left of <paramref name="width"/>. The cells before a line are written as spaces.
    /// </summary>
    internal static bool WrapList(List<Layout.Pixels.Drawing.PixelTextLine> lines, int width, List<string> wrapped) {
        var parts = new List<string>();
        foreach (Layout.Pixels.Drawing.PixelTextLine source in lines) {
            string text = Layout.Pixels.Drawing.PixelTextLine.Concat(source.Runs);
            text = Clean(text);
            // Mermaid's markdown lines leave out blank ones.
            if (text.Length == 0 && source.Bullet < 0)
                continue;
            int indent = source.Bullet > 0 ? 2 : 0, hang = source.Bullet >= 0 ? 2 : 0;
            parts.Clear();
            if (text.Length == 0)
                parts.Add(string.Empty);
            else if (!SyntaxReader.Wrap(text, Math.Max(1, width - indent - hang), parts))
                return false;
            for (int i = 0; i < parts.Count; i++) {
                string bullet = i > 0 || source.Bullet < 0 ? string.Empty : source.Bullet == 0 ? "• " : "◦ ";
                wrapped.Add(string.Concat(new string(' ', i == 0 ? indent : indent + hang), bullet, parts[i]));
            }
        }
        if (wrapped.Count == 0)
            wrapped.Add(string.Empty);
        return true;
    }

    /// <summary>
    /// A label as Mermaid 13 lays it out in words: each line without blanks round it and with one space between its words, and no blank
    /// line before the first or after the last. The text itself when it is so already.
    /// </summary>
    internal static string Clean(string text) {
        bool clean = text.Length == 0 || (text[0] is not (' ' or '\t' or '\n') && text[^1] is not (' ' or '\t' or '\n'));
        for (int i = 0; clean && i < text.Length; i++)
            clean = text[i] != '\t' && (text[i] != ' ' || (text[i + 1] is not (' ' or '\n') && text[i - 1] != '\n'));
        if (clean)
            return text;
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (Range range in text.AsSpan().Split('\n')) {
            ReadOnlySpan<char> line = text.AsSpan()[range].Trim(" \t");
            if (builder.Length > 0 || !line.IsEmpty)
                builder.Append('\n');
            bool space = false;
            foreach (char c in line) {
                if (c is ' ' or '\t') {
                    space = true;
                    continue;
                }
                if (space)
                    builder.Append(' ');
                space = false;
                builder.Append(c);
            }
        }
        // The first line's break, and the blank lines at the end.
        int start = builder.Length > 0 && builder[0] == '\n' ? 1 : 0;
        int end = builder.Length;
        while (end > start && builder[end - 1] == '\n')
            end--;
        return builder.ToString(start, end - start);
    }

    /// <summary>
    /// A front matter title as Mermaid 13's label reader takes it: without its blank lines. The text itself when it has none.
    /// </summary>
    internal static string? WithoutBlankLines(string? text) {
        if (text is null)
            return null;
        bool blank = false;
        foreach (Range range in text.AsSpan().Split('\n'))
            blank |= text.AsSpan()[range].IsWhiteSpace();
        if (!blank)
            return text;
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (Range range in text.AsSpan().Split('\n')) {
            ReadOnlySpan<char> line = text.AsSpan()[range];
            if (line.IsWhiteSpace())
                continue;
            if (builder.Length > 0)
                builder.Append('\n');
            builder.Append(line);
        }
        return builder.ToString();
    }

    /// <summary>
    /// A front matter title as Mermaid 13's outline draws it (<c>centredTitleLines</c> in shared/ascii/diagram.ts): each line wrapped at
    /// the wider of the drawing and <paramref name="maxWidth"/>, and centred over the drawing's <paramref name="width"/>. Returns the
    /// rows it takes.
    /// </summary>
    internal static int Title(List<Item> items, string? caption, int width, int maxWidth) {
        if (TitleLines(caption, width, maxWidth) is not { } lines)
            return 0;
        int rows = 0;
        for (int i = 0; i < lines.Count; i++) {
            string line = lines[i];
            if (line.Length == 0)
                continue;
            int cells = TerminalCells.Measure(line);
            Label(items, Math.Max(0, (width - cells) / 2), i, line);
            rows = i + 1;
        }
        return Math.Max(rows, 1);
    }

    /// <summary>The lines of a title, wrapped at the wider of <paramref name="width"/> and <paramref name="maxWidth"/>, each without its trailing spaces; null when there is no title.</summary>
    internal static List<string>? TitleLines(string? caption, int width, int maxWidth) {
        string? title = caption?.Trim();
        if (string.IsNullOrEmpty(title))
            return null;
        var lines = new List<string>();
        foreach (Range range in title.AsSpan().Split('\n')) {
            // Mermaid reads the title as a label: runs of spaces in a line are one, and a blank line goes.
            string line = Clean(title[range].Trim());
            if (line.Length > 0)
                WrapTitle(line, Math.Max(width, maxWidth), lines);
        }
        for (int i = 0; i < lines.Count; i++)
            lines[i] = lines[i].TrimEnd(' ');
        return lines;
    }

    /// <summary>
    /// Mermaid 13's <c>wrapTitle</c> (shared/ascii/diagram.ts): a line wider than <paramref name="width"/> broken at whitespace, which
    /// becomes one space within a line, or after a zero-width space, which stays; a word is never split.
    /// </summary>
    private static void WrapTitle(string text, int width, List<string> lines) {
        if (TerminalCells.Measure(text) <= width) {
            lines.Add(text);
            return;
        }
        var line = new System.Text.StringBuilder(text.Length);
        int used = 0;
        bool space = false;
        for (int at = 0; at < text.Length;) {
            if (char.IsWhiteSpace(text[at])) {
                while (at < text.Length && char.IsWhiteSpace(text[at]))
                    at++;
                space = line.Length > 0;
                continue;
            }
            int start = at;
            if (text[at] != '\u200b') {
                while (at < text.Length && !char.IsWhiteSpace(text[at]) && text[at] != '\u200b')
                    at++;
            }
            if (at < text.Length && text[at] == '\u200b')
                at++;
            ReadOnlySpan<char> word = text.AsSpan(start, at - start);
            int cells = TerminalCells.Measure(word), gap = space ? 1 : 0;
            if (used > 0 && used + gap + cells > width) {
                lines.Add(line.ToString());
                line.Clear();
                (used, gap) = (0, 0);
            }
            if (gap > 0)
                line.Append(' ');
            line.Append(word);
            used += gap + cells;
            space = false;
        }
        if (line.Length > 0)
            lines.Add(line.ToString());
    }

    /// <summary>
    /// Mermaid 13's <c>ASCII_DROPPED</c> warning for one feature kind text output has no form for, at its first
    /// <paramref name="span"/>: <c>Text output has no …; dropped.</c>, once per kind and drawing.
    /// </summary>
    internal static void Dropped(MermaidDocument document, SourceSpan span, string what) {
        string message = "Text output has no " + what + "; dropped.";
        foreach (ref readonly Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Code == DiagnosticCode.AsciiDropped && diagnostic.Message == message)
                return;
        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.AsciiDropped, message.AsSpan(), default);
    }

    /// <summary>The <see cref="Dropped"/> warning for <c>accTitle</c> and <c>accDescr</c>, at the first, when the source has one.</summary>
    internal static void DroppedAccessibility(MermaidDocument document) {
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind is SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription) {
                Dropped(document, document.Row(row).Span, "accTitle and accDescr");
                return;
            }
        }
    }

    /// <summary>Writes the drawing and returns the items list to the thread; false when it cannot be drawn in <paramref name="maxCells"/>.</summary>
    internal static bool Build(List<Item> items, ReadOnlyMemory<char> source, bool outlineGlyphs, out TextScene? scene, int maxCells = 1 << 20) {
        scene = null;
        try {
            int width = 0, height = 0;
            foreach (Item item in items) {
                if (item.Part is Part.Label or Part.Glyphs) {
                    width = Math.Max(width, item.X + item.Width);
                    height = Math.Max(height, item.Y + 1);
                }
            }
            if (width == 0 || height == 0 || (long)width * height > maxCells)
                return false;
            var canvas = new CellCanvas(width, height);
            foreach (Item item in items) {
                switch (item.Part) {
                    case Part.Label:
                        canvas.Label(item.X, item.Y, item.Text);
                        break;
                    case Part.Glyphs:
                        for (int i = 0; i < item.Text.Length; i++) {
                            char glyph = item.Text[i];
                            // A score mark is a one-glyph label, so a raster draws it as text; a connector is a glyph, drawn as a stroke below.
                            if (glyph is '●' or '○')
                                canvas.Label(item.X + i, item.Y, glyph == '●' ? "●" : "○");
                            else if (glyph != ' ')
                                canvas.Put(item.X + i, item.Y, glyph);
                        }
                        break;
                    case Part.Shape:
                        canvas.TextShape(item.X, item.Y, item.Width, item.Height, item.Text);
                        break;
                    case Part.Link:
                        canvas.TextLink(item.X, item.Y, item.Width != 0);
                        break;
                }
            }
            canvas.GlyphStrokes();
            if (!canvas.TryBuild(out string text))
                return false;
            scene = canvas.Scene(source, text, outlineGlyphs);
            return true;
        }
        finally {
            items.Clear();
            t_items = items;
        }
    }
}
