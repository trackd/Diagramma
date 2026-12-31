using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Json;

// Mermaid 13's own layout of the tables (diagram-json layout/layout.ts, layout/align.ts and layout/alias-route.ts, and the edge
// ports of core/src/layout/layered/ports.ts): the layered engine holds each link at the row it leaves by, so the boxes stand in the
// order of their rows, and the boxes of a rank line up on the side their links come in by.
internal sealed partial class JsonLayout {
    /// <summary>Mermaid 13's <c>corner</c>, from the side of a box to the nearest line beside it (core/src/layout/units.ts).</summary>
    private const float RowCorner = 12;
    /// <summary>How often the boxes are placed again because one landed on the other side of the box it belongs to.</summary>
    private const int SideTries = 4;
    /// <summary>
    /// Past this many boxes and bends the boxes are placed again only once, and the placement with fewer rows on the wrong side stays:
    /// each takes a quarter of a second at the caps, and Mermaid 13 refuses such sources for their length.
    /// </summary>
    internal const int ManyPoints = 50_000;
    /// <summary>Another limit than <see cref="ManyPoints"/>, for tests.</summary>
    [ThreadStatic]
    internal static int? t_manyPoints;
    /// <summary>How often this thread's last drawing was placed, and how many rows it left on the wrong side (0 where that was not looked at) and its boxes and bends, for tests.</summary>
    [ThreadStatic]
    internal static (int Placed, int Wrong, int Points) t_placed;
    /// <summary>Between the ends of references into one box, and from its corners (layout/alias-ports.ts <c>PORT_GAP</c>, <c>PORT_MARGIN</c>).</summary>
    private const float ReferenceGap = 8;
    /// <summary>How near a reference may run beside another line (<c>LANE_CLEAR</c>).</summary>
    private const float ReferenceClear = 4;
    /// <summary>What running along another line counts for, against crossings and bends.</summary>
    private const float Beside = 1000;

    /// <summary>The references the search had no steps left for, which are drawn on a plain route.</summary>
    private List<int>? _plain;

    private bool IsReference((int From, int Row, int To) edge) => _boxes[edge.From].Rows[edge.Row].Value.Kind == JsonDatumKind.Alias;

    /// <summary>
    /// <see cref="ArrangeRows"/>, and with less room between the boxes, then from the top down, where that makes a page wider than the
    /// host's width narrower (core/src/layout/layered/index.ts).
    /// </summary>
    private bool FitRows(ref FlowDirection flow, in LayeredSpacing spacing) {
        if (!ArrangeRows(flow, spacing))
            return false;
        if (_chart.Options.Width is not { } available || _graph.Width <= available)
            return true;
        LayeredSpacing tight = spacing with { Node = spacing.Node * 0.5f, Rank = spacing.Rank * 0.75f };
        Narrow(flow, tight);
        if (flow is FlowDirection.Left or FlowDirection.Right && available < 640 && _graph.Width > available
            && (Narrow(FlowDirection.Down, spacing) | (_graph.Width > available && Narrow(FlowDirection.Down, tight)))) {
            flow = FlowDirection.Down;
        }

        return true;

        bool Narrow(FlowDirection direction, in LayeredSpacing candidate) {
            LayeredGraph wide = _graph;
            if (ArrangeRows(direction, candidate) && _graph.Width < wide.Width)
                return true;
            _graph = wide;
            return false;
        }
    }

    /// <summary>
    /// Places the boxes with the layered engine, each link held at its row. In a drawing that runs down or up the links leave by a
    /// box's sides, the rows furthest from the next rank furthest out and on the left where the box has links to more than one box. In
    /// one that runs across, a reference back to an earlier rank leaves by the side it faces and is led past the bottom of its box.
    /// </summary>
    private bool ArrangeRows(FlowDirection flow, in LayeredSpacing spacing) {
        bool down = flow is FlowDirection.Down or FlowDirection.Up;
        // As their boxes and rows come, which is the order the engine places them in.
        _edges.Sort();
        // Per link: whether it leaves by the left side, in a drawing that runs across by the side against the flow, and how far from the middle of its box.
        bool[] left = new bool[_edges.Count];
        float[] aside = new float[_edges.Count];
        int many = t_manyPoints ?? ManyPoints;
        LayeredGraph? kept = null;
        int fewest = 0;
        for (int again = 0; ; again++) {
            int? wrong = null;
            // Down or up the page the sides show before a line is routed.
            _graph = new LayeredGraph { Stepped = true, Leaves = down && again < SideTries ? Leaves : null };
            bool Leaves() {
                return (wrong = ChangeSides(flow, left)) > 0 && kept is null && _graph.Vertices <= many;
            }

            foreach (Box box in _boxes)
                _graph.AddNode(box.Width, box.Height);
            if (!down) {
                for (int e = 0; e < left.Length; e++) {
                    if (left[e]) {
                        Box box = _boxes[_edges[e].From];
                        _graph.SetSize(_edges[e].From, new(box.Width, box.Height + (RowCorner * 4)));
                    }
                }
            }
            else {
                for (int start = 0, end; start < _edges.Count; start = end) {
                    end = EndOfBox(start);
                    float room = HoldAside(start, end, flow == FlowDirection.Down, first: again == 0, left, aside);
                    Box box = _boxes[_edges[start].From];
                    _graph.SetSize(_edges[start].From, new(box.Width + (room * 2), box.Height));
                }
            }

            for (int e = 0; e < _edges.Count; e++) {
                (int from, int rowIndex, int to) = _edges[e];
                _graph.AddEdge(from, to);
                if (from == to)
                    continue;
                Row row = _boxes[from].Rows[rowIndex];
                _graph.HoldEnds(e, down ? aside[e] : left[e] ? (_boxes[from].Height / 2) + RowCorner : row.Top + (row.Height / 2) - (_boxes[from].Height / 2),
                    down ? 0 : (EntryHeight(_boxes[to]) - _boxes[to].Height) / 2);
            }
            if (!GraphEngines.Arrange(_graph, flow, spacing, _chart.Options))
                return false;
            if (again < SideTries || kept is not null)
                wrong ??= ChangeSides(flow, left);
            t_placed = (again + 1, wrong ?? 0, _graph.Vertices);
            if (kept is not null) {
                if (wrong > fewest) {
                    _graph = kept;
                    t_placed.Wrong = fewest;
                }
                break;
            }
            if (again == SideTries || wrong == 0)
                break;
            if (_graph.Vertices > many)
                (kept, fewest) = (_graph, wrong!.Value);
        }
        for (int i = 0; i < _boxes.Count; i++)
            _graph.SetSize(i, new(_boxes[i].Width, _boxes[i].Height));
        _graph.AlignRanks(flow);
        return true;
    }

    /// <summary>The end of the links that leave the same box as the one at <paramref name="start"/>.</summary>
    private int EndOfBox(int start) {
        int end = start + 1;
        while (end < _edges.Count && _edges[end].From == _edges[start].From)
            end++;
        return end;
    }

    /// <summary>Whether all links of a box go to one box; those back to itself, which stand beside it, count only <paramref name="withLoops"/>.</summary>
    private bool OneTarget(int start, int end, bool withLoops = false) {
        int only = -1;
        for (int e = start; e < end; e++) {
            int to = _edges[e].To;
            if (to == _edges[e].From && !withLoops)
                continue;
            if (only >= 0 && to != only)
                return false;
            only = to;
        }
        return true;
    }

    /// <summary>Gives the links of one box their places beside it, and returns the room they take on either side.</summary>
    private float HoldAside(int start, int end, bool down, bool first, bool[] left, float[] aside) {
        int from = _edges[start].From;
        if (first) {
            int rows = Rows(null), before = OneTarget(start, end) ? 0 : rows / 2;
            for (int e = start, row = -1, at = -1; e < end; e++) {
                if (_edges[e].To == from)
                    continue;
                if (_edges[e].Row != row)
                    (row, at) = (_edges[e].Row, at + 1);
                left[e] = (down ? at : rows - 1 - at) < before;
            }
        }
        float half = _boxes[from].Width / 2, room = 0;
        foreach (bool side in (ReadOnlySpan<bool>)[true, false]) {
            int rows = Rows(side);
            if (rows == 0)
                continue;
            for (int e = start, row = -1, at = -1; e < end; e++) {
                if (_edges[e].To == from || left[e] != side)
                    continue;
                if (_edges[e].Row != row)
                    (row, at) = (_edges[e].Row, at + 1);
                float reach = half + RowCorner + ((down ? rows - 1 - at : at) * OrthogonalRoutes.PortPitch);
                aside[e] = side ? -reach : reach;
            }
            room = MathF.Max(room, (RowCorner * 2) + ((rows - 1) * OrthogonalRoutes.PortPitch));
        }
        return room;

        // How many rows have links, on one side where it is given.
        int Rows(bool? side) {
            int count = 0;
            for (int e = start, row = -1; e < end; e++) {
                if (_edges[e].To != from && _edges[e].Row != row && (side is null || left[e] == side)) {
                    row = _edges[e].Row;
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>How many rows leave on the side their boxes are not on, on average; gives every link the side its row's boxes are on.</summary>
    private int ChangeSides(FlowDirection flow, bool[] left) {
        int changed = 0;
        for (int start = 0, end; start < _edges.Count; start = end) {
            end = EndOfBox(start);
            bool one = flow is FlowDirection.Down or FlowDirection.Up && OneTarget(start, end);
            for (int e = start, next; e < end; e = next) {
                bool wrong = false, side = (MiddleOfRow(e, out next) < _graph.Items[_edges[e].From].X) != (flow == FlowDirection.Left) && !one;
                for (int link = e; link < next; link++) {
                    if (_edges[link].To == _edges[link].From)
                        continue;
                    wrong |= left[link] != side;
                    left[link] = side;
                }
                changed += wrong ? 1 : 0;
            }
        }
        return changed;
    }

    /// <summary>The middle across the page of the boxes a row leads to; <paramref name="next"/> is the first link of the row after it.</summary>
    private float MiddleOfRow(int edge, out int next) {
        float sum = 0;
        for (next = edge; next < _edges.Count && _edges[next].From == _edges[edge].From && _edges[next].Row == _edges[edge].Row; next++)
            sum += _graph.Items[_edges[next].To].X;
        return sum / (next - edge);
    }

    /// <summary>
    /// The routes of the links as <see cref="ArrangeRows"/> placed them. A YAML reference keeps the engine's route where that joins its
    /// row and its place on the box it names without touching a box or running along another line; the others go round the boxes.
    /// </summary>
    private Vector2[][] RowRoutes(FlowDirection flow) {
        var routes = new Vector2[_edges.Count][];
        bool down = flow is FlowDirection.Down or FlowDirection.Up, references = false;
        for (int e = 0; e < routes.Length; e++) {
            routes[e] = down && _edges[e].From != _edges[e].To ? Led(e) : _graph.Route(e).ToArray();
            references |= IsReference(_edges[e]);
        }
        if (!references)
            return routes;
        var facing = new (Vector2 Start, Vector2 Leave)[routes.Length];
        for (int e = 0; e < routes.Length; e++) {
            if (IsReference(_edges[e]))
                facing[e] = Facing(e, flow);
        }

        float[] entries = Entries(routes, facing, flow);
        Vector2 arrive = flow switch {
            FlowDirection.Down => -Vector2.UnitY,
            FlowDirection.Up => Vector2.UnitY,
            FlowDirection.Left => Vector2.UnitX,
            _ => -Vector2.UnitX
        };
        var runs = new RouteRuns(routes, route => IsReference(_edges[route]));
        bool[] again = new bool[routes.Length], moved = new bool[routes.Length];
        for (int e = 0; e < routes.Length; e++) {
            if (IsReference(_edges[e])) {
                (Vector2 start, Vector2 leave, Vector2 end) = Ends(e);
                moved[e] = again[e] = _edges[e].From == _edges[e].To || !Joins(routes[e], start, leave, end, arrive) || !Clear(e);
            }
        }
        bool weighed = again.AsSpan().Count(true) <= MostWeighed;
        if (weighed && Searched() is { } searched)
            return searched;
        // Among many, crossings cost nothing: a search that weighs them looks through most of the grid.
        var router = new PixelRouter { Apart = weighed, Work = new() };
        foreach (LayeredGraph.Item item in _graph.Items)
            router.AddBox(new(item.Left, item.Top), new(item.Right, item.Bottom));
        // Where each is led once, the router goes on from the lines it has.
        if (!weighed)
            AddKept();
        // Each on a lane of its own round the boxes; then those that cross another once more, at other distances too, now that all have their place.
        for (int pass = 0, e = 0; pass < (weighed ? 2 : 1); (pass, e) = e + 1 < routes.Length ? (pass, e + 1) : (pass + 1, 0)) {
            if (!moved[e])
                continue;
            (Vector2 start, Vector2 leave, Vector2 end) = Ends(e);
            Vector2[]? best = pass == 0 ? null : routes[e];
            float least = best is null ? float.PositiveInfinity : Cost(best, e);
            again[e] = true;
            for (int attempt = 0; attempt < 5 && (best is null || (pass > 0 && least > best.Length)); attempt++) {
                float distance = attempt switch { 0 => RowCorner + 4 + (Lane(e) * ReferenceGap), 1 => RowCorner, 2 => RowCorner + 8, 3 => RowCorner + 16, _ => PixelRouter.Clear };
                if (weighed) {
                    router.ForgetRoutes();
                    AddKept();
                }
                if (!router.TryRoute(start, leave, end, arrive, distance, out List<Vector2> found))
                    continue;
                Vector2[] line = [.. found];
                float cost = weighed ? Cost(line, e) : 0;
                if (cost < least)
                    (best, least) = (line, cost);
            }
            // With the work of this drawing spent, the engine's own route stays.
            if (best is null && router.Work.Spent)
                (_plain ??= []).Add(e);
            routes[e] = best ?? routes[e];
            again[e] = false;
            if (!weighed && best is null)
                router.AddRoute(routes[e]);
        }
        return routes;

        // Mermaid 13's own search, each reference among the links, those that keep their route and those led before it; null where the
        // drawing is too large for it.
        Vector2[][]? Searched() {
            var boxes = new ReferenceGrid.Rectangle[_boxes.Count];
            for (int box = 0; box < boxes.Length; box++) {
                LayeredGraph.Item item = _graph.Items[box];
                boxes[box] = new(item.Left, item.Top, item.Right, item.Bottom);
            }
            var grid = new ReferenceGrid(boxes);
            for (int e = 0; e < routes.Length; e++) {
                if (!moved[e])
                    grid.Add(routes[e], IsReference(_edges[e]));
            }

            Vector2[][] all = [.. routes];
            int[] entered = new int[_boxes.Count];
            for (int e = 0; e < all.Length; e++) {
                if (!moved[e])
                    continue;
                (Vector2 start, Vector2 leave, Vector2 end) = Ends(e);
                if (grid.Route(start, leave, _edges[e].From, Lane(e), end, arrive, _edges[e].To, entered[_edges[e].To]++) is not { } line)
                    return null;
                grid.Add(line, reference: true);
                all[e] = line;
            }
            return all;
        }

        void AddKept() {
            for (int other = 0; other < routes.Length; other++) {
                if (!again[other])
                    router.AddRoute(routes[other]);
            }
        }

        // Which lane beside its box a reference turns on (`laneOrder`): of those that go up the highest is the nearest, then those that go down from the lowest on.
        int Lane(int e) {
            (Vector2 start, Vector2 leave, Vector2 end) = Ends(e);
            bool up = end.Y < start.Y;
            int lane = 0, first = e;
            while (first > 0 && _edges[first - 1].From == _edges[e].From)
                first--;
            for (int other = first; other < routes.Length && _edges[other].From == _edges[e].From; other++) {
                if (other == e || !IsReference(_edges[other]) || !moved[other])
                    continue;
                (Vector2 from, Vector2 side, Vector2 to) = Ends(other);
                if (side == leave && (to.Y < from.Y ? !up || from.Y < start.Y || (from.Y == start.Y && other < e) : !up && (from.Y > start.Y || (from.Y == start.Y && other < e))))
                    lane++;
            }
            return lane;
        }

        // Its bends and crossings, and foremost the lines it runs along.
        float Cost(Vector2[] line, int e) {
            float cost = line.Length;
            for (int other = 0; other < routes.Length; other++) {
                if (other == e || again[other])
                    continue;
                for (int i = 1; i < line.Length; i++) {
                    for (int j = 1; j < routes[other].Length; j++) {
                        cost += Along(line[i - 1], line[i], routes[other][j - 1], routes[other][j]) ? Beside
                            : Cross(line[i - 1], line[i], routes[other][j - 1], routes[other][j]) ? 3 : 0;
                    }
                }
            }
            return cost;
        }

        // From the row at the side of its box to where the engine held the line beside it (`lead`).
        Vector2[] Led(int e) {
            ReadOnlySpan<Vector2> route = _graph.Route(e);
            LayeredGraph.Item box = _graph.Items[_edges[e].From];
            Row row = _boxes[_edges[e].From].Rows[_edges[e].Row];
            float y = box.Top + row.Top + (row.Height / 2);
            return [new(route[0].X < box.X ? box.Left : box.Right, y), new(route[0].X, y), .. route[1..]];
        }

        (Vector2 Start, Vector2 Leave, Vector2 End) Ends(int e) {
            LayeredGraph.Item b = _graph.Items[_edges[e].To];
            (Vector2 start, Vector2 leave) = facing[e];
            return (start, leave, flow switch {
                FlowDirection.Down => new(b.Left + entries[e], b.Top),
                FlowDirection.Up => new(b.Left + entries[e], b.Bottom),
                FlowDirection.Left => new(b.Right, b.Top + entries[e]),
                _ => new(b.Left, b.Top + entries[e])
            });
        }
        // Clear of every box, and beside no line that is drawn already.
        bool Clear(int e) {
            Vector2[] route = routes[e];
            for (int i = 1; i < route.Length; i++) {
                for (int box = 0; box < _boxes.Count; box++) {
                    // Its first piece may touch its own box and its last the one it goes to, neither runs through.
                    bool touches = (i == 1 && box == _edges[e].From) || (i == route.Length - 1 && box == _edges[e].To);
                    Vector2 room = new(touches ? -0.5f : 0.5f);
                    LayeredGraph.Item item = _graph.Items[box];
                    if (PixelRoutes.Crosses(route[i - 1], route[i], new Vector2(item.Left, item.Top) - room, new Vector2(item.Right, item.Bottom) + room))
                        return false;
                }
                foreach (RouteRuns.Run run in runs.Beside(route[i - 1], route[i])) {
                    // References are looked at in order, so a later one does not count yet, nor one that is led anew.
                    if (run.Route != e && !(run.Reference && (run.Route > e || again[run.Route])) && Along(route[i - 1], route[i], run.From, run.To))
                        return false;
                }
            }
            return true;
        }
    }

    /// <summary>Where a reference leaves its row, on the side that faces its row's boxes (<c>facingSide</c>), and the way out.</summary>
    private (Vector2 Start, Vector2 Leave) Facing(int e, FlowDirection flow) {
        (int from, int rowIndex, _) = _edges[e];
        LayeredGraph.Item box = _graph.Items[from];
        Row row = _boxes[from].Rows[rowIndex];
        int first = e, start = e;
        while (first > 0 && _edges[first - 1].From == from && _edges[first - 1].Row == rowIndex)
            first--;
        while (start > 0 && _edges[start - 1].From == from)
            start--;
        float middle = MiddleOfRow(first, out _);
        // Where its boxes are in the middle, the way the drawing runs, or on the right.
        bool left = flow is FlowDirection.Down or FlowDirection.Up ? !OneTarget(start, EndOfBox(start), withLoops: true) && middle < box.X
            : MathF.Abs(middle - box.X) < 0.01f ? flow == FlowDirection.Left : middle < box.X;
        return (new(left ? box.Left : box.Right, box.Top + row.Top + (row.Height / 2)), left ? -Vector2.UnitX : Vector2.UnitX);
    }

    /// <summary>Whether a route starts and ends where it should, square to both boxes, and never turns straight back.</summary>
    private static bool Joins(Vector2[] route, Vector2 start, Vector2 leave, Vector2 end, Vector2 arrive) {
        if (Vector2.Distance(route[0], start) > 0.5f || Vector2.Distance(route[^1], end) > 0.5f)
            return false;
        Vector2 last = Vector2.Zero;
        for (int i = 1; i < route.Length; i++) {
            Vector2 step = route[i] - route[i - 1];
            bool flat = MathF.Abs(step.Y) < 0.01f, upright = MathF.Abs(step.X) < 0.01f;
            if (!flat && !upright)
                return false;
            if (flat && upright)
                continue;
            Vector2 way = new(upright ? 0 : MathF.Sign(step.X), flat ? 0 : MathF.Sign(step.Y));
            if (last == Vector2.Zero ? way != leave : way == -last)
                return false;
            last = way;
        }
        return last == -arrive;
    }

    /// <summary>Whether a level and an upright piece cross.</summary>
    private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
        if (MathF.Abs(a.Y - b.Y) >= 0.01f)
            (a, b, c, d) = (c, d, a, b);
        return MathF.Abs(a.Y - b.Y) < 0.01f && MathF.Abs(c.X - d.X) < 0.01f && c.X > MathF.Min(a.X, b.X) && c.X < MathF.Max(a.X, b.X)
            && a.Y > MathF.Min(c.Y, d.Y) && a.Y < MathF.Max(c.Y, d.Y);
    }

    /// <summary>Whether two straight pieces run beside each other nearer than <see cref="ReferenceClear"/>.</summary>
    private static bool Along(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
        bool flat = MathF.Abs(a.Y - b.Y) < 0.01f;
        if (flat != (MathF.Abs(c.Y - d.Y) < 0.01f))
            return false;
        if (!flat)
            (a, b, c, d) = (new(a.Y, a.X), new(b.Y, b.X), new(c.Y, c.X), new(d.Y, d.X));
        return MathF.Abs(a.Y - c.Y) < ReferenceClear && MathF.Min(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) - MathF.Max(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) > 0.01f;
    }

    /// <summary>The straight pieces of all routes, level ones and others by where their line is, to look only at those beside a piece.</summary>
    private sealed class RouteRuns {
        internal readonly record struct Run(int Route, bool Reference, Vector2 From, Vector2 To);

        private readonly Run[][] _runs = new Run[2][];
        private readonly float[][] _at = new float[2][];

        internal RouteRuns(Vector2[][] routes, Func<int, bool> isReference) {
            var runs = new List<Run>[] { [], [] };
            for (int route = 0; route < routes.Length; route++) {
                bool reference = isReference(route);
                for (int i = 1; i < routes[route].Length; i++)
                    runs[IsLevel(routes[route][i - 1], routes[route][i]) ? 1 : 0].Add(new(route, reference, routes[route][i - 1], routes[route][i]));
            }
            for (int level = 0; level < 2; level++) {
                _runs[level] = [.. runs[level]];
                _at[level] = new float[_runs[level].Length];
                for (int i = 0; i < _at[level].Length; i++)
                    _at[level][i] = level == 1 ? _runs[level][i].From.Y : _runs[level][i].From.X;
                Array.Sort(_at[level], _runs[level]);
            }
        }

        private static bool IsLevel(Vector2 from, Vector2 to) => MathF.Abs(from.Y - to.Y) < 0.01f;

        /// <summary>The pieces that run the same way as this one no further than <see cref="ReferenceClear"/> from it, and a few more.</summary>
        internal ReadOnlySpan<Run> Beside(Vector2 from, Vector2 to) {
            int level = IsLevel(from, to) ? 1 : 0;
            float line = level == 1 ? from.Y : from.X;
            int first = FirstFrom(_at[level], line - ReferenceClear - 1);
            return _runs[level].AsSpan(first..FirstFrom(_at[level], line + ReferenceClear + 1));
        }

        private static int FirstFrom(float[] at, float line) {
            int low = 0, high = at.Length;
            while (low < high) {
                int middle = (low + high) / 2;
                if (at[middle] < line)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    /// <summary>
    /// Where along the side the references enter their boxes: apart from each other and from the box's own link, on the side they come
    /// from (layout/alias-ports.ts <c>assignTargetOffsets</c>). Other links have 0.
    /// </summary>
    private float[] Entries(Vector2[][] routes, (Vector2 Start, Vector2 Leave)[] facing, FlowDirection flow) {
        bool down = flow is FlowDirection.Down or FlowDirection.Up;
        float[] entries = new float[_edges.Count];
        var group = new List<(float Across, int Edge)>();
        var taken = new List<float>();
        for (int to = 0; to < _boxes.Count; to++) {
            group.Clear();
            taken.Clear();
            LayeredGraph.Item box = _graph.Items[to];
            float pivot = 0, length = down ? box.Width : box.Height, middle = down ? box.Width / 2 : EntryHeight(_boxes[to]) / 2;
            for (int e = 0; e < routes.Length; e++) {
                if (_edges[e].To != to)
                    continue;
                if (IsReference(_edges[e])) {
                    group.Add((Across(facing[e].Start), e));
                }
                else {
                    if (taken.Count == 0)
                        pivot = Across(routes[e][0]);
                    taken.Add(Across(routes[e][^1]) - (down ? box.Left : box.Top));
                }
            }
            if (group.Count == 0)
                continue;
            if (taken.Count == 0 && group.Count == 1) {
                entries[group[0].Edge] = middle;
                continue;
            }
            int total = taken.Count + group.Count;
            float margin = MathF.Min(ReferenceGap, MathF.Max(2, length / ((2 * total) + 2)));
            float step = MathF.Min(ReferenceGap, MathF.Max(1, length - (2 * margin)) / Math.Max(1, total - 1));
            group.Sort();
            if (taken.Count == 0) {
                float span = (group.Count - 1) * step, start = MathF.Max(margin, MathF.Min(length - margin - span, middle - (span / 2)));
                for (int i = 0; i < group.Count; i++)
                    entries[group[i].Edge] = start + (i * step);
                continue;
            }
            float first = taken[0];
            // How many steps from the first the places on either side are known to be taken: none comes free again.
            int before = 1, past = 1;
            // Those from before the box's own link outward on that side, then those from after it.
            int after = 0;
            while (after < group.Count && group[after].Across < pivot)
                after++;
            for (int i = after - 1; i >= 0; i--)
                Take(group[i].Edge, -1);
            for (int i = after; i < group.Count; i++)
                Take(group[i].Edge, 1);

            void Take(int edge, int way) {
                float at = Near(way) ?? Near(-way) ?? Widest();
                taken.Add(at);
                entries[edge] = at;
            }

            float? Near(int way) {
                ref int k = ref way < 0 ? ref before : ref past;
                for (; ; k++) {
                    float at = first + (way * k * step);
                    if (at < margin - 0.01f || at > length - margin + 0.01f)
                        return null;
                    bool free = true;
                    foreach (float other in taken)
                        free &= MathF.Abs(other - at) >= MathF.Max(3.05f, step * 0.85f);
                    if (free)
                        return at;
                }
            }

            float Widest() {
                taken.Sort();
                float best = length / 2, gap = -1;
                for (int i = 0; i <= taken.Count; i++) {
                    float low = i == 0 ? margin : taken[i - 1], high = i == taken.Count ? length - margin : taken[i];
                    if (high - low > gap)
                        (best, gap) = ((low + high) / 2, high - low);
                }
                return best;
            }
        }
        return entries;

        float Across(Vector2 point) {
            return down ? point.X : point.Y;
        }
    }
}
