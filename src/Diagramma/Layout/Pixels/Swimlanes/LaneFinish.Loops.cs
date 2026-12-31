namespace Diagramma.Layout.Pixels.Swimlanes;

// The loops of edges from a box to itself (Mermaid 13's core/src/layout/swimlane/selfLoops.ts).
internal sealed partial class LaneFinish {
    /// <summary>How far a loop stands off its box, and its label's middle beyond half the label.</summary>
    private const double LoopRoom = 26, LabelRoom = 16;
    /// <summary>The room a loop keeps from anything else.</summary>
    private const double LoopClearance = 3;

    /// <summary>The last loop on each side of a box: how far it reaches, and how many there are.</summary>
    private readonly Dictionary<(int Node, LaneFace Side), (double Reach, int Count)> _loops = [];
    private readonly List<int> _nested = [];

    /// <summary>A loop: its four points, its label's box and how far it reaches out.</summary>
    private struct Loop {
        internal LanePoint A, B, C, D;
        internal LaneRect? Label;
        /// <summary>The label's middle.</summary>
        internal LanePoint Middle;
        internal double Outer, Reach;
        internal readonly LaneRect Bounds {
            get {
                LaneRect box = new(Math.Min(Math.Min(A.X, B.X), Math.Min(C.X, D.X)), Math.Min(Math.Min(A.Y, B.Y), Math.Min(C.Y, D.Y)),
                    Math.Max(Math.Max(A.X, B.X), Math.Max(C.X, D.X)), Math.Max(Math.Max(A.Y, B.Y), Math.Max(C.Y, D.Y)));
                return Label is not { } label ? box : new(Math.Min(box.Left, label.Left), Math.Min(box.Top, label.Top), Math.Max(box.Right, label.Right), Math.Max(box.Bottom, label.Bottom));
            }
        }

        internal readonly bool Meets(in LaneRect box) => (Label is { } label && Near(label, box)) || Near(Leg(A, B), box) || Near(Leg(B, C), box) || Near(Leg(C, D), box);
    }

    /// <summary>What a lane has to grow for a loop: from where on everything moves, and whether the loop does.</summary>
    private readonly record struct Widening(bool X, bool AtStart, double Grow, double Cut) {
        internal double LoopBy => AtStart ? Grow : 0;
        internal LanePoint Move(LanePoint point) => Grow > 0 && At(point, X) >= Cut ? Moved(point, X, Grow) : point;
    }

    private readonly record struct LoopPlace(LaneFace Side, double Out, int Level);

    /// <summary>The loop being placed: its edge, box, label (-1: none), lane (-1: none) and how many groups lie between.</summary>
    private readonly record struct LoopAt(int Edge, int Node, int Label, int Lane, int Depth);

    /// <summary>The sides a loop tries, in order, for a flow down, up, to the right or to the left.</summary>
    internal static ReadOnlySpan<LaneFace> LoopSides(bool sideways, bool back) => (sideways, back) switch {
        (true, false) => [LaneFace.Bottom, LaneFace.Top, LaneFace.Left, LaneFace.Right],
        (true, true) => [LaneFace.Bottom, LaneFace.Top, LaneFace.Right, LaneFace.Left],
        (false, true) => [LaneFace.Right, LaneFace.Left, LaneFace.Bottom, LaneFace.Top],
        _ => [LaneFace.Right, LaneFace.Left, LaneFace.Top, LaneFace.Bottom],
    };

    private static bool Near(in LaneRect a, in LaneRect b) =>
        a.Left - LoopClearance < b.Right && b.Left < a.Right + LoopClearance && a.Top - LoopClearance < b.Bottom && b.Top < a.Bottom + LoopClearance;

    private static LaneRect Leg(LanePoint a, LanePoint b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    private static bool IsBeside(LaneFace side) => side is LaneFace.Left or LaneFace.Right;

    /// <summary>
    /// <c>routeSelfLoops</c>: each loop goes on the first side of its box where it meets nothing, outside the loops there
    /// already. The lane grows where it must, and the groups between.
    /// </summary>
    private void RouteLoops(ReadOnlySpan<LaneFace> sides) {
        _loops.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            int node = _edges[e].From, label = _edges[e].Label;
            if (node != _edges[e].To)
                continue;
            _nested.Clear();
            int lane = -1;
            if (!IsLane(node)) {
                for (int group = _nodes[node].Parent; group >= 0; group = _nodes[group].Parent) {
                    if (IsLane(group)) {
                        lane = group;
                        break;
                    }
                    _nested.Add(group);
                }
            }

            LoopAt at = new(e, node, label, lane, _nested.Count);
            LoopPlace place = ChooseSide(at, sides);
            Loop loop = LoopOn(at, place);
            Widening widening = WideningFor(at, place.Side, loop.Outer);
            if (widening.Grow > 0) {
                Widen(lane, widening.X, widening.AtStart, widening.Grow);
                loop = LoopOn(at, place);
            }
            _routes[e].Clear();
            _routes[e].Append([loop.A, loop.B, loop.C, loop.D]);
            if (label >= 0)
                (_nodes[label].X, _nodes[label].Y) = (loop.Middle.X, loop.Middle.Y);
            _loops[(node, place.Side)] = (loop.Reach, place.Level + 1);
            LaneRect box = loop.Bounds;
            foreach (int group in _nested) {
                GrowRound(group, box);
                box = _nodes[group].Rect;
            }
        }
    }

    /// <summary>How far a loop's track stands off its box, and how far it reaches with its label.</summary>
    internal static (double Track, double Reach) LoopReach(double? label, double outward) {
        double track = LoopRoom + outward;
        if (label is not { } size)
            return (track, track);
        track = Math.Max(track, LabelRoom + outward + (size / 2));
        return (track, track + (size / 2));
    }

    private Loop LoopOn(in LoopAt at, LoopPlace place) {
        LaneRect box = _nodes[at.Node].Rect;
        bool beside = IsBeside(place.Side), hasLabel = at.Label >= 0;
        double edge = Side(box, place.Side), low = beside ? box.Top : box.Left, high = beside ? box.Bottom : box.Right, middle = (low + high) / 2;
        double width = hasLabel ? _nodes[at.Label].Width : 0, height = hasLabel ? _nodes[at.Label].Height : 0;
        int sign = place.Side is LaneFace.Right or LaneFace.Bottom ? 1 : -1;
        (double track, double reach) = LoopReach(hasLabel ? beside ? width : height : null, place.Out);
        double far = edge + (sign * track);
        // The legs stand round the label, wider for each loop inside, and end on the side.
        double apart = hasLabel ? ((beside ? height : width) / 2) + 5 : (high - low) / 4;
        apart = Math.Min(apart + (place.Level * 6), Math.Max(0, ((high - low) / 2) - 4));
        double a = middle - apart, b = middle + apart;
        Loop loop = new() { A = On(a, edge), B = On(a, far), C = On(b, far), D = On(b, edge), Middle = On(middle, far), Outer = edge + (sign * reach), Reach = reach };
        if (hasLabel)
            loop.Label = LaneRect.Around(loop.Middle.X, loop.Middle.Y, width, height);
        return loop;

        LanePoint On(double along, double outward) {
            return beside ? new(outward, along) : new(along, outward);
        }
    }

    private static double Side(in LaneRect box, LaneFace side) => side switch { LaneFace.Left => box.Left, LaneFace.Right => box.Right, LaneFace.Top => box.Top, _ => box.Bottom };

    private Widening WideningFor(in LoopAt at, LaneFace side, double outer) {
        bool x = !_sideways;
        if (IsBeside(side) != x || at.Lane < 0 || !_nodes[at.Lane].HasSize)
            return new(x, false, 0, double.PositiveInfinity);
        (double low, double high) = Reach(_nodes[at.Lane], x);
        double margin = (at.Depth + 1) * Margin;
        return side is LaneFace.Left or LaneFace.Top
            ? new(x, true, Math.Max(0, low + margin - outer), low + 0.5)
            : new(x, false, Math.Max(0, outer - (high - margin)), high - 0.5);
    }

    private static Loop MovedBy(Loop loop, Widening widening) {
        if (widening.LoopBy is var by && by == 0)
            return loop;
        bool x = widening.X;
        (loop.A, loop.B, loop.C, loop.D) = (Moved(loop.A, x, by), Moved(loop.B, x, by), Moved(loop.C, x, by), Moved(loop.D, x, by));
        if (loop.Label is { } label)
            loop.Label = Moved(label, x, by);
        return loop;
    }

    private static LaneRect Moved(in LaneRect box, bool x, double by) =>
        x ? box with { Left = box.Left + by, Right = box.Right + by } : box with { Top = box.Top + by, Bottom = box.Bottom + by };

    /// <summary>Whether a loop, or its label at least, meets no other box and no route, once its lane has grown.</summary>
    private bool IsClear(in LoopAt at, Loop loop, Widening widening, bool labelOnly) {
        loop = MovedBy(loop, widening);
        LaneWork.Spend(_nodeCount);
        for (int i = 0; i < _nodeCount; i++) {
            ref readonly LaneNode node = ref _nodes[i];
            if (i == at.Node || i == at.Label || node.Group)
                continue;
            double by = widening.Grow > 0 && (widening.X ? node.X : node.Y) >= widening.Cut ? widening.Grow : 0;
            if (loop.Meets(by == 0 ? node.Rect : Moved(node.Rect, widening.X, by)))
                return false;
        }
        if (labelOnly && loop.Label is null)
            return true;
        for (int e = 0; e < _edgeCount; e++) {
            if (e == at.Edge)
                continue;
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            LaneWork.Spend(1 + route.Length);
            for (int i = 1; i < route.Length; i++) {
                LaneRect leg = Leg(widening.Move(route[i - 1]), widening.Move(route[i]));
                if (labelOnly ? Near(loop.Label!.Value, leg) : loop.Meets(leg))
                    return false;
            }
        }
        return true;
    }

    /// <summary>How much further out a loop's label must stand to pass the routes it meets.</summary>
    private double PastRoutes(in LoopAt at, LaneFace side, Loop loop, Widening widening) {
        if (MovedBy(loop, widening).Label is not { } label)
            return 0;
        double most = 0;
        for (int e = 0; e < _edgeCount; e++) {
            if (e == at.Edge)
                continue;
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            LaneWork.Spend(1 + route.Length);
            for (int i = 1; i < route.Length; i++) {
                LaneRect leg = Leg(widening.Move(route[i - 1]), widening.Move(route[i]));
                if (Near(label, leg)) {
                    most = Math.Max(most, side switch {
                        LaneFace.Right => leg.Right + LoopClearance - label.Left,
                        LaneFace.Left => label.Right - (leg.Left - LoopClearance),
                        LaneFace.Bottom => leg.Bottom + LoopClearance - label.Top,
                        _ => label.Bottom - (leg.Top - LoopClearance),
                    });
                }
            }
        }
        return most;
    }

    private LoopPlace Stacked(int node, LaneFace side) => _loops.TryGetValue((node, side), out (double Reach, int Count) last) ? new(side, last.Reach + 12, last.Count) : new(side, 0, 0);

    /// <summary>
    /// The first side no other edge ends on where the loop is clear, sides without loops first; else where its label is, moved
    /// out past the routes; else any clear side; else the first.
    /// </summary>
    private LoopPlace ChooseSide(in LoopAt at, ReadOnlySpan<LaneFace> sides) {
        Span<bool> used = stackalloc bool[4], looped = stackalloc bool[4];
        LaneRect box = _nodes[at.Node].Rect;
        for (int e = 0; e < _edgeCount; e++) {
            if (e == at.Edge || _routes[e].Count == 0)
                continue;
            Span<bool> into = _edges[e].From == _edges[e].To ? looped : used;
            if (_edges[e].From == at.Node && SideAt(box, _routes[e][0]) is { } leaves)
                into[(int)leaves] = true;
            if (_edges[e].To == at.Node && SideAt(box, _routes[e][^1]) is { } arrives)
                into[(int)arrives] = true;
        }
        LaneWork.Spend(_edgeCount);
        foreach (bool again in (ReadOnlySpan<bool>)[false, true]) {
            foreach (LaneFace side in sides) {
                if (!used[(int)side] && looped[(int)side] == again && IsClearOn(at, again ? Stacked(at.Node, side) : new(side, 0, 0)))
                    return again ? Stacked(at.Node, side) : new(side, 0, 0);
            }
        }

        LaneFace? free = null;
        foreach (LaneFace side in sides) {
            if (used[(int)side])
                continue;
            free ??= side;
            LoopPlace place = Stacked(at.Node, side);
            Loop loop = LoopOn(at, place);
            if (PastRoutes(at, side, loop, WideningFor(at, side, loop.Outer)) is var past && past > 0) {
                place = place with { Out = place.Out + past };
                loop = LoopOn(at, place);
            }
            if (IsClear(at, loop, WideningFor(at, side, loop.Outer), true))
                return place;
        }
        if (free is { } first)
            return Stacked(at.Node, first);
        foreach (LaneFace side in sides) {
            if (IsClearOn(at, Stacked(at.Node, side)))
                return Stacked(at.Node, side);
        }

        return Stacked(at.Node, sides[0]);
    }

    private bool IsClearOn(in LoopAt at, LoopPlace place) {
        Loop loop = LoopOn(at, place);
        return IsClear(at, loop, WideningFor(at, place.Side, loop.Outer), false);
    }

    private static LaneFace? SideAt(in LaneRect box, LanePoint point) =>
        Math.Abs(point.X - box.Left) <= 1 ? LaneFace.Left : Math.Abs(point.X - box.Right) <= 1 ? LaneFace.Right
        : Math.Abs(point.Y - box.Top) <= 1 ? LaneFace.Top : Math.Abs(point.Y - box.Bottom) <= 1 ? LaneFace.Bottom : null;
}
