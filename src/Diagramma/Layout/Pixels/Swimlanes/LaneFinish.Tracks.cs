using System.Runtime.InteropServices;
using static Diagramma.Layout.Pixels.Swimlanes.LaneGeometry;

namespace Diagramma.Layout.Pixels.Swimlanes;

// A step of our own: Mermaid 13 leaves links on one track where the room between two ranks is taken.
internal sealed partial class LaneFinish {
    /// <summary>Whether the drawing opens along links that lie on one track.</summary>
    internal bool KeepApart;

    /// <summary>How far apart two tracks are, how near they count as one, and how long a stretch of it is left as it is: an arrowhead's length.</summary>
    private const double TrackStep = 8, OneTrack = 1, ShortTrack = 16;

    /// <summary>The runs of all links by the line they lie on, level ones first.</summary>
    private readonly List<(LaneRun Run, int Edge)> _tracks = [];

    /// <summary>How many links there are between each two boxes. Counted only where there are enough for a bundle: what is in it can be of the drawing before.</summary>
    private readonly Dictionary<(int, int), int> _bundles = [];

    /// <summary>
    /// Where two links still lie on one line and neither has another place, the drawing opens by a step along it, and one of the two
    /// moves into that room: the one with which they cross less. Not where the line runs by a box that would have to be cut, and at
    /// most once for each link.
    /// </summary>
    private void OpenTracks() {
        // Of many links between the same two boxes the ends have no room beside each other either, on the boxes.
        bool mayBundle = _edgeCount > MostBundled;
        if (mayBundle) {
            _bundles.Clear();
            foreach (ref readonly LaneEdge edge in _edges.AsSpan(0, _edgeCount))
                CollectionsMarshal.GetValueRefOrAddDefault(_bundles, Ends(edge), out _)++;
        }
        LaneWork.Spend(_edgeCount);
        for (int opened = 0; opened < _edgeCount; opened++) {
            _tracks.Clear();
            for (int e = 0; e < _edgeCount; e++) {
                // One at a group is led round the others afterwards (LaneDetours).
                if (_nodes[_edges[e].From].Group || _nodes[_edges[e].To].Group || (mayBundle && _bundles[Ends(_edges[e])] > MostBundled))
                    continue;
                for (int i = 0; i < _routes[e].Count - 1; i++) {
                    (LanePoint a, LanePoint b) = (_routes[e][i], _routes[e][i + 1]);
                    bool level = IsLevel(a, b);
                    if (level || IsUpright(a, b))
                        _tracks.Add((new(i, a, b, level), e));
                }
            }
            if (!LaneWork.Affords(TrackWork * (long)_tracks.Count))
                return;
            LaneWork.Spend(TrackWork * _tracks.Count);
            _tracks.Span().Sort(static (a, b) => a.Run.Level != b.Run.Level ? b.Run.Level.CompareTo(a.Run.Level)
                : a.Run.At != b.Run.At ? a.Run.At.CompareTo(b.Run.At) : a.Edge != b.Edge ? a.Edge.CompareTo(b.Edge) : a.Run.Index.CompareTo(b.Run.Index));
            if (!OpenTrack())
                return;
        }

        static (int, int) Ends(in LaneEdge edge) {
            return (Math.Min(edge.From, edge.To), Math.Max(edge.From, edge.To));
        }
    }

    /// <summary>The most links between two boxes that the drawing opens for.</summary>
    private const int MostBundled = 8;

    /// <summary>The steps it takes to sort and go through the runs, for each.</summary>
    private const int TrackWork = 16;

    private bool OpenTrack() {
        for (int one = 0; one < _tracks.Count; one++) {
            for (int two = one + 1; two < _tracks.Count; two++) {
                ((LaneRun run, int edge), (LaneRun its, int other)) = (_tracks[one], _tracks[two]);
                if (its.Level != run.Level || its.At > run.At + OneTrack)
                    break;
                LaneWork.Spend(1);
                if (edge != other && Shared(run, its, OneTrack) > ShortTrack && !LeaveOrArriveTogether(edge, run.Index, other, its.Index) && Open(edge, run, other, its))
                    return true;
            }
        }

        return false;
    }

    private bool LeaveOrArriveTogether(int one, int i, int two, int j) =>
        (_edges[one].From == _edges[two].From && i == 0 && j == 0)
        || (_edges[one].To == _edges[two].To && i == _routes[one].Count - 2 && j == _routes[two].Count - 2);

    private bool Open(int one, in LaneRun run, int two, in LaneRun its) {
        double at = Math.Max(run.At, its.At) + OneTrack + PastEdge;
        for (int i = 0; i < _nodeCount; i++) {
            if (!_nodes[i].Group && !_nodes[i].Label && Reach(_nodes[i], !run.Level) is var (low, high) && low < at && high > at)
                return false;
        }

        LaneWork.Spend(_nodeCount);
        int first = Moves(one, run) ? CrossingsMoved(one, run, at) : int.MaxValue, second = Moves(two, its) ? CrossingsMoved(two, its, at) : int.MaxValue;
        if (first == int.MaxValue && second == int.MaxValue)
            return false;
        (int edge, LaneRun moved) = first <= second ? (one, run) : (two, its);
        Cut(!run.Level, at, TrackStep);
        Span<LanePoint> route = _routes[edge].Span();
        for (int i = moved.Index; i <= moved.Index + 1; i++)
            route[i] = run.Level ? route[i] with { Y = moved.At + TrackStep } : route[i] with { X = moved.At + TrackStep };
        if (_edges[edge].Label is >= 0 and int label && Math.Abs((run.Level ? _nodes[label].Y : _nodes[label].X) - moved.At) < 1)
            (_nodes[label].X, _nodes[label].Y) = run.Level ? (_nodes[label].X, moved.At + TrackStep) : (moved.At + TrackStep, _nodes[label].Y);
        return true;
    }

    /// <summary>Whether a run is neither the first nor the last of its route, which stand on a box.</summary>
    private bool Moves(int edge, in LaneRun run) => run.Index > 0 && run.Index < _routes[edge].Count - 2;

    /// <summary>How often a link crosses the others with one run just past a line, and the runs beside it reaching there.</summary>
    private int CrossingsMoved(int edge, in LaneRun run, double at) {
        int count = 0;
        List<LanePoint> route = _routes[edge];
        for (int i = 0; i < route.Count - 1; i++) {
            LanePoint a = Placed(i, run), b = Placed(i + 1, run);
            bool level = IsLevel(a, b);
            for (int other = 0; other < _edgeCount; other++) {
                if (other == edge)
                    continue;
                List<LanePoint> its = _routes[other];
                LaneWork.Spend(its.Count);
                for (int j = 0; j < its.Count - 1; j++) {
                    (LanePoint c, LanePoint d) = (its[j], its[j + 1]);
                    if (IsLevel(c, d) != level && (level ? Between(c.X, a.X, b.X) && Between(a.Y, c.Y, d.Y) : Between(c.Y, a.Y, b.Y) && Between(a.X, c.X, d.X)))
                        count++;
                }
            }
        }
        return count;

        LanePoint Placed(int i, in LaneRun run) {
            return i != run.Index && i != run.Index + 1 ? route[i] : run.Level ? route[i] with { Y = at } : route[i] with { X = at };
        }

        static bool Between(double value, double a, double b) {
            return value > Math.Min(a, b) && value < Math.Max(a, b);
        }
    }
}
