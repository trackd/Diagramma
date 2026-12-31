namespace Diagramma.Layout.Pixels.Swimlanes;

// Where the titles of nested groups go (Mermaid 13's core/src/layout/swimlane/nestedTitles.ts).
internal sealed partial class LaneFinish {
    /// <summary>The room between a title and a line beside it, one along it, and the group's far border.</summary>
    private const double BesideLine = 10, AlongLine = 4, FarInset = 8;
    /// <summary>How far past a box or line a cut through the drawing is made.</summary>
    private const double PastEdge = 0.01;

    private readonly record struct TitleLeg(double Left, double Top, double Right, double Bottom, bool Level, int From, int To);

    private readonly List<TitleLeg> _legs = [];
    private bool _hasLegs;
    /// <summary>What a title must stand clear of along its row, by where it begins; and the reaches a cut must not go through.</summary>
    private readonly List<(double Low, double High)> _taken = [], _reaches = [];
    private readonly List<(int Depth, int Node)> _groups = [];
    private readonly List<int> _chain = [];
    private readonly List<(int Group, double To)> _grown = [], _bestGrown = [];

    /// <summary>
    /// <c>placeNestedTitles</c>: a nested group's title goes in its top row where no line and no box is. Where none is free, the
    /// drawing opens above the lines along the row, or the group grows beside those through it.
    /// </summary>
    private void PlaceTitles() {
        _groups.Clear();
        _hasLegs = false;
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group || _nodes[i].Parent < 0 || !(_nodes[i].TitleSize?.Width > 0) || !_nodes[i].HasSize)
                continue;
            NoteChain(i);
            _groups.Add((_chain.Count, i));
        }
        _groups.Span().Sort(static (a, b) => a.Depth != b.Depth ? a.Depth.CompareTo(b.Depth) : a.Node.CompareTo(b.Node));
        foreach ((_, int group) in _groups)
            PlaceTitle(group);
    }

    /// <summary>The nested groups from one outwards.</summary>
    private void NoteChain(int group) {
        _chain.Clear();
        for (int g = group; _nodes[g].Parent >= 0; g = _nodes[g].Parent)
            _chain.Add(g);
    }

    /// <summary>The height a nested group keeps free above its members (<c>nestedTitleBand</c>).</summary>
    private static double TitleBand(in LaneNode group) => (group.Inset?.Top ?? 0) + (group.TitleSize is { Height: > 0 } size ? size.Height + 8 : 0);

    private void PlaceTitle(int group) {
        (double width, double height) = _nodes[group].TitleSize!.Value;
        double left = Room().Low, top = Reach(_nodes[group], false).Low + ((TitleBand(_nodes[group]) - height) * (1 / 3.0));
        double? at = Look(out double along);
        if (at is null && !double.IsNegativeInfinity(along)) {
            top += OpenAbove(group, top, along);
            at = Look(out along);
        }
        if (at is null) {
            OpenBeside(group, Room(), width, top - AlongLine, top + height + AlongLine);
            at = Look(out along);
        }
        left = at ?? Room().Low;
        _nodes[group].Title = new(left, top, left + width, top + height);

        (double Low, double High) Room() {
            (double low, double high) = Reach(_nodes[group], true);
            return (low + (_nodes[group].Inset?.Left ?? 0), high - FarInset);
        }

        // The first free place in the row, and the lowest line along it.
        double? Look(out double along) {
            along = NoteTaken(group, top - AlongLine, top + height + AlongLine);
            (double x, double end) = Room();
            foreach ((double low, double high) in _taken) {
                if (low >= x + width)
                    break;
                x = Math.Max(x, high);
            }
            return x + width <= end ? x : null;
        }
    }

    private void NoteLegs() {
        if (_hasLegs)
            return;
        _hasLegs = true;
        _legs.Clear();
        for (int e = 0; e < _edgeCount; e++) {
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            for (int i = 1; i < route.Length; i++) {
                LaneRect leg = Leg(route[i - 1], route[i]);
                _legs.Add(new(leg.Left, leg.Top, leg.Right, leg.Bottom, leg.Bottom - leg.Top < On && leg.Right - leg.Left >= On, _edges[e].From, _edges[e].To));
            }
        }
        LaneWork.Spend(_legs.Count);
    }

    /// <summary>Notes the lines and boxes in a row of a group; returns how low the lines along it lie, or minus infinity.</summary>
    private double NoteTaken(int group, double top, double bottom) {
        NoteLegs();
        LaneWork.Spend(_legs.Count + _nodeCount);
        (double left, double right) = Reach(_nodes[group], true);
        double along = double.NegativeInfinity;
        _taken.Clear();
        foreach (ref readonly TitleLeg leg in _legs.Span()) {
            (double low, double high) = (leg.Left - BesideLine, leg.Right + BesideLine);
            if (leg.Top >= bottom || leg.Bottom <= top || low >= right || left >= high)
                continue;
            _taken.Add((low, high));
            if (leg.Level)
                along = Math.Max(along, leg.Bottom);
        }
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Group || !_nodes[i].HasSize)
                continue;
            LaneRect box = _nodes[i].Rect;
            if (box.Top < bottom && top < box.Bottom && box.Left < right && left < box.Right)
                _taken.Add((box.Left, box.Right));
        }
        _taken.Span().Sort(static (a, b) => a.Low.CompareTo(b.Low));
        return along;
    }

    /// <summary>
    /// <c>cut</c>: opens the drawing by <paramref name="by"/> at a line. What lies beyond moves; what the line goes through grows,
    /// with a lane's title but not a group's.
    /// </summary>
    private void Cut(bool x, double at, double by) {
        for (int i = 0; i < _nodeCount; i++) {
            ref LaneNode node = ref _nodes[i];
            (double low, double high) = Reach(node, x);
            // A label is no box: it goes with its middle.
            if (high <= at || (node.Label && (low + high) / 2 < at))
                continue;
            double grow = low < at && !node.Label ? by : 0, size = high - low + grow, middle = ((low + high + grow) / 2) + by - grow;
            if (x)
                (node.X, node.Width) = (middle, size);
            else
                (node.Y, node.Height) = (middle, size);
            if (node.Title is not { } title)
                continue;
            (double from, double to) = x ? (title.Left, title.Right) : (title.Top, title.Bottom);
            bool splits = from < at, lane = IsLane(i);
            if (to <= at || (splits && !lane && x))
                continue;
            (from, to) = (from + (splits && lane ? 0 : by), to + by);
            node.Title = x ? title with { Left = from, Right = to } : title with { Top = from, Bottom = to };
        }
        for (int e = 0; e < _edgeCount; e++) {
            foreach (ref LanePoint point in _routes[e].Span()) {
                if (At(point, x) >= at)
                    point = Moved(point, x, by);
            }
        }

        Note(1);
        _hasLegs = false;
    }

    /// <summary>The first line from a place on, or back from it, that goes through no box.</summary>
    private double FreeLine(bool x, double from, bool back) {
        _reaches.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && _nodes[i].HasSize)
                _reaches.Add(Reach(_nodes[i], x));
        }

        LaneWork.Spend(_reaches.Count);
        if (back)
            _reaches.Span().Sort(static (a, b) => b.High.CompareTo(a.High));
        else
            _reaches.Span().Sort(static (a, b) => a.Low.CompareTo(b.Low));
        double line = from;
        foreach ((double low, double high) in _reaches) {
            if (back ? high <= line : low >= line)
                break;
            if (back ? low < line : high > line)
                line = back ? low - PastEdge : high + PastEdge;
        }
        return line;
    }

    /// <summary>Opens the drawing under the lines along a title's row, where that is above the group's members; by how much.</summary>
    private double OpenAbove(int group, double top, double along) {
        double at = FreeLine(false, along + PastEdge, false);
        if (at > Reach(_nodes[group], false).Low + TitleBand(_nodes[group]))
            return 0;
        double by = at + AlongLine - top;
        Cut(false, at, by);
        return by;
    }

    /// <summary>Makes a group wider on the side where that takes less, for a title past the lines through its row.</summary>
    private void OpenBeside(int group, (double Low, double High) room, double width, double top, double bottom) {
        double last = room.Low, first = double.PositiveInfinity;
        foreach ((double low, double high) in _taken)
            (first, last) = (Math.Min(first, low), Math.Max(last, high));
        bool blocked = room.Low + width > first;
        double farNeed = (blocked ? last : room.Low) + width - room.High;
        double nearNeed = _taken.Count == 0 || blocked ? room.Low + width - Math.Min(first, room.High) : 0;
        (double At, double By)? far = RoomBeside(group, farNeed, true, top, bottom);
        _bestGrown.Clear();
        _bestGrown.AddRange(_grown.Span());
        (double At, double By)? near = RoomBeside(group, nearNeed, false, top, bottom), side = far;
        bool atFar = !(near is { } n && !(far is { } f && f.By <= n.By));
        if (!atFar) {
            side = near;
            _bestGrown.Clear();
            _bestGrown.AddRange(_grown.Span());
        }
        if (side is not { } chosen)
            return;
        if (chosen.By > 0)
            Cut(true, chosen.At, chosen.By);
        foreach ((int grown, double to) in _bestGrown) {
            (double low, double high) = Reach(_nodes[grown], true);
            double border = atFar ? high : low, next = atFar ? to : to + chosen.By;
            (low, high) = atFar ? (low, next) : (next, high);
            (_nodes[grown].X, _nodes[grown].Width) = ((low + high) / 2, high - low);
            FollowBorder(grown, true, border, next);
            _hasLegs = false;
        }
    }

    private double Border(int node, bool far) {
        (double low, double high) = Reach(_nodes[node], true);
        return far ? high : low;
    }

    /// <summary>
    /// Where to open the drawing for a group to grow on one side and by how much, or null; into <see cref="_grown"/> the groups
    /// whose borders move into free room instead, and where to.
    /// </summary>
    private (double At, double By)? RoomBeside(int group, double need, bool far, double top, double bottom) {
        _grown.Clear();
        if (need <= 0)
            return null;
        int sign = far ? 1 : -1;
        double border = Border(group, far), start = border - (sign * PastEdge), at = FreeLine(true, start, !far);
        if (at == start)
            return (at, need);
        if (_nodes[group].Lane is >= 0 and int lane && _nodes[lane].HasSize && sign * (Border(lane, far) - at) <= 0)
            return null;
        NoteChain(group);
        double to = Border(group, far) + (sign * need);
        foreach (int outward in _chain) {
            double own = Border(outward, far);
            if (_grown.Count > 0)
                to += sign * ((far ? _nodes[outward].Inset?.Right : _nodes[outward].Inset?.Left) ?? 0);
            if (sign * (own - at) > 0 || sign * (own - to) >= 0)
                break;
            _grown.Add((outward, to));
        }
        if (_grown.Count == 0)
            return null;
        (int outer, double outerTo) = _grown[^1];
        double low = Math.Min(at, start), high = Math.Max(at, start);
        (double rowTop, double rowBottom) = Reach(_nodes[outer], false);
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].HasSize || IsLane(i) || sign * (Border(i, far) - border) <= 0)
                continue;
            LaneRect box = _nodes[i].Rect;
            if (box.Left < high && low < box.Right && box.Top < rowBottom && rowTop < box.Bottom && !_chain.Contains(i))
                return null;
        }
        NoteLegs();
        LaneWork.Spend(_nodeCount + _legs.Count);
        foreach (ref readonly TitleLeg leg in _legs.Span()) {
            if (leg.Left >= high || low >= leg.Right || leg.Top >= rowBottom || rowTop >= leg.Bottom)
                continue;
            if (!leg.Level || (!IsIn(outer, leg.From) && !IsIn(outer, leg.To)) || (leg.Top < bottom && top < leg.Bottom && !Grows(leg.From) && !Grows(leg.To)))
                return null;
        }
        return (at, Math.Max(0, (sign * (outerTo - at)) + FarInset));

        bool Grows(int node) {
            foreach ((int grown, _) in _grown) {
                if (grown == node)
                    return true;
            }

            return false;
        }

        bool IsIn(int root, int node) {
            for (int i = node; i >= 0; i = _nodes[i].Parent) {
                if (i == root)
                    return true;
            }

            return false;
        }
    }
}
