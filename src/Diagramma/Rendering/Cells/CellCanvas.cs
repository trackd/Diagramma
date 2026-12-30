using System.Buffers;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using static Diagramma.Rendering.Scenes.SceneComposer;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Rendering.Palette;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Rendering.Cells;

internal sealed class CellCanvas(int width, int height) {
    /// <summary>One cell: the glyph put there, or none, and the line arms through it (bits 1 up, 2 right, 4 down, 8 left; 16 thick across, 32 thick down, 64 thick, 128 solid).</summary>
    internal struct CellSlot {
        internal char Glyph;
        internal byte Lines;
    }

    /// <summary>
    /// What a canvas rents. A drawing that ends before its canvas is written, because it is refused or stopped, gives it back in
    /// <see cref="End(Lease)"/>: a thread knows all that is open.
    /// </summary>
    internal sealed class Lease {
        [ThreadStatic] internal static Lease? t_open, t_spare;

        internal CellSlot[] Slots = [];
        internal GraphLayout.Router? Router;
        internal Lease? Before;

        internal static Lease Take(int area) {
            Lease lease = t_spare ?? new();
            (t_spare, t_open, lease.Before) = (null, lease, t_open);
            lease.Slots = ArrayPool<CellSlot>.Shared.Rent(area);
            lease.Slots.AsSpan(0, area).Clear();
            return lease;
        }

        internal void Free() {
            Router?.Release();
            Router = null;
            if (Slots.Length > 0)
                ArrayPool<CellSlot>.Shared.Return(Slots);
            Slots = [];
        }

        /// <summary>Takes the last lease off, which has given back what it had.</summary>
        internal static void Close() {
            Lease last = t_open!;
            (t_spare, t_open, last.Before) = (last, last.Before, null);
        }
    }

    /// <summary>What is open where a drawing begins, for <see cref="End(Lease)"/>.</summary>
    internal static Lease? Begin() => Lease.t_open;

    /// <summary>Gives back what every canvas since <paramref name="before"/> still has.</summary>
    internal static void End(Lease? before) {
        while (Lease.t_open is { } lease && lease != before) {
            lease.Free();
            Lease.Close();
        }
    }

    // The one cell buffer, pooled: rented here and returned when TryBuild writes the text, so a drawing allocates no per-cell storage.
    private readonly Lease _lease = Lease.Take(width * height);
    private CellSlot[] _slots = Lease.t_open!.Slots;

    private readonly List<SceneLabel> _labels = [];
    private readonly List<SceneStroke> _strokes = [];
    private readonly List<SceneShape> _shapes = [];
    private readonly List<Arrow> _arrows = [];
    private readonly List<Link> _links = [];
    private List<Sector>? _sectors;
    /// <summary>Where relationship lines leave their boxes: put on the borders last, once the boxes are drawn.</summary>
    private List<(int X, int Y, char Glyph)>? _tees;
    private List<ScheduleTask>? _schedule;
    private List<Area>? _areas;
    private List<ScenePath>? _paths;
    internal void Path(ScenePath path, bool paint = true) {
        _routerCurrent = false;
        // As many paths as Mermaid 13 draws edges (a sankey's links): its 5,000-edge default.
        if (path.Points.Length is < 2 or > 256 || (_paths?.Count ?? 0) >= Mermaid.Diagrams.MermaidLimits.MaxEdges) {
            _valid = false;
            return;
        }
        (_paths ??= []).Add(path);
        if (paint)
            path.PaintCells(_slots.AsSpan(0, width * height), width, height);
    }
    internal void Area(Area area, bool paint = true) {
        _routerCurrent = false;
        (_areas ??= []).Add(area);
        if (!paint)
            return;
        int left = Math.Max(0, (int)Math.Floor(area.X));
        int right = Math.Min(width, (int)Math.Ceiling(area.X + area.Width));
        int top = Math.Max(0, (int)Math.Floor(area.Y));
        int bottom = Math.Min(height, (int)Math.Ceiling(area.Y + area.Height));
        for (int y = top; y < bottom; y++) {
            for (int x = left; x < right; x++) {
                if (area.Contains(x + 0.5, y + 0.5))
                    Put(x, y, '█');
            }
        }
    }
    internal void Schedule(ScheduleTask task) => (_schedule ??= []).Add(task);
    internal void Sector(Sector sector) => (_sectors ??= []).Add(sector);
    internal int StrokeCount => _strokes.Count;

    internal bool LabelAvailable(int x, int y, int length) {
        if (x < 0 || y < 0 || y >= height || x + length > width)
            return false;
        foreach (SceneLabel label in _labels) {
            if (label.Y == y && x < label.X + TerminalCells.Measure(label.Text) && x + length > label.X)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Records an edge drawn from stroke <paramref name="first"/> on, with its ends' marks. A class relationship's multiplicities are
    /// placed here unless the layout <paramref name="placed"/> them.
    /// </summary>
    internal void Link(Edge edge, int first, bool placed = false) {
        _routerCurrent = false;
        if (edge.ClassEnds) {
            ClassEnds(edge, edge.FromMarker ?? Layout.Pixels.Drawing.EdgeMarker.None, edge.ToMarker ?? Layout.Pixels.Drawing.EdgeMarker.None, first, placed);
            return;
        }
        if (edge.Relation == RelationKind.EntityRelationship && _strokes.Count > first) {
            int last = _strokes.Count - 1;
            int start = first;
            while (start < last && _strokes[start].X1 == _strokes[start].X2 && _strokes[start].Y1 == _strokes[start].Y2)
                start++;
            while (last > start && _strokes[last].X1 == _strokes[last].X2 && _strokes[last].Y1 == _strokes[last].Y2)
                last--;
            SceneStroke source = _strokes[start];
            SceneStroke target = _strokes[last];
            int cells = 1;
            for (int i = start; i <= last; i++)
                cells += Math.Abs(_strokes[i].X2 - _strokes[i].X1) + Math.Abs(_strokes[i].Y2 - _strokes[i].Y1);
            DrawCardinality(source.X1, source.Y1, Math.Sign(source.X2 - source.X1), Math.Sign(source.Y2 - source.Y1), edge.FromCardinality, cells > 2);
            DrawCardinality(target.X2, target.Y2, Math.Sign(target.X1 - target.X2), Math.Sign(target.Y1 - target.Y2), edge.ToCardinality, cells > 2);
        }

        _links.Add(new(edge.From, edge.To, edge.Label, edge.Arrow || edge.FromArrow, edge.Dotted, first, _strokes.Count - first, edge.Relation) {
            FromPort = edge.FromPort,
            ToPort = edge.ToPort,
            FromArrow = edge.FromArrow,
            FromCardinality = edge.FromCardinality,
            ToCardinality = edge.ToCardinality,
            FromMultiplicity = edge.FromMultiplicity,
            ToMultiplicity = edge.ToMultiplicity
        });
    }

    private bool _valid = true;
    internal void Put(int x, int y, char value) {
        _routerCurrent = false;
        if ((uint)x >= width || (uint)y >= height) {
            _valid = false;
            return;
        }

        _slots[(y * width) + x].Glyph = value;
        if (value is '▶' or '◀' or '►' or '◄' or '▲' or '▼' or '▷' or '◁' or '△' or '▽')
            _arrows.Add(new(x, y, value));
    }

    internal void Label(int x, int y, string value, SceneStyle style = default) => LabelAsDrawn(x, y, BidiText.ForCells(value), style);

    /// <summary>A label whose BiDi controls the policy has been applied to.</summary>
    internal void LabelAsDrawn(int x, int y, string value, SceneStyle style = default) {
        Layout.WorkWatch.Check();
        if (value.Length == 0)
            return;
        _routerCurrent = false;
        foreach (char character in value) {
            if (char.IsControl(character)) {
                _valid = false;
                return;
            }
        }
        if (x < 0 || y < 0 || y >= height || x + TerminalCells.Measure(value) > width) {
            _valid = false;
            return;
        }

        _labels.Add(new(x, y, value, style));
    }

    /// <summary>
    /// Puts an edge end: the arrowhead, or <paramref name="mark"/> (a circle or cross end) when there is one. A hollow triangle
    /// (<c>▷</c>, a use case's generalization) points where the arrowhead would.
    /// </summary>
    internal void End(int x, int y, char arrow, char mark) {
        // A containment mark is a label, as a class's diamond is, so that a raster draws it too.
        if (mark == '⊕') {
            Label(x, y, "⊕");
            return;
        }
        Put(x, y, mark switch {
            '\0' => arrow,
            '▷' => arrow switch { '◀' => '◁', '▲' => '△', '▼' => '▽', _ => '▷' },
            _ => mark,
        });
    }

    internal void Line(int x1, int y1, int x2, int y2, bool dotted, bool thick = false) {
        _routerCurrent = false;
        _strokes.Add(new(x1, y1, x2, y2, dotted));
        int dx = Math.Sign(x2 - x1);
        int dy = Math.Sign(y2 - y1);
        int length = Math.Abs(x2 - x1) + Math.Abs(y2 - y1);
        for (int index = 0; index <= length; index++) {
            int x = x1 + (dx * index);
            int y = y1 + (dy * index);
            if ((uint)x >= width || (uint)y >= height) {
                _valid = false;
                return;
            }

            int position = (y * width) + x;
            if (index > 0)
                _slots[position].Lines |= (byte)(dx > 0 ? 8 : dx < 0 ? 2 : dy > 0 ? 1 : 4);
            if (index < length)
                _slots[position].Lines |= (byte)(dx > 0 ? 2 : dx < 0 ? 8 : dy > 0 ? 4 : 1);
            if (!dotted)
                _slots[position].Lines |= (byte)(thick ? 128 | 64 | (dx != 0 ? 16 : 32) : 128);
        }
    }

    internal void Node(Node node, int nodeWidth, int nodeHeight) {
        _routerCurrent = false;
        _shapes.Add(new(node.X, node.Y, nodeWidth, nodeHeight, node.Shape, node.Id) { HeaderRows = HeaderRows(node, nodeHeight), Style = node.Style });
        // A concurrent region draws no frame: dividers part it from its siblings (GraphLayout's LayoutVariable).
        if (node.Region)
            return;
        if (node.Shape is ShapeKind.ForkState or ShapeKind.JoinState) {
            int middle = node.Y + (nodeHeight / 2);
            Line(node.X, middle, node.X + nodeWidth - 1, middle, false);
            Line(node.X + (nodeWidth / 2), node.Y, node.X + (nodeWidth / 2), node.Y + nodeHeight - 1, false);
            for (int x = node.X; x < node.X + nodeWidth; x++)
                Put(x, middle, '━');
            return;
        }
        if (node.Shape == ShapeKind.Text) {
            NodeLabels(node, nodeWidth, nodeHeight);
            return;
        }

        if (node.Figure) {
            // The figure, then the label lines, the block centred in the box.
            int top = node.Y + ((nodeHeight - node.Lines.Count - GraphLayout.FigureRows) / 2), left = node.X + ((nodeWidth - 3 + 1) / 2);
            Put(left + 1, top, 'O');
            Put(left, top + 1, '/');
            Put(left + 1, top + 1, '|');
            Put(left + 2, top + 1, '\\');
            Put(left, top + 2, '/');
            Put(left + 2, top + 2, '\\');
            for (int index = 0; index < node.Lines.Count; index++)
                Label(node.X + ((nodeWidth - TerminalCells.Measure(node.Lines[index])) / 2), top + GraphLayout.FigureRows + index, node.Lines[index], node.Style);
            return;
        }

        if (node.Shape == ShapeKind.Actor) {
            int middle = node.X + (nodeWidth / 2);
            Label(node.X + 1, node.Y, node.Label);
            Label(middle, node.Y + 1, "○");
            Put(middle - 1, node.Y + 2, '─');
            Put(middle, node.Y + 2, '┼');
            Put(middle + 1, node.Y + 2, '─');
            Put(middle, node.Y + 3, '│');
            Put(middle - 1, node.Y + 4, '╱');
            Put(middle + 1, node.Y + 4, '╲');
            return;
        }

        if (node.Shape is ShapeKind.InitialState or ShapeKind.FinalState) {
            // In a box, as Mermaid 13's text draws it, that its lines join at any of its ports.
            Label(node.X + (nodeWidth / 2), node.Y + (nodeHeight / 2), node.Shape == ShapeKind.InitialState ? "●" : "◉");
        }

        Span<(int X, int Y)> vertices = stackalloc (int, int)[6];
        int vertexCount = node.Shape == ShapeKind.Hexagon ? 0 : Polygons.GetVertices(node.Shape, nodeWidth, nodeHeight, vertices);
        if (vertexCount != 0) {
            for (int i = 0; i < vertexCount; i++)
                PolygonEdge(node.X, node.Y, vertices[i], vertices[(i + 1) % vertexCount]);
            NodeLabels(node, nodeWidth, nodeHeight);
            return;
        }

        // Mermaid 13's text forms: a cylinder is a box with double top and bottom (its caps), a hexagon one with < and > at the
        // middle of its sides.
        bool curved = node.Shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.RoundedRectangle or ShapeKind.Stadium or ShapeKind.Circle or ShapeKind.DoubleCircle;
        bool caps = node.Shape == ShapeKind.Cylinder;
        char leftTop = curved ? '╭' : caps ? '╒' : node.Shape == ShapeKind.Decision ? '◇' : '┌';
        char rightTop = curved ? '╮' : caps ? '╕' : node.Shape == ShapeKind.Decision ? '◇' : '┐';
        char leftBottom = curved ? '╰' : caps ? '╘' : node.Shape == ShapeKind.Decision ? '◇' : '└';
        char rightBottom = curved ? '╯' : caps ? '╛' : node.Shape == ShapeKind.Decision ? '◇' : '┘';
        if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle) {
            Oval(node.X, node.Y, nodeWidth, nodeHeight);
            if (node.Shape == ShapeKind.DoubleCircle)
                Oval(node.X + 1, node.Y + 1, nodeWidth - 2, nodeHeight - 2);
            NodeLabels(node, nodeWidth, nodeHeight);
            return;
        }

        for (int column = 1; column < nodeWidth - 1; column++) {
            Put(node.X + column, node.Y, caps ? '═' : '─');
            Put(node.X + column, node.Y + nodeHeight - 1, caps ? '═' : '─');
        }

        for (int row = 1; row < nodeHeight - 1; row++) {
            Put(node.X, node.Y + row, '│');
            Put(node.X + nodeWidth - 1, node.Y + row, '│');
        }

        if (node.UseCase) {
            for (int row = 0, top = node.Y + ((nodeHeight - node.Lines.Count) / 2); row < node.Lines.Count; row++) {
                Put(node.X, top + row, node.Shape == ShapeKind.Rectangle ? '[' : '(');
                Put(node.X + nodeWidth - 1, top + row, node.Shape == ShapeKind.Rectangle ? ']' : ')');
            }
        }

        Put(node.X, node.Y, leftTop);
        Put(node.X + nodeWidth - 1, node.Y, rightTop);
        Put(node.X, node.Y + nodeHeight - 1, leftBottom);
        Put(node.X + nodeWidth - 1, node.Y + nodeHeight - 1, rightBottom);
        if (node.Collapsed)
            Put(node.X + 1, node.Y, '+');
        if (node.Shape is ShapeKind.Class or ShapeKind.Entity && node.HeaderLines > 0) {
            int divider = node.Y + HeaderRows(node, nodeHeight) + 1;
            for (int x = 1; x < nodeWidth - 1; x++)
                Put(node.X + x, divider, '─');
            Put(node.X, divider, '├');
            Put(node.X + nodeWidth - 1, divider, '┤');
            if (GraphLayout.IsTable(node))
                Table(node, nodeWidth, nodeHeight, divider);
            // A class's rule above its methods, under its attributes.
            if (node.Shape == ShapeKind.Class && node.MethodLines > 0) {
                int methods = node.Y + node.MethodLines + 2;
                for (int x = 1; x < nodeWidth - 1; x++)
                    Put(node.X + x, methods, '─');
                Put(node.X, methods, '├');
                Put(node.X + nodeWidth - 1, methods, '┤');
            }
        }

        if (node.Shape == ShapeKind.Subroutine) {
            for (int row = 1; row < nodeHeight - 1; row++) {
                Put(node.X + 1, node.Y + row, '│');
                Put(node.X + nodeWidth - 2, node.Y + row, '│');
            }

            Put(node.X + 1, node.Y, '┬');
            Put(node.X + nodeWidth - 2, node.Y, '┬');
            Put(node.X + 1, node.Y + nodeHeight - 1, '┴');
            Put(node.X + nodeWidth - 2, node.Y + nodeHeight - 1, '┴');
        }

        if (node.Shape == ShapeKind.Hexagon) {
            Put(node.X, node.Y + ((nodeHeight - 1) / 2), '<');
            Put(node.X + nodeWidth - 1, node.Y + ((nodeHeight - 1) / 2), '>');
        }

        NodeLabels(node, nodeWidth, nodeHeight);
    }

    /// <summary>
    /// An entity's attribute table under its name's rule, as Mermaid 13's text output draws it: a column for the type, the name,
    /// the keys and the comment, each text a blank in from its divider, the dividers from the rule to the bottom.
    /// </summary>
    private void Table(Node node, int width, int height, int rule) {
        Span<int> widths = stackalloc int[GraphLayout.TableColumns];
        GraphLayout.TableWidths(node, GraphLayout.TableHeaderWidth(node), widths, width);
        int bottom = node.Y + height - 1, x = node.X + 1;
        for (int column = 0; column < GraphLayout.TableColumns; column++) {
            if (widths[column] == 0)
                continue;
            if (x > node.X + 1) {
                // The divider between this column and the one before.
                Put(x - 1, rule, '┬');
                for (int y = rule + 1; y < bottom; y++)
                    Put(x - 1, y, '│');
                Put(x - 1, bottom, '┴');
            }
            for (int row = 0; row < node.Table!.Count; row++) {
                string[] cells = node.Table[row];
                if (column < cells.Length && cells[column].Length > 0)
                    Label(x + 1, rule + 1 + row, cells[column], node.Style);
            }
            x += widths[column] + 1;
        }
    }

    /// <summary>
    /// The rows above a class or entity's rule. A table's rows sit on its bottom, so a box taller than the table has the room in
    /// its name's band, as Mermaid 13 draws an entity a self-relationship makes taller.
    /// </summary>
    private static int HeaderRows(Node node, int height) => GraphLayout.IsTable(node) ? height - 3 - node.Table!.Count : node.HeaderLines;

    /// <summary>
    /// Writes a frame's title in its top border, a blank each side, in the free stretch of it nearest its middle: Mermaid 13 centres it
    /// there, beside a line that crosses, but writes it over the lines when it has no room; then this returns false.
    /// </summary>
    internal bool FrameTitle(Node node) {
        string title = node.Lines[0];
        int cells = TerminalCells.Measure(title) + 2;
        foreach (SceneShape shape in _shapes) {
            if (shape.Kind != ShapeKind.Cluster || shape.Id != node.Id)
                continue;
            int centre = shape.X + ((shape.Width - cells) / 2), best = -1, least = int.MaxValue, free = 0;
            for (int x = shape.X + 1; x < shape.X + shape.Width - 1; x++) {
                CellSlot slot = _slots[(shape.Y * width) + x];
                free = slot.Glyph == '─' && slot.Lines == 0 && !Ends(x, shape.Y - 1) ? free + 1 : 0;
                if (free < cells)
                    continue;
                // Right over or under a link's label the two would read as one text of two lines.
                int start = x - cells + 1, away = Math.Abs(start - centre) + (Labelled(start, start + cells, shape.Y) ? width : 0);
                if (away < least)
                    (best, least) = (start, away);
            }
            if (best < 0)
                return false;
            Put(best, shape.Y, ' ');
            Put(best + cells - 1, shape.Y, ' ');
            Label(best + 1, shape.Y, title, node.Style);
            return true;
        }
        return true;

        bool Labelled(int left, int right, int y) {
            foreach (SceneLabel label in _labels) {
                if (Math.Abs(label.Y - y) == 1 && label.X < right && label.X + TerminalCells.Measure(label.Text) > left)
                    return true;
            }
            return false;
        }

        // Whether a link ends on the frame there: its head, its mark or its last cell stands on the row above.
        bool Ends(int x, int y) {
            if (y < 0)
                return false;
            CellSlot over = _slots[(y * width) + x];
            if ((over.Lines & 5) != 0 || over.Glyph is '▼' or '▲' or '▽' or '△')
                return true;
            foreach (Arrow arrow in _arrows) {
                if (arrow.X == x && arrow.Y == y)
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Writes a title its frame's top border has no room for on the frame all the same, with the links as they are: in the bottom border, or
    /// in the first free row inside. With <paramref name="shorten"/>, what the longest free stretch of the top border holds of it, when
    /// there is no such place either.
    /// </summary>
    internal bool TitleNearby(Node node, bool shorten, out bool cut) {
        cut = false;
        string title = node.Lines[0];
        int cells = TerminalCells.Measure(title) + 2;
        foreach (SceneShape shape in _shapes) {
            if (shape.Kind != ShapeKind.Cluster || shape.Id != node.Id)
                continue;
            NoteAll();
            // Every box and frame that is not round this one.
            foreach (SceneShape other in _shapes) {
                if (!(other.Kind == ShapeKind.Cluster && other.X <= shape.X && other.Y <= shape.Y && other.X + other.Width >= shape.X + shape.Width && other.Y + other.Height >= shape.Y + shape.Height))
                    NoteShape(other, WrittenInner);
            }
            int bottom = shape.Y + shape.Height - 1, right = shape.X + shape.Width - 1;
            for (int y = bottom, tried = 0; tried < shape.Height - 1; y = shape.Y + ++tried) {
                for (int x = shape.X + 1, free = 0; x < right; x++) {
                    free = (y == bottom ? Stretch(x, y) : Blank(x, y)) ? free + 1 : 0;
                    if (free == cells)
                        return Write(x - cells + 1, y, cells, title);
                }
            }
            if (!shorten)
                return false;
            int best = 0, end = 0;
            for (int x = shape.X + 1, free = 0; x < right; x++) {
                free = Stretch(x, shape.Y) ? free + 1 : 0;
                if (free > best)
                    (best, end) = (free, x);
            }
            // A blank each side, a character and the mark.
            if (best < 5)
                return false;
            cut = true;
            string part = string.Concat(title.AsSpan(0, TerminalCells.Fit(title, best - 3)).TrimEnd(), "…");
            return Write(end - best + 1, shape.Y, TerminalCells.Measure(part) + 2, part);
        }
        return true;

        bool Write(int x, int y, int count, string text) {
            Put(x, y, ' ');
            Put(x + count - 1, y, ' ');
            Label(x + 1, y, text, node.Style);
            return true;
        }

        // A cell of a border that no link crosses or ends on.
        bool Stretch(int x, int y) {
            CellSlot slot = _slots[(y * width) + x];
            return slot.Glyph == '─' && slot.Lines == 0 && Open(x, y - 1, 4) && Open(x, y + 1, 1) && (_written![(y * width) + x] & WrittenCover) == 0;
        }

        bool Open(int x, int y, int arm) => (uint)y >= (uint)height
            || ((_slots[(y * width) + x].Lines & arm) == 0 && _slots[(y * width) + x].Glyph is not ('▼' or '▲' or '▽' or '△') && (_written![(y * width) + x] & WrittenHead) == 0);

        // A cell of the frame's own room: in no box and no frame inside it.
        bool Blank(int x, int y) {
            CellSlot slot = _slots[(y * width) + x];
            return slot.Lines == 0 && slot.Glyph is ('\0' or ' ') && (_written![(y * width) + x] & (WrittenCover | WrittenHead | WrittenInner)) == 0;
        }
    }

    private void NodeLabels(Node node, int width, int height) {
        if (GraphLayout.TitleOnFrame(node))
            return;
        if (node.Content is not null && node.Shape != ShapeKind.Cluster) {
            // An embedded diagram's title, centred over a rule, as Mermaid 13 draws it.
            for (int index = 0; index < node.Lines.Count; index++)
                Label(node.X + ((width - TerminalCells.Measure(node.Lines[index])) / 2), node.Y + 1 + index, node.Lines[index], node.Style);
            if (node.Lines.Count > 0) {
                int rule = node.Y + node.Lines.Count + 1;
                Put(node.X, rule, '├');
                for (int x = node.X + 1; x < node.X + width - 1; x++)
                    Put(x, rule, '─');
                Put(node.X + width - 1, rule, '┤');
            }
            return;
        }
        for (int index = 0; index < node.Lines.Count; index++) {
            string text = node.Lines[index];
            // Each line of a box's label is centred, as Mermaid 13's text output draws it, the odd cell of what is left on the right, a
            // class's or requirement's name too; its members start a blank in from the left, as a frame's or a text node's lines start at it.
            bool left = node.LeftText || node.Shape is ShapeKind.Cluster or ShapeKind.Text || (node.Shape == ShapeKind.Class && node.HeaderLines > 0 && index >= node.HeaderLines);
            int column = left ? ShapePadding(node.Shape) / 2 : (width - TerminalCells.Measure(text)) / 2;
            // An empty subgraph has its title on the top of its frame, as in Mermaid 13: a box with text inside would read as a node.
            bool emptyGroup = node.Shape == ShapeKind.Cluster && node.Content is { Width: <= 1, Height: <= 1 };
            int row = GraphLayout.IsTable(node) ? 1 + ((HeaderRows(node, height) - node.Lines.Count) / 2) + index
                : (node.Shape == ShapeKind.Class && !(GraphLayout.t_roomy && node.HeaderLines == 0)) || (node.Shape == ShapeKind.Entity && node.HeaderLines > 0) ? 1 + index + (node.HeaderLines > 0 && index >= node.HeaderLines ? 1 : 0) + (node.MethodLines > 0 && index >= node.MethodLines ? 1 : 0) :(node.Shape == ShapeKind.Cluster ? (emptyGroup ? 0 : 1) : (height - node.Lines.Count) / 2) + index;
            Label(node.X + column, node.Y + row, text, node.Style);
        }
    }

    private void PolygonEdge(int originX, int originY, (int X, int Y) start, (int X, int Y) end) {
        int x = start.X;
        int y = start.Y;
        int dx = Math.Abs(end.X - x);
        int dy = -Math.Abs(end.Y - y);
        int sx = Math.Sign(end.X - x);
        int sy = Math.Sign(end.Y - y);
        int error = dx + dy;
        char glyph = dx == 0 ? '│' : dy == 0 ? '─' : sx == sy ? '╲' : '╱';
        while (true) {
            Put(originX + x, originY + y, glyph);
            if (x == end.X && y == end.Y)
                break;
            int twice = 2 * error;
            if (twice >= dy) {
                error += dy;
                x += sx;
            }

            if (twice <= dx) {
                error += dx;
                y += sy;
            }
        }
    }

    private void Oval(int x, int y, int width, int height) {
        if (width < 1 || height < 1)
            return;
        double cx = (width - 1) / 2.0;
        double cy = (height - 1) / 2.0;
        for (int row = 0; row < height; row++) {
            double normalized = cy == 0 ? 0 : (row - cy) / cy;
            double span = cx * Math.Sqrt(Math.Max(0, 1 - (normalized * normalized)));
            int left = (int)Math.Round(cx - span);
            int right = (int)Math.Round(cx + span);
            Put(x + left, y + row, left == right ? '─' : row < cy ? '╱' : row > cy ? '╲' : '│');
            if (left != right)
                Put(x + right, y + row, row < cy ? '╲' : row > cy ? '╱' : '│');
        }
    }

    /// <summary>
    /// Takes off the blank rows and columns round what is drawn, before <see cref="TryBuild"/>; no box is cut, though its figure is
    /// smaller. The cells move in the buffer they are in.
    /// </summary>
    internal void Crop() {
        if (!_valid)
            return;
        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (_slots[(y * width) + x] is not { Lines: 0, Glyph: '\0' or ' ' })
                    Take(x, y, 1, 1);
            }
        }
        foreach (SceneShape shape in _shapes)
            Take(shape.X, shape.Y, shape.Width, shape.Height);
        foreach (SceneLabel label in _labels)
            Take(label.X, label.Y, TerminalCells.Measure(label.Text), 1);
        int columns = right - left + 1, rows = bottom - top + 1;
        if (right < 0 || (columns == width && rows == height))
            return;
        ReleaseRouter();
        for (int y = 0; y < rows; y++)
            _slots.AsSpan(((y + top) * width) + left, columns).CopyTo(_slots.AsSpan(y * columns));
        (width, height) = (columns, rows);
        foreach (ref SceneShape shape in CollectionsMarshal.AsSpan(_shapes))
            shape = shape with { X = shape.X - left, Y = shape.Y - top };
        foreach (ref SceneStroke stroke in CollectionsMarshal.AsSpan(_strokes))
            stroke = stroke with { X1 = stroke.X1 - left, X2 = stroke.X2 - left, Y1 = stroke.Y1 - top, Y2 = stroke.Y2 - top };
        foreach (ref SceneLabel label in CollectionsMarshal.AsSpan(_labels))
            label = label with { X = label.X - left, Y = label.Y - top };
        foreach (ref Arrow arrow in CollectionsMarshal.AsSpan(_arrows))
            arrow = arrow with { X = arrow.X - left, Y = arrow.Y - top };
        foreach (ref (int X, int Y, char Glyph) tee in CollectionsMarshal.AsSpan(_tees))
            tee = (tee.X < 0 ? ~(~tee.X - left) : tee.X - left, tee.Y - top, tee.Glyph);
        foreach (ref Sector sector in CollectionsMarshal.AsSpan(_sectors))
            sector = sector with { X = sector.X - left, Y = sector.Y - top };
        foreach (ref Area area in CollectionsMarshal.AsSpan(_areas))
            area = area with { X = area.X - left, Y = area.Y - top };
        foreach (ref ScenePath path in CollectionsMarshal.AsSpan(_paths))
            path = path with { OffsetX = path.OffsetX - left, OffsetY = path.OffsetY - top };

        void Take(int x, int y, int across, int down) {
            (left, top) = (Math.Max(0, Math.Min(left, x)), Math.Max(0, Math.Min(top, y)));
            (right, bottom) = (Math.Min(width - 1, Math.Max(right, x + across - 1)), Math.Min(height - 1, Math.Max(bottom, y + down - 1)));
        }
    }

    internal bool TryBuild(out string text) {
        text = string.Empty;
        if (!_valid) {
            Release();
            return false;
        }
        foreach (Link link in _links) {
            if (link.StrokeCount > 0) {
                Reach(link.FirstStroke, link.From, start: true);
                Reach(link.FirstStroke + link.StrokeCount - 1, link.To, start: false);
            }
        }
        if (_tees is not null) {
            foreach ((int at, int y, char glyph) in _tees) {
                // A class end's tee (its column stored complemented) joins a compartment rule it meets on the border: ├ on a ┤ is ┼.
                int x = at < 0 ? ~at : at;
                char border = at < 0 && (uint)x < (uint)width && (uint)y < (uint)height ? _slots[(y * width) + x].Glyph : '\0';
                Put(x, y, (border, glyph) is ('┤', '├') or ('├', '┤') or ('┬', '┴') or ('┴', '┬') or ('┼', _) ? '┼' : glyph);
            }
        }
        _labels.Sort(static (a, b) => a.Y == b.Y ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        // Labels can take more UTF-16 units than cells (surrogates, combining marks, wide clusters take fewer cells).
        int capacity = (width + 1) * height;
        foreach (SceneLabel label in _labels)
            capacity += Math.Max(0, label.Text.Length - TerminalCells.Measure(label.Text));
        char[] buffer = ArrayPool<char>.Shared.Rent(capacity);
        try {
            return Write(buffer, out text);
        }
        finally {
            ArrayPool<char>.Shared.Return(buffer);
            Release();
        }
    }

    /// <summary>
    /// Runs a line on into the box of a shape whose figure is smaller (an actor, a circle, a slanted side) until it meets the figure,
    /// its head or mark with it. A line that meets nothing in the box ends at its side.
    /// </summary>
    private void Reach(int index, int box, bool start) {
        if ((uint)box >= (uint)_shapes.Count || (uint)index >= (uint)_strokes.Count)
            return;
        SceneShape shape = _shapes[box];
        if (shape.Kind is ShapeKind.Cluster or ShapeKind.Text)
            return;
        SceneStroke stroke = _strokes[index];
        (int x, int y) = start ? (stroke.X1, stroke.Y1) : (stroke.X2, stroke.Y2);
        int dx = x == shape.X - 1 ? 1 : x == shape.X + shape.Width ? -1 : 0, dy = y == shape.Y - 1 ? 1 : y == shape.Y + shape.Height ? -1 : 0;
        if ((dx == 0) == (dy == 0) || !Within(x + dx, y + dy) || (dx == 0 ? stroke.X1 != stroke.X2 : stroke.Y1 != stroke.Y2))
            return;
        int gap = 0;
        while (Within(x + (dx * (gap + 1)), y + (dy * (gap + 1))) && Blank(x + (dx * (gap + 1)), y + (dy * (gap + 1))))
            gap++;
        if (gap == 0 || !Within(x + (dx * (gap + 1)), y + (dy * (gap + 1))))
            return;
        int toX = x + (dx * gap), toY = y + (dy * gap);
        ref CellSlot from = ref _slots[(y * width) + x], to = ref _slots[(toY * width) + toX];
        byte arms = (byte)(dx != 0 ? 10 : 5), kept = (byte)(from.Lines & ~15);
        (to.Glyph, from.Glyph) = (from.Glyph, default);
        for (int i = 0; i <= gap; i++)
            _slots[((y + (dy * i)) * width) + x + (dx * i)].Lines |= (byte)(arms | kept);
        _strokes[index] = start ? stroke with { X1 = toX, Y1 = toY } : stroke with { X2 = toX, Y2 = toY };
        for (int i = 0; i < _arrows.Count; i++) {
            if (_arrows[i].X == x && _arrows[i].Y == y)
                _arrows[i] = _arrows[i] with { X = toX, Y = toY };
        }
        for (int i = 0; i < _labels.Count; i++) {
            if (_labels[i].X == x && _labels[i].Y == y && _labels[i].Text.Length == 1)
                _labels[i] = _labels[i] with { X = toX, Y = toY };
        }

        bool Within(int column, int row) => column >= shape.X && column < shape.X + shape.Width && row >= shape.Y && row < shape.Y + shape.Height
            && (uint)column < (uint)width && (uint)row < (uint)height;
        bool Blank(int column, int row) => _slots[(row * width) + column] is { Lines: 0, Glyph: '\0' or ' ' } && LabelAvailable(column, row, 1);
    }

    /// <summary>Returns the cell buffer to the pool; the canvas draws no more after it.</summary>
    private void Release() {
        ReleaseRouter();
        if (_slots.Length == 0)
            return;
        _lease.Free();
        _slots = [];
        if (Lease.t_open == _lease)
            Lease.Close();
    }

    private bool Write(char[] buffer, out string text) {
        text = string.Empty;
        int length = 0;
        int labelIndex = 0;
        for (int y = 0; y < height; y++) {
            if (y > 0)
                buffer[length++] = '\n';
            int rowStart = length;
            for (int x = 0; x < width; x++) {
                if (labelIndex < _labels.Count && _labels[labelIndex].Y == y && _labels[labelIndex].X <= x) {
                    SceneLabel label = _labels[labelIndex++];
                    if (label.X < x)
                        return false;
                    label.Text.CopyTo(buffer.AsSpan(length));
                    length += label.Text.Length;
                    x += TerminalCells.Measure(label.Text) - 1;
                    continue;
                }

                int position = (y * width) + x;
                char value = _slots[position].Glyph;
                int connections = _slots[position].Lines & 15;
                if (value == 0 && (_slots[position].Lines & 128) == 0) {
                    value = connections switch {
                        1 or 4 or 5 => '┆',
                        2 or 8 or 10 => '┄',
                        _ => '\0'
                    };
                }

                if (value == 0 && (_slots[position].Lines & 64) != 0) {
                    // A thick line, as Mermaid 13 draws ==>.
                    value = connections switch {
                        1 or 4 or 5 => '┃',
                        2 or 8 or 10 => '━',
                        3 => '┗',
                        6 => '┏',
                        9 => '┛',
                        12 => '┓',
                        7 => '┣',
                        11 => '┻',
                        13 => '┫',
                        14 => '┳',
                        // A thin line across a thick one keeps its own weight.
                        15 => (_slots[position].Lines & 48) switch { 16 => '┿', 32 => '╂', _ => '╋' },
                        _ => '\0'
                    };
                }

                buffer[length++] = value != 0 ? value : connections switch {
                    1 or 4 or 5 => '│',
                    2 or 8 or 10 => '─',
                    3 => '└',
                    6 => '┌',
                    9 => '┘',
                    12 => '┐',
                    7 => '├',
                    11 => '┴',
                    13 => '┤',
                    14 => '┬',
                    15 => '┼',
                    _ => ' '
                };
            }

            while (length > rowStart && buffer[length - 1] == ' ')
                length--;
        }

        if (labelIndex != _labels.Count)
            return false;
        text = new string(buffer, 0, length);
        return true;
    }

    internal TextScene Scene(string source, string text) => new(width, height, source, text, [.. _strokes], [.. _shapes], [.. _labels], [.. _arrows], [.. _links], _sectors?.ToArray() ?? [], _schedule?.ToArray() ?? [], _areas?.ToArray() ?? [], _paths?.ToArray() ?? []);
    internal TextScene Scene(ReadOnlyMemory<char> source, string text) => new(width, height, source, text, [.. _strokes], [.. _shapes], [.. _labels], [.. _arrows], [.. _links], _sectors?.ToArray() ?? [], _schedule?.ToArray() ?? [], _areas?.ToArray() ?? [], _paths?.ToArray() ?? []);
    internal TextScene Scene(ReadOnlyMemory<char> source, string text, bool outlineGlyphs) => new(width, height, source, text, [.. _strokes], [.. _shapes], [.. _labels], [.. _arrows], [.. _links]) { OutlineGlyphs = outlineGlyphs, TextOnly = true };

    /// <summary>A shape that only names the cells a text item takes; nothing is drawn for it.</summary>
    internal void TextShape(int x, int y, int shapeWidth, int shapeHeight, string id) => _shapes.Add(new(x, y, shapeWidth, shapeHeight, ShapeKind.Text, id));

    /// <summary>A link between two shapes with no route: the text drawing shows what it joins by where it writes them.</summary>
    internal void TextLink(int from, int to, bool directed) => _links.Add(new(from, to, string.Empty, directed, false, _strokes.Count, 0));

    /// <summary>
    /// Strokes under the box glyphs put on the canvas (a text outline's connectors), so a raster draws them as lines: each run of
    /// cells whose arms meet, centre to centre. The glyphs stay the text; the strokes only add pixels.
    /// </summary>
    internal void GlyphStrokes() {
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int end = x;
                while (end + 1 < width && (Arms(_slots[(y * width) + end].Glyph) & 2) != 0 && (Arms(_slots[(y * width) + end + 1].Glyph) & 8) != 0)
                    end++;
                if (end > x)
                    _strokes.Add(new(x, y, end, y, false));
                x = end;
            }
        }
        for (int x = 0; x < width; x++) {
            for (int y = 0; y < height; y++) {
                int end = y;
                while (end + 1 < height && (Arms(_slots[(end * width) + x].Glyph) & 4) != 0 && (Arms(_slots[((end + 1) * width) + x].Glyph) & 1) != 0)
                    end++;
                if (end > y)
                    _strokes.Add(new(x, y, x, end, false));
                y = end;
            }
        }
        // A line that runs into a mark (a git commit's ●, a railroad's end ●, an arrowhead) is carried into the mark's cell: the
        // mark is a label, so the run above stops a cell short of it, and the raster would draw it half a cell short.
        foreach (SceneLabel label in _labels) {
            if (label.Text.Length != 1 || !CellGlyphs.IsMark(label.Text))
                continue;
            (int x, int y) = (label.X, label.Y);
            if (x > 0 && (Arms(_slots[(y * width) + x - 1].Glyph) & 2) != 0)
                _strokes.Add(new(x - 1, y, x, y, false));
            if (x + 1 < width && (Arms(_slots[(y * width) + x + 1].Glyph) & 8) != 0)
                _strokes.Add(new(x, y, x + 1, y, false));
            if (y > 0 && (Arms(_slots[((y - 1) * width) + x].Glyph) & 4) != 0)
                _strokes.Add(new(x, y - 1, x, y, false));
            if (y + 1 < height && (Arms(_slots[((y + 1) * width) + x].Glyph) & 1) != 0)
                _strokes.Add(new(x, y, x, y + 1, false));
        }

        // The arms of an outline glyph (BoxGlyph's table), for the glyphs a text outline draws its connectors with. A rounded
        // corner (a railroad terminal's ╭╮╰╯) joins its two lines as the square one does, as BoxGlyph draws it on a label.
        static int Arms(char glyph) => glyph is '─' or '│' or '├' or '└' or '┌' or '┐' or '┘' or '┬' or '┴' or '┤' or '┼' or '╪' or '╭' or '╮' or '╰' or '╯'
            ? BoxGlyph.Arms(glyph) : 0;
    }
    /// <summary>
    /// A relationship end as Mermaid 13's text output draws it (its <c>marks</c>, read from the entity outwards): a tee where the
    /// line leaves the box, then on the end cell a bar or a crow's foot, and on the cell before it a bar or a ring
    /// (<c>||</c>, <c>|o</c>, <c>}|</c>, <c>}o</c>), or for the parent end (<c>u</c>) a diamond alone. (<paramref name="x"/>,
    /// <paramref name="y"/>) is the end cell next to the box, (<paramref name="dx"/>, <paramref name="dy"/>) the way out of it;
    /// <paramref name="far"/> when the line has a cell before the end cell that is not the other end's.
    /// </summary>
    private void DrawCardinality(int x, int y, int dx, int dy, EdgeCardinality cardinality, bool far) {
        if (cardinality == EdgeCardinality.Unspecified || (dx == 0 && dy == 0))
            return;
        (_tees ??= []).Add((x - dx, y - dy, dy > 0 ? '┬' : dy < 0 ? '┴' : dx > 0 ? '├' : '┤'));
        string bar = dy != 0 ? "╪" : "|";
        // The crow's foot opens toward the box: V under a box, Λ over one, } right of one, { left of one.
        string many = dy > 0 ? "V" : dy < 0 ? "Λ" : dx > 0 ? "}" : "{";
        if (cardinality == EdgeCardinality.Parent) {
            Label(x, y, "◇");
            return;
        }
        Label(x, y, cardinality is EdgeCardinality.OneOrMore or EdgeCardinality.ZeroOrMore ? many : bar);
        if (far)
            Label(x + dx, y + dy, cardinality is EdgeCardinality.ZeroOrOne or EdgeCardinality.ZeroOrMore ? "o" : bar);
    }

    /// <summary>
    /// A class relationship's ends as Mermaid 13's text output draws them (diagram-class's ascii/edges.ts, <c>endpoints</c>): on the end
    /// cell next to each box its marker (<c>◇ ◆</c>, an open triangle, an arrowhead or a lollipop's <c>○</c>), and a tee where the line
    /// leaves the box but at a lollipop; each multiplicity past its end's marker (<see cref="GraphLayout.PlaceEndLabel"/>).
    /// </summary>
    private void ClassEnds(Edge edge, Layout.Pixels.Drawing.EdgeMarker from, Layout.Pixels.Drawing.EdgeMarker to, int first, bool placed) {
        int last = _strokes.Count - 1, start = first;
        bool arrow = from is Layout.Pixels.Drawing.EdgeMarker.Arrow or Layout.Pixels.Drawing.EdgeMarker.Triangle;
        if (_strokes.Count > first) {
            while (start < last && _strokes[start].X1 == _strokes[start].X2 && _strokes[start].Y1 == _strokes[start].Y2)
                start++;
            while (last > start && _strokes[last].X1 == _strokes[last].X2 && _strokes[last].Y1 == _strokes[last].Y2)
                last--;
            SceneStroke source = _strokes[start], target = _strokes[last];
            int fromX = source.X1, fromY = source.Y1, fromDx = Math.Sign(source.X2 - source.X1), fromDy = Math.Sign(source.Y2 - source.Y1);
            int toX = target.X2, toY = target.Y2, toDx = Math.Sign(target.X1 - target.X2), toDy = Math.Sign(target.Y1 - target.Y2);
            ClassEnd(fromX, fromY, fromDx, fromDy, from);
            ClassEnd(toX, toY, toDx, toDy, to);
            if (!placed) {
                ClassMultiplicity(edge.FromMultiplicity, fromX, fromY, fromDx, fromDy, Lean(start, last, fromDx, fromX, fromY, true), from != Layout.Pixels.Drawing.EdgeMarker.None ? 1 : 0);
                ClassMultiplicity(edge.ToMultiplicity, toX, toY, toDx, toDy, Lean(start, last, toDx, toX, toY, false), 1);
            }
        }
        _links.Add(new(edge.From, edge.To, edge.Label, arrow || to is Layout.Pixels.Drawing.EdgeMarker.Arrow or Layout.Pixels.Drawing.EdgeMarker.Triangle, edge.Dotted, first, _strokes.Count - first, edge.Relation) {
            FromArrow = arrow,
            FromMultiplicity = edge.FromMultiplicity,
            ToMultiplicity = edge.ToMultiplicity
        });
    }

    /// <summary>The sign of a route's first step across its first run from one end, along its strokes <paramref name="start"/> to <paramref name="last"/>.</summary>
    private int Lean(int start, int last, int outX, int x, int y, bool forward) {
        for (int i = forward ? start : last; forward ? i <= last : i >= start; i += forward ? 1 : -1) {
            SceneStroke stroke = _strokes[i];
            int across = outX == 0 ? (forward ? stroke.X2 : stroke.X1) - x : (forward ? stroke.Y2 : stroke.Y1) - y;
            if (across != 0)
                return Math.Sign(across);
        }
        return 0;
    }

    private void ClassEnd(int x, int y, int dx, int dy, Layout.Pixels.Drawing.EdgeMarker marker) {
        if (dx == 0 && dy == 0)
            return;
        if (marker != Layout.Pixels.Drawing.EdgeMarker.Circle)
            (_tees ??= []).Add((~(x - dx), y - dy, dy > 0 ? '┬' : dy < 0 ? '┴' : dx > 0 ? '├' : '┤'));
        switch (marker) {
            case Layout.Pixels.Drawing.EdgeMarker.HollowDiamond:
                Label(x, y, "◇");
                break;
            case Layout.Pixels.Drawing.EdgeMarker.Diamond:
                Label(x, y, "◆");
                break;
            case Layout.Pixels.Drawing.EdgeMarker.Circle:
                Label(x, y, "○");
                break;
            // Pointing into the box: the way out of it, reversed.
            case Layout.Pixels.Drawing.EdgeMarker.Triangle:
                Put(x, y, dy > 0 ? '△' : dy < 0 ? '▽' : dx > 0 ? '◁' : '▷');
                break;
            case Layout.Pixels.Drawing.EdgeMarker.Arrow:
                Put(x, y, dy > 0 ? '▲' : dy < 0 ? '▼' : dx > 0 ? '◄' : '►');
                break;
        }
    }

    /// <summary>A multiplicity placed on this canvas: where the layout did not place it (an edge routed across a frame).</summary>
    private void ClassMultiplicity(string? text, int x, int y, int dx, int dy, int lean, int along) {
        if (text is null || (dx == 0 && dy == 0))
            return;
        int length = TerminalCells.Measure(text);
        if (GraphLayout.PlaceEndLabel(new CanvasRoom(this), x, y, dx, dy, lean, along, length, out int labelX, out int labelY))
            Label(labelX, labelY, text);
        else
            _valid = false;
    }

    private int Columns => width;
    private int Rows => height;

    /// <summary>This canvas as room for an end label: inside it, off every box, on cells that hold nothing.</summary>
    private readonly struct CanvasRoom(CellCanvas canvas) : GraphLayout.IEndLabelRoom {
        public bool Inside(int x, int y) => (uint)x < (uint)canvas.Columns && (uint)y < (uint)canvas.Rows;
        public bool Box(int x, int y) {
            foreach (SceneShape shape in canvas._shapes) {
                if (shape.Kind != ShapeKind.Cluster && x >= shape.X && y >= shape.Y && x < shape.X + shape.Width && y < shape.Y + shape.Height)
                    return true;
            }
            return false;
        }
        public bool Free(int x, int y) {
            CellSlot slot = canvas._slots[(y * canvas.Columns) + x];
            return slot.Glyph == 0 && slot.Lines == 0 && canvas.LabelAvailable(x, y, 1);
        }
    }

    /// <summary>Whether the graph drawn here flows one way, and whether that is across: its links leave and enter their boxes along it where they can.</summary>
    internal bool Flows { get; set; }
    internal bool Across { get; set; }

    internal bool RouteBoundary(BoundaryEdge edge, Edge? semantic = null, GraphLayout.ClassRelationEnds? ends = null) {
        int from = -1;
        int to = -1;
        for (int i = 0; i < _shapes.Count; i++) {
            if (_shapes[i].Id == edge.From)
                from = i;
            if (_shapes[i].Id == edge.To)
                to = i;
        }

        if (from < 0 || to < 0)
            return false;
        // The shared router: boxes are walls kept clear of, labels and heads are walls, lines and frames already drawn are crossed
        // straight and never run along, and the label goes on the route.
        var path = new List<int>();
        var route = new GraphLayout.RoutedEdge { LabelX = -1 };
        Span<(int Cell, char Direction)> goals = stackalloc (int, char)[4];
        Span<(int Cell, char Direction)> starts = stackalloc (int, char)[4];
        (int labelWidth, int labelRows) = GraphLayout.EdgeLabelSize(edge.Label);
        int goalCount = Ports(_shapes[to], goals, edge.ToPort, labelWidth);
        int startCount = Ports(_shapes[from], starts, edge.FromPort, labelWidth);
        int start = -1, goal = -1;
        bool plain = false;
        char startArrow = default, arrowDirection = default;
        Span<int> startStates = stackalloc int[4];
        Span<int> goalStates = stackalloc int[4];
        int labelCount = _labels.Count, arrowCount = _arrows.Count, strokeCount = _strokes.Count;
        GraphLayout.Router router = BoundaryRouter();
        SceneShape source = _shapes[from], target = _shapes[to];
        router.Flow = !Flows ? -1
            : Across ? (target.X >= source.X + source.Width ? 1 : source.X >= target.X + target.Width ? 3 : -1)
            : target.Y >= source.Y + source.Height ? 2 : source.Y >= target.Y + target.Height ? 0 : -1;
        {
            try {
                // Every side the edge may leave by and enter by, in one search that keeps to a window and the router's budget.
                // An arrival side whose port cell is on a subgraph frame (drawn tight round the box) is left out while another
                // side is free: the arrowhead there would read as part of the frame.
                int startStateCount = 0, goalStateCount = 0;
                for (int i = 0; i < startCount; i++)
                    startStates[startStateCount++] = (starts[i].Cell * 4) + (Heading(starts[i].Direction) ^ 2);
                for (int j = 0; j < goalCount; j++) {
                    if (PortFree(goals[j].Cell))
                        goalStates[goalStateCount++] = (goals[j].Cell * 4) + Heading(goals[j].Direction);
                }
                if (goalStateCount == 0) {
                    for (int j = 0; j < goalCount; j++)
                        goalStates[goalStateCount++] = (goals[j].Cell * 4) + Heading(goals[j].Direction);
                }
                bool search = router.Searches;
                if (search && router.TryRoute(1, startStates[..startStateCount], goalStates[..goalStateCount], path, widen: true)) {
                    start = path[0];
                    goal = path[^1];
                    for (int i = 0; i < startCount; i++) {
                        if (starts[i].Cell == start)
                            startArrow = starts[i].Direction;
                    }
                    for (int j = 0; j < goalCount; j++) {
                        if (goals[j].Cell == goal)
                            arrowDirection = goals[j].Direction;
                    }
                }
                if (search)
                    router.Searched(goal >= 0);
                if (goal < 0) {
                    // Every side's middle is taken or shut in: any free cell along the sides will do (four parallel edges between two
                    // blocks, a hub with more than four edges).
                    int[] leaving = Sides(_shapes[from], edge.FromPort, arriving: false), entering = Sides(_shapes[to], edge.ToPort, arriving: true);
                    bool found = search && router.TryRoute(1, leaving, entering, path, widen: true);
                    if (search && !found && !router.Exhausted) {
                        router.OverEnds = true;
                        found = router.TryRoute(1, leaving, entering, path, widen: true);
                        router.OverEnds = false;
                    }
                    if (search)
                        router.Searched(found);
                    if (!found) {
                        // Out of steps: straight, when nothing is in the way.
                        if (!router.Exhausted || !router.TryStraight(1, startStates[..startStateCount], goalStates[..goalStateCount], path)) {
                            Mermaid.Diagrams.MermaidLimits.t_unrouted = true;
                            if (!GraphLayout.Router.t_plain || !router.TryPlain(leaving, entering, path))
                                return ReleaseRouter();
                            plain = true;
                            GraphLayout.Router.t_cutShort |= !search || router.Exhausted;
                        }
                        // The warning counts the lines to be seen: an invisible link has none.
                        if (!edge.Invisible)
                            GraphLayout.t_straightRoutes++;
                    }
                    start = path[0];
                    goal = path[^1];
                    startArrow = Side(_shapes[from], start);
                    arrowDirection = Side(_shapes[to], goal);
                }
                route.Count = path.Count;
                if (plain && !edge.Invisible)
                    PlainLine(router, path, edge.Dotted, edge.Thick);
                router.Use(path, 0, path.Count);
                if (edge.Label.Length > 0 && !plain)
                    router.Label(path, 0, path.Count, labelWidth, labelRows, 0, ref route);
            }
            catch {
                ReleaseRouter();
                throw;
            }
        }

        if (path.Count > 4096)
            return ReleaseRouter();
        int firstStroke = plain ? strokeCount : _strokes.Count;
        if (!plain) {
            foreach (int cell in path)
                Merge(cell);
            if (!edge.Invisible)
                GraphLayout.Draw(this, path, route, width, 0, 0, edge.Dotted, edge.Thick);
        }
        // Plain links' strokes are bounded by the cells they add to.
        if (_strokes.Count > 8192 && !GraphLayout.Router.t_plain)
            return ReleaseRouter();
        // A plain route may end where another link's head is: they share it.
        if (edge.Arrow && !(plain && Headed(goal)))
            End(goal % width, goal / width, arrowDirection, edge.ToMark);
        if (edge.FromArrow && !(plain && Headed(start)))
            End(start % width, start / width, startArrow, edge.FromMark);
        if (edge.Label.Length > 0) {
            // The heads just drawn too.
            NoteWritten(labelCount, arrowCount);
            if (route.LabelX >= 0)
                GraphLayout.DrawEdgeLabel(this, route.LabelX, route.LabelY, edge.Label);
            else if (!RouteLabel(edge.Label, labelWidth, labelRows, path) && !(GraphLayout.Router.t_plain && LabelNearby(edge.Label, labelWidth, labelRows, path[path.Count / 2])))
                return ReleaseRouter();
        }
        if (semantic is { } original) {
            Link(original with { From = from, To = to }, firstStroke);
        }
        else if (ends is not null) {
            Link(new(from, to, edge.Label, false, edge.Dotted, Relation: ends.Relation, FromMultiplicity: ends.FromMultiplicity, ToMultiplicity: ends.ToMultiplicity) {
                FromMarker = edge.FromMarker,
                ToMarker = edge.ToMarker
            }, firstStroke);
        }
        else if (edge.FromCardinality != EdgeCardinality.Unspecified || edge.ToCardinality != EdgeCardinality.Unspecified) {
            // An entity relationship across a subgraph's frame keeps its marks.
            Link(new(from, to, edge.Label, false, edge.Dotted, Relation: RelationKind.EntityRelationship, FromCardinality: edge.FromCardinality, ToCardinality: edge.ToCardinality) {
                FromPort = edge.FromPort,
                ToPort = edge.ToPort
            }, firstStroke);
        }
        else {
            _links.Add(new(from, to, edge.Label, edge.Arrow || edge.FromArrow, edge.Dotted, firstStroke, _strokes.Count - firstStroke) {
                FromPort = edge.FromPort,
                ToPort = edge.ToPort,
                FromArrow = edge.FromArrow
            });
        }
        if (!_valid)
            return ReleaseRouter();
        // The router stays for the next edge: mark again the cells this one changed, as a new router would see them.
        NoteWritten(labelCount, arrowCount);
        foreach (int cell in path)
            Refresh(router, cell);
        if (route.LabelX >= 0) {
            for (int y = route.LabelY; y < route.LabelY + labelRows; y++) {
                for (int x = route.LabelX - 1; x <= route.LabelX + labelWidth; x++)
                    Refresh(router, (y * width) + x);
            }
        }
        for (int i = labelCount; i < _labels.Count; i++) {
            for (int x = _labels[i].X - 1; x <= _labels[i].X + TerminalCells.Measure(_labels[i].Text); x++)
                Refresh(router, (_labels[i].Y * width) + x);
        }
        for (int i = arrowCount; i < _arrows.Count; i++)
            Refresh(router, (_arrows[i].Y * width) + _arrows[i].X);
        for (int i = strokeCount; i < _strokes.Count; i++) {
            SceneStroke stroke = _strokes[i];
            for (int y = Math.Min(stroke.Y1, stroke.Y2); y <= Math.Max(stroke.Y1, stroke.Y2); y++) {
                for (int x = Math.Min(stroke.X1, stroke.X2); x <= Math.Max(stroke.X1, stroke.X2); x++)
                    Refresh(router, (y * width) + x);
            }
        }
        _routerCurrent = true;
        return true;
    }

    // The router boundary edges share, kept while edge after edge is routed and nothing else is drawn: any other drawing in between
    // (each drawing call clears the flag) makes a new one.
    private GraphLayout.Router? _router;
    private bool _routerCurrent;

    /// <summary>
    /// The router for the next boundary edge: boxes are walls kept clear of, labels and heads are walls, the blank each side of a label costs, and lines and frames already
    /// drawn are crossed straight and never run along. It is marked once, and after each edge only where that edge drew.
    /// </summary>
    private GraphLayout.Router BoundaryRouter() {
        if (_router is { } kept && _routerCurrent) {
            kept.Budget(1);
            return kept;
        }
        _router?.Release();
        _lease.Router = _router = null;
        var router = _lease.Router = _router = new GraphLayout.Router(width, height, 1);
        foreach (SceneShape shape in _shapes) {
            if (shape.Kind != ShapeKind.Cluster)
                router.Box(shape.X, shape.Y, shape.Width, shape.Height);
        }
        router.Snapshot();
        for (int cell = 0; cell < width * height; cell++)
            router.Drawn(cell, _slots[cell].Lines & 15, _slots[cell].Glyph);
        foreach (SceneLabel label in _labels)
            router.Written(label.X, label.Y, TerminalCells.Measure(label.Text));
        foreach (Arrow arrow in _arrows)
            router.Wall(arrow.X, arrow.Y, 1, 1);
        NoteAll();
        return router;
    }

    private void Refresh(GraphLayout.Router router, int cell) {
        if ((uint)cell >= (uint)(width * height))
            return;
        router.Refresh(cell, _slots[cell].Lines & 15, _slots[cell].Glyph, (_written![cell] & (WrittenText | WrittenHead)) != 0, (_written[cell] & WrittenBeside) != 0);
    }

    // What labels and heads there are on each cell, while a router is kept: a cell is marked again without looking through them all.
    // A cell of a text is no wall where it was beside an earlier one; WrittenCover is on every one. Boxes are noted too, not frames.
    private const byte WrittenText = 1, WrittenBeside = 2, WrittenHead = 4, WrittenCover = 8, WrittenBox = 16, WrittenInner = 32;
    private byte[]? _written;

    /// <summary>The last such map, kept for the thread and taken while in use: a rented one would be the second of its size beside the router's.</summary>
    [ThreadStatic]
    private static byte[]? t_written;

    /// <summary>The largest map kept: twice the cells of the largest drawing.</summary>
    private const int MostKept = 1 << 19;

    /// <summary>
    /// For labels of so many rows, the longest free stretch each row of the drawing has at most, as last seen: what is drawn only takes
    /// room, so a row without enough is not looked at again.
    /// </summary>
    private Dictionary<int, int[]>? _room;

    /// <summary>Notes all labels, heads and boxes afresh in <see cref="_written"/>.</summary>
    private void NoteAll() {
        if (_written is null) {
            _written = t_written is { } kept && kept.Length >= width * height ? kept : new byte[width * height];
            t_written = null;
        }
        _room = null;
        Array.Clear(_written, 0, width * height);
        foreach (SceneShape shape in _shapes) {
            if (shape.Kind != ShapeKind.Cluster)
                NoteShape(shape, WrittenBox);
        }
        NoteWritten(0, 0);
    }

    private void NoteShape(SceneShape shape, byte mark) {
        int left = Math.Clamp(shape.X, 0, width), right = Math.Clamp(shape.X + shape.Width, left, width);
        for (int y = Math.Max(0, shape.Y); y < Math.Min(height, shape.Y + shape.Height); y++) {
            foreach (ref byte cell in _written.AsSpan((y * width) + left, right - left))
                cell |= mark;
        }
    }

    /// <summary>Notes the labels and heads from the given ones on in <see cref="_written"/>. A cell beside one label is no wall for a later one's text.</summary>
    private void NoteWritten(int firstLabel, int firstArrow) {
        for (int i = firstLabel; i < _labels.Count; i++) {
            SceneLabel label = _labels[i];
            if ((uint)label.Y >= (uint)height)
                continue;
            int end = label.X + TerminalCells.Measure(label.Text);
            for (int x = Math.Max(0, label.X - 1); x <= Math.Min(end, width - 1); x++) {
                ref byte cell = ref _written![(label.Y * width) + x];
                if (x < label.X || x == end)
                    cell |= WrittenBeside;
                else
                    cell |= WrittenCover;
                if ((cell & WrittenBeside) == 0)
                    cell |= WrittenText;
            }
        }
        for (int i = firstArrow; i < _arrows.Count; i++) {
            if ((uint)_arrows[i].X < (uint)width && (uint)_arrows[i].Y < (uint)height)
                _written![(_arrows[i].Y * width) + _arrows[i].X] |= WrittenHead;
        }
    }

    /// <summary>Returns the boundary router's arrays to the pool; false, for a route that failed.</summary>
    private bool ReleaseRouter() {
        _router?.Release();
        _lease.Router = _router = null;
        if (_written is { Length: <= MostKept } written && written.Length > (t_written?.Length ?? 0))
            t_written = written;
        _written = null;
        return false;
    }

    /// <summary>The direction a head points, as a router heading: up, right, down, left.</summary>
    /// <summary>Whether a port cell is off every subgraph frame: a frame drawn tight round a box runs through its ports.</summary>
    private bool PortFree(int cell) {
        int x = cell % width, y = cell / width;
        foreach (SceneShape shape in _shapes) {
            if (shape.Kind == ShapeKind.Cluster && x >= shape.X && x < shape.X + shape.Width && y >= shape.Y && y < shape.Y + shape.Height
                && (x == shape.X || x == shape.X + shape.Width - 1 || y == shape.Y || y == shape.Y + shape.Height - 1))
                return false;
        }
        return true;
    }

    private static int Heading(char arrow) => arrow switch { '▲' => 0, '▶' or '►' => 1, '▼' => 2, _ => 3 };

    /// <summary>
    /// The middle of each side of <paramref name="shape"/>, or of the one requested. With the width of the edge's label
    /// (<paramref name="label"/>, 0 for none), where another edge has the middle of a side, a free cell of that side near it: with room
    /// for the label between them where the side has it, else with a blank between them, so that edges to one side of a box come in
    /// beside each other rather than round it.
    /// </summary>
    private int Ports(SceneShape shape, Span<(int Cell, char Direction)> ports, char requested = '\0', int label = -1) {
        Span<(int X, int Y, char Direction)> candidates = [(shape.X - 1, shape.Y + (shape.Height / 2), '▶'), (shape.X + shape.Width, shape.Y + (shape.Height / 2), '◀'), (shape.X + (shape.Width / 2), shape.Y - 1, '▼'), (shape.X + (shape.Width / 2), shape.Y + shape.Height, '▲')];
        int count = 0;
        foreach ((int x, int y, char direction) in candidates) {
            if (requested != '\0' && direction != (requested switch { 'L' => '▶', 'R' => '◀', 'T' => '▼', 'B' => '▲', _ => '\0' }))
                continue;
            if ((uint)x < width && (uint)y < height)
                ports[count++] = (label >= 0 ? Beside((y * width) + x, direction is '▶' or '◀') : (y * width) + x, direction);
        }

        return count;

        int Beside(int middle, bool down) {
            if (Unused(middle))
                return middle;
            int step = down ? width : 1, before = (down ? shape.Height : shape.Width) / 2, after = (down ? shape.Height : shape.Width) - before - 1;
            // Lines on neighbouring rows read apart, but not their labels.
            for (int least = down ? 2 : Math.Max(4, label + 2); least > (down && label > 0 ? 1 : 0); least = least > 4 ? 4 : least >> 1) {
                for (int off = least; off < Math.Max(before, after); off++) {
                    if (off < after && Drawn(shape, middle + (off * step), down) && Apart(middle + (off * step), step, least))
                        return middle + (off * step);
                    if (off < before && Drawn(shape, middle - (off * step), down) && Apart(middle - (off * step), step, least))
                        return middle - (off * step);
                }
            }
            return middle;
        }

        bool Apart(int cell, int step, int least) {
            for (int off = 0; off < least; off++) {
                if (!Unused(cell + (off * step)) || !Unused(cell - (off * step)))
                    return false;
            }
            return true;
        }

        bool Unused(int cell) => (uint)cell >= (uint)(width * height) || (_slots[cell].Lines == 0 && _slots[cell].Glyph == 0);
    }

    /// <summary>Every router state that leaves or enters <paramref name="shape"/> by a cell along its sides (or the one side requested), off its corners.</summary>
    private int[] Sides(SceneShape shape, char requested, bool arriving) {
        var states = new List<int>(2 * (shape.Width + shape.Height));
        for (int x = shape.X + 1; x < shape.X + shape.Width - 1; x++) {
            Add(x, shape.Y - 1, 'T');
            Add(x, shape.Y + shape.Height, 'B');
        }
        for (int y = shape.Y + 1; y < shape.Y + shape.Height - 1; y++) {
            Add(shape.X - 1, y, 'L');
            Add(shape.X + shape.Width, y, 'R');
        }
        return [.. states];

        void Add(int x, int y, char side) {
            if ((requested != '\0' && requested != side) || (uint)x >= width || (uint)y >= height)
                return;
            int cell = (y * width) + x, into = Heading(Side(shape, cell));
            if (!Drawn(shape, cell, side is 'L' or 'R'))
                return;
            states.Add((cell * 4) + (arriving ? into : into ^ 2));
        }
    }

    /// <summary>Whether something of the shape stands on the row of a cell at its left or right side: a figure's box is taller than the figure.</summary>
    private bool Drawn(SceneShape shape, int cell, bool side = true) {
        int y = cell / width;
        if (!side || shape.Kind == ShapeKind.Cluster)
            return true;
        foreach (CellSlot slot in _slots.AsSpan((y * width) + shape.X, shape.Width)) {
            if (slot.Glyph != 0 || slot.Lines != 0)
                return true;
        }
        foreach (SceneLabel label in _labels) {
            if (label.Y == y && label.X >= shape.X && label.X < shape.X + shape.Width)
                return true;
        }
        return false;
    }

    /// <summary>The head an edge draws where it meets <paramref name="shape"/> from <paramref name="cell"/>, beside one of its sides.</summary>
    private char Side(SceneShape shape, int cell) {
        int x = cell % width, y = cell / width;
        return x < shape.X ? '▶' : x >= shape.X + shape.Width ? '◀' : y < shape.Y ? '▼' : '▲';
    }

    /// <summary>Draws the stretches of a plain route that hide nothing: it runs behind the boxes, labels and heads in its way.</summary>
    private void PlainLine(GraphLayout.Router router, List<int> path, bool dotted, bool thick) {
        for (int first = 0; first < path.Count; first++) {
            int count = 0;
            while (first + count < path.Count && !router.Hidden(path[first + count]))
                Merge(path[first + count++]);
            // One cell alone between two things in the way shows no line, and lines already there show this one: each stroke adds to the
            // drawing, so there are no more than it has cells for.
            if (count > 1 && !Shown(CollectionsMarshal.AsSpan(path).Slice(first, count), dotted, thick))
                GraphLayout.Draw(this, path, new GraphLayout.RoutedEdge { First = first, Count = count, LabelX = -1 }, width, 0, 0, dotted, thick);
            first += count;
        }
    }

    /// <summary>Whether the cells of a line already have all that it would draw.</summary>
    private bool Shown(ReadOnlySpan<int> run, bool dotted, bool thick) {
        for (int i = 0; i < run.Length; i++) {
            int wanted = (i > 0 ? Arm(run[i - 1] - run[i]) : 0) | (i < run.Length - 1 ? Arm(run[i + 1] - run[i]) : 0) | (dotted ? 0 : 128) | (thick && !dotted ? 64 : 0);
            if ((_slots[run[i]].Lines & wanted) != wanted)
                return false;
        }
        return true;

        int Arm(int to) => to == 1 ? 2 : to == -1 ? 8 : to > 0 ? 4 : 1;
    }

    private bool Headed(int cell) => _slots[cell].Glyph is not ('\0' or ' ') || (_written![cell] & (WrittenCover | WrittenHead)) != 0;

    /// <summary>
    /// Writes a label in the free place nearest to <paramref name="cell"/>, a blank each side, for one with none beside its line; false when
    /// the drawing has none. Its rows are looked through outwards from there, each only while it may have the room (<see cref="_room"/>).
    /// </summary>
    private bool LabelNearby(string text, int cells, int rows, int cell) {
        if (rows > height)
            return false;
        if (!(_room ??= []).TryGetValue(rows, out int[]? room))
            Array.Fill(_room[rows] = room = new int[height - rows + 1], int.MaxValue);
        int wanted = (cell % width) - (cells / 2), middle = (cell / width) - (rows / 2), best = int.MaxValue, bestX = -1, bestY = -1;
        long looks = 0;
        for (int away = 0; 2 * away < best && away <= height + rows; away++) {
            Row(middle - away);
            if (away > 0)
                Row(middle + away);
        }
        GraphLayout.Router.Look(looks);
        if (bestX < 0)
            return false;
        GraphLayout.DrawEdgeLabel(this, bestX, bestY, text);
        return _valid;

        void Row(int y) {
            if ((uint)y >= (uint)room.Length || room[y] < cells + 2)
                return;
            int longest = 0, first = -1;
            looks += width;
            // The columns outside the drawing are blank.
            for (int x = 0; x <= width + 1; x++) {
                if (x <= width && (x == width || Free(x, y)))
                    continue;
                int run = x - first;
                longest = Math.Max(longest, run);
                if (run >= cells + 2) {
                    int left = Math.Clamp(wanted, first + 1, x - 1 - cells), far = (2 * Math.Abs(y - middle)) + Math.Abs(left - wanted);
                    if (far < best)
                        (best, bestX, bestY) = (far, left, y);
                }
                first = x + 1;
            }
            room[y] = longest;
        }

        bool Free(int x, int y) {
            for (int at = (y * width) + x, row = 0; row < rows; row++, at += width) {
                if (_slots[at].Lines != 0 || _slots[at].Glyph is not ('\0' or ' ') || (_written![at] & (WrittenCover | WrittenHead | WrittenBox)) != 0)
                    return false;
            }
            return true;
        }
    }

    private bool RouteLabel(string text, int cells, int rows, List<int> path) {
        ReadOnlySpan<int> offsets = [-1, 1, -2, 2, -3, 3, -4, 4, -5, 5, -6, 6, -7, 7, -8, 8, -9, 9, -10, 10, -11, 11, -12, 12];
        for (int i = path.Count / 2; i < path.Count; i++) {
            int x = path[i] % width;
            int y = path[i] / width;
            int left = Math.Clamp(x - (cells / 2), 0, Math.Max(0, width - cells));
            foreach (int offset in offsets) {
                int row = y + offset;
                if (row < 0 || row + rows > height || left + cells > width)
                    continue;
                bool empty = true;
                for (int r = row; r < row + rows && empty; r++) {
                    for (int cell = (r * width) + left; cell < (r * width) + left + cells && empty; cell++)
                        empty = _slots[cell].Glyph == 0 && _slots[cell].Lines == 0 && (_written![cell] & (WrittenCover | WrittenBox)) == 0;
                }
                if (!empty)
                    continue;
                GraphLayout.DrawEdgeLabel(this, left, row, text);
                return _valid;
            }
        }

        return false;
    }

    private bool RouteOpenLabel(string text, ReadOnlySpan<(int Previous, int Queued)> path, ReadOnlySpan<byte> blocked) {
        int cells = TerminalCells.Measure(text);
        ReadOnlySpan<int> offsets = [-1, 0, 1, -2, 2, -3, 3, -4, 4, -5, 5, -6, 6, -7, 7, -8, 8, -9, 9, -10, 10, -11, 11, -12, 12];
        for (int i = path.Length / 2; i < path.Length; i++) {
            int x = path[i].Queued % width;
            int y = path[i].Queued / width;
            int left = Math.Clamp(x - (cells / 2), 0, Math.Max(0, width - cells));
            foreach (int offset in offsets) {
                int row = y + offset;
                if ((uint)row >= height || left + cells > width || blocked.Slice((row * width) + left, cells).Contains((byte)1))
                    continue;
                Label(left, row, text);
                return _valid;
            }
        }

        return false;
    }

    private void Merge(int position) {
        int connections = _slots[position].Glyph switch {
            '─' or '┄' => 10,
            '│' or '┆' => 5,
            '┌' => 6,
            '┐' => 12,
            '└' => 3,
            '┘' => 9,
            '┼' => 15,
            '┬' => 14,
            '┴' => 11,
            '├' => 7,
            '┤' => 13,
            _ => 0
        };
        if (connections == 0)
            return;
        _slots[position].Lines |= (byte)(connections | 128);
        _slots[position].Glyph = default;
    }

    internal void SequenceArrow(int x, int y, char direction) {
        Put(x, y, direction);
        _arrows[^1] = _arrows[^1] with {
            AtTip = true
        };
    }

    /// <summary>
    /// <paramref name="scene"/> without the blank rows and columns round what it draws, as a diagram drawn inside another one
    /// needs it; the scene itself when there are none or when it draws nothing.
    /// </summary>
    internal static TextScene Cropped(TextScene scene) {
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1, row = 0;
        foreach (Range line in scene.Drawing.AsSpan().Split('\n')) {
            ReadOnlySpan<char> remaining = scene.Drawing.AsSpan()[line];
            int column = 0;
            while (!remaining.IsEmpty) {
                int length = TerminalCells.NextCellLength(remaining);
                int cells = TerminalCells.Measure(remaining[..length]);
                if (!remaining[..length].IsWhiteSpace()) {
                    (left, right) = (Math.Min(left, column), Math.Max(right, column + cells - 1));
                    (top, bottom) = (Math.Min(top, row), row);
                }
                column += cells;
                remaining = remaining[length..];
            }
            row++;
        }
        if (right < 0 || (left == 0 && top == 0 && right == scene.Width - 1 && bottom == scene.Height - 1))
            return scene;
        var canvas = new CellCanvas(right - left + 1, bottom - top + 1);
        canvas.Include(scene, -left, -top, cropped: true);
        return canvas.TryBuild(out string text) ? canvas.Scene(scene.SourceMemory, text) : scene;
    }

    /// <param name="scene">What to draw.</param>
    /// <param name="x">Where its first column goes.</param>
    /// <param name="y">Where its first row goes.</param>
    /// <param name="cropped">Whether it may stand out of this canvas where it draws nothing.</param>
    internal void Include(TextScene scene, int x, int y, bool cropped = false) {
        _routerCurrent = false;
        if (!cropped && (x < 0 || y < 0 || x + scene.Width > width || y + scene.Height > height)) {
            _valid = false;
            return;
        }

        int row = 0;
        foreach (Range line in scene.Drawing.AsSpan().Split('\n')) {
            ReadOnlySpan<char> remaining = scene.Drawing.AsSpan()[line];
            int column = 0;
            while (!remaining.IsEmpty) {
                int length = TerminalCells.NextCellLength(remaining);
                int cells = TerminalCells.Measure(remaining[..length]);
                if (length == 1 && cells == 1 && remaining[0] != ' ' && (uint)(x + column) < (uint)width && (uint)(y + row) < (uint)height)
                    _slots[((y + row) * width) + x + column].Glyph = remaining[0];
                column += cells;
                remaining = remaining[length..];
            }

            row++;
        }

        int shapeBase = _shapes.Count;
        int strokeBase = _strokes.Count;
        foreach (SceneShape shape in scene.Shapes.Span)
            _shapes.Add(shape with { X = shape.X + x, Y = shape.Y + y });
        foreach (SceneStroke stroke in scene.Strokes.Span)
            _strokes.Add(stroke with { X1 = stroke.X1 + x, X2 = stroke.X2 + x, Y1 = stroke.Y1 + y, Y2 = stroke.Y2 + y });
        foreach (SceneLabel label in scene.Labels.Span)
            _labels.Add(label with { X = label.X + x, Y = label.Y + y });
        foreach (Arrow arrow in scene.Arrows.Span)
            _arrows.Add(arrow with { X = arrow.X + x, Y = arrow.Y + y });
        foreach (Link link in scene.Links.Span)
            _links.Add(link with { From = link.From + shapeBase, To = link.To + shapeBase, FirstStroke = link.FirstStroke + strokeBase });
        foreach (Sector sector in scene.Sectors.Span)
            Sector(sector with { X = sector.X + x, Y = sector.Y + y });
        foreach (ScheduleTask task in scene.Schedule.Span)
            Schedule(task);
        int areaBase = _areas?.Count ?? 0;
        foreach (Area area in scene.Areas.Span)
            Area(area with { X = area.X + x, Y = area.Y + y, Parent = area.Parent < 0 ? -1 : area.Parent + areaBase }, paint: false);
        foreach (ScenePath path in scene.Paths.Span)
            Path(path with { OffsetX = path.OffsetX + x, OffsetY = path.OffsetY + y }, paint: false);
    }
}
