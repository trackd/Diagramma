using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.C4;

/// <summary>
/// Mermaid 13's C4 relation router: a straight line where it crosses no other element; else an elbow through a free lane in
/// the gap between columns or rows, a lane round the elements in the way, or a path through the channels between them. Every
/// route claims its lanes and ports, so that no two run on top of each other. The comparisons are counted: once the budget is
/// spent, a route left that is blocked takes the cheap ways only (a corner, or a lane round the elements in its way) and goes
/// straight only when none of them is clear either. A route is tested only against the elements, titles, lanes and ports near
/// it, as grids of cells over the drawing and a list of ports per box find them; the budget is still counted as if against
/// everything.
/// </summary>
internal sealed class C4Router {
    private const float Near = 6, FrameNear = 3, PortStep = 12, Lane = 20, LaneStep = 7, PairShift = 7, Lean = 30;
    internal const float PortInset = 8;
    /// <summary>A line along a side of an element crosses it (diagram-c4 layout/shapes.ts <c>hitRect</c>), which <see cref="PixelRoutes.Crosses"/> leaves out.</summary>
    private const float Touch = 0.01f;
    private const float ElbowCrossing = 1e6f, DetourCrossing = 8, ChannelBend = 100, ChannelCrossing = 50;
    private const int LaneTries = 4, PortTries = 9, PortCandidates = 4, AcrossTries = 9;
    // The comparisons the routes may take; the labels have a budget of their own.
    private const int WorkBudget = 12_000_000, MaxChannelCells = 65_536;

    /// <summary>An element, boundary or boundary title; a line beside a person leaves its body, from <paramref name="PortTop"/> down.</summary>
    internal readonly record struct Box(int Item, Vector2 Min, Vector2 Max, float PortTop, Vector2[]? Outline = null) {
        internal Vector2 Center => (Min + Max) / 2;
        internal Vector2 PortCenter => (Min with { Y = PortTop } + Max) / 2;
    }

    /// <summary>A route, the stretch its label may sit on, and the side the label is pushed to (zero centres it; at most <paramref name="Lean"/> when set), and from a loop how far it keeps on that side.</summary>
    internal readonly record struct Path(List<Vector2> Points, int Along, Vector2 Side, float Lean = 0, float Gap = 0) {
        internal Vector2 From => Points[Along];
        internal Vector2 To => Points[Along + 1];
    }

    /// <summary>A straight stretch of a route: where it lies, and its two ends along the other axis.</summary>
    private readonly record struct Stretch(float At, float Low, float High);

    private readonly record struct Port(int Side, float At, Vector2 Point, Vector2 Out);

    private enum Sides { Left, Right, Top, Bottom }

    private readonly Box[] _boxes;
    // The elements, then the boundary titles; only the first _blocks are in the way.
    private readonly List<Box> _obstacles = [];
    private readonly int _elements;
    private int _blocks;
    private readonly List<Stretch> _upright = [], _level = [], _frameUpright = [], _frameLevel = [];
    private readonly List<(int Item, int Side, float At)> _claims = [];
    private readonly float[] _lanes = new float[AcrossTries];
    // The channel search's queue.
    private readonly PriorityQueue<int, (float Cost, int Order)> _open = new();
    /// <summary>The lanes of <see cref="Channel"/> and the edges they lie between, kept for the next route: three arrays of one size are more than the pool keeps for a thread.</summary>
    private float[] _columnLanes = [], _rowLanes = [], _edges = [];
    private int _work;
    // The items a route's ends are: what it may cross. A boundary holding the other end is no end here: its title is in the way.
    private int _skipFrom, _skipTo;
    // The obstacles in one grid; the frames, then the routes' stretches, upright in another and level in a third; and the claims
    // on each box, latest first.
    private Scratch? _near;
    private readonly int _frames;

    /// <summary>The grids, the claims' chains and the candidates' buffer, kept for the next drawing on this thread.</summary>
    private sealed class Scratch {
        internal readonly C4SpatialGrid Obstacles = new(), Upright = new(), Level = new();
        internal int[] Claims = [], Next = [];
    }

    [ThreadStatic] private static Scratch? t_scratch;

    internal C4Router(Box[] boxes, ReadOnlySpan<bool> clusters, List<Box> titles) {
        _boxes = boxes;
        for (int i = 0; i < boxes.Length; i++) {
            if (!clusters[i]) {
                _obstacles.Add(boxes[i]);
                continue;
            }
            Vector2 min = boxes[i].Min, max = boxes[i].Max;
            _frameUpright.Add(new(min.X, min.Y, max.Y));
            _frameUpright.Add(new(max.X, min.Y, max.Y));
            _frameLevel.Add(new(min.Y, min.X, max.X));
            _frameLevel.Add(new(max.Y, min.X, max.X));
        }
        _elements = _blocks = _obstacles.Count;
        _obstacles.AddRange(titles);
        _frames = _frameUpright.Count;
        Scratch near = _near = t_scratch ?? new();
        t_scratch = null;
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity), sizes = default;
        int items = 0;
        foreach (ref readonly Box box in boxes.AsSpan()) {
            (low, high) = (Vector2.Min(low, box.Min), Vector2.Max(high, box.Max));
            items = Math.Max(items, box.Item + 1);
        }
        foreach (ref readonly Box box in CollectionsMarshal.AsSpan(_obstacles)) {
            (low, high) = (Vector2.Min(low, box.Min), Vector2.Max(high, box.Max));
            sizes += Vector2.Abs(box.Max - box.Min);
        }
        // Cells about as wide as an element.
        float size = Math.Clamp(_obstacles.Count > 0 ? (sizes.X + sizes.Y) / (2 * _obstacles.Count) : 0, 32, 512);
        near.Obstacles.Reset(low, high, size, _obstacles.Count);
        for (int i = 0; i < _obstacles.Count; i++)
            near.Obstacles.Box(i, _obstacles[i].Min, _obstacles[i].Max);
        near.Upright.Reset(low, high, size, _frames);
        near.Level.Reset(low, high, size, _frames);
        for (int i = 0; i < _frames; i++) {
            Stretch upright = _frameUpright[i], level = _frameLevel[i];
            near.Upright.Stretch(i, new(upright.At, upright.Low), new(upright.At, upright.High));
            near.Level.Stretch(i, new(level.Low, level.At), new(level.High, level.At));
        }
        if (near.Claims.Length < items)
            near.Claims = new int[Math.Max(items, near.Claims.Length * 2)];
        near.Claims.AsSpan(0, items).Fill(-1);
    }

    /// <summary>Hands the grids back for the next drawing on this thread; the router routes no more.</summary>
    internal void Release() {
        if (_near is { } near)
            t_scratch = near;
        _near = null;
    }

    private Scratch Grids => _near ?? throw new InvalidOperationException("The router was released.");

    private void Claim(int item, int side, float at) {
        Scratch near = Grids;
        int claim = _claims.Count;
        _claims.Add((item, side, at));
        if (item < 0)
            return;
        if (item >= near.Claims.Length) {
            int length = near.Claims.Length;
            Array.Resize(ref near.Claims, Math.Max(item + 1, length * 2));
            near.Claims.AsSpan(length).Fill(-1);
        }
        if (near.Next.Length <= claim)
            Array.Resize(ref near.Next, Math.Max(claim + 1, Math.Max(16, near.Next.Length * 2)));
        near.Next[claim] = near.Claims[item];
        near.Claims[item] = claim;
    }

    /// <summary>Takes back the stretches and claims after these counts, the last first.</summary>
    private void Undo(int upright, int level, int claims, int uprightEntries, int levelEntries) {
        Scratch near = Grids;
        _upright.RemoveRange(upright, _upright.Count - upright);
        _level.RemoveRange(level, _level.Count - level);
        near.Upright.Truncate(uprightEntries);
        near.Level.Truncate(levelEntries);
        for (int claim = _claims.Count - 1; claim >= claims; claim--) {
            if (_claims[claim].Item >= 0)
                near.Claims[_claims[claim].Item] = near.Next[claim];
        }

        _claims.RemoveRange(claims, _claims.Count - claims);
    }

    /// <summary>Makes room for the lanes and ports of <paramref name="routes"/> routes of a few stretches each, at once.</summary>
    internal void Reserve(int routes) {
        _upright.EnsureCapacity(_upright.Count + (2 * routes));
        _level.EnsureCapacity(_level.Count + (2 * routes));
        _claims.EnsureCapacity(_claims.Count + (2 * routes));
        Scratch near = Grids;
        if (near.Next.Length < _claims.Capacity)
            Array.Resize(ref near.Next, _claims.Capacity);
        // A stretch falls in a few cells.
        near.Upright.Reserve(near.Upright.Entries + (8 * routes), _frames + _upright.Capacity);
        near.Level.Reserve(near.Level.Entries + (8 * routes), _frames + _level.Capacity);
    }

    internal bool Spent => _work >= WorkBudget;

    internal void Charge(int comparisons) => _work = (int)Math.Min(WorkBudget, (long)_work + comparisons);

    /// <summary>The step between <paramref name="count"/> lines joining two boxes that each want <paramref name="wanted"/>, within the room both share.</summary>
    internal float Step(int from, int to, int count, float wanted) =>
        MathF.Min(MathF.Max(2 * PairShift, wanted), 2 * Room(_boxes[from], _boxes[to]) / Math.Max(1, count - 1));

    /// <summary>Whether lines between the two run more across than up and down, so that labels on them stack by their height.</summary>
    internal bool Across(int from, int to) {
        var delta = Vector2.Abs(_boxes[to].Center - _boxes[from].Center);
        return delta.X > delta.Y && !Holds(_boxes[from], _boxes[to]) && !Holds(_boxes[to], _boxes[from]);
    }

    /// <summary>The route between two boxes, moved <paramref name="shift"/> sideways among the others between the same two.</summary>
    internal Path Route(int from, int to, float shift) {
        WorkWatch.Check();
        ref readonly Box a = ref _boxes[from], b = ref _boxes[to];
        if (Holds(a, b) || Holds(b, a))
            return Within(a, b, shift);
        (_skipFrom, _skipTo) = (from, to);
        _blocks = _elements;
        if (Spent || _obstacles.Count == _elements)
            return Along(a, b, shift);
        // A line keeps off the boundary titles where it can do so without crossing an element: the route that avoids them
        // too is tried first, and only where it fails, the one that minds the elements alone.
        int upright = _upright.Count, level = _level.Count, claims = _claims.Count;
        int uprightEntries = Grids.Upright.Entries, levelEntries = Grids.Level.Entries;
        _blocks = _obstacles.Count;
        Path steered = Along(a, b, shift);
        _blocks = _elements;
        if (ClearOf(steered.Points, 0, _obstacles.Count) && (steered.Points.Count == 2 || ClearOf(steered.Points, 0, _elements, Near)))
            return steered;
        Undo(upright, level, claims, uprightEntries, levelEntries);
        return Along(a, b, shift);
    }

    /// <summary>How far a loop reaches out of its box.</summary>
    internal const float LoopReach = 28;

    private const float LoopSpread = 10, LoopInset = 4, LoopLabelGap = 4;

    /// <summary>The loop of a relation from a box to itself, at its right side: the <paramref name="place"/>th from the top of <paramref name="count"/>.</summary>
    internal Path Loop(int item, int place, int count) {
        Box box = _boxes[item];
        float half = MathF.Max(0, ((box.Max.Y - box.PortTop) / 2) - LoopInset), spread = MathF.Min(half / ((2 * count) - 1), LoopSpread);
        float y = box.PortCenter.Y + (((4 * place) - (2 * (count - 1))) * spread), far = box.Max.X + LoopReach;
        var points = new List<Vector2>(4) { End(y - spread), new(far, y - (2 * spread)), new(far, y + (2 * spread)), End(y + spread) };
        Take(points);
        // Its two ends hold their places on the side, as any other route's ports do.
        Claim(item, (int)Sides.Right, y - spread);
        Claim(item, (int)Sides.Right, y + spread);
        return new(points, 1, new(1, 0), Gap: LoopLabelGap);

        Vector2 End(float at) {
            return On(box, new(far, at), new(box.Center.X, at));
        }
    }

    private Path Along(in Box a, in Box b, float shift) {
        (Vector2 From, Vector2 To) line = Connect(a, b, shift);
        if (!Blocked(line, out bool byElement))
            return Straight(line, shift);
        if (!Spent && shift == 0 && !byElement && PastTitles(a, b) is { } past)
            return Straight(past, 0);
        bool upright = MathF.Abs(line.From.X - line.To.X) < 0.01f;
        if (upright || MathF.Abs(line.From.Y - line.To.Y) < 0.01f)
            return Detour(a, b, upright, line);
        if (!Spent && (Elbow(a, b) ?? Channel(a, b)) is { } way)
            return way;
        return Spent ? Fallback(a, b, line) : Straight(line, shift);
    }

    private Path Straight((Vector2 From, Vector2 To) line, float shift) {
        var points = new List<Vector2>(2) { line.From, line.To };
        Take(points);
        return new(points, 0, Normal(line.From, line.To) * MathF.Sign(shift));
    }

    private static Vector2 Normal(Vector2 from, Vector2 to) {
        Vector2 delta = to - from;
        float length = delta.Length();
        return length < 0.001f ? new(0, 1) : new(-delta.Y / length, delta.X / length);
    }

    private static bool Holds(in Box outer, in Box inner) =>
        outer.Min.X <= inner.Min.X && outer.Min.Y <= inner.Min.Y && outer.Max.X >= inner.Max.X && outer.Max.Y >= inner.Max.Y;

    /// <summary>Where a line from outside to inside meets the box's outline.</summary>
    private static Vector2 On(in Box box, Vector2 outside, Vector2 inside) =>
        box.Outline is { } outline ? PixelShapes.Clip(outline, outside, inside) : PixelRoutes.Border(inside, outside, box.Min, box.Max);

    /// <summary>The line between two boxes before any shift: upright or level through the span they share, else from middle to middle.</summary>
    private static (Vector2 From, Vector2 To) Base(in Box a, in Box b) {
        float left = MathF.Max(a.Min.X, b.Min.X), right = MathF.Min(a.Max.X, b.Max.X);
        if (left < right)
            return (new((left + right) / 2, a.PortCenter.Y), new((left + right) / 2, b.PortCenter.Y));
        float top = MathF.Max(a.PortTop, b.PortTop), bottom = MathF.Min(a.Max.Y, b.Max.Y);
        return top < bottom ? (new(a.Center.X, (top + bottom) / 2), new(b.Center.X, (top + bottom) / 2)) : (a.PortCenter, b.PortCenter);
    }

    private static Vector2 NearestSide(in Box outer, in Box inner) {
        float left = inner.Min.X - outer.Min.X, right = outer.Max.X - inner.Max.X, top = inner.Min.Y - outer.Min.Y, bottom = outer.Max.Y - inner.Max.Y;
        float least = MathF.Min(MathF.Min(left, right), MathF.Min(top, bottom));
        return least == left ? new(outer.Min.X, inner.Center.Y) : least == right ? new(outer.Max.X, inner.Center.Y)
            : least == bottom ? new(inner.Center.X, outer.Max.Y) : new(inner.Center.X, outer.Min.Y);
    }

    private static (Vector2 From, Vector2 To) Connect(in Box a, in Box b, float shift) {
        (Vector2 from, Vector2 to) = Base(a, b);
        Vector2 apart = Normal(from, to) * shift;
        from += apart;
        to += apart;
        return (On(a, to, from), On(b, from, to));
    }

    /// <summary>How far the straight line between two boxes can move to either side and still meet both.</summary>
    private static float Room(in Box a, in Box b) {
        bool down = Holds(a, b);
        if (down || Holds(b, a)) {
            Box outer = down ? a : b, inner = down ? b : a;
            return MathF.Max(0, Reach(inner, inner.Center, Normal(NearestSide(outer, inner), inner.Center)) - PortInset);
        }
        (Vector2 from, Vector2 to) = Base(a, b);
        Vector2 normal = Normal(from, to);
        return MathF.Max(0, MathF.Min(Reach(a, from, normal), Reach(b, to, normal)) - PortInset);

        static float Reach(in Box box, Vector2 point, Vector2 normal) {
            float reach = float.PositiveInfinity;
            if (MathF.Abs(normal.X) > 1e-4f)
                reach = MathF.Min(point.X - box.Min.X, box.Max.X - point.X) / MathF.Abs(normal.X);
            if (MathF.Abs(normal.Y) > 1e-4f)
                reach = MathF.Min(reach, MathF.Min(point.Y - box.PortTop, box.Max.Y - point.Y) / MathF.Abs(normal.Y));
            return reach;
        }
    }

    private bool Blocked((Vector2 From, Vector2 To) line, out bool byElement) {
        bool blocked = byElement = false;
        Charge(_blocks);
        Scratch near = Grids;
        ReadOnlySpan<Box> obstacles = CollectionsMarshal.AsSpan(_obstacles)[.._blocks];
        foreach (int i in near.Obstacles.Along(line.From, line.To, Touch)) {
            if (i >= obstacles.Length)
                continue;
            ref readonly Box box = ref obstacles[i];
            if (Ends(box) || !PixelRoutes.Crosses(line.From, line.To, box.Min - new Vector2(Touch), box.Max + new Vector2(Touch)))
                continue;
            blocked = true;
            byElement |= i < _elements;
            if (byElement)
                break;
        }
        return blocked;
    }

    /// <summary>The straight line moved sideways past the titles in its way, within the room the two boxes share.</summary>
    private (Vector2 From, Vector2 To)? PastTitles(in Box a, in Box b) {
        float room = Room(a, b);
        Buffer4<Vector2> pointBuffer = default;
        Span<Vector2> points = pointBuffer[..2];
        for (int k = 1; !Spent && (k + 1) / 2 * LaneStep <= room; k++) {
            (Vector2 From, Vector2 To) line = Connect(a, b, Alternate(k) * LaneStep);
            (points[0], points[1]) = (line.From, line.To);
            if (ClearOf(points, 0, _blocks, Near) && FreePath(points))
                return line;
        }
        return null;
    }

    /// <summary>0, 1, -1, 2, -2 and so on.</summary>
    private static int Alternate(int k) => (k & 1) != 0 ? (k + 1) / 2 : -(k / 2);

    /// <summary>Whether a path keeps <paramref name="room"/> from the obstacles from <paramref name="first"/> to <paramref name="end"/>, its two ends aside.</summary>
    private bool ClearOf(List<Vector2> points, int first, int end, float room = 0) => ClearOf(CollectionsMarshal.AsSpan(points), first, end, room);

    private bool ClearOf(ReadOnlySpan<Vector2> points, int first, int end, float room = 0) {
        Charge((end - first) * Math.Max(1, points.Length - 1));
        room = MathF.Max(room, Touch);
        var grow = new Vector2(room);
        Scratch near = Grids;
        ReadOnlySpan<Box> obstacles = CollectionsMarshal.AsSpan(_obstacles);
        for (int p = 1; p < points.Length; p++) {
            foreach (int i in near.Obstacles.Along(points[p - 1], points[p], room)) {
                if (i < first || i >= end)
                    continue;
                ref readonly Box box = ref obstacles[i];
                if (!Ends(box) && PixelRoutes.Crosses(points[p - 1], points[p], box.Min - grow, box.Max + grow))
                    return false;
            }
        }
        return true;
    }

    private bool Ends(in Box box) => box.Item == _skipFrom || box.Item == _skipTo;

    private bool Free(bool upright, float at, float first, float last) {
        float low = MathF.Min(first, last), high = MathF.Max(first, last);
        List<Stretch> routes = upright ? _upright : _level, frames = upright ? _frameUpright : _frameLevel;
        Charge(routes.Count);
        // The frames are counted only where the routes leave the way clear.
        if (!Clear(routes, Near, _frames))
            return false;
        Charge(frames.Count);
        return Clear(frames, FrameNear, 0);

        bool Clear(List<Stretch> list, float gap, int offset) {
            Scratch near = Grids;
            C4SpatialGrid grid = upright ? near.Upright : near.Level;
            Vector2 from = At(upright, at - gap, low), to = At(upright, at + gap, high);
            foreach (int item in grid.Over(Vector2.Min(from, to), Vector2.Max(from, to))) {
                int index = item - offset;
                if (index < 0 || index >= list.Count)
                    continue;
                Stretch other = list[index];
                if (MathF.Abs(other.At - at) < gap && other.Low < high && other.High > low)
                    return false;
            }
            return true;
        }
    }

    private bool FreePath(ReadOnlySpan<Vector2> points) {
        for (int i = 1; i < points.Length; i++) {
            Vector2 p = points[i - 1], q = points[i];
            if (MathF.Abs(p.X - q.X) < 0.01f ? !Free(true, p.X, p.Y, q.Y) : MathF.Abs(p.Y - q.Y) < 0.01f && !Free(false, p.Y, p.X, q.X))
                return false;
        }
        return true;
    }

    private int Crossings(ReadOnlySpan<Vector2> points) {
        int count = 0;
        for (int i = 1; i < points.Length; i++) {
            Vector2 p = points[i - 1], q = points[i];
            bool upright = MathF.Abs(p.X - q.X) < 0.01f;
            float at = Axis(upright, p), low = MathF.Min(Axis(!upright, p), Axis(!upright, q)), high = MathF.Max(Axis(!upright, p), Axis(!upright, q));
            List<Stretch> list = upright ? _level : _upright;
            Charge(list.Count);
            Scratch near = Grids;
            C4SpatialGrid grid = upright ? near.Level : near.Upright;
            // The other way's stretches lie at a place between low and high and run past at.
            Vector2 from = At(!upright, low, at), to = At(!upright, high, at);
            foreach (int item in grid.Over(Vector2.Min(from, to), Vector2.Max(from, to))) {
                int index = item - _frames;
                if (index < 0 || index >= list.Count)
                    continue;
                Stretch other = list[index];
                if (other.At > low && other.At < high && other.Low < at && other.High > at)
                    count++;
            }
        }
        return count;
    }

    /// <summary>Keeps the routes after this one off its upright and level stretches.</summary>
    internal void Take(List<Vector2> points) => Take(CollectionsMarshal.AsSpan(points));

    private void Take(ReadOnlySpan<Vector2> points) {
        for (int i = 1; i < points.Length; i++) {
            Vector2 p = points[i - 1], q = points[i];
            if (MathF.Abs(p.X - q.X) < 0.01f) {
                Stretch stretch = new(p.X, MathF.Min(p.Y, q.Y), MathF.Max(p.Y, q.Y));
                Grids.Upright.Stretch(_frames + _upright.Count, new(stretch.At, stretch.Low), new(stretch.At, stretch.High));
                _upright.Add(stretch);
            }
            else if (MathF.Abs(p.Y - q.Y) < 0.01f) {
                Stretch stretch = new(p.Y, MathF.Min(p.X, q.X), MathF.Max(p.X, q.X));
                Grids.Level.Stretch(_frames + _level.Count, new(stretch.Low, stretch.At), new(stretch.High, stretch.At));
                _level.Add(stretch);
            }
        }
    }

    /// <summary>The places on a side clear of the lines already there, nearest <paramref name="want"/> first; at least one.</summary>
    private int Ports(in Box box, Sides side, float want, Span<float> into) {
        bool across = side is Sides.Left or Sides.Right;
        float low = (across ? box.PortTop : box.Min.X) + PortInset, high = (across ? box.Max.Y : box.Max.X) - PortInset;
        want = MathF.Min(high, MathF.Max(low, want));
        int count = 0;
        for (int k = 0; k < PortTries && count < PortCandidates; k++) {
            float at = want + (Alternate(k) * PortStep);
            if (at < low || at > high)
                continue;
            Charge(_claims.Count);
            bool clear = true;
            Scratch near = Grids;
            if (box.Item < 0) {
                foreach (ref readonly (int Item, int Side, float At) claim in CollectionsMarshal.AsSpan(_claims))
                    clear &= claim.Item != box.Item || claim.Side != (int)side || MathF.Abs(claim.At - at) >= PortStep;
            }
            else if (box.Item < near.Claims.Length) {
                for (int claim = near.Claims[box.Item]; claim >= 0 && clear; claim = near.Next[claim])
                    clear &= _claims[claim].Side != (int)side || MathF.Abs(_claims[claim].At - at) >= PortStep;
            }

            if (clear)
                into[count++] = at;
        }
        if (count == 0)
            into[count++] = want;
        return count;
    }

    /// <summary>The point at <paramref name="along"/> on an upright or level lane.</summary>
    private static Vector2 At(bool upright, float lane, float along) => upright ? new(lane, along) : new(along, lane);

    private static float Axis(bool x, Vector2 point) => x ? point.X : point.Y;

    /// <summary>The four corners of an elbow or a detour.</summary>
    [InlineArray(4)]
    private struct Corners {
        private Vector2 _first;
    }

    /// <summary>The cheapest elbow found so far, and the ports it leaves and reaches.</summary>
    private struct Choice {
        internal Corners Points;
        internal float Least;
        internal bool Found;
        internal (int Side, float At) From, To;
    }

    /// <summary>Three stretches through a lane in the gap between the two boxes.</summary>
    private Path? Elbow(in Box a, in Box b) {
        var choice = new Choice { Least = float.PositiveInfinity };
        // The elbows that keep some room from the elements first, else any that crosses none.
        for (int pass = 0; pass < 2 && !choice.Found; pass++) {
            if (a.Max.X <= b.Min.X || b.Max.X <= a.Min.X)
                Sweep(true, a, b, pass == 0, ref choice);
            if (a.Max.Y <= b.Min.Y || b.Max.Y <= a.Min.Y)
                Sweep(false, a, b, pass == 0, ref choice);
        }
        if (!choice.Found)
            return null;
        var points = new List<Vector2>(4);
        points.AddRange(choice.Points);
        Take(points);
        Claim(a.Item, choice.From.Side, choice.From.At);
        Claim(b.Item, choice.To.Side, choice.To.At);
        return new(points, 1, default);
    }

    /// <summary>Tries the elbows through upright or level lanes; keeps the first that is cheaper than the choice so far.</summary>
    private void Sweep(bool upright, in Box a, in Box b, bool apart, ref Choice choice) {
        Vector2 middleA = a.Center, middleB = b.Center;
        bool forward = Axis(upright, middleB) > Axis(upright, middleA);
        float towards = MathF.Sign(Axis(!upright, middleB) - Axis(!upright, middleA));
        Sides first = upright ? forward ? Sides.Right : Sides.Left : forward ? Sides.Bottom : Sides.Top;
        Sides last = upright ? forward ? Sides.Left : Sides.Right : forward ? Sides.Top : Sides.Bottom;
        Buffer4<float> startBuffer = default, endBuffer = default;
        Span<float> starts = startBuffer[..PortCandidates], ends = endBuffer[..PortCandidates];
        starts = starts[..Ports(a, first, Axis(!upright, middleA) + (towards * Axis(!upright, a.Max - a.Min) / 4), starts)];
        ends = ends[..Ports(b, last, Axis(!upright, middleB) - (towards * Axis(!upright, b.Max - b.Min) / 4), ends)];
        float low = Axis(upright, forward ? a.Max : b.Max), high = Axis(upright, forward ? b.Min : a.Min);
        float step = MathF.Max(LaneStep, (high - low) / 4);
        int lanes = 0;
        for (int k = 0; k < AcrossTries; k++) {
            float at = ((low + high) / 2) + (Alternate(k) * step);
            if (at >= low + Near && at <= high - Near)
                _lanes[lanes++] = at;
        }
        Buffer4<Vector2> pointBuffer = default;
        Span<Vector2> points = pointBuffer;
        foreach (float p0 in starts) {
            foreach (float p1 in ends) {
                for (int lane = 0; lane < lanes && !Spent; lane++) {
                    Vector2 out0 = At(upright, _lanes[lane], p0), out1 = At(upright, _lanes[lane], p1);
                    points[0] = On(a, out0, At(upright, Axis(upright, middleA), p0));
                    (points[1], points[2]) = (out0, out1);
                    points[3] = On(b, out1, At(upright, Axis(upright, middleB), p1));
                    if (!ClearOf(points, 0, _blocks, apart ? Near : 0) || !FreePath(points))
                        continue;
                    float cost = (Crossings(points) * ElbowCrossing) + Length(points);
                    if (cost >= choice.Least)
                        continue;
                    points.CopyTo(choice.Points);
                    (choice.Least, choice.Found, choice.From, choice.To) = (cost, true, ((int)first, p0), ((int)last, p1));
                    return;
                }
            }
        }
    }

    private static float Length(ReadOnlySpan<Vector2> points) {
        float length = 0;
        for (int i = 1; i < points.Length; i++)
            length += Vector2.Distance(points[i], points[i - 1]);
        return length;
    }

    /// <summary>For an upright or level line past elements: a lane round them on one side.</summary>
    private Path Detour(in Box a, in Box b, bool upright, (Vector2 From, Vector2 To) line) => Claim(Plan(a, b, upright, line), a, b, upright);

    /// <summary>A detour, its two ports, how many lanes out it had to go, whether it crosses no element, and the side it goes round.</summary>
    private struct Way {
        internal Corners Points;
        internal float Start, End;
        internal int Step;
        internal bool Clear, Forward;
    }

    private Path Claim(in Way way, in Box a, in Box b, bool upright) {
        var points = new List<Vector2>(4);
        points.AddRange(way.Points);
        Take(points);
        Claim(a.Item, (int)SideOf(upright, way.Forward), way.Start);
        Claim(b.Item, (int)SideOf(upright, way.Forward), way.End);
        return new(points, 1, upright ? new(way.Forward ? 1 : -1, 0) : default, upright ? Lean : 0);
    }

    private static Sides SideOf(bool upright, bool forward) => upright ? forward ? Sides.Right : Sides.Left : forward ? Sides.Bottom : Sides.Top;

    private Way Plan(Box a, Box b, bool upright, (Vector2 From, Vector2 To) line) {
        WorkWatch.Check();
        Vector2 middleA = a.Center, middleB = b.Center;
        float towards = MathF.Sign(Axis(!upright, middleB) - Axis(!upright, middleA));
        float low = MathF.Min(Axis(!upright, a.Min), Axis(!upright, b.Min)), high = MathF.Max(Axis(!upright, a.Max), Axis(!upright, b.Max));
        // The outside of the drawing when only one side is outside; else the side that crosses fewer lines, then the nearer one.
        bool natural = upright ? line.To.Y > line.From.Y : line.To.X < line.From.X;
        bool outside = Outside(natural), back = Outside(!natural);
        Way way = Around(back && !outside ? !natural : natural);
        if (back == outside) {
            Way other = Around(!natural);
            if ((other.Clear && !way.Clear)
                || (other.Clear == way.Clear && (Crossings(other.Points) * DetourCrossing) + other.Step < (Crossings(way.Points) * DetourCrossing) + way.Step)) {
                way = other;
            }
        }
        return way;

        float LaneOn(bool forward) {
            float lane = forward ? MathF.Max(Axis(upright, a.Max), Axis(upright, b.Max)) : MathF.Min(Axis(upright, a.Min), Axis(upright, b.Min));
            Charge(_blocks);
            Scratch near = Grids;
            ReadOnlySpan<Box> obstacles = CollectionsMarshal.AsSpan(_obstacles)[.._blocks];
            foreach (int i in near.Obstacles.Along(line.From, line.To, 0)) {
                if (i >= obstacles.Length)
                    continue;
                ref readonly Box box = ref obstacles[i];
                if (!Ends(box) && PixelRoutes.Crosses(line.From, line.To, box.Min, box.Max))
                    lane = forward ? MathF.Max(lane, Axis(upright, box.Max)) : MathF.Min(lane, Axis(upright, box.Min));
            }
            return lane;
        }

        bool Outside(bool forward) {
            float lane = LaneOn(forward);
            Charge(_blocks);
            Scratch near = Grids;
            ReadOnlySpan<Box> obstacles = CollectionsMarshal.AsSpan(_obstacles)[.._blocks];
            // What lies across from the two boxes, past the lane.
            Vector2 from = At(upright, forward ? lane : float.NegativeInfinity, low), to = At(upright, forward ? float.PositiveInfinity : lane, high);
            foreach (int i in near.Obstacles.Over(from, to)) {
                if (i >= obstacles.Length)
                    continue;
                ref readonly Box box = ref obstacles[i];
                if (!Ends(box) && Axis(!upright, box.Min) < high && Axis(!upright, box.Max) > low
                    && (forward ? Axis(upright, box.Max) > lane : Axis(upright, box.Min) < lane)) {
                    return false;
                }
            }
            return true;
        }

        Way Around(bool forward) {
            Buffer4<float> portBuffer = default;
            Span<float> ports = portBuffer[..PortCandidates];
            Ports(a, SideOf(upright, forward), Axis(!upright, middleA) + (towards * Axis(!upright, a.Max - a.Min) / 4), ports);
            float start = ports[0];
            Ports(b, SideOf(upright, forward), Axis(!upright, middleB) - (towards * Axis(!upright, b.Max - b.Min) / 4), ports);
            float end = ports[0], lane = LaneOn(forward);
            int sign = forward ? 1 : -1;
            var way = new Way { Start = start, End = end, Step = LaneTries + 1, Forward = forward };
            Corners tried = default;
            for (int k = 0; k <= LaneTries; k++) {
                float at = lane + (sign * (Lane + (k * LaneStep)));
                PointsAt(at, tried);
                if (!ClearOf(tried, 0, _blocks))
                    continue;
                (way.Points, way.Clear) = (tried, true);
                if (Free(upright, at, start, end)) {
                    way.Step = k;
                    return way;
                }
            }
            if (!way.Clear)
                PointsAt(lane + (sign * Lane), way.Points);
            return way;

            void PointsAt(float at, Span<Vector2> into) {
                Vector2 out0 = At(upright, at, start), out1 = At(upright, at, end);
                into[0] = On(a, out0, At(upright, Axis(upright, middleA), start));
                (into[1], into[2]) = (out0, out1);
                into[3] = On(b, out1, At(upright, Axis(upright, middleB), end));
            }
        }
    }

    /// <summary>
    /// A line between a boundary and what it holds: from the nearest of its sides whose line crosses nothing, its title
    /// included; else a path through the channels inside it.
    /// </summary>
    private Path Within(in Box a, in Box b, float shift) {
        bool down = Holds(a, b);
        Box outer = down ? a : b, inner = down ? b : a;
        (_skipFrom, _skipTo) = (inner.Item, inner.Item);
        _blocks = _obstacles.Count;
        float move = down ? shift : -shift;
        // Left, right, bottom and top, the nearest first; ties keep that order.
        Span<int> order = [(int)Sides.Left, (int)Sides.Right, (int)Sides.Bottom, (int)Sides.Top];
        Buffer4<float> gapBuffer = default;
        Span<float> gaps = gapBuffer;
        for (int i = 0; i < 4; i++)
            gaps[i] = Gap(outer, inner, (Sides)order[i]);
        for (int i = 1; i < 4; i++) {
            for (int j = i; j > 0 && gaps[j] < gaps[j - 1]; j--) {
                (gaps[j], gaps[j - 1]) = (gaps[j - 1], gaps[j]);
                (order[j], order[j - 1]) = (order[j - 1], order[j]);
            }
        }

        Buffer4<Vector2> pointBuffer = default;
        Span<Vector2> points = pointBuffer[..2];
        // The sides are cheap to try: they are tried once the budget is spent too.
        for (int pass = 0; pass < 2; pass++) {
            foreach (int side in order) {
                (Vector2 From, Vector2 To) line = Inward(outer, inner, (Sides)side, move);
                (points[0], points[1]) = (line.From, line.To);
                if (ClearOf(points, 0, _blocks, pass == 0 ? Near : 0))
                    return Straight(down ? line : (line.To, line.From), shift);
            }
        }
        if (!Spent && Channel(a, b) is { } way)
            return way;
        (Vector2 From, Vector2 To) nearest = Inward(outer, inner, (Sides)order[0], move);
        return Straight(down ? nearest : (nearest.To, nearest.From), shift);

        static float Gap(in Box outer, in Box inner, Sides side) {
            return side switch {
                Sides.Left => inner.Min.X - outer.Min.X,
                Sides.Right => outer.Max.X - inner.Max.X,
                Sides.Top => inner.Min.Y - outer.Min.Y,
                _ => outer.Max.Y - inner.Max.Y,
            };
        }
    }

    /// <summary>The line from a side of a box to a box it holds, square to that side and moved <paramref name="move"/> along it.</summary>
    private static (Vector2 From, Vector2 To) Inward(in Box outer, in Box inner, Sides side, float move) {
        Vector2 edge = side switch {
            Sides.Left => new(outer.Min.X, inner.Center.Y),
            Sides.Right => new(outer.Max.X, inner.Center.Y),
            Sides.Top => new(inner.Center.X, outer.Min.Y),
            _ => new(inner.Center.X, outer.Max.Y),
        };
        Vector2 apart = Normal(edge, inner.Center) * move;
        return (edge + apart, On(inner, edge + apart, inner.Center + apart));
    }

    /// <summary>
    /// Once the budget is spent, a diagonal line in the way of elements: a corner, across then down or down then across, where
    /// one is clear; else the clear one of the lanes round them, upright or level; else the lane along its longer way.
    /// </summary>
    private Path Fallback(in Box a, in Box b, (Vector2 From, Vector2 To) line) {
        var delta = Vector2.Abs(line.To - line.From);
        bool wide = delta.X >= delta.Y;
        Buffer4<Vector2> triedBuffer = default;
        Span<Vector2> tried = triedBuffer[..3];
        for (int turn = 0; turn < 2; turn++) {
            bool acrossFirst = turn == 0 == wide;
            Vector2 corner = acrossFirst ? new(b.PortCenter.X, a.PortCenter.Y) : new(a.PortCenter.X, b.PortCenter.Y);
            (tried[0], tried[1], tried[2]) = (On(a, corner, a.PortCenter), corner, On(b, corner, b.PortCenter));
            if (!ClearOf(tried, 0, _blocks) || !FreePath(tried))
                continue;
            var points = new List<Vector2>(3);
            points.AddRange(tried);
            Take(points);
            return new(points, Vector2.DistanceSquared(points[0], points[1]) >= Vector2.DistanceSquared(points[1], points[2]) ? 0 : 1, default);
        }
        // The lane along the longer way first: it is the shorter detour.
        Way first = Plan(a, b, !wide, line);
        if (first.Clear)
            return Claim(first, a, b, !wide);
        Way second = Plan(a, b, wide, line);
        return second.Clear ? Claim(second, a, b, wide) : Claim(first, a, b, !wide);
    }

    /// <summary>The port on a side of a box for a line to one it holds, across from that one's middle; its way points inward.</summary>
    private Port Inlet(in Box outer, Sides side, in Box inner) {
        bool across = side is Sides.Left or Sides.Right;
        Buffer4<float> portBuffer = default;
        Span<float> ports = portBuffer[..PortCandidates];
        Ports(outer, side, Axis(!across, inner.Center), ports);
        float at = ports[0];
        return side switch {
            Sides.Left => new((int)side, at, new(outer.Min.X, at), new(1, 0)),
            Sides.Right => new((int)side, at, new(outer.Max.X, at), new(-1, 0)),
            Sides.Top => new((int)side, at, new(at, outer.Min.Y), new(0, 1)),
            _ => new((int)side, at, new(at, outer.Max.Y), new(0, -1)),
        };
    }

    /// <summary>The port on a side of a box for a line towards another: a quarter of the way from the middle.</summary>
    private Port Toward(in Box box, Sides side, in Box to) {
        bool across = side is Sides.Left or Sides.Right;
        Buffer4<float> portBuffer = default;
        Span<float> ports = portBuffer[..PortCandidates];
        Ports(box, side, Axis(!across, box.Center) + (MathF.Sign(Axis(!across, to.Center - box.Center)) * Axis(!across, box.Max - box.Min) / 4), ports);
        float at = ports[0];
        return side switch {
            Sides.Left => new((int)side, at, new(box.Min.X, at), new(-1, 0)),
            Sides.Right => new((int)side, at, new(box.Max.X, at), new(1, 0)),
            Sides.Top => new((int)side, at, new(at, box.Min.Y), new(0, -1)),
            _ => new((int)side, at, new(at, box.Max.Y), new(0, 1)),
        };
    }

    /// <summary>
    /// The path with the least length, bends and crossings along the lanes between the elements, for a diagonal line that no
    /// elbow clears. It may leave and reach any side.
    /// </summary>
    private Path? Channel(in Box a, in Box b) {
        bool holding = Holds(a, b), held = Holds(b, a);
        Buffer4<Port> startBuffer = default, endBuffer = default;
        Span<Port> starts = startBuffer, ends = endBuffer;
        for (int side = 0; side < 4; side++) {
            starts[side] = holding ? Inlet(a, (Sides)side, b) : Toward(a, (Sides)side, b);
            ends[side] = held ? Inlet(b, (Sides)side, a) : Toward(b, (Sides)side, a);
        }
        int columns = LanesOf(true, starts, ends, ref _columnLanes), rows = LanesOf(false, starts, ends, ref _rowLanes);
        float[] xs = _columnLanes, ys = _rowLanes;
        return (long)columns * rows > MaxChannelCells ? null : Search(a, b, starts, ends);

        Path? Search(in Box a, in Box b, ReadOnlySpan<Port> starts, ReadOnlySpan<Port> ends) {
            int cells = columns * rows;
            // The fills of the five tables, then a step per element.
            Charge((4 * cells) + _blocks);
            if (Spent)
                return null;
            bool[] blocked = ArrayPool<bool>.Shared.Rent(cells);
            int[] cuts = ArrayPool<int>.Shared.Rent(cells * 2);
            float[] best = ArrayPool<float>.Shared.Rent(cells * 4);
            int[] before = ArrayPool<int>.Shared.Rent(cells * 4);
            try {
                blocked.AsSpan(0, cells).Clear();
                Span<int> down = cuts.AsSpan(0, cells), across = cuts.AsSpan(cells, cells);
                down.Clear();
                across.Clear();
                best.AsSpan(0, cells * 4).Fill(float.PositiveInfinity);
                before.AsSpan(0, cells * 4).Fill(-1);
                int marked = 0;
                foreach (ref readonly Box box in CollectionsMarshal.AsSpan(_obstacles)[.._blocks]) {
                    for (int i = First(xs, columns, box.Min.X); i < columns && xs[i] <= box.Max.X; i++) {
                        for (int j = First(ys, rows, box.Min.Y); j < rows && ys[j] <= box.Max.Y; j++, marked++)
                            blocked[(i * rows) + j] = true;
                    }
                }
                // How many routes each step down and each step across would cut.
                foreach (ref readonly Stretch stretch in CollectionsMarshal.AsSpan(_level)) {
                    int j = First(ys, rows, stretch.At) - 1;
                    for (int i = First(xs, columns, stretch.Low); (uint)j < (uint)(rows - 1) && i < columns && xs[i] < stretch.High; i++, marked++)
                        down[(i * rows) + j]++;
                }
                foreach (ref readonly Stretch stretch in CollectionsMarshal.AsSpan(_upright)) {
                    int i = First(xs, columns, stretch.At) - 1;
                    for (int j = First(ys, rows, stretch.Low); (uint)i < (uint)(columns - 1) && j < rows && ys[j] < stretch.High; j++, marked++)
                        across[(i * rows) + j]++;
                }
                // Each binary search and each cell marked or tallied.
                Charge(marked + (2 * (_blocks + _level.Count + _upright.Count) * BitOperations.Log2((uint)Math.Max(columns, rows) + 1)));
                PriorityQueue<int, (float Cost, int Order)> open = _open;
                open.Clear();
                int order = 0;
                // The ways are right, left, down and up, so that a way and its reverse differ in their last bit.
                Buffer4<int> goalBuffer = default;
                Span<int> goals = goalBuffer;
                for (int side = 0; side < 4; side++) {
                    int cell = Cell(starts[side].Point), goal = Cell(ends[side].Point);
                    blocked[cell] = blocked[goal] = false;
                    int state = (cell * 4) + Way(starts[side].Out);
                    best[state] = 0;
                    open.Enqueue(state, (0, order++));
                    goals[side] = (goal * 4) + Way(-ends[side].Out);
                }
                while (open.TryDequeue(out int state, out (float Cost, int Order) priority)) {
                    // The dequeue and the four ways from the state.
                    Charge(5 + BitOperations.Log2((uint)open.Count + 1));
                    if (Spent)
                        return null;
                    if (priority.Cost > best[state])
                        continue;
                    int reached = goals.IndexOf(state);
                    if (reached >= 0)
                        return Finish(a, b, Walk(state, before, out int first), starts, first, ends[reached]);
                    int cell = state >> 2, way = state & 3, i = cell / rows, j = cell % rows;
                    for (int next = 0; next < 4; next++) {
                        int ni = i + (next == 0 ? 1 : next == 1 ? -1 : 0), nj = j + (next == 2 ? 1 : next == 3 ? -1 : 0);
                        if (next == (way ^ 1) || ni < 0 || nj < 0 || ni >= columns || nj >= rows || blocked[(ni * rows) + nj])
                            continue;
                        int cut = next < 2 ? across[(Math.Min(i, ni) * rows) + j] : down[(i * rows) + Math.Min(j, nj)];
                        float total = priority.Cost + MathF.Abs(xs[ni] - xs[i]) + MathF.Abs(ys[nj] - ys[j]) + (next == way ? 0 : ChannelBend) + (cut * ChannelCrossing);
                        int target = (((ni * rows) + nj) * 4) + next;
                        if (total >= best[target])
                            continue;
                        best[target] = total;
                        before[target] = state;
                        open.Enqueue(target, (total, order++));
                    }
                }
                return null;
            }
            finally {
                ArrayPool<bool>.Shared.Return(blocked);
                ArrayPool<int>.Shared.Return(cuts);
                ArrayPool<float>.Shared.Return(best);
                ArrayPool<int>.Shared.Return(before);
            }
        }

        // Where a path from inside reaches the side of the box that holds it, square to that side.
        static Vector2 Square(in Port port, Vector2 next) {
            return port.Out.X != 0 ? new(port.Point.X, next.Y) : new(next.X, port.Point.Y);
        }

        int Cell(Vector2 point) {
            return (First(xs, columns, point.X) * rows) + First(ys, rows, point.Y);
        }

        static int Way(Vector2 way) {
            return way.X > 0 ? 0 : way.X < 0 ? 1 : way.Y > 0 ? 2 : 3;
        }

        static int First(float[] list, int count, float value) {
            int at = list.AsSpan(0, count).BinarySearch(value);
            return at < 0 ? ~at : at;
        }

        // The corners of the path that ends in a state, gathered back to front, then in a list of their own size.
        List<Vector2> Walk(int state, int[] before, out int first) {
            int steps = 0;
            for (int at = state; at >= 0; at = before[at])
                steps++;
            Vector2[] corners = ArrayPool<Vector2>.Shared.Rent(steps);
            int count = 0;
            first = state >> 2;
            for (int at = state; at >= 0; at = before[at]) {
                first = at >> 2;
                Vector2 point = new(xs[first / rows], ys[first % rows]);
                if (count > 1 && ((corners[count - 1].X == point.X && corners[count - 2].X == point.X) || (corners[count - 1].Y == point.Y && corners[count - 2].Y == point.Y)))
                    corners[count - 1] = point;
                else
                    corners[count++] = point;
            }
            Span<Vector2> path = corners.AsSpan(0, count);
            path.Reverse();
            var points = new List<Vector2>(count);
            points.AddRange(path);
            ArrayPool<Vector2>.Shared.Return(corners);
            return points;
        }

        Path? Finish(in Box a, in Box b, List<Vector2> points, ReadOnlySpan<Port> starts, int first, in Port end) {
            if (points.Count < 2)
                return null;
            Port start = starts[0];
            foreach (Port port in starts) {
                if (Cell(port.Point) == first)
                    start = port;
            }

            Settle(points, a, b, holding, held);
            points[0] = holding ? Square(start, points[1]) : On(a, points[1], start.Out.X != 0 ? new(a.Center.X, points[1].Y) : new(points[1].X, a.Center.Y));
            points[^1] = held ? Square(end, points[^2]) : On(b, points[^2], end.Out.X != 0 ? new(b.Center.X, points[^2].Y) : new(points[^2].X, b.Center.Y));
            if (!ClearOf(points, 0, _blocks))
                return null;
            Take(points);
            Claim(a.Item, start.Side, start.At);
            Claim(b.Item, end.Side, end.At);
            // The label's stretch: the longest between two bends, or the longest of all on a path of two.
            int low = points.Count > 3 ? 1 : 0, along = low;
            for (int i = low; i + low + 1 < points.Count; i++) {
                if (Vector2.Distance(points[i], points[i + 1]) > Vector2.Distance(points[along], points[along + 1]))
                    along = i;
            }

            return new(points, along, default);
        }
    }

    /// <summary>
    /// The lanes along one axis, sorted and distinct, in an array kept for the next route: the middle between neighbouring edges, one past either
    /// end, and the ports' own lines.
    /// </summary>
    private int LanesOf(bool x, ReadOnlySpan<Port> starts, ReadOnlySpan<Port> ends, ref float[] lanes) {
        int count = (2 * _blocks) + starts.Length + ends.Length;
        Charge(2 * count * (BitOperations.Log2((uint)count) + 1));
        if (_edges.Length < count)
            _edges = new float[count];
        float[] edges = _edges;
        int n = 0;
        foreach (ref readonly Box box in CollectionsMarshal.AsSpan(_obstacles)[.._blocks]) {
            edges[n++] = Axis(x, box.Min);
            edges[n++] = Axis(x, box.Max);
        }
        foreach (Port port in starts)
            edges[n++] = Axis(x, port.Point);
        foreach (Port port in ends)
            edges[n++] = Axis(x, port.Point);
        Span<float> sorted = edges.AsSpan(0, n);
        sorted.Sort();
        sorted = sorted[..Distinct(sorted)];
        int most = sorted.Length + 1 + starts.Length + ends.Length;
        if (lanes.Length < most)
            lanes = new float[most];
        int m = 0;
        lanes[m++] = sorted[0] - Lane;
        lanes[m++] = sorted[^1] + Lane;
        for (int i = 1; i < sorted.Length; i++)
            lanes[m++] = (sorted[i - 1] + sorted[i]) / 2;
        foreach (Port port in starts)
            lanes[m++] = Axis(x, port.Point);
        foreach (Port port in ends)
            lanes[m++] = Axis(x, port.Point);
        Span<float> all = lanes.AsSpan(0, m);
        all.Sort();
        return Distinct(all);

        static int Distinct(Span<float> sorted) {
            int n = 0;
            foreach (float value in sorted) {
                if (n == 0 || value != sorted[n - 1])
                    sorted[n++] = value;
            }

            return n;
        }
    }

    /// <summary>
    /// Moves each stretch between two bends off the lanes of other routes while the path stays clear of the elements and keeps
    /// out of its two ends: the first and last stretches leave them from outside.
    /// </summary>
    private void Settle(List<Vector2> points, in Box a, in Box b, bool holding, bool held) {
        for (int i = 1; i + 2 < points.Count; i++) {
            Vector2 p = points[i], q = points[i + 1];
            bool upright = p.X == q.X;
            float at = Axis(upright, p), first = Axis(!upright, p), last = Axis(!upright, q);
            if (Free(upright, at, first, last))
                continue;
            bool moved = false;
            for (int k = 1; k <= 2 * LaneTries && !moved; k++) {
                float lane = at + (Alternate(k) * LaneStep);
                points[i] = At(upright, lane, first);
                points[i + 1] = At(upright, lane, last);
                moved = ClearOf(points, 0, _blocks) && Free(upright, lane, first, last) && Apart(points, i, a, b, holding, held) && Apart(points, i + 1, a, b, holding, held);
            }
            if (!moved)
                (points[i], points[i + 1]) = (p, q);
        }
    }

    /// <summary>Whether a corner keeps its room from both ends, a box that holds the route aside, and the stretches beside it cross neither.</summary>
    private static bool Apart(List<Vector2> points, int corner, in Box a, in Box b, bool holding, bool held) {
        return (holding || Away(a)) && (held || Away(b));

        bool Away(in Box box) {
            Vector2 point = points[corner];
            return !(point.X > box.Min.X - Near && point.X < box.Max.X + Near && point.Y > box.Min.Y - Near && point.Y < box.Max.Y + Near)
                && !(corner > 1 && PixelRoutes.Crosses(points[corner - 1], point, box.Min, box.Max))
                && !(corner + 2 < points.Count && PixelRoutes.Crosses(point, points[corner + 1], box.Min, box.Max));
        }
    }
}
