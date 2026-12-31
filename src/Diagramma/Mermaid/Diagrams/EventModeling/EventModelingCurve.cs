using System.Numerics;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>
/// A relation drawn under a curve key (Mermaid 13 diagram-eventmodeling/src/render/curve.ts, D733 and D760):
/// <c>eventmodeling.curve</c>, then the top-level <c>curve</c>. The path is the shared <c>routePath</c>
/// (shared/src/svg/route.ts) over the layout's points, with no room at the start and the head's length at the end.
/// </summary>
internal static class EventModelingCurve {
    /// <summary>The length of the head, which the path stops short of the tip by (EVENTMODELING_METRICS.headLength).</summary>
    internal const float HeadLength = 10;
    private const float Lead = 6, StepInset = 12, Radius = 5, Handle = 0.62f, Near = 0.01f;
    // A quarter circle as one cubic.
    private const float Kappa = 0.55228475f;

    /// <summary>The route's points with the direction each one's leg runs in, and the walk over them.</summary>
    private ref struct Legs(Span<Vector2> points, Span<bool> across, CurveKind kind) {
        private readonly Span<Vector2> _points = points;
        private readonly Span<bool> _across = across;
        internal readonly CurveKind Kind = kind;
        internal int Count;
        internal Vector2 Unit;

        internal readonly int Last => Count - 1;
        internal readonly Vector2 this[int index] => _points[index];
        internal readonly bool Across(int index) => index < Count && _across[index];
        internal readonly void Move(int index, Vector2 point) => _points[index] = point;

        internal void Add(Vector2 point, bool across) {
            _points[Count] = point;
            _across[Count++] = across;
        }

        /// <summary>Puts a point before the one at <paramref name="at"/>, with that point's direction.</summary>
        internal void Insert(int at, Vector2 point) {
            _points[at..Count].CopyTo(_points[(at + 1)..]);
            _across[at..Count].CopyTo(_across[(at + 1)..]);
            _points[at] = point;
            Count++;
        }

        internal readonly bool Aligned(int index) =>
            MathF.Abs(_points[index].X - _points[index - 1].X) < Near || MathF.Abs(_points[index].Y - _points[index - 1].Y) < Near;

        internal readonly bool Straight(int index) => Kind is CurveKind.Linear or CurveKind.Rounded || Aligned(index);

        /// <summary>Sets <see cref="Unit"/> to the way the line leaves point <paramref name="from"/> for <paramref name="to"/>.</summary>
        internal void Direction(int from, int to, bool across) {
            Vector2 delta = _points[to] - _points[from];
            if (!Straight(Math.Max(from, to))) {
                Unit = across ? new(Sign(delta.X), 0) : new(0, Sign(delta.Y));
                return;
            }
            float length = delta.Length();
            Unit = delta / (length == 0 ? 1 : length);
        }

        private static float Sign(float value) => value < 0 ? -1 : 1;

        internal readonly float Length(int index) =>
            MathF.Abs(_points[index].X - _points[index - 1].X) + MathF.Abs(_points[index].Y - _points[index - 1].Y);

        /// <summary>Whether the route turns a right angle at the point.</summary>
        internal readonly bool Turns(int index) => Kind != CurveKind.Linear && index > 0 && index < Last && Aligned(index) && Aligned(index + 1)
            && Length(index) >= Near && Length(index + 1) >= Near
            && (MathF.Abs(_points[index].X - _points[index - 1].X) < Near) != (MathF.Abs(_points[index + 1].X - _points[index].X) < Near);

        /// <summary>Whether the point lies part of the way along one straight run, where it adds nothing.</summary>
        internal readonly bool MidRun(int index) => index < Last && Aligned(index) && Aligned(index + 1)
            && Vector2.Dot(_points[index] - _points[index - 1], _points[index + 1] - _points[index]) > 0;

        /// <summary>How far the leg into the point runs along a direction.</summary>
        internal readonly float Along(int index, Vector2 unit) =>
            (MathF.Abs(_points[index].X - _points[index - 1].X) * MathF.Abs(unit.X)) + (MathF.Abs(_points[index].Y - _points[index - 1].Y) * MathF.Abs(unit.Y));
    }

    /// <summary>
    /// Draws a relation's line with <paramref name="kind"/> into <paramref name="curve"/> as cubic segments and
    /// returns the way it arrives, which the head points along. <paramref name="along"/> is a relation between
    /// neighbours on one lane, whose legs run across; <paramref name="under"/> one below its lane, whose middle leg does.
    /// </summary>
    internal static Vector2 Draw(ReadOnlySpan<Vector2> route, bool along, bool under, CurveKind kind, List<Vector2> curve) {
        // A stepped route gains at most two turns a leg, and the walk one lead-in point.
        int capacity = (route.Length * 3) + 1;
        Span<Vector2> points = capacity <= 64 ? stackalloc Vector2[capacity] : new Vector2[capacity];
        Span<bool> across = capacity <= 64 ? stackalloc bool[capacity] : new bool[capacity];
        var legs = new Legs(points, across, kind);
        bool stepped = kind is CurveKind.Step or CurveKind.StepBefore or CurveKind.StepAfter;
        Span<Vector2> moved = stackalloc Vector2[4];
        scoped ReadOnlySpan<Vector2> source = route;
        if (stepped && kind != CurveKind.Step && route.Length == 4) {
            route.CopyTo(moved);
            MoveStep(kind, moved);
            source = moved;
        }
        for (int index = 0; index < source.Length; index++) {
            bool axis = along || (under && index == 2);
            if (stepped && index > 0)
                Step(ref legs, source[index], axis, index == source.Length - 1 ? HeadLength : 0);
            legs.Add(source[index], axis);
        }
        int last = legs.Last;
        legs.Direction(last - 1, last, legs.Across(last));
        Vector2 arrival = legs.Unit;
        legs.Move(last, legs[last] - (arrival * HeadLength));
        // A curve into the head runs straight for a little way first, where there is room.
        float lead = !legs.Straight(last) || legs.Turns(last - 1) ? MathF.Min(Lead, legs.Along(last, arrival) / 4) : 0;
        if (lead >= 1)
            legs.Insert(last, legs[last] - (arrival * lead));
        curve.Clear();
        curve.Add(legs[0]);
        for (int index = 1; index <= legs.Last; index++) {
            if (!legs.Straight(index))
                Sweep(ref legs, index, curve);
            else if (legs.Turns(index))
                Corner(ref legs, index, stepped, curve);
            else if (!legs.MidRun(index))
                LineTo(curve, legs[index]);
        }
        return arrival;
    }

    /// <summary>Where a step turns between two coordinates: near the start, near the end or halfway (stepCorner).</summary>
    private static float StepCorner(CurveKind kind, float from, float to, float endTrim) {
        float sign = MathF.Sign(to - from);
        // The step stays clear of the head's room and, on a short leg, within a quarter of what is left.
        float inset = MathF.Min(StepInset, MathF.Max(0, MathF.Abs(to - from) - endTrim) / 4);
        return kind switch {
            CurveKind.StepBefore => from + (sign * inset),
            CurveKind.StepAfter => to - (sign * (endTrim + inset)),
            _ => (from + to) / 2,
        };
    }

    /// <summary>
    /// A route that goes along, across and along again, with the across leg moved to where <c>stepBefore</c> or
    /// <c>stepAfter</c> turns (movedStep). The leg moves only where it already lies between the ends, clear of the head.
    /// </summary>
    private static void MoveStep(CurveKind kind, Span<Vector2> route) {
        Vector2 a = route[0], b = route[1], c = route[2], d = route[3];
        if (Same(a.X, b.X) && Same(b.Y, c.Y) && Same(c.X, d.X)) {
            if (Between(b.Y, a.Y, d.Y))
                route[1].Y = route[2].Y = StepCorner(kind, a.Y, d.Y, HeadLength);
        }
        else if (Same(a.Y, b.Y) && Same(b.X, c.X) && Same(c.Y, d.Y) && Between(b.X, a.X, d.X)) {
            route[1].X = route[2].X = StepCorner(kind, a.X, d.X, HeadLength);
        }

        static bool Same(float left, float right) {
            return MathF.Abs(left - right) < Near;
        }

        static bool Between(float at, float from, float to) {
            float sign = MathF.Sign(to - from);
            return sign != 0 && sign * (at - from) > 0 && sign * (to - (sign * HeadLength) - at) > 0;
        }
    }

    /// <summary>Adds the turn of a stepped route between the last point and the next, where they are not in line.</summary>
    private static void Step(ref Legs legs, Vector2 next, bool across, float endTrim) {
        Vector2 previous = legs[legs.Last];
        if (MathF.Abs(next.X - previous.X) < Near || MathF.Abs(next.Y - previous.Y) < Near)
            return;
        if (across) {
            float x = StepCorner(legs.Kind, previous.X, next.X, endTrim);
            Turn(ref legs, new(x, previous.Y), previous, next, across);
            Turn(ref legs, new(x, next.Y), previous, next, across);
        }
        else {
            float y = StepCorner(legs.Kind, previous.Y, next.Y, endTrim);
            Turn(ref legs, new(previous.X, y), previous, next, across);
            Turn(ref legs, new(next.X, y), previous, next, across);
        }
    }

    private static void Turn(ref Legs legs, Vector2 point, Vector2 previous, Vector2 next, bool across) {
        if (!IsNear(point, previous) && !IsNear(point, next))
            legs.Add(point, across);
    }

    private static bool IsNear(Vector2 left, Vector2 right) => MathF.Abs(left.X - right.X) < Near && MathF.Abs(left.Y - right.Y) < Near;

    /// <summary>Whether the cubic segment from <paramref name="at"/> on is a straight line, as <see cref="LineTo"/> writes one.</summary>
    internal static bool IsRun(List<Vector2> curve, int at) =>
        curve[at + 1] == Between.Lerp(curve[at], curve[at + 3], 1 / 3f) && curve[at + 2] == Between.Lerp(curve[at], curve[at + 3], 2 / 3f);

    private static void LineTo(List<Vector2> curve, Vector2 point) {
        Vector2 at = curve[^1];
        if (IsNear(point, at))
            return;
        curve.Add(Between.Lerp(at, point, 1 / 3f));
        curve.Add(Between.Lerp(at, point, 2 / 3f));
        curve.Add(point);
    }

    /// <summary>One S along the flow to a point that is not in line with the one before it.</summary>
    private static void Sweep(ref Legs legs, int index, List<Vector2> curve) {
        Vector2 at = curve[^1], to = legs[index];
        bool down = !legs.Across(index);
        float run = down ? to.Y - at.Y : to.X - at.X, off = down ? to.X - at.X : to.Y - at.Y;
        // The S-curve handle factor of the layered engine's ease.
        float ease = MathF.Max(0.25f, MathF.Min(0.5f, 4 * MathF.Abs(run) / (off == 0 ? 1 : MathF.Abs(off))));
        float reach = MathF.Sign(run) * MathF.Abs(run) * ease;
        Vector2 handle = down ? new(0, reach) : new(reach, 0);
        curve.Add(at + handle);
        curve.Add(to - handle);
        curve.Add(to);
    }

    /// <summary>The right-angle turn at a point: an arc under <c>rounded</c>, the point itself under a step, else a wide turn.</summary>
    private static void Corner(ref Legs legs, int index, bool stepped, List<Vector2> curve) {
        Vector2 point = legs[index];
        float before = legs.Turns(index - 1) ? legs.Length(index) / 2 : legs.Length(index);
        float after = legs.Turns(index + 1) ? legs.Length(index + 1) / 2 : legs.Length(index + 1);
        bool rounded = legs.Kind == CurveKind.Rounded;
        if (rounded)
            before = after = MathF.Min(Radius, MathF.Min(before, after));
        if (stepped || before == 0) {
            LineTo(curve, point);
            return;
        }
        legs.Direction(index - 1, index, legs.Across(index));
        Vector2 into = legs.Unit;
        legs.Direction(index, index + 1, legs.Across(index + 1));
        Vector2 leave = legs.Unit;
        LineTo(curve, point - (into * before));
        float reach = rounded ? 1 - Kappa : 1 - Handle;
        curve.Add(point - (into * before * reach));
        curve.Add(point + (leave * after * reach));
        curve.Add(point + (leave * after));
    }
}
