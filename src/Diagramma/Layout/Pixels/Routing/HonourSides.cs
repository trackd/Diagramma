using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// The sides an edge names, as hints (Mermaid 13's <c>honourSides</c>, core/src/layout/layered/sides.ts, D503, D718): once an
/// engine that reads no side has placed everything, an edge that names a side is drawn again from its ends. A named end goes
/// to the middle of its side, or its anchor down a left or right side (architecture's icon line); an end with no side named
/// stays where the engine put it. The named ends on one side of a node are spread along it. A stub runs straight out, then
/// right angles from stub to stub, round the nodes and off the runs of the routes drawn before it; the label moves beside the
/// route, nearest where the engine put it. Places and boxes stay. A self-loop on the sides the engine's loop took keeps the
/// engine's route, and so does a route whose redrawing, with two corners at most, would run through a node it went round.
/// </summary>
internal static class HonourSides {
    /// <summary>An edge: its nodes, the sides it names (<c>L</c>, <c>R</c>, <c>T</c>, <c>B</c>, or <c>'\0'</c> for none), and its label's size (zero for none).</summary>
    internal readonly record struct SidedEdge(int From, int To, char FromSide, char ToSide, Vector2 Label);

    /// <summary>A group's box and its title's, which no label may cover (no title when its corners are equal).</summary>
    internal readonly record struct Frame(Vector2 Min, Vector2 Max, Vector2 TitleMin, Vector2 TitleMax);

    private const byte Any = 0, Flat = 1, Upright = 2;

    /// <summary>
    /// How many wall tests the search for routes and label places may make in one drawing (about a tenth of a second to a third).
    /// Past it, the rest of the routes still leave and enter their sides, square, with two corners midway, but no longer
    /// look for the way round the walls, and the rest of the labels stay where the engine put them; Mermaid has no limit.
    /// </summary>
    internal const long MaxWork = 30_000_000;

    // A node, or the run of a route drawn before (`Axis`: which way it runs), which blocks only a leg that runs the same way:
    // a crossing is allowed, running along it is not.
    private struct Wall {
        public float X0, Y0, X1, Y1;
        public byte Axis;
    }

    // An end: where, on which side, of which node's box, and how much longer than the corner its stub is.
    private struct End {
        public Vector2 P;
        public char Side;
        public Vector2 Min, Max;
        public float Extra;
        public readonly Vector2 Centre => (Min + Max) / 2;
    }

    /// <summary>
    /// Draws the edges that name a side again, in <paramref name="routes"/> and <paramref name="labels"/>: a stub out of
    /// each side (<paramref name="corner"/> long), then right angles from stub to stub, each route a wall to the ones after it;
    /// then each label half a <paramref name="pitch"/> off its route, clear of every route and label before it and of the
    /// groups' titles and borders.
    /// </summary>
    /// <param name="boxes">Each node's box.</param>
    /// <param name="anchors">How far down from its top a node's left and right ends go, or NaN for the middle of the side.</param>
    /// <param name="edges">The edges, in drawing order.</param>
    /// <param name="routes">The engine's routes, which the redrawn ones replace.</param>
    /// <param name="labels">The engine's label centres, which the moved ones replace.</param>
    /// <param name="groups">The groups' boxes and titles.</param>
    /// <param name="corner">Mermaid's <c>corner</c>: how far a stub runs out.</param>
    /// <param name="pitch">Mermaid's <c>portPitch</c>: the room between ends on one side, and between runs.</param>
    internal static void Apply(ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<float> anchors, ReadOnlySpan<SidedEdge> edges,
        List<Vector2>[] routes, Span<Vector2> labels, ReadOnlySpan<Frame> groups, float corner = 12, float pitch = 16) =>
        Apply(boxes, anchors, edges, routes, labels, groups, MaxWork, corner, pitch);

    /// <summary>As above, with a <paramref name="budget"/> of wall tests; returns what is left of it.</summary>
    internal static long Apply(ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<float> anchors, ReadOnlySpan<SidedEdge> edges,
        List<Vector2>[] routes, Span<Vector2> labels, ReadOnlySpan<Frame> groups, long budget, float corner = 12, float pitch = 16) {
        // toDraw: the edges to draw again, with their ends, and the named ends on each side of a node.
        var todo = new List<int>(edges.Length);
        var ends = new List<End>(edges.Length * 2);
        // Named ends: (node * 4 + side, end, far end), in the order they were named.
        var named = new List<(int Key, int End, int Far)>(edges.Length * 2);
        for (int e = 0; e < edges.Length; e++) {
            SidedEdge edge = edges[e];
            if (edge.FromSide == '\0' && edge.ToSide == '\0')
                continue;
            List<Vector2> was = routes[e];
            char wasFrom = was.Count > 0 ? SideOf(boxes[edge.From], was[0]) : edge.FromSide;
            char wasTo = was.Count > 0 ? SideOf(boxes[edge.To], was[^1]) : edge.ToSide;
            End s = Place(boxes, anchors, edge.From, edge.FromSide, wasFrom, was.Count > 0 ? was[0] : default);
            End t = Place(boxes, anchors, edge.To, edge.ToSide, wasTo, was.Count > 0 ? was[^1] : default);
            // A loop with both ends on one side, or on the sides the engine's loop took, keeps that loop.
            if (edge.From == edge.To && (s.Side == t.Side || (s.Side == wasFrom && t.Side == wasTo)))
                continue;
            todo.Add(e);
            ends.Add(s);
            ends.Add(t);
            int at = ends.Count - 2;
            if (edge.FromSide != '\0')
                named.Add(((edge.From * 4) + SideIndex(s.Side), at, at + 1));
            if (edge.ToSide != '\0')
                named.Add(((edge.To * 4) + SideIndex(t.Side), at + 1, at));
        }
        if (todo.Count == 0)
            return budget;
        Spread(named, ends, corner, pitch);

        // Every node is a wall to a route, and so is every route drawn before it.
        var walls = new List<Wall>(boxes.Length + (todo.Count * 6) + (groups.Length * 5) + 2);
        foreach ((Vector2 min, Vector2 max) in boxes)
            walls.Add(new Wall { X0 = min.X, Y0 = min.Y, X1 = max.X, Y1 = max.Y });
        int nodeWalls = walls.Count;
        var near = new List<int>();
        var lanes = new List<Wall>();
        var sequences = new List<Vector2>?[edges.Length];
        for (int k = 0; k < todo.Count; k++) {
            int e = todo[k];
            End s = ends[k * 2], t = ends[(k * 2) + 1];
            List<Vector2> was = routes[e];
            List<Vector2> seq = Route(s, t, walls, near, lanes, corner, ref budget);
            List<Vector2> redrawn = Clean(seq);
            char wasFrom = was.Count > 0 ? SideOf((s.Min, s.Max), was[0]) : '\0';
            char wasTo = was.Count > 0 ? SideOf((t.Min, t.Max), was[^1]) : '\0';
            // Where the sides are the ones the engine took, and its route went round a node that this one, with two corners
            // at most, would run through, the engine's route stays, label and all.
            bool kept = s.Side == wasFrom && t.Side == wasTo && budget > 0 && ThroughNew(redrawn, was, walls, nodeWalls, ref budget);
            if (!kept) {
                routes[e] = redrawn;
                sequences[e] = seq;
            }
            List<Vector2> pts = routes[e];
            // Each run, half a pitch wider all round, is a wall to the runs alongside it.
            for (int i = 1; i < pts.Count; i++) {
                Wall run = Grown(Segment(pts[i - 1], pts[i]), pitch / 2);
                run.Axis = pts[i - 1].Y == pts[i].Y ? Flat : Upright;
                walls.Add(run);
            }
        }
        // Then the labels, clear of every route and label before them, of the groups' titles and across none of their borders.
        foreach (Frame group in groups) {
            if (group.TitleMax != group.TitleMin)
                walls.Add(new Wall { X0 = group.TitleMin.X, Y0 = group.TitleMin.Y, X1 = group.TitleMax.X, Y1 = group.TitleMax.Y });
            walls.Add(new Wall { X0 = group.Min.X, Y0 = group.Min.Y, X1 = group.Max.X, Y1 = group.Min.Y });
            walls.Add(new Wall { X0 = group.Min.X, Y0 = group.Max.Y, X1 = group.Max.X, Y1 = group.Max.Y });
            walls.Add(new Wall { X0 = group.Min.X, Y0 = group.Min.Y, X1 = group.Min.X, Y1 = group.Max.Y });
            walls.Add(new Wall { X0 = group.Max.X, Y0 = group.Min.Y, X1 = group.Max.X, Y1 = group.Max.Y });
        }
        foreach (int e in todo) {
            Vector2 size = edges[e].Label;
            if (size == Vector2.Zero)
                continue;
            if (sequences[e] is { } seq)
                labels[e] = budget > 0 ? LabelOn(seq, labels[e], size, walls, near, pitch / 2, ref budget) : Beside(seq, size, pitch / 2);
            walls.Add(RectOf(labels[e], size));
        }
        return budget;
    }

    // Past the budget: the label beside the middle of its route's middle leg, on the side away from the start.
    private static Vector2 Beside(List<Vector2> seq, Vector2 size, float gap) {
        int i = Math.Max(1, seq.Count / 2);
        Vector2 p = seq[i - 1], q = seq[i], c = (p + q) / 2;
        return p.Y == q.Y ? c with { Y = c.Y - ((size.Y / 2) + gap) } : c with { X = c.X + ((size.X / 2) + gap) };
    }

    private static int SideIndex(char side) => side switch { 'T' => 0, 'B' => 1, 'L' => 2, _ => 3 };

    // The axis a side faces along (true: x) and which way.
    private static (bool X, float Sign) Outward(char side) => side switch {
        'T' => (false, -1),
        'B' => (false, 1),
        'L' => (true, -1),
        _ => (true, 1),
    };

    private static float Get(Vector2 v, bool x) => x ? v.X : v.Y;

    private static Vector2 With(Vector2 v, bool x, float value) => x ? v with { X = value } : v with { Y = value };

    // The side of `box` that `p` is on: the nearest.
    private static char SideOf((Vector2 Min, Vector2 Max) box, Vector2 p) {
        (char side, float d) = ('T', MathF.Abs(p.Y - box.Min.Y));
        float b = MathF.Abs(p.Y - box.Max.Y), l = MathF.Abs(p.X - box.Min.X), r = MathF.Abs(p.X - box.Max.X);
        if (b < d)
            (side, d) = ('B', b);
        if (l < d)
            (side, d) = ('L', l);
        if (r < d)
            side = 'R';
        return side;
    }

    // Where an end goes, on which side of which node: a named end to the middle of its side, or the anchor down it.
    private static End Place(ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<float> anchors, int node, char named, char placed, Vector2 at) {
        (Vector2 min, Vector2 max) = boxes[node];
        if (named == '\0')
            return new End { P = at, Side = placed, Min = min, Max = max };
        Vector2 center = (min + max) / 2;
        (bool x, float sign) = Outward(named);
        Vector2 p = With(center, x, Get(center, x) + (sign * (Get(max, x) - Get(min, x)) / 2));
        if (x && !float.IsNaN(anchors[node]))
            p.Y = min.Y + anchors[node];
        return new End { P = p, Side = named, Min = min, Max = max };
    }

    // Spreads the named ends on one side of a node along it: a pitch apart, less on a short side, a corner clear of each
    // end of it, round where one alone would go, ordered by the way each edge's far end lies so that they do not cross. Of
    // two that turn the same way, the one further from where they turn gets the longer stub, so that their runs out are a
    // pitch apart. The ways are read before any side is spread, so that the order of the sides does not matter.
    private static void Spread(List<(int Key, int End, int Far)> named, List<End> ends, float corner, float pitch) {
        int count = named.Count;
        if (count < 2)
            return;
        double[] way = new double[count];
        int[] order = new int[count];
        for (int i = 0; i < count; i++) {
            End end = ends[named[i].End];
            Vector2 o = ends[named[i].Far].P, b = end.Centre;
            (bool x, float sign) = Outward(end.Side);
            way[i] = Math.Atan2(Get(o, !x) - Get(b, !x), sign * (Get(o, x) - Get(b, x)));
            order[i] = i;
        }
        // By side, in the order named.
        Array.Sort(order, (a, b) => named[a].Key != named[b].Key ? named[a].Key.CompareTo(named[b].Key) : a.CompareTo(b));
        for (int start = 0; start < count;) {
            int stop = start + 1;
            while (stop < count && named[order[stop]].Key == named[order[start]].Key)
                stop++;
            int n = stop - start - 1;
            if (n > 0) {
                End first = ends[named[order[start]].End];
                // k: the axis along the side. On a side too short for its corners, the ends move into their room, evenly
                // spaced along it: as far from each other as from either end of the side.
                bool k = !Outward(first.Side).X;
                float length = Get(first.Max, k) - Get(first.Min, k);
                float room = MathF.Max(length - (2 * corner), length * n / (n + 2));
                float step = MathF.Min(pitch, room / n);
                float low = Get(first.Centre, k) - (room / 2) + (n * step / 2);
                float mid = MathF.Min(MathF.Max(Get(first.P, k), low), low + room - (n * step));
                Span<int> run = order.AsSpan(start, stop - start);
                // By way, keeping the order named among equals.
                for (int i = 1; i < run.Length; i++) {
                    int item = run[i], j = i - 1;
                    for (; j >= 0 && way[run[j]] > way[item]; j--)
                        run[j + 1] = run[j];
                    run[j + 1] = item;
                }
                for (int i = 0; i < run.Length; i++) {
                    int at = named[run[i]].End;
                    End end = ends[at];
                    end.P = With(end.P, k, mid + ((i - (n / 2f)) * step));
                    end.Extra = step * (way[run[i]] > 0 ? n - i : i);
                    ends[at] = end;
                }
            }
            start = stop;
        }
    }

    private static Wall Segment(Vector2 p, Vector2 q) =>
        new() { X0 = MathF.Min(p.X, q.X), Y0 = MathF.Min(p.Y, q.Y), X1 = MathF.Max(p.X, q.X), Y1 = MathF.Max(p.Y, q.Y) };

    private static Wall Grown(in Wall r, float d) => new() { X0 = r.X0 - d, Y0 = r.Y0 - d, X1 = r.X1 + d, Y1 = r.Y1 + d, Axis = r.Axis };

    private static Wall RectOf(Vector2 c, Vector2 size) =>
        new() { X0 = c.X - (size.X / 2), Y0 = c.Y - (size.Y / 2), X1 = c.X + (size.X / 2), Y1 = c.Y + (size.Y / 2) };

    // Overlap by more than float noise; boxes that share an edge are clear.
    private static bool Hits(in Wall a, in Wall b) {
        const float e = 1e-6f;
        return a.X0 < b.X1 - e && b.X0 < a.X1 - e && a.Y0 < b.Y1 - e && b.Y0 < a.Y1 - e;
    }

    // Whether the route runs through the box.
    private static bool Through(List<Vector2> pts, in Wall box) {
        for (int i = 1; i < pts.Count; i++) {
            if (Hits(Segment(pts[i - 1], pts[i]), box))
                return true;
        }
        return false;
    }

    // Whether `redrawn` runs through a node that `was` goes round.
    private static bool ThroughNew(List<Vector2> redrawn, List<Vector2> was, List<Wall> walls, int nodes, ref long budget) {
        budget -= (long)nodes * (redrawn.Count + was.Count);
        for (int n = 0; n < nodes; n++) {
            Wall box = walls[n];
            if (Through(redrawn, box) && !Through(was, box))
                return true;
        }
        return false;
    }

    // How bad a path is: a wall it runs through or a leg straight back over the one before costs 9, a turn 1, a leg within
    // `pad` of a node a half, and length a little.
    private static double Cost(ReadOnlySpan<Vector2> path, List<Wall> walls, List<int> near, float pad, ref long spent) {
        spent += (long)near.Count * path.Length;
        double n = 0;
        int dx = 0, dy = 0;
        bool turned = false;
        for (int i = 1; i < path.Length; i++) {
            Vector2 p = path[i - 1], q = path[i];
            int ex = Math.Sign(q.X - p.X), ey = Math.Sign(q.Y - p.Y);
            if (ex == 0 && ey == 0)
                continue;
            if (turned)
                n += ex == -dx && ey == -dy ? 9 : ex != dx || ey != dy ? 1 : 0;
            (dx, dy, turned) = (ex, ey, true);
            n += Math.Abs((double)q.X - p.X + q.Y - p.Y) * 1e-6;
            byte a = ex != 0 ? Flat : Upright;
            Wall r = Segment(p, q);
            foreach (int k in near) {
                Wall w = walls[k];
                if ((w.Axis == Any ? a : w.Axis) == a && Hits(r, w))
                    n += 9;
                else if (w.Axis == Any && Hits(r, Grown(w, pad)))
                    n += 0.5;
            }
        }
        return n;
    }

    // The corners from `a` (after `before`) to `to` (then on to `after`): two, on a line through either point, midway, or
    // `gap` past a box, whichever path costs least. The boxes are the ends', then, if the best path still runs through a
    // wall, those walls' too. Returns how many corners `best` holds.
    private static int Link(Vector2 before, Vector2 a, Vector2 to, Vector2 after, List<Wall> walls, List<int> near, List<Wall> lanes, float gap, Span<Vector2> best, ref long budget) {
        WorkWatch.Check();
        double low = double.PositiveInfinity;
        long spent = 0;
        Span<Vector2> path = stackalloc Vector2[6];
        path[0] = before;
        path[1] = a;
        path[4] = to;
        path[5] = after;
        for (int pass = 0; pass < 2 && low >= 9; pass++) {
            // Every path tried lies within `gap` of the box round the ends and lanes, so only the walls that reach near that
            // box can cost it anything: the rest are not looked at again.
            Wall fence = Segment(before, before);
            Include(ref fence, Segment(a, a));
            Include(ref fence, Segment(to, to));
            Include(ref fence, Segment(after, after));
            foreach (Wall lane in lanes)
                Include(ref fence, lane);
            fence = Grown(fence, 2 * gap);
            near.Clear();
            // Past the budget, no wall is looked at: the path is the cheapest in turns and length.
            if (budget - spent > 0) {
                spent += walls.Count;
                for (int w = 0; w < walls.Count; w++) {
                    if (Hits(fence, walls[w]))
                        near.Add(w);
                }
            }
            else {
                lanes.Clear();
            }

            for (int axis = 0; axis < 2; axis++) {
                bool x = axis == 0;
                Try(Get(to, x), x, ref low, ref spent, path, best);
                Try(Get(a, x), x, ref low, ref spent, path, best);
                Try((Get(a, x) + Get(to, x)) / 2, x, ref low, ref spent, path, best);
                foreach (Wall b in lanes) {
                    // One search may not spend past the budget either: the best path so far stands.
                    if (budget - spent <= 0)
                        break;
                    Try((x ? b.X0 : b.Y0) - gap, x, ref low, ref spent, path, best);
                    Try((x ? b.X1 : b.Y1) + gap, x, ref low, ref spent, path, best);
                }
            }
            lanes.Clear();
            Span<Vector2> chosen = [a, best[0], best[1], to];
            foreach (int w in near) {
                Wall wall = walls[w];
                for (int i = 1; i < chosen.Length; i++) {
                    if (Hits(Segment(chosen[i - 1], chosen[i]), wall)) {
                        lanes.Add(wall);
                        break;
                    }
                }
            }
        }
        // A corner on `to` itself would hide the way the route reaches it from the next link.
        budget -= spent;
        int count = 0;
        for (int i = 0; i < 2; i++) {
            if (best[i] != to)
                best[count++] = best[i];
        }
        return count;

        void Try(float v, bool x, ref double low, ref long spent, Span<Vector2> path, Span<Vector2> best) {
            path[2] = With(path[1], x, v);
            path[3] = With(path[4], x, v);
            double n = Cost(path, walls, near, gap / 2, ref spent);
            if (n < low) {
                low = n;
                best[0] = path[2];
                best[1] = path[3];
            }
        }
    }

    private static void Include(ref Wall u, in Wall r) {
        u.X0 = MathF.Min(u.X0, r.X0);
        u.Y0 = MathF.Min(u.Y0, r.Y0);
        u.X1 = MathF.Max(u.X1, r.X1);
        u.Y1 = MathF.Max(u.Y1, r.Y1);
    }

    // The edge drawn again between its ends, clear of the walls: the points it was drawn through, stubs and all.
    private static List<Vector2> Route(in End s, in End t, List<Wall> walls, List<int> near, List<Wall> lanes, float corner, ref long budget) {
        Vector2 qs = Stub(s), qt = Stub(t);
        // The ends' boxes are walls too, and the first lanes.
        walls.Add(Box(s));
        walls.Add(Box(t));
        lanes.Clear();
        lanes.Add(Box(s));
        lanes.Add(Box(t));
        Span<Vector2> best = stackalloc Vector2[2];
        int corners = Link(s.P, qs, qt, t.P, walls, near, lanes, corner, best, ref budget);
        walls.RemoveRange(walls.Count - 2, 2);
        var seq = new List<Vector2>(4 + corners) { s.P, qs };
        for (int i = 0; i < corners; i++)
            seq.Add(best[i]);
        seq.Add(qt);
        seq.Add(t.P);
        return seq;

        Vector2 Stub(in End end) {
            (bool x, float sign) = Outward(end.Side);
            return With(end.P, x, Get(end.P, x) + (sign * (corner + end.Extra)));
        }

        static Wall Box(in End end) {
            return new() { X0 = end.Min.X, Y0 = end.Min.Y, X1 = end.Max.X, Y1 = end.Max.Y };
        }
    }

    // Repeats go, and so does a point the route runs straight on through.
    private static List<Vector2> Clean(List<Vector2> seq) {
        var points = new List<Vector2>(seq.Count);
        foreach (Vector2 p in seq) {
            int count = points.Count;
            if (count > 0 && points[^1] == p)
                continue;
            if (count > 1) {
                Vector2 r = points[^2], q = points[^1];
                if ((r.X == q.X && q.X == p.X) || (r.Y == q.Y && q.Y == p.Y))
                    points.RemoveAt(count - 1);
            }
            points.Add(p);
        }
        return points;
    }

    // Where the label of `size`, which the engine put at `w`, goes beside the route `seq`: against a leg between the stubs,
    // `gap` off either side of it, at the leg's point nearest `w` or its middle: the place nearest `w` where the label covers
    // the fewest walls, so where none is clear it still sits by its route.
    private static Vector2 LabelOn(List<Vector2> seq, Vector2 w, Vector2 size, List<Wall> walls, List<int> near, float gap, ref long budget) {
        // Every place tried lies within this box: only the walls that reach into it are counted.
        Wall fence = Segment(w, w);
        for (int i = 1; i < seq.Count; i++)
            Include(ref fence, Segment(seq[i - 1], seq[i]));
        fence = Grown(fence, MathF.Max(size.X, size.Y) + (2 * gap));
        near.Clear();
        for (int k = 0; k < walls.Count; k++) {
            if (Hits(fence, walls[k]))
                near.Add(k);
        }
        budget -= walls.Count + ((long)near.Count * 4 * seq.Count);
        Vector2 label = w;
        double nearest = double.PositiveInfinity;
        Span<Vector2> places = stackalloc Vector2[2];
        for (int i = 2; i < seq.Count - 1; i++) {
            Vector2 p = seq[i - 1], q = seq[i];
            Wall r = Segment(p, q);
            // A label beside a flat leg moves up or down off it, beside an upright one left or right.
            bool offY = p.Y == q.Y;
            if (offY && p.X == q.X)
                continue;
            places[0] = new(Math.Clamp(w.X, r.X0, r.X1), Math.Clamp(w.Y, r.Y0, r.Y1));
            places[1] = (p + q) / 2;
            foreach (Vector2 c in places) {
                for (int side = -1; side <= 1; side += 2) {
                    float by = side * 0.5f * ((offY ? size.Y : size.X) + (2 * gap));
                    Vector2 at = offY ? c with { Y = c.Y + by } : c with { X = c.X + by };
                    Wall box = RectOf(at, size);
                    double d = Math.Sqrt((((double)at.X - w.X) * (at.X - w.X)) + (((double)at.Y - w.Y) * (at.Y - w.Y)));
                    foreach (int k in near) {
                        if (Hits(box, walls[k]))
                            d += 1e6;
                    }
                    if (d < nearest)
                        (nearest, label) = (d, at);
                }
            }
        }
        return label;
    }
}
