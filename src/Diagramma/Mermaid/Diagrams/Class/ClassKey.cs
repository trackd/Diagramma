using System.Buffers;
using System.Text;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>
/// The key Mermaid 13's text output writes under a class drawing (diagram-class's ascii.ts and ascii/edges.ts), after a blank row: a line
/// for each kind of end marker drawn, in the order the relations first draw it (<c>markerKey</c>: the line and the marker, then its
/// name), then a line for each relationship at each cell where two relationships' lines cross (<c>crossingKey</c>). The crossing cell
/// itself is drawn <c>×</c>. A drawing with no marker and no crossing has no key.
/// </summary>
internal sealed class ClassKey(List<string> markers) {
    private readonly List<string> _markers = markers;
    /// <summary>The key of the class drawing just laid out on this thread, which the scene parser writes under it once the title is on.</summary>
    [ThreadStatic]
    internal static ClassKey? t_drawn;

    /// <summary>The marker lines of a drawing's relations; null when it has no marker and too few relations and notes to cross.</summary>
    internal static ClassKey? Of(List<Edge> edges, int notes) {
        List<string>? lines = null;
        int relations = 0;
        foreach (Edge edge in edges) {
            if (!edge.ClassEnds)
                continue;
            relations++;
            for (int end = 0; end < 2; end++) {
                EdgeMarker marker = (end == 0 ? edge.FromMarker : edge.ToMarker) ?? EdgeMarker.None;
                string? line = marker switch {
                    EdgeMarker.HollowDiamond => "◇ aggregation (whole)",
                    EdgeMarker.Diamond => "◆ composition (owner)",
                    EdgeMarker.Circle => "○ lollipop interface",
                    EdgeMarker.Triangle => edge.Dotted ? "▷ realization" : "▷ inheritance",
                    EdgeMarker.Arrow => edge.Dotted ? "► dependency" : "► association",
                    _ => null,
                };
                if (line is null)
                    continue;
                line = (edge.Dotted ? "┄" : "─") + line;
                if (!(lines ??= []).Contains(line))
                    lines.Add(line);
            }
        }
        return lines is null && relations + notes < 2 ? null : new ClassKey(lines ?? []);
    }

    /// <summary>
    /// The key written under <paramref name="scene"/>, the drawing <paramref name="drawn"/> with the title above it, if any: the crossings of
    /// the drawn relationships, each numbered by its row and column in the whole text from one, as Mermaid 13 numbers them.
    /// </summary>
    internal static TextScene Append(TextScene drawn, ClassKey key, TextScene scene) {
        List<string> lines = key._markers;
        int heading = scene.Height - drawn.Height;
        ReadOnlySpan<Link> links = drawn.Links.Span;
        ReadOnlySpan<SceneStroke> strokes = drawn.Strokes.Span;
        ReadOnlySpan<SceneShape> shapes = drawn.Shapes.Span;
        // Each cell's first relationship, and the cells two relationships share, in the order the relationships reach them: each
        // crossing's cell, and its relationships as a chain through members (a relationship and the next member, or -1).
        int area = drawn.Width * drawn.Height;
        int[] owner = ArrayPool<int>.Shared.Rent(area), crossingAt = ArrayPool<int>.Shared.Rent(area);
        List<int> cells = [];
        List<(int Link, int Next)> members = [];
        List<(int First, int Last)> chains = [];
        try {
            owner.AsSpan(0, area).Fill(-1);
            crossingAt.AsSpan(0, area).Fill(-1);
            // Mermaid 13 tracks every edge's cells, its notes' edges first (drawEdges over the view's edges, prepare.ts noteViews).
            for (int order = 0; order < 2 * links.Length; order++) {
                int index = order % links.Length;
                Link link = links[index];
                if (order < links.Length ? !IsNote(link, shapes) : link.Relation == RelationKind.Flow)
                    continue;
                for (int s = link.FirstStroke; s < link.FirstStroke + link.StrokeCount; s++) {
                    SceneStroke stroke = strokes[s];
                    int dx = Math.Sign(stroke.X2 - stroke.X1), dy = Math.Sign(stroke.Y2 - stroke.Y1);
                    int length = Math.Abs(stroke.X2 - stroke.X1) + Math.Abs(stroke.Y2 - stroke.Y1);
                    for (int step = 0; step <= length; step++) {
                        int x = stroke.X1 + (dx * step), y = stroke.Y1 + (dy * step);
                        if ((uint)x >= (uint)drawn.Width || (uint)y >= (uint)drawn.Height)
                            continue;
                        int cell = (y * drawn.Width) + x;
                        if (owner[cell] < 0) {
                            owner[cell] = index;
                            continue;
                        }
                        if (owner[cell] == index)
                            continue;
                        int found = crossingAt[cell];
                        if (found < 0) {
                            crossingAt[cell] = cells.Count;
                            cells.Add(cell);
                            members.Add((owner[cell], members.Count + 1));
                            members.Add((index, -1));
                            chains.Add((members.Count - 2, members.Count - 1));
                            continue;
                        }
                        bool known = false;
                        for (int member = chains[found].First; member >= 0 && !known; member = members[member].Next)
                            known = members[member].Link == index;
                        if (known)
                            continue;
                        members[chains[found].Last] = (members[chains[found].Last].Link, members.Count);
                        members.Add((index, -1));
                        chains[found] = (chains[found].First, members.Count - 1);
                    }
                }
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(owner);
        }
        try {
            return lines.Count == 0 && cells.Count == 0 ? scene : Write(drawn, key, scene, heading, crossingAt, cells, members, chains);
        }
        finally {
            ArrayPool<int>.Shared.Return(crossingAt);
        }
    }

    // The drawing with its crossings drawn × and the key under it; crossingAt has each crossing's place at its cell, -1 elsewhere.
    private static TextScene Write(TextScene drawn, ClassKey key, TextScene scene, int heading, int[] crossingAt, List<int> cells, List<(int Link, int Next)> members,
        List<(int First, int Last)> chains) {
        ReadOnlySpan<Link> links = drawn.Links.Span;
        ReadOnlySpan<SceneShape> shapes = drawn.Shapes.Span;
        // A dense graph has hundreds of thousands of crossings. The key of a drawing past the size limit of the other types lists as many
        // as such a drawing has rows, and counts the rest: each crossing is still drawn ×.
        int most = drawn.Width <= Parsing.SceneParser.MaxCellColumns && drawn.Height <= MermaidLimits.MaxTextRows && drawn.Width * drawn.Height <= MermaidLimits.MaxTextCells
            ? int.MaxValue : MermaidLimits.MaxLongTextRows;
        var keys = new List<string>(key._markers.Count + Math.Min(members.Count, most));
        keys.AddRange(key._markers);
        int listed = 0;
        for (int c = 0; c < cells.Count && listed < most; c++) {
            int cell = cells[c];
            for (int member = chains[c].First; member >= 0 && listed < most; member = members[member].Next, listed++) {
                Link link = links[members[member].Link];
                // A note's edge goes from the note (`note0`, as Mermaid names it) to its class.
                string names = IsNote(link, shapes)
                    ? string.Concat(shapes[link.From].Id.AsSpan(1), " to ", Id(shapes[link.To].Id))
                    : string.Concat(Id(shapes[link.From].Id), " to ", Id(shapes[link.To].Id));
                keys.Add(string.Create(CultureInfo.InvariantCulture,
                    $"× ({(cell / drawn.Width) + heading + 1},{(cell % drawn.Width) + 1}) {names}{(link.Label.Length > 0 ? " (" + link.Label + ")" : "")}"));
            }
        }
        if (listed < members.Count)
            keys.Add(string.Create(CultureInfo.InvariantCulture, $"× {members.Count - listed} more"));
        // The drawing with each crossing drawn ×, a blank row, and the key, its names as labels.
        int capacity = scene.Drawing.Length + 2;
        foreach (string line in keys)
            capacity += line.Length + 1;
        var text = new StringBuilder(capacity);
        int row = 0, column = 0;
        ReadOnlySpan<char> drawing = scene.Drawing;
        for (int offset = 0; offset < drawing.Length;) {
            if (drawing[offset] == '\n') {
                text.Append('\n');
                row++;
                column = 0;
                offset++;
                continue;
            }
            int length = TerminalCells.NextCellLength(drawing[offset..]);
            int drawnRow = row - heading;
            if ((uint)drawnRow < (uint)drawn.Height && (uint)column < (uint)drawn.Width && crossingAt[(drawnRow * drawn.Width) + column] >= 0)
                text.Append('×');
            else
                text.Append(drawing.Slice(offset, length));
            column += TerminalCells.Measure(drawing.Slice(offset, length));
            offset += length;
        }
        // Mermaid writes the drawing to its last drawn row: a lollipop's interface has a blank row under its name.
        int height = scene.Height;
        while (height > 1) {
            int start = text.Length;
            while (start > 0 && text[start - 1] != '\n')
                start--;
            int blank = start;
            while (blank < text.Length && text[blank] == ' ')
                blank++;
            if (start == 0 || blank < text.Length)
                break;
            text.Length = start - 1;
            height--;
        }
        text.Append('\n');
        // The glyphs before each name (a marker's line and the marker, or a crossing's ×) are cells of the drawing, which the ASCII
        // charset writes as Mermaid's (`-O`, `.T`, `x`); the name is text. The raster font has no such glyph, so a raster draws the names.
        SceneLabel[] labels = new SceneLabel[scene.Labels.Length + keys.Count];
        scene.Labels.Span.CopyTo(labels);
        int width = scene.Width;
        for (int i = 0; i < keys.Count; i++) {
            int name = keys[i].IndexOf(' ') + 1;
            string named = BidiText.ForCells(keys[i][name..]);
            text.Append('\n').Append(keys[i], 0, name).Append(named);
            labels[scene.Labels.Length + i] = new(name, height + 1 + i, named);
            width = Math.Max(width, TerminalCells.Measure(keys[i]));
        }
        return new TextScene(width, height + 1 + keys.Count, scene.SourceMemory, text.ToString(), scene.Strokes, scene.Shapes, labels, scene.Arrows, scene.Links) {
            ClassGlyphs = true,
        };

        // A lollipop's interface is named by its id, as Mermaid names it (`interface0`).
        static string Id(string id) => id.StartsWith(ClassLayout.InterfacePrefix, StringComparison.Ordinal) ? id[1..] : id;
    }

    /// <summary>Whether <paramref name="link"/> is a note's edge, from its <c>$note</c> box to the class.</summary>
    private static bool IsNote(Link link, ReadOnlySpan<SceneShape> shapes) =>
        link.Relation == RelationKind.Flow && shapes[link.From].Id.StartsWith(NoteLayout.NotePrefix, StringComparison.Ordinal);
}
