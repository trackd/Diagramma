using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

internal static class LineHops {
    private const float Radius = 6, MinimumRadius = 3.6f, CornerClearance = 2, Epsilon = 0.000001f, Touch = 0.5f;
    internal readonly record struct Hop(float Distance, float Height, float HalfWidth);
    private readonly record struct Bounds(Vector2 Min, Vector2 Max);
    // A crossing: its run, as an index among all the routes' runs, and its distance along that run.
    private readonly record struct Crossing(int Run, float Distance);

    internal static Dictionary<(int Edge, int Segment), List<Hop>> Find(IReadOnlyList<List<Vector2>> routes, int indexedFrom = IndexedRuns) {
        Bounds[]? rented = null;
        Buffer128<Bounds> boundsBuffer = default;
        Span<Bounds> bounds = routes.Count <= 128 ? boundsBuffer[..routes.Count] :
            (rented = ArrayPool<Bounds>.Shared.Rent(routes.Count)).AsSpan(0, routes.Count);
        try {
            for (int i = 0; i < routes.Count; i++) {
                Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
                foreach (Vector2 point in routes[i]) {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                bounds[i] = new Bounds(min, max);
            }
            return Find(routes, bounds, indexedFrom);
        }
        finally {
            if (rented is not null)
                ArrayPool<Bounds>.Shared.Return(rented);
        }
    }

    // What a search on this thread works in, kept for the next: hops are sought in every drawing with them, and a crowded one
    // crosses its runs a million times.
    private sealed class Scratch {
        internal int[] FirstRun = [], Group = [], Order = [], End = [];
        internal Crossing[] Crossings = [];
        internal float[] Distances = [], At = [], Low = [], High = [];
        internal (int Route, int Point)[] Uprights = [];
    }

    [ThreadStatic]
    private static Scratch? t_scratch;

    private static T[] AtLeast<T>(ref T[] array, int length) {
        if (array.Length < length)
            array = new T[Math.Max(length, (int)Math.Min(Array.MaxLength, array.Length * 2L))];
        return array;
    }

    private static Dictionary<(int Edge, int Segment), List<Hop>> Find(IReadOnlyList<List<Vector2>> routes, ReadOnlySpan<Bounds> bounds, int indexedFrom) {
        Scratch scratch = t_scratch ??= new();
        // Each route's first run among all of them, so that a crossed run is an index rather than a dictionary key.
        int[] firstRun = AtLeast(ref scratch.FirstRun, routes.Count + 1);
        int runs = 0;
        for (int i = 0; i < routes.Count; i++) {
            firstRun[i] = runs;
            runs += Math.Max(routes[i].Count - 1, 0);
        }
        firstRun[routes.Count] = runs;
        // The crossed runs in the order they are first crossed, which is the order of the result, and each one's place there.
        int[] group = AtLeast(ref scratch.Group, runs), order = AtLeast(ref scratch.Order, runs);
        int groups = 0, count = 0;
        group.AsSpan(0, runs).Fill(-1);
        bool indexed = runs >= indexedFrom && AreSquare(routes);
        if (indexed)
            (groups, count) = FindSquare(scratch, routes, firstRun, runs);
        Crossing[] crossings = scratch.Crossings;
        for (int first = 0; first < routes.Count && !indexed; first++) {
            LaneWork.Spend(routes.Count - first);
            for (int second = first + 1; second < routes.Count; second++) {
                Bounds aBounds = bounds[first], bBounds = bounds[second];
                if (aBounds.Max.X < bBounds.Min.X || bBounds.Max.X < aBounds.Min.X ||
                    aBounds.Max.Y < bBounds.Min.Y || bBounds.Max.Y < aBounds.Min.Y) {
                    continue;
                }

                List<Vector2> a = routes[first], b = routes[second];
                LaneWork.Spend(a.Count);
                for (int i = 1; i < a.Count; i++) {
                    // Most runs of a route stay clear of the other one; a pixel more than its bounds, for the rounding below.
                    Vector2 low = Vector2.Min(a[i], a[i - 1]), high = Vector2.Max(a[i], a[i - 1]);
                    if (high.X < bBounds.Min.X - 1 || low.X > bBounds.Max.X + 1 || high.Y < bBounds.Min.Y - 1 || low.Y > bBounds.Max.Y + 1)
                        continue;
                    LaneWork.Spend(b.Count);
                    Vector2 da = a[i] - a[i - 1];
                    for (int j = 1; j < b.Count; j++) {
                        Vector2 db = b[j] - b[j - 1];
                        float cross = Cross(da, db);
                        if (cross == 0)
                            continue;
                        Vector2 difference = b[j - 1] - a[i - 1];
                        float ta = Cross(difference, db) / cross, tb = Cross(difference, da) / cross;
                        if (IsAtEnd(ta, da) || IsAtEnd(tb, db))
                            continue;
                        bool aHorizontal = MathF.Abs(da.X) >= MathF.Abs(da.Y);
                        bool bHorizontal = MathF.Abs(db.X) >= MathF.Abs(db.Y);
                        bool useFirst = aHorizontal && !bHorizontal;
                        int run = useFirst ? firstRun[first] + i - 1 : firstRun[second] + j - 1;
                        float distance = useFirst ? ta * da.Length() : tb * db.Length();
                        if (group[run] < 0) {
                            group[run] = groups;
                            order[groups++] = run;
                        }
                        if (count == crossings.Length) {
                            Array.Resize(ref scratch.Crossings, Math.Max(64, (int)Math.Min(Array.MaxLength, count * 2L)));
                            crossings = scratch.Crossings;
                        }
                        crossings[count++] = new(run, distance);
                    }
                }
            }
        }
        if (count == 0)
            return new();
        // At most one entry per crossed run, made at that size rather than grown by doubling.
        var result = new Dictionary<(int Edge, int Segment), List<Hop>>(groups);
        // Each run's distances together: a counting sort by the run's place in the order.
        int[] end = AtLeast(ref scratch.End, groups + 1);
        end.AsSpan(0, groups + 1).Clear();
        foreach (Crossing crossing in crossings.AsSpan(0, count))
            end[group[crossing.Run] + 1]++;
        int most = 0;
        for (int g = 1; g <= groups; g++) {
            most = Math.Max(most, end[g]);
            end[g] += end[g - 1];
        }
        // After the distances, room for one run's centers, room and radii.
        float[] distances = AtLeast(ref scratch.Distances, count + (most * 3));
        foreach (Crossing crossing in crossings.AsSpan(0, count))
            distances[end[group[crossing.Run]]++] = crossing.Distance;
        Span<float> rest = distances.AsSpan(count);
        for (int g = 0; g < groups; g++) {
            int run = order[g], from = g == 0 ? 0 : end[g - 1], edge = RouteOf(firstRun, routes.Count, run), segment = run - firstRun[edge];
            List<Vector2> route = routes[edge];
            float length = Vector2.Distance(route[segment], route[segment + 1]);
            if (Fit(distances.AsSpan(from, end[g] - from), length, rest) is { } hops)
                result.Add((edge, segment), hops);
        }
        return result;
    }

    // A run that ends on another touches it, though a rounding may lead it a hair past: two loops of one box that share a track do.
    private static bool IsAtEnd(float t, Vector2 run) => t <= Epsilon || t >= 1 - Epsilon || MathF.Min(t, 1 - t) * run.Length() < Touch;

    /// <summary>How many runs a drawing needs for its upright runs to be sorted first, so that each level one meets only those that may cross it.</summary>
    internal const int IndexedRuns = 1024;

    private static bool AreSquare(IReadOnlyList<List<Vector2>> routes) {
        foreach (List<Vector2> route in routes) {
            for (int i = 1; i < route.Count; i++) {
                if (route[i].X != route[i - 1].X && route[i].Y != route[i - 1].Y)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The crossings where every run is level or upright: always on the level run. The same crossings as each run held against
    /// each, in another order.
    /// </summary>
    private static (int Groups, int Count) FindSquare(Scratch scratch, IReadOnlyList<List<Vector2>> routes, int[] firstRun, int runs) {
        WorkWatch.Check();
        float[] at = AtLeast(ref scratch.At, runs), low = AtLeast(ref scratch.Low, runs), high = AtLeast(ref scratch.High, runs);
        (int Route, int Point)[] uprights = AtLeast(ref scratch.Uprights, runs);
        int count = 0, groups = 0, found = 0;
        for (int r = 0; r < routes.Count; r++) {
            for (int i = 1; i < routes[r].Count; i++) {
                if (routes[r][i].X == routes[r][i - 1].X && routes[r][i].Y != routes[r][i - 1].Y)
                    (at[count], uprights[count++]) = (routes[r][i].X, (r, i));
            }
        }

        at.AsSpan(0, count).Sort(uprights.AsSpan(0, count));
        for (int u = 0; u < count; u++) {
            List<Vector2> route = routes[uprights[u].Route];
            (float a, float b) = (route[uprights[u].Point - 1].Y, route[uprights[u].Point].Y);
            (low[u], high[u]) = (MathF.Min(a, b), MathF.Max(a, b));
        }
        if (LaneWork.MayRunOut((runs - (long)count) * (count + 1)))
            LaneWork.Foresee(StepsOver(routes, at.AsSpan(0, count)));
        for (int r = 0; r < routes.Count; r++) {
            List<Vector2> route = routes[r];
            for (int i = 1; i < route.Count; i++) {
                Vector2 start = route[i - 1], along = route[i] - start;
                if (along.X == 0)
                    continue;
                float left = MathF.Min(start.X, route[i].X), right = MathF.Max(start.X, route[i].X), y = start.Y;
                int run = firstRun[r] + i - 1, u = at.AsSpan(0, count).BinarySearch(left), from;
                for (u = u < 0 ? ~u : u; u > 0 && at[u - 1] == left; u--) { }
                for (from = u; u < count && at[u] <= right; u++) {
                    if (low[u] > y || high[u] < y || uprights[u].Route == r)
                        continue;
                    List<Vector2> other = routes[uprights[u].Route];
                    Vector2 begin = other[uprights[u].Point - 1], way = other[uprights[u].Point] - begin, difference = begin - start;
                    float cross = Cross(along, way), t = Cross(difference, way) / cross, across = Cross(difference, along) / cross;
                    if (IsAtEnd(t, along) || IsAtEnd(across, way))
                        continue;
                    if (scratch.Group[run] < 0) {
                        scratch.Group[run] = groups;
                        scratch.Order[groups++] = run;
                    }
                    if (found == scratch.Crossings.Length)
                        Array.Resize(ref scratch.Crossings, Math.Max(64, (int)Math.Min(Array.MaxLength, found * 2L)));
                    scratch.Crossings[found++] = new(run, t * along.Length());
                }
                LaneWork.Spend(1 + u - from);
            }
        }
        return (groups, found);
    }

    // The steps FindSquare takes over the level runs: each looks at the upright ones from its left end to its right one.
    private static long StepsOver(IReadOnlyList<List<Vector2>> routes, ReadOnlySpan<float> uprights) {
        long steps = 0;
        for (int r = 0; r < routes.Count; r++) {
            for (int i = 1; i < routes[r].Count; i++) {
                (float a, float b) = (routes[r][i - 1].X, routes[r][i].X);
                if (a != b)
                    steps += 1 + Before(uprights, MathF.Max(a, b), orAt: true) - Before(uprights, MathF.Min(a, b), orAt: false);
            }
        }

        return steps;

        static int Before(ReadOnlySpan<float> sorted, float value, bool orAt) {
            int low = 0, high = sorted.Length;
            while (low < high) {
                int middle = (low + high) >> 1;
                if (sorted[middle] < value || (orAt && sorted[middle] == value))
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    // The route a run belongs to: the last whose first run is at or before it (a route of one point has none).
    private static int RouteOf(int[] firstRun, int routes, int run) {
        int low = 0, high = routes - 1;
        while (low < high) {
            int middle = (low + high + 1) >> 1;
            if (firstRun[middle] <= run)
                low = middle;
            else
                high = middle - 1;
        }
        return low;
    }

    // The hops along one run, or null for none; scratch holds at least three numbers per distance.
    private static List<Hop>? Fit(Span<float> distances, float length, Span<float> scratch) {
        WorkWatch.Check();
        distances.Sort();
        int count = 0;
        Span<float> centers = scratch[..distances.Length], room = scratch.Slice(distances.Length, distances.Length);
        foreach (float distance in distances) {
            float radius = MathF.Min(Radius, MathF.Min(distance, length - distance) - CornerClearance);
            if (radius >= MinimumRadius) {
                centers[count] = distance;
                room[count++] = radius;
            }
        }
        centers = centers[..count];
        room = room[..count];
        Span<float> radii = scratch.Slice(distances.Length * 2, count);
        room.CopyTo(radii);
        for (int i = 1; i < centers.Length; i++) {
            float halfGap = (centers[i] - centers[i - 1]) / 2;
            if (radii[i - 1] + radii[i] > halfGap * 2) {
                radii[i - 1] = MathF.Min(radii[i - 1], halfGap);
                radii[i] = MathF.Min(radii[i], halfGap);
            }
        }
        int kept = 0;
        for (int i = 0; i < centers.Length; i++) {
            if (radii[i] >= MinimumRadius) {
                kept++;
                continue;
            }
            int last = Last(radii, i);
            if (Merged(centers, room, radii, i, last) >= MinimumRadius)
                kept++;
            i = last;
        }
        if (kept == 0)
            return null;
        var result = new List<Hop>(kept);
        for (int i = 0; i < centers.Length; i++) {
            if (radii[i] >= MinimumRadius) {
                result.Add(new Hop(centers[i], radii[i], radii[i]));
                continue;
            }
            int last = Last(radii, i);
            float radius = Merged(centers, room, radii, i, last);
            if (radius >= MinimumRadius)
                result.Add(new Hop((centers[i] + centers[last]) / 2, radius, ((centers[last] - centers[i]) / 2) + radius));
            i = last;
        }
        return result;
    }

    // The last of the run of hops from i on that are too small on their own.
    private static int Last(ReadOnlySpan<float> radii, int i) {
        int last = i;
        while (last + 1 < radii.Length && radii[last + 1] < MinimumRadius)
            last++;
        return last;
    }

    // The radius of one hop over the too-small hops i to last.
    private static float Merged(ReadOnlySpan<float> centers, ReadOnlySpan<float> room, ReadOnlySpan<float> radii, int i, int last) {
        float radius = MathF.Min(room[i], room[last]);
        if (i > 0)
            radius = MathF.Min(radius, centers[i] - centers[i - 1] - radii[i - 1]);
        if (last + 1 < centers.Length)
            radius = MathF.Min(radius, centers[last + 1] - centers[last] - radii[last + 1]);
        return radius;
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

    /// <summary>
    /// A hop where it is in the drawing: its center on the run, the run's direction, the side it arcs to (up over a level run,
    /// right of an upright one), its height and half its width.
    /// </summary>
    internal readonly record struct Placed(Vector2 Center, Vector2 Direction, Vector2 Normal, float Height, float HalfWidth);

    /// <summary>
    /// The hops of each route where they are in the drawing, or null for a route with none. A drawing that clips and trims its
    /// routes draws the hops that fall on what is left of a straight run (<see cref="PixelEdges"/>).
    /// </summary>
    internal static List<Placed>?[] Place(IReadOnlyList<List<Vector2>> routes) {
        var placed = new List<Placed>?[routes.Count];
        Dictionary<(int Edge, int Segment), List<Hop>> found = Find(routes);
        if (found.Count == 0)
            return placed;
        // Each route's hops counted first, so that its list is made at its size rather than grown by doubling: a crowded
        // drawing places millions of them.
        int[] counts = ArrayPool<int>.Shared.Rent(routes.Count);
        counts.AsSpan(0, routes.Count).Clear();
        foreach (((int edge, int segment), List<Hop>? hops) in found) {
            if (routes[edge][segment + 1] != routes[edge][segment])
                counts[edge] += hops.Count;
        }
        foreach (((int edge, int segment), List<Hop>? hops) in found) {
            Vector2 origin = routes[edge][segment], run = routes[edge][segment + 1] - origin;
            if (run == Vector2.Zero)
                continue;
            placed[edge] ??= new List<Placed>(counts[edge]);
            Vector2 direction = Vector2.Normalize(run), normal = new(direction.Y, -direction.X);
            if (MathF.Abs(direction.X) >= MathF.Abs(direction.Y) ? normal.Y > 0 : normal.X < 0)
                normal = -normal;
            List<Placed> list = placed[edge]!;
            foreach (Hop hop in hops)
                list.Add(new(origin + (direction * hop.Distance), direction, normal, hop.Height, hop.HalfWidth));
        }
        ArrayPool<int>.Shared.Return(counts);
        return placed;
    }
}

/// <summary>
/// The hops of one drawing for <c>PixelRouter.Draw</c>:
/// those found per edge and run, whether they break the line (<c>gap</c>) or arc over it, and the edge being drawn.
/// </summary>
internal sealed class Hops(Dictionary<(int Edge, int Segment), List<LineHops.Hop>> found, bool gap) {
    internal Dictionary<(int Edge, int Segment), List<LineHops.Hop>> Found { get; } = found;
    internal bool Gap { get; } = gap;
    internal int Edge { get; set; }
    // Where the line breaks, as indices into the curve being drawn.
    internal List<int> Breaks { get; } = [];
}
