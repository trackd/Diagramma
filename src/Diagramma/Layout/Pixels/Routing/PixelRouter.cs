using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// Finds right-angled routes around boxes: a shortest path over the lines beside every box, where a bend and running along an
/// earlier route cost extra. For layouts that place boxes themselves (block, architecture).
/// </summary>
internal sealed partial class PixelRouter {
    /// <summary>How far routes keep from boxes; the space between boxes should be at least twice this.</summary>
    internal const float Clear = 10;
    private const float Bend = 24, Shared = 40;
    /// <summary>The states a search takes before it leaves out those that cannot be on the best route.</summary>
    private const int Short = 1_000;

    /// <summary>Costs crossings of earlier routes, and running along one far more, as Mermaid 13 routes a YAML reference (diagram-json/src/layout/alias-route.ts).</summary>
    internal bool Apart {
        init {
            _crossing = value ? 60 : 0;
            _shared = value ? 400 : Shared;
        }
    }
    private readonly float _crossing, _shared = Shared;
    /// <summary>What the searches of this render may still take, shared by all its routers; null for no bound but each search's own.</summary>
    internal SearchWork? Work { get; init; }

    /// <summary>
    /// The search steps one render may take, over every router and every edge, counted rather than timed so that a drawing is the
    /// same on every machine (as <see cref="GraphLayout.Router.RenderSteps"/> does for text): a state the search takes is one,
    /// and marking a grid or reading the boxes beside a step counts for the steps it takes as long as. Under a
    /// <see cref="SecurityProfile"/> with a <see cref="SecurityProfile.Deadline"/> it is the same share of the whole as there.
    /// A type whose searches are quicker, on smaller grids, may take more than one <paramref name="share"/>.
    /// </summary>
    internal sealed class SearchWork(int share = 1) {
        internal const long RenderSteps = 6_500_000;
        private long _left = Limit * share;

        /// <summary>The steps of this thread's last render that counted them, for tests.</summary>
        [ThreadStatic]
        internal static long t_taken;

        internal static long Limit => RenderSteps / 1000 * GraphLayout.Router.RenderLimit / (GraphLayout.Router.RenderSteps / 1000);
        internal long Left {
            get => _left;
            set => t_taken = (Limit * share) - (_left = Math.Max(0, value));
        }
        internal bool Spent => _left <= 0;
    }

    private readonly List<(Vector2 Min, Vector2 Max)> _boxes = [];
    private readonly List<(Vector2 Min, Vector2 Max)> _areas = [];
    private readonly List<(Vector2 From, Vector2 To)> _used = [];

    /// <summary>A group: routes that neither start nor end in it rather go around it.</summary>
    internal void AddArea(Vector2 min, Vector2 max) => _areas.Add((min, max));

    internal void AddBox(Vector2 min, Vector2 max) => _boxes.Add((min, max));

    /// <summary>A route found elsewhere, for later ones to rather not run along.</summary>
    internal void AddRoute(ReadOnlySpan<Vector2> route) {
        for (int i = 1; i < route.Length; i++)
            _used.Add((route[i - 1], route[i]));
    }

    /// <summary>Forgets every route found or added, but keeps the boxes and what is known about them.</summary>
    internal void ForgetRoutes() {
        _used.Clear();
        if (t_search is { } scratch && scratch.Owner == _id)
            scratch.Used.Reset();
    }

    /// <summary>A clear direct connector between shapes whose outlines have already been clipped.</summary>
    internal List<Vector2>? Straight(Vector2 start, Vector2 end, (Vector2 Min, Vector2 Max) from, (Vector2 Min, Vector2 Max) to) {
        foreach ((Vector2 Min, Vector2 Max) box in _boxes) {
            if (box != from && box != to && PixelRoutes.Crosses(start, end, box.Min, box.Max))
                return null;
        }

        foreach ((Vector2 Min, Vector2 Max) area in _areas) {
            if (!Holds(area, start) && !Holds(area, end) && PixelRoutes.Crosses(start, end, area.Min, area.Max))
                return null;
        }
        // The grid's sharing costs describe horizontal/vertical runs only.
        if (MathF.Abs(start.X - end.X) < 0.01f || MathF.Abs(start.Y - end.Y) < 0.01f)
            _used.Add((start, end));
        return [start, end];

        static bool Holds((Vector2 Min, Vector2 Max) box, Vector2 point) {
            return point.X >= box.Min.X && point.X <= box.Max.X && point.Y >= box.Min.Y && point.Y <= box.Max.Y;
        }
    }

    /// <summary>
    /// The route from a point on a box's border, leaving in <paramref name="leave"/>'s direction, to one entered against
    /// <paramref name="arrive"/> (both point away from their boxes). Two points when there is no way around.
    /// </summary>
    internal List<Vector2> Route(Vector2 start, Vector2 leave, Vector2 end, Vector2 arrive) {
        TryRoute(start, leave, end, arrive, Clear, out List<Vector2> route);
        return route;
    }

    internal bool TryRoute(Vector2 start, Vector2 leave, Vector2 end, Vector2 arrive, float clearance, out List<Vector2> result,
        (Vector2 Min, Vector2 Max)? bounds = null) {
        WorkWatch.Check();
        Vector2 delta = end - start;
        if (leave == -arrive && Vector2.Dot(delta, leave) > 0 && delta.LengthSquared() < clearance * clearance * 4
            && MathF.Abs((delta.X * leave.Y) - (delta.Y * leave.X)) < 0.01f
            && ClearShort(start, end, bounds)) {
            _used.Add((start, end));
            result = [start, end];
            return true;
        }
        if (Work is { Spent: true }) {
            result = [start, end];
            return false;
        }
        Vector2 from = start + (leave * clearance), to = end + (arrive * clearance);
        SearchScratch scratch = Scratch();
        LineSet set = Lines(scratch, clearance);
        int columns = Lines(set.X, from.X, to.X, clearance, ref scratch.Xs), rows = Lines(set.Y, from.Y, to.Y, clearance, ref scratch.Ys);
        float[] xs = scratch.Xs, ys = scratch.Ys;
        if (bounds is { } limit) {
            columns = Within(xs, columns, limit.Min.X, limit.Max.X);
            rows = Within(ys, rows, limit.Min.Y, limit.Max.Y);
            if (Array.IndexOf(xs, from.X, 0, columns) < 0 || Array.IndexOf(xs, to.X, 0, columns) < 0
                || Array.IndexOf(ys, from.Y, 0, rows) < 0 || Array.IndexOf(ys, to.Y, 0, rows) < 0) {
                result = [start, end];
                return false;
            }
        }
        long first = State(Array.IndexOf(xs, from.X, 0, columns), Array.IndexOf(ys, from.Y, 0, rows), Direction(leave));
        long goal = State(Array.IndexOf(xs, to.X, 0, columns), Array.IndexOf(ys, to.Y, 0, rows), 0) / 4, found = -1;
        int enter = Direction(-arrive);
        long State(int x, int y, int direction) {
            return (((y * (long)columns) + x) * 4) + direction;
        }

        // The cost of every state reached, and what every step right and every step down costs beyond its length, infinite where
        // a box is in the way: worked out as the search takes each step, until that has cost as much as marking the whole grid would.
        int cells = (int)Math.Min(int.MaxValue, (long)columns * rows);
        var table = StateTable.Rent((long)cells * 4, cells);
        // What the grid costs to mark, in steps of the search.
        // Among many runs that cost each step a look of its own, it is marked at once.
        long marking = !table.Dense ? long.MaxValue : _crossing > 0 ? 0 : (cells / 32) + _used.Count + _boxes.Count + _areas.Count, looked = 0;
        try {
            scratch.Steps.Clear();
            RouteQueue open = scratch.Open;
            open.Clear();
            table.Set(first, 0, -1);
            open.Enqueue(first, 0);
            bool narrow = (long)columns * rows <= int.MaxValue;
            int taken = 0;
            long left = Work is null ? long.MaxValue : Work.Left;
            while (left > 0 && open.TryDequeue(out long state, out float priority)) {
                left--;
                WorkWatch.Check(++taken);
                // A state is never negative, and its cell fits an int where the grid does: no 64-bit division in the loop.
                long cell = state >> 2;
                int direction = (int)(state & 3), y, x;
                if (narrow) {
                    y = (int)cell / columns;
                    x = (int)cell - (y * columns);
                }
                else {
                    (x, y) = ((int)(cell % columns), (int)(cell / columns));
                }

                var here = new Vector2(xs[x], ys[y]);
                float reached = table.Cost(state);
                if (cell == goal) {
                    if (direction == enter) {
                        found = state;
                        break;
                    }
                    // The final stub supplies movement after one bend, but cannot reverse the incoming segment.
                    if (direction != (enter + 2) % 4)
                        Relax(ref table, (goal * 4) + enter, reached + Bend, here);
                }
                if (priority > reached + Distance(here, to) + 0.01f)
                    continue;
                for (int turn = 0; turn < 4; turn++) {
                    if (turn == (direction + 2) % 4)
                        continue;
                    // A direction change includes movement. Turning twice in place would invent an arrival direction.
                    // Right, down, left, up.
                    bool down = (turn & 1) == 1;
                    int back = turn >> 1, nx = down ? x : x + 1 - (back * 2), ny = down ? y + 1 - (back * 2) : y;
                    if (unchecked((uint)nx >= (uint)columns || (uint)ny >= (uint)rows))
                        continue;
                    float extra = table.Dense ? Marked(ref table, down ? x : x - back, down ? y - back : y, down)
                        : Step(down ? x : x - back, down ? y - back : y, down);
                    if (!float.IsFinite(extra))
                        continue;
                    var next = new Vector2(xs[nx], ys[ny]);
                    Relax(ref table, State(nx, ny, turn), reached + Distance(here, next) + extra + (turn == direction ? 0 : Bend), next);
                }
                if (table.Count > MostStates)
                    break;

                void Relax(ref StateTable table, long next, float value, Vector2 at) {
                    if (value >= table.Cost(next) - 0.001f)
                        return;
                    // In a long search, a state no way on from which can be the best is left out: every step from there costs less
                    // after another way in. A short one keeps them, so that equal routes come out in the order they always did.
                    if (taken > Short) {
                        float one = table.Cost(next ^ 1), other = table.Cost(next ^ 3), back = table.Cost(next ^ 2);
                        if (MathF.Min(one, other) + Bend < value - 0.01f && MathF.Min(one, back + Bend) < value + Bend - 0.01f && MathF.Min(other, back + Bend) < value + Bend - 0.01f)
                            return;
                    }
                    table.Set(next, value, state);
                    open.Enqueue(next, value + Distance(at, to));
                }
            }
            Work?.Left = left;
            // The same on a grid of arrays: read there, once it is worked out or the whole grid is marked.
            float Marked(ref StateTable table, int sx, int sy, bool down) {
                int step = (down ? cells : 0) + (sy * columns) + sx;
                float extra = table.StepAt(step);
                if (!float.IsNaN(extra))
                    return extra;
                if (looked >= marking) {
                    Mark(xs, ys, columns, rows, table.MarkSteps(cells), cells, start, end, clearance);
                    left -= marking;
                    return table.StepAt(step);
                }
                extra = StepCost(scratch, xs, ys, sx, sy, down, start, end, clearance);
                int cost = 4 + (scratch.Looked / 4);
                looked += cost;
                left -= cost;
                return table.StepAt(step) = extra;
            }
            // A step's cost beyond its length, worked out the first time the search takes it.
            float Step(int sx, int sy, bool down) {
                long key = ((((long)sy * columns) + sx) * 2) + (down ? 1 : 0);
                if (!scratch.Steps.TryGetValue(key, out float extra)) {
                    extra = StepCost(scratch, xs, ys, sx, sy, down, start, end, clearance);
                    left -= 4 + (scratch.Looked / 4);
                    scratch.Steps.Add(key, extra);
                }
                return extra;
            }
            if (found < 0) {
                result = [start, end];
                return false;
            }
            var route = new List<Vector2> { end };
            for (long state = found; state >= 0; state = table.Before(state))
                Put(new(xs[(int)(state / 4 % columns)], ys[(int)(state / 4 / columns)]));
            Put(start);
            route.Reverse();
            for (int i = 1; i < route.Count; i++)
                _used.Add((route[i - 1], route[i]));
            result = route;
            return true;

            // Skips repeated points and points along a straight line.
            void Put(Vector2 point) {
                if (Vector2.DistanceSquared(route[^1], point) < 0.01f)
                    return;
                if (route.Count > 1 && Straight(route[^2], route[^1], point))
                    route[^1] = point;
                else
                    route.Add(point);
            }
        }
        finally {
            table.Return();
        }

        static int Within(float[] lines, int count, float min, float max) {
            int kept = 0;
            for (int i = 0; i < count; i++) {
                if (lines[i] >= min && lines[i] <= max)
                    lines[kept++] = lines[i];
            }

            return kept;
        }
    }

    private static bool Straight(Vector2 a, Vector2 b, Vector2 c) => Vector2.Dot(b - a, c - b) >= 0
        && ((MathF.Abs(a.X - b.X) < 0.01f && MathF.Abs(b.X - c.X) < 0.01f) || (MathF.Abs(a.Y - b.Y) < 0.01f && MathF.Abs(b.Y - c.Y) < 0.01f));

    private static float Distance(Vector2 a, Vector2 b) => MathF.Abs(a.X - b.X) + MathF.Abs(a.Y - b.Y);

    private static int Direction(Vector2 vector) => MathF.Abs(vector.X) > MathF.Abs(vector.Y) ? (vector.X > 0 ? 0 : 2) : vector.Y > 0 ? 1 : 3;

    private bool ClearShort(Vector2 start, Vector2 end, (Vector2 Min, Vector2 Max)? bounds) {
        if (bounds is { } limit && (Vector2.Clamp(start, limit.Min, limit.Max) != start || Vector2.Clamp(end, limit.Min, limit.Max) != end))
            return false;
        foreach ((Vector2 Min, Vector2 Max) box in _boxes) {
            if (PixelRoutes.Crosses(start, end, box.Min, box.Max))
                return false;
        }

        foreach ((Vector2 Min, Vector2 Max) area in _areas) {
            if (Vector2.Clamp(start, area.Min, area.Max) != start && Vector2.Clamp(end, area.Min, area.Max) != end
                && PixelRoutes.Crosses(start, end, area.Min, area.Max)) {
                return false;
            }
        }

        return true;
    }

    /// <summary>The middle of the longest stretch, where a label has most room.</summary>
    internal static Vector2 Middle(List<Vector2> route) {
        Vector2 best = route[0];
        float longest = -1;
        for (int i = 1; i < route.Count; i++) {
            float length = Vector2.Distance(route[i - 1], route[i]);
            if (length > longest)
                (longest, best) = (length, (route[i - 1] + route[i]) / 2);
        }
        return best;
    }

    /// <summary>What a head that <see cref="Draw(PixelSceneBuilder, List{Vector2}, EdgeMarker, EdgeMarker, int, float, bool, EdgeCurve?, List{Vector2}?, StrokePattern?, float, Hops?, DiagramTheme?, bool, int?)"/> puts at a route's end covers; null for none.</summary>
    internal static (Vector2 Min, Vector2 Max)? HeadBounds(EdgeMarker marker, Vector2 tip, Vector2 next, float width, DiagramTheme? heads) {
        if (marker == EdgeMarker.None || next == tip)
            return null;
        // How far it reaches back along the line, and to each side of it.
        (float length, float half) = (marker, heads) switch {
            (EdgeMarker.Circle, { Tokens.Heads: var h }) => (h.CircleGap + h.CircleSize, h.CircleSize / 2),
            (EdgeMarker.Cross, { Tokens.Heads: var h }) => (h.CrossGap + h.CrossSize + (h.CrossStroke / 2), (h.CrossSize + h.CrossStroke) / 2),
            (EdgeMarker.Arrow, { ArrowheadLength: > 0 }) => (heads.ArrowheadGap + heads.ArrowheadLength, heads.ArrowheadWidth / 2),
            (EdgeMarker.Circle, _) => (8.5f + (width / 2), 4 + (width / 2)),
            (EdgeMarker.Cross, _) => (10 + (width / 2), 4 + (width / 2)),
            _ => (9, 4),
        };
        Vector2 back = Vector2.Normalize(next - tip), foot = tip + (back * length), side = Vector2.Abs(new(back.Y, back.X)) * half;
        return (Vector2.Min(tip, foot) - side, Vector2.Max(tip, foot) + side);
    }

    /// <summary>Draws a route with rounded corners, and arrowheads at its ends.</summary>
    internal static void Draw(PixelSceneBuilder scene, List<Vector2> route, bool startArrow, bool endArrow, int color, float width, bool dotted, float cornerRadius = 6) =>
        Draw(scene, route, startArrow ? EdgeMarker.Arrow : EdgeMarker.None, endArrow ? EdgeMarker.Arrow : EdgeMarker.None, color, width, dotted, cornerRadius: cornerRadius);

    /// <summary>
    /// The same with a circle or a cross at either end. With <paramref name="roomyCorners"/> a corner takes all of a leg that no other
    /// corner shares, but for a short straight piece before a marker (Mermaid 13's shared/src/svg/route.ts); without, half of it.
    /// </summary>
    internal static void Draw(PixelSceneBuilder scene, List<Vector2> route, EdgeMarker start, EdgeMarker end, int color, float width, bool dotted, EdgeCurve? interpolation = null, List<Vector2>? drawn = null, StrokePattern? pattern = null, float cornerRadius = 6,
        Hops? hops = null, DiagramTheme? heads = null, bool roomyCorners = false, int? headFill = null) {
        WorkWatch.Check();
        const float Head = 9, Half = 4;
        Vector2[] points;
        // In lanes every step turns halfway.
        if (PixelEdges.IsStep(interpolation))
            interpolation = EdgeCurve.Step;
        if (interpolation == EdgeCurve.Step) {
            var stepped = new List<Vector2>();
            PixelEdges.Step(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route), stepped);
            points = [.. stepped];
        }
        else {
            points = [.. route];
        }

        (Vector2 tail, Vector2 tip) = (points[0], points[^1]);
        points[0] = Marker(start, points[0], points[1]);
        points[^1] = Marker(end, points[^1], points[^2]);
        (bool leads, bool arrives) = (points[0] != tail, points[^1] != tip);
        List<Vector2> curve = drawn ?? [];
        // A straight line that hops keeps its runs straight: corners of no radius, the runs drawn with their hops.
        if (hops is not null && interpolation == EdgeCurve.Linear)
            (interpolation, cornerRadius) = (null, 0);
        if (hops is not null && interpolation is EdgeCurve.Step or EdgeCurve.Basis)
            hops = null;
        if (interpolation is EdgeCurve.Linear or EdgeCurve.Step) {
            PixelEdges.Linear(points, curve);
        }
        else if (interpolation == EdgeCurve.Basis) {
            PixelEdges.Basis(points, curve);
        }
        else {
            curve.Clear();
            curve.Add(points[0]);
            for (int i = 1; i < points.Length; i++) {
                Vector2 corner = points[i];
                if (i + 1 == points.Length) {
                    To(corner, i - 1);
                    break;
                }
                float before = Vector2.Distance(points[i - 1], corner), after = Vector2.Distance(corner, points[i + 1]);
                float radius = MathF.Min(cornerRadius, roomyCorners ? MathF.Min(Room(before, i == 1, leads), Room(after, i + 2 == points.Length, arrives)) : MathF.Min(before, after) / 2);
                Vector2 into = corner + (Unit(points[i - 1] - corner) * radius), outOf = corner + (Unit(points[i + 1] - corner) * radius);
                To(into, i - 1);
                curve.AddRange((ReadOnlySpan<Vector2>)[Between.Lerp(into, corner, 0.55f), Between.Lerp(outOf, corner, 0.55f), outOf]);
            }
        }
        if (hops is { Gap: true, Breaks.Count: > 0 }) {
            // `gap`: the line breaks over each hop, so each piece between is stroked on its own.
            ReadOnlySpan<Vector2> all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(curve);
            int from = 0;
            foreach (int at in hops.Breaks) {
                scene.StrokeBezier(all[from..(at + 1)], color, width, dotted, pattern);
                from = at + 1;
            }
            scene.StrokeBezier(all[from..], color, width, dotted, pattern);
            hops.Breaks.Clear();
        }
        else {
            scene.StrokeBezier(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(curve), color, width, dotted, pattern);
        }

        static float Room(float leg, bool ends, bool marked) {
            const float Lead = 6;
            float lead = marked ? MathF.Min(Lead, leg / 4) : 0;
            return !ends ? leg / 2 : lead >= 1 ? leg - lead : leg;
        }

        void To(Vector2 end, int segment) {
            Vector2 start = curve[^1];
            if (hops is not null && hops.Found.TryGetValue((hops.Edge, segment), out List<LineHops.Hop>? found)) {
                // Hops on this run, measured from the route point it leaves; one cut off by a rounded corner is not drawn.
                Vector2 origin = route[segment], direction = Unit(route[segment + 1] - origin);
                Vector2 normal = new(direction.Y, -direction.X);
                if (MathF.Abs(direction.X) >= MathF.Abs(direction.Y) ? normal.Y > 0 : normal.X < 0)
                    normal = -normal;
                float first = Vector2.Dot(start - origin, direction), last = Vector2.Dot(end - origin, direction);
                const float Kappa = 0.55228475f;
                foreach (LineHops.Hop hop in found) {
                    if (hop.Distance - hop.HalfWidth < first || hop.Distance + hop.HalfWidth > last)
                        continue;
                    Vector2 center = origin + (direction * hop.Distance);
                    Vector2 before = center - (direction * hop.HalfWidth), after = center + (direction * hop.HalfWidth);
                    Straight(before);
                    if (hops.Gap) {
                        hops.Breaks.Add(curve.Count - 1);
                        curve.Add(after);
                        continue;
                    }
                    Vector2 top = center + (normal * hop.Height);
                    curve.AddRange((ReadOnlySpan<Vector2>)[before + (normal * (Kappa * hop.Height)), top - (direction * (Kappa * hop.HalfWidth)), top,
                        top + (direction * (Kappa * hop.HalfWidth)), after + (normal * (Kappa * hop.Height)), after]);
                }
            }
            Straight(end);
        }

        void Straight(Vector2 end) {
            Vector2 start = curve[^1];
            curve.AddRange((ReadOnlySpan<Vector2>)[Between.Lerp(start, end, 1 / 3f), Between.Lerp(start, end, 2 / 3f), end]);
        }

        Vector2 Marker(EdgeMarker marker, Vector2 tip, Vector2 next) {
            Vector2 back = Unit(next - tip), side = new(-back.Y, back.X);
            // A type whose ends take the theme's arrowhead variables hands its theme over.
            if (heads is not null && PixelEdges.ThemedTrim(marker, GraphDrawing.Arrowhead(heads), heads.Tokens.Heads) is { } trim) {
                PixelEdges.Mark(scene, marker, tip, back, headFill ?? color, width, GraphDrawing.Arrowhead(heads), heads: heads.Tokens.Heads);
                return tip + (back * trim);
            }
            switch (marker) {
                case EdgeMarker.None:
                    return tip;
                case EdgeMarker.Circle:
                    scene.StrokeEllipse(tip + (back * 4.5f), new(4), color, width);
                    return tip + (back * 8.5f);
                case EdgeMarker.Cross:
                    scene.StrokeLine(tip + (back * 2) + (side * Half), tip + (back * 10) - (side * Half), color, width);
                    scene.StrokeLine(tip + (back * 2) - (side * Half), tip + (back * 10) + (side * Half), color, width);
                    return tip;
            }
            scene.FillPolygon([tip, tip + (back * Head) + (side * Half), tip + (back * Head) - (side * Half)], color);
            return tip + (back * Head * 0.8f);
        }

        static Vector2 Unit(Vector2 vector) {
            return vector == Vector2.Zero ? vector : Vector2.Normalize(vector);
        }
    }
}
