using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>
/// The relations' routes, as Mermaid 13 lays them out: where each relation between lanes leaves its box and on which corner a self
/// loop hangs (diagram-eventmodeling/src/layout/self-loop.ts), then the ways round the boxes that a relation would meet (detour.ts).
/// </summary>
internal static partial class EventModelingLayout {
    private const float LoopDepth = 25, LoopWidth = 20, LoopInset = 10, HeadWidth = 7, LaneGap = 10;

    /// <summary>A closed range along an axis.</summary>
    private readonly record struct Reach(float Low, float High) {
        internal bool Empty => Low > High;
        internal Reach Meet(Reach other) => new(MathF.Max(Low, other.Low), MathF.Min(High, other.High));
        internal float Clamp(float value) => MathF.Max(Low, MathF.Min(High, value));
    }

    private static bool IsLoop(Relation relation) => relation.Source == relation.Target;

    /// <summary>Routes the relations between the placed boxes.</summary>
    private static void Route(ref LowerState state) {
        List<Box> boxes = state.Boxes;
        List<Relation> relations = state.Relations;
        for (int row = 0; row < state.Lanes.Count; row++)
            state.Lanes[row].Place = row;
        foreach (Box box in boxes)
            box.Y = box.Lane.Y + 15;
        PlanDepartures(boxes, relations);
        var routes = new List<List<Vector2>>(relations.Count);
        state.Routes = routes;
        foreach (Relation relation in relations) {
            Box begin = boxes[relation.Source], end = boxes[relation.Target];
            if (IsLoop(relation) || relation.Channel > 0) {
                float channel = IsLoop(relation) ? begin.Y + begin.Height + LoopDepth : begin.Lane.Y + relation.Channel;
                routes.Add([new(relation.FromX, begin.Y + begin.Height), new(relation.FromX, channel), new(relation.ToX, channel), new(relation.ToX, end.Y + end.Height)]);
            }
            else if (begin.Lane == end.Lane) {
                routes.Add([new(begin.X + begin.Width, begin.Y + (begin.Height / 2)), new(end.X, end.Y + (end.Height / 2))]);
            }
            else {
                bool down = end.Lane.Place > begin.Lane.Place;
                routes.Add([new(relation.FromX, down ? begin.Y + begin.Height : begin.Y), new(relation.ToX, down ? end.Y : end.Y + end.Height)]);
            }
        }
        new Detours(ref state).Apply();
    }

    /// <summary>
    /// Where the relations between lanes leave (<see cref="Relation.FromX"/>) and enter, and the legs of the self loops. Those that leave
    /// one side of a box leave from points of their own, in the order of their targets: the first at two thirds of its width, the others
    /// right of it. Under a box with a self loop they leave left of the loop; where one would cross it, the loop moves to the left corner,
    /// or to the middle when a relation comes up into that corner.
    /// </summary>
    private static void PlanDepartures(List<Box> boxes, List<Relation> relations) {
        // The relations that leave a side (twice the box, plus 1 for its bottom), by their targets.
        var leaving = new List<(int Side, float TargetX, int Index)>();
        var loops = new Dictionary<int, (bool Under, List<Vector2>? Arrivals)>();
        for (int index = 0; index < relations.Count; index++) {
            Relation relation = relations[index];
            Box begin = boxes[relation.Source], end = boxes[relation.Target];
            if (IsLoop(relation)) {
                loops.TryAdd(relation.Source, default);
            }
            else if (begin.Lane != end.Lane) {
                relation.ToX = end.X + (end.Width / 3);
                leaving.Add(((2 * relation.Source) + (end.Lane.Place > begin.Lane.Place ? 1 : 0), relation.ToX, index));
            }
        }
        leaving.Sort();
        Span<(int Side, float TargetX, int Index)> all = CollectionsMarshal.AsSpan(leaving);
        for (int first = 0, next; first < all.Length; first = next) {
            Box box = boxes[all[first].Side / 2];
            for (next = first; next < all.Length && all[next].Side == all[first].Side; next++) { }
            for (int i = first; i < next; i++)
                relations[all[i].Index].FromX = Departure(box, i - first, next - first);
        }
        if (loops.Count == 0)
            return;
        foreach (Relation relation in relations) {
            if (IsLoop(relation))
                continue;
            if (relation.Channel > 0) {
                foreach (int box in (ReadOnlySpan<int>)[relation.Source, relation.Target]) {
                    if (loops.TryGetValue(box, out (bool Under, List<Vector2>? Arrivals) loop))
                        loops[box] = loop with { Under = true };
                }
            }
            else if (boxes[relation.Source].Lane.Place > boxes[relation.Target].Lane.Place && loops.TryGetValue(relation.Target, out (bool Under, List<Vector2>? Arrivals) loop)) {
                loop.Arrivals ??= [];
                loop.Arrivals.Add(new(relation.FromX, boxes[relation.Source].Y));
                loops[relation.Target] = loop;
            }
        }
        var legs = new Dictionary<int, (float From, float To)>();
        foreach ((int index, (bool under, List<Vector2>? arrivals)) in loops) {
            Box box = boxes[index];
            int first = all.BinarySearch(((2 * index) + 1, float.NegativeInfinity, 0));
            first = first < 0 ? ~first : first;
            int next = first;
            while (next < all.Length && all[next].Side == (2 * index) + 1)
                next++;
            legs[index] = LoopLegs(box, under, arrivals, all[first..next], boxes, relations);
        }
        foreach (Relation relation in relations) {
            if (IsLoop(relation))
                (relation.FromX, relation.ToX) = legs[relation.Source];
        }
    }

    private static float Departure(Box box, int index, int count) =>
        box.X + (box.Width * 2 / 3) + (index == 0 ? 0 : box.Width / 3 * index / (count + 1));

    /// <summary>The legs of the self loop of <paramref name="box"/>, whose relations down (<paramref name="downs"/>) move where it stays on the right.</summary>
    private static (float From, float To) LoopLegs(Box box, bool under, List<Vector2>? arrivals, ReadOnlySpan<(int Side, float TargetX, int Index)> downs, List<Box> boxes, List<Relation> relations) {
        float bottom = box.Y + box.Height, right = box.X + box.Width - LoopInset, leg = right - LoopWidth, twoThirds = box.X + (box.Width * 2 / 3);
        float last = twoThirds < leg ? twoThirds : leg - 8;
        bool clear = true;
        for (int i = 0; i < downs.Length && clear; i++)
            clear = !Meets(new(Before(i, downs.Length), bottom), new(downs[i].TargetX, boxes[relations[downs[i].Index].Target].Y), new(leg, bottom), new(right, bottom + LoopDepth));
        if (clear) {
            for (int i = 0; i < downs.Length; i++)
                relations[downs[i].Index].FromX = Before(i, downs.Length);
            return (leg, right);
        }
        (float From, float To) left = (box.X + LoopInset + LoopWidth, box.X + LoopInset);
        float middle = box.X + ((box.Width - LoopWidth) / 2);
        return under || ClearsArrivals(left.To, left.From) || !ClearsArrivals(middle, middle + LoopWidth) ? left : (middle, middle + LoopWidth);

        float Before(int index, int count) {
            return last - (box.Width / 3 * (count - 1 - index) / (count + 1));
        }

        bool ClearsArrivals(float low, float high) {
            if (arrivals is null)
                return true;
            Vector2 target = new(box.X + (box.Width / 3), bottom);
            foreach (Vector2 from in arrivals) {
                if (Meets(from, target, new(low - (HeadWidth / 2), bottom), new(high + (HeadWidth / 2), bottom + LoopDepth)))
                    return false;
            }
            return true;
        }
    }

    /// <summary>Whether the segment meets the closed box from <paramref name="min"/> to <paramref name="max"/> (shared/src/layout/segment-clip.ts).</summary>
    private static bool Meets(Vector2 start, Vector2 end, Vector2 min, Vector2 max) => Clip(start, end, min, max, out _, out _);

    private static bool Clip(Vector2 start, Vector2 end, Vector2 min, Vector2 max, out float enter, out float leave) {
        Vector2 delta = end - start;
        (enter, leave) = (0, 1);
        return Side(-delta.X, start.X - min.X, ref enter, ref leave) && Side(delta.X, max.X - start.X, ref enter, ref leave)
            && Side(-delta.Y, start.Y - min.Y, ref enter, ref leave) && Side(delta.Y, max.Y - start.Y, ref enter, ref leave) && enter <= leave;

        static bool Side(float delta, float room, ref float enter, ref float leave) {
            if (delta == 0)
                return room >= 0;
            if (delta < 0)
                enter = MathF.Max(enter, room / delta);
            else
                leave = MathF.Min(leave, room / delta);
            return true;
        }
    }

    /// <summary>
    /// The relations between lanes that come within <see cref="Near"/> of a box other than their two, drawn round it from upright and level
    /// pieces: the column between the lanes stays <see cref="Clearance"/> clear of their boxes and labels, and runs across lie in the gaps
    /// beside the two boxes' lanes. Fewest jogs first, then the shortest run across. Runs, columns and ends keep apart from those of the
    /// detours before. One that no detour fits goes round all the boxes, where Mermaid 13 leaves it across them.
    /// </summary>
    private sealed class Detours(ref LowerState state) {
        private const float Near = 5, Clearance = 10, Step = 8, RunStep = 3, Outside = 100, CellWidth = 80;

        private readonly record struct Run(int Gap, int Level, Reach Span);

        private readonly record struct Column(float X, Reach Span);

        private readonly List<Lane> _lanes = state.Lanes;
        private readonly List<Box> _boxes = state.Boxes;
        private readonly List<Relation> _relations = state.Relations;
        private readonly List<List<Vector2>> _routes = state.Routes;
        private readonly float _outside = state.Right + 15, _labelLeft = state.Padding + 30, _laneSpacing = state.LaneSpacing;
        private readonly LabelFont _laneFont = state.LaneFont;
        private readonly bool _laneBold = state.LaneBold;
        private readonly int[][] _rows = new int[state.Lanes.Count][];
        private readonly Reach[] _bands = new Reach[state.Lanes.Count];
        private readonly Dictionary<int, Reach> _loops = [];
        // The runs of a gap and level in the order of their starts; the columns by cell; the ends and the last segments on a box's side.
        private readonly Dictionary<(int Gap, int Level), List<Run>> _runs = [];
        private readonly Dictionary<int, List<Column>> _columns = [];
        private readonly Dictionary<int, List<float>> _ends = [];
        private readonly Dictionary<int, Dictionary<int, (Vector2 From, Vector2 To)>> _arrivals = [];
        private int _round;
        private readonly List<Reach> _blocked = [], _free = [];
        private readonly List<(int Jogs, float Cost, float X)> _candidates = [];

        internal void Apply() {
            bool any = false;
            Array.Fill(_bands, new(float.PositiveInfinity, float.NegativeInfinity));
            for (int row = 0; row < _rows.Length; row++) {
                _rows[row] = [.. _lanes[row].Boxes];
                _rows[row].AsSpan().Sort((a, b) => _boxes[a].X.CompareTo(_boxes[b].X));
            }
            foreach (Box box in _boxes) {
                ref Reach band = ref _bands[box.Lane.Place];
                band = new(MathF.Min(band.Low, box.Y), MathF.Max(band.High, box.Y + box.Height));
            }
            for (int index = 0; index < _relations.Count && !any; index++)
                any = Crosses(index) && MeetsAnother(index, _routes[index][0], _routes[index][1]);
            if (!any)
                return;
            for (int index = 0; index < _relations.Count; index++) {
                Relation relation = _relations[index];
                List<Vector2> route = _routes[index];
                Ends(relation.Source, route[0].Y)?.Add(route[0].X);
                Ends(relation.Target, route[^1].Y)?.Add(route[^1].X);
                if (IsLoop(relation))
                    _loops[relation.Source] = new(MathF.Min(relation.FromX, relation.ToX), MathF.Max(relation.FromX, relation.ToX));
                if (Crosses(index))
                    Arrive(index, route);
            }
            for (int index = 0; index < _relations.Count; index++) {
                if (!Crosses(index) || !MeetsAnother(index, _routes[index][0], _routes[index][1]))
                    continue;
                if ((_arrivals[ArrivalSide(index)].Count > 1 ? Fan(index) : null) is { } fan) {
                    _routes[index] = fan;
                }
                else if (Detour(index) is { } detour) {
                    _routes[index] = detour;
                }
                else {
                    _routes[index] = Round(index);
                    continue;
                }
                Arrive(index, _routes[index]);
            }
        }

        /// <summary>Whether the relation runs between two lanes.</summary>
        private bool Crosses(int index) => _boxes[_relations[index].Source].Lane != _boxes[_relations[index].Target].Lane;

        private bool Down(int index) => _boxes[_relations[index].Target].Lane.Place > _boxes[_relations[index].Source].Lane.Place;

        /// <summary>The side of its target that the relation enters: twice the box, plus 1 for its bottom.</summary>
        private int ArrivalSide(int index) => (2 * _relations[index].Target) + (Down(index) ? 0 : 1);

        private void Arrive(int index, List<Vector2> route) {
            ref Dictionary<int, (Vector2, Vector2)>? arrivals = ref CollectionsMarshal.GetValueRefOrAddDefault(_arrivals, ArrivalSide(index), out _);
            (arrivals ??= [])[index] = (route[^2], route[^1]);
        }

        /// <summary>Past the lanes' right end, for a relation that no detour fits; the next ones run beside it.</summary>
        private List<Vector2> Round(int index) {
            float inset = _round++ % 4 * RunStep;
            (Vector2 from, Vector2 to) = (_routes[index][0], _routes[index][1]);
            Lane begin = _boxes[_relations[index].Source].Lane, end = _boxes[_relations[index].Target].Lane;
            float first = Down(index) ? begin.Y + begin.Height - 3 - inset : begin.Y + 3 + inset, last = Down(index) ? end.Y + 3 + inset : end.Y + end.Height - 3 - inset;
            return [from, new(from.X, first), new(_outside - inset, first), new(_outside - inset, last), new(to.X, last), to];
        }

        /// <summary>
        /// A level run across a fan of arrows into one side would cut the inner ones: the relation steps away from its box and then goes
        /// straight to the shared tip, where that is clear.
        /// </summary>
        private List<Vector2>? Fan(int index) {
            Relation relation = _relations[index];
            (Vector2 from, Vector2 to) = (_routes[index][0], _routes[index][1]);
            if (Math.Abs(_boxes[relation.Source].Lane.Place - _boxes[relation.Target].Lane.Place) != 1 || MathF.Abs(to.Y - from.Y) <= Clearance)
                return null;
            Vector2 bend = new(from.X, from.Y + (Down(index) ? Clearance : -Clearance));
            List<Vector2> route = [from, bend, to];
            if (!UprightsFree(route, from.X, from.X) || MeetsAnother(index, bend, to))
                return null;
            foreach ((int other, (Vector2 start, Vector2 end)) in _arrivals[ArrivalSide(index)]) {
                if (other != index && ShareRun(bend, to, start, end))
                    return null;
            }
            Take(index, default, default, route);
            return route;
        }

        /// <summary>Whether two segments lie on one line, within <see cref="Near"/>, and overlap by more than that.</summary>
        private static bool ShareRun(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            Vector2 run = b - a;
            float length = run.Length();
            if (length <= Near || Off(c) > Near || Off(d) > Near)
                return false;
            float first = Vector2.Dot(run, c - a) / length, second = Vector2.Dot(run, d - a) / length;
            return MathF.Min(length, MathF.Max(first, second)) - MathF.Max(0, MathF.Min(first, second)) > Near;

            float Off(Vector2 point) {
                return MathF.Abs((run.X * (point.Y - a.Y)) - (run.Y * (point.X - a.X))) / length;
            }
        }

        /// <summary>The ends on the side of a box at <paramref name="y"/>; null where that is neither its top nor its bottom.</summary>
        private List<float>? Ends(int box, float y) {
            int side = y == _boxes[box].Y ? 0 : y == _boxes[box].Y + _boxes[box].Height ? 1 : -1;
            return side < 0 ? null : CollectionsMarshal.GetValueRefOrAddDefault(_ends, (2 * box) + side, out _) ??= [];
        }

        /// <summary>The first box in <paramref name="row"/>, in the order of their places, that reaches past <paramref name="low"/>.</summary>
        private int FirstPast(int[] row, float low, float pad) {
            int from = 0, to = row.Length;
            while (from < to) {
                int middle = (from + to) >> 1;
                if (_boxes[row[middle]].X + _boxes[row[middle]].Width + pad < low)
                    from = middle + 1;
                else
                    to = middle;
            }
            return from;
        }

        /// <summary>Whether the segment comes within <see cref="Near"/> of a box other than the relation's two.</summary>
        private bool MeetsAnother(int index, Vector2 from, Vector2 to) {
            (int source, int target) = (_relations[index].Source, _relations[index].Target);
            (int first, int last) = (_boxes[source].Lane.Place, _boxes[target].Lane.Place);
            for (int lane = Math.Min(first, last); lane <= Math.Max(first, last); lane++) {
                if (!Within(from, to, new(_bands[lane].Low - Near, _bands[lane].High + Near), out Reach across))
                    continue;
                int[] row = _rows[lane];
                for (int i = FirstPast(row, across.Low, Near); i < row.Length && _boxes[row[i]].X - Near <= across.High; i++) {
                    if (row[i] == source || row[i] == target)
                        continue;
                    Box box = _boxes[row[i]];
                    if (Clip(from, to, new(box.X - Near, box.Y - Near), new(box.X + box.Width + Near, box.Y + box.Height + Near), out float enter, out float leave) && leave > enter)
                        return true;
                }
            }
            return false;
        }

        /// <summary>The places the segment takes across while it is within <paramref name="rows"/>.</summary>
        private static bool Within(Vector2 from, Vector2 to, Reach rows, out Reach across) {
            float fall = to.Y - from.Y;
            across = new(MathF.Min(from.X, to.X), MathF.Max(from.X, to.X));
            if (fall == 0)
                return from.Y >= rows.Low && from.Y <= rows.High;
            float a = (rows.Low - from.Y) / fall, b = (rows.High - from.Y) / fall;
            float enter = MathF.Max(0, MathF.Min(a, b)), leave = MathF.Min(1, MathF.Max(a, b));
            if (!(enter <= leave))
                return false;
            float start = from.X + ((to.X - from.X) * enter), end = from.X + ((to.X - from.X) * leave);
            across = new(MathF.Min(start, end), MathF.Max(start, end));
            return true;
        }

        private static Reach Inner(Box box) => new(box.X + Clearance, box.X + box.Width - Clearance);

        /// <summary>The detour with the fewest jogs, then the shortest way across, that fits.</summary>
        private List<Vector2>? Detour(int index) {
            Box begin = _boxes[_relations[index].Source], end = _boxes[_relations[index].Target];
            (Vector2 from, Vector2 to) = (_routes[index][0], _routes[index][1]);
            Reach rows = new(MathF.Min(from.Y, to.Y), MathF.Max(from.Y, to.Y));
            Reach first = new(begin.X - Outside, begin.X + begin.Width + Outside), second = new(end.X - Outside, end.X + end.Width + Outside);
            if (second.Low < first.Low)
                (first, second) = (second, first);
            _free.Clear();
            if (first.High >= second.Low) {
                AddFree(begin, end, new(first.Low, MathF.Max(first.High, second.High)), rows);
            }
            else {
                AddFree(begin, end, first, rows);
                AddFree(begin, end, second, rows);
            }
            _candidates.Clear();
            float middle = (from.X + to.X) / 2;
            foreach (Reach free in _free) {
                Add(0, free.Meet(Inner(begin)).Meet(Inner(end)), middle);
                Add(1, free.Meet(Inner(begin)), to.X);
                Add(2, free.Meet(Inner(end)), from.X);
                Add(3, free, middle);
            }
            _candidates.Sort();
            foreach ((int jogs, _, float x) in _candidates) {
                if (Placed(index, jogs, x) is { } route)
                    return route;
            }
            return null;

            void Add(int jogs, Reach room, float aim) {
                if (room.Empty)
                    return;
                float x = room.Clamp(aim);
                _candidates.Add((jogs, MathF.Abs(x - from.X) + MathF.Abs(x - to.X), x));
            }
        }

        /// <summary>Adds the parts of <paramref name="reach"/> clear of every box and label of the lanes between, and of the columns taken.</summary>
        private void AddFree(Box begin, Box end, Reach reach, Reach rows) {
            _blocked.Clear();
            (int first, int last) = (Math.Min(begin.Lane.Place, end.Lane.Place), Math.Max(begin.Lane.Place, end.Lane.Place));
            for (int lane = first + 1; lane < last; lane++) {
                int[] row = _rows[lane];
                for (int i = FirstPast(row, reach.Low, Clearance); i < row.Length && _boxes[row[i]].X - Clearance <= reach.High; i++)
                    _blocked.Add(new(_boxes[row[i]].X - Clearance, _boxes[row[i]].X + _boxes[row[i]].Width + Clearance));
                _blocked.Add(new(_labelLeft - Clearance, _labelLeft + LaneLabelWidth(_lanes[lane].Label, _laneFont, _laneBold, _laneSpacing) + Clearance));
            }
            for (int cell = Cell(reach.Low - Step); cell <= Cell(reach.High + Step); cell++) {
                if (!_columns.TryGetValue(cell, out List<Column>? columns))
                    continue;
                foreach (Column column in columns) {
                    if (column.Span.Low < rows.High && rows.Low < column.Span.High)
                        _blocked.Add(new(column.X - Step, column.X + Step));
                }
            }
            _blocked.Sort(static (a, b) => a.Low.CompareTo(b.Low));
            float x = reach.Low;
            foreach (Reach blocked in _blocked) {
                if (blocked.Low > x)
                    _free.Add(new(x, MathF.Min(blocked.Low, reach.High)));
                x = MathF.Max(x, blocked.High);
                if (x > reach.High)
                    return;
            }
            _free.Add(new(x, reach.High));
        }

        private static int Cell(float x) => (int)MathF.Floor(x / CellWidth);

        /// <summary>The route by the column at <paramref name="x"/>, its runs and ends taken; null where one of them does not fit.</summary>
        private List<Vector2>? Placed(int index, int jogs, float x) {
            Relation relation = _relations[index];
            (Vector2 from, Vector2 to) = (_routes[index][0], _routes[index][1]);
            float start = jogs is 0 or 1 ? x : Toward(relation.Source, from, x), end = jogs is 0 or 2 ? x : Toward(relation.Target, to, x);
            if (!EndFits(relation.Source, from, start) || !EndFits(relation.Target, to, end))
                return null;
            bool down = Down(index);
            // The gap below lane n is n; a run steps first away from the target, so the last leg stays long.
            int begin = _boxes[relation.Source].Lane.Place, finish = _boxes[relation.Target].Lane.Place, away = down ? -1 : 1;
            Run? first = null, second = null;
            List<Vector2> route = [new(start, from.Y)];
            if (start != x) {
                if ((first = FreeRun(down ? begin : begin - 1, new(MathF.Min(start, x), MathF.Max(start, x)), null)) is not { } run)
                    return null;
                float y = Middle(run.Gap) + (away * run.Level * RunStep);
                route.Add(new(start, y));
                route.Add(new(x, y));
            }
            if (end != x) {
                if ((second = FreeRun(down ? finish - 1 : finish, new(MathF.Min(end, x), MathF.Max(end, x)), first)) is not { } run)
                    return null;
                float y = Middle(run.Gap) + (away * run.Level * RunStep);
                route.Add(new(x, y));
                route.Add(new(end, y));
            }
            route.Add(new(end, to.Y));
            if (!UprightsFree(route, from.X, to.X))
                return null;
            Take(index, first, second, route);
            return route;
        }

        private float Middle(int gap) => _lanes[gap].Y + _lanes[gap].Height + (LaneGap / 2);

        private static bool Apart(Run run, Reach span) => run.Span.High + Step <= span.Low || span.High + Step <= run.Span.Low;

        /// <summary>The first level of the gap, its middle and then a step to either side, where the span keeps clear of the runs there and of <paramref name="own"/>.</summary>
        private Run? FreeRun(int gap, Reach span, Run? own) {
            foreach (int level in (ReadOnlySpan<int>)[0, 1, -1]) {
                if (own is { } run && run.Gap == gap && run.Level == level && !Apart(run, span))
                    continue;
                if (_runs.TryGetValue((gap, level), out List<Run>? runs)) {
                    int after = FirstAfter(runs, span.Low);
                    if ((after > 0 && !Apart(runs[after - 1], span)) || (after < runs.Count && !Apart(runs[after], span)))
                        continue;
                }
                return new(gap, level, span);
            }
            return null;
        }

        private static int FirstAfter(List<Run> runs, float x) {
            int from = 0, to = runs.Count;
            while (from < to) {
                int middle = (from + to) >> 1;
                if (runs[middle].Span.Low < x)
                    from = middle + 1;
                else
                    to = middle;
            }
            return from;
        }

        /// <summary>No upright part comes within a step of a column beside it; one at an end the relation kept only may not lie on one.</summary>
        private bool UprightsFree(List<Vector2> route, float keptFrom, float keptTo) {
            for (int i = 1; i < route.Count; i++) {
                if (route[i - 1].X != route[i].X || route[i - 1].Y == route[i].Y)
                    continue;
                float x = route[i].X, low = MathF.Min(route[i - 1].Y, route[i].Y), high = MathF.Max(route[i - 1].Y, route[i].Y);
                bool kept = x == keptFrom || x == keptTo;
                for (int cell = Cell(x - Step); cell <= Cell(x + Step); cell++) {
                    if (!_columns.TryGetValue(cell, out List<Column>? columns))
                        continue;
                    foreach (Column column in columns) {
                        if ((kept ? column.X == x : MathF.Abs(column.X - x) < Step) && column.Span.High > low && high > column.Span.Low)
                            return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Where a relation that jogs leaves or enters its box: as near the column as its edge allows, or at its first place when that is too near another end.</summary>
        private float Toward(int box, Vector2 at, float x) {
            float near = Inner(_boxes[box]).Clamp(x);
            return EndFits(box, at, near) ? near : at.X;
        }

        /// <summary>A moved end keeps a step from the other ends and the self loop on its side of the box.</summary>
        private bool EndFits(int box, Vector2 was, float x) {
            if (x == was.X)
                return true;
            if (was.Y == _boxes[box].Y + _boxes[box].Height && _loops.TryGetValue(box, out Reach loop) && x > loop.Low - Step && x < loop.High + Step)
                return false;
            bool own = false;
            foreach (float other in Ends(box, was.Y)!) {
                if (!own && other == was.X)
                    own = true;
                else if (MathF.Abs(other - x) < Step)
                    return false;
            }
            return true;
        }

        /// <summary>Records the runs, the upright parts and the moved ends of a detour.</summary>
        private void Take(int index, Run? first, Run? second, List<Vector2> route) {
            foreach (Run? taken in (ReadOnlySpan<Run?>)[first, second]) {
                if (taken is not { } run)
                    continue;
                List<Run> runs = CollectionsMarshal.GetValueRefOrAddDefault(_runs, (run.Gap, run.Level), out _) ??= [];
                runs.Insert(FirstAfter(runs, run.Span.Low), run);
            }
            for (int i = 1; i < route.Count; i++) {
                if (route[i - 1].X == route[i].X && route[i - 1].Y != route[i].Y) {
                    (CollectionsMarshal.GetValueRefOrAddDefault(_columns, Cell(route[i].X), out _) ??= [])
                        .Add(new(route[i].X, new(MathF.Min(route[i - 1].Y, route[i].Y), MathF.Max(route[i - 1].Y, route[i].Y))));
                }
            }
            MoveEnd(_relations[index].Source, _routes[index][0], route[0].X);
            MoveEnd(_relations[index].Target, _routes[index][^1], route[^1].X);
        }

        private void MoveEnd(int box, Vector2 was, float x) {
            List<float> ends = Ends(box, was.Y)!;
            if (ends.IndexOf(was.X) is >= 0 and int at)
                ends[at] = x;
        }
    }
}
