using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Git;

internal static partial class GitLowering {
    /// <summary>A drawn box, turned or not, as its corners in order: X along the commits, Y across the lanes from its lane.</summary>
    private readonly struct Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
        private readonly Vector2 _a = a, _b = b, _c = c, _d = d;
        internal readonly float From = MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)), To = MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X));
        internal readonly float Low = MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)), High = MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y));

        internal static Quad Box(float from, float to, float low, float high) => new(new(from, low), new(to, low), new(to, high), new(from, high));

        internal bool IsEmpty => From >= To;

        /// <summary>How far the box reaches across the lanes between two places along them.</summary>
        internal (float Low, float High) Across(float from, float to) {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            Edge(_a, _b);
            Edge(_b, _c);
            Edge(_c, _d);
            Edge(_d, _a);
            return (low, high);

            void Edge(Vector2 p, Vector2 q) {
                if (p.X > q.X)
                    (p, q) = (q, p);
                if (q.X < from || p.X > to)
                    return;
                float slope = q.X > p.X ? (q.Y - p.Y) / (q.X - p.X) : 0;
                float first = p.X < from ? p.Y + ((from - p.X) * slope) : p.Y, last = q.X > to ? p.Y + ((to - p.X) * slope) : q.Y;
                (low, high) = (MathF.Min(low, MathF.Min(first, last)), MathF.Max(high, MathF.Max(first, last)));
            }
        }
    }

    /// <summary>
    /// What is drawn round each lane, and how far apart that lets two lanes stand. Mermaid 13 keeps its fixed pitch whatever the
    /// lanes carry; here a lane moves out where an id, a tag, a bullet, a name or the line between a branch's commits would be
    /// drawn over one of an earlier lane (deliberate-differences.json, lane spacing). The dashed guide line is no obstacle.
    /// </summary>
    private sealed class LaneSpacing {
        /// <summary>The boxes a commit has: its bullet, its id and its tags.</summary>
        internal const int PerCommit = 3;

        /// <summary>The room between two boxes a lane was moved out for.</summary>
        private const float Clearance = 4;

        private readonly Quad[] _boxes;
        private readonly Quad[] _lines, _names;
        private readonly int[] _starts, _commits;
        /// <summary>Per lane: how far its boxes reach along from their commit, back and on, and across, down and up.</summary>
        private readonly float[] _back, _on, _low, _high;
        private readonly float[] _along;
        private readonly bool _falling;
        private readonly List<(float From, float To)> _blocked = [];
        private float _first;

        internal LaneSpacing(int[] lanes, int laneCount, float[] along, bool falling) {
            _boxes = new Quad[lanes.Length * PerCommit];
            (_lines, _names) = (new Quad[laneCount], new Quad[laneCount]);
            (_starts, _commits) = (new int[laneCount + 1], new int[lanes.Length]);
            (_back, _on, _low, _high) = (new float[laneCount], new float[laneCount], new float[laneCount], new float[laneCount]);
            (_along, _falling) = (along, falling);
            foreach (int lane in lanes)
                _starts[lane + 1]++;
            for (int i = 0; i < laneCount; i++)
                _starts[i + 1] += _starts[i];
            int[] next = _starts.AsSpan(0, laneCount).ToArray();
            for (int i = 0; i < lanes.Length; i++)
                _commits[next[lanes[i]]++] = i;
        }

        /// <summary>The commits of a lane, in the order they were made.</summary>
        internal ReadOnlySpan<int> Commits(int lane) => _commits.AsSpan(_starts[lane].._starts[lane + 1]);

        /// <summary>Whether a lane has a commit made between two others (diagram-gitgraph layout/arrows.ts <c>reroute</c>).</summary>
        internal bool HasBetween(int lane, int first, int last) {
            ReadOnlySpan<int> commits = Commits(lane);
            int at = commits.BinarySearch(first + 1);
            at = at < 0 ? ~at : at;
            return at < commits.Length && commits[at] < last;
        }

        internal void Add(int commit, int lane, int kind, in Quad box) {
            _boxes[(commit * PerCommit) + kind] = box;
            _back[lane] = MathF.Max(_back[lane], _along[commit] - box.From);
            _on[lane] = MathF.Max(_on[lane], box.To - _along[commit]);
            Reach(lane, box);
        }

        internal void Name(int lane, in Quad box) {
            _names[lane] = box;
            Reach(lane, box);
        }

        /// <summary>The branch's line runs at least from one place to another.</summary>
        internal void Line(int lane, float from, float to, float width) {
            if (from > to)
                (from, to) = (to, from);
            if (!_lines[lane].IsEmpty)
                (from, to) = (MathF.Min(from, _lines[lane].From), MathF.Max(to, _lines[lane].To));
            Reach(lane, _lines[lane] = Quad.Box(from, to, -width / 2, width / 2));
        }

        private void Reach(int lane, in Quad box) {
            _low[lane] = MathF.Min(_low[lane], box.Low);
            _high[lane] = MathF.Max(_high[lane], box.High);
        }

        /// <summary>The first place from <paramref name="at"/> on where a lane is clear of the lanes before it, already placed.</summary>
        internal float Clear(int lane, float at, ReadOnlySpan<float> placed) {
            _blocked.Clear();
            _first = at;
            for (int before = lane - 1; before >= 0; before--) {
                float from = placed[before];
                // A lane further out than any earlier one reaches is met by none of them.
                if (from + _high[before] <= at + _low[lane])
                    continue;
                Against(_names[before], from, lane);
                Against(_lines[before], from, lane);
                foreach (int commit in Commits(before)) {
                    for (int kind = 0; kind < PerCommit; kind++)
                        Against(_boxes[(commit * PerCommit) + kind], from, lane);
                }
            }
            bool meets = false;
            foreach ((float from, float to) in _blocked)
                meets |= from < at && to > at;
            if (!meets)
                return at;
            _blocked.Sort(static (a, b) => a.From.CompareTo(b.From));
            foreach ((float from, float to) in _blocked) {
                if (from - Clearance >= at)
                    break;
                at = MathF.Max(at, to + Clearance);
            }
            return at;
        }

        /// <summary>Where <paramref name="lane"/> cannot stand for a box of an earlier lane at <paramref name="placed"/>.</summary>
        private void Against(in Quad box, float placed, int lane) {
            if (box.IsEmpty)
                return;
            Block(box, _names[lane], placed);
            Block(box, _lines[lane], placed);
            // The lane's commits whose boxes can reach this one along the lane.
            ReadOnlySpan<int> commits = Commits(lane);
            float from = box.From - _on[lane], to = box.To + _back[lane];
            int low = 0, high = commits.Length;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (_falling ? _along[commits[middle]] > to : _along[commits[middle]] < from)
                    low = middle + 1;
                else
                    high = middle;
            }
            for (; low < commits.Length && (_falling ? _along[commits[low]] >= from : _along[commits[low]] <= to); low++) {
                for (int kind = 0; kind < PerCommit; kind++)
                    Block(box, _boxes[(commits[low] * PerCommit) + kind], placed);
            }
        }

        private void Block(in Quad earlier, in Quad box, float placed) {
            float from = MathF.Max(earlier.From, box.From), to = MathF.Min(earlier.To, box.To);
            if (from >= to)
                return;
            (float low, float high) = earlier.Across(from, to);
            (float boxLow, float boxHigh) = box.Across(from, to);
            if (placed + high - boxLow + Clearance > _first)
                _blocked.Add((placed + low - boxHigh, placed + high - boxLow));
        }
    }

    /// <summary>
    /// The free tracks between the lanes (diagram-gitgraph layout/arrows.ts <c>findLane</c>): halfway between two lanes, and nearer
    /// the first while a lane or a track taken is within 10; after six tries the last place found. Mermaid counts the lanes as
    /// taken only with <c>showBranches</c>, and mixes places along the lanes with places across them; here the lanes count always and
    /// only places across are kept, so a link never runs on a branch's own line.
    /// </summary>
    private sealed class LinkTracks(float[] lanes) {
        private const float Gap = 10, Shrink = 5;
        private const int Tries = 5;

        private readonly List<float> _taken = [.. lanes];

        internal float Take(float low, float high) {
            for (int depth = 0; ; depth++) {
                float at = low + ((high - low) / 2);
                int next = _taken.BinarySearch(at);
                next = next < 0 ? ~next : next;
                if (depth > Tries)
                    return at;
                if ((next == _taken.Count || _taken[next] - at >= Gap) && (next == 0 || at - _taken[next - 1] >= Gap)) {
                    _taken.Insert(next, at);
                    return at;
                }
                high -= (high - low) / Shrink;
            }
        }
    }
}
