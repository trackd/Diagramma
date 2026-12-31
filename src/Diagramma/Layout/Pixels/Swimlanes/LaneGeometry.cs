using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>A box, by its sides.</summary>
internal readonly record struct LaneRect(double Left, double Top, double Right, double Bottom) {
    internal static LaneRect Around(double x, double y, double width, double height) => new(x - (width / 2), y - (height / 2), x + (width / 2), y + (height / 2));
    internal LaneRect Grown(double by) => new(Left - by, Top - by, Right + by, Bottom + by);
    internal bool Overlaps(in LaneRect other) => Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;
    internal bool Holds(in LaneRect inner) => Left <= inner.Left && Right >= inner.Right && Top <= inner.Top && Bottom >= inner.Bottom;
    /// <summary>Whether a point lies in the box and more than <paramref name="margin"/> off its sides.</summary>
    internal bool Holds(LanePoint point, double margin) => point.X > Left + margin && point.X < Right - margin && point.Y > Top + margin && point.Y < Bottom - margin;
    /// <summary>Whether the bounds of a leg meet the box grown by <paramref name="by"/>.</summary>
    internal bool Meets(LanePoint a, LanePoint b, double by = 0) =>
        Math.Max(a.X, b.X) > Left - by && Math.Min(a.X, b.X) < Right + by && Math.Max(a.Y, b.Y) > Top - by && Math.Min(a.Y, b.Y) < Bottom + by;
}

/// <summary>A level or upright run of a route, from its point <see cref="Index"/> to the next.</summary>
internal readonly record struct LaneRun(int Index, LanePoint A, LanePoint B, bool Level) {
    /// <summary>The coordinate the run lies at, and its reach along it.</summary>
    internal double At => Level ? A.Y : A.X;
    internal double Low => Level ? Math.Min(A.X, B.X) : Math.Min(A.Y, B.Y);
    internal double High => Level ? Math.Max(A.X, B.X) : Math.Max(A.Y, B.Y);
}

/// <summary>What Mermaid 13's lane passes ask of points, runs and boxes (core/src/layout/swimlane/direction/geometry.ts).</summary>
internal static class LaneGeometry {
    /// <summary>How near two coordinates count as one.</summary>
    internal const double Epsilon = 1e-3;

    internal static Span<T> Span<T>(this List<T> list) => CollectionsMarshal.AsSpan(list);

    /// <summary>Adds points at the end. <c>AddRange</c> takes those written in brackets as an enumerable, and makes an array of them each time.</summary>
    internal static void Append(this List<LanePoint> list, ReadOnlySpan<LanePoint> points) => list.AddRange(points);

    internal static bool Near(double a, double b, double epsilon = Epsilon) => Math.Abs(a - b) < epsilon;
    internal static bool SamePoint(LanePoint a, LanePoint b, double epsilon = Epsilon) => Near(a.X, b.X, epsilon) && Near(a.Y, b.Y, epsilon);
    internal static bool IsLevel(LanePoint a, LanePoint b, double epsilon = Epsilon) => Near(a.Y, b.Y, epsilon) && Math.Abs(a.X - b.X) > epsilon;
    internal static bool IsUpright(LanePoint a, LanePoint b, double epsilon = Epsilon) => Near(a.X, b.X, epsilon) && Math.Abs(a.Y - b.Y) > epsilon;
    internal static double Overlap(double a1, double a2, double b1, double b2) =>
        Math.Max(0, Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)));

    /// <summary>How far two runs lie on one line, for lines within <paramref name="epsilon"/> of each other.</summary>
    internal static double Shared(in LaneRun a, in LaneRun b, double epsilon) =>
        a.Level != b.Level || !Near(a.At, b.At, epsilon) ? 0 : Math.Max(0, Math.Min(a.High, b.High) - Math.Max(a.Low, b.Low));

    /// <summary>The level and upright runs of a route, into <paramref name="runs"/>; whether that is all of it.</summary>
    internal static bool Runs(ReadOnlySpan<LanePoint> points, List<LaneRun> runs, double epsilon = Epsilon) {
        runs.Clear();
        for (int i = 0; i < points.Length - 1; i++) {
            bool level = IsLevel(points[i], points[i + 1], epsilon);
            if (level || IsUpright(points[i], points[i + 1], epsilon))
                runs.Add(new(i, points[i], points[i + 1], level));
        }
        return runs.Count == points.Length - 1;
    }

    /// <summary>How often a route turns.</summary>
    internal static int Bends(ReadOnlySpan<LanePoint> points) {
        int bends = 0, last = -1;
        for (int i = 0; i < points.Length - 1; i++) {
            bool level = IsLevel(points[i], points[i + 1]);
            if (!level && !IsUpright(points[i], points[i + 1]))
                continue;
            if (last >= 0 && last != (level ? 1 : 0))
                bends++;
            last = level ? 1 : 0;
        }
        return bends;
    }

    internal static double Distance(LanePoint p, in LaneRun run) {
        double dx = Math.Max(Math.Max(Math.Min(run.A.X, run.B.X) - p.X, 0), p.X - Math.Max(run.A.X, run.B.X));
        double dy = Math.Max(Math.Max(Math.Min(run.A.Y, run.B.Y) - p.Y, 0), p.Y - Math.Max(run.A.Y, run.B.Y));
        return Length(dx, dy);
    }

    internal static double Length(double dx, double dy) => Math.Sqrt((dx * dx) + (dy * dy));

    /// <summary>Whether two runs cross with more than a thousandth to spare on every side.</summary>
    internal static bool Cross(in LaneRun a, in LaneRun b) {
        if (a.Level == b.Level)
            return false;
        ref readonly LaneRun level = ref a.Level ? ref a : ref b;
        ref readonly LaneRun upright = ref a.Level ? ref b : ref a;
        return upright.A.X > level.Low + Epsilon && upright.A.X < level.High - Epsilon && level.A.Y > upright.Low + Epsilon && level.A.Y < upright.High - Epsilon;
    }

    internal static int Crossings(ReadOnlySpan<LaneRun> first, ReadOnlySpan<LaneRun> second) {
        int count = 0;
        foreach (ref readonly LaneRun a in first) {
            foreach (ref readonly LaneRun b in second) {
                if (Cross(a, b))
                    count++;
            }
        }

        return count;
    }

    /// <summary>Whether two legs cross or touch, other than end to end.</summary>
    internal static bool Touch(LanePoint a1, LanePoint b1, LanePoint a2, LanePoint b2, double epsilon, double atEnd = 1e-6) {
        bool level1 = Near(a1.Y, b1.Y, epsilon), upright1 = Near(a1.X, b1.X, epsilon), level2 = Near(a2.Y, b2.Y, epsilon), upright2 = Near(a2.X, b2.X, epsilon);
        if ((level1 && level2) || (upright1 && upright2) || !(level1 || upright1) || !(level2 || upright2))
            return false;
        (LanePoint levelA, LanePoint levelB) = level1 ? (a1, b1) : (a2, b2);
        (LanePoint uprightA, LanePoint uprightB) = upright1 ? (a1, b1) : (a2, b2);
        double x = uprightA.X, y = levelA.Y;
        if (x < Math.Min(levelA.X, levelB.X) || x > Math.Max(levelA.X, levelB.X) || y < Math.Min(uprightA.Y, uprightB.Y) || y > Math.Max(uprightA.Y, uprightB.Y))
            return false;
        LanePoint at = new(x, y);
        return !((SamePoint(at, levelA, atEnd) || SamePoint(at, levelB, atEnd)) && (SamePoint(at, uprightA, atEnd) || SamePoint(at, uprightB, atEnd)));
    }

    /// <summary>Whether two legs lie on each other.</summary>
    internal static bool OnOneLine(LanePoint a1, LanePoint b1, LanePoint a2, LanePoint b2, double epsilon) =>
        Near(a1.X, b1.X, epsilon) && Near(a2.X, b2.X, epsilon) && Near(a1.X, a2.X, epsilon) ? Overlap(a1.Y, b1.Y, a2.Y, b2.Y) > epsilon
        : Near(a1.Y, b1.Y, epsilon) && Near(a2.Y, b2.Y, epsilon) && Near(a1.Y, a2.Y, epsilon) && Overlap(a1.X, b1.X, a2.X, b2.X) > epsilon;

    /// <summary>Drops the points that repeat the one before, in place.</summary>
    internal static void Dedupe(List<LanePoint> points, double epsilon = Epsilon) => CollectionsMarshal.SetCount(points, Dedupe(points.Span(), epsilon));

    /// <summary>Drops the points that repeat the one before; how many are left, at the front.</summary>
    internal static int Dedupe(Span<LanePoint> points, double epsilon = Epsilon) {
        int kept = 0;
        for (int i = 0; i < points.Length; i++) {
            if (kept == 0 || !SamePoint(points[kept - 1], points[i], epsilon))
                points[kept++] = points[i];
        }

        return kept;
    }

    /// <summary>Copies a route without the points that repeat the one before.</summary>
    internal static void Dedupe(ReadOnlySpan<LanePoint> points, List<LanePoint> into, double epsilon = Epsilon) {
        into.Clear();
        foreach (LanePoint point in points) {
            if (into.Count == 0 || !SamePoint(into[^1], point, epsilon))
                into.Add(point);
        }
    }

    /// <summary>Adds a corner to every slanted leg, where the run into it goes on, into <paramref name="into"/>.</summary>
    internal static void Square(ReadOnlySpan<LanePoint> points, List<LanePoint> into) {
        into.Clear();
        into.Add(points[0]);
        foreach (LanePoint point in points[1..]) {
            LanePoint before = into[^1];
            if (!Near(before.X, point.X) && !Near(before.Y, point.Y))
                into.Add(into.Count > 1 && Near(into[^2].X, before.X) ? new(before.X, point.Y) : new(point.X, before.Y));
            into.Add(point);
        }
        Dedupe(into);
    }

    /// <summary>Drops the points between two others on one line, and steps out and back, in place; 32 times over at most.</summary>
    internal static void Simplify(List<LanePoint> points) => CollectionsMarshal.SetCount(points, Simplify(points.Span()));

    /// <summary>The same; how many points are left, at the front.</summary>
    internal static int Simplify(Span<LanePoint> points) {
        int count = points.Length;
        for (int guard = 0; guard < 32 && count > 2; guard++) {
            int kept = 0;
            for (int i = 0; i < count; i++) {
                if (kept > 0 && i + 1 < count) {
                    if (SamePoint(points[kept - 1], points[i + 1])) {
                        i++;
                        continue;
                    }
                    if (GoesOn(points[kept - 1], points[i], points[i + 1]))
                        continue;
                }
                points[kept++] = points[i];
            }
            if (kept == count)
                break;
            count = kept;
        }
        return count;

        static bool GoesOn(LanePoint a, LanePoint b, LanePoint c) {
            return Near(a.X, b.X) && Near(b.X, c.X) ? Between(b.Y, a.Y, c.Y)
            : Near(a.Y, b.Y) && Near(b.Y, c.Y) && Between(b.X, a.X, c.X);
        }

        static bool Between(double value, double a, double b) {
            return value > Math.Min(a, b) + Epsilon && value < Math.Max(a, b) - Epsilon;
        }
    }

    /// <summary>The middle of a box's face.</summary>
    internal static LanePoint FaceMiddle(double x, double y, in LaneRect rect, LaneFace face) => face switch {
        LaneFace.Top => new(x, rect.Top),
        LaneFace.Bottom => new(x, rect.Bottom),
        LaneFace.Left => new(rect.Left, y),
        _ => new(rect.Right, y),
    };

    /// <summary>
    /// Mermaid 13's <c>buildOrthogonalPortPath</c>: the plain route from one face to another, straight, with one turn or two,
    /// into <paramref name="into"/>; false where the faces do not look at each other.
    /// </summary>
    internal static bool PortPath(LanePoint from, LaneFace leave, LanePoint to, LaneFace arrive, double anchor, List<LanePoint> into) {
        into.Clear();
        bool levelFrom = leave is LaneFace.Left or LaneFace.Right, levelTo = arrive is LaneFace.Left or LaneFace.Right;
        if (levelFrom != levelTo) {
            bool leaves = leave switch { LaneFace.Right => to.X > from.X, LaneFace.Left => to.X < from.X, LaneFace.Bottom => to.Y > from.Y, _ => to.Y < from.Y };
            bool arrives = arrive switch { LaneFace.Top => from.Y < to.Y, LaneFace.Bottom => from.Y > to.Y, LaneFace.Left => from.X < to.X, _ => from.X > to.X };
            if (!leaves || !arrives)
                return false;
            into.Append([from, levelFrom ? new(to.X, from.Y) : new(from.X, to.Y), to]);
            return true;
        }
        bool inLine = levelFrom ? Near(from.Y, to.Y) : Near(from.X, to.X);
        if (leave == arrive) {
            if (inLine)
                return false;
            double track = leave switch {
                LaneFace.Left => Math.Min(from.X, to.X) - anchor,
                LaneFace.Right => Math.Max(from.X, to.X) + anchor,
                LaneFace.Top => Math.Min(from.Y, to.Y) - anchor,
                _ => Math.Max(from.Y, to.Y) + anchor,
            };
            TrackPath(from, leave, to, track, into);
            return true;
        }
        bool facing = leave switch { LaneFace.Right => from.X < to.X, LaneFace.Left => from.X > to.X, LaneFace.Bottom => from.Y < to.Y, _ => from.Y > to.Y };
        if (!facing)
            return false;
        if (inLine)
            into.Append([from, to]);
        else
            TrackPath(from, leave, to, levelFrom ? (from.X + to.X) / 2 : (from.Y + to.Y) / 2, into);
        return true;
    }

    /// <summary>Out to a track across, along it, and back in.</summary>
    internal static void TrackPath(LanePoint from, LaneFace leave, LanePoint to, double track, List<LanePoint> into) {
        into.Clear();
        if (leave is LaneFace.Left or LaneFace.Right)
            into.Append([from, new(track, from.Y), new(track, to.Y), to]);
        else
            into.Append([from, new(from.X, track), new(to.X, track), to]);
    }
}
