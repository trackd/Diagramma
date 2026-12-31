using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// Keeps a link's label off the lines of other links, for the engines whose links share trunks. Mermaid 13's tidy-tree and
/// compass engines set a label where the trunk turns, so that it reads as the label of every link on the trunk; here the trunk
/// splits just past the end the links share, and the label sits on the link's own part.
/// </summary>
internal static partial class LinkLabels {
    /// <summary>How far past the box the links share their trunk splits.</summary>
    internal const float Split = 12;

    /// <summary>
    /// How far past a box a trunk splits, to clear what <paramref name="edge"/> has there: at its tail, or at its head, whose
    /// arrow is left a straight run. <paramref name="sideways"/> for a flow to the left or right.
    /// </summary>
    internal static float Stem(in LayeredGraph.Edge edge, bool tail, bool sideways) {
        Vector2 label = tail ? edge.TailEnd : edge.HeadEnd;
        float room = MathF.Max(tail ? edge.TailMark : edge.HeadMark, sideways ? label.X : label.Y);
        return MathF.Max(tail ? Split : Split * 2, room > 0 ? room + Gap : 0);
    }

    /// <summary>Between a label and a turn, another label or the end of its line, and the room an arrowhead takes there.</summary>
    internal const float Gap = 6;
    private const float Head = 14;

    /// <summary>Tests one drawing may spend on finding places; past them a label keeps the one it has.</summary>
    private const int MostTests = 20_000_000;

    /// <summary>
    /// Places tried along one run, each past what was in the way of the last, and crossings counted for one: more would let a
    /// row of n links cost n for each label.
    /// </summary>
    private const int MostTries = 16;

    /// <summary>How many lanes out a link looks for one of its own.</summary>
    private const int MostLanes = 3;

    /// <summary>
    /// Moves straight links between the same two boxes apart where one's label would lie on another: side by side, in the order
    /// they lie in, each under its own label, as far as the boxes' sides allow. A label too wide for that sits off its line's
    /// middle, beside the others. The labels moved go to <paramref name="places"/>.
    /// </summary>
    /// <param name="routes">The routes, by edge.</param>
    /// <param name="ends">Each edge's boxes.</param>
    /// <param name="sizes">Each edge's label, zero for none.</param>
    /// <param name="boxes">Each box; empty for a group, whose links stay as they are.</param>
    /// <param name="places">Where a moved edge's label goes.</param>
    /// <param name="stacked">Whether links on one line part even where their labels then still cover each other in part, for an engine that would stack them all on one spot.</param>
    internal static void Separate(List<List<Vector2>> routes, ReadOnlySpan<(int From, int To)> ends, ReadOnlySpan<Vector2> sizes, ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, Vector2?[] places, bool stacked = false) {
        WorkWatch.Check();
        Dictionary<(int, int), List<int>>? pairs = null;
        (bool Upright, Vector2 From, Vector2 To)?[]? lines = null;
        var first = new Dictionary<(int, int), int>();
        for (int e = 0; e < ends.Length; e++) {
            (int from, int to) = ends[e];
            if (from == to)
                continue;
            lines ??= new (bool, Vector2, Vector2)?[ends.Length];
            lines[e] = Line(routes[e], boxes[from], boxes[to]);
            if (lines[e] is null)
                continue;
            (int, int) key = (Math.Min(from, to), Math.Max(from, to));
            if (first.TryAdd(key, e))
                continue;
            pairs ??= [];
            if (!pairs.TryGetValue(key, out List<int>? links))
                pairs[key] = links = [first[key]];
            links.Add(e);
        }
        if (pairs is null)
            return;
        foreach (((int a, int b), List<int> links) in pairs) {
            (Vector2 Min, Vector2 Max) one = boxes[a], other = boxes[b];
            if (one.Min == one.Max || other.Min == other.Max)
                continue;
            links.Sort((x, y) => At(lines![x]!.Value).CompareTo(At(lines[y]!.Value)) is var order and not 0 ? order : x.CompareTo(y));
            bool upright = lines![links[0]]!.Value.Upright;
            // Of three on one line, the shortest label goes between the others, which have the room beside the boxes.
            if (links.Count == 3 && At(lines[links[2]]!.Value) - At(lines[links[0]]!.Value) < 1) {
                int least = 0;
                for (int i = 1; i < 3; i++) {
                    if (Breadth(sizes[links[i]], upright) < Breadth(sizes[links[least]], upright))
                        least = i;
                }

                (links[1], links[least]) = (links[least], links[1]);
            }
            float total = 0, at = (At(lines[links[0]]!.Value) + At(lines[links[^1]]!.Value)) / 2;
            bool close = false, together = true;
            int previous = -1;
            foreach (int e in links) {
                together &= lines[e]!.Value.Upright == upright;
                // A label reaches the line before it, or the label on that.
                if (previous >= 0 && (sizes[e] != Vector2.Zero || sizes[previous] != Vector2.Zero))
                    close |= At(lines[e]!.Value) - At(lines[previous]!.Value) < (Breadth(sizes[e], upright) + Breadth(sizes[previous], upright)) / 2;
                previous = e;
                total += Breadth(sizes[e], upright);
            }
            if (!close || !together)
                continue;
            total += Gap * (links.Count - 1);
            float low = MathF.Max(upright ? one.Min.X : one.Min.Y, upright ? other.Min.X : other.Min.Y) + (Gap / 2),
                high = MathF.Min(upright ? one.Max.X : one.Max.Y, upright ? other.Max.X : other.Max.Y) - (Gap / 2);
            if (high - low < Gap * links.Count)
                continue;
            float reach = (total / 2) - (Breadth(sizes[links[0]], upright) / 2), far = (total / 2) - (Breadth(sizes[links[^1]], upright) / 2);
            float squeeze = MathF.Min(1, MathF.Min((at - low) / reach, (high - at) / far)), start = at - (total / 2);
            if (squeeze <= 0)
                continue;
            // Labels that would still cover one another stay where the engine puts them.
            float end = float.NegativeInfinity, next = start;
            bool fits = true;
            foreach (int e in links) {
                float breadth = Breadth(sizes[e], upright), across = Across(next + (breadth / 2), breadth);
                fits &= across - (breadth / 2) >= end - 0.5f;
                (end, next) = (across + (breadth / 2), next + breadth + Gap);
            }
            if (!fits && !(stacked && At(lines[links[^1]]!.Value) - At(lines[links[0]]!.Value) < 1))
                continue;
            foreach (int e in links) {
                float middle = start + (Breadth(sizes[e], upright) / 2), line = at + ((middle - at) * squeeze);
                start += Breadth(sizes[e], upright) + Gap;
                List<Vector2> route = routes[e];
                (_, Vector2 from, Vector2 to) = lines[e]!.Value;
                route.Clear();
                route.Add(upright ? new(line, from.Y) : new(from.X, line));
                route.Add(upright ? new(line, to.Y) : new(to.X, line));
                Vector2 centre = (from + to) / 2;
                float across = Across(middle, Breadth(sizes[e], upright));
                places[e] = upright ? new(across, centre.Y) : new(centre.X, across);
            }

            // Where a label sits whose own place is `middle`: over its line, if only just.
            float Across(float middle, float breadth) {
                float line = at + ((middle - at) * squeeze), half = MathF.Max(0, (breadth / 2) - 4);
                return Math.Clamp(middle, line - half, line + half);
            }
        }
    }

    private static float At((bool Upright, Vector2 From, Vector2 To) line) => line.Upright ? (line.From.X + line.To.X) / 2 : (line.From.Y + line.To.Y) / 2;

    private static float Breadth(Vector2 label, bool upright) => MathF.Max(Gap, upright ? label.X : label.Y);

    /// <summary>
    /// The line a route lies on, upright or level, from where it leaves one box to where it meets the other, when it goes
    /// straight between them, at most with a jog between two ports of a side; null for any other route.
    /// </summary>
    private static (bool Upright, Vector2 From, Vector2 To)? Line(List<Vector2> route, (Vector2 Min, Vector2 Max) start, (Vector2 Min, Vector2 Max) end) {
        WorkWatch.Check();
        const float Jog = 24;
        // A swimlane route may start at a side's port and run on under its box.
        int first = 0, last = route.Count - 1;
        for (int i = 1; i < route.Count && Within(route[i], start); i++)
            first = i;
        for (int i = route.Count - 2; i >= first && Within(route[i], end); i--)
            last = i;
        if (last <= first)
            return null;
        Vector2 from = first == 0 ? route[0] : Vector2.Clamp(route[first + 1], start.Min, start.Max), to = last == route.Count - 1 ? route[^1] : Vector2.Clamp(route[last - 1], end.Min, end.Max);
        bool upright = MathF.Abs(from.X - to.X) < MathF.Abs(from.Y - to.Y);
        Vector2 previous = from;
        for (int i = first + 1; i <= last; i++) {
            Vector2 point = i == last ? to : route[i], step = point - previous;
            (float along, float across, float off) = upright ? (step.Y * MathF.Sign(to.Y - from.Y), step.X, point.X - from.X) : (step.X * MathF.Sign(to.X - from.X), step.Y, point.Y - from.Y);
            // Out of the side of one and into the other's, never back.
            if (MathF.Abs(off) > Jog || along < -0.5f || ((i == first + 1 || i == last) && MathF.Abs(across) >= 0.5f))
                return null;
            previous = point;
        }
        return (upright, from, to);

        static bool Within(Vector2 point, (Vector2 Min, Vector2 Max) box) {
            return point.X > box.Min.X - 0.5f && point.X < box.Max.X + 0.5f && point.Y > box.Min.Y - 0.5f && point.Y < box.Max.Y + 0.5f;
        }
    }

    /// <summary>
    /// The labels' places: the middle of each route's longest run, or, where another link or label is on that, a place on the
    /// link's own part that is clear of every other link, box and label.
    /// </summary>
    /// <param name="routes">The routes, by edge.</param>
    /// <param name="sizes">Each edge's label, zero for none.</param>
    /// <param name="boxes">The boxes a label may not cover.</param>
    /// <param name="fromStart">Whether to look for an edge's own part from its start on, rather than from its end back.</param>
    /// <param name="set">Labels that have a place already, by edge.</param>
    /// <param name="tests">The work done.</param>
    internal static Vector2[] Place(List<List<Vector2>> routes, ReadOnlySpan<Vector2> sizes, List<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<bool> fromStart, ReadOnlySpan<Vector2?> set, out int tests) {
        var places = new Vector2[routes.Count];
        tests = 0;
        for (int e = 0; e < routes.Count; e++)
            places[e] = set[e] ?? PixelRouter.Middle(routes[e]);
        using var index = new Index(routes, sizes, boxes, places, placed: true);
        for (int e = 0; e < routes.Count; e++) {
            if (sizes[e] == Vector2.Zero || set[e] is not null || tests > MostTests || index.IsClear(e, places[e], sizes[e], Gap / 2, labels: true, ref tests, out _))
                continue;
            Vector2? own = Own(routes, index, sizes, e, fromStart[e], labels: true, ref tests);
            // Only another label is in the way, all along the link: aside, where there is room for both.
            if (own is null && index.IsClear(e, places[e], sizes[e], 0, labels: false, ref tests, out _) && !index.IsClear(e, places[e], sizes[e], 0, labels: true, ref tests, out _) && InnerRun(routes[e], out bool upright) is > 0 and int run
                && Aside(routes, index, sizes, e, run, upright, (Breadth(sizes[e], upright) / 2) + Gap, labels: true, ref tests)) {
                own = Own(routes, index, sizes, e, fromStart[e], labels: true, ref tests);
            }

            if (own is null)
                continue;
            places[e] = own.Value;
            index.SetLabel(e, own.Value, sizes[e]);
        }
        return places;
    }

    /// <summary>
    /// Moves an inner run of a labelled link aside where the link has no part of its own long enough for its label, because
    /// others run along all of it or right beside it: far enough that the label is off their lines, to the side where it crosses the fewest.
    /// </summary>
    /// <param name="routes">The routes, by edge.</param>
    /// <param name="sizes">Each edge's label, zero for none.</param>
    /// <param name="boxes">The boxes a run may not cross.</param>
    /// <param name="set">Labels that have a place already, by edge; their links stay.</param>
    /// <returns>The work done, in tests.</returns>
    internal static int Detach(List<List<Vector2>> routes, ReadOnlySpan<Vector2> sizes, List<(Vector2 Min, Vector2 Max)> boxes, ReadOnlySpan<Vector2?> set) {
        using var index = new Index(routes, sizes, boxes, places: [], placed: false);
        int tests = 0;
        for (int e = 0; e < routes.Count && tests < MostTests; e++) {
            List<Vector2> route = routes[e];
            if (sizes[e] == Vector2.Zero || set[e] is not null || route.Count < 4 || Own(routes, index, sizes, e, fromStart: false, labels: false, ref tests, firstPass: 1) is not null)
                continue;
            if (InnerRun(route, out bool upright) is not (> 0 and int run))
                continue;
            (Vector2 from, Vector2 to) = (route[run - 1], route[run]);
            // As wide as the widest label along it, so that neither label covers the other's line.
            if (!index.Shared(e, from, to, upright, Breadth(sizes[e], upright) / 2, Breadth(sizes[e], upright), ref tests, out float breadth))
                continue;
            Aside(routes, index, sizes, e, run, upright, (breadth / 2) + Gap, labels: false, ref tests);
        }
        return tests;
    }

    /// <summary>The longest run of a route between its first and its last, by its end, and whether it is upright; 0 when that slants or there is none.</summary>
    private static int InnerRun(List<Vector2> route, out bool upright) {
        upright = false;
        if (route.Count < 4)
            return 0;
        int run = 2;
        for (int i = 3; i < route.Count - 1; i++) {
            if (Vector2.DistanceSquared(route[i - 1], route[i]) > Vector2.DistanceSquared(route[run - 1], route[run]))
                run = i;
        }

        (Vector2 from, Vector2 to) = (route[run - 1], route[run]);
        upright = MathF.Abs(from.X - to.X) < 0.5f;
        return upright || MathF.Abs(from.Y - to.Y) < 0.5f ? run : 0;
    }

    /// <summary>
    /// Moves an inner run aside to where its link has a part of its own for its label, up to <see cref="MostLanes"/> steps of
    /// <paramref name="lane"/>: the nearest, to the side where it crosses the fewest links, through no box. False when there is none.
    /// With <paramref name="labels"/> the place is clear of the other labels too.
    /// </summary>
    private static bool Aside(List<List<Vector2>> routes, Index index, ReadOnlySpan<Vector2> sizes, int e, int run, bool upright, float lane, bool labels, ref int tests) {
        WorkWatch.Check();
        List<Vector2> route = routes[e];
        int fewest = MostTries;
        float best = 0;
        for (int step = 1; step <= MostLanes && best == 0; step++) {
            foreach (float side in (ReadOnlySpan<float>)[-1, 1]) {
                float shift = side * step * lane;
                Move(shift);
                int crossings = 0;
                bool clear = Own(routes, index, sizes, e, fromStart: false, labels, ref tests, firstPass: 1) is not null;
                for (int i = run - 1; i <= run + 1 && clear; i++) {
                    clear = !index.Boxed(route[i - 1], route[i], ref tests);
                    crossings += clear ? index.Crossings(e, route[i - 1], route[i], fewest - crossings, ref tests) : 0;
                }
                Move(-shift);
                if (clear && (best == 0 || crossings < fewest))
                    (fewest, best) = (crossings, shift);
            }
        }
        // Only a move that stays goes into the index: a link is never tested against its own runs.
        if (best == 0)
            return false;
        Move(best);
        index.SetLink(e, route);
        return true;

        void Move(float shift) {
            Vector2 by = upright ? new(shift, 0) : new(0, shift);
            route[run - 1] += by;
            route[run] += by;
        }
    }

    /// <summary>
    /// Another place for a label that would stand on another link's line: on its own link's part, clear of the boxes and of the
    /// labels placed so far, or <paramref name="at"/> again when that is clear or there is none.
    /// </summary>
    internal static Vector2 Elsewhere(List<List<Vector2>> routes, Index index, ReadOnlySpan<Vector2> sizes, int e, Vector2 at, ref int tests) =>
        tests > MostTests || index.OffLinks(e, at, sizes[e], ref tests, out _) ? at : Own(routes, index, sizes, e, fromStart: false, labels: true, ref tests) ?? at;

    /// <summary>
    /// A place for an edge's label on the edge's own part: from the middle of each run outward, first with room to its turns
    /// and heads, then wherever it fits. Without <paramref name="labels"/> other labels are not in the way;
    /// from <paramref name="firstPass"/> 1 on, only whether it fits counts. Null for none.
    /// </summary>
    private static Vector2? Own(List<List<Vector2>> routes, Index index, ReadOnlySpan<Vector2> sizes, int e, bool fromStart, bool labels, ref int tests, int firstPass = 0) {
        WorkWatch.Check();
        const float Step = 8;
        List<Vector2> route = routes[e];
        for (int pass = firstPass; pass < 2; pass++) {
            for (int i = 1; i < route.Count; i++) {
                int run = fromStart ? i : route.Count - i;
                Vector2 from = route[run - 1], way = route[run] - from;
                float length = way.Length();
                if (length < 1)
                    continue;
                way /= length;
                bool square = way.X == 0 || way.Y == 0;
                float half = ((MathF.Abs(way.X) * sizes[e].X) + (MathF.Abs(way.Y) * sizes[e].Y)) / 2;
                float low = half + (pass > 0 ? 1 : run == 1 ? Head : Gap), high = length - half - (pass > 0 ? 1 : run == route.Count - 1 ? Head : Gap);
                float middle = (low + high) / 2;
                if (high < low)
                    continue;
                // Steps outward either way, the nearer first; past what is in the way, however long that is.
                int most = (int)((middle - low) / Step), onward = 0, back = 0;
                for (int tries = 0; Math.Min(onward, back) <= most && tries < MostTries && tests <= MostTests; tries++) {
                    int side = onward <= back ? 1 : -1, step = side > 0 ? onward : back;
                    Vector2 at = from + (way * (middle + (step * Step * side)));
                    if (index.IsClear(e, at, sizes[e], pass > 0 ? 0 : Gap / 2, labels, ref tests, out (Vector2 Min, Vector2 Max)? block))
                        return at;
                    int next = step + 1;
                    if (square && block is { } it) {
                        float one = Vector2.Dot(it.Min - from, way), other = Vector2.Dot(it.Max - from, way);
                        float past = side > 0 ? MathF.Max(one, other) + half - middle : middle - MathF.Min(one, other) + half;
                        next = Math.Max(next, (int)MathF.Min(past / Step, most + 1));
                    }
                    if (side > 0)
                        onward = next;
                    else
                        back = next;
                }
            }
        }
        return null;
    }
}
