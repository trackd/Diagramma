using System.Numerics;

namespace Diagramma.Layout.Pixels.Compass;

/// <summary>
/// Mermaid 13's compass router (core/src/layout/compass/route.ts), shared by architecture and the <c>layout: compass</c> engine of
/// the other graph types (<see cref="CompassEngine"/>).
/// </summary>
internal static partial class CompassRoutes {
    /// <summary>How far a route runs out of its side before it may turn back (core layout/compass/metrics.ts <c>stub</c>).</summary>
    internal const float Stub = 12;

    /// <summary>An edge's end: where it is, its side's outward normal, and the box it leaves (a service, junction or group).</summary>
    internal readonly record struct Port(Vector2 At, Vector2 Way, Vector2 Min, Vector2 Max);

    /// <summary>
    /// Mermaid 13's compass route (core layout/compass/route.ts <c>route</c>): each end leaves along its side's normal; straight
    /// when the ends face and are in line, one bend when the sides are perpendicular and the corner is ahead of both, a turn
    /// midway between the two boxes when they face but are offset, out past the further end for like sides, and otherwise a
    /// lane between or around the two boxes. The ends that share a side share its middle, so the edges into one side merge
    /// into one trunk under one arrowhead.
    /// </summary>
    internal static int Route(in Port s, in Port e, Span<Vector2> points) {
        if (Vector2.Dot(s.Way, e.Way) == 0)
            return Turn(in s, in e, points);
        float offset = s.Way.X != 0 ? e.At.Y - s.At.Y : e.At.X - s.At.X;
        if (s.Way == -e.Way) {
            if (Vector2.Dot(e.At - s.At, s.Way) > 0)
                return Facing(in s, in e, offset, points);
        }
        else if (MathF.Abs(offset) >= 1) {
            return Alike(in s, in e, points);
        }

        return Around(in s, in e, points);

        static int Turn(in Port s, in Port e, Span<Vector2> points) {
            Vector2 corner = s.Way.X != 0 ? new(e.At.X, s.At.Y) : new(s.At.X, e.At.Y);
            if (Vector2.Dot(corner - s.At, s.Way) > 0 && Vector2.Dot(corner - e.At, e.Way) > 0)
                return Points(points, s.At, corner, e.At);
            Vector2 s1 = s.At + (s.Way * Stub), e1 = e.At + (e.Way * Stub);
            return s.Way.X != 0
                ? Points(points, s.At, s1, new(s1.X, e1.Y), e1, e.At)
                : Points(points, s.At, s1, new(e1.X, s1.Y), e1, e.At);
        }

        static int Facing(in Port s, in Port e, float offset, Span<Vector2> points) {
            if (MathF.Abs(offset) < 0.5f)
                return Points(points, s.At, e.At);
            if (s.Way.X != 0) {
                float lo = s.Way.X > 0 ? s.Max.X : e.Max.X, hi = s.Way.X > 0 ? e.Min.X : s.Min.X;
                float x = lo < hi ? (lo + hi) / 2 : (s.At.X + e.At.X) / 2;
                return Points(points, s.At, new(x, s.At.Y), new(x, e.At.Y), e.At);
            }
            float low = s.Way.Y > 0 ? s.Max.Y : e.Max.Y, high = s.Way.Y > 0 ? e.Min.Y : s.Min.Y;
            float y = low < high ? (low + high) / 2 : (s.At.Y + e.At.Y) / 2;
            return Points(points, s.At, new(s.At.X, y), new(e.At.X, y), e.At);
        }

        static int Alike(in Port s, in Port e, Span<Vector2> points) {
            if (s.Way.X != 0) {
                float x = s.Way.X > 0 ? MathF.Max(s.At.X, e.At.X) + Stub : MathF.Min(s.At.X, e.At.X) - Stub;
                return Points(points, s.At, new(x, s.At.Y), new(x, e.At.Y), e.At);
            }
            float y = s.Way.Y > 0 ? MathF.Max(s.At.Y, e.At.Y) + Stub : MathF.Min(s.At.Y, e.At.Y) - Stub;
            return Points(points, s.At, new(s.At.X, y), new(e.At.X, y), e.At);
        }

        static int Around(in Port s, in Port e, Span<Vector2> points) {
            Vector2 s1 = s.At + (s.Way * Stub), e1 = e.At + (e.Way * Stub);
            if (s.Way.X != 0) {
                float y = Lane(s.Min.Y, s.Max.Y, e.Min.Y, e.Max.Y);
                return Points(points, s.At, s1, new(s1.X, y), new(e1.X, y), e1, e.At);
            }
            float x = Lane(s.Min.X, s.Max.X, e.Min.X, e.Max.X);
            return Points(points, s.At, s1, new(x, s1.Y), new(x, e1.Y), e1, e.At);
        }

        static float Lane(float a0, float a1, float b0, float b1) {
            return a1 + Stub <= b0 ? (a1 + b0) / 2 : b1 + Stub <= a0 ? (b1 + a0) / 2 : MathF.Max(a1, b1) + Stub;
        }
    }

    /// <summary>Writes the corners, dropping repeats and points in line with their neighbours (compass route.ts <c>simplify</c>).</summary>
    private static int Points(Span<Vector2> points, params ReadOnlySpan<Vector2> corners) {
        int count = 0;
        foreach (Vector2 corner in corners) {
            if (count > 0 && Vector2.DistanceSquared(points[count - 1], corner) < 0.01f)
                continue;
            if (count > 1 && InLine(points[count - 2], points[count - 1], corner))
                count--;
            points[count++] = corner;
        }
        return count;

        static bool InLine(Vector2 a, Vector2 b, Vector2 c) {
            return (MathF.Abs(a.X - b.X) < 0.01f && MathF.Abs(b.X - c.X) < 0.01f) || (MathF.Abs(a.Y - b.Y) < 0.01f && MathF.Abs(b.Y - c.Y) < 0.01f);
        }
    }

    /// <summary>
    /// Whether a compass route keeps clear: off every service and title but its own ends, and through no group that holds
    /// neither end. Mermaid moves such a run off what it would cross (compass route.ts <c>detour</c>); the grid router does that
    /// here.
    /// </summary>
    internal static bool Clear(ReadOnlySpan<Vector2> route, List<(Vector2 Min, Vector2 Max, int Node, bool Area)> obstacles, Obstacles index, Vector2 from, int fromNode, Vector2 to, int toNode) {
        for (int i = 1; i < route.Length; i++) {
            foreach (int item in index.Along(route[i - 1], route[i])) {
                (Vector2 min, Vector2 max, int node, bool area) = obstacles[item];
                if (PixelRoutes.Crosses(route[i - 1], route[i], min, max) && !(area ? Holds(min, max, from) || Holds(min, max, to) : node == fromNode || node == toNode))
                    return false;
            }
        }
        return true;

        static bool Holds(Vector2 min, Vector2 max, Vector2 point) {
            return point.X >= min.X - 0.1f && point.X <= max.X + 0.1f && point.Y >= min.Y - 0.1f && point.Y <= max.Y + 0.1f;
        }
    }

    /// <summary>Boxes a route may not cross and the grid of cells over them, built once they are all in.</summary>
    internal sealed class Obstacles {
        private readonly List<(Vector2 Min, Vector2 Max)> _boxes;
        private readonly C4SpatialGrid _grid = new();

        internal Obstacles(List<(Vector2 Min, Vector2 Max)> boxes) {
            _boxes = boxes;
            Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity), sizes = default;
            foreach ((Vector2 min, Vector2 max) in boxes) {
                (low, high) = (Vector2.Min(low, min), Vector2.Max(high, max));
                sizes += Vector2.Abs(max - min);
            }
            // Cells about as wide as an obstacle, as C4's router takes them.
            float size = Math.Clamp(boxes.Count > 0 ? (sizes.X + sizes.Y) / (2 * boxes.Count) : 0, 32, 512);
            _grid.Reset(low, high, size, boxes.Count);
            for (int i = 0; i < boxes.Count; i++)
                _grid.Box(i, boxes[i].Min, boxes[i].Max);
            _grid.Pack();
        }

        internal List<(Vector2 Min, Vector2 Max)> Boxes => _boxes;

        /// <summary>The boxes whose cells the box meets, each once, in no order.</summary>
        internal C4SpatialGrid.Items Over(Vector2 min, Vector2 max) => _grid.Over(min, max);

        /// <summary>The boxes whose cells the stretch passes, each once, in no order.</summary>
        internal C4SpatialGrid.Items Along(Vector2 from, Vector2 to) => _grid.Along(from, to, 0);

        /// <summary>Whether the route crosses none, not even those its ends are on.</summary>
        internal bool Clear(ReadOnlySpan<Vector2> route) {
            for (int i = 1; i < route.Length; i++) {
                foreach (int item in _grid.Along(route[i - 1], route[i], 0)) {
                    if (item < _boxes.Count && PixelRoutes.Crosses(route[i - 1], route[i], _boxes[item].Min, _boxes[item].Max))
                        return false;
                }
            }

            return true;
        }
    }
}
