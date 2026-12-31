using System.Numerics;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>Where the labels of links between lanes stand: as Mermaid 13 puts them, but for one that would not be read or not be seen to be its link's.</summary>
internal static class LaneLabels {
    /// <summary>
    /// Moves labels that would cover each other apart along their links, each by half; where that is not free, the later one goes to
    /// a clear place on its own link, or else beside it, if there is one. So does one that covers a box or a title, or does not touch its link. Labels marked in <paramref name="own"/> are left out, and
    /// <paramref name="obstacles"/> gives what a label may not cover besides, when <paramref name="boxes"/> does not yet.
    /// </summary>
    internal static void Part(LayeredGraph graph, List<List<Vector2>> routes, Vector2[] places, Vector2[] sizes, bool[]? own,
        List<(Vector2 Min, Vector2 Max)>? boxes, Func<List<(Vector2 Min, Vector2 Max)>> obstacles) {
        Vector2?[]? set = null;
        for (int e = 0; e < places.Length && !LaneWork.IsDrained; e++) {
            if (sizes[e] == Vector2.Zero || (own is not null && own[e]) || graph.Edges[e].From == graph.Edges[e].To)
                continue;
            boxes ??= obstacles();
            if (!Touches(routes[e], places[e], sizes[e]) || CoversBox(places[e], sizes[e], boxes)) {
                set ??= Array.ConvertAll(places, static at => (Vector2?)at);
                set[e] = null;
            }
        }
        for (int e = 0; e < places.Length && !LaneWork.IsDrained; e++) {
            if (sizes[e] == Vector2.Zero || (own is not null && own[e]) || (set is not null && set[e] is null))
                continue;
            LaneWork.Spend(e);
            for (int other = 0; other < e; other++) {
                if (!Cover(places[e], places[other], sizes[e], sizes[other]) || (set is not null && set[other] is null))
                    continue;
                boxes ??= obstacles();
                if (MoveApart(routes, places, sizes, boxes, e, other)) {
                    if (set is not null)
                        (set[e], set[other]) = (places[e], places[other]);
                    continue;
                }
                set ??= Array.ConvertAll(places, static at => (Vector2?)at);
                set[e] = null;
                break;
            }
        }
        if (set is null || LaneWork.IsDrained)
            return;
        Vector2[] moved = LinkLabels.Place(routes, sizes, boxes!, new bool[places.Length], set, out int tests);
        LaneWork.Spend(tests);
        for (int e = 0; e < places.Length && !LaneWork.IsDrained; e++) {
            if (set[e] is null && Touches(routes[e], moved[e], sizes[e])) {
                (Vector2 was, places[e]) = (places[e], moved[e]);
                if (IsFree(places, sizes, boxes!, e, e) || MakesRoom(routes, places, sizes, boxes!, e))
                    continue;
                places[e] = was;
                bool touches = Touches(routes[e], was, sizes[e]);
                if (touches && IsFree(places, sizes, boxes!, e, e))
                    continue;
                if (OnBothSides(routes, places, sizes, boxes!, e, moved[e], IsUpright(routes[e], moved[e])) is { } free)
                    places[e] = free;
                else if (touches)
                    GiveWay(e);
                else
                    BesideRun(e);
            }
            else if (set[e] is null && !Touches(routes[e], places[e], sizes[e])) {
                BesideRun(e);
            }
        }

        // No place on its link: beside it is nearer than wherever the layout left it. A label in the way there goes beside its own.
        void BesideRun(int e) {
            if (LongestRun(routes[e]) is not { } on)
                return;
            bool upright = IsUpright(routes[e], on);
            if (OnBothSides(routes, places, sizes, boxes!, e, on, upright) is { } free) {
                places[e] = free;
                return;
            }
            Vector2 was = places[e], step = StepBeside(sizes[e], upright);
            // The side with no line under it first.
            if (!CrossesNone(routes, on + step, sizes[e]) && CrossesNone(routes, on - step, sizes[e]))
                step = -step;
            for (int side = 1; side >= -1; side -= 2) {
                places[e] = on + (step * side);
                if (CoversBox(places[e], sizes[e], boxes!))
                    continue;
                GiveWay(e);
                if (IsFree(places, sizes, boxes!, e, e))
                    return;
            }
            places[e] = was;
        }

        static Vector2? LongestRun(List<Vector2> route) {
            (Vector2? middle, float most) = (null, 0);
            for (int i = 1; i < route.Count; i++) {
                if (Vector2.Distance(route[i - 1], route[i]) is var length && length > most)
                    (middle, most) = ((route[i - 1] + route[i]) / 2, length);
            }

            return middle;
        }

        // Where a label cannot leave the one it covers, that one goes beside its own link.
        void GiveWay(int e) {
            LaneWork.Spend(places.Length);
            for (int other = 0; other < places.Length; other++) {
                if (other != e && !(own is not null && own[other]) && graph.Edges[other].From != graph.Edges[other].To && Cover(places[e], places[other], sizes[e], sizes[other]))
                    places[other] = OnBothSides(routes, places, sizes, boxes!, other, places[other], IsUpright(routes[other], places[other])) ?? places[other];
            }
        }
    }

    /// <summary>How much of a line shows at each end of its label besides its head, and a head's length and gap.</summary>
    internal const float Head = 12;
    private const float Shown = 8;
    /// <summary>What stays clear between a line and the label beside it.</summary>
    private const float BesideGap = 8;

    /// <summary>
    /// Sets a label that would leave too little of its line to see beside it, where Mermaid 13 covers the line and its head: above
    /// or below a level line, right or left of an upright one, where it covers no box, title or label and, if it can be, no line.
    /// Labels marked in <paramref name="own"/> were given room on their links, and need less.
    /// </summary>
    internal static void Beside(LayeredGraph graph, List<List<Vector2>> routes, Vector2[] places, Vector2[] sizes, bool[]? own,
        List<(Vector2 Min, Vector2 Max)>? boxes, Func<List<(Vector2 Min, Vector2 Max)>> obstacles) {
        for (int e = 0; e < places.Length && !LaneWork.IsDrained; e++) {
            if (sizes[e] == Vector2.Zero || graph.Edges[e].From == graph.Edges[e].To || !Hides(routes[e], places[e], sizes[e], Needs(e, graph.Edges[e].TailMark), Needs(e, graph.Edges[e].HeadMark), out bool upright, out Vector2 on))
                continue;
            boxes ??= obstacles();
            places[e] = OnBothSides(routes, places, sizes, boxes, e, on, upright) ?? places[e];
        }

        float Needs(int e, float mark) {
            return own is not null && own[e] ? MathF.Min(Head, mark) + (Shown / 4) : mark + Shown;
        }
    }

    /// <summary>How far a label stays off a box, as in Mermaid 13 (<c>LabelRoom</c>): closer, their borders seem to touch. And how far off a lane's or group's border it is still on it.</summary>
    private const float OffBox = 3, OffBorder = 1.5f;
    /// <summary>The most links by links looked at, how far apart the places tried on a run are, and how far off a label on its own line the other links' lines stay.</summary>
    private const int MostLabelled = 4_000_000, Step = 2, OffLine = 4;

    /// <summary>
    /// Moves a label off the line of another link, whose it would seem to be: to a place on its own link where it lies on no other
    /// line, or else beside its link, where its own line is the nearest. It stays where there is no such place. One that leaves the
    /// groups' borders alone goes before one on a border. So does one that touches a box or a title. A label on the border of a lane or group moves along its link
    /// to such a place too, as far off the border as off a line, and so does one over a turn of its link or beside it, to a straight
    /// stretch of the link that is clear; the one over a turn even to one on a border.
    /// </summary>
    internal static void OffOthers(LayeredGraph graph, LaneDrawing lanes, Vector2[] places, Vector2[] sizes, Func<List<(Vector2 Min, Vector2 Max)>> obstacles) {
        if ((long)places.Length * places.Length > MostLabelled)
            return;
        List<List<Vector2>> routes = lanes.Routes;
        List<(Vector2 Min, Vector2 Max)>? boxes = null, frames = null;
        int on = 0;
        for (int e = 0; e < places.Length; e++) {
            if (LaneWork.IsSpent)
                return;
            if (sizes[e] == Vector2.Zero || graph.Edges[e].From == graph.Edges[e].To)
                continue;
            frames ??= LaneLayout.Frames(graph, lanes);
            LaneWork.Spend(frames.Count);
            // Not so close to a box or a title either that they touch.
            boxes ??= obstacles().ConvertAll(static box => (box.Min - new Vector2(OffBox), box.Max + new Vector2(OffBox)));
            Vector2 was = places[e], best = was, middle = Middle(routes[e], was);
            bool another = IsOnAnother(routes, e, was, sizes[e], -1, ref on) || CoversBox(was, sizes[e], boxes);
            bool onLine = IsOn(routes[e], was, sizes[e], 0), border = Borders(frames, was, sizes[e] + new Vector2(2 * OffBorder)) > 0;
            bool turn = !another && CoversTurn(routes[e], was, sizes[e]);
            if (!another && !border && onLine && !turn)
                continue;
            (int rank, float least) = (int.MaxValue, float.PositiveInfinity);
            for (int i = 1; i < routes[e].Count; i++) {
                (Vector2 a, Vector2 b) = (routes[e][i - 1], routes[e][i]);
                bool upright = a.X == b.X;
                Vector2 aside = upright ? new((sizes[e].X / 2) + BesideGap, 0) : new(0, (sizes[e].Y / 2) + BesideGap);
                int steps = Math.Clamp((int)(Vector2.Distance(a, b) / Step), 1, 200);
                // From the middle outward, so that of two places as far off the one nearer the middle of the run is taken.
                for (int s = 0; s <= steps; s++) {
                    Vector2 at = Between.Lerp(a, b, (((steps + 1) / 2) + ((s & 1) == 0 ? s / 2 : -(s + 1) / 2)) / (float)steps);
                    for (int side = 0; side < 3; side++) {
                        // On the other side of a border it could seem to be another's.
                        if (!another && side != 0 && (onLine || turn || !border))
                            continue;
                        places[e] = at + (side switch { 1 => -aside, 2 => aside, _ => Vector2.Zero });
                        // A clear stretch goes first however far off, then a place beside the line, one on a border, and one over a turn.
                        (int its, float off) = (side == 0 ? 0 : 1, Vector2.Distance(at, middle));
                        if (!IsBetter())
                            continue;
                        if (another || turn)
                            its += 2 * Borders(frames, places[e], sizes[e]);
                        else if (Borders(frames, places[e], sizes[e] + new Vector2(2 * OffLine)) > 0)
                            continue;
                        if (side == 0 && CoversTurn(routes[e], places[e], sizes[e] + new Vector2(2 * Shown))) {
                            if (!another)
                                continue;
                            its += 1000;
                        }
                        if (!IsBetter() || IsOnAnother(routes, e, places[e], sizes[e], side == 0 ? OffLine : BesideGap + 1, ref on) || !IsFree(places, sizes, boxes, e, e, OffBox)
                            || (side == 0 ? Hides(routes[e], places[e], sizes[e], graph.Edges[e].TailMark + Shown, graph.Edges[e].HeadMark + Shown, out _, out _) : IsOn(routes[e], places[e], sizes[e], 0))) {
                            continue;
                        }

                        (rank, least, best) = (its, off, places[e]);

                        bool IsBetter() {
                            return its < rank || (its == rank && off < least);
                        }
                    }
                }
            }
            places[e] = best;
        }

        static int Borders(List<(Vector2 Min, Vector2 Max)> frames, Vector2 at, Vector2 size) {
            int crossed = 0;
            (Vector2 low, Vector2 high) = (at - (size / 2), at + (size / 2));
            foreach ((Vector2 min, Vector2 max) in frames) {
                if (low.X < max.X && high.X > min.X && low.Y < max.Y && high.Y > min.Y && !(low.X >= min.X && high.X <= max.X && low.Y >= min.Y && high.Y <= max.Y))
                    crossed++;
            }

            return crossed;
        }

        // The middle of the run a label is on or beside.
        static Vector2 Middle(List<Vector2> route, Vector2 at) {
            (Vector2 middle, float near) = (at, float.PositiveInfinity);
            for (int i = 1; i < route.Count; i++) {
                if (Vector2.Distance(at, Vector2.Clamp(at, Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]))) is var off && off < near)
                    (middle, near) = ((route[i - 1] + route[i]) / 2, off);
            }

            return middle;
        }
    }

    /// <summary>Whether a line of another link runs through a label, or closer by it than <paramref name="off"/>. The link found last is tried first: it lies in the way of the next place too, as a rule.</summary>
    private static bool IsOnAnother(List<List<Vector2>> routes, int label, Vector2 at, Vector2 size, float off, ref int last) {
        if (last != label && IsOn(routes[last], at, size, off))
            return true;
        for (int e = 0; e < routes.Count; e++) {
            if (e != label && e != last && IsOn(routes[e], at, size, off)) {
                last = e;
                return true;
            }
        }

        return false;
    }

    private static bool IsOn(List<Vector2> route, Vector2 at, Vector2 size, float off) {
        Vector2 half = (size / 2) + new Vector2(off);
        (Vector2 low, Vector2 high) = (at - half, at + half);
        LaneWork.Spend(route.Count);
        for (int i = 1; i < route.Count; i++) {
            (Vector2 from, Vector2 to) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            if (from.X < high.X && to.X > low.X && from.Y < high.Y && to.Y > low.Y)
                return true;
        }
        return false;
    }

    /// <summary>
    /// A clear place for a label beside its link at a point of it: above or right, or else below or left; null for none. One where
    /// it covers no line goes before one where it does.
    /// </summary>
    private static Vector2? OnBothSides(List<List<Vector2>> routes, Vector2[] places, Vector2[] sizes, List<(Vector2 Min, Vector2 Max)> boxes, int e, Vector2 on, bool upright) {
        Vector2 was = places[e], step = StepBeside(sizes[e], upright);
        Vector2? free = null;
        for (int side = 1; side >= -1; side -= 2) {
            places[e] = on + (step * side);
            if (!IsFree(places, sizes, boxes, e, e))
                continue;
            free ??= places[e];
            if (CrossesNone(routes, places[e], sizes[e])) {
                free = places[e];
                break;
            }
        }
        places[e] = was;
        return free;
    }

    /// <summary>From a line to the middle of a label right of it or above it.</summary>
    internal static Vector2 StepBeside(Vector2 size, bool upright) => upright ? new((size.X / 2) + BesideGap, 0) : new(0, -(size.Y / 2) - BesideGap);

    /// <summary>Moves a label and the first one it covers apart, where that leaves both clear.</summary>
    private static bool MakesRoom(List<List<Vector2>> routes, Vector2[] places, Vector2[] sizes, List<(Vector2 Min, Vector2 Max)> boxes, int e) {
        LaneWork.Spend(places.Length);
        for (int other = 0; other < places.Length; other++) {
            if (other != e && Cover(places[e], places[other], sizes[e], sizes[other]))
                return MoveApart(routes, places, sizes, boxes, e, other);
        }

        return false;
    }

    private static bool IsUpright(List<Vector2> route, Vector2 at) {
        for (int i = 1; i < route.Count; i++) {
            (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            if (high.X - low.X < 0.01f && MathF.Abs(low.X - at.X) < 0.5f && at.Y >= low.Y && at.Y <= high.Y)
                return true;
        }
        return false;
    }

    internal static bool Touches(List<Vector2> route, Vector2 at, Vector2 size) {
        (Vector2 min, Vector2 max) = (at - (size / 2), at + (size / 2));
        LaneWork.Spend(route.Count);
        for (int i = 1; i < route.Count; i++) {
            (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            if (low.X <= max.X && high.X >= min.X && low.Y <= max.Y && high.Y >= min.Y)
                return true;
        }
        return false;
    }

    private static bool CoversBox(Vector2 at, Vector2 size, List<(Vector2 Min, Vector2 Max)> boxes) {
        LaneWork.Spend(boxes.Count);
        foreach ((Vector2 min, Vector2 max) in boxes) {
            if (Cover(at, (min + max) / 2, size, max - min))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a label leaves less than <paramref name="tail"/> of its line at its start, or than <paramref name="head"/> at its end, the way of the run it is on, and the middle of
    /// what it covers there.
    /// </summary>
    private static bool Hides(List<Vector2> route, Vector2 at, Vector2 size, float tail, float head, out bool upright, out Vector2 on) {
        (upright, on) = (false, at);
        (Vector2 low, Vector2 high) = (at - (size / 2), at + (size / 2));
        float length = 0, first = -1, last = 0, most = 0;
        for (int i = 1; i < route.Count; i++) {
            (Vector2 a, Vector2 b) = (route[i - 1], route[i]);
            float leg = Vector2.Distance(a, b);
            (Vector2 from, Vector2 to) = (Vector2.Clamp(a, low, high), Vector2.Clamp(b, low, high));
            bool stands = MathF.Abs(a.X - b.X) < 0.01f;
            // A straight leg is in the label from where it is held to the label's box to where it is let go.
            if (stands ? a.X > low.X && a.X < high.X : a.Y > low.Y && a.Y < high.Y && MathF.Abs(a.Y - b.Y) < 0.01f) {
                float covered = Vector2.Distance(from, to);
                if (covered > 0) {
                    if (first < 0)
                        first = length + Vector2.Distance(a, from);
                    last = length + Vector2.Distance(a, to);
                    if (covered > most)
                        (most, upright, on) = (covered, stands, (from + to) / 2);
                }
            }
            length += leg;
        }
        return first >= 0 && (first < tail || length - last < head);
    }

    /// <summary>Whether a label lies over a turn of its own link, which it would hide.</summary>
    private static bool CoversTurn(List<Vector2> route, Vector2 at, Vector2 size) {
        LaneWork.Spend(route.Count);
        for (int i = 1; i < route.Count - 1; i++) {
            if (Vector2.Abs(route[i] - at) is var off && off.X < size.X / 2 && off.Y < size.Y / 2 && (route[i] - route[i - 1], route[i + 1] - route[i]) is var (before, after)
                && MathF.Abs((before.X * after.Y) - (before.Y * after.X)) > 0.5f) {
                return true;
            }
        }

        return false;
    }

    private static bool CrossesNone(List<List<Vector2>> routes, Vector2 at, Vector2 size) {
        foreach (List<Vector2> route in routes) {
            if (IsOn(route, at, size, 0))
                return false;
        }

        return true;
    }

    internal static bool Cover(Vector2 at, Vector2 other, Vector2 size, Vector2 its) {
        Vector2 apart = Vector2.Abs(at - other) - ((size + its) / 2);
        return its != Vector2.Zero && apart.X < 0 && apart.Y < 0;
    }

    /// <summary>Whether a label covers no box and no label but <paramref name="but"/>, or comes closer to one of these than <paramref name="off"/>.</summary>
    internal static bool IsFree(Vector2[] places, Vector2[] sizes, List<(Vector2 Min, Vector2 Max)> boxes, int label, int but, float off = 0) {
        LaneWork.Spend(places.Length + boxes.Count);
        for (int other = 0; other < places.Length; other++) {
            if (other != label && other != but && Cover(places[label], places[other], sizes[label] + new Vector2(2 * off), sizes[other]))
                return false;
        }

        foreach ((Vector2 min, Vector2 max) in boxes) {
            if (Cover(places[label], (min + max) / 2, sizes[label], max - min))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Moves two labels that cover each other apart by the same length, along runs that lie the same way: each back from its
    /// arrowhead where the links run against each other. Neither may leave its run, or reach a node, a title or another label.
    /// </summary>
    private static bool MoveApart(List<List<Vector2>> routes, Vector2[] places, Vector2[] sizes, List<(Vector2 Min, Vector2 Max)> boxes, int e, int other) {
        const float Between = 4;
        if (RunAt(routes[e], places[e], sizes[e]) is not { } run || RunAt(routes[other], places[other], sizes[other]) is not { } its)
            return false;
        bool upright = run.From.X == run.To.X;
        if (upright ? its.From.X != its.To.X : run.From.Y != run.To.Y || its.From.Y != its.To.Y)
            return false;
        Vector2 axis = upright ? Vector2.UnitY : Vector2.UnitX, way = Vector2.Dot(run.To - run.From, axis) < 0 ? -axis : axis;
        float needs = (Vector2.Dot(sizes[e] + sizes[other], axis) / 2) + Between, apart = Vector2.Dot(places[e] - places[other], way);
        (Vector2 at, Vector2 was) = (places[e], places[other]);
        for (int side = -1; side <= 1; side += 2) {
            Vector2 half = way * (side * (needs - (side * apart)) / 2);
            (places[e], places[other]) = (at + half, was - half);
            if (IsOn(run, places[e], sizes[e]) && IsOn(its, places[other], sizes[other]) && IsFree(places, sizes, boxes, e, other) && IsFree(places, sizes, boxes, other, e))
                return true;
        }
        (places[e], places[other]) = (at, was);
        return false;

        // The run a label is on, which need not go through its middle.
        static (Vector2 From, Vector2 To)? RunAt(List<Vector2> route, Vector2 at, Vector2 size) {
            for (int i = 1; i < route.Count; i++) {
                if ((route[i - 1].X == route[i].X || route[i - 1].Y == route[i].Y) && IsOn((route[i - 1], route[i]), at, size))
                    return (route[i - 1], route[i]);
            }

            return null;
        }

        static bool IsOn((Vector2 From, Vector2 To) run, Vector2 at, Vector2 size) {
            Vector2 low = Vector2.Min(run.From, run.To), high = Vector2.Max(run.From, run.To), half = size / 2;
            return low.X == high.X ? MathF.Abs(at.X - low.X) < half.X && at.Y - half.Y >= low.Y && at.Y + half.Y <= high.Y
                : MathF.Abs(at.Y - low.Y) < half.Y && at.X - half.X >= low.X && at.X + half.X <= high.X;
        }
    }
}
