using System.Numerics;

namespace Diagramma.Layout.Pixels.Compass;

internal static partial class CompassRoutes {
    /// <summary>The room a run slid off a box or another line takes first: half the gap between cells (metrics.ts <c>gap</c>).</summary>
    private const float Room = 30;

    /// <summary>
    /// An edge's route kept off what is drawn so far (core layout/compass/compass.ts <c>routePoints</c>). A route of two or more bends
    /// has each run that would cross a box moved off it; then one that still crosses a box, or runs along an edge routed before it, is
    /// moved apart when that clears both, and its ends move along their sides to take the first jog where it lands on the side.
    /// Over or under another line with a caption it keeps room for its own <paramref name="caption"/>'s height, where Mermaid leaves a stub.
    /// </summary>
    internal static int RouteApart(Space space, int from, int to, in Port s, in Port e, in Port sFace, in Port eFace, float caption, Span<Vector2> route) {
        WorkWatch.Check();
        int count = Route(in s, in e, route);
        var onBox = new Blocker(space, from, to, s.At, e.At, false, Stub);
        if (count >= 4)
            count = Cleared(route, count, in onBox, true, out _);
        var either = new Blocker(space, from, to, s.At, e.At, true, caption > 0 ? MathF.Max(Stub, caption + 8) : Stub);
        if (either.Clear(route[..count]))
            return count;
        Buffer16<Vector2> buffer = default;
        Span<Vector2> apart = buffer;
        route[..count].CopyTo(apart);
        int kept = Cleared(apart, count, in either, false, out bool moved);
        if (!moved || space.Spent)
            return count == 2 && Offset(route[..2], in sFace, in eFace, in either) ? 2 : count;
        kept = Folded(apart, kept, in s, in e, in sFace, in eFace, in either);
        // A straight route is only ever offset, so that it stays straight.
        if (count == 2 && kept != 2) {
            Offset(route[..2], in sFace, in eFace, in either);
            return count;
        }
        apart[..kept].CopyTo(route);
        return kept;
    }

    /// <summary>
    /// The route detoured past what blocks it and its corners joined again (route.ts <c>cleared</c>). A <paramref name="partial"/>
    /// detour may leave a run blocked; any other is taken only when it leaves none.
    /// </summary>
    private static int Cleared(Span<Vector2> route, int count, in Blocker blocker, bool partial, out bool moved) {
        moved = false;
        if (blocker.Clear(route[..count]))
            return count;
        Buffer16<Vector2> buffer = default, joined = default;
        Span<Vector2> p = buffer;
        int length = Elbows(route[..count], p);
        for (int k = 1; k <= length - 3; k++) {
            if (blocker.Hit(p[k], p[k + 1], out Box box) && Slid(p[..length], k, in box, in blocker, partial ? Passes.WithNeighbours : Passes.Both))
                moved = true;
        }

        if (!moved)
            return count;
        length = Points(joined, p[..length]);
        if (!partial && !blocker.Clear(((ReadOnlySpan<Vector2>)joined)[..length])) {
            moved = false;
            return count;
        }
        ((ReadOnlySpan<Vector2>)joined)[..length].CopyTo(route);
        return length;
    }

    /// <summary>
    /// The route with an elbow a stub out of each port whose run is longer than that, its point twice, so that the rest of an end run
    /// can slide as an inner run does while the stub stays on the port (route.ts <c>elbows</c>): ten points at the most, of six.
    /// </summary>
    private static int Elbows(ReadOnlySpan<Vector2> route, Span<Vector2> p) {
        // A straight route's near end run is what the far elbow leaves of it.
        Vector2? last = Elbow(route[^1], route[^2]), first = Elbow(route[0], route.Length == 2 ? last ?? route[1] : route[1]);
        int count = 0;
        p[count++] = route[0];
        if (first is { } near)
            p[count++] = p[count++] = near;
        for (int i = 1; i < route.Length - 1; i++)
            p[count++] = route[i];
        if (last is { } far)
            p[count++] = p[count++] = far;
        p[count++] = route[^1];
        return count;

        static Vector2? Elbow(Vector2 port, Vector2 next) {
            Vector2 run = next - port;
            float length = MathF.Abs(run.X) + MathF.Abs(run.Y);
            return length <= Stub ? null : port + (new Vector2(Sign(run.X), Sign(run.Y)) * Stub);
        }

        static float Sign(float value) {
            return MathF.Abs(value) < 0.01f ? 0 : MathF.Sign(value);
        }
    }

    /// <summary>Which passes over the slides a run gets: on its own, with its neighbours slid off a box in turn, or the one and then the other.</summary>
    [Flags]
    private enum Passes : byte { Alone = 0b1, WithNeighbours = 0b10, Both = 0b11 }

    /// <summary>
    /// Slides run <paramref name="k"/> off the box: past its far or near side, by half a gap or by a stub, the nearest that keeps it
    /// and the runs beside it clear (route.ts <c>slid</c>). False when none does, and the route as it was.
    /// </summary>
    private static bool Slid(Span<Vector2> p, int k, in Box box, in Blocker blocker, Passes passes) {
        WorkWatch.Check();
        bool flat = Flat(p[k], p[k + 1]);
        float at = flat ? p[k].Y : p[k].X;
        Buffer4<float> places = default, shifts = default;
        // In the order of the source, so that the first of two as near is the same one.
        for (int i = 0; i < 4; i++) {
            float shift = i switch { 0 => Room, 1 => -Room, 2 => Stub, _ => -Stub };
            float far = MathF.Abs(box.Past(shift, flat) - at);
            int place = i;
            for (; place > 0 && places[place - 1] > far; place--)
                (places[place], shifts[place]) = (places[place - 1], shifts[place - 1]);
            (places[place], shifts[place]) = (far, shift);
        }
        Buffer16<Vector2> buffer = default;
        Span<Vector2> q = ((Span<Vector2>)buffer)[..p.Length];
        for (Passes pass = Passes.Alone; pass <= Passes.WithNeighbours; pass = (Passes)((byte)pass << 1)) {
            if ((passes & pass) == 0)
                continue;
            for (int i = 0; i < 4; i++) {
                if (Slide(p, q, k, in box, in blocker, shifts[i], flat, pass == Passes.WithNeighbours)) {
                    q.CopyTo(p);
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Slides run <paramref name="k"/> past the box, and on past each it then lands on, until it lands on none; false when that turns
    /// a run beside it around, or leaves any of the three blocked (route.ts <c>slideRun</c>, <c>slidNeighbours</c>).
    /// </summary>
    private static bool Slide(ReadOnlySpan<Vector2> p, Span<Vector2> q, int k, in Box first, in Blocker blocker, float shift, bool flat, bool neighbours) {
        p.CopyTo(q);
        Box box = first;
        do {
            float to = box.Past(shift, flat);
            if (blocker.Space.Spent || to == (flat ? q[k].Y : q[k].X))
                return false;
            q[k] = flat ? new(q[k].X, to) : new(to, q[k].Y);
            q[k + 1] = flat ? new(q[k + 1].X, to) : new(to, q[k + 1].Y);
        } while (blocker.Hit(q[k], q[k + 1], out box));
        if (!Kept(p, q, k - 1) || !Kept(p, q, k + 1))
            return false;
        if (neighbours) {
            for (int j = k - 1; j <= k + 1; j += 2) {
                if (j > 0 && j < q.Length - 2 && blocker.Hit(q[j], q[j + 1], out box))
                    Slid(q, j, in box, in blocker, Passes.Alone);
            }
        }
        return blocker.Clear(q.Slice(k - 1, 4));

        static bool Kept(ReadOnlySpan<Vector2> p, ReadOnlySpan<Vector2> q, int j) {
            return Going(p[j], p[j + 1]) is var way && (way == 0 || Going(q[j], q[j + 1]) == way);
        }

        static int Going(Vector2 a, Vector2 b) {
            return MathF.Sign(b.X - a.X + b.Y - a.Y);
        }
    }

    /// <summary>
    /// The route with each end moved along its side to take the first jog where that lands on the side, so that the route leaves
    /// straight from there (compass.ts <c>folded</c>); as it was when that is not clear, and for ends on like sides.
    /// </summary>
    private static int Folded(Span<Vector2> route, int count, in Port s, in Port e, in Port sFace, in Port eFace, in Blocker blocker) {
        if (s.Way == e.Way || count < 3)
            return count;
        Buffer16<Vector2> buffer = default, joined = default;
        Span<Vector2> q = ((Span<Vector2>)buffer)[..count];
        route[..count].CopyTo(q);
        FoldJog(q, in sFace);
        q.Reverse();
        FoldJog(q, in eFace);
        q.Reverse();
        int length = Points(joined, q);
        ReadOnlySpan<Vector2> folded = ((ReadOnlySpan<Vector2>)joined)[..length];
        if (!blocker.Clear(folded))
            return count;
        folded.CopyTo(route);
        return length;
    }

    /// <summary>
    /// Moves a straight route aside along both its sides, past the first thing it lies on, where both faces reach that far. A detour
    /// folded at both ends comes to the same, but has no room to turn between a service and the title over it.
    /// </summary>
    private static bool Offset(Span<Vector2> route, in Port s, in Port e, in Blocker blocker) {
        if (!blocker.Hit(route[0], route[1], out Box box))
            return false;
        bool flat = s.Way.X != 0;
        float at = flat ? route[0].Y : route[0].X, best = float.PositiveInfinity;
        float low = flat ? MathF.Max(s.Min.Y, e.Min.Y) : MathF.Max(s.Min.X, e.Min.X), high = flat ? MathF.Min(s.Max.Y, e.Max.Y) : MathF.Min(s.Max.X, e.Max.X);
        for (int i = 0; i < 4; i++) {
            float to = box.Past(i switch { 0 => Room, 1 => -Room, 2 => Stub, _ => -Stub }, flat);
            if (to > low && to < high && MathF.Abs(to - at) < MathF.Abs(best - at)
                && !blocker.Hit(flat ? new(route[0].X, to) : new(to, route[0].Y), flat ? new(route[1].X, to) : new(to, route[1].Y), out _)) {
                best = to;
            }
        }
        if (!float.IsFinite(best))
            return false;
        foreach (ref Vector2 end in route)
            end = flat ? new(end.X, best) : new(best, end.Y);
        return true;
    }

    /// <summary>Folds the jog next to the port, the first point, into it where the jog lands strictly inside its face (route.ts <c>foldJog</c>).</summary>
    private static void FoldJog(Span<Vector2> p, in Port face) {
        if (p.Length < 3)
            return;
        bool side = face.Way.X != 0;
        float to = side ? p[2].Y : p[2].X;
        bool stubOut = MathF.Abs(side ? p[1].Y - p[0].Y : p[1].X - p[0].X) < 0.01f;
        bool jogAcross = MathF.Abs(side ? p[2].X - p[1].X : p[2].Y - p[1].Y) < 0.01f;
        if (!stubOut || !jogAcross || to <= (side ? face.Min.Y : face.Min.X) || to >= (side ? face.Max.Y : face.Max.X))
            return;
        p[0] = side ? new(p[0].X, to) : new(to, p[0].Y);
        p[1] = side ? new(p[1].X, to) : new(to, p[1].Y);
    }

    private static bool Flat(Vector2 a, Vector2 b) => MathF.Abs(a.Y - b.Y) < 0.01f;

    /// <summary>What a run lies on: a box, or a run of an earlier edge, which has no width or no height.</summary>
    internal readonly record struct Box(Vector2 Min, Vector2 Max, float Near = Stub) {
        /// <summary>The place beside it: past its bottom or right side for a positive <paramref name="shift"/>, past the other for a negative one; a stub as <c>Near</c> has it.</summary>
        internal float Past(float shift, bool flat) {
            float room = MathF.Abs(shift) == Stub ? Near : MathF.Abs(shift);
            return shift > 0 ? (flat ? Max.Y : Max.X) + room : (flat ? Min.Y : Min.X) - room;
        }
    }

    /// <summary>
    /// What blocks a run of one edge (compass.ts <c>blockers</c>): a box other than its ends' own; and, for <paramref name="lines"/>, a
    /// run of an earlier edge along it, unless the two edges share exactly one end as drawn, a bundle from there.
    /// </summary>
    private readonly struct Blocker(Space space, int from, int to, Vector2 start, Vector2 end, bool lines, float near) {
        internal Space Space => space;

        internal bool Clear(ReadOnlySpan<Vector2> route) {
            for (int i = 1; i < route.Length; i++) {
                if (Hit(route[i - 1], route[i], out _))
                    return false;
            }

            return true;
        }

        internal bool Hit(Vector2 a, Vector2 b, out Box box) {
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            if (space.OnBox(min, max, from, to, out box))
                return true;
            if (!lines || !space.OnLine(min, max, start, end, out box))
                return false;
            // Labels one over the other need their height; on upright runs they have the run's length.
            box = box with { Near = MathF.Min(box.Near, near) };
            return true;
        }
    }

    /// <summary>The boxes routes keep off, and the runs of the edges routed so far (route.ts <c>Space</c>).</summary>
    internal sealed class Space {
        private readonly Obstacles _boxes;
        private readonly List<int> _nodes;
        private readonly PixelRouter.SearchWork _work;
        // The runs, each on the list of those on its pixel row or column, in the order they were routed.
        private readonly Dictionary<int, (int First, int Last)> _tracks = [];
        private readonly List<(float Low, float High, float At, int Next, int Line)> _runs = [];
        private readonly List<(Vector2 Start, Vector2 End, bool Caption)> _lines = [];

        /// <summary>The boxes with the node each is of.</summary>
        internal Space(List<(Vector2 Min, Vector2 Max)> boxes, List<int> nodes, PixelRouter.SearchWork work) {
            (_boxes, _nodes, _work) = (new(boxes), nodes, work);
        }

        internal bool Spent => _work.Spent;

        /// <summary>The first box put in that the run overlaps, other than the two nodes' own.</summary>
        internal bool OnBox(Vector2 min, Vector2 max, int from, int to, out Box box) {
            int best = int.MaxValue, looked = 0;
            List<(Vector2 Min, Vector2 Max)> boxes = _boxes.Boxes;
            foreach (int item in _boxes.Over(min, max)) {
                looked++;
                if (item >= best || item >= boxes.Count)
                    continue;
                (Vector2 low, Vector2 high) = boxes[item];
                int node = _nodes[item];
                if (node != from && node != to && low.X < max.X && min.X < high.X && low.Y < max.Y && min.Y < high.Y)
                    best = item;
            }
            _work.Left -= 1 + (looked / 8);
            box = best < boxes.Count ? new(boxes[best].Min, boxes[best].Max) : default;
            return best < boxes.Count;
        }

        /// <summary>
        /// The first run put in that lies along this one for longer than a stub (route.ts <c>alongside</c>), its edge not one that
        /// shares exactly one of the two ends. The box says with an endless <c>Near</c> that a level run's edge has a caption.
        /// </summary>
        internal bool OnLine(Vector2 min, Vector2 max, Vector2 start, Vector2 end, out Box box) {
            box = default;
            bool flat = max.X - min.X > Stub;
            if (!flat && max.Y - min.Y <= Stub)
                return false;
            (float low, float high, float at) = flat ? (min.X, max.X, min.Y) : (min.Y, max.Y, min.X);
            int best = int.MaxValue, looked = 0;
            for (int track = Track(at - 0.5f), last = Track(at + 0.5f); track <= last; track++) {
                if (!_tracks.TryGetValue(Key(track, flat), out (int First, int Last) list))
                    continue;
                for (int i = list.First; i >= 0 && i < best; i = _runs[i].Next) {
                    looked++;
                    (float from, float to, float place, _, int line) = _runs[i];
                    if (MathF.Abs(place - at) >= 0.5f || MathF.Min(high, to) - MathF.Max(low, from) <= Stub)
                        continue;
                    (Vector2 first, Vector2 other, bool caption) = _lines[line];
                    if ((first == start || other == start) != (first == end || other == end))
                        continue;
                    best = i;
                    box = flat ? new(new(from, place), new(to, place), caption ? float.PositiveInfinity : Stub) : new(new(place, from), new(place, to));
                }
            }
            _work.Left -= 1 + (looked / 8);
            return best < int.MaxValue;
        }

        /// <summary>Puts in a routed edge's runs, for later ones to keep off, the points on its ends' sides, and whether it has a caption.</summary>
        internal void Add(ReadOnlySpan<Vector2> route, Vector2 start, Vector2 end, bool caption) {
            for (int i = 1; i < route.Length; i++) {
                Vector2 min = Vector2.Min(route[i - 1], route[i]), max = Vector2.Max(route[i - 1], route[i]);
                bool flat = max.X - min.X > max.Y - min.Y;
                (float low, float high, float at) = flat ? (min.X, max.X, min.Y) : (min.Y, max.Y, min.X);
                // A shorter run never lies along another for longer than a stub.
                if (high - low <= Stub)
                    continue;
                int key = Key(Track(at), flat), run = _runs.Count;
                _runs.Add((low, high, at, -1, _lines.Count));
                ref (int First, int Last) list = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_tracks, key, out bool there);
                if (there)
                    _runs[list.Last] = _runs[list.Last] with { Next = run };
                list = (there ? list.First : run, run);
            }
            _lines.Add((start, end, caption));
        }

        private static int Track(float at) => (int)MathF.Floor(Math.Clamp(at, -5e8f, 5e8f));

        private static int Key(int track, bool flat) => (track * 2) + (flat ? 1 : 0);
    }
}
