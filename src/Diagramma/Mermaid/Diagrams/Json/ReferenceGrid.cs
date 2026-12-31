using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>
/// Leads a YAML reference round the boxes as Mermaid 13 does: the cheapest way over a grid of lines beside the boxes and the lines
/// there are, by length, bends, crossings and the lines it runs along (diagram-json layout/alias-route.ts <c>routeOne</c>).
/// </summary>
internal sealed class ReferenceGrid(ReferenceGrid.Rectangle[] boxes) {
    internal readonly record struct Rectangle(double Left, double Top, double Right, double Bottom);

    /// <summary>A straight piece of a line: level or upright, where it is and from where to where it runs.</summary>
    private readonly record struct Wall(bool Level, double At, double From, double To);

    /// <summary>The piece between a box and where the search starts or ends.</summary>
    private readonly record struct Stub(bool Level, double At, double From, double To, double Tip);

    private const double Near = 1e-4, Clear = 4, Turn = 25, Overlap = 400, SolidOverlap = 10_000, Crossing = 60;
    private const int LaneStep = 8, Reach = 16;
    /// <summary>The grid points all searches of a drawing may look at together: about a quarter of a second.</summary>
    private const long MostPoints = 1_500_000;

    private readonly List<Wall> _solid = [], _references = [];
    private readonly List<double> _across = [], _along = [], _sorted = [];
    // What the step to the right of a point and the one below it cost beside their length; infinite where there is no way.
    private double[] _right = [], _below = [], _costs = [];
    private int[] _before = [];
    private readonly List<int> _heap = [];
    private long _points;

    /// <summary>Adds the pieces of a line that is drawn, of a reference or of a link.</summary>
    internal void Add(ReadOnlySpan<Vector2> line, bool reference) {
        List<Wall> walls = reference ? _references : _solid;
        for (int i = 1; i < line.Length; i++) {
            (double x, double y, double toX, double toY) = (line[i - 1].X, line[i - 1].Y, line[i].X, line[i].Y);
            if (Math.Abs(y - toY) < Near)
                walls.Add(new(true, y, Math.Min(x, toX), Math.Max(x, toX)));
            else if (Math.Abs(x - toX) < Near)
                walls.Add(new(false, x, Math.Min(y, toY), Math.Max(y, toY)));
        }
    }

    /// <summary>
    /// The way from <paramref name="start"/>, left towards <paramref name="leave"/>, to <paramref name="end"/>, on whose side
    /// <paramref name="arrive"/> points out; each turns first on its lane. Null where there is none, or the drawing had its share of points.
    /// </summary>
    internal Vector2[]? Route(Vector2 start, Vector2 leave, int from, int lane, Vector2 end, Vector2 arrive, int to, int endLane) {
        (double X, double Y) first = Out(start, leave, from, lane), last = Out(end, arrive, to, endLane);
        Lines(first, last);
        int width = _across.Count, height = _along.Count, size = width * height;
        if ((_points += size) > MostPoints)
            return null;
        if (_right.Length < size)
            (_right, _below, _costs, _before) = (new double[size], new double[size], new double[size * 3], new int[size * 3]);
        ReadOnlySpan<Stub> stubs = [StubOf(start, first), StubOf(end, last)];
        for (int attempt = 0; attempt < 3; attempt++) {
            Price(attempt == 0 ? 2 : 0.5, strict: attempt < 2, stubs);
            if (Search(first, last, leave, arrive) is var goal and >= 0)
                return Trace(goal, start, end);
        }
        return null;
    }

    private static Stub StubOf(Vector2 at, (double X, double Y) tip) {
        bool level = Math.Abs(at.Y - tip.Y) < Near;
        double box = level ? at.X : at.Y, main = level ? tip.X : tip.Y;
        return new(level, level ? tip.Y : tip.X, Math.Min(box, main), Math.Max(box, main), main);
    }

    /// <summary>Straight out of the box to its lane, or less where a box or a link is in the way (<c>safeStub</c>).</summary>
    private (double X, double Y) Out(Vector2 at, Vector2 way, int self, int lane) {
        double limit = double.PositiveInfinity;
        bool level = way.X != 0;
        double main = level ? at.X : at.Y, cross = level ? at.Y : at.X;
        bool forth = way.X + way.Y > 0;
        for (int i = 0; i < boxes.Length; i++) {
            if (i == self)
                continue;
            Rectangle box = boxes[i];
            (double low, double high, double near, double far) = level ? (box.Top, box.Bottom, box.Left, box.Right) : (box.Left, box.Right, box.Top, box.Bottom);
            double gap = forth ? near - main : main - far;
            if (cross >= low - 2 && cross <= high + 2 && gap >= 0)
                limit = Math.Min(limit, gap - 3);
        }
        foreach (Wall wall in _solid) {
            double gap = forth ? wall.From - main : main - wall.To;
            if (wall.Level == level && Math.Abs(cross - wall.At) < Clear && gap >= 2)
                limit = Math.Min(limit, gap - 2);
        }
        double distance = Math.Max(2, Math.Min(Reach + (lane * LaneStep), limit));
        return (at.X + (way.X * distance), at.Y + (way.Y * distance));
    }

    /// <summary>The lines of the grid (<c>buildCoords</c>).</summary>
    private void Lines((double X, double Y) first, (double X, double Y) last) {
        _across.Clear();
        _along.Clear();
        double left = Math.Min(first.X, last.X), right = Math.Max(first.X, last.X), top = Math.Min(first.Y, last.Y), bottom = Math.Max(first.Y, last.Y);
        foreach (int step in (ReadOnlySpan<int>)[0, -LaneStep, LaneStep, -12, 12]) {
            _across.AddRange(first.X + step, last.X + step);
            _along.AddRange(first.Y + step, last.Y + step);
        }
        foreach (Rectangle box in boxes) {
            (left, right, top, bottom) = (Math.Min(left, box.Left), Math.Max(right, box.Right), Math.Min(top, box.Top), Math.Max(bottom, box.Bottom));
            _across.AddRange(box.Left - 12, box.Right + 12, box.Left - 20, box.Right + 20);
            _along.AddRange(box.Top - 12, box.Bottom + 12, box.Top - 20, box.Bottom + 20);
        }
        foreach (List<Wall> walls in (ReadOnlySpan<List<Wall>>)[_solid, _references]) {
            foreach (Wall wall in walls)
                (wall.Level ? _along : _across).AddRange(wall.At - LaneStep, wall.At + LaneStep);
        }

        _across.AddRange(left - 28, right + 28);
        _along.AddRange(top - 28, bottom + 28);
        Middles(static box => (box.Left, box.Right), _across);
        Middles(static box => (box.Top, box.Bottom), _along);
        Thin(_across, first.X, last.X);
        Thin(_along, first.Y, last.Y);
    }

    /// <summary>The middle between where a box ends and where the next one starts.</summary>
    private void Middles(Func<Rectangle, (double From, double To)> span, List<double> lines) {
        _sorted.Clear();
        foreach (Rectangle box in boxes)
            _sorted.Add(span(box).From);
        _sorted.Sort();
        foreach (Rectangle box in boxes) {
            double end = span(box).To;
            int next = _sorted.BinarySearch(end + 4);
            // The first that starts past it, not at it.
            next = next < 0 ? ~next : next;
            while (next < _sorted.Count && _sorted[next] <= end + 4)
                next++;
            if (next < _sorted.Count)
                lines.Add((end + _sorted[next]) / 2);
        }
    }

    /// <summary>Sorts the lines and drops one that is nearer than half a pixel to the one before it, but for those of the ends.</summary>
    private static void Thin(List<double> lines, double first, double last) {
        lines.Sort();
        int kept = 0;
        for (int i = 0; i < lines.Count; i++) {
            double line = lines[i], gap = kept == 0 ? double.PositiveInfinity : line - lines[kept - 1];
            if (gap >= 0.5 || (gap >= Near && (Math.Abs(line - first) < Near || Math.Abs(line - last) < Near)))
                lines[kept++] = line;
        }
        CollectionsMarshal.SetCount(lines, kept);
    }

    /// <summary>What each step costs beside its length: no way through a box, or along a link where <paramref name="strict"/>.</summary>
    private void Price(double room, bool strict, ReadOnlySpan<Stub> stubs) {
        ReadOnlySpan<double> across = CollectionsMarshal.AsSpan(_across), along = CollectionsMarshal.AsSpan(_along);
        int width = across.Length;
        _right.AsSpan(0, width * along.Length).Clear();
        _below.AsSpan(0, width * along.Length).Clear();
        foreach (Rectangle box in boxes) {
            // A step meets the box where it reaches into it, so a line on its edge does not.
            Mark(_right, across, along, box.Left - room, box.Right + room, box.Top - room, box.Bottom + room, 1, width, double.PositiveInfinity);
            Mark(_below, along, across, box.Top - room, box.Bottom + room, box.Left - room, box.Right + room, width, 1, double.PositiveInfinity);
        }
        foreach (Wall wall in _references)
            Beside(wall, 2, Overlap, across, along);
        foreach (Wall wall in _solid)
            Beside(wall, -Near, strict ? double.PositiveInfinity : SolidOverlap, across, along);
        foreach (Stub stub in stubs) {
            Block(_right, across, along, level: true, stub, 1, width);
            Block(_below, along, across, level: false, stub, width, 1);
        }

        void Beside(Wall wall, double more, double cost, ReadOnlySpan<double> across, ReadOnlySpan<double> along) {
            if (wall.Level) {
                Mark(_right, across, along, wall.From - more, wall.To + more, wall.At - Clear, wall.At + Clear, 1, across.Length, cost);
                Cross(_below, along, across, wall, across.Length, 1);
            }
            else {
                Mark(_below, along, across, wall.From - more, wall.To + more, wall.At - Clear, wall.At + Clear, across.Length, 1, cost);
                Cross(_right, across, along, wall, 1, across.Length);
            }
        }

        // The steps along `main` that reach between `from` and `to`, on the lines between `low` and `high`.
        static void Mark(double[] costs, ReadOnlySpan<double> main, ReadOnlySpan<double> lines, double from, double to, double low, double high, int step, int next, double cost) {
            int start = Past(main, from), first = Math.Max(0, start - 1);
            for (int line = Past(lines, low); line < lines.Length && lines[line] < high; line++) {
                for (int at = first; at < main.Length - 1 && main[at] < to; at++)
                    costs[(line * next) + (at * step)] += cost;
            }
        }

        // The one step along `main` over the wall, on each line it runs across.
        static void Cross(double[] costs, ReadOnlySpan<double> main, ReadOnlySpan<double> lines, Wall wall, int step, int next) {
            // Also where a line of the grid is on the wall, which Mermaid 13 lets by for nothing.
            int at = Past(main, wall.At + Near) - 1;
            if (at < 0 || at >= main.Length - 1)
                return;
            for (int line = Past(lines, wall.From + Near); line < lines.Length && lines[line] < wall.To - Near; line++)
                costs[(line * next) + (at * step)] += Crossing;
        }

        // The steps that run along a stub or over it, other than from its tip (`stepHitsStub`).
        static void Block(double[] costs, ReadOnlySpan<double> main, ReadOnlySpan<double> lines, bool level, Stub stub, int step, int next) {
            for (int line = 0; line < lines.Length; line++) {
                double at = lines[line];
                if (stub.Level == level ? Math.Abs(at - stub.At) >= 0.5 : at < stub.From - Near || at > stub.To + Near)
                    continue;
                for (int i = 0; i < main.Length - 1; i++) {
                    double low = main[i], high = main[i + 1];
                    bool hits = stub.Level == level ? Math.Min(high, stub.To) - Math.Max(low, stub.From) > Near
                        : low <= stub.At + Near && high >= stub.At - Near && !(Math.Abs(at - stub.Tip) < Near && !(low < stub.At - Near && high > stub.At + Near));
                    if (hits)
                        costs[(line * next) + (i * step)] = double.PositiveInfinity;
                }
            }
        }

        // The first line past a value; a line at it is not past it.
        static int Past(ReadOnlySpan<double> lines, double value) {
            int low = 0, high = lines.Length;
            while (low < high) {
                int middle = (low + high) / 2;
                if (lines[middle] <= value)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    /// <summary>The cheapest way, by the state it ends in, or -1. A state is a point and how the way came to it: level, upright, or not yet.</summary>
    private int Search((double X, double Y) first, (double X, double Y) last, Vector2 leave, Vector2 arrive) {
        ReadOnlySpan<double> across = CollectionsMarshal.AsSpan(_across), along = CollectionsMarshal.AsSpan(_along);
        int width = across.Length, height = along.Length, states = width * height * 3;
        Span<double> costs = _costs.AsSpan(0, states);
        costs.Fill(double.PositiveInfinity);
        int goalX = At(across, last.X), goalY = At(along, last.Y), start = (((At(along, first.Y) * width) + At(across, first.X)) * 3) + 2;
        costs[start] = 0;
        _before[start] = -1;
        _heap.Clear();
        Push(start, costs);
        while (_heap.Count > 0) {
            int state = Pop(costs), came = state % 3, point = state / 3, x = point % width, y = point / width;
            if (x == goalX && y == goalY)
                return state;
            for (int way = 0; way < 4; way++) {
                (int stepX, int stepY) = way switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
                int nextX = x + stepX, nextY = y + stepY;
                if ((uint)nextX >= (uint)width || (uint)nextY >= (uint)height || (came == 2 && stepX == -leave.X && stepY == -leave.Y)
                    || (nextX == goalX && nextY == goalY && stepX == arrive.X && stepY == arrive.Y)) {
                    continue;
                }

                int next = (nextY * width) + nextX, going = way < 2 ? 0 : 1;
                double extra = (way < 2 ? _right : _below)[Math.Min(point, next)];
                if (double.IsPositiveInfinity(extra))
                    continue;
                double length = way < 2 ? Math.Abs(across[nextX] - across[x]) : Math.Abs(along[nextY] - along[y]);
                double cost = costs[state] + length + (came != 2 && came != going ? Turn : 0) + extra;
                next = (next * 3) + going;
                if (cost >= costs[next])
                    continue;
                costs[next] = cost;
                _before[next] = state;
                Push(next, costs);
            }
        }
        return -1;

        static int At(ReadOnlySpan<double> lines, double value) {
            for (int i = 0; i < lines.Length; i++) {
                if (Math.Abs(lines[i] - value) < Near)
                    return i;
            }

            return 0;
        }
    }

    // Mermaid's own heap: which of two equal ways comes first decides the route.
    private void Push(int state, ReadOnlySpan<double> costs) {
        int at = _heap.Count;
        _heap.Add(state);
        while (at > 0) {
            int parent = (at - 1) >> 1;
            if (costs[_heap[parent]] <= costs[state])
                break;
            _heap[at] = _heap[parent];
            at = parent;
        }
        _heap[at] = state;
    }

    private int Pop(ReadOnlySpan<double> costs) {
        int top = _heap[0], last = _heap[^1], count = _heap.Count - 1;
        _heap.RemoveAt(count);
        if (count == 0)
            return top;
        int at = 0;
        for (int left = 1; left < count; left = (2 * at) + 1) {
            int best = left + 1 < count && costs[_heap[left + 1]] < costs[_heap[left]] ? left + 1 : left;
            if (costs[last] <= costs[_heap[best]])
                break;
            _heap[at] = _heap[best];
            at = best;
        }
        _heap[at] = last;
        return top;
    }

    /// <summary>The way back from the end, its corners alone.</summary>
    private Vector2[] Trace(int goal, Vector2 start, Vector2 end) {
        List<Vector2> line = [end];
        for (int state = goal; state >= 0; state = _before[state])
            Add(new((float)_across[state / 3 % _across.Count], (float)_along[state / 3 / _across.Count]));
        Add(start);
        line.Reverse();
        return [.. line];

        void Add(Vector2 point) {
            if (Vector2.Distance(point, line[^1]) < 0.001f)
                return;
            if (line.Count > 1 && ((Same(line[^2].X, line[^1].X) && Same(line[^1].X, point.X)) || (Same(line[^2].Y, line[^1].Y) && Same(line[^1].Y, point.Y))))
                line.RemoveAt(line.Count - 1);
            line.Add(point);
        }

        static bool Same(float a, float b) {
            return MathF.Abs(a - b) < 0.001f;
        }
    }
}
