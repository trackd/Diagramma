using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// A step of our own: Mermaid 13 makes the lanes reach round the routes, but lets a line run along the border of a group, or between two lanes.
internal sealed partial class LaneFinish {
    /// <summary>How near to a frame, inside or out, a line reads as part of it.</summary>
    private const double AlongFrame = 4;

    /// <summary>
    /// Parts each line from a frame it runs along. One between two nodes of the group stays in it: the group reaches round it, into free
    /// room or by moving on what lies beyond. Any other passes outside, by itself where it has a place there, or with what lies beyond.
    /// Nothing moves where a box would have to be cut for it.
    /// </summary>
    private void PartFromFrames() {
        _frames.Clear();
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Group && _nodes[i].HasSize)
                _frames.Add(i);
        }

        for (int e = 0; e < _edgeCount; e++) {
            (int from, int to) = (_edges[e].From, _edges[e].To);
            if (from == to)
                continue;
            if (!LaneWork.Affords((long)_routes[e].Count * _frames.Count))
                return;
            LaneWork.Spend((long)_routes[e].Count * _frames.Count);
            for (int i = 0; i < _routes[e].Count - 1; i++) {
                bool level = IsLevel(_routes[e][i], _routes[e][i + 1]);
                if (!level && !IsUpright(_routes[e][i], _routes[e][i + 1]))
                    continue;
                foreach (int group in _frames) {
                    if (group != from && group != to)
                        PartFromFrame(e, i, level, group);
                }
            }
        }
    }

    private readonly List<int> _frames = [];

    private void PartFromFrame(int edge, int index, bool level, int group) {
        LaneRun run = new(index, _routes[edge][index], _routes[edge][index + 1], level);
        // The frame's reach across the line, and along it.
        (double low, double high) = Reach(_nodes[group], !level);
        bool far = Math.Abs(run.At - high) < AlongFrame;
        if (!far && Math.Abs(run.At - low) >= AlongFrame)
            return;
        (double first, double last) = Reach(_nodes[group], level);
        if (Overlap(run.Low, run.High, first, last) <= ShortTrack)
            return;
        bool inside = IsWithin(_edges[edge].From, group) && IsWithin(_edges[edge].To, group);
        double border = far ? high : low;
        if (IsLane(group)) {
            // The outer borders reach round every line later on (FitToRoutes). Of two lanes that touch, the line's own one deals with it, or the first.
            if (level != _sideways || !HasLaneAt(border, group) || (!inside && (!far || LaneOf(_edges[edge].From) == LaneOf(_edges[edge].To))))
                return;
        }
        double by = Margin - (far == inside ? border - run.At : run.At - border), place = far == inside ? border - Margin : border + Margin;
        if (inside && !IsLane(group)) {
            double edgeAt = far ? run.At + Margin : run.At - Margin;
            if (HasRoom(group, !level, edgeAt, Math.Min(edgeAt, border), Math.Max(edgeAt, border), first, last)) {
                SetReach(ref _nodes[group], !level, far ? low : edgeAt, far ? edgeAt : high);
                FollowBorder(group, !level, border, edgeAt);
                return;
            }
        }
        else if (!inside && MoveRun(edge, run, place)) {
            return;
        }
        // The line stays and the border moves on, or the other way round.
        bool stays = far == inside;
        double at = stays ? run.At + PastEdge : run.At - PastEdge;
        if (Splits(at, !level)) {
            if (inside)
                MoveRun(edge, run, place);
            return;
        }
        Cut(!level, at, by);
        // Every frame with that border goes with it, or stays with it.
        double moved = stays ? border + by : border;
        foreach (int frame in _frames) {
            (double from, double to) = Reach(_nodes[frame], !level);
            if (IsBorder(from))
                Set(frame, from, moved, to);
            else if (IsBorder(to))
                Set(frame, to, from, moved);
        }

        // Where the border was, or was moved to.
        bool IsBorder(double value) {
            return Math.Abs(value - border) < 0.5 || Math.Abs(value - border - by) < 0.5;
        }

        void Set(int frame, double was, double from, double to) {
            if (was == moved)
                return;
            SetReach(ref _nodes[frame], !level, from, to);
            FollowBorder(frame, !level, was, moved);
        }
    }

    private int LaneOf(int node) {
        while (_nodes[node].Parent >= 0)
            node = _nodes[node].Parent;
        return node;
    }

    private bool HasLaneAt(double border, int but) {
        foreach (int frame in _frames) {
            if (frame != but && IsLane(frame) && Reach(_nodes[frame], !_sideways) is var (from, to) && (Math.Abs(from - border) < 0.5 || Math.Abs(to - border) < 0.5))
                return true;
        }

        return false;
    }

    /// <summary>Whether a line across the drawing goes through a box.</summary>
    private bool Splits(double at, bool x) {
        LaneWork.Spend(_nodeCount);
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && !_nodes[i].Label && _nodes[i].HasSize && Reach(_nodes[i], x) is var (from, to) && from < at && to > at)
                return true;
        }

        return false;
    }

    /// <summary>Moves one run of a route, where it meets no box, frame or other line there and the route crosses nothing more.</summary>
    private bool MoveRun(int edge, in LaneRun run, double place) {
        bool level = run.Level;
        if (!Moves(edge, run) || !LaneWork.Affords(4L * _nodeCount))
            return false;
        List<LanePoint> route = _routes[edge];
        LanePoint a = Placed(route[run.Index]), b = Placed(route[run.Index + 1]);
        // One that goes on or back on the same line would come loose, and one beside it that turned round would lie on itself.
        if (Goes(route[run.Index - 1], route[run.Index]) || Goes(route[run.Index + 2], route[run.Index + 1])
            || Turns(route[run.Index - 1], route[run.Index], a) || Turns(route[run.Index + 2], route[run.Index + 1], b)) {
            return false;
        }
        // The leg that carries an arrowhead keeps its length for it.
        if ((run.Index == 1 && Math.Abs(At(route[0], !level) - place) < LaneDetours.HeadRoom) || (run.Index == route.Count - 3 && Math.Abs(At(route[^1], !level) - place) < LaneDetours.HeadRoom))
            return false;
        LaneWork.Spend(_nodeCount);
        for (int i = 0; i < _nodeCount; i++) {
            if (_nodes[i].Label || !_nodes[i].HasSize)
                continue;
            (double from, double to) = Reach(_nodes[i], !level);
            (double start, double end) = Reach(_nodes[i], level);
            if (Overlap(run.Low, run.High, start, end) <= (_nodes[i].Group ? ShortTrack : 0))
                continue;
            if (_nodes[i].Group ? Math.Abs(from - place) < AlongFrame || Math.Abs(to - place) < AlongFrame : from < place + TrackStep && to > place - TrackStep)
                return false;
        }
        for (int e = 0; e < _edgeCount; e++) {
            if (e == edge)
                continue;
            ReadOnlySpan<LanePoint> its = _routes[e].Span();
            LaneWork.Spend(its.Length);
            for (int i = 1; i < its.Length; i++) {
                if (Math.Abs(At(its[i], !level) - place) < TrackStep - PastEdge && Math.Abs(At(its[i - 1], !level) - place) < TrackStep - PastEdge
                    && Overlap(At(its[i - 1], level), At(its[i], level), run.Low, run.High) > 0) {
                    return false;
                }
            }
        }
        if (CrossingsMoved(edge, run, place) > CrossingsMoved(edge, run, run.At))
            return false;
        (route[run.Index], route[run.Index + 1]) = (a, b);
        if (_edges[edge].Label is >= 0 and int label && Math.Abs((level ? _nodes[label].Y : _nodes[label].X) - run.At) < 1)
            (_nodes[label].X, _nodes[label].Y) = level ? (_nodes[label].X, place) : (place, _nodes[label].Y);
        return true;

        LanePoint Placed(LanePoint point) {
            return level ? point with { Y = place } : point with { X = place };
        }

        bool Goes(LanePoint before, LanePoint was) {
            return Math.Abs(At(before, level) - At(was, level)) > PastEdge;
        }

        bool Turns(LanePoint before, LanePoint was, LanePoint now) {
            return (At(was, !level) - At(before, !level)) * (At(now, !level) - At(before, !level)) < 0;
        }
    }

    /// <summary>Whether a group can reach on to a line: no box, title, border or run of a link lies there or right behind.</summary>
    private bool HasRoom(int group, bool x, double edge, double low, double high, double first, double last) {
        (low, high) = (low - AlongFrame, high + AlongFrame);
        LaneWork.Spend(_nodeCount + _edgeCount);
        for (int i = 0; i < _nodeCount; i++) {
            if (i == group || !_nodes[i].HasSize || double.IsNaN(_nodes[i].X))
                continue;
            if (_nodes[i].Title is { } title && Meets(title.Left, title.Right, title.Top, title.Bottom))
                return false;
            (double left, double right) = Reach(_nodes[i], true);
            (double top, double bottom) = Reach(_nodes[i], false);
            if (!Meets(left, right, top, bottom))
                continue;
            (double from, double to) = x ? (left, right) : (top, bottom);
            // What holds the group holds the place beside it as well, and what is in the group reaches no further than its border.
            if (!(_nodes[i].Group && from <= low && to >= high) && !IsWithin(i, group))
                return false;
        }
        for (int e = 0; e < _edgeCount; e++) {
            ReadOnlySpan<LanePoint> route = _routes[e].Span();
            for (int i = 1; i < route.Length; i++) {
                if (Math.Abs(At(route[i], x) - edge) < AlongFrame && Math.Abs(At(route[i - 1], x) - edge) < AlongFrame
                    && Overlap(At(route[i - 1], !x), At(route[i], !x), first, last) > ShortTrack) {
                    return false;
                }
            }
        }
        return true;

        bool Meets(double left, double right, double top, double bottom) {
            return x
            ? right > low && left < high && bottom > first && top < last
            : bottom > low && top < high && right > first && left < last;
        }
    }

    private bool IsWithin(int node, int group) {
        while (node >= 0 && node != group)
            node = _nodes[node].Parent;
        return node >= 0;
    }
}
