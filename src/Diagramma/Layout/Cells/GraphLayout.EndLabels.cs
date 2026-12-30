using Diagramma.Rendering;

namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    /// <summary>Where an end label may go: the cells it can take, and the boxes it must not cover.</summary>
    internal interface IEndLabelRoom {
        /// <summary>Whether the cell is on the drawing.</summary>
        bool Inside(int x, int y);
        /// <summary>Whether the cell is inside a node's box: the label never goes there, nor past it.</summary>
        bool Box(int x, int y);
        /// <summary>Whether the cell holds nothing: no line, mark, label or frame.</summary>
        bool Free(int x, int y);
    }

    /// <summary>
    /// Places a class relationship's end label (a multiplicity) as Mermaid 13's text output does (<c>endLabels</c> and
    /// <c>endLabelAt</c> in core/src/layout/layered/index.ts, on the grid): beside the run that leaves the end's side, one blank cell
    /// off the line, starting <paramref name="along"/> cells out from the end cell (<paramref name="x"/>, <paramref name="y"/>), past
    /// the end's marker; on the side the route does not turn towards (<paramref name="lean"/>, the sign of its first step across), and
    /// where something is in the way, further out on whichever side needs less. A side that runs into a box is not taken. Mermaid lets
    /// a label cover another edge's line; here a line is in the way too, so that no line is broken by a multiplicity.
    /// </summary>
    /// <c>outX</c> and <c>outY</c> are the way out of the box at this end. Returns whether a place was found: the label's left cell and row.
    internal static bool PlaceEndLabel<T>(in T room, int x, int y, int outX, int outY, int lean, int along, int width, out int labelX, out int labelY) where T : struct, IEndLabelRoom {
        int first = lean > 0 ? -1 : 1;
        int a = Push(room, x, y, outX, outY, first, along, width);
        int b = Push(room, x, y, outX, outY, -first, along, width);
        int away = a >= 0 && (b < 0 || a <= b) ? first : b >= 0 ? -first : 0;
        (labelX, labelY) = away == 0 ? (0, 0) : At(x, y, outX, outY, away, along + (away == first ? a : b), width);
        return away != 0;
    }

    /// <summary>The label's left cell and row on side <paramref name="away"/>, <paramref name="out"/> cells out along the run.</summary>
    private static (int X, int Y) At(int x, int y, int outX, int outY, int away, int @out, int width) {
        if (outX == 0) {
            // A run down or up: the label's row out along it, the label one blank right (away > 0) or left of the line.
            return (away > 0 ? x + 2 : x - 1 - width, y + (outY * @out));
        }
        // A run across: the label's near end out along it, one blank row below (away > 0) or above the line.
        int near = x + (outX * @out);
        return (outX > 0 ? near : near - width + 1, away > 0 ? y + 2 : y - 2);
    }

    /// <summary>How far out the label must move on side <paramref name="away"/> to be clear, or -1 where it would cover a box or leave the drawing.</summary>
    private static int Push<T>(in T room, int x, int y, int outX, int outY, int away, int along, int width) where T : struct, IEndLabelRoom {
        for (int push = 0; push <= 64; push++) {
            (int left, int row) = At(x, y, outX, outY, away, along + push, width);
            bool free = true;
            for (int i = left; i < left + width; i++) {
                if (!room.Inside(i, row) || room.Box(i, row))
                    return -1;
                free &= room.Free(i, row);
            }
            if (free)
                return push;
        }
        return -1;
    }

    /// <summary>The router's grid as room for end labels, once every edge is routed: its walls are boxes and labels, its lines the routes.</summary>
    private readonly struct RouterRoom(Router router, List<Node> nodes, int[] scratch, int boxesAt) : IEndLabelRoom {
        public bool Inside(int x, int y) => router.Inside(x, y);
        public bool Box(int x, int y) {
            for (int index = 0; index < nodes.Count; index++) {
                Node node = nodes[index];
                if (x >= node.X && y >= node.Y && x < node.X + scratch[boxesAt + (2 * index)] && y < node.Y + scratch[boxesAt + (2 * index) + 1])
                    return true;
            }
            return false;
        }
        public bool Free(int x, int y) => router.Free(x, y);
    }

    /// <summary>
    /// Places the multiplicities of the class relationships among <paramref name="edges"/>, each start then end in model order, as
    /// Mermaid 13 places them once the routes are final. Each takes its cells from the room for the next.
    /// </summary>
    private static bool PlaceMultiplicities(Router router, List<Node> nodes, List<Edge> edges, RoutedEdge[] routes, List<int> cells, int gridWidth, int[] scratch, int boxesAt, int endLabels) {
        var room = new RouterRoom(router, nodes, scratch, boxesAt);
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            ref RoutedEdge route = ref routes[index];
            scratch[endLabels + (4 * index)] = scratch[endLabels + (4 * index) + 2] = -1;
            if (edge.Deferred || !edge.ClassEnds || route.Count == 0)
                continue;
            for (int end = 0; end < 2; end++) {
                string? text = end == 0 ? edge.FromMultiplicity : edge.ToMultiplicity;
                if (text is null)
                    continue;
                // The end cell, the way out of the box there, and the first step across the run, walking from the end.
                int step = end == 0 ? 1 : -1, at = end == 0 ? route.First : route.First + route.Count - 1;
                int cell = cells[at], x = cell % gridWidth, y = cell / gridWidth;
                (int outX, int outY) = route.Count > 1 ? (Math.Sign((cells[at + step] % gridWidth) - x), Math.Sign((cells[at + step] / gridWidth) - y))
                    : end == 0 ? (Router.Dx(route.Start), Router.Dy(route.Start)) : (-Router.Dx(route.End), -Router.Dy(route.End));
                int lean = 0;
                for (int i = at; lean == 0 && i >= route.First && i < route.First + route.Count; i += step) {
                    int across = outX == 0 ? (cells[i] % gridWidth) - x : (cells[i] / gridWidth) - y;
                    lean = Math.Sign(across);
                }
                bool marked = (end == 0 ? edge.FromMarker : edge.ToMarker) is not (null or Pixels.Drawing.EdgeMarker.None);
                // Past the start's marker; at the target past the head's room (one cell) whether or not it has a marker.
                int along = end == 1 || marked ? 1 : 0, width = TerminalCells.Measure(text);
                if (!PlaceEndLabel(room, x, y, outX, outY, lean, along, width, out int labelX, out int labelY))
                    return false;
                for (int i = labelX; i < labelX + width; i++)
                    router.WallCell(i, labelY);
                (scratch[endLabels + (4 * index) + (2 * end)], scratch[endLabels + (4 * index) + (2 * end) + 1]) = (labelX, labelY);
            }
        }
        return true;
    }
}
