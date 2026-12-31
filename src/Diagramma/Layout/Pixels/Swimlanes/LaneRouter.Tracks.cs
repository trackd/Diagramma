using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

// The tracks of the shared lines (router.ts phases 2 and 3).
internal sealed partial class LaneRouter {
    /// <summary>How far apart the tracks of one line are set (<c>TRACK_SPACING</c>).</summary>
    private const double TrackSpacing = 10;
    /// <summary>How often the crossing reduction goes over all lines at most (<c>MAX_ITER</c>).</summary>
    private const int MostRounds = 10;

    /// <summary>A straight run of an edge on a shared line, in its line's track between two others (-1: none).</summary>
    private struct Segment {
        internal int Link, Index, Line, Track, Previous, Next;
        internal bool Upright;
        /// <summary>Whether a run beside it in its edge is upright, and whether one is level.</summary>
        internal bool BesideUpright, BesideLevel;
        internal double From, To, Coord;
    }

    private struct Track {
        internal int First, Last, Next;
        /// <summary>In phase 3: which way its edges go on the whole, and where it is drawn; <see cref="Seen"/> marks its cluster.</summary>
        internal double Score, Coord;
        internal int Seen;
    }

    private readonly List<Segment> _segments = [];
    private readonly List<Track> _tracks = [];
    /// <summary>Each edge's segments: a stretch of <see cref="_segments"/>.</summary>
    private readonly List<(int First, int Count)> _linkSegments = [];
    private readonly List<(double Destination, double Base)> _destinations = [];
    private readonly List<int> _handles = [], _lineSegments = [], _firstOf = [], _used = [], _left = [], _right = [], _neutral = [];
    private readonly List<(int Start, int End)> _handleGroups = [];

    private Span<Segment> Segments => CollectionsMarshal.AsSpan(_segments);
    private Span<Track> Tracks => CollectionsMarshal.AsSpan(_tracks);

    private void AddSegments(int link, List<LanePoint> corners) {
        _linkSegments[link] = (_segments.Count, corners.Count - 1);
        for (int k = 0; k < corners.Count - 1; k++) {
            LanePoint a = corners[k], b = corners[k + 1];
            bool upright = Math.Abs(a.X - b.X) < Epsilon;
            double from = upright ? Math.Min(a.Y, b.Y) : Math.Min(a.X, b.X), to = upright ? Math.Max(a.Y, b.Y) : Math.Max(a.X, b.X);
            int line = Line(upright, upright ? a.X : a.Y), track = _lines[line].FirstTrack;
            if (track < 0)
                track = AddTrack(line);
            AddRouted(upright, _lines[line].Coord, from, to);
            _segments.Add(new() { Link = link, Index = k, Line = line, Upright = upright, From = from, To = to });
            Append(_segments.Count - 1, track);
        }
        Span<Segment> runs = Segments[^(corners.Count - 1)..];
        for (int k = 1; k < runs.Length; k++) {
            (runs[k].BesideUpright, runs[k].BesideLevel) = (runs[k].BesideUpright || runs[k - 1].Upright, runs[k].BesideLevel || !runs[k - 1].Upright);
            (runs[k - 1].BesideUpright, runs[k - 1].BesideLevel) = (runs[k - 1].BesideUpright || runs[k].Upright, runs[k - 1].BesideLevel || !runs[k].Upright);
        }
    }

    private int AddTrack(int line) {
        int track = _tracks.Count;
        _tracks.Add(new() { First = -1, Last = -1, Next = -1 });
        ref SharedLine at = ref CollectionsMarshal.AsSpan(_lines)[line];
        if (at.FirstTrack < 0)
            at.FirstTrack = track;
        else
            Tracks[at.LastTrack].Next = track;
        at.LastTrack = track;
        return track;
    }

    private void Append(int segment, int track) {
        Span<Segment> segments = Segments;
        ref Track to = ref Tracks[track];
        (segments[segment].Track, segments[segment].Previous, segments[segment].Next) = (track, to.Last, -1);
        if (to.Last < 0)
            to.First = segment;
        else
            segments[to.Last].Next = segment;
        to.Last = segment;
    }

    private void Remove(int segment) {
        Span<Segment> segments = Segments;
        (int track, int previous, int next) = (segments[segment].Track, segments[segment].Previous, segments[segment].Next);
        if (previous < 0)
            Tracks[track].First = next;
        else
            segments[previous].Next = next;
        if (next < 0)
            Tracks[track].Last = previous;
        else
            segments[next].Previous = previous;
    }

    private static bool Overlap(in Segment a, in Segment b) => a.From < b.To && b.From < a.To;

    /// <summary>Whether a segment fits on a track beside its segments, but for one.</summary>
    private bool Fits(int segment, int track, int except) {
        Span<Segment> segments = Segments;
        int count = 1;
        for (int other = Tracks[track].First; other >= 0; other = segments[other].Next, count++) {
            if (other != except && Overlap(segments[other], segments[segment])) {
                LaneWork.Spend(count);
                return false;
            }
        }
        LaneWork.Spend(count);
        return true;
    }

    /// <summary>Two segments of one line are in each other's way: they overlap on one track, or the runs beside them in their edges cross.</summary>
    private bool Conflict(int a, int b) {
        Span<Segment> segments = Segments;
        if (segments[a].Track == segments[b].Track)
            return Overlap(segments[a], segments[b]);
        // Most edges turn at every run: then those beside two runs of one line all lie the same way, and cannot cross.
        if (!(segments[a].BesideUpright && segments[b].BesideLevel) && !(segments[a].BesideLevel && segments[b].BesideUpright))
            return false;
        (int firstA, int countA) = _linkSegments[segments[a].Link];
        (int firstB, int countB) = _linkSegments[segments[b].Link];
        for (int x = a - 1; x <= a + 1; x += 2) {
            for (int y = b - 1; y <= b + 1; y += 2) {
                if (x >= firstA && x < firstA + countA && y >= firstB && y < firstB + countB && segments[x].Upright != segments[y].Upright
                    && (segments[x].Upright ? Cross(segments[y], segments[x]) : Cross(segments[x], segments[y]))) {
                    return true;
                }
            }
        }

        return false;
    }

    private bool Cross(in Segment level, in Segment upright) {
        double x = _lines[upright.Line].Coord, y = _lines[level.Line].Coord;
        return x > level.From && x < level.To && y > upright.From && y < upright.To;
    }

    /// <summary>
    /// Takes two segments out of each other's way: they change tracks where both then fit, else the second moves to the first
    /// track it fits on, or a new one, with all its edge's runs on that line when <paramref name="chain"/>.
    /// </summary>
    private void Resolve(int a, int b, bool chain) {
        (int trackA, int trackB) = (Segments[a].Track, Segments[b].Track);
        if (trackA != trackB && Fits(a, trackB, b) && Fits(b, trackA, a)) {
            Remove(a);
            Remove(b);
            Append(b, trackA);
            Append(a, trackB);
            return;
        }
        int line = Segments[a].Line, to = _lines[line].FirstTrack;
        while (to >= 0 && !Fits(b, to, b))
            to = Tracks[to].Next;
        if (to < 0)
            to = AddTrack(line);
        if (!chain) {
            Remove(b);
            Append(b, to);
            return;
        }
        (int first, int count) = _linkSegments[Segments[b].Link];
        for (int segment = first; segment < first + count; segment++) {
            if (Segments[segment].Line != line)
                continue;
            Remove(segment);
            Append(segment, to);
        }
    }

    /// <summary>
    /// Phase 2: over the edges' first runs by the box they leave, their last runs by the box they reach, and all runs by line,
    /// until nothing is in the way of anything, ten times at most.
    /// </summary>
    private void ReduceCrossings() {
        _destinations.Clear();
        for (int link = 0; link < _linkCount; link++)
            _destinations.Add(Destination(link));
        _handles.Clear();
        _handleGroups.Clear();
        GroupHandles(head: false);
        int leaving = _handleGroups.Count;
        GroupHandles(head: true);
        // Links to segments, once ordered.
        Span<int> handles = CollectionsMarshal.AsSpan(_handles);
        for (int group = 0; group < _handleGroups.Count; group++) {
            for (int i = _handleGroups[group].Start; i < _handleGroups[group].End; i++)
                handles[i] = group < leaving ? _linkSegments[handles[i]].First : _linkSegments[handles[i]].First + _linkSegments[handles[i]].Count - 1;
        }

        _lineSegments.Clear();
        for (int i = 0; i < _segments.Count; i++)
            _lineSegments.Add(i);
        Span<int> ordered = CollectionsMarshal.AsSpan(_lineSegments);
        LaneSort.Sort(ordered, new ByLine(Segments));
        // The first round looks at every pair, and each run is set apart from the boxes after the last.
        long pairs = 0;
        foreach ((int start, int end) in _handleGroups)
            pairs += (end - start) * (end - start + 1L) / 2;
        for (int i = 0, next; i < ordered.Length; i = next) {
            for (next = i + 1; next < ordered.Length && Segments[ordered[next]].Line == Segments[ordered[i]].Line; next++) { }
            pairs += (next - i) * (next - i - 1L) / 2;
        }
        // One that changes anything is followed by another, which looks at the same pairs: a run never leaves its line.
        long apart = (long)_segments.Count * _walls.Count;
        LaneWork.Foresee(pairs + apart);

        for (int round = 0; round < MostRounds; round++) {
            bool changed = false;
            long next = LaneWork.Spent + (pairs * (round < MostRounds - 1 ? 2 : 1)) + apart;
            foreach ((int start, int end) in _handleGroups) {
                for (int i = start; i < end; i++) {
                    LaneWork.Spend(end - i);
                    for (int j = i + 1; j < end; j++) {
                        if (Segments[handles[i]].Line != Segments[handles[j]].Line || !Conflict(handles[i], handles[j]))
                            continue;
                        if (!changed)
                            LaneWork.Foresee(next - LaneWork.Spent);
                        changed = true;
                        Resolve(handles[i], handles[j], chain: true);
                    }
                }
            }
            for (int i = 0; i < ordered.Length; i++) {
                int line = Segments[ordered[i]].Line;
                for (int j = i + 1; j < ordered.Length && Segments[ordered[j]].Line == line; j++) {
                    LaneWork.Spend(1);
                    if (!Conflict(ordered[i], ordered[j]))
                        continue;
                    if (!changed)
                        LaneWork.Foresee(next - LaneWork.Spent);
                    changed = true;
                    Resolve(ordered[i], ordered[j], chain: false);
                }
            }
            if (!changed)
                break;
        }
    }

    /// <summary>Where an edge goes: the far end of its first level run after the first, seen from its first run's line.</summary>
    private (double Destination, double Base) Destination(int link) {
        (int first, int count) = _linkSegments[link];
        if (count == 0)
            return (0, 0);
        Span<Segment> segments = Segments;
        double at = _lines[segments[first].Line].Coord;
        for (int i = first + 1; i < first + count; i++) {
            if (!segments[i].Upright)
                return (Math.Abs(segments[i].From - at) > Math.Abs(segments[i].To - at) ? segments[i].From : segments[i].To, at);
        }

        return (at, at);
    }

    /// <summary>The routed edges by the box they leave or reach, the boxes in the order of their first edge.</summary>
    private void GroupHandles(bool head) {
        _firstOf.Clear();
        CollectionsMarshal.SetCount(_firstOf, _boxCount);
        Span<int> firstOf = CollectionsMarshal.AsSpan(_firstOf);
        firstOf.Fill(-1);
        int start = _handles.Count;
        for (int link = 0; link < _linkCount; link++) {
            if (_linkSegments[link].Count == 0)
                continue;
            ref int first = ref firstOf[head ? _links[link].To : _links[link].From];
            if (first < 0)
                first = link;
            _handles.Add(link);
        }
        Span<int> handles = CollectionsMarshal.AsSpan(_handles);
        LaneSort.Sort(handles[start..], new ByBox(_links, firstOf, head));
        while (start < handles.Length) {
            int box = head ? _links[handles[start]].To : _links[handles[start]].From, end = start + 1;
            while (end < handles.Length && (head ? _links[handles[end]].To : _links[handles[end]].From) == box)
                end++;
            if (head)
                LaneSort.Sort(handles[start..end], new ByArrival(CollectionsMarshal.AsSpan(_linkSegments), Segments));
            else
                LaneSort.Sort(handles[start..end], new ByDeparture(this));
            _handleGroups.Add((start, end));
            start = end;
        }
    }

    private readonly ref struct ByBox(LaneLink[] links, ReadOnlySpan<int> firstOf, bool head) : IComparer<int> {
        private readonly ReadOnlySpan<int> _firstOf = firstOf;
        public int Compare(int x, int y) {
            int order = _firstOf[head ? links[x].To : links[x].From].CompareTo(_firstOf[head ? links[y].To : links[y].From]);
            return order != 0 ? order : x.CompareTo(y);
        }
    }

    private readonly ref struct ByLine(ReadOnlySpan<Segment> segments) : IComparer<int> {
        private readonly ReadOnlySpan<Segment> _segments = segments;
        public int Compare(int x, int y) {
            int order = _segments[x].Line.CompareTo(_segments[y].Line);
            if (order == 0)
                order = _segments[x].Link.CompareTo(_segments[y].Link);
            return order != 0 ? order : x.CompareTo(y);
        }
    }

    /// <summary>The less an edge strays from its first line the earlier; then by where it goes, the longer way first, the fewer runs first.</summary>
    private readonly struct ByDeparture(LaneRouter router) : IComparer<int> {
        public int Compare(int x, int y) {
            (double toX, double baseX) = router._destinations[x];
            (double toY, double baseY) = router._destinations[y];
            double strayX = Math.Abs(toX - baseX), strayY = Math.Abs(toY - baseY);
            if (Math.Abs(strayX - strayY) > 1)
                return strayX.CompareTo(strayY);
            if (Math.Abs(toX - toY) > 1)
                return toX.CompareTo(toY);
            double farX = Distance(x), farY = Distance(y);
            if (Math.Abs(farX - farY) > 1)
                return farY.CompareTo(farX);
            (int firstX, int countX) = router._linkSegments[x];
            (int firstY, int countY) = router._linkSegments[y];
            if (countX != countY)
                return countX - countY;
            if (countX != 1)
                return 0;
            Segment runX = router._segments[firstX], runY = router._segments[firstY];
            double spanX = Math.Abs(runX.To - runX.From), spanY = Math.Abs(runY.To - runY.From);
            return Math.Abs(spanX - spanY) > 1 ? spanX.CompareTo(spanY) : 0;
        }
        private double Distance(int link) => Math.Abs(router._ends[link].Dx) + Math.Abs(router._ends[link].Dy);
    }

    /// <summary>The shorter the run before the last, the earlier; ties in edge order.</summary>
    private readonly ref struct ByArrival(ReadOnlySpan<(int First, int Count)> links, ReadOnlySpan<Segment> segments) : IComparer<int> {
        private readonly ReadOnlySpan<(int First, int Count)> _links = links;
        private readonly ReadOnlySpan<Segment> _segments = segments;
        public int Compare(int x, int y) {
            double a = Length(x), b = Length(y);
            return Math.Abs(a - b) > 0.1 ? a.CompareTo(b) : x.CompareTo(y);
        }
        private double Length(int link) {
            (int first, int count) = _links[link];
            return count < 2 ? 0 : Math.Abs(_segments[first + count - 2].To - _segments[first + count - 2].From);
        }
    }

    /// <summary>
    /// Phase 3: where each run is drawn. The tracks of a line that meet are set 10 px apart, those whose edges go left on the
    /// left and those that go right on the right, the furthest going outermost.
    /// </summary>
    private void SetTracksApart() {
        int cluster = 0;
        for (int line = 0; line < _lines.Count; line++) {
            _lineSegments.Clear();
            for (int track = _lines[line].FirstTrack; track >= 0; track = Tracks[track].Next) {
                for (int segment = Tracks[track].First; segment >= 0; segment = Segments[segment].Next)
                    _lineSegments.Add(segment);
            }

            Span<int> runs = CollectionsMarshal.AsSpan(_lineSegments);
            LaneSort.Sort(runs, new ByStart(Segments));
            for (int start = 0; start < runs.Length;) {
                double reach = Segments[runs[start]].To;
                int end = start + 1;
                for (; end < runs.Length && Segments[runs[end]].From < reach; end++)
                    reach = Math.Max(reach, Segments[runs[end]].To);
                SetClusterApart(line, runs[start..end], ++cluster);
                start = end;
            }
        }
    }

    private readonly ref struct ByStart(ReadOnlySpan<Segment> segments) : IComparer<int> {
        private readonly ReadOnlySpan<Segment> _segments = segments;
        public int Compare(int x, int y) => _segments[x].From.CompareTo(_segments[y].From);
    }

    private void SetClusterApart(int line, ReadOnlySpan<int> runs, int cluster) {
        Span<Segment> segments = Segments;
        Span<Track> tracks = Tracks;
        double middle = _lines[line].Coord;
        _used.Clear();
        foreach (int run in runs) {
            ref Track track = ref tracks[segments[run].Track];
            if (track.Seen != cluster) {
                (track.Seen, track.Score) = (cluster, 0);
                _used.Add(segments[run].Track);
            }
            (double destination, double from) = _destinations[segments[run].Link];
            track.Score += destination - from;
        }
        _left.Clear();
        _right.Clear();
        _neutral.Clear();
        int nearest = _used[0];
        foreach (int track in _used) {
            (tracks[track].Score < -1 ? _left : tracks[track].Score > 1 ? _right : _neutral).Add(track);
            if (Math.Abs(tracks[track].Score) < Math.Abs(tracks[nearest].Score))
                nearest = track;
        }
        LaneSort.Sort(CollectionsMarshal.AsSpan(_left), new ByScore(tracks, -1));
        LaneSort.Sort(CollectionsMarshal.AsSpan(_right), new ByScore(tracks, 1));
        for (int i = 0; i < _left.Count; i++)
            tracks[_left[i]].Coord = middle - ((i + 1) * TrackSpacing);
        if (_neutral.Count == 0) {
            // The one that strays least takes the line itself. On the left the others keep the places they had beside it.
            _right.Remove(nearest);
            _neutral.Add(nearest);
        }
        for (int i = 0; i < _neutral.Count; i++)
            tracks[_neutral[i]].Coord = i == 0 ? middle : middle + ((i % 2 == 1 ? 1 : -1) * Math.Ceiling(i / 2.0) * TrackSpacing * 0.5);
        for (int i = 0; i < _right.Count; i++)
            tracks[_right[i]].Coord = middle + ((i + 1) * TrackSpacing);
        foreach (int run in runs)
            segments[run].Coord = ClearCoord(segments[run], tracks[segments[run].Track].Coord, middle);
    }

    private readonly ref struct ByScore(ReadOnlySpan<Track> tracks, int sign) : IComparer<int> {
        private readonly ReadOnlySpan<Track> _tracks = tracks;
        public int Compare(int x, int y) => sign * _tracks[x].Score.CompareTo(_tracks[y].Score);
    }

    /// <summary>
    /// Where a run may be drawn: on its track, else as far off the line on its other side, else on the line, which the search
    /// kept clear of the boxes.
    /// </summary>
    private double ClearCoord(in Segment run, double coord, double middle) {
        if (!Hits(run, coord))
            return coord;
        double mirrored = (2 * middle) - coord;
        return Hits(run, mirrored) ? middle : mirrored;

        bool Hits(in Segment run, double at) {
            LaneLink link = _links[run.Link];
            LanePoint a = run.Upright ? new(at, run.From) : new(run.From, at), b = run.Upright ? new(at, run.To) : new(run.To, at);
            return Blocked(a, b, link.From, link.To) || Inside(link.From, a, b) || Inside(link.To, a, b);
        }

        bool Inside(int box, LanePoint a, LanePoint b) {
            if (_wallOf[box] < 0)
                return false;
            (double left, double top, double right, double bottom, _) = _walls[_wallOf[box]];
            return Math.Max(a.X, b.X) > left + Padding + 1 && Math.Min(a.X, b.X) < right - Padding - 1
                && Math.Max(a.Y, b.Y) > top + Padding + 1 && Math.Min(a.Y, b.Y) < bottom - Padding - 1;
        }
    }

    /// <summary>An edge's points again, from its port over its runs where they are drawn now.</summary>
    private void Rebuild(int index, List<LanePoint> route) {
        LaneLink link = _links[index];
        Ends ends = _ends[index];
        LanePoint tail = Port(link.From, ends.Leave, ends.LeaveOffset), head = Port(link.To, ends.Arrive, ends.ArriveOffset);
        (int first, int count) = _linkSegments[index];
        ReadOnlySpan<Segment> runs = Segments.Slice(first, count);
        _full.Clear();
        _full.Add(tail);
        for (int k = 0; k < count; k++) {
            ref readonly Segment run = ref runs[k];
            LanePoint before = _full[^1];
            double along = run.Upright ? before.Y : before.X;
            if (Math.Abs((run.Upright ? before.X : before.Y) - run.Coord) > Epsilon)
                _full.Add(On(run, along));
            if (k == count - 1) {
                _full.Add(On(run, Math.Abs(run.From - along) < Math.Abs(run.To - along) ? run.To : run.From));
                continue;
            }
            ref readonly Segment next = ref runs[k + 1];
            if (next.Upright != run.Upright) {
                _full.Add(On(run, next.Coord));
            }
            else if (Math.Abs(run.Coord - next.Coord) > Epsilon) {
                double junction = run.Upright ? (along + next.From) / 2 : Shared(run, next);
                _full.Add(On(run, junction));
                _full.Add(On(next, junction));
            }
            else if (k == 0 || k == count - 2) {
                _full.Add(On(run, Shared(run, next)));
            }
        }
        LanePoint last = _full[^1];
        if (Math.Abs(last.X - head.X) > Epsilon || Math.Abs(last.Y - head.Y) > Epsilon)
            _full.Add(head);
        route.Clear();
        foreach (LanePoint point in _full) {
            if (route.Count == 0 || Math.Abs(point.X - route[^1].X) > Epsilon || Math.Abs(point.Y - route[^1].Y) > Epsilon)
                route.Add(point);
        }

        static LanePoint On(in Segment run, double along) {
            return run.Upright ? new(run.Coord, along) : new(along, run.Coord);
        }

        static double Shared(in Segment run, in Segment next) {
            return Math.Abs(run.To - next.From) < Epsilon || Math.Abs(run.To - next.To) < Epsilon ? run.To : run.From;
        }
    }
}
