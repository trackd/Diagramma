using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Timeline;

/// <summary>
/// Timeline scene path: parse into a <see cref="MermaidDocument"/>, then lower the rows to the shared graph layout, left to right.
/// Sections become clusters; each period is a rounded box whose label lists its events. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class TimelineLayout {
    internal const int MaxLayoutNodes = MermaidLimits.MaxNodes;
    internal const int MaxLayoutEdges = MermaidLimits.MaxEdges;

    /// <summary>
    /// The cell drawing: Mermaid 13's period columns (diagram-timeline's ascii.ts, <c>lr</c>), or rows for <c>timeline TD</c> (<c>td</c>), each
    /// period with its events under it on <c>├─</c> and <c>└─</c> branches, section by section, within <paramref name="availableWidth"/> columns.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int availableWidth, string? caption, out TextScene? scene) => Read(document, availableWidth, caption, out scene);

    /// <summary>Draws authored rows using pixel budgets, without preparing the legacy cell graph.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Draw(document, chart);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int availableWidth, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var nodes = new List<Node>();
        string? title = null, shownTitle = null;
        // Mermaid's label reader: "`…`" is markdown, other text only with markdownAlwaysOn; a label in bare backticks is as written.
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "timeline", byDefault: false);
        int section = -1;
        int previous = -1;
        SourceSpan keyword = default;
        string direction = "LR";
        // Each group: its section's node, or -1 for the periods before the first section; each period: its node, group and events.
        var groupSections = new List<int>();
        var periods = new List<(int Node, int Group, string Label, List<string> Events)>();
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.TimelineDiagram:
                    keyword = document.Data<TimelineDiagramData>(row).Keyword;
                    if (document.Text(document.Data<TimelineDiagramData>(row).Direction).Equals("TD", StringComparison.OrdinalIgnoreCase))
                        direction = "TD";
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    title = Decode(MermaidText.WithoutComments(document.Text(text)));
                    if (!ValidDiagramLabel(title))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    shownTitle = MermaidLabelText.ReadPlain(document, text, markdown, title);
                    break;
                }
                case SyntaxKind.TimelineSection: {
                    SourceSpan text = document.Data<TimelineTextData>(row).Text;
                    string label = Decode(MermaidText.WithoutComments(document.Text(text)));
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    if (nodes.Count >= MaxLayoutNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "sections and periods", host: false));
                    label = MermaidLabelText.ReadPlain(document, text, markdown, label);
                    section = nodes.Count;
                    groupSections.Add(section);
                    nodes.Add(new("$section" + section) { Label = label, Shape = ShapeKind.Cluster });
                    break;
                }
                case SyntaxKind.TimelinePeriod: {
                    SourceSpan text = document.Data<TimelineTextData>(row).Text;
                    string label = Decode(MermaidText.WithoutComments(document.Text(text)));
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(text, DiagnosticCode.InvalidLabelText);
                    if (nodes.Count >= MaxLayoutNodes)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "sections and periods", host: false));
                    label = MermaidLabelText.ReadPlain(document, text, markdown, label);
                    if (groupSections.Count == 0)
                        groupSections.Add(-1);
                    periods.Add((nodes.Count, groupSections.Count - 1, label, []));
                    int index = nodes.Count;
                    nodes.Add(new("$time" + index) { Label = label, Parent = section, Shape = ShapeKind.RoundedRectangle });
                    // Each period after the first links to the one before it.
                    if (periods.Count > MaxLayoutEdges + 1)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(MaxLayoutEdges, "links between periods", host: false));

                    previous = index;
                    break;
                }
                case SyntaxKind.TimelineEvent: {
                    string label = Decode(MermaidText.WithoutComments(document.Text(current.Span)));
                    if (!ValidDiagramLabel(label))
                        return document.FailOnce(current.Span, DiagnosticCode.InvalidLabelText);
                    if (label.Length == 0)
                        return document.FailOnce(current.Span, DiagnosticCode.InvalidEvent);
                    label = MermaidLabelText.ReadPlain(document, current.Span, markdown, label);
                    nodes[previous].Label += "\n" + label;
                    periods[^1].Events.Add(label);
                    break;
                }
            }
        }

        // Mermaid draws a title or sections with no periods; with none of them there is nothing to draw.
        if (previous < 0 && groupSections.Count == 0 && string.IsNullOrEmpty(title ?? caption))
            return document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        return Columns(document, nodes, groupSections, periods, shownTitle ?? CellText.WithoutBlankLines(caption), direction == "TD", availableWidth, out scene) || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Columns(MermaidDocument document, List<Node> nodes, List<int> groups, List<(int Node, int Group, string Label, List<string> Events)> periods, string? title, bool down, int width, out TextScene? scene) {
        List<CellText.Item> items = CellText.Begin();
        var shapes = new (int X, int Y, int Width, int Height)[nodes.Count];
        int y = string.IsNullOrEmpty(title) ? 0 : CellText.Lines(items, title, 0, 0);
        int first = 0;
        for (int group = 0; group < groups.Count; group++) {
            int section = groups[group];
            if (section >= 0) {
                // A section's name, a blank row above it unless it is the first row.
                if (y > 0)
                    y++;
                int top = y;
                y = CellText.Lines(items, nodes[section].Label, 0, y);
                shapes[section] = (0, top, CellText.Widest(nodes[section].Label), y - top);
            }
            int end = first;
            while (end < periods.Count && periods[end].Group == group)
                end++;
            y = down ? Rows(items, periods, first, end, y, width, shapes) : Bands(items, periods, first, end, y, width, shapes);
            first = end;
        }
        for (int index = 0; index < nodes.Count; index++)
            CellText.Shape(items, shapes[index].X, shapes[index].Y, Math.Max(1, shapes[index].Width), Math.Max(1, shapes[index].Height), nodes[index].Id);
        for (int i = 1; i < periods.Count; i++)
            CellText.Link(items, periods[i - 1].Node, periods[i].Node, directed: false);
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: false, out scene);
    }

    /// <summary>
    /// Mermaid's <c>lr</c>: each period a column as wide as its name and its events past their branches, two blanks apart; a column that
    /// would pass <paramref name="width"/> starts a new band of columns, a blank row under the last.
    /// </summary>
    private static int Bands(List<CellText.Item> items, List<(int Node, int Group, string Label, List<string> Events)> periods, int first, int end, int top, int width, (int X, int Y, int Width, int Height)[] shapes) {
        int y = top, x = 0, bottom = top;
        for (int index = first; index < end; index++) {
            (int Node, int Group, string Label, List<string> Events) period = periods[index];
            int column = Math.Max(1, CellText.Widest(period.Label));
            foreach (string label in period.Events)
                column = Math.Max(column, CellText.Widest(label) + 3);
            if (x > 0 && x + column > width) {
                x = 0;
                y = bottom + 1;
            }
            int header = CellText.Lines(items, period.Label, x, y);
            int below = Events(items, period.Events, x, header);
            shapes[period.Node] = (x, y, column, below - y);
            bottom = Math.Max(bottom, below);
            x += column + 2;
        }
        return bottom;
    }

    /// <summary>
    /// Mermaid's <c>td</c>: each period's name from the left and its events past the widest name, or under the name when the widest name
    /// and event would pass <paramref name="width"/>.
    /// </summary>
    private static int Rows(List<CellText.Item> items, List<(int Node, int Group, string Label, List<string> Events)> periods, int first, int end, int top, int width, (int X, int Y, int Width, int Height)[] shapes) {
        int name = 0, events = 0;
        for (int index = first; index < end; index++) {
            name = Math.Max(name, CellText.Widest(periods[index].Label));
            foreach (string label in periods[index].Events)
                events = Math.Max(events, CellText.Widest(label));
        }
        bool stacked = name + 4 + events > width;
        int y = top;
        for (int index = first; index < end; index++) {
            (int Node, int Group, string Label, List<string> Events) period = periods[index];
            int below = CellText.Lines(items, period.Label, 0, y);
            int x = stacked ? 0 : name + 1;
            int after = Events(items, period.Events, x, stacked ? below : y);
            int bottom = Math.Max(below, after);
            int widest = CellText.Widest(period.Label);
            foreach (string label in period.Events)
                widest = Math.Max(widest, x + 3 + CellText.Widest(label));
            shapes[period.Node] = (0, y, widest, bottom - y);
            y = bottom;
        }
        return y;
    }

    /// <summary>Mermaid's <c>events</c>: each event behind <c>├─ </c>, the last behind <c>└─ </c>, a <c>│</c> beside the lines of all but the last.</summary>
    private static int Events(List<CellText.Item> items, List<string> events, int x, int top) {
        int y = top;
        for (int i = 0; i < events.Count; i++) {
            bool last = i == events.Count - 1;
            CellText.Glyphs(items, x, y, last ? "└─" : "├─");
            int height = CellText.Lines(items, events[i], x + 3, y) - y;
            for (int line = 1; !last && line < height; line++)
                CellText.Glyphs(items, x, y + line, "│");
            y += height;
        }
        return y;
    }
}
