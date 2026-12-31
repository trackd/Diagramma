using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    /// <summary>What the captions keep off, along one stretch of a route: kept from edge to edge, so that a render allocates it once.</summary>
    private sealed class CaptionSpans {
        internal float[] Lows = new float[64], Highs = new float[64];
        internal int Count;
        /// <summary>The captions placed so far, close together in memory: every stretch of every later route reads them all.</summary>
        internal readonly List<(Vector2 Center, Vector2 Half)> Placed = [];

        private Vector2[]? _byX, _byY;

        /// <summary>
        /// The ends that may lie within <paramref name="room"/> of a level or an upright line at <paramref name="at"/>, and maybe a few
        /// more: a crowded drawing has thousands, of which a stretch passes few.
        /// </summary>
        internal ReadOnlySpan<Vector2> Near(ReadOnlySpan<Vector2> terminals, bool level, float at, float room) {
            Vector2[] sorted = level ? _byY ??= Sorted(terminals, true) : _byX ??= Sorted(terminals, false);
            room += 1 + (1e-6f * MathF.Abs(at));
            int first = First(sorted, level, at - room);
            return sorted.AsSpan(first, First(sorted, level, at + room) - first);

            static Vector2[] Sorted(ReadOnlySpan<Vector2> terminals, bool level) {
                Vector2[] sorted = terminals.ToArray();
                sorted.AsSpan().Sort(level ? static (a, b) => a.Y.CompareTo(b.Y) : static (a, b) => a.X.CompareTo(b.X));
                return sorted;
            }

            static int First(Vector2[] sorted, bool level, float from) {
                int low = 0, high = sorted.Length;
                while (low < high) {
                    int middle = (low + high) >>> 1;
                    if ((level ? sorted[middle].Y : sorted[middle].X) < from)
                        low = middle + 1;
                    else
                        high = middle;
                }
                return low;
            }
        }

        internal void Add(float low, float high) {
            if (Count == Lows.Length) {
                Array.Resize(ref Lows, Count * 2);
                Array.Resize(ref Highs, Count * 2);
            }
            (Lows[Count], Highs[Count++]) = (low, high);
        }

        /// <summary>In order of where they start, each with the furthest end so far.</summary>
        internal void Settle() {
            Array.Sort(Lows, Highs, 0, Count);
            for (int i = 1; i < Count; i++)
                Highs[i] = MathF.Max(Highs[i], Highs[i - 1]);
        }

        /// <summary>Whether a caption reaching <paramref name="room"/> either way has any place from <paramref name="low"/> to <paramref name="high"/>.</summary>
        internal bool HasPlace(float low, float high, float room) {
            // From just past the furthest end so far to just before the next start, with slack for the rounding of the test itself.
            float from = low, slack = 0.01f + (1e-6f * MathF.Max(MathF.Abs(low), MathF.Abs(high)));
            for (int i = 0; i < Count; i++) {
                if (MathF.Min(high, Lows[i] - room + slack) >= from)
                    return true;
                from = MathF.Max(from, Highs[i] + room - slack);
                if (from > high)
                    return false;
            }
            return true;
        }

        /// <summary>Whether a caption from <paramref name="from"/> to <paramref name="to"/> is on none of them.</summary>
        internal bool Clear(float from, float to) {
            int low = 0, high = Count;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (Lows[middle] < to)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low == 0 || !(Highs[low - 1] > from);
        }
    }

    /// <summary>
    /// Keeps the caption on its route while avoiding bodies, headings and earlier captions: the nearest clear place to the middle
    /// of the longest stretch. What lies beside a stretch is gathered once for it, so a stretch costs what there is, not its square.
    /// </summary>
    private static Vector2 CaptionPosition(PixelChart chart, List<Vector2> route, Vector2 size, Unit[] units, List<Node> nodes,
        ReadOnlySpan<Vector2> terminals, CaptionSpans spans) {
        Vector2 preferred = CaptionRun(route, size.X), half = (size / 2) + new Vector2(4), port = new(PixelRouter.Clear - 3);
        ReadOnlySpan<(Vector2 Center, Vector2 Half)> placed = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(spans.Placed);
        if (Clear(preferred, terminals, placed))
            return Placed(preferred);
        Vector2 best = preferred;
        float score = float.PositiveInfinity;
        for (int i = 1; i < route.Count; i++) {
            Vector2 from = route[i - 1], to = route[i];
            // No place on a stretch further away than the best so far can be nearer.
            if (Vector2.DistanceSquared(preferred, Vector2.Clamp(preferred, Vector2.Min(from, to), Vector2.Max(from, to))) > (score * 1.001f) + 1)
                continue;
            bool horizontal = MathF.Abs(to.X - from.X) >= MathF.Abs(to.Y - from.Y);
            float low = horizontal ? MathF.Min(from.X, to.X) : MathF.Min(from.Y, to.Y);
            float high = horizontal ? MathF.Max(from.X, to.X) : MathF.Max(from.Y, to.Y);
            float across = horizontal ? from.Y : from.X, room = horizontal ? half.X : half.Y, breadth = horizontal ? half.Y : half.X;
            spans.Count = 0;
            foreach (Vector2 terminal in spans.Near(terminals, horizontal, across, breadth + port.X))
                Beside(terminal - port, terminal + port);
            foreach (Unit unit in units) {
                (Vector2 min, Vector2 max) = CaptionObstacle(chart, unit, nodes[unit.Node]);
                Beside(min, max);
            }
            foreach ((Vector2 center, Vector2 reach) in placed)
                Beside(center - reach, center + reach);
            spans.Settle();
            if (!spans.HasPlace(low, high, room))
                continue;
            Consider((low + high) / 2);
            Consider(Math.Clamp(horizontal ? preferred.X : preferred.Y, low, high));
            Consider(low);
            Consider(high);
            foreach (Unit unit in units) {
                (Vector2 Min, Vector2 Max) bounds = CaptionObstacle(chart, unit, nodes[unit.Node]);
                Consider((horizontal ? bounds.Min.X - half.X : bounds.Min.Y - half.Y) - 1);
                Consider((horizontal ? bounds.Max.X + half.X : bounds.Max.Y + half.Y) + 1);
            }
            foreach ((Vector2 center, Vector2 reach) in placed) {
                Vector2 reserve = reach + half;
                Consider((horizontal ? center.X - reserve.X : center.Y - reserve.Y) - 1);
                Consider((horizontal ? center.X + reserve.X : center.Y + reserve.Y) + 1);
            }
            float beyond = room + port.X;
            foreach (Vector2 terminal in terminals) {
                float along = horizontal ? terminal.X : terminal.Y;
                if (along - beyond - 1 > high || along + beyond + 1 < low)
                    continue;
                Consider(along - beyond - 1);
                Consider(along + beyond + 1);
            }

            // Only what a caption on this stretch can meet, by the tests of Overlaps.
            void Beside(Vector2 min, Vector2 max) {
                if (horizontal ? across + breadth > min.Y && across - breadth < max.Y : across + breadth > min.X && across - breadth < max.X)
                    spans.Add(horizontal ? min.X : min.Y, horizontal ? max.X : max.Y);
            }

            void Consider(float along) {
                if (along < low || along > high)
                    return;
                Vector2 candidate = horizontal ? new(along, from.Y) : new(from.X, along);
                float distance = Vector2.DistanceSquared(preferred, candidate);
                if (distance < score && spans.Clear(along - room, along + room))
                    (best, score) = (candidate, distance);
            }
        }
        return Placed(best);

        Vector2 Placed(Vector2 at) {
            spans.Placed.Add((at, size / 2));
            return at;
        }

        bool Clear(Vector2 center, ReadOnlySpan<Vector2> ports, ReadOnlySpan<(Vector2 Center, Vector2 Half)> placed) {
            foreach (Vector2 terminal in spans.Near(ports, true, center.Y, half.Y + port.Y)) {
                if (Overlaps(center, half, (terminal - port, terminal + port)))
                    return false;
            }

            foreach (Unit unit in units) {
                if (Overlaps(center, half, CaptionObstacle(chart, unit, nodes[unit.Node])))
                    return false;
            }
            foreach ((Vector2 at, Vector2 reach) in placed) {
                if (Overlaps(center, half, (at - reach, at + reach)))
                    return false;
            }

            return true;
        }
    }

    /// <summary>The middle of the longest level stretch that has room for a caption, or else of the longest one (core layout/compass/compass.ts <c>placeLabel</c>).</summary>
    private static Vector2 CaptionRun(List<Vector2> route, float width) {
        float longest = width + 8;
        int level = 0;
        for (int i = 1; i < route.Count; i++) {
            float length = MathF.Abs(route[i].X - route[i - 1].X);
            if (MathF.Abs(route[i].Y - route[i - 1].Y) < 0.01f && (level == 0 ? length >= longest : length > longest))
                (longest, level) = (length, i);
        }
        return level > 0 ? (route[level - 1] + route[level]) / 2 : PixelRouter.Middle(route);
    }

    /// <summary>
    /// Puts each caption where Mermaid 13 does (<see cref="Beside"/>) when nothing else is there: no service, title, other line or
    /// other caption. The rest stand on their own lines, over a patch of the background, clear of those (<see cref="CaptionPosition"/>).
    /// Takes them all into the drawing's bounds.
    /// </summary>
    private static void PlaceCaptions(PixelChart chart, Unit[] units, List<Node> nodes, List<Edge> edges, EdgePlacement[] routes, ReadOnlySpan<Vector2> terminals, CaptionSpans spans, ref Vector2 low, ref Vector2 high) {
        var boxes = new List<(Vector2 Min, Vector2 Max)>(units.Length + (edges.Count * 2));
        // Whose stretch each box after the units' is, and which.
        var stretches = new List<(int Edge, int Point)>(edges.Count * 2);
        foreach (Unit unit in units)
            boxes.Add(CaptionObstacle(chart, unit, nodes[unit.Node]));
        for (int i = 0; i < routes.Length; i++) {
            List<Vector2> route = routes[i].Points!;
            for (int point = 1; point < route.Count; point++) {
                boxes.Add((Vector2.Min(route[point - 1], route[point]), Vector2.Max(route[point - 1], route[point])));
                stretches.Add((i, point));
            }
        }
        var index = new CompassRoutes.Obstacles(boxes);
        spans.Placed.Clear();
        for (int i = 0; i < routes.Length; i++) {
            if (routes[i].Text is not { } text || !Beside(chart, edges[i], routes[i], false, out EdgePlacement aside))
                continue;
            // Wrapped it may reach the next line where in one piece it does not; and the line's other side may be free.
            bool free = Free(aside.Caption, aside.Aside, i);
            if (!free && aside.Text != text && Beside(chart, edges[i], routes[i], true, out EdgePlacement whole) && Free(whole.Caption, whole.Aside, i))
                (aside, free) = (whole, true);
            free = free || Mirrored(ref aside, i);
            if (free) {
                routes[i] = aside;
                spans.Placed.Add((aside.Caption, aside.Aside));
            }
        }
        bool moved = spans.Placed.Count > 0;
        for (int i = 0; i < routes.Length; i++) {
            if (routes[i].Text is not { } text)
                continue;
            Vector2 half = routes[i].Aside;
            if (half == Vector2.Zero) {
                half = text.Size / 2;
                if (moved)
                    routes[i].Caption = CaptionPosition(chart, routes[i].Points!, text.Size, units, nodes, terminals, spans);
            }
            (low, high) = (Vector2.Min(low, routes[i].Caption - half), Vector2.Max(high, routes[i].Caption + half));
        }

        bool Mirrored(ref EdgePlacement aside, int edge) {
            Vector2 other = (aside.Middle * 2) - aside.Caption;
            if (!Free(other, aside.Aside, edge))
                return false;
            aside.Caption = other;
            return true;
        }

        bool Free(Vector2 center, Vector2 half, int edge) {
            (Vector2 min, Vector2 max) = (center - half, center + half);
            foreach (int item in index.Over(min, max)) {
                if (item < units.Length) {
                    if (Overlaps(center, half, boxes[item]))
                        return false;
                    continue;
                }
                (int owner, int point) = stretches[item - units.Length];
                if (owner != edge && PixelRoutes.Crosses(routes[owner].Points![point - 1], routes[owner].Points![point], min, max))
                    return false;
            }
            foreach ((Vector2 at, Vector2 reach) in spans.Placed) {
                if (Overlaps(center, half, (at - reach, at + reach)))
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Mermaid 13's place for the caption of a straight line (diagram-architecture/src/render/edges.ts <c>placeLabel</c>): between left
    /// and right sides wrapped to the line's length, its first line one font size under the middle; between top and bottom wrapped to
    /// two thirds of it and turned to read up the line, beside it. False for any other line, whose caption stands on it: Mermaid turns
    /// one at a single bend by 45 degrees and sets it off the line, inside the corner. With <paramref name="whole"/> the caption of an
    /// upright line is not wrapped, and has a place only where the line is as long.
    /// </summary>
    private static bool Beside(PixelChart chart, Edge edge, in EdgePlacement placed, bool whole, out EdgePlacement aside) {
        aside = placed;
        List<Vector2> route = placed.Points!;
        bool level = edge.FromPort is 'L' or 'R';
        if (route.Count != 2 || level != edge.ToPort is 'L' or 'R' || edge.From == edge.To || (placed.Text!.IsStyled && placed.Text.HasImages))
            return false;
        var across = Vector2.Abs(route[1] - route[0]);
        float width = level ? across.X : across.Y / 1.5f;
        PixelText text = placed.Text;
        if (whole && (level || text.Size.X > across.Y))
            return false;
        if (!whole && width > 0 && text.Size.X > width)
            // A word wider than a level line is broken, as in 13.0.0: whole it would lie over the services at both ends.
            text = text.IsStyled ? text.Wrapped(width) : level ? chart.WrapBounded(edge.Label, chart.Font, width) : chart.Wrap(edge.Label, width);
        aside.Text = text;
        float drop = chart.Font.Size + ((text.Size.Y - chart.Line) / 2);
        if (level)
            (aside.Caption, aside.Aside) = (placed.Middle + new Vector2(0, drop), text.Size / 2);
        else
            (aside.Caption, aside.Aside, aside.Angle) = (placed.Middle + new Vector2(drop, 0), new Vector2(text.Size.Y, text.Size.X) / 2, -90);
        return true;
    }

    /// <summary>Draws a caption beside its line; over a group's border it has a patch of the background, as one on its line has.</summary>
    private static void DrawAside(PixelChart chart, Unit root, PixelText text, Vector2 center, in EdgePlacement placed) {
        Vector2 half = placed.Aside;
        if (OnBorder(root, center - half, center + half)) {
            var turn = new PointRotation(placed.Angle, center);
            Vector2 patch = text.Size / 2;
            chart.Scene.FillPolygon([turn.Turn(center - patch), turn.Turn(new(center.X + patch.X, center.Y - patch.Y)), turn.Turn(center + patch), turn.Turn(new(center.X - patch.X, center.Y + patch.Y))], PixelScene.Backdrop);
        }
        int first = chart.Labels.Count;
        chart.Block(text, center.X, center.Y - (text.Size.Y / 2), GeometryAnchor.Middle, turned: placed.Angle != 0);
        chart.Turn(first, center, placed.Angle);

        // A border is met by what is neither all inside nor all outside its group.
        static bool OnBorder(Unit unit, Vector2 min, Vector2 max) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            foreach (Unit child in unit.Children) {
                if (child.Children.Count == 0 || min.X >= child.Max.X || max.X <= child.Min.X || min.Y >= child.Max.Y || max.Y <= child.Min.Y)
                    continue;
                if (min.X < child.Min.X || max.X > child.Max.X || min.Y < child.Min.Y || max.Y > child.Max.Y || OnBorder(child, min, max))
                    return true;
            }
            return false;
        }
    }

    private static bool Overlaps(Vector2 center, Vector2 half, (Vector2 Min, Vector2 Max) bounds) =>
        center.X + half.X > bounds.Min.X && center.X - half.X < bounds.Max.X
        && center.Y + half.Y > bounds.Min.Y && center.Y - half.Y < bounds.Max.Y;

    private static (Vector2 Min, Vector2 Max) CaptionObstacle(PixelChart chart, Unit unit, Node node) {
        if (node.Shape == ShapeKind.InitialState)
            return (unit.Center - new Vector2(4), unit.Center + new Vector2(4));
        if (node.Shape != ShapeKind.Cluster)
            return (unit.Min, unit.Max);
        Vector2 min = unit.Min + unit.TitleOffset;
        return (min, min + TitleSize(unit));
    }
}
