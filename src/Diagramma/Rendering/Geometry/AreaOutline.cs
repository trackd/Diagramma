using System.Numerics;

namespace Diagramma.Rendering.Geometry;

/// <summary>
/// The polygon of a part's area, kept as what gives it until its points are asked for: a drawing no hit test reaches and no
/// interaction region is written for never works them out. The points, once worked out, are kept; drawings read them from
/// several threads, and any of them may work them out, to the same values.
/// </summary>
internal abstract class AreaOutline {
    private Vector2[]? _points;
    private Vector2 _min, _max;

    /// <summary>The polygon, curves flattened, clockwise on screen.</summary>
    internal Vector2[] Points => Volatile.Read(ref _points) ?? Work();

    /// <summary>The points if they were worked out already, else null.</summary>
    private protected Vector2[]? KeptPoints => Volatile.Read(ref _points);

    /// <summary>The corner of the polygon's bounds nearest the origin.</summary>
    internal Vector2 Min {
        get {
            _ = Points;
            return _min;
        }
    }

    /// <summary>The corner of the polygon's bounds farthest from the origin.</summary>
    internal Vector2 Max {
        get {
            _ = Points;
            return _max;
        }
    }

    /// <summary>The polygon's points, in a new array of at least one.</summary>
    private protected abstract Vector2[] Flatten();

    private Vector2[] Work() {
        Vector2[] points = Flatten();
        Vector2 min = points[0], max = min;
        foreach (Vector2 point in points)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        (_min, _max) = (min, max);
        Volatile.Write(ref _points, points);
        return points;
    }
}

/// <summary>
/// A part of a ring about <paramref name="center"/>, between two radii and two parts of a turn clockwise from the top: a
/// pie's slice (inner radius 0) or a donut's.
/// </summary>
internal sealed class RingOutline(Vector2 center, float inner, float outer, double start, double end) : AreaOutline {
    /// <summary>A point about every 3 pixels of the outer arc.</summary>
    internal static int Steps(float outer, double start, double end) => Math.Clamp((int)Math.Ceiling((end - start) * Math.Tau * outer / 3), 1, 720);

    /// <summary>How many points <see cref="Fill"/> gives a ring with this outer radius and turn.</summary>
    internal static int PointCount(float outer, double start, double end) => 2 * (Steps(outer, start, end) + 1);

    /// <summary>The outline in <paramref name="run"/>, which is <see cref="PointCount"/> long: the outer edge forwards, then the inner one back.</summary>
    internal static void Fill(Vector2 center, float inner, float outer, double start, double end, Span<Vector2> run) {
        int steps = (run.Length / 2) - 1;
        // Each direction serves both edges.
        for (int i = 0; i <= steps; i++) {
            Vector2 way = Turn(Between.Lerp(start, end, i / (double)steps));
            run[i] = center + (way * outer);
            run[^(i + 1)] = center + (way * inner);
        }
    }

    /// <summary>How many points keep a ring's turn (<see cref="Keep"/>).</summary>
    internal const int TurnPoints = 3;

    /// <summary>
    /// Keeps a turn's two ends in <paramref name="points"/>, which is <see cref="TurnPoints"/> long, each as three floats
    /// that add up to it exactly: a ring recorded as a command has its outline worked out from the same two numbers as one
    /// flattened when it was drawn. False for an end that three floats do not hold, which nothing is written for.
    /// </summary>
    internal static bool Keep(double start, double end, Span<Vector2> points) {
        (float a, float b, float c) = Split(start);
        (float d, float e, float f) = Split(end);
        if (Join(a, b, c) != start || Join(d, e, f) != end)
            return false;
        (points[0], points[1], points[2]) = (new(a, b), new(c, d), new(e, f));
        return true;
    }

    /// <summary>The turn <see cref="Keep"/> left in <paramref name="points"/>.</summary>
    internal static (double Start, double End) Kept(ReadOnlySpan<Vector2> points) =>
        (Join(points[0].X, points[0].Y, points[1].X), Join(points[1].Y, points[2].X, points[2].Y));

    // The nearest float, then the nearest to what is left, twice: 72 bits of mantissa for a double's 53.
    private static (float, float, float) Split(double value) {
        float most = (float)value;
        double rest = value - most;
        float more = (float)rest;
        return (most, more, (float)(rest - more));
    }

    private static double Join(float most, float more, float least) => most + ((double)more + least);

    /// <summary>A direction, by how much of a turn it is clockwise from the top.</summary>
    internal static Vector2 Turn(double part) {
        (double sin, double cos) = Math.SinCos((part * Math.Tau) - (Math.PI / 2));
        return new((float)cos, (float)sin);
    }

    private protected override Vector2[] Flatten() {
        var points = new Vector2[PointCount(outer, start, end)];
        Fill(center, inner, outer, start, end, points);
        return points;
    }
}
