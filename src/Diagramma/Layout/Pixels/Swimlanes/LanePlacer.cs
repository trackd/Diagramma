using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Swimlanes;

/// <summary>
/// Where Mermaid 13's swimlane layout puts everything before it routes (core/src/layout/swimlane/phase4.coordinates.ts and
/// helpers.ts <c>writeBackToLayoutData</c>), and the turn a drawing that runs sideways or up takes after
/// (direction/lrTransform.ts). Ranks grow down and lanes lie beside each other; what stands nowhere yet, a loop's label, has no
/// number for its X. One pass over nodes, edges and ranks each, but for the nodes of a row, which look at the groups round them.
/// </summary>
internal sealed class LanePlacer {
    /// <summary>The least height of a lane's title band, and what a lane keeps above its members at least.</summary>
    private const double TitleBand = 21, LeastHeader = 36;
    /// <summary>The least room beside a lane's members, and round a label between two ranks.</summary>
    private const double LeastPadding = 20, RoundLabel = 16;

    private LaneNode[] _nodes = [];
    private LaneEdge[] _edges = [];
    private int[] _ranks = [], _column = [], _titleGap = [], _depth = [];
    private double[] _titleRoom = [], _loopRoom = [];
    private bool[] _before = [], _after = [];
    private int _nodeCount, _edgeCount, _columns;
    private bool _sideways, _up;
    private double _nodeGap;
    /// <summary>The nodes by rank and lane, and each such row.</summary>
    private readonly List<int> _byRow = [], _groups = [];
    private readonly Dictionary<(int Rank, int Column), (int First, int Count)> _rows = [];
    private readonly List<(int Label, int Edge, int Rank, int Column, bool Before)> _beside = [];
    private readonly List<(int Gap, int Column, int Edge)> _between = [];
    private readonly List<(double At, int Index)> _wanted = [];
    private readonly Dictionary<(int Rank, int Column, bool Before), double> _spans = [], _ends = [];
    private readonly List<double> _placed = [], _targets = [];

    /// <summary>
    /// Places the nodes, labels and groups. <paramref name="ranks"/> holds each node's rank, <paramref name="lanes"/> every lane from
    /// the first on, those with nothing in them too, and <paramref name="keys"/> the order of the nodes in a row.
    /// <paramref name="closing"/> says which edges run against the flow.
    /// </summary>
    internal void Place(LaneNode[] nodes, int nodeCount, LaneEdge[] edges, int edgeCount, int[] ranks, ReadOnlySpan<int> lanes, int[] keys,
        ReadOnlySpan<bool> closing, double nodeGap, double rankGap, bool sideways, bool up) {
        (_nodes, _nodeCount, _edges, _edgeCount, _ranks, _nodeGap, _sideways, _up) = (nodes, nodeCount, edges, edgeCount, ranks, nodeGap, sideways, up);
        LaneWork.Spend(4L * (nodeCount + edgeCount));
        int rankCount = NoteRows(lanes, keys, closing, out int[] through);
        if (rankCount == 0)
            return;
        NoteDepths();
        double laneGap = Math.Max(2 * nodeGap, LaneReach());
        double stretch = sideways ? Math.Min(MostStretch, Stretch(nodes, nodeCount)) : 1;

        double[] heights = new double[rankCount];
        double[] room = new double[rankCount];
        double[] widths = new double[rankCount];
        for (int i = 0; i < nodeCount; i++) {
            if (!IsStep(i))
                continue;
            heights[ranks[i]] = Math.Max(heights[ranks[i]], nodes[i].Height);
            widths[ranks[i]] = Math.Max(widths[ranks[i]], nodes[i].Width);
        }
        NoteLabels(lanes);
        foreach ((int label, _, int rank, _, _) in _beside)
            heights[rank] = Math.Max(heights[rank], nodes[label].Height);
        if (sideways) {
            for (int r = 0; r + 1 < rankCount; r++)
                room[r] = Math.Max(0, ((widths[r] + widths[r + 1]) / 2) - ((heights[r] / 2) + (heights[r + 1] / 2)) - rankGap);
        }

        widths.AsSpan().Clear();
        foreach ((int gap, _, int edge) in _between)
            widths[gap] = Math.Max(widths[gap], ((sideways ? nodes[edges[edge].Label].Width : nodes[edges[edge].Label].Height) + (2 * RoundLabel)) / stretch);
        for (int r = 0; r < rankCount; r++)
            room[r] += widths[r];
        NoteLoops();

        // How wide each lane is, and its middle.
        double[] breadth = new double[_columns + 1];
        double[] middle = new double[_columns + 1];
        foreach (((_, int column), (int first, int count)) in _rows)
            breadth[column] = Math.Max(breadth[column], RowWidth(first, count));
        int most = 0;
        foreach (int count in through)
            most = Math.Max(most, count);
        // The placeholders of edges over several ranks share a column of their own, without breadth but for the gaps.
        if (most > 0)
            breadth[0] = nodeGap * (most - 1);
        for (int i = 0, next; i < _between.Count; i = next) {
            double span = 0;
            for (next = i; next < _between.Count && _between[next].Gap == _between[i].Gap && _between[next].Column == _between[i].Column; next++)
                span = span + nodes[edges[_between[next].Edge].Label].Width + (next > i ? nodeGap : 0);
            breadth[_between[i].Column] = Math.Max(breadth[_between[i].Column], span);
        }
        _spans.Clear();
        foreach ((int label, _, int rank, int column, bool before) in _beside)
            _spans[(rank, column, before)] = _spans.GetValueOrDefault((rank, column, before)) + nodeGap + nodes[label].Width;
        foreach ((_, _, int rank, int column, _) in _beside) {
            (int first, int count) = _rows[(rank, column)];
            breadth[column] = Math.Max(breadth[column], RowWidth(first, count)
                + (2 * Math.Max(_spans.GetValueOrDefault((rank, column, true)), _spans.GetValueOrDefault((rank, column, false)))));
        }
        int start = most > 0 ? 0 : 1;
        double total = 0;
        for (int c = start; c <= _columns; c++)
            total += breadth[c];
        total += laneGap * Math.Max(0, _columns - start);
        double cursor = -total / 2;
        (double[] nearer, double[] farther) = Spread ? FrameReaches() : ([], []);
        for (int c = start; c <= _columns; c++) {
            // The frames of two lanes' groups would else cover each other, or one the other lane's boxes.
            if (Spread && c > 1)
                cursor = Math.Max(cursor, middle[c - 1] + farther[c - 1] + nearer[c] + Clear - (breadth[c] / 2));
            middle[c] = cursor + (breadth[c] / 2);
            cursor += breadth[c];
            if (c < _columns)
                cursor += laneGap;
        }
        if (!sideways)
            RoomForTitles(room, rankCount);
        if (KeepApart)
            RoomForFrames(heights, room, rankCount, rankGap, stretch);

        // The ranks, one after the other; into widths the middle of the gap after each.
        double y = 0;
        for (int r = 0; r < rankCount; r++) {
            for (int c = 1; c <= _columns; c++) {
                if (_rows.TryGetValue((r, c), out (int First, int Count) row))
                    PlaceRow(row.First, row.Count, middle[c], y + (heights[r] / 2));
            }

            double gap = rankGap + room[r];
            widths[r] = y + heights[r] + (gap / 2);
            y += heights[r] + gap;
        }
        LaneWork.Spend((long)rankCount * _columns);
        PlaceLabels(widths);
        SizeGroups();
        SizeLanes();
    }

    /// <summary>Whether a node stands on a rank: it is no group and no label.</summary>
    private bool IsStep(int node) => !_nodes[node].Group && !_nodes[node].Label;

    private bool IsLane(int node) => _nodes[node].Group && _nodes[node].Parent < 0;

    /// <summary>How much further apart ranks lie sideways, for boxes wider than tall (<c>flowAxisStretch</c>).</summary>
    internal static double Stretch(LaneNode[] nodes, int count) {
        double width = 0, height = 0;
        int steps = 0;
        for (int i = 0; i < count; i++) {
            if (nodes[i].Group || nodes[i].Label)
                continue;
            width += nodes[i].Width;
            height += nodes[i].Height;
            steps++;
        }
        if (steps == 0)
            return 1;
        (width, height) = (width / steps, height / steps);
        return height > 0 ? Math.Max(1, width / height) : 1;
    }

    /// <summary>
    /// The rows, each lane's column (from 1, only lanes with nodes have one), and for each rank how many edges go past it;
    /// returns the number of ranks.
    /// </summary>
    private int NoteRows(ReadOnlySpan<int> lanes, int[] keys, ReadOnlySpan<bool> closing, out int[] through) {
        if (_column.Length < _nodeCount)
            _column = new int[_nodeCount];
        _column.AsSpan(0, _nodeCount).Clear();
        _byRow.Clear();
        int rankCount = 0;
        for (int i = 0; i < _nodeCount; i++) {
            if (!IsStep(i))
                continue;
            _column[_nodes[i].Lane] = 1;
            _byRow.Add(i);
            rankCount = Math.Max(rankCount, _ranks[i] + 1);
        }
        _columns = 0;
        foreach (int lane in lanes) {
            if (_column[lane] > 0)
                _column[lane] = ++_columns;
        }

        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group || _nodes[i].Parent >= 0)
                _column[i] = _nodes[i].Lane >= 0 ? _column[_nodes[i].Lane] : 0;
        }

        _byRow.Span().Sort((a, b) => _ranks[a] != _ranks[b] ? _ranks[a].CompareTo(_ranks[b])
            : _column[a] != _column[b] ? _column[a].CompareTo(_column[b]) : keys[a].CompareTo(keys[b]));
        _rows.Clear();
        for (int i = 0, next; i < _byRow.Count; i = next) {
            (int rank, int column) = (_ranks[_byRow[i]], _column[_byRow[i]]);
            for (next = i + 1; next < _byRow.Count && _ranks[_byRow[next]] == rank && _column[_byRow[next]] == column; next++) { }
            _rows[(rank, column)] = (i, next - i);
        }
        through = new int[rankCount + 1];
        for (int e = 0; e < _edgeCount; e++) {
            (int from, int to) = (_edges[e].From, _edges[e].To);
            if (from == to)
                continue;
            (from, to) = (_nodes[from].Group ? 0 : _ranks[from], _nodes[to].Group ? 0 : _ranks[to]);
            if (closing[e])
                (from, to) = (to, from);
            if (to - from > 1) {
                through[from + 1]++;
                through[to]--;
            }
        }
        for (int r = 1; r < rankCount; r++)
            through[r] += through[r - 1];
        return rankCount;
    }

    /// <summary>The nested groups from the deepest out, with how deep each is.</summary>
    private void NoteDepths() {
        if (_depth.Length < _nodeCount)
            (_depth, _titleGap, _titleRoom) = (new int[_nodeCount], new int[_nodeCount], new double[_nodeCount]);
        _groups.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group)
                continue;
            int depth = 0;
            for (int p = _nodes[i].Parent; p >= 0; p = _nodes[p].Parent)
                depth++;
            LaneWork.Spend(depth);
            _depth[i] = depth;
            _groups.Add(i);
        }
        _groups.Span().Sort((a, b) => _depth[a] != _depth[b] ? _depth[b].CompareTo(_depth[a]) : a.CompareTo(b));
    }

    /// <summary>The height a nested group's title takes above its members (<c>nestedTitleRoom</c>).</summary>
    private static double TitleRoom(in LaneNode group) => group.TitleSize is { Height: > 0 } size ? size.Height + 8 : 0;

    /// <summary>How far apart the nodes of two lanes lie at least: the lanes' own room and that of the groups in them.</summary>
    private double LaneReach() {
        double padding = 0, side = 0, above = 0, below = 0;
        foreach (int group in _groups) {
            ref readonly LaneNode node = ref _nodes[group];
            if (node.Parent < 0) {
                padding = Math.Max(padding, Math.Max(node.Padding, LeastPadding));
                continue;
            }
            double sides = 0, tops = 0, bottoms = 0;
            for (int g = group; _nodes[g].Parent >= 0; g = _nodes[g].Parent) {
                LaneRect? inset = _nodes[g].Inset;
                sides += inset is { } box ? Math.Max(box.Left, box.Right) : _nodes[g].Padding / 2;
                tops += (inset?.Top ?? 0) + TitleRoom(_nodes[g]);
                bottoms += inset?.Bottom ?? 0;
            }
            (side, above, below) = (Math.Max(side, sides), Math.Max(above, tops), Math.Max(below, bottoms));
        }
        return _sideways ? above + below : 2 * (padding + side);
    }

    /// <summary>Sorts the labels: those beside a row's nodes, as the edge stays on the rank or ends on a group, and those between ranks.</summary>
    private void NoteLabels(ReadOnlySpan<int> lanes) {
        _beside.Clear();
        _between.Clear();
        Span<int> order = lanes.Length <= 64 ? stackalloc int[lanes.Length] : new int[lanes.Length];
        lanes.CopyTo(order);
        for (int e = 0; e < _edgeCount; e++) {
            (int from, int to, int label) = _edges[e];
            if (label < 0)
                continue;
            _nodes[label].X = double.NaN;
            if (from == to)
                continue;
            if (_nodes[from].Group || _nodes[to].Group) {
                (int near, int other) = _nodes[from].Group ? (to, from) : (from, to);
                if (_nodes[near].Group)
                    continue;
                LaneWork.Spend(lanes.Length);
                int lane = _nodes[near].Lane;
                _beside.Add((label, e, _ranks[near], _column[lane], order.IndexOf(IsLane(other) ? other : _nodes[other].Lane) < order.IndexOf(lane)));
            }
            else if (_ranks[from] == _ranks[to]) {
                _beside.Add((label, e, _ranks[to], _column[to], _column[from] < _column[to]));
            }
            else {
                (int low, int high) = (Math.Min(_ranks[from], _ranks[to]), Math.Max(_ranks[from], _ranks[to]));
                _between.Add((low + ((high - low - 1) / 2), _column[to], e));
            }
        }
        _between.Span().Sort();
    }

    /// <summary>The room a node's loops need beside it, and which nodes have edges into lanes before and after theirs.</summary>
    private void NoteLoops() {
        if (_loopRoom.Length < _nodeCount)
            (_loopRoom, _before, _after) = (new double[_nodeCount], new bool[_nodeCount], new bool[_nodeCount]);
        _loopRoom.AsSpan(0, _nodeCount).Clear();
        _before.AsSpan(0, _nodeCount).Clear();
        _after.AsSpan(0, _nodeCount).Clear();
        foreach ((int from, int to, int label) in _edges.AsSpan(0, _edgeCount)) {
            if (from == to) {
                _loopRoom[from] = Math.Max(_loopRoom[from], LaneFinish.LoopReach(label < 0 ? null : _sideways ? _nodes[label].Height : _nodes[label].Width, 0).Reach + 10);
                continue;
            }
            int a = _column[from], b = _column[to];
            if (a == b || a == 0 || b == 0)
                continue;
            _before[from] |= b < a;
            _after[from] |= b > a;
            _before[to] |= a < b;
            _after[to] |= a > b;
        }
    }

    /// <summary>The room between a row's node and the next: its loops', and in a sideways drawing the titles of groups that begin there.</summary>
    private double GapAfter(int first, int count, int i) {
        int node = _byRow[first + i], next = _byRow[first + i + 1];
        double gap = Math.Max(_nodeGap, Math.Max(i > 0 || _before[node] ? _loopRoom[node] : 0, i + 1 < count - 1 || _after[next] ? _loopRoom[next] : 0));
        if (!_sideways)
            return gap;
        double titles = 0;
        for (int group = _nodes[next].Parent; group >= 0 && _nodes[group].Parent >= 0; group = _nodes[group].Parent) {
            bool holds = false;
            for (int other = _nodes[node].Parent; other >= 0 && !holds; other = _nodes[other].Parent)
                holds = other == group;
            LaneWork.Spend(1);
            if (!holds)
                titles += TitleRoom(_nodes[group]);
        }
        return gap + titles;
    }

    private double RowWidth(int first, int count) {
        double width = 0;
        for (int i = 0; i < count; i++) {
            width += _nodes[_byRow[first + i]].Width;
            if (i + 1 < count)
                width += GapAfter(first, count, i);
        }
        return width;
    }

    private void PlaceRow(int first, int count, double middle, double y) {
        double start = middle - (RowWidth(first, count) / 2);
        for (int i = 0; i < count; i++) {
            ref LaneNode node = ref _nodes[_byRow[first + i]];
            (node.X, node.Y) = (count == 1 ? middle : start + (node.Width / 2), y);
            start += node.Width + (i + 1 < count ? GapAfter(first, count, i) : 0);
        }
    }

    /// <summary><c>nestedTitleGaps</c>: the gap each nested group's title stands in, and how much that gap grows for those that stack there.</summary>
    private void RoomForTitles(double[] room, int rankCount) {
        const int None = int.MinValue;
        foreach (int group in _groups)
            (_titleGap[group], _titleRoom[group]) = (None, 0);
        for (int i = 0; i < _nodeCount; i++) {
            if (IsStep(i))
                Open(_nodes[i].Parent, _up ? _ranks[i] : _ranks[i] - 1);
        }

        foreach (int group in _groups) {
            if (_titleGap[group] != None)
                Open(_nodes[group].Parent, _titleGap[group]);
        }

        double[] most = _titles = new double[rankCount];
        foreach (int group in _groups) {
            if (_nodes[group].Parent < 0 || _titleGap[group] == None)
                continue;
            _titleRoom[group] += TitleRoom(_nodes[group]);
            int gap = _titleGap[group], parent = _nodes[group].Parent;
            if (_titleGap[parent] == gap)
                _titleRoom[parent] = Math.Max(_titleRoom[parent], _titleRoom[group]);
            if (gap >= 0 && gap + 1 < rankCount)
                most[gap] = Math.Max(most[gap], _titleRoom[group]);
        }
        for (int r = 0; r < rankCount; r++)
            room[r] += most[r];

        void Open(int group, int gap) {
            if (group >= 0 && (_titleGap[group] == None || (_up ? gap > _titleGap[group] : gap < _titleGap[group])))
                _titleGap[group] = gap;
        }
    }

    private void PlaceLabels(double[] gapMiddle) {
        _ends.Clear();
        foreach ((int label, _, int rank, int column, bool before) in _beside) {
            (int first, int count) = _rows[(rank, column)];
            int sign = before ? -1 : 1;
            if (!_ends.TryGetValue((rank, column, before), out double end)) {
                end = double.PositiveInfinity * -sign;
                for (int i = first; i < first + count; i++) {
                    ref readonly LaneNode node = ref _nodes[_byRow[i]];
                    end = before ? Math.Min(end, node.X - (node.Width / 2)) : Math.Max(end, node.X + (node.Width / 2));
                }
            }
            double width = _nodes[label].Width, at = end + (sign * (_nodeGap + (width / 2)));
            (_nodes[label].X, _nodes[label].Y) = (at, _nodes[_byRow[first]].Y);
            _ends[(rank, column, before)] = at + (sign * (width / 2));
        }
        // Those in one gap and lane stand beside each other, as near their edges as they can.
        for (int i = 0, next; i < _between.Count; i = next) {
            (int gap, int column, _) = _between[i];
            _wanted.Clear();
            _targets.Clear();
            for (next = i; next < _between.Count && _between[next].Gap == gap && _between[next].Column == column; next++) {
                (int from, int to, _) = _edges[_between[next].Edge];
                double at = _column[from] != _column[to] ? _nodes[to].X : (_nodes[from].X + _nodes[to].X) / 2;
                _wanted.Add((at, next - i));
                _targets.Add(at);
            }
            _wanted.Span().Sort();
            CollectionsMarshal.SetCount(_placed, _wanted.Count);
            double right = double.NegativeInfinity;
            foreach ((double at, int index) in _wanted) {
                double width = _nodes[_edges[_between[i + index].Edge].Label].Width;
                _placed[index] = Math.Max(at, right + _nodeGap + (width / 2));
                right = _placed[index] + (width / 2);
            }
            double shift = Mean(_targets) - Mean(_placed);
            for (int k = i; k < next; k++) {
                int label = _edges[_between[k].Edge].Label;
                (_nodes[label].X, _nodes[label].Y) = (_placed[k - i] + shift, gapMiddle[gap] + OffTitles(label, gap));
            }
        }
        // Between two groups: at the one the edge goes to, which stands nowhere yet.
        foreach ((int from, int to, int label) in _edges.AsSpan(0, _edgeCount)) {
            if (label >= 0 && from != to && _nodes[from].Group && _nodes[to].Group)
                (_nodes[label].X, _nodes[label].Y) = (0, 0);
        }

        static double Mean(List<double> values) {
            double sum = 0;
            foreach (double value in values)
                sum += value;
            return sum / values.Count;
        }
    }

    /// <summary><c>labelOffTitles</c>: a label in a gap with titles stands above or below them, on its own group's side.</summary>
    private double OffTitles(int label, int gap) {
        if (_sideways)
            return 0;
        double room = _titles[gap];
        if (room == 0)
            return 0;
        bool inside = false;
        for (int group = _nodes[label].Parent; group >= 0 && _nodes[group].Parent >= 0 && !inside; group = _nodes[group].Parent)
            inside = _titleGap[group] == gap;
        return (inside == _up ? -room : room) / 2;
    }

    /// <summary>The height of the titles in the gap after each rank.</summary>
    private double[] _titles = [];

    /// <summary>Whether ranks move apart where the frames of nested groups would else cover each other or a node.</summary>
    internal bool KeepApart;
    /// <summary>Whether the lanes lie so far apart that each holds the frames in it, and go by their boxes, not by their labels.</summary>
    internal bool Spread;
    /// <summary>Whether ranks lie so far apart that a loop at a box that a group begins or ends with has room before the next group.</summary>
    internal bool RoomForLoops;
    /// <summary>What stays clear between two frames.</summary>
    private const double Clear = 8;

    /// <summary>The most a sideways drawing is stretched by, where it has to fit a width.</summary>
    internal double MostStretch = double.PositiveInfinity;

    /// <summary>
    /// Makes the gap between two ranks wide enough, in each lane, for the frames that end in it and those that begin in it, one
    /// inside the other, and for the label of a link across it from or to such a group. Not Mermaid's: there two groups one after
    /// the other cover each other when enough frames meet, and the label covers a box.
    /// </summary>
    private void RoomForFrames(double[] heights, double[] room, int rankCount, double rankGap, double stretch) {
        int[] first = new int[_nodeCount];
        int[] last = new int[_nodeCount];
        first.AsSpan().Fill(int.MaxValue);
        last.AsSpan().Fill(-1);
        for (int i = 0; i < _nodeCount; i++) {
            if (!IsStep(i))
                continue;
            for (int group = _nodes[i].Parent; group >= 0 && _nodes[group].Parent >= 0; group = _nodes[group].Parent) {
                (first[group], last[group]) = (Math.Min(first[group], _ranks[i]), Math.Max(last[group], _ranks[i]));
                LaneWork.Spend(1);
            }
        }
        // The longest label, along the flow, of the links from what ends before a gap to what begins after it, with a group at an end.
        Dictionary<(int, int), double>? labels = null;
        for (int e = 0; e < _edgeCount; e++) {
            (int from, int to, int label) = _edges[e];
            if (label < 0 || !(IsNested(from) || IsNested(to)) || _nodes[from].Lane != _nodes[to].Lane)
                continue;
            if (First(from) > Last(to))
                (from, to) = (to, from);
            if (Last(from) is >= 0 and var end && First(to) == end + 1) {
                (int, int) gap = (end, _column[_nodes[from].Lane]);
                (labels ??= [])[gap] = Math.Max(labels.GetValueOrDefault(gap), _sideways ? _nodes[label].Width : _nodes[label].Height);
            }
        }
        foreach (((int rank, int column), (int start, int count)) in _rows) {
            if (rank + 1 >= rankCount || !_rows.TryGetValue((rank + 1, column), out (int Start, int Count) after))
                continue;
            (double ends, double size) = Reach(start, count, rank, false);
            (double begins, double next) = Reach(after.Start, after.Count, rank + 1, true);
            if (ends + begins == 0)
                continue;
            double pitch = ((heights[rank] + heights[rank + 1]) / 2) + rankGap + room[rank], clear = labels?.TryGetValue((rank, column), out double label) == true ? label + (2 * Clear) : Clear, needs = (ends + begins + clear + ((size + next) / 2)) / stretch;
            room[rank] += Math.Max(0, needs - pitch);
        }

        bool IsNested(int node) {
            return _nodes[node].Group && _nodes[node].Parent >= 0;
        }

        int First(int node) {
            return _nodes[node].Group ? first[node] : _ranks[node];
        }

        int Last(int node) {
            return _nodes[node].Group ? last[node] : _ranks[node];
        }

        // How far the frames that begin or end with a row reach into the gap, and how long its nodes are there.
        (double Reach, double Size) Reach(int start, int count, int rank, bool begins) {
            double most = 0, size = 0;
            for (int i = start; i < start + count; i++) {
                int node = _byRow[i];
                size = Math.Max(size, _sideways ? _nodes[node].Width : _nodes[node].Height);
                double reach = RoomForLoops && _nodes[node].Parent is >= 0 and int own && _nodes[own].Parent >= 0 && (begins ? first : last)[own] == rank ? _loopRoom[node] : 0;
                for (int group = _nodes[node].Parent; group >= 0 && _nodes[group].Parent >= 0 && (begins ? first : last)[group] == rank; group = _nodes[group].Parent) {
                    LaneRect inset = _nodes[group].Inset ?? default;
                    bool titled = !_sideways && begins != _up;
                    reach += _sideways ? Math.Max(inset.Left, inset.Right) : titled ? inset.Top + TitleRoom(_nodes[group]) : inset.Bottom;
                    LaneWork.Spend(1);
                }
                most = Math.Max(most, reach);
            }
            return (most, size);
        }
    }

    /// <summary>How far from a lane's middle its boxes and the frames round them reach to either side, at the most.</summary>
    private (double[] Before, double[] After) FrameReaches() {
        (double[] before, double[] after) = (new double[_columns + 1], new double[_columns + 1]);
        foreach (((_, int column), (int first, int count)) in _rows) {
            double half = RowWidth(first, count) / 2;
            for (int i = first; i < first + count; i++) {
                ref readonly LaneNode node = ref _nodes[_byRow[i]];
                // A row is as wide as its boxes even sideways, where they lie across by their height.
                double low = _sideways ? half + Math.Max(0, (node.Height - node.Width) / 2) : half, high = low;
                for (int group = node.Parent; group >= 0 && _nodes[group].Parent >= 0; group = _nodes[group].Parent) {
                    LaneWork.Spend(1);
                    LaneRect inset = _nodes[group].Inset ?? default;
                    low += _sideways ? inset.Top + TitleRoom(_nodes[group]) : inset.Left;
                    high += _sideways ? inset.Bottom : inset.Right;
                }
                (before[column], after[column]) = (Math.Max(before[column], low), Math.Max(after[column], high));
            }
        }
        return (before, after);
    }

    /// <summary><c>writeBackToLayoutData</c>: every group goes round what is in it, with its padding and title.</summary>
    private void SizeGroups() {
        NoteBounds(labelsAcross: false);
        foreach (int group in _groups) {
            ref LaneNode node = ref _nodes[group];
            LaneRect box = _bounds[group];
            if (double.IsInfinity(box.Left)) {
                (node.X, node.Y, node.Width, node.Height) = (0, 0, 0, 0);
            }
            else if (node.Parent >= 0) {
                Enclose(ref node, box, _up);
            }
            else {
                (node.X, node.Y) = ((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2);
                node.Width = Math.Max(0, box.Right - box.Left) + (2 * Math.Max(node.Padding, LeastPadding));
                node.Height = Math.Max(0, box.Bottom - box.Top) + node.Padding;
            }
            if (node.Parent >= 0)
                Add(node.Parent, node.Rect, node.X, node.Y, false);
        }
    }

    private LaneRect[] _bounds = [];

    /// <summary>Begins each group's bounds with the nodes and labels directly in it; groups in it are added as they are sized.</summary>
    private void NoteBounds(bool labelsAcross) {
        if (_bounds.Length < _nodeCount)
            _bounds = new LaneRect[_nodeCount];
        _bounds.AsSpan(0, _nodeCount).Fill(new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity));
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && _nodes[i].Parent >= 0 && !double.IsNaN(_nodes[i].X))
                Add(_nodes[i].Parent, _nodes[i].Rect, _nodes[i].X, _nodes[i].Y, _nodes[i].Label && !labelsAcross);
        }
    }

    private void Add(int group, in LaneRect box, double x, double y, bool heightOnly) {
        ref LaneRect all = ref _bounds[group];
        all = new(heightOnly ? all.Left : Math.Min(all.Left, box.Left), Math.Min(all.Top, box.Top),
            heightOnly ? all.Right : Math.Max(all.Right, box.Right), Math.Max(all.Bottom, box.Bottom));
    }

    /// <summary><c>applyNestedGroupBounds</c>: a nested group's box round its members' bounds.</summary>
    private static void Enclose(ref LaneNode group, in LaneRect inner, bool titleBelow) {
        LaneRect inset = group.Inset ?? new(group.Padding / 2, group.Padding / 2, group.Padding / 2, group.Padding / 2);
        double room = TitleRoom(group), left = inner.Left - inset.Left, right = inner.Right + inset.Right;
        double top = inner.Top - inset.Top - (titleBelow ? 0 : room), bottom = inner.Bottom + inset.Bottom + (titleBelow ? room : 0);
        (group.X, group.Y, group.Width, group.Height) = ((left + right) / 2, (top + bottom) / 2, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    /// <summary><c>sizeTopLevelLanes</c>: lanes share their height and, as far as their contents let them, meet and stay centred.</summary>
    private void SizeLanes() {
        double top = double.PositiveInfinity, bottom = double.NegativeInfinity, padding = 0, band = TitleBand;
        foreach (int group in _groups) {
            if (_nodes[group].Parent >= 0)
                continue;
            padding = Math.Max(padding, _nodes[group].Padding);
            band = Math.Max(band, BandHeight(_nodes[group]));
            if (double.IsInfinity(_bounds[group].Left))
                continue;
            (top, bottom) = (Math.Min(top, _bounds[group].Top), Math.Max(bottom, _bounds[group].Bottom));
        }
        if (double.IsInfinity(top))
            return;
        _lanes.Clear();
        foreach (int group in _groups) {
            if (_nodes[group].Parent < 0 && !double.IsInfinity(_bounds[group].Left))
                _lanes.Add((_nodes[group].X, _lanes.Count, group));
        }

        _lanes.Span().Sort();
        double margin = Math.Max(padding, Math.Max(LeastHeader, band + LeastHeader - TitleBand));
        double height = Math.Max(0, bottom - top) + (2 * margin), middle = (top + bottom) / 2;
        foreach (int group in _groups) {
            if (_nodes[group].Parent < 0)
                (_nodes[group].Y, _nodes[group].Height) = (middle, height);
        }
        // Each border lies as far from one lane's middle as from the next's: only the first lane's breadth is free.
        double low = 0, high = double.PositiveInfinity, offset = 0;
        for (int i = 0; i < _lanes.Count; i++) {
            if (i > 0)
                offset = (2 * (Middle(i) - Middle(i - 1))) - offset;
            _lanes[i] = _lanes[i] with { At = offset };
            if (i % 2 == 0)
                low = Math.Max(low, Least(i) - offset);
            else
                high = Math.Min(high, offset - Least(i));
        }
        double free = low <= high ? (low + high) / 2 : low;
        for (int i = 0; i < _lanes.Count; i++) {
            ref LaneNode lane = ref _nodes[_lanes[i].Node];
            lane.Width = _lanes.Count == 1 ? Least(i) : Math.Max(Least(i), _lanes[i].At + (i % 2 == 0 ? free : -free));
            double head = lane.Y - (lane.Height / 2), body = Math.Min(top, lane.Y + (lane.Height / 2));
            double end = head + Math.Min(BandHeight(lane), Math.Max(0, body - head));
            lane.Title = lane.Width <= 0 || end <= head ? null : new(lane.X - (lane.Width / 2), head, lane.X + (lane.Width / 2), end);
        }

        double Middle(int i) {
            return (_bounds[_lanes[i].Node].Left + _bounds[_lanes[i].Node].Right) / 2;
        }

        double Least(int i) {
            return Math.Max(0, _bounds[_lanes[i].Node].Right - _bounds[_lanes[i].Node].Left) + (2 * Math.Max(_nodes[_lanes[i].Node].Padding, LeastPadding));
        }
    }

    private readonly List<(double At, int Order, int Node)> _lanes = [];

    /// <summary>
    /// Where a label reaches out of one sideways lane's contents into the next's, the lanes' borders go by their boxes alone. In
    /// Mermaid the border lies half way all the same, so that a lane's boxes stand outside it.
    /// </summary>
    private void LeaveOutLabels() {
        bool overlap = false;
        for (int i = 1; i < _lanes.Count; i++)
            overlap |= _bounds[_lanes[i - 1].Node].Bottom > _bounds[_lanes[i].Node].Top;
        if (!overlap)
            return;
        var spans = new (double Top, double Bottom)[_nodeCount];
        spans.AsSpan().Fill((double.PositiveInfinity, double.NegativeInfinity));
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Label || _nodes[i].Parent < 0 || double.IsNaN(_nodes[i].X) || (_nodes[i].Group && !_nodes[i].HasSize))
                continue;
            ref (double Top, double Bottom) span = ref spans[_nodes[i].Lane];
            LaneRect box = _nodes[i].Rect;
            span = (Math.Min(span.Top, box.Top), Math.Max(span.Bottom, box.Bottom));
        }
        foreach (ref (double At, int Order, int Node) lane in _lanes.Span()) {
            if (spans[lane.Node] is { Top: < double.PositiveInfinity } span) {
                _bounds[lane.Node] = _bounds[lane.Node] with { Top = span.Top, Bottom = span.Bottom };
                lane.At = (span.Top + span.Bottom) / 2;
            }
        }

        _lanes.Span().Sort();
    }

    private static double BandHeight(in LaneNode lane) => Math.Max(TitleBand, lane.TitleSize?.Height ?? 0);

    /// <summary><c>leftTitleBandWidth</c>: the breadth of the band at the start of sideways lanes.</summary>
    private double SideBand() {
        double band = LeastHeader;
        for (int i = 0; i < _nodeCount; i++) {
            if (IsLane(i) && _nodes[i].TitleSize is not null)
                band = Math.Max(band, BandHeight(_nodes[i]) + 15);
        }

        return band;
    }

    /// <summary>
    /// Turns what <see cref="Place"/> placed and its routes the way the drawing runs: <c>applyLrDirectionTransform</c>, with
    /// <paramref name="back"/> for one that runs to the left, or <c>applyBtDirectionTransform</c>.
    /// </summary>
    internal void Turn(List<LanePoint>[] routes, bool back) {
        double lowX = double.PositiveInfinity, lowY = double.PositiveInfinity;
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && !double.IsNaN(_nodes[i].X))
                (lowX, lowY) = (Math.Min(lowX, _nodes[i].X), Math.Min(lowY, _nodes[i].Y));
        }

        if (double.IsInfinity(lowX) || (!_sideways && !_up))
            return;
        if (!_sideways) {
            Mirror(routes, false);
            EncloseGroups();
            for (int i = 0; i < _nodeCount; i++) {
                if (_nodes[i].Title is { } title && _nodes[i].Rect.Top is var top)
                    _nodes[i].Title = title with { Top = top, Bottom = top + (title.Bottom - title.Top) };
            }

            return;
        }
        double band = SideBand(), stretch = Math.Min(MostStretch, Stretch(_nodes, _nodeCount));
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && !double.IsNaN(_nodes[i].X))
                (_nodes[i].X, _nodes[i].Y) = (((_nodes[i].Y - lowY) * stretch) + band, _nodes[i].X - lowX);
        }

        for (int e = 0; e < _edgeCount; e++) {
            foreach (ref LanePoint point in routes[e].Span())
                point = new(((point.Y - lowY) * stretch) + band, point.X - lowX);
        }

        if (back)
            Mirror(routes, true);
        EncloseGroups();
        PlaceSidewaysLanes(band);
    }

    /// <summary><c>mirrorAxis</c>: turns everything round between the first and the last node's middle.</summary>
    private void Mirror(List<LanePoint>[] routes, bool x) {
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Group || double.IsNaN(_nodes[i].X))
                continue;
            double at = x ? _nodes[i].X : _nodes[i].Y;
            (low, high) = (Math.Min(low, at), Math.Max(high, at));
        }
        for (int i = 0; i < _nodeCount; i++) {
            ref LaneNode node = ref _nodes[i];
            if (x)
                node.X = low + high - node.X;
            else
                node.Y = low + high - node.Y;
            if (node.Title is { } title) {
                node.Title = x ? title with { Left = low + high - title.Right, Right = low + high - title.Left }
                    : title with { Top = low + high - title.Bottom, Bottom = low + high - title.Top };
            }
        }
        for (int e = 0; e < _edgeCount; e++) {
            foreach (ref LanePoint point in routes[e].Span())
                point = x ? point with { X = low + high - point.X } : point with { Y = low + high - point.Y };
        }
    }

    /// <summary><c>recomputeNestedGroupBounds</c>.</summary>
    private void EncloseGroups() {
        NoteBounds(labelsAcross: true);
        foreach (int group in _groups) {
            if (_nodes[group].Parent < 0)
                continue;
            if (!double.IsInfinity(_bounds[group].Left))
                Enclose(ref _nodes[group], _bounds[group], false);
            Add(_nodes[group].Parent, _nodes[group].Rect, _nodes[group].X, _nodes[group].Y, false);
        }
    }

    /// <summary>The lanes of a sideways drawing, once its contents are turned: one below the other, meeting half way between their contents.</summary>
    private void PlaceSidewaysLanes(double band) {
        double padding = 0, left = double.PositiveInfinity, right = double.NegativeInfinity;
        // A lane holds what is in its groups too, whose boxes hold their members.
        _lanes.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (!IsLane(i))
                continue;
            padding = Math.Max(padding, _nodes[i].Padding);
            LaneRect box = _bounds[i];
            if (double.IsInfinity(box.Left))
                continue;
            (left, right) = (Math.Min(left, box.Left), Math.Max(right, box.Right));
            _lanes.Add(((box.Top + box.Bottom) / 2, _lanes.Count, i));
        }
        if (_lanes.Count == 0)
            return;
        _lanes.Span().Sort();
        if (Spread)
            LeaveOutLabels();
        double breadth = Math.Max(0, right - left) + (2 * Math.Max(padding, 10)), width = band + breadth, start = ((left + right) / 2) - (breadth / 2) - band;
        double margin = Math.Max(padding, band);
        for (int i = 0; i < _lanes.Count; i++) {
            LaneRect own = _bounds[_lanes[i].Node];
            double top = i > 0 ? (_bounds[_lanes[i - 1].Node].Bottom + own.Top) / 2 : own.Top - margin;
            double bottom = i + 1 < _lanes.Count ? (own.Bottom + _bounds[_lanes[i + 1].Node].Top) / 2 : own.Bottom + margin;
            ref LaneNode lane = ref _nodes[_lanes[i].Node];
            (lane.X, lane.Y, lane.Width, lane.Height) = (start + (width / 2), (top + bottom) / 2, width, Math.Max(0, bottom - top));
            lane.Title = new(start, top, start + band, bottom);
        }
    }
}
