using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// `reassignCrossingExternalRailChannels`: runs outside the boxes they join change places among themselves.
internal sealed partial class LaneRoutes {
    /// <summary>A run between two turns that lies outside both boxes its edge joins, from point <see cref="Index"/> of the route.</summary>
    private readonly record struct Rail(int Edge, int Index, LaneFace Side, double At, double Low, double High);

    /// <summary>
    /// An edge with rails in the set being looked at: its route with them where they are, or with them moved. <see cref="Own"/> is
    /// how often it crosses the routes outside the set (less those it leaves), <see cref="Crossings"/> how often the set's others where
    /// they are, and <see cref="Shares"/> how many of those it lies on. It fails if it has no route, or one through a box or on another edge's.
    /// </summary>
    private struct Member {
        internal int Edge, Place, FirstRun, RunCount, Bends, Own, Crossings, Shares;
        internal bool Fails;
    }

    /// <summary>The most rails of which every order is tried.</summary>
    private const int MostPermuted = 6;

    private readonly List<Rail> _rails = [], _railSet = [];
    private readonly List<bool> _railSeen = [];
    private readonly List<Member> _members = [], _drafts = [];
    private readonly List<LaneRun> _keptRuns = [], _draftRuns = [];
    private readonly List<double> _coords = [];
    /// <summary>The place in <see cref="_members"/> of each rail's edge, and by edge, whether it is in the set.</summary>
    private readonly List<int> _railMember = [];
    private readonly List<bool> _inSet = [];
    /// <summary>The set with every rail where it is: the drawing's crossings and turns, the edges that fail and the pairs on one track.</summary>
    private (int Crossings, int Bends, int Fails, int Shares) _asItIs;

    /// <summary>
    /// The runs that lie beside each other outside their boxes take each other's lines, or lines 12 px further out, where that
    /// crosses less, crossing and then turning least and moving least; the best change in the drawing first, four times at most.
    /// Up to six runs every order is tried, above that every exchange of two.
    /// </summary>
    private void ReassignRails() {
        const int MostRounds = 4;
        const double RailGap = 12;
        NoteBoxes();
        Span<double> to = stackalloc double[MostPermuted];
        for (int round = 0; round < MostRounds; round++) {
            Index();
            if (_totalCrossings == 0)
                return;
            FindRails();
            (int crossings, int bends, double moved) best = (_totalCrossings, _totalBends, double.PositiveInfinity);
            bool found = false;
            _railSeen.Clear();
            for (int i = 0; i < _rails.Count; i++)
                _railSeen.Add(false);
            // The best change: its edges in `_cropped`, their points in `_uncropped`.
            for (int i = 0; i < _rails.Count; i++) {
                if (_railSeen[i] || !Collect(i))
                    continue;
                NoteMembers();
                if (_railSet.Count > MostPermuted) {
                    // An exchange mends two edges at most.
                    if (_asItIs.Fails > 2)
                        continue;
                    for (int a = 0; a < _railSet.Count; a++) {
                        for (int b = a + 1; b < _railSet.Count; b++)
                            Try([], a, b);
                    }

                    continue;
                }
                _coords.Clear();
                foreach (Rail rail in _railSet) {
                    bool known = false;
                    foreach (double coord in _coords)
                        known |= Math.Abs(coord - rail.At) < Epsilon;
                    if (!known)
                        _coords.Add(rail.At);
                }
                while (_coords.Count < _railSet.Count) {
                    double low = double.PositiveInfinity, high = double.NegativeInfinity;
                    foreach (double coord in _coords)
                        (low, high) = (Math.Min(low, coord), Math.Max(high, coord));
                    double by = RailGap * (_railSet.Count - _coords.Count);
                    _coords.Add(_railSet[0].Side is LaneFace.Left or LaneFace.Top ? low - by : high + by);
                }
                Permute(to[.._railSet.Count], 0, 0);
            }
            if (!found)
                return;
            foreach ((int edge, int start, int count) in _cropped) {
                _routes[edge].Clear();
                _routes[edge].AddRange(_uncropped.Span().Slice(start, count));
            }

            void Permute(Span<double> to, int at, int used) {
                if (at == to.Length) {
                    bool differs = false;
                    for (int i = 0; i < to.Length; i++)
                        differs |= Math.Abs(to[i] - _railSet[i].At) >= Epsilon;
                    if (differs)
                        Try(to, -1, -1);
                    return;
                }
                for (int i = 0; i < to.Length; i++) {
                    if ((used & (1 << i)) != 0)
                        continue;
                    to[at] = _coords[i];
                    Permute(to, at + 1, used | (1 << i));
                }
            }

            void Try(ReadOnlySpan<double> to, int one, int two) {
                if (!Draft(to, one, two) || !SharesNone())
                    return;
                (int crossings, int bends) = CrossingsAndBends();
                if (crossings >= _totalCrossings || crossings > best.crossings)
                    return;
                double moved = 0;
                if (one >= 0) {
                    moved = Math.Abs(_railSet[two].At - _railSet[one].At) + Math.Abs(_railSet[one].At - _railSet[two].At);
                }
                else {
                    for (int i = 0; i < to.Length; i++)
                        moved += Math.Abs(to[i] - _railSet[i].At);
                }

                if (crossings == best.crossings && (bends > best.bends || (bends == best.bends && moved >= best.moved)))
                    return;
                foreach (ref readonly Member member in _drafts.Span()) {
                    if (HitsAny(member.Edge, DraftRuns(member)))
                        return;
                }

                (best, found) = ((crossings, bends, moved), true);
                _cropped.Clear();
                _uncropped.Clear();
                foreach (ref readonly Member member in _members.Span()) {
                    if (!IsDrafted(member.Place))
                        Take(member.Edge, KeptRuns(member));
                }

                foreach (ref readonly Member member in _drafts.Span())
                    Take(member.Edge, DraftRuns(member));

                void Take(int edge, ReadOnlySpan<LaneRun> runs) {
                    _cropped.Add((edge, _uncropped.Count, runs.Length + 1));
                    foreach (ref readonly LaneRun run in runs)
                        _uncropped.Add(run.A);
                    _uncropped.Add(runs[^1].B);
                }
            }
        }
    }

    private void FindRails() {
        _rails.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            LaneEdge edge = _edges[e];
            if (!_nodes[edge.From].HasSize || !_nodes[edge.To].HasSize)
                continue;
            LaneRect from = _nodes[edge.From].Rect, to = _nodes[edge.To].Rect;
            foreach (ref readonly LaneRun run in RunsOf(e)) {
                if (run.Index == 0 || run.Index + 1 >= _indexed[e].PointCount - 1)
                    continue;
                bool before = run.At < (run.Level ? Math.Min(from.Top, to.Top) : Math.Min(from.Left, to.Left)) - Epsilon;
                if (before || run.At > (run.Level ? Math.Max(from.Bottom, to.Bottom) : Math.Max(from.Right, to.Right)) + Epsilon)
                    _rails.Add(new(e, run.Index, run.Level ? before ? LaneFace.Top : LaneFace.Bottom : before ? LaneFace.Left : LaneFace.Right, run.At, run.Low, run.High));
            }
        }
    }

    /// <summary>Collects the rails beside each other, from one on; whether there is more than that one.</summary>
    private bool Collect(int from) {
        _stack.Clear();
        _stack.Add(from);
        _railSet.Clear();
        _railSeen[from] = true;
        while (_stack.Count > 0) {
            Rail rail = _rails[_stack[^1]];
            _stack.RemoveAt(_stack.Count - 1);
            _railSet.Add(rail);
            LaneWork.Spend(_rails.Count);
            for (int i = 0; i < _rails.Count; i++) {
                Rail other = _rails[i];
                if (_railSeen[i] || other.Edge == rail.Edge || other.Side != rail.Side || Overlap(rail.Low, rail.High, other.Low, other.High) < LeastShared)
                    continue;
                _railSeen[i] = true;
                _stack.Add(i);
            }
        }
        return _railSet.Count > 1;
    }

    /// <summary>
    /// Notes the edges of the set, with their routes as they are but for points between two others on a line, and what holds of
    /// the drawing with all of them so: a try then looks only at the routes it moves.
    /// </summary>
    private void NoteMembers() {
        foreach (ref readonly Member member in _members.Span()) {
            if (member.Edge < _inSet.Count)
                _inSet[member.Edge] = false;
        }

        while (_inSet.Count < _edgeCount)
            _inSet.Add(false);
        _members.Clear();
        _keptRuns.Clear();
        _railMember.Clear();
        foreach (Rail rail in _railSet) {
            int place = 0;
            while (place < _members.Count && _members[place].Edge != rail.Edge)
                place++;
            _railMember.Add(place);
            if (place < _members.Count)
                continue;
            _scratch.Clear();
            _scratch.AddRange(PointsOf(rail.Edge));
            Simplify(_scratch);
            var kept = new Member { Edge = rail.Edge, Place = place, FirstRun = _keptRuns.Count, Fails = true };
            if (Runs(_scratch.Span(), _runs) && _runs.Count > 0) {
                (kept.RunCount, kept.Bends, kept.Fails) = (_runs.Count, Bends(_scratch.Span()), HitsAny(rail.Edge, _runs.Span()));
                _keptRuns.AddRange(_runs.Span());
            }
            _members.Add(kept);
            _inSet[rail.Edge] = true;
        }
        LaneWork.Spend(_railSet.Count * (long)_members.Count / 16);
        Span<Member> members = _members.Span();
        _asItIs = (_totalCrossings, _totalBends, 0, 0);
        foreach (ref Member member in members) {
            member.Fails = member.Fails || SharesOutside(KeptRuns(member));
            _asItIs.Fails += member.Fails ? 1 : 0;
        }
        // No exchange mends more than two, and orders are tried of few.
        if (_asItIs.Fails > 2 && _railSet.Count > MostPermuted)
            return;
        for (int m = 0; m < members.Length; m++) {
            ref Member member = ref members[m];
            ReadOnlySpan<LaneRun> runs = KeptRuns(member), before = RunsOf(member.Edge);
            member.Own = OwnCrossings(member, runs);
            for (int other = m + 1; other < members.Length; other++) {
                int crossings = Crossings(runs, KeptRuns(members[other]));
                member.Crossings += crossings;
                members[other].Crossings += crossings;
                _asItIs.Crossings += crossings + Crossings(before, RunsOf(members[other].Edge));
                if (OnOneTrack(runs, KeptRuns(members[other]))) {
                    member.Shares++;
                    members[other].Shares++;
                    _asItIs.Shares++;
                }
            }
            LaneWork.Spend(members.Length);
            _asItIs.Crossings += member.Own - _indexed[member.Edge].Crossings;
            _asItIs.Bends += member.Bends - _indexed[member.Edge].Bends;
        }
    }

    /// <summary>How often the runs of an edge of the set cross the routes, but for those of the set's.</summary>
    private int OwnCrossings(in Member member, ReadOnlySpan<LaneRun> runs) {
        int count = CrossingsWithOthers(runs, member.Edge);
        foreach (ref readonly Member other in _members.Span()) {
            if (other.Edge != member.Edge)
                count -= Crossings(runs, RunsOf(other.Edge));
        }

        LaneWork.Spend(_members.Count);
        return count;
    }

    /// <summary>
    /// The routes that change with the rails at the lines given, or with two rails' lines exchanged, into <see cref="_drafts"/>;
    /// false where one is no route any more or one that stays fails.
    /// </summary>
    private bool Draft(ReadOnlySpan<double> to, int one, int two) {
        _drafts.Clear();
        _draftRuns.Clear();
        LaneWork.Spend(1);
        if (one >= 0) {
            (int first, int second) = (_railMember[one], _railMember[two]);
            if (_railSet[one].At != _railSet[two].At) {
                _drafts.Add(_members[first]);
                if (second != first)
                    _drafts.Add(_members[second]);
            }
        }
        else {
            for (int m = 0; m < _members.Count; m++) {
                bool moves = false;
                for (int i = 0; i < to.Length; i++)
                    moves |= _railMember[i] == m && to[i] != _railSet[i].At;
                if (moves)
                    _drafts.Add(_members[m]);
            }
        }
        // Whatever is wrong with the set as it is has to be with the routes that move.
        (int fails, int shares) = (_asItIs.Fails, _asItIs.Shares);
        Span<Member> drafts = _drafts.Span();
        foreach (ref readonly Member draft in drafts)
            fails -= draft.Fails ? 1 : 0;
        if (fails > 0)
            return false;
        for (int d = 0; d < drafts.Length && shares > 0; d++) {
            shares -= drafts[d].Shares;
            for (int other = d + 1; other < drafts.Length; other++) {
                if (OnOneTrack(KeptRuns(drafts[d]), KeptRuns(drafts[other])))
                    shares++;
            }
        }
        if (shares > 0)
            return false;
        foreach (ref Member draft in drafts) {
            _candidate.Clear();
            _candidate.AddRange(PointsOf(draft.Edge));
            if (one >= 0) {
                Move(one, _railSet[two].At, draft.Place);
                Move(two, _railSet[one].At, draft.Place);
            }
            else {
                for (int i = 0; i < to.Length; i++)
                    Move(i, to[i], draft.Place);
            }
            Dedupe(_candidate);
            Simplify(_candidate);
            if (!Runs(_candidate.Span(), _runs) || _runs.Count == 0)
                return false;
            (draft.FirstRun, draft.RunCount, draft.Bends) = (_draftRuns.Count, _runs.Count, Bends(_candidate.Span()));
            _draftRuns.AddRange(_runs.Span());
        }
        return true;

        void Move(int rail, double at, int member) {
            if (_railMember[rail] != member || at == _railSet[rail].At)
                return;
            for (int p = _railSet[rail].Index; p <= _railSet[rail].Index + 1; p++)
                _candidate[p] = _railSet[rail].Side is LaneFace.Left or LaneFace.Right ? _candidate[p] with { X = at } : _candidate[p] with { Y = at };
        }
    }

    private ReadOnlySpan<LaneRun> KeptRuns(in Member member) => _keptRuns.Span().Slice(_members[member.Place].FirstRun, _members[member.Place].RunCount);
    private ReadOnlySpan<LaneRun> DraftRuns(in Member member) => _draftRuns.Span().Slice(member.FirstRun, member.RunCount);

    private bool IsDrafted(int place) {
        foreach (ref readonly Member draft in _drafts.Span()) {
            if (draft.Place == place)
                return true;
        }

        return false;
    }

    private bool HitsAny(int edge, ReadOnlySpan<LaneRun> runs) {
        foreach (ref readonly LaneRun run in runs) {
            if (HitsSolid(run.A, run.B, BoxRoom, _edges[edge].From, _edges[edge].To) || Hits(_labels, run.A, run.B, BoxRoom))
                return true;
        }

        return false;
    }

    /// <summary>Whether runs lie on a route outside the set.</summary>
    private bool SharesOutside(ReadOnlySpan<LaneRun> runs) {
        foreach (ref readonly LaneRun run in runs) {
            ReadOnlySpan<IndexedRun> along = (run.Level ? _levels : _uprights).Span();
            int first = FirstAt(along, run.At - 1), i = first;
            for (; i < along.Length && along[i].At <= run.At + 1; i++) {
                if (!_inSet[along[i].Edge] && Shared(run, along[i].Run, 0.5) >= LeastShared)
                    return true;
            }

            LaneWork.Spend(1 + i - first);
        }
        return false;
    }

    /// <summary>Whether no draft lies on another, on an edge of the set that stays or on a route outside it.</summary>
    private bool SharesNone() {
        ReadOnlySpan<Member> drafts = _drafts.Span();
        for (int d = 0; d < drafts.Length; d++) {
            ReadOnlySpan<LaneRun> runs = DraftRuns(drafts[d]);
            if (SharesOutside(runs))
                return false;
            LaneWork.Spend(_members.Count);
            foreach (ref readonly Member other in _members.Span()) {
                if (!IsDrafted(other.Place) && OnOneTrack(runs, KeptRuns(other)))
                    return false;
            }

            for (int other = d + 1; other < drafts.Length; other++) {
                if (OnOneTrack(runs, DraftRuns(drafts[other])))
                    return false;
            }
        }
        return true;
    }

    /// <summary>The drawing's crossings and turns with the drafts in place of their routes.</summary>
    private (int Crossings, int Bends) CrossingsAndBends() {
        (int crossings, int bends, _, _) = _asItIs;
        ReadOnlySpan<Member> drafts = _drafts.Span();
        for (int d = 0; d < drafts.Length; d++) {
            ReadOnlySpan<LaneRun> runs = DraftRuns(drafts[d]);
            crossings += OwnCrossings(drafts[d], runs) - drafts[d].Own - drafts[d].Crossings;
            bends += drafts[d].Bends - _members[drafts[d].Place].Bends;
            LaneWork.Spend(_members.Count);
            foreach (ref readonly Member other in _members.Span()) {
                if (!IsDrafted(other.Place))
                    crossings += Crossings(runs, KeptRuns(other));
            }

            for (int other = d + 1; other < drafts.Length; other++)
                crossings += Crossings(runs, DraftRuns(drafts[other])) + Crossings(KeptRuns(drafts[d]), KeptRuns(drafts[other]));
        }
        return (crossings, bends);
    }
}
