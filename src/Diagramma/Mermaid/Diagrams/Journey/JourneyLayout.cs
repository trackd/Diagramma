using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Journey;

/// <summary>
/// User journey scene path: parse into a <see cref="MermaidDocument"/>, then lower the rows to the shared graph layout. Sections
/// become clusters, tasks rounded boxes chained in source order with a five-dot score. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class JourneyLayout {
    internal const int MaxLayoutNodes = MermaidLimits.MaxNodes;

    /// <summary>
    /// The cell drawing: Mermaid 13's task rows (diagram-journey's ascii.ts): the title, each section's name, and each task's name
    /// with its score, its marks and its actors, as <c>taskRow</c> writes them within <paramref name="availableWidth"/> columns.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int availableWidth, string? caption, out TextScene? scene) => Read(document, availableWidth, null, out scene, caption);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, chart, out _, null);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int availableWidth, PixelChart? chart, out TextScene? scene, string? caption) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        if (chart is not null)
            return Draw(document, chart);
        var nodes = new List<Node>();
        string? title = null, shownTitle = null;
        // Mermaid's label reader: "`…`" is markdown, other text only with markdownAlwaysOn; a label in bare backticks is as written.
        bool markdown = ThemeReader.MarkdownAlwaysOn(document);
        var tasks = new List<(int Node, int Section, string Name, double Score, string Actors, string? Band)>();
        string? band = null;
        int section = -1;
        int previous = -1;
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.JourneyDiagram:
                    keyword = document.Data<JourneyDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    title = Decode(MermaidText.WithoutComments(document.Text(text)));
                    if (!ValidDiagramLabel(title))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    shownTitle = MermaidLabelText.ReadPlain(document, text, markdown, title);
                    break;
                }
                case SyntaxKind.JourneySection: {
                    if (nodes.Count >= MaxLayoutNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "sections and tasks", host: false));
                    SourceSpan text = document.Data<JourneyTextData>(row).Text;
                    string name = Decode(MermaidText.WithoutComments(document.Text(text)));
                    if (!ValidDiagramLabel(name))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    name = MermaidLabelText.ReadPlain(document, text, markdown, name);
                    // `""` is a name: Mermaid 13 draws the quotes as written.
                    if (name.Length == 0)
                        return document.FailOnce(text, DiagnosticCode.InvalidSection);
                    section = nodes.Count;
                    // Mermaid keys a band by the name as written, blanks and all.
                    band = document.Text(SourceSpan.FromBounds(document.Data<JourneyTextData>(row).Keyword.Start, text.End)).ToString();
                    nodes.Add(new("$section" + section) { Label = name, Shape = ShapeKind.Cluster });
                    break;
                }
                case SyntaxKind.JourneyTask: {
                    if (nodes.Count >= MaxLayoutNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "sections and tasks", host: false));
                    ref JourneyTaskData data = ref document.Data<JourneyTaskData>(row);
                    string task = Decode(MermaidText.WithoutComments(document.Text(data.Name)));
                    if (!ValidDiagramLabel(task))
                        return document.FailOnce(data.Name, DiagnosticCode.InvalidLabelText);
                    task = MermaidLabelText.ReadPlain(document, data.Name, markdown, task);
                    string actors = data.Actors.IsEmpty ? string.Empty : Decode(MermaidText.WithoutComments(document.Text(data.Actors)));
                    if (!ValidDiagramLabel(actors))
                        return document.FailOnce(data.Actors, DiagnosticCode.InvalidLabelText);
                    if (actors.Length > 0)
                        actors = Actors(document, data.Actors, markdown, actors);
                    double score = data.Value;
                    tasks.Add((nodes.Count, section, task, score, actors, band));
                    int index = nodes.Count;
                    nodes.Add(new("$task" + index) { Label = task, Parent = section, Shape = ShapeKind.Text });
                    previous = index;
                    break;
                }
            }
        }

        // Mermaid draws a title with no tasks; with neither there is nothing to draw.
        if (previous < 0 && string.IsNullOrEmpty(title ?? caption))
            return document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        return Rows(document, nodes, tasks, shownTitle ?? CellText.WithoutBlankLines(caption), availableWidth, out scene) || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Rows(MermaidDocument document, List<Node> nodes, List<(int Node, int Section, string Name, double Score, string Actors, string? Band)> tasks, string? title, int width, out TextScene? scene) {
        List<CellText.Item> items = CellText.Begin();
        int y = string.IsNullOrEmpty(title) ? 0 : CellText.Lines(items, title, 0, 0);
        // The score column: past the widest task name and two blanks.
        int column = 0;
        foreach ((int Node, int Section, string Name, double Score, string Actors, string? Band) task in tasks)
            column = Math.Max(column, CellText.Widest(task.Name));
        column += 2;
        // Mermaid keys a task's band by its section's name: a section named again goes on without a header.
        string? band = null;
        var shapes = new (int X, int Y, int Width, int Height)[nodes.Count];
        foreach ((int Node, int Section, string Name, double Score, string Actors, string? Band) task in tasks) {
            if (task.Section >= 0 && task.Band != band) {
                // A section's name, a blank row above it unless it is the first row.
                band = task.Band;
                int top = y > 0 ? y + 1 : y;
                y = CellText.Lines(items, nodes[task.Section].Label, 0, top);
                shapes[task.Section] = (0, top, CellText.Widest(nodes[task.Section].Label), y - top);
            }
            y = TaskRow(items, task.Name, task.Score, task.Actors, y, column, width, out shapes[task.Node]);
        }
        for (int index = 0; index < nodes.Count; index++)
            CellText.Shape(items, shapes[index].X, shapes[index].Y, Math.Max(1, shapes[index].Width), Math.Max(1, shapes[index].Height), nodes[index].Id);
        for (int i = 1; i < tasks.Count; i++)
            CellText.Link(items, tasks[i - 1].Node, tasks[i].Node, directed: true);
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: true, out scene);
    }

    /// <summary>
    /// Mermaid's <c>taskRow</c>: the name from the left; the score at <paramref name="column"/>, or under the name when the row would pass
    /// <paramref name="width"/>; two blanks, a <c>●</c> for each point (rounded up) or a <c>○</c> for none; two blanks and the actors,
    /// each name taken to a new row two cells in when it would pass <paramref name="width"/>. Returns the row after it.
    /// </summary>
    private static int TaskRow(List<CellText.Item> items, string name, double value, string actors, int top, int column, int width, out (int X, int Y, int Width, int Height) shape) {
        int height = CellText.Lines(items, name, 0, top) - top;
        double drawn = Drawn(value);
        string score = drawn.ToString(CultureInfo.InvariantCulture);
        int marks = (int)Math.Ceiling(drawn);
        string symbol = marks == 0 ? "○" : new string('●', marks);
        bool stacked = column + score.Length + 2 + symbol.Length > width;
        int x = stacked ? 0 : column, row = stacked ? top + height : top, below = top + height;
        CellText.Label(items, x, row, score);
        CellText.Glyphs(items, x + score.Length + 2, row, symbol);
        int right = Math.Max(CellText.Widest(name), x + score.Length + 2 + symbol.Length);
        int col = x + score.Length + symbol.Length + 4, left = 0;
        foreach (Range range in actors.AsSpan().Split(','))
            left += actors.AsSpan()[range].Trim(" \t").IsEmpty ? 0 : 1;
        foreach (Range range in actors.AsSpan().Split(',')) {
            string actor = CellText.Clean(actors[range]);
            if (actor.Length == 0)
                continue;
            int size = CellText.Widest(actor);
            if (col > 0 && col + size > width) {
                col = size + 2 <= width ? 2 : 0;
                row = Math.Max(row + 1, below);
            }
            row = CellText.Lines(items, actor, col, row) - 1;
            col += TerminalCells.Measure(actor.AsSpan(actor.LastIndexOf('\n') + 1).TrimEnd(' '));
            right = Math.Max(right, col);
            if (--left > 0) {
                CellText.Label(items, col, row, ",");
                col += 2;
            }
        }
        int end = Math.Max(below, row + 1);
        shape = (0, top, right, end - top);
        return end;
    }

    /// <summary>
    /// The actors, each read as its own label (Mermaid splits them at commas first), joined by commas; <paramref name="decoded"/>
    /// when no label reads otherwise than <c>Decode</c> reads the list.
    /// </summary>
    private static string Actors(MermaidDocument document, SourceSpan span, bool markdown, string decoded) {
        ReadOnlySpan<char> written = MermaidText.WithoutComments(document.Text(span));
        if (!markdown && written.IndexOfAny('`', '<', '"') < 0)
            return decoded;
        var actors = new StringBuilder(written.Length);
        foreach (Range range in written.Split(',')) {
            if (range.Start.Value > 0)
                actors.Append(',');
            actors.Append(MermaidLabelText.ReadText(document, span, written[range], markdown).Text);
        }
        return actors.ToString();
    }

    /// <summary>The score a face is drawn at, as in Mermaid: NaN at the middle, the rest clamped to the scale.</summary>
    private static double Drawn(double score) => double.IsNaN(score) ? 3 : Math.Clamp(score, 0, 5);
}
