using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// A step of our own after Mermaid 13's, for swimlanes of any type: its router leads a link to a group's
/// middle, whatever stands there, and what comes after it moves no such end. A link that runs through a box or along its border,
/// within the group it comes to from outside, close beside another link, or far round to come back to where it started is led anew,
/// where that crosses nothing more; one along the divider between two regions is so even then.
/// </summary>
internal sealed class LaneDetours {
    /// <summary>How far a link leaves a box or a group straight, which a head or a cardinality needs, and how close it may pass a box.</summary>
    private const float Leave = 20, Clear = 7;
    /// <summary>Two links closer than this cannot be told apart; how far apart one is set; and closer than this they look like one.</summary>
    private const float Cramped = 6, Apart = 12, OnTop = 3;
    /// <summary>What a turn, a crossing, a stretch close beside another link and a box in the way cost, in pixels of length. The search takes no leg as dear as the last.</summary>
    private const float Turn = 40, Crossing = 1000, Beside = 300, Through = 5000;
    /// <summary>Among few lines, running close beside a link costs more than crossing some: such a route is not taken where the old one had less of it.</summary>
    private const float Crowded = 4000, MostCrowded = 50_000;
    /// <summary>The crossings that leading a link off boxes may add for each that it gets out of.</summary>
    private const int MostAdded = 2;
    /// <summary>For so many boxes that a link gets out of, it may run close beside others on one stretch more, though on none on top of them.</summary>
    private const int BoxesForClose = 20;
    /// <summary>The most points of the grid a link is led over, and the most links with a drawing's boxes and links looked at.</summary>
    private const int MostPoints = 60_000, MostPairs = 4_000_000;

    private readonly LayeredGraph _graph;
    private readonly LaneDrawing _lanes;
    private readonly List<(Vector2 Min, Vector2 Max, int Item)> _boxes = [];
    private readonly List<(Vector2 Min, Vector2 Max)> _titles = [], _bands = [];
    /// <summary>The groups in other groups: a lane's border is where links turn.</summary>
    private readonly List<int> _groups = [];
    private readonly List<(Vector2 From, Vector2 To)> _dividers;
    private readonly List<float> _xs = [], _ys = [];

    /// <summary>Whether no link leaves the lanes, which are the drawing.</summary>
    private bool _within;

    /// <summary>The labels as they stand, once they do: what no link is led over.</summary>
    private Vector2[]? _labels;

    private LaneDetours(LayeredGraph graph, LaneDrawing lanes) {
        (_graph, _lanes) = (graph, lanes);
        for (int i = 0; i < graph.Items.Length; i++) {
            if (!IsGroup(i)) {
                _boxes.Add((Low(i), High(i), i));
            }
            else {
                if (graph.Items[i].Parent >= 0)
                    _groups.Add(i);
                if (lanes.Titles[i] is { } title) {
                    _titles.Add(title);
                    if (graph.Items[i].Parent < 0)
                        _bands.Add(title);
                }
            }
        }
        _dividers = LaneRegions.Dividers(graph, lanes);
    }

    /// <summary>Leads the links anew that need it, one after another; none where the drawing's work budget is spent.</summary>
    internal static void Mend(LayeredGraph graph, LaneDrawing lanes, bool within = false) {
        int links = graph.Edges.Length;
        if ((long)links * (links + graph.Items.Length) > MostPairs)
            return;
        LaneDetours detours = new(graph, lanes) { _within = within };
        detours.Mend();
        long spent = LaneWork.Spent;
        detours.LeadOffBoxes(LaneWork.ReserveEnd);
        LaneWork.GiveBack(spent);
    }

    private void Mend() {
        (LayeredGraph graph, LaneDrawing lanes, LaneDetours detours, bool within) = (_graph, _lanes, this, _within);
        int links = graph.Edges.Length;
        if (LaneWork.IsSpent)
            return;
        for (int e = 0; e < links; e++) {
            List<Vector2> route = lanes.Routes[e];
            if (graph.Edges[e].From == graph.Edges[e].To || route.Count < 2)
                continue;
            bool cut = detours.Cut(graph.Edges[e].From, route);
            route.Reverse();
            cut |= detours.Cut(graph.Edges[e].To, route);
            route.Reverse();
            if (cut && !IsOn(route, lanes.Labels[e]))
                lanes.Labels[e] = detours.Middle(e, route);
            if (!detours.Needs(e, route, out bool loop))
                continue;
            if (LaneWork.IsSpent)
                return;
            if (detours.Find(e) is not { } found)
                continue;
            (float cost, int crossings, int faults) = detours.Cost(e, route);
            (float its, int fewer, int left) = detours.Cost(e, found);
            Vector2 label = detours.Middle(e, found);
            // Its label over another's is no better than two lines close together.
            // No link runs along a divider, or through a box but in a flowchart, whatever another way crosses.
            if ((fewer <= crossings || (!within && left >> 16 < faults >> 16) || (detours.IsAlongDivider(route) && !detours.IsAlongDivider(found))) && its < cost && (!loop || Length(found) * 2 < Length(route)) && (faults >= 1 << 16 || !detours.CoversLabel(e, label)))
                (lanes.Routes[e], lanes.Labels[e]) = (found, label);
        }
        for (int e = 0; e < links && !LaneWork.IsSpent; e++) {
            if (graph.Edges[e].From != graph.Edges[e].To && detours.Shorten(e, lanes.Routes[e]) && !LaneLabels.Touches(lanes.Routes[e], lanes.Labels[e], new(graph.Edges[e].LabelWidth, graph.Edges[e].LabelHeight)))
                lanes.Labels[e] = detours.Middle(e, lanes.Routes[e]);
        }
    }

    /// <summary>Whether the grid holds only the lines near a link, and what its steps cost, once known.</summary>
    private bool _near, _tight;
    private float _crowded;
    private float[] _legs = [];

    /// <summary>
    /// Leads the links off the boxes that they still run through, as the whole grid was too large or held no way that crosses few enough: over
    /// the free lines next to those boxes, first the nearest, then more of them. No link comes to lie on another or on a frame for it, or over a title, and beside another only to get
    /// out of many boxes.
    /// </summary>
    private void LeadOffBoxes(long most) {
        for (int e = 0; e < _graph.Edges.Length; e++) {
            List<Vector2> route = _lanes.Routes[e];
            if (_graph.Edges[e].From == _graph.Edges[e].To || route.Count < 2)
                continue;
            if (LaneWork.Spent + _boxes.Count > most)
                return;
            int through = Through(e, route);
            if (through == 0)
                continue;
            (_, int crossings, int faults) = Cost(e, route);
            int along = Along(route);
            // One in the way of many boxes may in the end stand closer to others.
            for (int near = 1; near <= (through < BoxesForClose ? 4 : 8); near *= 2) {
                _tight = near == 8;
                if (Near(e, route, Math.Min(near, 4), most) is not { } found)
                    continue;
                int its = Through(e, found);
                (_, int more, int faulty) = Cost(e, found);
                if (its >= through || faulty >> 16 >= faults >> 16 || Along(found) > along || more > crossings + (MostAdded * (through - its)))
                    continue;
                int closer = (faulty & 0xFFFF) - (faults & 0xFFFF);
                if (closer > (through - its) / BoxesForClose || (closer > 0 && OnOthers(e, found) > OnOthers(e, route)))
                    continue;
                _lanes.Routes[e] = found;
                if (!LaneLabels.Touches(found, _lanes.Labels[e], new(_graph.Edges[e].LabelWidth, _graph.Edges[e].LabelHeight)))
                    _lanes.Labels[e] = Middle(e, found);
                break;
            }
        }

        // How many boxes other than its own a route runs through.
        int Through(int edge, List<Vector2> route) {
            LaneWork.Spend((long)_boxes.Count * (route.Count - 1));
            int count = 0;
            foreach ((Vector2 min, Vector2 max, int item) in _boxes) {
                for (int i = 1; i < route.Count && item != _graph.Edges[edge].From && item != _graph.Edges[edge].To; i++) {
                    if (Meets(route[i - 1], route[i], min, max, 1)) {
                        count++;
                        break;
                    }
                }
            }

            return count;
        }

        // The legs that run along the frame of a group or a lane or go over a title.
        int Along(List<Vector2> route) {
            int count = 0;
            for (int i = 1; i < route.Count; i++) {
                (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
                bool level = high.Y - low.Y < high.X - low.X;
                foreach ((Vector2 min, Vector2 max) in _titles)
                    count += Meets(low, high, min, max, 0) ? 1 : 0;
                for (int g = 0; g < _graph.Items.Length; g++) {
                    if (!IsGroup(g))
                        continue;
                    (Vector2 min, Vector2 max) = (Low(g), High(g));
                    Vector2 shared = Vector2.Min(high, max) - Vector2.Max(low, min);
                    if (level ? shared.X > 24 && MathF.Min(MathF.Abs(low.Y - min.Y), MathF.Abs(low.Y - max.Y)) < Cramped : shared.Y > 24 && MathF.Min(MathF.Abs(low.X - min.X), MathF.Abs(low.X - max.X)) < Cramped)
                        count++;
                }
            }
            LaneWork.Spend((long)(route.Count - 1) * _graph.Items.Length);
            return count;
        }
    }

    /// <summary>On how many stretches of other links a route lies so that the two look like one line.</summary>
    private int OnOthers(int edge, List<Vector2> route) {
        int count = 0;
        for (int i = 1; i < route.Count; i++) {
            (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            bool level = high.Y - low.Y < high.X - low.X;
            for (int other = 0; other < _lanes.Routes.Count; other++) {
                List<Vector2> its = _lanes.Routes[other];
                for (int k = 1; k < its.Count && other != edge; k++) {
                    (Vector2 from, Vector2 to) = (Vector2.Min(its[k - 1], its[k]), Vector2.Max(its[k - 1], its[k]));
                    Vector2 shared = Vector2.Min(high, to) - Vector2.Max(low, from);
                    if ((to.Y - from.Y < to.X - from.X) == level && (level ? shared.X > Cramped && MathF.Abs(low.Y - from.Y) < OnTop : shared.Y > Cramped && MathF.Abs(low.X - from.X) < OnTop))
                        count++;
                }
            }
        }
        LaneWork.Spend((long)(route.Count - 1) * _lanes.Routes.Count);
        return count;
    }

    private static bool Meets(Vector2 a, Vector2 b, Vector2 min, Vector2 max, float room) =>
        MathF.Max(a.X, b.X) > min.X + room && MathF.Min(a.X, b.X) < max.X - room && MathF.Max(a.Y, b.Y) > min.Y + room && MathF.Min(a.Y, b.Y) < max.Y - room;

    /// <summary>The cheapest route over the lines near the boxes in a link's way: so many free ones on each side of them. Null for none, or for more than <paramref name="most"/> steps.</summary>
    private List<Vector2>? Near(int edge, List<Vector2> route, int lines, long most) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        _xs.Clear();
        _ys.Clear();
        float apart = lines < 4 ? Apart : Cramped + 0.5f, beside = _tight ? OnTop + 0.5f : Cramped + 0.5f;
        _sides.Clear();
        AddOwn(link.From);
        AddOwn(link.To);
        foreach (Vector2 point in route) {
            _xs.Add(point.X);
            _ys.Add(point.Y);
        }
        for (int i = 1; i < route.Count; i++) {
            (Vector2 a, Vector2 b) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            (Vector2 low, Vector2 high) = (new(float.PositiveInfinity), new(float.NegativeInfinity));
            foreach ((Vector2 min, Vector2 max, int item) in _boxes) {
                if (item != link.From && item != link.To && Meets(a, b, min, max, 1))
                    (low, high) = (Vector2.Min(low, min), Vector2.Max(high, max));
            }

            LaneWork.Spend(_boxes.Count);
            if (low.X > high.X)
                continue;
            // Past the boxes alone, and as far as the leg runs.
            foreach ((Vector2 from, Vector2 to) in (ReadOnlySpan<(Vector2, Vector2)>)[(low, high), (Vector2.Min(a, low), Vector2.Max(b, high))]) {
                AddFree(_xs, true, low.X - Clear - 1, -1, from.Y - Leave, to.Y + Leave, lines, apart);
                AddFree(_xs, true, high.X + Clear + 1, 1, from.Y - Leave, to.Y + Leave, lines, apart);
                AddFree(_ys, false, low.Y - Clear - 1, -1, from.X - Leave, to.X + Leave, lines, apart);
                AddFree(_ys, false, high.Y + Clear + 1, 1, from.X - Leave, to.X + Leave, lines, apart);
            }
        }
        if (_within) {
            _xs.RemoveAll(x => x < Clear || x > _lanes.Size.X - Clear);
            _ys.RemoveAll(y => y < Clear || y > _lanes.Size.Y - Clear);
        }
        Settle(_xs);
        Settle(_ys);
        // Each step of the grid is looked at once.
        if (_xs.Count == 0 || _ys.Count == 0 || LaneWork.Spent + (2L * _xs.Count * _ys.Count * (_boxes.Count + _groups.Count + _titles.Count + _bands.Count + _graph.Edges.Length)) > most)
            return null;
        // The last search rather crosses a hundred links than run beside a dozen, as such a route would not be taken.
        (_near, _crowded) = (true, lines < 4 ? Crowded : MostCrowded);
        if (_legs.Length < 2 * _xs.Count * _ys.Count)
            _legs = new float[2 * _xs.Count * _ys.Count];
        _legs.AsSpan().Fill(float.NaN);
        List<Vector2>? found = Searched(edge);
        _near = false;
        return found;

        void AddOwn(int item) {
            (Vector2 low, Vector2 high, Vector2 at) = (Low(item), High(item), _lanes.At[item]);
            _xs.AddRange([low.X - Leave, at.X, high.X + Leave]);
            _ys.AddRange([low.Y - Leave, at.Y, high.Y + Leave]);
            if (IsGroup(item))
                return;
            AddSide(item, true, low.Y, at.X, low.X, high.X);
            AddSide(item, true, high.Y, at.X, low.X, high.X);
            AddSide(item, false, low.X, at.Y, low.Y, high.Y);
            AddSide(item, false, high.X, at.Y, low.Y, high.Y);
        }

        // Places on a side of a box where no other link ends, the nearest to its middle either way.
        void AddSide(int item, bool level, float side, float middle, float low, float high) {
            foreach (int way in (ReadOnlySpan<int>)[-1, 1]) {
                _taken.Clear();
                for (int e = 0; e < _lanes.Routes.Count; e++) {
                    if (e != edge && _lanes.Routes[e] is { Count: > 1 } other) {
                        if (_graph.Edges[e].From == item)
                            TakeEnd(other[0]);
                        if (_graph.Edges[e].To == item)
                            TakeEnd(other[^1]);
                    }
                }

                _free.Clear();
                AddGaps(_free, middle, way, lines, beside);
                foreach (float at in _free) {
                    if (at > low + Cramped && at < high - Cramped) {
                        _sides.Add((item, level ? new(at, side) : new(side, at)));
                        (level ? _xs : _ys).Add(at);
                    }
                }

                void TakeEnd(Vector2 end) {
                    if (MathF.Abs((level ? end.Y : end.X) - side) < 1)
                        _taken.Add((((level ? end.X : end.Y) * way) - beside, ((level ? end.X : end.Y) * way) + beside));
                }
            }
            LaneWork.Spend(_lanes.Routes.Count);
        }
    }

    private readonly List<(float From, float To)> _taken = [];
    private readonly List<float> _free = [];
    /// <summary>The free places on the sides of a link's boxes, for the grid of the lines near it.</summary>
    private readonly List<(int Item, Vector2 At)> _sides = [];

    /// <summary>Adds the first places from <paramref name="start"/> on, up or down, where a line from <paramref name="low"/> to <paramref name="high"/> meets no box and is a whole step off every link.</summary>
    private void AddFree(List<float> places, bool upright, float start, int way, float low, float high, int count, float apart) {
        _taken.Clear();
        foreach ((Vector2 min, Vector2 max, _) in _boxes) {
            if (upright ? max.Y > low && min.Y < high : max.X > low && min.X < high)
                Take(upright ? min.X : min.Y, upright ? max.X : max.Y, Clear);
        }

        foreach (List<Vector2> route in _lanes.Routes) {
            for (int i = 1; i < route.Count; i++) {
                (Vector2 a, Vector2 b) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
                if (upright ? b.X - a.X < 1 && b.Y > low && a.Y < high : b.Y - a.Y < 1 && b.X > low && a.X < high)
                    Take(upright ? a.X : a.Y, upright ? b.X : b.Y, apart);
            }
        }

        LaneWork.Spend(_boxes.Count + _lanes.Routes.Count);
        AddGaps(places, start, way, count, apart);

        // As seen on the way: from where it starts.
        void Take(float from, float to, float room) {
            _taken.Add(way > 0 ? (from - room, to + room) : (-to - room, -from + room));
        }
    }

    /// <summary>Adds the first places from <paramref name="start"/> on, up or down, between the stretches that are taken.</summary>
    private void AddGaps(List<float> places, float start, int way, int count, float apart) {
        _taken.Sort();
        float at = start * way;
        foreach ((float from, float to) in _taken) {
            for (; at <= from && count > 0; at += apart, count--)
                places.Add(at * way);
            if (count == 0)
                return;
            at = MathF.Max(at, to);
        }
        for (; count > 0; at += apart, count--)
            places.Add(at * way);
    }

    /// <summary>
    /// Leads a link round the label of another that lies on it, where that label has no clear place: its head would not be seen. Only
    /// where it crosses nothing more and its own label stays or has a place on it.
    /// </summary>
    internal static void UncoverLinks(LayeredGraph graph, LaneDrawing lanes, Vector2[] sizes) {
        int links = graph.Edges.Length;
        if (LaneWork.IsSpent || (long)links * (links + graph.Items.Length) > MostPairs)
            return;
        LaneDetours? detours = null;
        for (int e = 0; e < links; e++) {
            List<Vector2> route = lanes.Routes[e];
            if (graph.Edges[e].From == graph.Edges[e].To || route.Count < 2 || !IsCovered(route, e))
                continue;
            if (LaneWork.IsSpent)
                return;
            detours ??= new(graph, lanes) { _labels = sizes };
            if (detours.Find(e) is not { } found || IsCovered(found, e))
                continue;
            (_, int crossings, int faults) = detours.Cost(e, route);
            (_, int fewer, int its) = detours.Cost(e, found);
            if (fewer > crossings || its > faults || Length(found) > (2 * Length(route)) + 60)
                continue;
            if (sizes[e] == Vector2.Zero)
                lanes.Routes[e] = found;
            else if (Place(e, found) is { } label || Off(found, label = lanes.Labels[e]) <= Off(route, label) + 1)
                (lanes.Routes[e], lanes.Labels[e]) = (found, label);
        }

        // In the middle of its longest run, or beside that; a run it would hide has it beside.
        Vector2? Place(int edge, List<Vector2> route) {
            (Vector2 middle, float most, bool upright) = (route[0], 0, false);
            for (int i = 1; i < route.Count; i++) {
                if (Vector2.Distance(route[i - 1], route[i]) is var run && run > most)
                    (middle, most, upright) = ((route[i - 1] + route[i]) / 2, run, route[i - 1].X == route[i].X);
            }

            Vector2 aside = LaneLabels.StepBeside(sizes[edge], upright);
            if (most > Room(upright ? sizes[edge].Y : sizes[edge].X) && IsClear(edge, middle))
                return middle;
            return IsClear(edge, middle + aside) ? middle + aside : IsClear(edge, middle - aside) ? middle - aside : null;
        }

        static float Room(float label) {
            return label + (2 * Leave);
        }

        bool IsCovered(List<Vector2> route, int edge) {
            LaneWork.Spend(links);
            for (int other = 0; other < links; other++) {
                if (other != edge && sizes[other] != Vector2.Zero && LaneLabels.Touches(route, lanes.Labels[other], sizes[other] - new Vector2(2)))
                    return true;
            }

            return false;
        }

        bool IsClear(int edge, Vector2 at) {
            for (int other = 0; other < links; other++) {
                if (other != edge && ((sizes[other] != Vector2.Zero && LaneLabels.Cover(at, lanes.Labels[other], sizes[edge], sizes[other])) || LaneLabels.Touches(lanes.Routes[other], at, sizes[edge])))
                    return false;
            }

            foreach ((Vector2 min, Vector2 max, _) in detours!._boxes) {
                if (LaneLabels.Cover(at, (min + max) / 2, sizes[edge], max - min))
                    return false;
            }

            return true;
        }

        static float Off(List<Vector2> route, Vector2 at) {
            float off = float.PositiveInfinity;
            for (int i = 1; i < route.Count; i++)
                off = MathF.Min(off, Vector2.Distance(at, Vector2.Clamp(at, Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]))));
            return off;
        }
    }

    /// <summary>Has a route that starts at the far side of its box begin where it leaves the box; whether it did.</summary>
    private bool Cut(int item, List<Vector2> route) {
        if (IsGroup(item))
            return false;
        (Vector2 low, Vector2 high) = (Low(item) + Vector2.One, High(item) - Vector2.One);
        for (int i = route.Count - 1; i > 0; i--) {
            (Vector2 a, Vector2 b) = (route[i - 1], route[i]);
            if (MathF.Max(a.X, b.X) <= low.X || MathF.Min(a.X, b.X) >= high.X || MathF.Max(a.Y, b.Y) <= low.Y || MathF.Min(a.Y, b.Y) >= high.Y)
                continue;
            Vector2 way = b - a;
            Vector2 at = new(way.X > 0 ? high.X + 1 : way.X < 0 ? low.X - 1 : b.X, way.Y > 0 ? high.Y + 1 : way.Y < 0 ? low.Y - 1 : b.Y);
            // One that ends within the box has nowhere to begin.
            if (Vector2.Dot(b - at, way) <= 0)
                return false;
            route.RemoveRange(0, i - 1);
            route[0] = at;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Takes the steps out of a route that lead nowhere, where that crosses nothing more: aside and back to the same line, and aside so
    /// close before its end that the arrowhead has no room, for which the line comes to that end straight. Whether it took any.
    /// </summary>
    private bool Shorten(int edge, List<Vector2> route) {
        bool any = false;
        (int from, int to) = (_graph.Edges[edge].From, _graph.Edges[edge].To);
        if (IsGroup(from) && IsGroup(to) && AcrossBorder(from, to, route) is { } across) {
            route.Clear();
            route.AddRange(across);
            any = true;
        }
        // Out and back again right beside itself, before a last short leg or after a first: the turn before that comes straight to the line it is on.
        for (int i = 0; i + 3 < route.Count; i++) {
            (Vector2 a, Vector2 b, Vector2 c, Vector2 d) = (route[i], route[i + 1], route[i + 2], route[i + 3]);
            bool level = MathF.Abs(a.Y - b.Y) < 0.01f && MathF.Abs(c.Y - d.Y) < 0.01f;
            if ((!level && !(MathF.Abs(a.X - b.X) < 0.01f && MathF.Abs(c.X - d.X) < 0.01f)) || Vector2.Dot(b - a, d - c) >= 0 || Vector2.Distance(b, c) >= 2 * Apart)
                continue;
            bool past = Vector2.Distance(c, d) > Vector2.Distance(a, b);
            // The end that is nearer to the turn moves on to the other's line, unless it is where the link starts or ends.
            if (past ? i == 0 : i + 4 == route.Count)
                continue;
            Vector2 at = past ? (level ? new(a.X, d.Y) : new(d.X, a.Y)) : level ? new(d.X, a.Y) : new(a.X, d.Y);
            if (Try([.. CollectionsMarshal.AsSpan(route)[..(past ? i : i + 1)], at, .. CollectionsMarshal.AsSpan(route)[(past ? i + 3 : i + 4)..]]))
                i = -1;
        }
        for (int i = 0; i + 5 < route.Count; i++) {
            (Vector2 a, Vector2 b, Vector2 c, Vector2 d) = (route[i], route[i + 1], route[i + 4], route[i + 5]);
            bool upright = a.X == b.X;
            if ((upright ? b.X == c.X && c.X == d.X : a.Y == b.Y && b.Y == c.Y && c.Y == d.Y) && Vector2.Dot(b - a, c - b) > 0 && Vector2.Dot(c - b, d - c) > 0
                && Try([.. CollectionsMarshal.AsSpan(route)[..(i + 1)], .. CollectionsMarshal.AsSpan(route)[(i + 5)..]])) {
                i--;
            }
        }
        if (route.Count >= 5 && !IsGroup(_graph.Edges[edge].To) && Vector2.Distance(route[^2], route[^1]) < HeadRoom) {
            (Vector2 before, Vector2 turn, Vector2 aside, Vector2 end) = (route[^5], route[^4], route[^2], route[^1]);
            bool upright = aside.X == end.X;
            // The run before last goes the way of the last: they become one.
            if (upright ? turn.X == route[^3].X && before.Y == turn.Y && Vector2.Dot(route[^3] - turn, end - aside) > 0
                : turn.Y == route[^3].Y && before.X == turn.X && Vector2.Dot(route[^3] - turn, end - aside) > 0) {
                Try([.. CollectionsMarshal.AsSpan(route)[..^4], upright ? new(end.X, turn.Y) : new(turn.X, end.Y), end]);
            }
        }
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        if (!IsGroup(to) && ForHead(route, link.HeadMark) is { } further)
            Try(further);
        if (!IsGroup(from) && link.TailMark > 0) {
            List<Vector2> back = [.. route];
            back.Reverse();
            if (ForHead(back, link.TailMark) is { } start) {
                start.Reverse();
                Try(start);
            }
        }
        return any;

        bool Try(List<Vector2> shorter) {
            (_, int crossings, int faults) = Cost(edge, route);
            (_, int fewer, int its) = Cost(edge, shorter);
            if (fewer > crossings || its > faults)
                return false;
            route.Clear();
            route.AddRange(shorter);
            return any = true;
        }
    }

    /// <summary>
    /// A route whose last leg is too short for its head, of which only the tip would show, with the run before that leg moved off the box
    /// as far as the head needs; null for any other, or where the leg before that run would turn round or have no length left.
    /// </summary>
    private static List<Vector2>? ForHead(List<Vector2> route, float mark) {
        if (route.Count < 4 || mark <= 0)
            return null;
        (Vector2 before, Vector2 turn, Vector2 aside, Vector2 end) = (route[^4], route[^3], route[^2], route[^1]);
        float leg = Vector2.Distance(aside, end);
        if (leg is < 0.01f or >= HeadRoom || !(aside.X == end.X ? turn.Y == aside.Y && before.X == turn.X : aside.Y == end.Y && turn.X == aside.X && before.Y == turn.Y))
            return null;
        Vector2 off = (aside - end) * ((HeadRoom / leg) - 1), left = turn + off - before;
        if (Vector2.Dot(left, turn - before) <= 0 || left.Length() < HeadRoom)
            return null;
        return [.. CollectionsMarshal.AsSpan(route)[..^3], turn + off, aside + off, end];
    }

    /// <summary>
    /// The way between two groups that touch, whose route goes on into the one, back into the other and to the border between them again: a
    /// short line from the one to the other. Null for any other route.
    /// </summary>
    private Vector2[]? AcrossBorder(int from, int to, List<Vector2> route) {
        (Vector2 start, Vector2 end) = (route[0], route[^1]);
        bool level = true, upright = true, back = false;
        for (int i = 1; i < route.Count; i++) {
            level &= MathF.Abs(route[i].Y - start.Y) < 0.5f;
            upright &= MathF.Abs(route[i].X - start.X) < 0.5f;
            back |= i > 1 && Vector2.Dot(route[i] - route[i - 1], route[i - 1] - route[i - 2]) < 0;
        }
        if (!back || !(level || upright))
            return null;
        Vector2 middle = (end + start) / 2, way = Center(to) - Center(from);
        way = level ? new(MathF.Sign(way.X), 0) : new(0, MathF.Sign(way.Y));
        return Vector2.Distance(start, end) > 1 || way == Vector2.Zero ? null : [middle - (way * Leave), middle + (way * Leave)];

        Vector2 Center(int item) {
            return (Low(item) + High(item)) / 2;
        }
    }

    /// <summary>An arrowhead's length and its rounded turn before it.</summary>
    internal const float HeadRoom = 14;

    private static bool IsOn(List<Vector2> route, Vector2 at) {
        for (int i = 1; i < route.Count; i++) {
            (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
            if (Vector2.Distance(Vector2.Clamp(at, low, high), at) < 1)
                return true;
        }
        return false;
    }

    /// <summary>Where a link's label stands on its new route: in the middle of the longest leg that holds it, a level one first.</summary>
    private Vector2 Middle(int edge, List<Vector2> route) {
        (Vector2 at, float most) = (route[0], float.NegativeInfinity);
        for (int i = 1; i < route.Count; i++) {
            var leg = Vector2.Abs(route[i] - route[i - 1]);
            float spare = leg.X + leg.Y - Room(edge, leg.X > leg.Y);
            if (spare > most)
                (at, most) = ((route[i - 1] + route[i]) / 2, spare);
        }
        return at;
    }

    /// <summary>How long a leg must be for the link's label, with a little of the line at each end; an upright one also shows its turns, which the label is wide enough to hide.</summary>
    private float Room(int edge, bool level) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        return !link.HasLabel ? 0 : level ? link.LabelWidth + 16 : link.LabelHeight + 34;
    }

    private bool CoversLabel(int edge, Vector2 at) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        if (!link.HasLabel)
            return false;
        LaneWork.Spend(_graph.Edges.Length);
        for (int other = 0; other < _graph.Edges.Length; other++) {
            ref readonly LayeredGraph.Edge its = ref _graph.Edges[other];
            Vector2 apart = Vector2.Abs(_lanes.Labels[other] - at) * 2;
            if (other != edge && its.HasLabel && apart.X < link.LabelWidth + its.LabelWidth && apart.Y < link.LabelHeight + its.LabelHeight)
                return true;
        }
        return false;
    }

    private bool IsGroup(int item) => _graph.Items[item].Kind == LayeredGraph.ItemKind.Cluster;
    private Vector2 Low(int item) => _lanes.At[item] - (_lanes.Sizes[item] / 2);
    private Vector2 High(int item) => _lanes.At[item] + (_lanes.Sizes[item] / 2);

    /// <summary>
    /// Whether a link runs through a box, on the border of one or along a divider, or crosses another on its way to or from a lane with nothing in it; or, one at a group, close beside another or in a <paramref name="loop"/> of far more than
    /// the way between its ends.
    /// </summary>
    private bool Needs(int edge, List<Vector2> route, out bool loop) {
        loop = false;
        (_, int crossings, int faults) = Cost(edge, route);
        // One at a lane with nothing in it, which Mermaid ends in another lane, is ours all the way.
        if (faults >= 1 << 16 || (crossings > 0 && (IsEmptyLane(_graph.Edges[edge].From) || IsEmptyLane(_graph.Edges[edge].To))))
            return true;
        if (!IsGroup(_graph.Edges[edge].From) && !IsGroup(_graph.Edges[edge].To))
            return false;
        if (faults > 0)
            return true;
        var way = Vector2.Abs(route[^1] - route[0]);
        return loop = Length(route) > (2 * (way.X + way.Y)) + 60;
    }

    private bool IsEmptyLane(int item) {
        if (!IsGroup(item) || _graph.Items[item].Parent >= 0)
            return false;
        LaneWork.Spend(_graph.Items.Length);
        foreach (LayeredGraph.Item other in _graph.Items) {
            if (other.Parent == item)
                return false;
        }

        return true;
    }

    private static float Length(List<Vector2> route) {
        float length = 0;
        for (int i = 1; i < route.Count; i++)
            length += Vector2.Distance(route[i - 1], route[i]);
        return length;
    }

    /// <summary>What a route costs, how many links it crosses, and its faults: the stretches close beside a link, and 65,536 for each box in its way or on whose border it runs, and each divider it runs along.</summary>
    private (float Cost, int Crossings, int Faults) Cost(int edge, List<Vector2> route) {
        (float cost, int crossings, int faults) = (Length(route) + (Turn * (route.Count - 2)), 0, 0);
        for (int i = 1; i < route.Count; i++) {
            (float its, int across, int faulty) = Leg(edge, route[i - 1], route[i], 1);
            (cost, crossings, faults) = (cost + its, crossings + across, faults + faulty);
        }
        return (cost, crossings, faults);
    }

    /// <summary>The same for one leg, without its length; <paramref name="inside"/> is how far into a box it may reach, less than none for how far off it stays.</summary>
    private (float Cost, int Crossings, int Faults) Leg(int edge, Vector2 a, Vector2 b, float inside) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        (Vector2 low, Vector2 high) = (Vector2.Min(a, b), Vector2.Max(a, b));
        (float cost, int crossings, int faults) = (0, 0, 0);
        // The search leads a link in short steps, each of which would be too short to count.
        (float least, float within) = inside < 0 ? (0.5f, 1) : (Cramped, 24);
        LaneWork.Spend(_boxes.Count + _groups.Count + _titles.Count + _bands.Count + _graph.Edges.Length);
        bool level = MathF.Abs(a.Y - b.Y) < MathF.Abs(a.X - b.X);
        foreach ((Vector2 min, Vector2 max, int item) in _boxes) {
            // Its own box stops a link only where it runs through it.
            float room = item == link.From || item == link.To ? 1 : inside;
            if ((high.X > min.X + room && low.X < max.X - room && high.Y > min.Y + room && low.Y < max.Y - room) || OnBorder(min, max))
                (cost, faults) = (cost + Through, faults + (1 << 16));
        }
        // A link from outside ends on a group's frame, not at the far side of what is in it.
        if (RunsWithin(link.From, link.To) || RunsWithin(link.To, link.From))
            (cost, faults) = (cost + Through, faults + (1 << 16));
        if (RunsAlong(link.From) || RunsAlong(link.To))
            (cost, faults) = (cost + (_near ? _crowded : Beside), faults + 1);
        // Nor does the search lead one along the frame of any other group, or of a lane's title.
        if (inside < 0) {
            float along = (_near ? 2 * Crossing : Beside) * MathF.Min(1, Vector2.Distance(a, b) / Apart);
            foreach (int group in _groups) {
                if (group != link.From && group != link.To && AlongFrame(Low(group), High(group), 0))
                    cost += along;
            }

            foreach ((Vector2 min, Vector2 max) in _bands) {
                if (AlongFrame(min, max, 0))
                    cost += along;
            }
        }
        foreach ((Vector2 min, Vector2 max) in _titles) {
            if (high.X > min.X && low.X < max.X && high.Y > min.Y && low.Y < max.Y)
                cost += Through;
        }

        if (_labels is not null) {
            for (int other = 0; other < _labels.Length; other++) {
                (Vector2 at, Vector2 half) = (_lanes.Labels[other], _labels[other] / 2);
                if (other != edge && half != Vector2.Zero && high.X > at.X - half.X + inside && low.X < at.X + half.X - inside && high.Y > at.Y - half.Y + inside && low.Y < at.Y + half.Y - inside)
                    cost += Through;
            }
        }
        // A new route keeps a whole step from the others where it can.
        // Ends on one side of a box stand just so far apart as is too close, give or take a rounding: that is too close.
        // The free lines near a link stand well off the others to begin with.
        float beside = inside < 0 && !_near ? Apart - 0.5f : Cramped + 0.1f, close = _near ? _crowded : Beside;
        for (int along = Dividers(a, b, beside, least); along > 0; along--)
            (cost, faults) = (cost + Through, faults + (1 << 16));
        for (int other = 0; other < _graph.Edges.Length; other++) {
            if (other == edge)
                continue;
            // A label that stands off its own link would seem to be this one's, were it to run through it.
            ref readonly LayeredGraph.Edge labelled = ref _graph.Edges[other];
            if (labelled.HasLabel && _lanes.Labels[other] is var at && MathF.Max(low.X - at.X, at.X - high.X) < labelled.LabelWidth / 2 && MathF.Max(low.Y - at.Y, at.Y - high.Y) < labelled.LabelHeight / 2
                && !LaneLabels.Touches(_lanes.Routes[other], at, new(labelled.LabelWidth, labelled.LabelHeight))) {
                cost += Beside;
            }

            List<Vector2> its = _lanes.Routes[other];
            for (int i = 1; i < its.Count; i++) {
                (Vector2 from, Vector2 to) = (Vector2.Min(its[i - 1], its[i]), Vector2.Max(its[i - 1], its[i]));
                if ((to.X - from.X > to.Y - from.Y) != level) {
                    // A leg ends before its last point, which the next one has as its first.
                    if (level ? from.X >= low.X && from.X < high.X && from.Y < a.Y && to.Y > a.Y : from.Y >= low.Y && from.Y < high.Y && from.X < a.X && to.X > a.X)
                        (cost, crossings) = (cost + Crossing, crossings + 1);
                }
                else if (level ? MathF.Abs(from.Y - a.Y) < beside && MathF.Min(to.X, high.X) - MathF.Max(from.X, low.X) > Cramped
                    : MathF.Abs(from.X - a.X) < beside && MathF.Min(to.Y, high.Y) - MathF.Max(from.Y, low.Y) > Cramped) {
                    if (_near && _tight && MathF.Abs(level ? from.Y - a.Y : from.X - a.X) >= OnTop)
                        cost += Beside;
                    else
                        (cost, faults) = (cost + close, faults + 1);
                }
            }
        }
        return (cost, crossings, faults);

        // Close along the frame of its own group, a link reads as part of it.
        bool RunsAlong(int group) {
            return IsGroup(group) && AlongFrame(Low(group), High(group), 24);
        }

        bool AlongFrame(Vector2 min, Vector2 max, float most) {
            Vector2 shared = Vector2.Min(high, max) - Vector2.Max(low, min);
            return level ? shared.X > most && (MathF.Abs(a.Y - min.Y) < Cramped || MathF.Abs(a.Y - max.Y) < Cramped) : shared.Y > most && (MathF.Abs(a.X - min.X) < Cramped || MathF.Abs(a.X - max.X) < Cramped);
        }

        // Along the border of a box a line is not seen.
        bool OnBorder(Vector2 min, Vector2 max) {
            return level
            ? (MathF.Abs(a.Y - min.Y) < 1.5f || MathF.Abs(a.Y - max.Y) < 1.5f) && MathF.Min(max.X, high.X) - MathF.Max(min.X, low.X) > least
            : (MathF.Abs(a.X - min.X) < 1.5f || MathF.Abs(a.X - max.X) < 1.5f) && MathF.Min(max.Y, high.Y) - MathF.Max(min.Y, low.Y) > least;
        }

        // A short step over the border that two lanes share is not such a run, nor one from a box that stands in the frame.
        bool RunsWithin(int group, int other) {
            if (!IsGroup(group))
                return false;
            (Vector2 min, Vector2 max) = (Low(group), High(group));
            Vector2 shared = Vector2.Min(high, max) - Vector2.Max(low, min);
            Vector2 at = (Low(other) + High(other)) / 2;
            if (MathF.Min(shared.X, shared.Y) < 0 || MathF.Max(shared.X, shared.Y) < within || (at.X > min.X && at.X < max.X && at.Y > min.Y && at.Y < max.Y))
                return false;
            while (other >= 0 && other != group)
                other = _graph.Items[other].Parent;
            return other < 0;
        }
    }

    /// <summary>How many dividers between two regions a leg runs along, where it reads as part of them; across one is as good as anywhere.</summary>
    private int Dividers(Vector2 a, Vector2 b, float beside, float least) {
        int count = 0;
        (Vector2 low, Vector2 high) = (Vector2.Min(a, b), Vector2.Max(a, b));
        bool level = high.Y - low.Y < high.X - low.X;
        foreach ((Vector2 from, Vector2 to) in _dividers) {
            if (level == (from.Y == to.Y) && (level ? MathF.Abs(from.Y - a.Y) < beside && MathF.Min(to.X, high.X) - MathF.Max(from.X, low.X) > least
                : MathF.Abs(from.X - a.X) < beside && MathF.Min(to.Y, high.Y) - MathF.Max(from.Y, low.Y) > least)) {
                count++;
            }
        }

        return count;
    }

    private bool IsAlongDivider(List<Vector2> route) {
        for (int i = 1; i < route.Count && _dividers.Count > 0; i++) {
            if (Dividers(route[i - 1], route[i], Cramped, Cramped) > 0)
                return true;
        }

        return false;
    }

    /// <summary>An end's place on its box or group, and the way out from it.</summary>
    private readonly record struct Port(Vector2 At, Vector2 Out) {
        internal Vector2 Turn => At + (Out * Leave);
    }

    /// <summary>The cheapest route for a link over the lines beside the boxes, groups and links, or null.</summary>
    private List<Vector2>? Find(int edge) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        Lines(edge, true);
        // Many links leave too many places to look at: then only those beside the boxes and groups.
        if (!Fits(2)) {
            Lines(edge, false);
            if (!Fits(1))
                return null;
        }
        return Searched(edge);

        // A search looks at each item about five times a place. The larger one leaves the links after this as much again.
        bool Fits(int times) {
            return (long)_xs.Count * _ys.Count is var points && points <= MostPoints
            && LaneWork.Affords(times * 5 * points * (_boxes.Count + _groups.Count + _titles.Count + _graph.Edges.Length));
        }
    }

    /// <summary>The cheapest route over the grid's lines, or null.</summary>
    private List<Vector2>? Searched(int edge) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        int columns = _xs.Count, rows = _ys.Count;
        if (columns == 0 || rows == 0)
            return null;
        int states = columns * rows * 8;
        float[] cost = ArrayPool<float>.Shared.Rent(states);
        int[] from = ArrayPool<int>.Shared.Rent(states);
        try {
            cost.AsSpan(0, states).Fill(float.PositiveInfinity);
            // Going round in a ring to have a leg its label fits on is no way: that one stands beside its link.
            List<Vector2>? route = Search(edge, link.HasLabel, cost, from);
            if (route == null || !link.HasLabel || !MeetsItself(route))
                return route;
            cost.AsSpan(0, states).Fill(float.PositiveInfinity);
            return Search(edge, false, cost, from);
        }
        finally {
            ArrayPool<float>.Shared.Return(cost);
            ArrayPool<int>.Shared.Return(from);
        }
    }

    /// <summary>The upright and level lines a route may take, those beside the other <paramref name="links"/> among them.</summary>
    private void Lines(int edge, bool links) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        _xs.Clear();
        _ys.Clear();
        for (int i = 0; i < _graph.Items.Length; i++) {
            (Vector2 low, Vector2 high) = (Low(i), High(i));
            _xs.AddRange([low.X - Leave, high.X + Leave]);
            _ys.AddRange([low.Y - Leave, high.Y + Leave]);
            if (i == link.From || i == link.To) {
                _xs.AddRange([_lanes.At[i].X, low.X + Leave, high.X - Leave]);
                _ys.AddRange([_lanes.At[i].Y, low.Y + Leave, high.Y - Leave]);
            }
        }
        for (int e = 0; e < _lanes.Routes.Count; e++) {
            foreach (Vector2 point in _lanes.Routes[e]) {
                if (e == edge) {
                    _xs.Add(point.X);
                    _ys.Add(point.Y);
                }
                else if (links) {
                    _xs.AddRange([point.X - Apart, point.X + Apart]);
                    _ys.AddRange([point.Y - Apart, point.Y + Apart]);
                }
            }
        }

        for (int e = 0; e < _labels?.Length; e++) {
            if (e != edge && _labels[e] != Vector2.Zero) {
                (Vector2 at, Vector2 half) = (_lanes.Labels[e], (_labels[e] / 2) + new Vector2(Apart));
                _xs.AddRange([at.X - half.X, at.X + half.X]);
                _ys.AddRange([at.Y - half.Y, at.Y + half.Y]);
            }
        }

        if (_within) {
            _xs.RemoveAll(x => x < Clear || x > _lanes.Size.X - Clear);
            _ys.RemoveAll(y => y < Clear || y > _lanes.Size.Y - Clear);
        }
        Settle(_xs);
        Settle(_ys);
    }

    /// <summary>
    /// The search over the grid. A state is a point, the way it was reached (right, down, left, up) and whether a leg so far, or
    /// none, holds the label; each has its cost and the state before it.
    /// </summary>
    private List<Vector2>? Search(int edge, bool labelled, float[] cost, int[] from) {
        ref readonly LayeredGraph.Edge link = ref _graph.Edges[edge];
        int columns = _xs.Count, rows = _ys.Count;
        List<Port> starts = Ports(link.From, link.To, _lanes.Routes[edge][0]), ends = Ports(link.To, link.From, _lanes.Routes[edge][^1]);
        var finish = new Dictionary<int, List<Port>>();
        var open = new PriorityQueue<int, float>();
        foreach (Port port in ends) {
            int point = At(port.Turn);
            if (finish.TryGetValue(point, out List<Port>? there))
                there.Add(port);
            else
                finish.Add(point, [port]);
        }
        // A start is told from another by the index past the states.
        for (int i = 0; i < starts.Count; i++) {
            int state = (At(starts[i].Turn) * 8) + Way(starts[i].Out) + (labelled ? 0 : 4);
            float leg = Priced(Leg(edge, starts[i].At, starts[i].Turn, -Clear)), its = Leave + leg;
            if (its >= cost[state])
                continue;
            (cost[state], from[state]) = (its, -1 - i);
            open.Enqueue(state, its);
        }
        float best = float.PositiveInfinity;
        int last = -1;
        Port arrival = default;
        ReadOnlySpan<int> across = [1, 0, -1, 0], down = [0, 1, 0, -1];
        while (open.TryDequeue(out int state, out float reached) && reached < best) {
            if (reached > cost[state])
                continue;
            int point = state / 8, way = state % 4, column = point % columns, row = point / columns;
            if (finish.TryGetValue(point, out List<Port>? there)) {
                foreach (Port port in there) {
                    int into = (Way(port.Out) + 2) % 4;
                    if (into == (way + 2) % 4)
                        continue;
                    float leg = Priced(Leg(edge, port.Turn, port.At, -Clear)), whole = reached + Leave + (into == way ? 0 : TurnAt(state)) + ((state & 4) != 0 ? 0 : 3 * Beside) + leg;
                    if (whole < best)
                        (best, last, arrival) = (whole, state, port);
                }
            }

            for (int next = 0; next < 4; next++) {
                int x = column + across[next], y = row + down[next];
                if (next == (way + 2) % 4 || x < 0 || y < 0 || x >= columns || y >= rows)
                    continue;
                Vector2 a = new(_xs[column], _ys[row]), b = new(_xs[x], _ys[y]);
                float leg = Step(next, column, row, x, y, a, b), its = reached + Vector2.Distance(a, b) + (next == way ? 0 : TurnAt(state)) + leg;
                bool holds = (state & 4) != 0 || Vector2.Distance(a, b) + (next == way ? Run(state) : 0) >= Room(edge, a.Y == b.Y);
                int to = (((y * columns) + x) * 8) + next + (holds ? 4 : 0);
                if (its >= cost[to] || leg == float.PositiveInfinity)
                    continue;
                (cost[to], from[to]) = (its, state);
                open.Enqueue(to, its);
            }
        }
        if (last < 0)
            return null;
        List<Vector2> route = [arrival.At];
        int at = last;
        for (; ; at = from[at]) {
            Add(new(_xs[at / 8 % columns], _ys[at / 8 / columns]));
            if (from[at] < 0)
                break;
        }
        Add(starts[-1 - from[at]].At);
        route.Reverse();
        return route;

        // What a leg costs without its length: past counting where it is barred. One of a grid of few lines may cross many links at once, and
        // by a full side of a box it runs beside many.
        float Priced((float Cost, int Crossings, int Faults) leg) {
            return leg.Cost - (_near ? (Crossing * leg.Crossings) + (_crowded * (leg.Faults & 0xFFFF)) : 0) < Through ? leg.Cost : float.PositiveInfinity;
        }

        float Step(int way, int column, int row, int x, int y, Vector2 a, Vector2 b) {
            if (!_near)
                return Priced(Leg(edge, a, b, -Clear));
            ref float known = ref _legs[(2 * ((Math.Min(row, y) * columns) + Math.Min(column, x))) + (way % 2)];
            if (float.IsNaN(known))
                known = Priced(Leg(edge, a, b, -Clear));
            return known;
        }

        // How far the route has run straight up to a state.
        float Run(int state) {
            int first = state;
            while (from[first] >= 0 && from[first] % 4 == state % 4)
                first = from[first];
            float leave = from[first] < 0 ? Leave : 0;
            if (from[first] >= 0)
                first = from[first];
            (int a, int b) = (first / 8, state / 8);
            return leave + MathF.Abs(_xs[a % columns] - _xs[b % columns]) + MathF.Abs(_ys[a / columns] - _ys[b / columns]);
        }

        // Two turns close together set the lines before and after them side by side.
        float TurnAt(int state) {
            return from[state] >= 0 && Run(state) < Apart ? Turn + Beside : Turn;
        }

        int At(Vector2 point) {
            return (_ys.BinarySearch(point.Y) * columns) + _xs.BinarySearch(point.X);
        }

        void Add(Vector2 point) {
            if (route.Count > 1 && ((route[^1].X == point.X && route[^2].X == point.X) || (route[^1].Y == point.Y && route[^2].Y == point.Y)))
                route[^1] = point;
            else if (route[^1] != point)
                route.Add(point);
        }
    }

    private static bool MeetsItself(List<Vector2> route) {
        for (int i = 3; i < route.Count; i++) {
            for (int j = 1; j < i - 1; j++) {
                Vector2 shared = Vector2.Min(Vector2.Max(route[i - 1], route[i]), Vector2.Max(route[j - 1], route[j])) - Vector2.Max(Vector2.Min(route[i - 1], route[i]), Vector2.Min(route[j - 1], route[j]));
                if (shared.X >= 0 && shared.Y >= 0)
                    return true;
            }
        }

        return false;
    }

    private static int Way(Vector2 way) => way.X > 0 ? 0 : way.Y > 0 ? 1 : way.X < 0 ? 2 : 3;

    private static void Settle(List<float> at) {
        at.Sort();
        int kept = 0;
        for (int i = 1; i < at.Count; i++) {
            if (at[i] != at[kept])
                at[++kept] = at[i];
        }

        if (at.Count > 0)
            at.RemoveRange(kept + 1, at.Count - kept - 1);
    }

    /// <summary>
    /// Where a link may leave an item: a box where it does now or in the middle of a side; a group anywhere along its sides but
    /// near its corners.
    /// </summary>
    private List<Port> Ports(int item, int other, Vector2 now) {
        (Vector2 low, Vector2 high, Vector2 middle) = (Low(item), High(item), _lanes.At[item]);
        var ports = new List<Port>();
        if (IsGroup(item)) {
            // One to what is in the group runs within it.
            float way = Holds(item, other) ? -1 : 1;
            foreach (float x in _xs) {
                if (x >= low.X + Leave && x <= high.X - Leave)
                    ports.AddRange([new(new(x, low.Y), -way * Vector2.UnitY), new(new(x, high.Y), way * Vector2.UnitY)]);
            }

            foreach (float y in _ys) {
                if (y >= low.Y + Leave && y <= high.Y - Leave)
                    ports.AddRange([new(new(low.X, y), -way * Vector2.UnitX), new(new(high.X, y), way * Vector2.UnitX)]);
            }
        }
        else {
            ports.AddRange([new(middle with { Y = low.Y }, -Vector2.UnitY), new(middle with { Y = high.Y }, Vector2.UnitY), new(middle with { X = low.X }, -Vector2.UnitX), new(middle with { X = high.X }, Vector2.UnitX)]);
            if (now.X > low.X + 1 && now.X < high.X - 1)
                ports.Add(MathF.Abs(now.Y - low.Y) < MathF.Abs(now.Y - high.Y) ? new(now with { Y = low.Y }, -Vector2.UnitY) : new(now with { Y = high.Y }, Vector2.UnitY));
            else if (now.Y > low.Y + 1 && now.Y < high.Y - 1)
                ports.Add(MathF.Abs(now.X - low.X) < MathF.Abs(now.X - high.X) ? new(now with { X = low.X }, -Vector2.UnitX) : new(now with { X = high.X }, Vector2.UnitX));
        }
        if (_near) {
            foreach ((int its, Vector2 at) in _sides) {
                if (its == item)
                    ports.Add(new(at, at.X == low.X ? -Vector2.UnitX : at.X == high.X ? Vector2.UnitX : at.Y == low.Y ? -Vector2.UnitY : Vector2.UnitY));
            }
        }
        // Only where the first turn falls on the grid, which rounding may keep it from; and not where another group covers the frame.
        ports.RemoveAll(port => _xs.BinarySearch(port.Turn.X) < 0 || _ys.BinarySearch(port.Turn.Y) < 0 || (IsGroup(item) && IsCovered(item, other, port.At)));
        return ports;
    }

    /// <summary>Whether a place on a group's frame lies on or in another group that neither holds it nor is in it.</summary>
    private bool IsCovered(int group, int other, Vector2 at) {
        LaneWork.Spend(_graph.Items.Length);
        for (int i = 0; i < _graph.Items.Length; i++) {
            if (i == group || !IsGroup(i) || Holds(i, group) || Holds(group, i))
                continue;
            (Vector2 low, Vector2 high) = (Low(i), High(i));
            // The border shared with the lane that the link comes from is where it ends, and in a drawing of lanes, side by side
            // all of them, the one shared with any lane between.
            float border = Holds(i, other) || (_within && _graph.Items[i].Parent < 0 && _graph.Items[group].Parent < 0 && !Holds(group, other)) ? 0.5f : 0;
            if (at.X >= low.X + border && at.X <= high.X - border && at.Y >= low.Y + border && at.Y <= high.Y - border)
                return true;
        }
        return false;
    }

    private bool Holds(int group, int item) {
        for (int at = _graph.Items[item].Parent; at >= 0; at = _graph.Items[at].Parent) {
            if (at == group)
                return true;
        }

        return false;
    }
}
