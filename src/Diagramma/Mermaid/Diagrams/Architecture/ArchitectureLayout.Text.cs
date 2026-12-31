using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>
/// The architecture diagram as text, as Mermaid 13 writes it (diagram-architecture's ascii.ts and ascii/): every service and group
/// a box with its id over its title (and a text icon over both), every junction a dot, all on the compass grid the pixels place
/// by (<see cref="Grid"/>), cells as wide and tall as the largest box, groups framed round their cells with room for
/// their titles. Each edge leaves and enters the cell outside its named side, ends on one side spread along it, and is numbered
/// on a straight stretch of its line; the edges, then any group title with no room in its frame, then the junctions and where
/// they are, are listed below the drawing (<c>[1] a.R --&gt; b.L</c>). Icons and the title are not drawn.
/// </summary>
internal static partial class ArchitectureLayout {
    private const int Up = CellSketch.Up, Right = CellSketch.Right, Down = CellSketch.Down, Left = CellSketch.Left;

    /// <summary>The cells a rectangle takes; its width and height count the border.</summary>
    private record struct CellBox(int X, int Y, int Width, int Height);

    /// <summary>One edge end: the box it is on (a node's, or its group's when it is on the group's border), its side and its place among the ends there.</summary>
    private readonly record struct CellEnd(int Box, char Side, int Slot, bool Border);

    /// <summary>A service's, group's or junction's text, for the text drawing.</summary>
    private sealed class CellItem {
        internal string Id = string.Empty;
        /// <summary>The title as written, or null when it has none.</summary>
        internal string? Title;
        /// <summary>A text icon, or null.</summary>
        internal string? IconText;
        /// <summary>Whether it names an icon (text has none, so it is dropped with a warning).</summary>
        internal bool Icon;
        internal SourceSpan Span;
        /// <summary>The lines drawn in its box: Mermaid's <c>labelsOf</c>.</summary>
        internal string[] Lines = [];
    }

    private static bool DrawText(MermaidDocument document, int mostColumns, List<Node> nodes, List<Edge> edges, List<CellItem> items, List<(bool Row, List<int> Nodes)> aligned, out TextScene? scene) {
        WorkWatch.Check();
        scene = null;
        TextDrops.Accessibility(document);
        foreach (CellItem item in items) {
            if (item.Icon) {
                TextDrops.Warn(document, item.Span, "service and group icons");
                break;
            }
        }
        if (nodes.Count == 0) {
            // Mermaid 13 writes nothing for a diagram with no services, groups or junctions, whatever its title.
            var empty = new CellCanvas(0, 0);
            empty.TryBuild(out string text);
            scene = empty.Scene(document.SourceMemory, text, outlineGlyphs: false).WithAscii(text);
            return true;
        }
        int count = nodes.Count;
        // A junction has no text (Mermaid's labels name only services and groups).
        for (int i = 0; i < count; i++)
            items[i].Lines = nodes[i].Shape == ShapeKind.InitialState ? [] : Lines(items[i]);

        // The ends on each side of each box, numbered in edge order (Mermaid's endsOf).
        var ends = new CellEnd[edges.Count * 2];
        var counts = new Dictionary<(int Box, char Side), int>();
        for (int i = 0; i < edges.Count; i++) {
            Edge edge = edges[i];
            ends[i * 2] = End(edge.From, edge.FromPort, edge.FromGroup);
            ends[(i * 2) + 1] = End(edge.To, edge.ToPort, edge.ToGroup);
        }

        // Each node's cell and each group's cells (columns and rows), on the grid the pixels place by.
        int[] column = new int[count];
        int[] row = new int[count];
        var span = new (int Columns, int Rows)[count];
        CompassPlacer grid = Grid(nodes, edges, aligned, out List<int> order, out int leaves);
        for (int i = 0; i < count; i++) {
            (column[order[i]], row[order[i]]) = grid.Cell(i);
            span[order[i]] = i < leaves ? (1, 1) : (grid.Columns(i - leaves), grid.Rows(i - leaves));
        }

        // Cell pitch: the widest and tallest box, with room for every frame round it and its title (Mermaid's geometry).
        int maxDepth = 0, titleHeight = 0, width = 1, height = 1;
        int[] depth = new int[count];
        for (int i = 0; i < count; i++) {
            if (nodes[i].Shape != ShapeKind.Cluster)
                continue;
            for (int at = i; at >= 0; at = nodes[at].Parent)
                depth[i] += nodes[at].Shape == ShapeKind.Cluster ? 1 : 0;
            maxDepth = Math.Max(maxDepth, depth[i]);
            titleHeight = Math.Max(titleHeight, items[i].Lines.Length);
        }
        for (int i = 0; i < count; i++) {
            string[] lines = items[i].Lines;
            width = Math.Max(width, Math.Max(Widest(lines) + 2, Ports(i, 'T', 'B')));
            height = Math.Max(height, Math.Max(lines.Length + 2, Ports(i, 'L', 'R')));
        }
        // Mermaid's gap between cells under a width limit, which the text always has; `ascii.padding: roomy` has 9 where they fit.
        int gap = t_roomy ? 9 : 3;
        int pitchX = width + (4 * maxDepth) + gap, pitchY = height + (2 * (titleHeight + 2) * maxDepth) + gap;
        var xs = new SortedSet<int>();
        var ys = new SortedSet<int>();
        for (int i = 0; i < count; i++) {
            xs.Add(column[i]);
            ys.Add(row[i]);
            if (nodes[i].Shape == ShapeKind.Cluster) {
                xs.Add(column[i] + span[i].Columns - 1);
                ys.Add(row[i] + span[i].Rows - 1);
            }
        }
        Dictionary<int, int> rankX = Ranks(xs, pitchX), rankY = Ranks(ys, pitchY);
        // Mermaid's columns are all as wide as the widest box and the deepest nesting of frames. A drawing over the size limit so has
        // each as wide as its own boxes, with room for the frames that stand between it and the next, and as many lanes as then fit.
        Dictionary<int, int>? halves = null;
        if (AcrossAll() > mostColumns) {
            for (int lanes = 9; lanes >= 5 && (halves is null || AcrossAll() > mostColumns); lanes--)
                halves = Columns(lanes);
        }
        var boxes = new CellBox[count];
        for (int i = 0; i < count; i++) {
            if (nodes[i].Shape == ShapeKind.Cluster) {
                int outer = maxDepth - depth[i] + 1;
                int xa = rankX[column[i]] - Half(column[i]) - (2 * outer);
                int last = column[i] + span[i].Columns - 1;
                int xb = rankX[last] + Half(last) + (2 * outer);
                int ya = rankY[row[i]] - Ceiling(height) - ((titleHeight + 2) * outer);
                int yb = rankY[row[i] + span[i].Rows - 1] + Ceiling(height) + outer;
                boxes[i] = new(xa, ya, xb - xa + 1, yb - ya + 1);
                continue;
            }
            bool junction = nodes[i].Shape == ShapeKind.InitialState;
            int w = junction ? 1 : Math.Max(Widest(items[i].Lines) + 2, Ports(i, 'T', 'B'));
            int h = junction ? 1 : Math.Max(items[i].Lines.Length + 2, Ports(i, 'L', 'R'));
            boxes[i] = new(rankX[column[i]] - (w / 2), rankY[row[i]] - (h / 2), w, h);
        }

        // Each edge from the cell outside its source's side to the cell outside its target's, by Mermaid's seeded route, its
        // colliding stretches repaired.
        var routes = new List<(int X, int Y)>[edges.Count];
        var routeEdges = new RouteEdge[edges.Count];
        int left = int.MaxValue, top = int.MaxValue, pageWidth = 0, pageHeight = 0;
        foreach (CellBox box in boxes) {
            (left, top) = (Math.Min(left, box.X), Math.Min(top, box.Y));
            (pageWidth, pageHeight) = (Math.Max(pageWidth, box.X + box.Width + gap), Math.Max(pageHeight, box.Y + box.Height + gap));
        }
        for (int i = 0; i < edges.Count; i++) {
            CellEnd source = ends[i * 2], target = ends[(i * 2) + 1];
            routes[i] = Route(source, target);
            routeEdges[i] = new(i, source.Box, target.Box, Into(source.Side), Into(target.Side));
        }
        if ((long)pageWidth * pageHeight > CellSketch.MaxCells)
            return document.Fail(default, DiagnosticCode.DrawingTooLarge);
        var unresolved = new SortedSet<int>();
        Repair(new RouteField(pageWidth, pageHeight, nodes, boxes), routeEdges, routes, unresolved);
        if (unresolved.Count > 0) {
            // Mermaid's ASCII_ROUTE, naming the edges by their numbers in the list below the drawing.
            var names = new StringBuilder();
            foreach (int edge in unresolved)
                names.Append(names.Length == 0 ? "[" : ", [").Append((edge + 1).ToString(CultureInfo.InvariantCulture)).Append(']');
            document.Report(DiagnosticSeverity.Warning, edges[unresolved.Min].SourceSpan ?? default, DiagnosticCode.StraightRoutes,
                $"No free lane for architecture edges {names}; their lines touch other lines or text.", default);
        }
        for (int i = 0; i < edges.Count; i++) {
            foreach ((int x, int y) in routes[i])
                (left, top) = (Math.Min(left, x), Math.Min(top, y));
        }
        // From the first row and column anything takes.
        for (int i = 0; i < count; i++)
            boxes[i] = boxes[i] with { X = boxes[i].X - left, Y = boxes[i].Y - top };
        foreach (List<(int X, int Y)> route in routes) {
            for (int p = 0; p < route.Count; p++)
                route[p] = (route[p].X - left, route[p].Y - top);
        }
        string ascii = Drawing(true).Write();
        return Drawing(false).Arrange(document, ascii, out scene);

        CellEnd End(int node, char side, bool group) {
            int box = group && nodes[node].Parent >= 0 ? nodes[node].Parent : node;
            ref int seen = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(counts, (box, side), out _);
            return new(box, side, seen++, box != node);
        }

        int Half(int line) {
            return halves is null ? Ceiling(width) : halves[line];
        }

        // The columns from the left of the first to the right of the last, with their frames.
        int AcrossAll() {
            return rankX[xs.Max] + Half(xs.Max) - rankX[xs.Min] + Half(xs.Min) + (4 * maxDepth) + 1;
        }

        // Places each column by its own boxes, that many cells between them, and gives half the room each takes.
        Dictionary<int, int> Columns(int lanes) {
            var half = new Dictionary<int, int>(xs.Count);
            foreach (int line in xs)
                half[line] = 1;
            for (int i = 0; i < count; i++) {
                int wide = Ceiling(Math.Max(Widest(items[i].Lines) + 2, Ports(i, 'T', 'B')));
                half[column[i]] = Math.Max(half[column[i]], wide);
            }
            int at = 0, previous = -1;
            foreach (int line in xs) {
                int before = 0, after = 0;
                for (int i = 0; i < count; i++) {
                    if (nodes[i].Shape != ShapeKind.Cluster)
                        continue;
                    int frame = 2 * (maxDepth - depth[i] + 1);
                    if (column[i] == line)
                        before = Math.Max(before, frame);
                    if (previous >= 0 && column[i] + span[i].Columns - 1 == previous)
                        after = Math.Max(after, frame);
                }
                at += (previous < 0 ? 2 : half[previous] + after + lanes) + before + half[line];
                rankX[line] = at;
                previous = line;
            }
            return half;
        }

        int Ports(int box, char a, char b) {
            return (2 * Math.Max(counts.GetValueOrDefault((box, a)), counts.GetValueOrDefault((box, b)))) + 1;
        }

        // Mermaid's position: the cell outside an end's side, ends on one side two cells apart round its middle (a group's
        // middle two cells lower on its left and right, clear of its title).
        (int X, int Y) Port(CellEnd end) {
            CellBox box = boxes[end.Box];
            int direction = Outward(end.Side);
            bool across = direction is Left or Right;
            int ends = counts.GetValueOrDefault((end.Box, end.Side), 1);
            int length = across ? box.Height : box.Width;
            int middle = (length / 2) + (end.Border && across ? 2 : 0);
            int offset = length == 1 ? 0 : Math.Min(length - 2, Math.Max(1, middle + (2 * end.Slot) - ends + 1));
            int x = across ? box.X + (direction == Right ? box.Width - 1 : 0) : box.X + offset;
            int y = across ? box.Y + offset : box.Y + (direction == Down ? box.Height - 1 : 0);
            return (x + Dx(direction), y + Dy(direction));
        }

        // Mermaid's seed, snapped: a step out of each side, joined by one bend, or two halfway between when the sides are parallel.
        List<(int X, int Y)> Route(CellEnd source, CellEnd target) {
            (int X, int Y) s = Port(source), t = Port(target);
            int u = Outward(source.Side), v = Outward(target.Side);
            (int X, int Y) p = (s.X + Dx(u), s.Y + Dy(u)), q = (t.X + Dx(v), t.Y + Dy(v));
            var corners = new List<(int X, int Y)>(6);
            Snap(corners, s);
            Snap(corners, p);
            if (Dx(u) != 0 && Dx(v) != 0) {
                int x = FloorHalf(p.X + q.X);
                Snap(corners, (x, p.Y));
                Snap(corners, (x, q.Y));
            }
            else if (Dy(u) != 0 && Dy(v) != 0) {
                int y = FloorHalf(p.Y + q.Y);
                Snap(corners, (p.X, y));
                Snap(corners, (q.X, y));
            }
            else {
                Snap(corners, Dx(u) != 0 ? (q.X, p.Y) : (p.X, q.Y));
            }

            Snap(corners, q);
            Snap(corners, t);
            return corners;
        }

        // Draws the drawing in one charset (Mermaid's drawArchitecture).
        CellSketch Drawing(bool plain) {
            var sketch = new CellSketch(plain);
            for (int i = 0; i < count; i++) {
                if (nodes[i].Shape == ShapeKind.Cluster)
                    sketch.BoxFrame(boxes[i].X, boxes[i].Y, boxes[i].Width, boxes[i].Height);
            }
            for (int i = 0; i < count; i++) {
                if (nodes[i].Shape is not (ShapeKind.Cluster or ShapeKind.InitialState))
                    sketch.BoxFrame(boxes[i].X, boxes[i].Y, boxes[i].Width, boxes[i].Height);
            }
            var legend = new List<string>(edges.Count + 4);
            var cells = new List<(int X, int Y)>[edges.Count];
            for (int i = 0; i < edges.Count; i++) {
                List<(int X, int Y)> path = cells[i] = RouteCells(routes[i]);
                CellEnd a = ends[i * 2], b = ends[(i * 2) + 1];
                Line(sketch, path, Into(a.Side), Into(b.Side));
                if (path.Count > 0) {
                    Head(path[0], a, edges[i].FromArrow);
                    Head(path[^1], b, edges[i].Arrow);
                }
                Key(legend, i);
            }
            Titles(sketch, legend);
            for (int i = 0; i < edges.Count; i++)
                Number(sketch, cells[i], i);
            for (int i = 0; i < count; i++) {
                if (nodes[i].Shape != ShapeKind.InitialState)
                    continue;
                char mark = plain ? '*' : '●';
                sketch.Put(boxes[i].X, boxes[i].Y, mark);
                legend.Add(string.Create(CultureInfo.InvariantCulture, $"{mark} {items[i].Id} ({boxes[i].X},{boxes[i].Y})"));
            }
            for (int i = 0; i < count; i++) {
                if (nodes[i].Shape is ShapeKind.Cluster or ShapeKind.InitialState)
                    continue;
                string[] lines = items[i].Lines;
                int first = boxes[i].Y + ((boxes[i].Height - lines.Length) / 2);
                for (int l = 0; l < lines.Length; l++)
                    sketch.Text(boxes[i].X + ((boxes[i].Width - TerminalCells.Measure(lines[l])) / 2), first + l, lines[l]);
            }
            int below = sketch.Rows + 1;
            for (int l = 0; l < legend.Count; l++)
                sketch.Text(0, below + l, legend[l]);
            return sketch;

            // The border cell an end leaves becomes a tee when a line runs along it; an arrowhead replaces the end's cell.
            void Head((int X, int Y) at, CellEnd end, bool arrow) {
                int inward = Into(end.Side), outward = Opposite(inward);
                (int x, int y) = (at.X + Dx(inward), at.Y + Dy(inward));
                if (sketch.At(x, y) != ' ')
                    sketch.Put(x, y, Tee(outward, plain));
                if (arrow)
                    sketch.Put(at.X, at.Y, Arrowhead(inward, plain));
            }
        }

        // Mermaid's edgeKey: the edge's number, its ends with their sides (a group's border as `group g.R`), and its label.
        void Key(List<string> legend, int i) {
            CellEnd a = ends[i * 2], b = ends[(i * 2) + 1];
            Edge edge = edges[i];
            string line = string.Concat($"[{(i + 1).ToString(CultureInfo.InvariantCulture)}] ", EndName(a), edge.FromArrow ? " <--" : " --", edge.Arrow ? "> " : " ", EndName(b));
            if (edge.Label.Length == 0) {
                legend.Add(line);
                return;
            }
            bool first = true;
            foreach (Range range in edge.Label.AsSpan().Split('\n')) {
                legend.Add(first ? string.Concat(line, "  ", edge.Label.AsSpan(range)) : string.Concat("    ", edge.Label.AsSpan(range)));
                first = false;
            }
        }

        string EndName(CellEnd end) {
            return string.Concat(end.Border ? "group " : string.Empty, items[end.Box].Id, ".", end.Side.ToString());
        }

        // Each group's title inside its frame's top-left, moved right past what is drawn there; with no room, listed below.
        void Titles(CellSketch sketch, List<string> legend) {
            for (int i = 0; i < count; i++) {
                if (nodes[i].Shape != ShapeKind.Cluster)
                    continue;
                CellBox box = boxes[i];
                string[] lines = items[i].Lines;
                int w = Widest(lines);
                int at = box.X + 1;
                while (at + w < box.X + box.Width && !Clear(sketch, at, box.Y + 1, w, lines.Length))
                    at++;
                if (at + w >= box.X + box.Width) {
                    legend.Add(string.Create(CultureInfo.InvariantCulture, $"group {items[i].Id} ({box.X},{box.Y})"));
                    legend.AddRange(lines);
                    continue;
                }
                for (int l = 0; l < lines.Length; l++)
                    sketch.Text(at, box.Y + 1 + l, lines[l]);
            }
        }
    }

    /// <summary>Mermaid's <c>labelsOf</c>: a text icon's lines, then the id over the title (the id alone when the title is the id or none).</summary>
    private static string[] Lines(CellItem item) {
        var lines = new List<string>(4);
        if (item.IconText is { } icon)
            Split(lines, icon);
        int start = lines.Count;
        if (item.Title is { } title && !string.IsNullOrWhiteSpace(title))
            Split(lines, title);
        if (lines.Count == start || (lines.Count == start + 1 && lines[start] == item.Id))
            lines.RemoveRange(start, lines.Count - start);
        else
            lines.Insert(start, item.Id);
        if (lines.Count == start)
            lines.Add(item.Id);
        return [.. lines];

        static void Split(List<string> lines, string text) {
            foreach (Range range in text.AsSpan().Split('\n'))
                lines.Add(text.AsSpan(range).Trim().ToString()); // Mermaid's label lines are trimmed, a no-break space too.
        }
    }

    private static int Widest(string[] lines) {
        int widest = 0;
        foreach (string line in lines)
            widest = Math.Max(widest, TerminalCells.Measure(line));
        return widest;
    }

    /// <summary>Mermaid's <c>ranks</c>: each grid line taken, in order, a pitch apart after a margin of half a pitch and two.</summary>
    private static Dictionary<int, int> Ranks(SortedSet<int> lines, int pitch) {
        var ranks = new Dictionary<int, int>(lines.Count);
        int margin = Ceiling(pitch) + 2, index = 0;
        foreach (int line in lines)
            ranks[line] = margin + (index++ * pitch);
        return ranks;
    }

    /// <summary>Half of <paramref name="value"/>, rounded up, as JavaScript's <c>Math.ceil(v / 2)</c>.</summary>
    private static int Ceiling(int value) => (int)Math.Ceiling(value / 2.0);

    /// <summary>Half of <paramref name="value"/>, rounded down, as JavaScript's <c>Math.floor(v / 2)</c>.</summary>
    private static int FloorHalf(int value) => (int)Math.Floor(value / 2.0);

    private static int Dx(int direction) => direction == Right ? 1 : direction == Left ? -1 : 0;
    private static int Dy(int direction) => direction == Down ? 1 : direction == Up ? -1 : 0;
    private static int Opposite(int direction) => (direction + 2) % 4;

    /// <summary>The way out of a side.</summary>
    private static int Outward(char side) => side switch { 'L' => Left, 'R' => Right, 'T' => Up, _ => Down };

    /// <summary>The way from an end's cell into the box behind it.</summary>
    private static int Into(char side) => Opposite(Outward(side));

    private static char Tee(int direction, bool plain) => plain ? '+' : direction switch { Up => '┴', Right => '├', Down => '┬', _ => '┤' };

    private static char Arrowhead(int direction, bool plain) =>
        direction switch { Up => plain ? '^' : '▲', Down => plain ? 'v' : '▼', Left => plain ? '<' : '◄', _ => plain ? '>' : '►' };

    /// <summary>Mermaid's <c>snapRoute</c> step: adds a corner, first dropping one that lies on the line to it or turns back on it, never repeating one.</summary>
    private static void Snap(List<(int X, int Y)> corners, (int X, int Y) point) {
        while (corners.Count >= 2) {
            (int X, int Y) last = corners[^1], before = corners[^2];
            if (before.X == last.X != (last.X == point.X) || before.Y == last.Y != (last.Y == point.Y))
                break;
            corners.RemoveAt(corners.Count - 1);
        }
        if (corners.Count > 0 && corners[^1] == point)
            return;
        corners.Add(point);
    }

    /// <summary>Mermaid's <c>cellsOf</c>: the cells a corner line passes, in order.</summary>
    private static List<(int X, int Y)> RouteCells(List<(int X, int Y)> corners) {
        var cells = new List<(int X, int Y)>();
        for (int i = 0; i < corners.Count; i++) {
            if (i == 0) {
                cells.Add(corners[0]);
                continue;
            }
            (int X, int Y) from = corners[i - 1], to = corners[i];
            int dx = Math.Sign(to.X - from.X), dy = Math.Sign(to.Y - from.Y), length = Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y);
            for (int k = 1; k <= length; k++)
                cells.Add((from.X + (dx * k), from.Y + (dy * k)));
        }
        return cells;
    }

    /// <summary>The direction from a cell to the next one on its row or column.</summary>
    private static int Toward((int X, int Y) from, (int X, int Y) to) =>
        to.X != from.X ? to.X > from.X ? Right : Left : to.Y > from.Y ? Down : Up;

    /// <summary>Mermaid's <c>drawLineCells</c>: each cell's arms toward its neighbours, its ends' arms into their boxes, merged with what is drawn.</summary>
    private static void Line(CellSketch sketch, List<(int X, int Y)> cells, int intoSource, int intoTarget) {
        int last = cells.Count - 1;
        for (int i = 0; i <= last; i++) {
            int arms = 0;
            if (i > 0)
                arms |= CellSketch.Arm(Toward(cells[i], cells[i - 1]));
            if (i < last)
                arms |= CellSketch.Arm(Toward(cells[i], cells[i + 1]));
            if (i == 0)
                arms |= CellSketch.Arm(intoSource);
            if (i == last)
                arms |= CellSketch.Arm(intoTarget);
            char glyph = CellSketch.GlyphFor(arms, sketch.Ascii);
            if (glyph != '\0')
                sketch.Draw(cells[i].X, cells[i].Y, glyph);
        }
    }

    /// <summary>Mermaid's <c>markRoute</c>: the edge's number on the straight stretch nearest its middle that holds it.</summary>
    private static void Number(CellSketch sketch, List<(int X, int Y)> path, int index) {
        string marker = (index + 1).ToString(CultureInfo.InvariantCulture);
        int middle = path.Count / 2;
        char horizontal = sketch.Ascii ? '-' : '─', vertical = sketch.Ascii ? '|' : '│';
        for (int offset = 0; offset < path.Count; offset++) {
            int at = (middle + offset) % path.Count;
            if (at == 0 || at + marker.Length > path.Count - 1)
                continue;
            (int x, int y) = path[at];
            int start;
            if (marker.Length == 1 && sketch.At(x, y) == vertical) {
                start = x;
            }
            else {
                int dx = path[at + 1].X < x ? -1 : 1;
                bool straight = true;
                for (int k = 0; k < marker.Length && straight; k++)
                    straight = path[at + k].X == x + (k * dx) && path[at + k].Y == y && sketch.At(path[at + k].X, y) == horizontal;
                if (!straight)
                    continue;
                start = dx > 0 ? x : x - marker.Length + 1;
            }
            sketch.Text(start, y, marker);
            return;
        }
    }

    /// <summary>Whether no cell of the rectangle has anything drawn.</summary>
    private static bool Clear(CellSketch sketch, int x, int y, int width, int height) {
        for (int row = 0; row < height; row++) {
            for (int column = 0; column < width; column++) {
                if (sketch.At(x + column, y + row) != ' ')
                    return false;
            }
        }
        return true;
    }
}
