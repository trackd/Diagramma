using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Layered;

internal sealed partial class LayeredGraph {
    /// <summary>What a line made straight keeps from a box, and from a line or label beside it.</summary>
    private const float StraightBoxClear = 12, StraightLineClear = 8;
    /// <summary>Every edge is held against every other: a larger graph keeps its bends.</summary>
    private const int MaxStraightened = 500;

    /// <summary>
    /// Runs an edge straight where its two ends can meet on one free line. Every cluster's inside is laid out before what is
    /// round it, so a line into a cluster bends to the place its port was given, even where the box inside has room straight
    /// ahead. Mermaid 13.0.0 leaves those two bends. Each stepped route that turns aside once takes the line of one of its
    /// ends where the other end's side has room there, its ends in the same order and <see cref="PortPitch"/> apart, no
    /// box, label or line beside it is nearer than it may be, and it crosses no more than before.
    /// </summary>
    private void MeetStraight() {
        if (_edges.Count > MaxStraightened)
            return;
        // One edge out of the way can make room for the next.
        for (int pass = 0, moved = 1; moved > 0 && pass < 3; pass++) {
            moved = 0;
            for (int e = 0; e < _edges.Count; e++) {
                if (OneJog(e, out bool vertical, out float tail, out float head)
                    && ((FitsStraight(e, vertical, tail, atHead: true) && TakeLine(e, vertical, tail))
                        || (FitsStraight(e, vertical, head, atHead: false) && TakeLine(e, vertical, head)))) {
                    moved++;
                }
            }
        }
    }

    private bool FitsStraight(int e, bool vertical, float line, bool atHead) {
        ReadOnlySpan<Vector2> route = Route(e);
        float first = Along(route[0], vertical), last = Along(route[^1], vertical);
        return Fits(e, vertical, line, atHead, MathF.Min(first, last), MathF.Max(first, last), [At(line, first, vertical), At(line, last, vertical)], whole: true);
    }

    /// <summary>
    /// Three lines in one gap can each need to go over the next, so that one ends on the line another starts by, and each runs past
    /// the other's turn: no order of the tracks keeps them all apart. The last leg of either then slides a track's width along its
    /// box, where it <see cref="Fits"/>.
    /// </summary>
    private void PartEnds() {
        if (_edges.Count > MaxStraightened)
            return;
        for (int e = 0; e < _edges.Count; e++) {
            ref readonly Edge edge = ref EdgeAt(e);
            if (edge.IsLoop || edge.Skipped || edge.Own || edge.TailEnd != default || edge.HeadEnd != default)
                continue;
            for (int end = 0; end < 2; end++) {
                bool atHead = end == 1;
                ReadOnlySpan<Vector2> route = Route(e);
                if (route.Length < 3)
                    break;
                // The leg: the points on one line from the box on.
                Vector2 box = atHead ? route[^1] : route[0], next = atHead ? route[^2] : route[1];
                bool vertical = MathF.Abs(next.Y - box.Y) > MathF.Abs(next.X - box.X);
                float line = Across(box, vertical);
                int count = 1;
                while (count < route.Length && MathF.Abs(Across(atHead ? route[^(count + 1)] : route[count], vertical) - line) < 0.01f)
                    count++;
                if (count < 2 || count == route.Length)
                    continue;
                float start = Along(box, vertical), stop = Along(atHead ? route[^count] : route[count - 1], vertical);
                (float low, float high) = start < stop ? (start, stop) : (stop, start);
                if ((edge.HasLabel && Along(edge.Label, vertical) > low && Along(edge.Label, vertical) < high) || !LiesOnAnother(e, atHead ? edge.To : edge.From, vertical, line, low, high))
                    continue;
                if (!Slide(OrthogonalRoutes.TrackPitch))
                    Slide(-OrthogonalRoutes.TrackPitch);

                bool Slide(float by) {
                    List<Vector2> slid = Scratch.Slid;
                    slid.Clear();
                    slid.AddRange(Route(e));
                    for (int i = 0; i < count; i++) {
                        ref Vector2 point = ref CollectionsMarshal.AsSpan(slid)[atHead ? slid.Count - 1 - i : i];
                        point = At(line + by, Along(point, vertical), vertical);
                    }
                    // A pixel more, so that a run on the track it turns from counts as beside it.
                    if (!Fits(e, vertical, line + by, atHead, low - 1, high + 1, CollectionsMarshal.AsSpan(slid)))
                        return false;
                    CollectionsMarshal.AsSpan(slid).CopyTo(CollectionsMarshal.AsSpan(_routes)[_edges[e].RouteStart..]);
                    return true;
                }
            }
        }
    }

    /// <summary>Whether a leg runs on a line that has nothing to do with its box.</summary>
    private bool LiesOnAnother(int e, int box, bool vertical, float line, float low, float high) {
        ReadOnlySpan<Vector2> points = CollectionsMarshal.AsSpan(_routes);
        ReadOnlySpan<Edge> edges = CollectionsMarshal.AsSpan(_edges);
        for (int o = 0; o < edges.Length; o++) {
            ref readonly Edge other = ref edges[o];
            if (o == e || other.From == box || other.To == box)
                continue;
            ReadOnlySpan<Vector2> route = points.Slice(other.RouteStart, other.RouteCount);
            for (int k = 1; k < route.Length; k++) {
                Vector2 a = route[k - 1], b = route[k];
                if (MathF.Abs(Across(a, vertical) - line) >= 1 || MathF.Abs(Across(b, vertical) - line) >= 1)
                    continue;
                float from = MathF.Min(Along(a, vertical), Along(b, vertical)), to = MathF.Max(Along(a, vertical), Along(b, vertical));
                if (!other.Own) {
                    // A route goes on inside its boxes, which a cluster shows its own content in: that part is not drawn.
                    LeaveOut(_items[other.From]);
                    LeaveOut(_items[other.To]);
                }
                if (MathF.Min(high, to) - MathF.Max(low, from) > 1)
                    return true;

                void LeaveOut(in Item item) {
                    float middle = Along(item.Center, vertical), half = (vertical ? item.Height : item.Width) / 2;
                    if (from > middle - half - 1 && from < middle + half)
                        from = middle + half;
                    if (to > middle - half && to < middle + half + 1)
                        to = middle - half;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Lines between a cluster and one member of it, or into that member, stand closer together than their labels are wide. Each such label is on its own
    /// line and moves along its row, away from the line beside it, as far as its own line still goes through it.
    /// </summary>
    private void ClearOwnLabels() {
        if (_edges.Count > MaxStraightened)
            return;
        foreach (int e in _own) {
            ref Edge edge = ref EdgeAt(e);
            if (!edge.HasLabel || edge.Skipped || _levels[_levelOf[edge.Common]].Direction is not (FlowDirection.Down or FlowDirection.Up))
                continue;
            float line = edge.Label.X, half = edge.LabelWidth / 2, top = edge.Label.Y - (edge.LabelHeight / 2), bottom = edge.Label.Y + (edge.LabelHeight / 2);
            float left = float.NegativeInfinity, right = float.PositiveInfinity;
            for (int o = 0; o < _edges.Count; o++) {
                if (o == e || _edges[o].Skipped)
                    continue;
                ReadOnlySpan<Vector2> route = Route(o);
                for (int k = 1; k < route.Length; k++) {
                    Vector2 a = route[k - 1], b = route[k];
                    if (MathF.Abs(a.X - b.X) >= 1 || MathF.Max(a.Y, b.Y) <= top || MathF.Min(a.Y, b.Y) >= bottom)
                        continue;
                    if (a.X < line)
                        left = MathF.Max(left, a.X);
                    else if (a.X > line)
                        right = MathF.Min(right, a.X);
                }
            }
            ref readonly Item group = ref At(edge.Common);
            left = MathF.Max(left, group.Left) + OwnLabelGap + half;
            right = MathF.Min(right, group.Right) - OwnLabelGap - half;
            // Between two lines too close for it a label stays where it is.
            (left, right) = (MathF.Max(left, line - half + OwnLabelGap), MathF.Min(right, line + half - OwnLabelGap));
            if (left <= right)
                edge.Label.X = Math.Clamp(line, left, right);
        }
    }

    private static float Across(Vector2 point, bool vertical) => vertical ? point.X : point.Y;
    private static float Along(Vector2 point, bool vertical) => vertical ? point.Y : point.X;
    private static Vector2 At(float across, float along, bool vertical) => vertical ? new(across, along) : new(along, across);

    /// <summary>Whether a route runs along one axis but for one run across it; gives where it is before that run and after.</summary>
    private bool OneJog(int e, out bool vertical, out float tail, out float head) {
        ref readonly Edge edge = ref CollectionsMarshal.AsSpan(_edges)[e];
        ReadOnlySpan<Vector2> route = Route(e);
        vertical = false;
        tail = head = 0;
        // End labels are placed for the line they stand beside.
        if (route.Length < 4 || edge.IsLoop || edge.Skipped || edge.Own || edge.TailEnd != default || edge.HeadEnd != default)
            return false;
        Vector2 first = route[1] - route[0];
        vertical = MathF.Abs(first.Y) > MathF.Abs(first.X);
        tail = Across(route[0], vertical);
        head = Across(route[^1], vertical);
        int turns = 0;
        float way = MathF.Sign(Along(route[^1], vertical) - Along(route[0], vertical));
        for (int i = 1; i < route.Length; i++) {
            float across = Across(route[i], vertical) - Across(route[i - 1], vertical), along = Along(route[i], vertical) - Along(route[i - 1], vertical);
            if (MathF.Abs(across) > 0.01f) {
                if (MathF.Abs(along) > 0.01f || ++turns > 1)
                    return false;
            }
            else if (along * way < 0) {
                return false;
            }
        }
        return turns == 1 && MathF.Abs(tail - head) > 0.01f;
    }

    /// <summary>
    /// Whether an edge can run at <paramref name="line"/> from <paramref name="low"/> to <paramref name="high"/>, one end sliding there along
    /// its side, its whole route then <paramref name="then"/>, which is one line where <paramref name="whole"/>.
    /// </summary>
    private bool Fits(int e, bool vertical, float line, bool atHead, float low, float high, ReadOnlySpan<Vector2> then, bool whole = false) {
        ReadOnlySpan<Edge> edges = CollectionsMarshal.AsSpan(_edges);
        ReadOnlySpan<Item> items = _items.Change();
        ref readonly Edge edge = ref edges[e];
        ReadOnlySpan<Vector2> route = Route(e);
        if ((atHead ? edge.HeadAt : edge.TailAt) is not null)
            return false;
        int box = atHead ? edge.To : edge.From;
        Vector2 end = atHead ? route[^1] : route[0];
        float middle = Across(items[box].Center, vertical), now = Across(end, vertical);
        float room = Span(box, vertical);
        if (vertical)
            room = MathF.Max(room, items[box].Straight);
        if (MathF.Abs(line - middle) > (room / 2) + 0.01f)
            return false;
        int side = Side(end, atHead ? route[^2] : route[1]);
        Vector2 label = edge.HasLabel ? new Vector2(edge.LabelWidth, edge.LabelHeight) / 2 : default;
        float labelAt = Along(edge.Label, vertical), labelHalf = Along(label, vertical), labelWide = Across(label, vertical);
        if (edge.HasLabel) {
            // A label stays inside the frame it is in, or the drawing.
            Insets inset = edge.Common < 0 ? new(_spacing.Margin, _spacing.Margin, _spacing.Margin, _spacing.Margin) : items[edge.Common].Insets;
            Vector2 min = edge.Common < 0 ? default : new(items[edge.Common].Left, items[edge.Common].Top);
            Vector2 max = edge.Common < 0 ? new(Width, Height) : new(items[edge.Common].Right, items[edge.Common].Bottom);
            if (line - labelWide < Across(min + new Vector2(inset.Left, inset.Top), vertical) || line + labelWide > Across(max - new Vector2(inset.Right, inset.Bottom), vertical))
                return false;
        }
        for (int i = 0; i < items.Length; i++) {
            ref readonly Item item = ref items[i];
            if (item.Kind == ItemKind.Port || i == edge.From || i == edge.To || (item.Kind == ItemKind.Cluster && (Contains(i, edge.From) || Contains(i, edge.To))))
                continue;
            float reach = Across(new(item.Width, item.Height), vertical) / 2, off = MathF.Abs(Across(item.Center, vertical) - line);
            float start = Along(item.Center, vertical) - (Along(new(item.Width, item.Height), vertical) / 2), stop = Along(item.Center, vertical) + (Along(new(item.Width, item.Height), vertical) / 2);
            if ((start < high && stop > low && off < reach + StraightBoxClear)
                || (edge.HasLabel && start < labelAt + labelHalf && stop > labelAt - labelHalf && off < reach + labelWide + StraightBoxClear)) {
                return false;
            }
        }
        int before = 0, after = 0;
        for (int o = 0; o < edges.Length; o++) {
            ref readonly Edge other = ref edges[o];
            if (o == e || other.RouteCount < 2)
                continue;
            if (other.HasLabel) {
                Vector2 half = new Vector2(other.LabelWidth, other.LabelHeight) / 2;
                float at = Along(other.Label, vertical), tall = Along(half, vertical), off = MathF.Abs(Across(other.Label, vertical) - line), wide = Across(half, vertical);
                if ((at - tall < high && at + tall > low && off < wide + StraightLineClear)
                    || (edge.HasLabel && MathF.Abs(at - labelAt) < tall + labelHalf && off < wide + labelWide + StraightLineClear)) {
                    return false;
                }
            }
            ReadOnlySpan<Vector2> beside = Route(o);
            if (!other.IsLoop && ((other.From == box && Passes(beside[0], beside[1])) || (other.To == box && Passes(beside[^1], beside[^2]))))
                return false;
            for (int k = 1; k < beside.Length; k++) {
                Vector2 a = beside[k - 1], b = beside[k];
                float from = MathF.Min(Along(a, vertical), Along(b, vertical)), to = MathF.Max(Along(a, vertical), Along(b, vertical));
                float near = MathF.Min(Across(a, vertical), Across(b, vertical)), far = MathF.Max(Across(a, vertical), Across(b, vertical));
                before += CrossesRoute(route, a, b);
                after += CrossesRoute(then, a, b);
                if (to <= low || from >= high)
                    continue;
                // A run along the line, or one that ends beside it, may not be near; one that runs across it is a crossing.
                if (far - near < 0.01f ? MathF.Abs(near - line) < StraightLineClear
                    : near - StraightLineClear < line && far + StraightLineClear > line && !(near < line - StraightLineClear && far > line + StraightLineClear)) {
                    return false;
                }

                if (edge.HasLabel && from < labelAt + labelHalf && to > labelAt - labelHalf && near < line + labelWide + StraightLineClear && far > line - labelWide - StraightLineClear)
                    return false;
            }

            // Another end on this side of the box may not be passed, nor come nearer than ends stand apart.
            bool Passes(Vector2 point, Vector2 next) {
                if (Side(point, next) != side)
                    return false;
                float at = Across(point, vertical);
                return MathF.Abs(at - line) < PortPitch - 0.01f || (at < now) != (at < line);
            }
        }
        return after <= before;

        // The side an end is on. A route starts in the middle of its box, or on its border: which side it leaves by shows in where it goes.
        // For a whole line the ends in the middle count as one side: told apart, some 240 bends more go from 400 generated graphs, and
        // 41 of the 205 that stand exactly as in Mermaid 13.0.0 no longer do.
        int Side(Vector2 point, Vector2 next) {
            return MathF.Sign(whole ? Along(point, vertical) - Along(_items[box].Center, vertical) : Along(next, vertical) - Along(point, vertical));
        }
    }

    /// <summary>How many runs of a right-angled route one other run crosses.</summary>
    private static int CrossesRoute(ReadOnlySpan<Vector2> route, Vector2 a, Vector2 b) {
        int crossings = 0;
        Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
        for (int i = 1; i < route.Length; i++) {
            Vector2 low = Vector2.Min(route[i - 1], route[i]), high = Vector2.Max(route[i - 1], route[i]);
            bool across = max.X - min.X > max.Y - min.Y, runsAcross = high.X - low.X > high.Y - low.Y;
            if (across != runsAcross && (across ? low.X > min.X && low.X < max.X && min.Y > low.Y && min.Y < high.Y : min.X > low.X && min.X < high.X && low.Y > min.Y && low.Y < max.Y))
                crossings++;
        }
        return crossings;
    }

    /// <summary>
    /// Whether routes keep the points they run straight through, one at each rank they pass: a wide turn reaches no farther than
    /// that. Any other line looks the same.
    /// </summary>
    internal bool KeepsWay { get; set; }

    /// <summary>Leaves out the points a route runs straight through.</summary>
    private void DropStraightPoints() {
        Span<Vector2> points = CollectionsMarshal.AsSpan(_routes);
        for (int e = 0; e < _edges.Count; e++) {
            ref Edge edge = ref EdgeAt(e);
            Span<Vector2> route = points.Slice(edge.RouteStart, edge.RouteCount);
            int kept = Math.Min(route.Length, 1);
            for (int i = 1; i < route.Length; i++) {
                if (i + 1 < route.Length && Between(route[kept - 1], route[i], route[i + 1]))
                    continue;
                route[kept++] = route[i];
            }
            edge.Passes = route.Length > 4 && kept <= 4;
            edge.RouteCount = kept;
        }

        // On one line, and on the way: a route that turns back keeps its turn.
        static bool Between(Vector2 a, Vector2 b, Vector2 c) {
            return (MathF.Abs(a.X - b.X) < 0.01f && MathF.Abs(b.X - c.X) < 0.01f && (b.Y - a.Y) * (c.Y - b.Y) >= 0)
            || (MathF.Abs(a.Y - b.Y) < 0.01f && MathF.Abs(b.Y - c.Y) < 0.01f && (b.X - a.X) * (c.X - b.X) >= 0);
        }
    }

    private bool TakeLine(int e, bool vertical, float line) {
        ref Edge edge = ref EdgeAt(e);
        Span<Vector2> route = CollectionsMarshal.AsSpan(_routes).Slice(edge.RouteStart, edge.RouteCount);
        Vector2 first = route[0], last = route[^1];
        route[0] = vertical ? new(line, first.Y) : new(first.X, line);
        route[1] = vertical ? new(line, last.Y) : new(last.X, line);
        edge.RouteCount = 2;
        if (edge.HasLabel)
            edge.Label = vertical ? edge.Label with { X = line } : edge.Label with { Y = line };
        return true;
    }
}
