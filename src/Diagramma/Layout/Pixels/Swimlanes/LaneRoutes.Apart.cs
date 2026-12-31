using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// A step of our own after Mermaid 13's: its passes leave a few links on one track, where nobody can tell which goes where.
internal sealed partial class LaneRoutes {
    /// <summary>Whether links that Mermaid 13 leaves on one track are moved apart (<see cref="PartTracks"/>).</summary>
    internal bool KeepApart;

    /// <summary>How far from the middle of the boxes a straight line between two of them may run.</summary>
    private static readonly double[] s_offsets = [0, -ArrowSpacing, ArrowSpacing, -16, 16];

    /// <summary>
    /// Of two links that lie on one line, or go on along it end to end, one moves aside by the usual step or runs straight from
    /// box to box, or both do, where that meets nothing, crosses nothing more and turns no more often: the way that crosses,
    /// then turns, least. What leaves one box together or arrives at one together stays. As many moves as there are links at
    /// most, and none past the drawing's allowance. Whether any moved.
    /// </summary>
    private bool PartTracks() {
        int moves = 0;
        NoteBoxes();
        Index();
        for (int e = 0; e < _edgeCount; e++) {
            for (int i = 0; i < _indexed[e].RunCount; i++) {
                LaneRun run = RunsOf(e)[i];
                ReadOnlySpan<IndexedRun> along = (run.Level ? _levels : _uprights).Span();
                int first = FirstAt(along, run.At - 0.5);
                bool moved = false;
                for (int at = first; at < along.Length && along[at].At <= run.At + 0.5 && !moved; at++) {
                    LaneWork.Spend(1);
                    if (along[at].Edge <= e || !Together(e, run, along[at].Edge, along[at].Run))
                        continue;
                    if (moves == _edgeCount || !LaneWork.Affords(PartWork * (long)_allRuns.Count))
                        return moves > 0;
                    moved = Part(e, run, along[at].Edge, along[at].Run);
                }
                if (!moved)
                    continue;
                moves++;
                Index();
                i = -1;
            }
        }

        return moves > 0;
    }

    /// <summary>How long a moved link's ends stay, and how far it keeps from other boxes: an arrowhead's length and a little more.</summary>
    private const double EndRoom = 16;

    /// <summary>The ways one of two links can go: as it does, its run aside, or straight.</summary>
    private static int Ways => 1 + s_shifts.Length + s_offsets.Length;
    /// <summary>More than the steps it takes to part two links, for each run of the drawing.</summary>
    private const int PartWork = 400;

    /// <summary>Whether two runs lie on one line for more than a pixel, other than out of one box or into one.</summary>
    private bool Together(int edge, in LaneRun run, int other, in LaneRun its) =>
        Shared(run, its, 0.5) > 1
        && !(_edges[edge].From == _edges[other].From && run.Index == 0 && its.Index == 0)
        && !(_edges[edge].To == _edges[other].To && run.Index == _indexed[edge].PointCount - 2 && its.Index == _indexed[other].PointCount - 2);

    private bool Part(int one, in LaneRun run, int two, in LaneRun its) {
        int most = _indexed[one].Crossings + _indexed[two].Crossings - Crossings(RunsOf(one), RunsOf(two)), mostTurns = _indexed[one].Bends + _indexed[two].Bends;
        int crossings = int.MaxValue, bends = int.MaxValue, bestOne = -1, bestTwo = -1;
        // One link alone first.
        for (int both = 0; both < 2 && bestOne < 0; both++) {
            // Their labels then move along with them, and need the room.
            double room = both == 0 ? TrackShift - Epsilon : Math.Max(TrackShift - Epsilon, Math.Max(LabelRoom(one, run.Level), LabelRoom(two, run.Level)));
            for (int i = both; i < Ways; i++) {
                if (!Goes(one, run, i, two, both > 0))
                    continue;
                _bestRuns.Clear();
                _bestRuns.AddRange(_runs.Span());
                int crossed = CrossingsWithOthers(_bestRuns.Span(), one, two), turns = Bends(_candidate.Span());
                for (int j = 0; j < Ways; j++) {
                    if ((i > 0 && j > 0) != (both > 0) || !Goes(two, its, j, one, both > 0) || Beside(_bestRuns.Span(), _runs.Span(), room))
                        continue;
                    int all = crossed + CrossingsWithOthers(_runs.Span(), two, one) + Crossings(_bestRuns.Span(), _runs.Span()), allTurns = turns + Bends(_candidate.Span());
                    if (all <= most && allTurns <= mostTurns && (all < crossings || (all == crossings && allTurns < bends)))
                        (crossings, bends, bestOne, bestTwo) = (all, allTurns, i, j);
                }
            }
        }
        if (bestOne < 0)
            return false;
        if (bestOne > 0 && Goes(one, run, bestOne, two, bestTwo > 0))
            SetRoute(one, _candidate);
        if (bestTwo > 0 && Goes(two, its, bestTwo, one, bestOne > 0))
            SetRoute(two, _candidate);
        return true;

        double LabelRoom(int edge, bool level) {
            return _edges[edge].Label is >= 0 and int label ? ((level ? _nodes[label].Height : _nodes[label].Width) / 2) + BoxRoom : 0;
        }

        // Whether two links run nearer than that to each other, for more than a pixel.
        static bool Beside(ReadOnlySpan<LaneRun> first, ReadOnlySpan<LaneRun> second, double room) {
            foreach (ref readonly LaneRun a in first) {
                foreach (ref readonly LaneRun b in second) {
                    if (Shared(a, b, room) > 1)
                        return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether a link can go one of the <see cref="Ways"/>, whatever the other of the two does, whose label moves too when <paramref name="both"/> do; into <see cref="_candidate"/> and <see cref="_runs"/>.</summary>
    private bool Goes(int edge, in LaneRun run, int way, int other, bool both) {
        _candidate.Clear();
        _candidate.AddRange(PointsOf(edge));
        if (way == 0)
            return Runs(_candidate.Span(), _runs);
        if (!(way <= s_shifts.Length ? Aside(edge, run, s_shifts[way - 1]) : Straight(edge, s_offsets[way - 1 - s_shifts.Length])))
            return false;
        Dedupe(_candidate);
        Simplify(_candidate);
        if (!Runs(_candidate.Span(), _runs) || _runs[0].High - _runs[0].Low < EndRoom || _runs[^1].High - _runs[^1].Low < EndRoom)
            return false;
        LaneRect from = _nodes[_edges[edge].From].Rect, to = _nodes[_edges[edge].To].Rect;
        foreach (ref readonly LaneRun leg in _runs.Span()) {
            // Not through its own boxes either, nor through the arrowhead at another.
            if (from.Meets(leg.A, leg.B, -1) || to.Meets(leg.A, leg.B, -1) || HitsSolid(leg.A, leg.B, EndRoom, _edges[edge].From, _edges[edge].To)
                || Hits(_labels, leg.A, leg.B, BoxRoom, _edges[edge].Label, both ? _edges[other].Label : -1)) {
                return false;
            }

            ReadOnlySpan<IndexedRun> along = (leg.Level ? _levels : _uprights).Span();
            int first = FirstAt(along, leg.At - TrackShift + Epsilon), at = first;
            for (; at < along.Length && along[at].At < leg.At + TrackShift - Epsilon; at++) {
                if (along[at].Edge != edge && along[at].Edge != other && Overlap(leg.Low, leg.High, along[at].Low, along[at].High) > 1)
                    return false;
            }

            LaneWork.Spend(1 + at - first);
        }
        return true;
    }

    /// <summary>The route with one run moved, its ends along the faces they are on; into <see cref="_candidate"/>.</summary>
    private bool Aside(int edge, in LaneRun run, double shift) {
        ReadOnlySpan<LanePoint> points = PointsOf(edge);
        _candidate.Clear();
        _candidate.AddRange(points);
        for (int i = run.Index; i <= run.Index + 1; i++)
            _candidate[i] = run.Level ? _candidate[i] with { Y = _candidate[i].Y + shift } : _candidate[i] with { X = _candidate[i].X + shift };
        return (run.Index > 0 || OnFace(_edges[edge].From, run.Level, run.At + shift))
            && (run.Index < points.Length - 2 || OnFace(_edges[edge].To, run.Level, run.At + shift));
    }

    private bool OnFace(int node, bool level, double at) {
        LaneRect box = _nodes[node].Rect;
        return level ? at >= box.Top + CornerRoom - 0.1 && at <= box.Bottom - CornerRoom + 0.1 : at >= box.Left + CornerRoom - 0.1 && at <= box.Right - CornerRoom + 0.1;
    }

    /// <summary>A line from box to box, off the middle of the first; into <see cref="_candidate"/>.</summary>
    private bool Straight(int edge, double offset) {
        ref readonly LaneNode from = ref _nodes[_edges[edge].From];
        ref readonly LaneNode to = ref _nodes[_edges[edge].To];
        if (_edges[edge].From == _edges[edge].To || !from.HasSize || !to.HasSize)
            return false;
        LaneRect a = from.Rect, b = to.Rect;
        _candidate.Clear();
        if (b.Left > a.Right || a.Left > b.Right) {
            double y = from.Y + offset;
            _candidate.Append([new(b.Left > a.Right ? a.Right : a.Left, y), new(b.Left > a.Right ? b.Left : b.Right, y)]);
            return OnFace(_edges[edge].From, true, y) && OnFace(_edges[edge].To, true, y);
        }
        if (b.Top > a.Bottom || a.Top > b.Bottom) {
            double x = from.X + offset;
            _candidate.Append([new(x, b.Top > a.Bottom ? a.Bottom : a.Top), new(x, b.Top > a.Bottom ? b.Top : b.Bottom)]);
            return OnFace(_edges[edge].From, false, x) && OnFace(_edges[edge].To, false, x);
        }
        return false;
    }
}
