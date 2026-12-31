using System.Numerics;

namespace Diagramma.Layout.Pixels.Compass;

internal static partial class CompassRoutes {
    /// <summary>
    /// Takes the lines of a finished routing off each other: one that shares a track with another, or runs nearer beside it than
    /// <see cref="Near"/>, and is no trunk with it, has the run in question slid past the other as Mermaid's router slides it
    /// (core layout/compass/route.ts <c>slid</c>, <c>foldJog</c>). Mermaid detours each line off those before it, whatever that crosses; here
    /// every other line is known, a line that lies on none keeps its route, and a detour is taken only where it leaves fewer such pairs and
    /// crosses no more lines: of several the one with the fewest pairs, then crossings, then bends.
    /// </summary>
    internal sealed class Tangles {
        /// <summary>Lines nearer than this read as one, for longer than <see cref="Least"/>.</summary>
        private const float Near = 7.75f, Least = 10;

        /// <summary>The most points a route has that is looked at: with an elbow at either end it fits the buffers.</summary>
        private const int MostPoints = 12;

        /// <summary>
        /// Steps one drawing may take: entries of the index read and pairs of runs compared. Past them the lines stay as they are, which is
        /// only so in drawings of thousands of lines.
        /// </summary>
        private const int MostSteps = 8_000_000;

        /// <summary>About as many entries as the index takes, so that many long lines get larger cells.</summary>
        private const float MostEntries = 250_000;

        private readonly List<List<Vector2>> _routes;
        private readonly List<(Vector2 Min, Vector2 Max, int Node, bool Area)> _obstacles;
        private readonly Obstacles _index;
        private readonly C4SpatialGrid _lines = new();
        private readonly int[] _seen;
        private int _query;
        private long _tests;

        /// <param name="routes">The routes, by edge.</param>
        /// <param name="obstacles">The boxes and groups, by item.</param>
        /// <param name="index">The same in a grid.</param>
        internal Tangles(List<List<Vector2>> routes, List<(Vector2 Min, Vector2 Max, int Node, bool Area)> obstacles, Obstacles index) {
            (_routes, _obstacles, _index, _seen) = (routes, obstacles, index, new int[routes.Count]);
            Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
            float whole = 0;
            foreach (List<Vector2> route in routes) {
                for (int i = 0; i < route.Count; i++) {
                    (low, high) = (Vector2.Min(low, route[i]), Vector2.Max(high, route[i]));
                    if (i > 0)
                        whole += Vector2.Distance(route[i - 1], route[i]);
                }
            }
            _lines.Reset(low, high, MathF.Max(64, whole / MostEntries), routes.Count);
            for (int e = 0; e < routes.Count; e++)
                Put(e);
        }

        private void Put(int e) {
            List<Vector2> route = _routes[e];
            for (int i = 1; i < route.Count; i++)
                _lines.Stretch(e, route[i - 1], route[i]);
        }

        /// <summary>What a route costs the drawing: the pairs it makes with other lines, how many it crosses, and its bends.</summary>
        private readonly record struct Cost(int Pairs, int Shared, int Crossings, int Bends) {
            internal bool Beats(in Cost other) =>
                Pairs + Crossings != other.Pairs + other.Crossings ? Pairs + Crossings < other.Pairs + other.Crossings : Pairs != other.Pairs ? Pairs < other.Pairs : Bends < other.Bends;
        }

        /// <summary>Whether the steps are used up.</summary>
        internal bool Spent => _tests + _lines.Walked > MostSteps;

        /// <summary>Whether the edge's route is on or beside another line.</summary>
        internal bool Tangled(int e) => _routes[e].Count <= MostPoints && Of(e, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_routes[e])).Pairs > 0 && !Spent;

        /// <summary>Moves the edge's route off the lines it is on or beside, where that is better; its ends stay on the faces of the two ports.</summary>
        internal void Part(int e, int from, int to, in Port s, in Port t, in Port sFace, in Port tFace, bool bend) {
            List<Vector2> route = _routes[e];
            Buffer16<Vector2> first = default, second = default, third = default, fourth = default;
            Span<Vector2> best = first, elbows = second, moved = third, tried = fourth;
            ReadOnlySpan<Vector2> now = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route);
            Cost cost = Of(e, now), least = cost;
            int kept = 0, length = Elbows(now, elbows);
            Buffer32<float> tracks = default;
            for (int k = 1; k <= length - 3; k++) {
                bool flat = Flat(elbows[k], elbows[k + 1]);
                float at = flat ? elbows[k].Y : elbows[k].X;
                int found = Beside(e, elbows[k], elbows[k + 1], tracks);
                for (int i = 0; i < found; i++) {
                    for (int shift = 0; shift < 4; shift++) {
                        float place = tracks[i] + (shift switch { 0 => Stub, 1 => -Stub, 2 => Room, _ => -Room });
                        if (MathF.Abs(place - at) < 0.5f || Spent)
                            continue;
                        elbows[..length].CopyTo(moved);
                        moved[k] = flat ? new(moved[k].X, place) : new(place, moved[k].Y);
                        moved[k + 1] = flat ? new(moved[k + 1].X, place) : new(place, moved[k + 1].Y);
                        if (!Onward(elbows, moved, k - 1) || !Onward(elbows, moved, k + 1))
                            continue;
                        int count = Points(tried, moved[..length]);
                        Try(tried[..count], best);
                        if (count < 3)
                            continue;
                        // Of two that cross, each still leaves on the other's track: one end moves aside too.
                        for (int side = 0; side < 4; side++) {
                            tried[..count].CopyTo(moved);
                            if (Aside(moved[..count], first: side < 2, side % 2 == 0 ? Stub : -Stub, side < 2 ? sFace : tFace))
                                Try(moved[..count], best);
                        }
                        if (s.Way == t.Way)
                            continue;
                        // Its ends moved along their sides to where the line then leaves straight.
                        FoldJog(tried[..count], in sFace);
                        tried[..count].Reverse();
                        FoldJog(tried[..count], in tFace);
                        tried[..count].Reverse();
                        count = Points(moved, tried[..count]);
                        Try(moved[..count], best);
                    }
                }
            }
            if (kept == 0)
                return;
            route.Clear();
            route.AddRange(best[..kept]);
            Put(e);

            void Try(ReadOnlySpan<Vector2> points, Span<Vector2> best) {
                Cost other = Of(e, points);
                if (other.Pairs >= cost.Pairs || other.Pairs + other.Crossings > cost.Pairs + cost.Crossings || other.Bends > cost.Bends + (bend ? 2 * Math.Max(0, cost.Shared - other.Shared) : 0) || !other.Beats(in least) || !Fits(points, from, to))
                    return;
                (least, kept) = (other, points.Length);
                points.CopyTo(best);
            }

            // Moves an end and the turn after it along the end's side, no farther than that goes.
            static bool Aside(Span<Vector2> points, bool first, float by, in Port face) {
                ref Vector2 end = ref points[first ? 0 : ^1], turn = ref points[first ? 1 : ^2];
                Vector2 shift = Flat(end, turn) ? new(0, by) : new(by, 0), at = Vector2.Clamp(end + shift, Vector2.Min(end, face.Min), Vector2.Max(end, face.Max));
                shift = at - end;
                if (MathF.Abs(shift.X + shift.Y) < Near)
                    return false;
                (end, turn) = (at, turn + shift);
                return true;
            }

            static bool Onward(ReadOnlySpan<Vector2> before, ReadOnlySpan<Vector2> after, int run) {
                return Way(before[run], before[run + 1]) is var way && (way == 0 || Way(after[run], after[run + 1]) == way);
            }

            static int Way(Vector2 a, Vector2 b) {
                return MathF.Sign(b.X - a.X + b.Y - a.Y);
            }
        }

        /// <summary>
        /// Puts one end of the edge's route, which has moved along its side, back at <paramref name="middle"/>, with the run from it, where
        /// that makes no more pairs, crossings or bends and keeps off every box.
        /// </summary>
        internal void Center(int e, int from, int to, bool first, Vector2 middle) {
            List<Vector2> route = _routes[e];
            if (route.Count is < 4 or > MostPoints)
                return;
            Buffer16<Vector2> buffer = default;
            ReadOnlySpan<Vector2> now = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route);
            Span<Vector2> moved = ((Span<Vector2>)buffer)[..now.Length];
            now.CopyTo(moved);
            ref Vector2 end = ref moved[first ? 0 : ^1], turn = ref moved[first ? 1 : ^2];
            Vector2 next = moved[first ? 2 : ^3];
            bool flat = Flat(end, turn);
            // The run after the turn is drawn longer or shorter, never the other way round.
            if (Flat(turn, next) == flat || (flat ? (next.Y - turn.Y) * (next.Y - middle.Y) : (next.X - turn.X) * (next.X - middle.X)) <= 0)
                return;
            (turn, end) = (flat ? new(turn.X, middle.Y) : new(middle.X, turn.Y), middle);
            Cost before = Of(e, now), after = Of(e, moved);
            if (after.Pairs > before.Pairs || after.Crossings > before.Crossings || after.Bends > before.Bends || !Fits(moved, from, to))
                return;
            moved.CopyTo(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route));
            Put(e);
        }

        /// <summary>Whether a route keeps off every box, its ends' own too, and out of the groups that hold neither end.</summary>
        private bool Fits(ReadOnlySpan<Vector2> route, int from, int to) =>
            Clear(route, _obstacles, _index, route[0], from, route[^1], to) && Off(route, _obstacles[from]) && Off(route, _obstacles[to]);

        private static bool Off(ReadOnlySpan<Vector2> route, (Vector2 Min, Vector2 Max, int Node, bool Area) own) {
            for (int i = 1; i < route.Length; i++) {
                if (PixelRoutes.Crosses(route[i - 1], route[i], own.Min + new Vector2(0.5f), own.Max - new Vector2(0.5f)))
                    return false;
            }

            return true;
        }

        private Cost Of(int e, ReadOnlySpan<Vector2> route) {
            int pairs = 0, shared = 0, crossings = 0;
            _query++;
            for (int i = 1; i < route.Length; i++) {
                foreach (int other in _lines.Along(route[i - 1], route[i], Near)) {
                    if (other == e || _seen[other] == _query)
                        continue;
                    _seen[other] = _query;
                    (bool pair, bool track, int crossed) = Meeting(route, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_routes[other]));
                    pairs += pair ? 1 : 0;
                    shared += track ? 1 : 0;
                    crossings += crossed;
                    if (Spent)
                        return new(int.MaxValue / 2, 0, 0, 0);
                }
            }
            return new(pairs, shared, crossings, Math.Max(0, route.Length - 2));
        }

        /// <summary>The lines other edges have on a run or beside it, each once, as many as there is room for.</summary>
        private int Beside(int e, Vector2 a, Vector2 b, Span<float> tracks) {
            int count = 0;
            bool flat = Flat(a, b);
            foreach (int other in _lines.Along(a, b, Near)) {
                if (other == e)
                    continue;
                List<Vector2> route = _routes[other];
                for (int i = 1; i < route.Count && count < 32; i++) {
                    if (!Together(a, b, route[i - 1], route[i]))
                        continue;
                    float at = flat ? route[i].Y : route[i].X;
                    if (tracks[..count].IndexOf(at) < 0)
                        tracks[count++] = at;
                }
            }
            return count;
        }

        /// <summary>Whether two routes lie on or beside each other other than on a trunk from an end they share, and how often they cross.</summary>
        private (bool Pair, bool Shared, int Crossings) Meeting(ReadOnlySpan<Vector2> a, ReadOnlySpan<Vector2> b) {
            // The runs from either end on that both have: a trunk, up to where they part.
            int head = 0, tail = 0, least = Math.Min(a.Length, b.Length);
            while (head < least && Same(a[head], b[head]))
                head++;
            while (tail < least && Same(a[^(tail + 1)], b[^(tail + 1)]))
                tail++;
            bool pair = false, shared = false;
            int crossings = 0;
            for (int i = 1; i < a.Length; i++) {
                for (int j = 1; j < b.Length; j++) {
                    _tests++;
                    if (Together(a[i - 1], a[i], b[j - 1], b[j])) {
                        if ((i == j && i <= head) || (a.Length - i == b.Length - j && a.Length - i <= tail))
                            continue;
                        pair = true;
                        shared |= MathF.Abs(Flat(a[i - 1], a[i]) ? a[i].Y - b[j].Y : a[i].X - b[j].X) < 1;
                    }
                    else if (Cross(a[i - 1], a[i], b[j - 1], b[j])) {
                        crossings++;
                    }
                }
            }
            return (pair, shared, crossings);

            static bool Same(Vector2 p, Vector2 q) {
                return MathF.Abs(p.X - q.X) < Near && MathF.Abs(p.Y - q.Y) < Near;
            }
        }

        private static bool Together(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            bool flat = Flat(a, b);
            if (flat != Flat(c, d))
                return false;
            return flat ? MathF.Abs(a.Y - c.Y) < Near && Overlap(a.X, b.X, c.X, d.X) : MathF.Abs(a.X - c.X) < Near && Overlap(a.Y, b.Y, c.Y, d.Y);

            static bool Overlap(float a, float b, float c, float d) {
                return MathF.Min(MathF.Max(a, b), MathF.Max(c, d)) - MathF.Max(MathF.Min(a, b), MathF.Min(c, d)) > Least;
            }
        }

        private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            if (Flat(a, b) == Flat(c, d))
                return false;
            if (!Flat(a, b))
                (a, b, c, d) = (c, d, a, b);
            return Within(c.X, a.X, b.X) && Within(a.Y, c.Y, d.Y);

            static bool Within(float at, float from, float to) {
                return at > MathF.Min(from, to) + 0.5f && at < MathF.Max(from, to) - 0.5f;
            }
        }
    }
}
